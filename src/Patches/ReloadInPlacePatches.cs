using System;
using System.Linq;
using System.Reflection;
using System.Text;
using AnimationSystem;
using Comfort.Common;
using Diz.LanguageExtensions;
using EFT;
using EFT.InventoryLogic;
using EFT.UI;
using HarmonyLib;
using SPTushonka.Reflection.Patching;
using UnityEngine;

namespace UIFixes;

public static class ReloadInPlacePatches
{
    private static bool IsReloading = false;
    private static Magazine FoundMagazine = null;
    private static ItemAddress FoundAddress = null;

    public static ModulePatch[] Enable()
    {
        ModulePatch[] patches = [
            // These patch ItemUiContext.ReloadWeapon, which is called from the context menu Reload
            new ReloadInPlacePatch(),
            new ReloadInPlaceFindMagPatch(),
            new ReloadInPlaceFindSpotPatch(),
            new AlwaysSwapPatch(),

            // This patches the firearmsController code when you hit R in raid with an external magazine class
            new SwapIfNoSpacePatch(),
        ];

        foreach (var patch in patches)
        {
            patch.Enable();
        }

        return patches;
    }

    public class ReloadInPlacePatch : ModulePatch
    {
        protected override MethodBase GetTargetMethod()
        {
            return AccessTools.Method(typeof(ItemUiContext), nameof(ItemUiContext.ReloadWeapon));
        }

        [PatchPrefix]
        public static void Prefix()
        {
            IsReloading = Settings.SwapMags.Value;
        }

        [PatchPostfix]
        public static void Postfix()
        {
            IsReloading = false;
            FoundMagazine = null;
            FoundAddress = null;
        }
    }

    public class ReloadInPlaceFindMagPatch : ModulePatch
    {
        protected override MethodBase GetTargetMethod()
        {
            return AccessTools.Method(typeof(ItemUiContext), nameof(ItemUiContext.FindSuitableMagazine));
        }

        [PatchPostfix]
        public static void Postfix(Magazine __result)
        {
            if (__result != null && IsReloading)
            {
                FoundMagazine = __result;
                FoundAddress = FoundMagazine.Parent;
            }
        }
    }

    public class ReloadInPlaceFindSpotPatch : ModulePatch
    {
        protected override MethodBase GetTargetMethod()
        {
            return AccessTools.Method(typeof(Grid), nameof(Grid.FindLocationForItem));
        }

        [PatchPrefix]
        public static void Prefix(Grid __instance, ref OperationResult<RemoveResult> __state)
        {
            if (FoundMagazine == null || !Settings.SwapMags.Value)
            {
                return;
            }

            if (__instance.Contains(FoundMagazine))
            {
                __state = ItemManipulator.Remove(FoundMagazine, __instance.ParentItem.Owner as ItemController, false);
            }
        }

        [PatchPostfix]
        public static void Postfix(OperationResult<RemoveResult> __state, GridItemAddress __result)
        {
            if (!Settings.SwapMags.Value || __state?.Value == null)
            {
                return;
            }

            if (__state.Succeeded)
            {
                __state.Value.RollBack();
            }
        }
    }

    public class AlwaysSwapPatch : ModulePatch
    {
        private static bool InPatch = false;

        protected override MethodBase GetTargetMethod()
        {
            return AccessTools.Method(typeof(ItemManipulator), nameof(ItemManipulator.Swap));
        }

        [PatchPrefix]
        public static bool Prefix(Item item, ItemAddress toLocation, Item item1, ItemAddress toLocation1, ItemController itemController, bool simulate, ref OperationResult<SwapResult> __result)
        {
            if (InPatch || !IsReloading || FoundAddress == null || !Settings.AlwaysSwapMags.Value)
            {
                return true;
            }

            InPatch = true;

            // Try to force it
            var forcedResult = ItemManipulator.Swap(item, FoundAddress, item1, toLocation1, itemController, simulate);

            InPatch = false;

            if (forcedResult.Succeeded)
            {
                __result = forcedResult;
                return false;
            }

            return true;
        }
    }

    public class SwapIfNoSpacePatch : ModulePatch
    {
        protected override MethodBase GetTargetMethod()
        {
            if (Plugin.FikaPresent())
            {
                Type type = Type.GetType("Fika.Core.Main.ClientClasses.HandsControllers.FikaClientFirearmController, Fika.Core");
                return AccessTools.Method(type, "ReloadMag");
            }

            return AccessTools.Method(typeof(Player.FirearmController), nameof(Player.FirearmController.ReloadMag));
        }

        // By default this method will do a series of removes and adds, but not swap, to reload
        // This tied to a different animation state machine sequence than Swap(), and is faster than Swap.
        // So only use Swap if *needed*, otherwise its penalizing all reload speeds
        [PatchPrefix]
        public static bool Prefix(Player.FirearmController __instance, Magazine magazine, ItemAddress itemAddress, Callback callback)
        {
            // If itemAddress isn't null, it already found a place for the current mag, so let it run (unless always swap is enabled)
            if (!Settings.SwapMags.Value || (itemAddress != null && !Settings.AlwaysSwapMags.Value))
            {
                return true;
            }

            if (__instance._player.IsAI)
            {
                return true;
            }

            if (__instance.Blindfire)
            {
                return false;
            }

            __instance._player.RemoveLeftHandItem(3f);
            __instance._player.MovementContext.PlayerAnimator.AnimatedInteractions.ForceStopInteractions();
            if (__instance._player.MovementContext.PlayerAnimator.AnimatedInteractions.IsInteractionPlaying)
            {
                return false;
            }

            if (!__instance.CanStartReload())
            {
                callback?.Fail("Cant StartReload");
                return false;
            }

            // Normally this would call into Idling.ReloadMag, which does some stuff I copied here
            __instance.CurrentOperation.DisableAimingOnReload();
            __instance.CurrentOperation.SetTriggerPressed(false);

            // Weapon doesn't currently have a magazine, let the default run (will load one)
            Magazine currentMagazine = __instance.Weapon.GetCurrentMagazine();
            if (currentMagazine == null)
            {
                return true;
            }

            InventoryController controller = __instance.Weapon.Owner as InventoryController;
            ItemAddress magAddress = magazine.Parent;

            // Null address means it couldn't find a spot. Try to remove magazine (temporarily) and try again
            var operation = ItemManipulator.Remove(magazine, controller, false);
            if (operation.Failed)
            {
                return true;
            }

            itemAddress = controller.Inventory.Equipment.GetPrioritizedGridsForUnloadedObject(false)
                .Select(grid => grid.FindLocationForItem(currentMagazine))
                .Where(address => address != null)
                .OrderByDescending(address => Settings.AlwaysSwapMags.Value && address.Equals(magAddress)) // Prioritize swapping if desired
                .OrderBy(address => address.Grid.GridWidth * address.Grid.GridHeight)
                .FirstOrDefault(); // BSG's version checks null again, but there's no nulls already. If there's no matches, the enumerable is empty

            // Put the magazine back
            operation.Value.RollBack();

            if (itemAddress == null)
            {
                // Didn't work, nowhere to put magazine. Let it run (will drop mag on ground)
                return true;
            }

            controller.TryRunNetworkTransaction(
                ItemManipulator.Swap(currentMagazine, itemAddress, magazine, __instance.Weapon.GetMagazineSlot().CreateItemAddress(), controller, true),
                callback);
            return false;
        }
    }
}