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

    public static void Enable()
    {
        // These patch ItemUiContext.ReloadWeapon, which is called from the context menu Reload
        Plugin.TryEnable(new ReloadInPlacePatch());
        Plugin.TryEnable(new ReloadInPlaceFindMagPatch());
        Plugin.TryEnable(new ReloadInPlaceFindSpotPatch());
        Plugin.TryEnable(new AlwaysSwapPatch());

        // This patches the firearmsController code when you hit R in raid with an external magazine class
        Plugin.TryEnable(new SwapIfNoSpacePatch());
        //Plugin.TryEnable(new InsertMagDebugPatch());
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
            if (!IsReloading || !Settings.SwapMags.Value || FoundMagazine == null)
            {
                return;
            }

            if (__instance.Contains(FoundMagazine))
            {
                __state = ItemManipulator.Remove(FoundMagazine, __instance.ParentItem.Owner as ItemController, false);
            }
        }

        [PatchPostfix]
        public static void Postfix(OperationResult<RemoveResult> __state)
        {
            if (!IsReloading || !Settings.SwapMags.Value || __state.Value == null)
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
        protected override MethodBase GetTargetMethod()
        {
            return AccessTools.Method(typeof(Grid), nameof(Grid.FindLocationForItem));
        }

        [PatchPostfix]
        public static void Postfix(Grid __instance, Item item, ref ItemAddress __result)
        {
            if (!IsReloading || !Settings.AlwaysSwapMags.Value || FoundAddress == null || FoundMagazine == null)
            {
                return;
            }

            if (item != FoundMagazine && FoundAddress is GridItemAddress found && __instance == found.Grid)
            {
                __result = FoundAddress;
            }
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

            itemAddress = controller.Inventory.Equipment.GetAllItems()
                .OfType<CompoundItem>()
                .SelectMany(compound => compound.Grids ?? Array.Empty<Grid>())
                .Select(grid => grid.FindLocationForItem(currentMagazine))
                .Where(address => address != null)
                .OrderByDescending(address => Settings.AlwaysSwapMags.Value && address.Equals(magAddress))
                .ThenBy(address => address is GridItemAddress gridAddress ? gridAddress.Grid.GridWidth * gridAddress.Grid.GridHeight : int.MaxValue)
                .FirstOrDefault();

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

    // Dumps the animator parameters, lol. Desparate times and all that
    public class InsertMagDebugPatch : ModulePatch
    {
        protected override MethodBase GetTargetMethod()
        {
            return AccessTools.DeclaredMethod(typeof(Player.FirearmController.InsertMagOperation), nameof(Player.FirearmController.InsertMagOperation.Start));
        }

        [PatchPrefix]
        public static void Prefix(Player.FirearmController.InsertMagOperation __instance)
        {
            StringBuilder sb = new();
            if (__instance.FirearmsAnimator.Animator is UnityAnimatorWrapper animator)
            {
                for (int i = 0; i < animator.parameterCount; i++)
                {
                    AnimatorParameterInfo paramInfo = animator.GetParameter(i);
                    string name = animator.GetParameterName(paramInfo.nameHash);
                    string value = paramInfo.type switch
                    {
                        AnimatorControllerParameterType.Bool => animator.GetBool(paramInfo.nameHash).ToString(),
                        AnimatorControllerParameterType.Float => animator.GetFloat(paramInfo.nameHash).ToString(),
                        AnimatorControllerParameterType.Int => animator.GetInteger(paramInfo.nameHash).ToString(),
                        _ => "Unknown",
                    };

                    sb.AppendLine($"{name} ({paramInfo.type}) = {value}");
                }

                Plugin.Instance.Logger.LogInfo(sb.ToString());
            }
        }
    }
}