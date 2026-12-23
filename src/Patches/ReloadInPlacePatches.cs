using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using AnimationSystem;
using Comfort.Common;
using Diz.LanguageExtensions;
using EFT;
using EFT.Communications;
using EFT.InventoryLogic;
using EFT.UI;
using HarmonyLib;
using SPTushonka.Reflection.Patching;
using UnityEngine;

namespace UIFixes;

public static class ReloadInPlacePatches
{
    public static void Enable()
    {
        // ReloadWeapon's mag-spot lambdas share native bodies, so swap-in-place is applied on ReloadWeapon itself
        new ReloadInPlacePatch().Enable();

        // This patches the firearmsController code when you hit R in raid with an external magazine class
        new SwapIfNoSpacePatch().Enable();
    }

    public class ReloadInPlacePatch : ModulePatch
    {
        protected override MethodBase GetTargetMethod()
        {
            return AccessTools.Method(typeof(ItemUiContext), nameof(ItemUiContext.ReloadWeapon));
        }

        [PatchPrefix]
        public static bool Prefix(ItemUiContext __instance, Weapon weapon, Il2CppSystem.Collections.Generic.IEnumerable<CompoundItem> collections)
        {
            if (!Settings.SwapMags.Value && !Settings.AlwaysSwapMags.Value)
            {
                return true;
            }

            ReloadWeaponInPlace(__instance, weapon, collections);
            return false;
        }
    }

    private static void ReloadWeaponInPlace(ItemUiContext context, Weapon weapon, Il2CppSystem.Collections.Generic.IEnumerable<CompoundItem> collections)
    {
        if (weapon.IsUnderBarrelDeviceActive)
        {
            return;
        }

        Slot magazineSlot = weapon.GetMagazineSlot();
        ItemAddress magSlotAddress = magazineSlot.CreateItemAddress();
        if (context.TryExamineMalfunction(weapon))
        {
            return;
        }

        Magazine foundMagazine = context.FindSuitableMagazine(magazineSlot, collections);
        if (foundMagazine == null)
        {
            NotificationManager.DisplayWarningNotification("Can't find any non-empty magazine".Localized(), ENotificationDurationType.Default);
            return;
        }

        if (foundMagazine.PinLockState == EItemPinLockState.Locked)
        {
            NotificationManager.DisplaySingletonWarningNotification(new ItemManipulator.ItemManuallyLockedError(foundMagazine).GetLocalizedDescription(), ENotificationDurationType.Default);
            return;
        }

        Magazine currentMagazine = weapon.GetCurrentMagazine();
        if (currentMagazine != null && !context._itemController.Examined(currentMagazine))
        {
            NotificationManager.DisplaySingletonWarningNotification("Attached magazine is not examined.".Localized(), ENotificationDurationType.Default);
            return;
        }

        if (currentMagazine != null)
        {
            ItemAddress foundAddress = foundMagazine.Parent;
            GridItemAddress gridItemAddress = FindPlaceForMagazine(context, currentMagazine, foundMagazine, foundAddress);
            if (gridItemAddress != null)
            {
                context._itemController.TryRunNetworkTransaction(ItemManipulator.Swap(currentMagazine, gridItemAddress, foundMagazine, magSlotAddress, context._itemController, true), null);
                return;
            }

            if (!Plugin.InRaid())
            {
                NotificationManager.DisplayWarningNotification("Can't find a place for item".Localized(), ENotificationDurationType.Default);
                return;
            }

            context._itemController.ThrowItem(currentMagazine, false, (Callback)(Action<IResult>)(result =>
            {
                context._itemController.TryRunNetworkTransaction(ItemManipulator.Move(foundMagazine, magSlotAddress, context._itemController, true), null);
            }));
            return;
        }

        context._itemController.TryRunNetworkTransaction(ItemManipulator.Move(foundMagazine, magSlotAddress, context._itemController, true), null);
    }

    private static GridItemAddress FindPlaceForMagazine(ItemUiContext context, Magazine currentMagazine, Magazine foundMagazine, ItemAddress foundAddress)
    {
        var candidates = new List<GridItemAddress>();
        foreach (Grid grid in InventoryEquipmentExtension.GetPrioritizedGridsForUnloadedObject(context._equipment, true))
        {
            OperationResult<RemoveResult> removed = default;
            bool temporarilyRemoved = false;
            if (Settings.SwapMags.Value && grid.Contains(foundMagazine))
            {
                removed = ItemManipulator.Remove(foundMagazine, grid.ParentItem.Owner as ItemController, false);
                temporarilyRemoved = removed.Succeeded;
            }

            GridItemAddress address = grid.FindLocationForItem(currentMagazine);

            if (temporarilyRemoved)
            {
                removed.Value.RollBack();
            }

            if (address != null)
            {
                candidates.Add(address);
            }
        }

        return candidates
            .OrderByDescending(address => Settings.AlwaysSwapMags.Value && foundAddress is GridItemAddress foundGridAddress && Il2CppHelpers.Same(address.Grid, foundGridAddress.Grid) && Il2CppHelpers.SameLocation(address.LocationInGrid, foundGridAddress.LocationInGrid))
            .ThenBy(address => address.Grid.GridWidth * address.Grid.GridHeight)
            .FirstOrDefault();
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

            itemAddress = InventoryEquipmentExtension.GetPrioritizedGridsForUnloadedObject(controller.Inventory.Equipment, false)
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
