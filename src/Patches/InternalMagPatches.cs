using System;
using System.Linq;
using System.Reflection;
using Comfort.Common;
using Diz.LanguageExtensions;
using EFT.Builds;
using EFT.InventoryLogic;
using EFT.UI;
using HarmonyLib;
using SPTushonka.Reflection.Il2Cpp;
using SPTushonka.Reflection.Patching;

namespace UIFixes;

public static class InternalMagPatches
{
    public static bool InLoadAmmoByType = false;

    public static ModulePatch[] Enable()
    {
        ModulePatch[] patches = [
            new InternalReloadApplyItemPatch(),
            new IsLoadAmmoByTypePatch(),

            new AddLoadAmmoPatch(),
            new LoadAmmoIsActivePatch(),
            new IsInteractivePatch(),
            new LoadAmmoSubInteractionsPatch(),
            new UnloadChamberTooPatch()
       ];

        foreach (var patch in patches)
        {
            patch.Enable();
        }

        return patches;
    }

    public class InternalReloadApplyItemPatch : ModulePatch
    {
        protected override MethodBase GetTargetMethod()
        {
            return AccessTools.DeclaredMethod(typeof(Magazine), nameof(Magazine.ApplyItem));
        }

        [PatchPrefix]
        public static bool Prefix(Magazine __instance, ItemController itemController, Item item, int count, bool simulate, ref OperationResult __result)
        {
            if (InLoadAmmoByType && item is Ammo ammo)
            {
                __result = __instance.ApplyWithoutRestrictions(itemController, ammo, count, simulate);
                return false;
            }

            return true;
        }
    }

    public class IsLoadAmmoByTypePatch : ModulePatch
    {
        protected override MethodBase GetTargetMethod()
        {
            return AccessTools.Method(typeof(ItemUiContext), nameof(ItemUiContext.LoadAmmoByType));
        }

        [PatchPrefix]
        public static void Prefix()
        {
            InLoadAmmoByType = true;
        }

        [PatchPostfix]
        public static async void Postfix(Il2CppTasks.Task __result)
        {
            await __result;
            InLoadAmmoByType = false;
        }
    }

    public class AddLoadAmmoPatch : ModulePatch
    {
        protected override MethodBase GetTargetMethod()
        {
            return AccessTools.DeclaredProperty(typeof(Weapon), nameof(Weapon.ItemInteractionButtons)).GetMethod;
        }

        [PatchPostfix]
        public static void Postfix(Weapon __instance, ref Il2CppCollections.IEnumerable<EItemInfoButton> __result)
        {
            if (__instance.SupportsInternalReload || __instance.ReloadMode == Weapon.EReloadMode.OnlyBarrel)
            {
                if (Settings.LoadAmmoOnInternalMags.Value && !Plugin.InRaid())
                {
                    __result = __result.Append(EItemInfoButton.LoadAmmo).ToIl2CppList();
                }
            }

            // Also hide permanently disabled load/reload buttons
            if (__instance.ReloadMode != Weapon.EReloadMode.ExternalMagazine && __instance.ReloadMode != Weapon.EReloadMode.ExternalMagazineWithInternalReloadSupport)
            {
                if (!Settings.ShowReloadOnInternalMags.Value)
                {
                    __result = __result.Where(b => b != EItemInfoButton.Reload && b != EItemInfoButton.Load).ToIl2CppList();
                }
            }
        }
    }

    public class LoadAmmoIsActivePatch : ModulePatch
    {
        protected override MethodBase GetTargetMethod()
        {
            return AccessTools.Method(typeof(MagBuildsStorage), nameof(MagBuildsStorage.TryFindPresetSource));
        }

        [PatchPrefix]
        public static bool Prefix(Item selectedItem, ref Option<Item> __result)
        {
            if (!Settings.LoadAmmoOnInternalMags.Value)
            {
                return true;
            }

            if (selectedItem is Weapon weapon && weapon.SupportsInternalReload)
            {
                __result = weapon.GetCurrentMagazine();
                return false;
            }
            else if (selectedItem is Magazine)
            {
                __result = selectedItem;
                return false;
            }

            return true;
        }
    }

    public class IsInteractivePatch : ModulePatch
    {
        protected override MethodBase GetTargetMethod()
        {
            return AccessTools.Method(typeof(ItemContextInteractionsSwitcher), nameof(ItemContextInteractionsSwitcher.IsInteractive));
        }

        [PatchPrefix]
        public static bool Prefix(ItemContextInteractionsSwitcher __instance, EItemInfoButton button, ref IResult __result)
        {
            return button switch
            {
                EItemInfoButton.LoadAmmo => LoadAmmoIsInteractive(__instance, ref __result),
                EItemInfoButton.UnloadAmmo => UnloadAmmoIsInteractive(__instance, ref __result),
                _ => true,
            };
        }

        private static bool LoadAmmoIsInteractive(ItemContextInteractionsSwitcher context, ref IResult result)
        {
            if (context.PlayerBusy)
            {
                result = new FailedResult("Inventory/PlayerIsBusy", 0);
                return false;
            }

            if (context._item is Magazine && context._item.Parent.Container is Slot)
            {
                result = new FailedResult("InventoryError/You can't load ammo into an installed magazine", 0);
                return false;
            }

            var magazine = context.Weapon != null ? context.Weapon.GetCurrentMagazine() : context._item as Magazine;
            if (magazine is CylinderMagazine cylinder)
            {
                result = cylinder.Count < cylinder.MaxCount ?
                    SuccessfulResult.New :
                    new FailedResult("InventoryError/You can't load ammo into this item", 0);
                return false;
            }
            else if (magazine != null && context.Weapon != null && context.Weapon.SupportsInternalReload)
            {
                result = magazine.Cartridges.Count < magazine.Cartridges.MaxCount ?
                    SuccessfulResult.New :
                    new FailedResult("InventoryError/You can't load ammo into this item", 0);
                return false;
            }

            return true;
        }

        private static bool UnloadAmmoIsInteractive(ItemContextInteractionsSwitcher context, ref IResult result)
        {
            if (context.PlayerBusy)
            {
                result = new FailedResult("Inventory/PlayerIsBusy", 0);
                return false;
            }

            if (context._item is Magazine && context._item.Parent.Container is Slot)
            {
                result = new FailedResult("InventoryError/You can't unload ammo from an installed magazine", 0);
                return false;
            }

            CylinderMagazine cylinder = context._item as CylinderMagazine ?? context.Weapon?.GetCurrentMagazine() as CylinderMagazine;
            if (cylinder == null)
            {
                return true;
            }

            result = cylinder.Camoras.Any(c => c.ContainedItem != null)
                ? SuccessfulResult.New
                : new FailedResult("InventoryError/You can't unload from this item", 0);

            return false;
        }
    }

    public class LoadAmmoSubInteractionsPatch : ModulePatch
    {
        protected override MethodBase GetTargetMethod()
        {
            return AccessTools.DeclaredMethod(typeof(BaseInventoryItemContextInteractions), nameof(BaseInventoryItemContextInteractions.CreateSubInteractions));
        }

        [PatchPrefix]
        public static bool Prefix(BaseInventoryItemContextInteractions __instance, EItemInfoButton parentInteraction, ISubInteractionsWrapper subInteractionsWrapper)
        {
            if (parentInteraction != EItemInfoButton.LoadAmmo || __instance.ItemContext.Item is not Weapon weapon || !weapon.SupportsInternalReload)
            {
                return true;
            }

            Magazine magazine = weapon.GetCurrentMagazine();
            subInteractionsWrapper.SetSubInteractions(new LoadMagContextInteractions(magazine, __instance.ItemContext, __instance.ItemUiContext));
            return false;
        }
    }

    public class UnloadChamberTooPatch : ModulePatch
    {
        protected override MethodBase GetTargetMethod()
        {
            return AccessTools.Method(typeof(ItemUiContext), nameof(ItemUiContext.UnloadAmmo));
        }

        [PatchPostfix]
        public static void Postfix(ItemUiContext __instance, ItemContext itemContext)
        {
            if (itemContext.Item is not Weapon weapon || !weapon.SupportsInternalReload)
            {
                return;
            }

            var chamber = weapon.FirstLoadedChamberSlot;
            if (chamber == null || chamber.ContainedItem == null)
            {
                return;
            }

            var equipmentBlocked = itemContext.ViewType == EItemViewType.InventoryDuringMatching;

            Action nextFrame = () => UnloadChamber(chamber, __instance._inventoryController, equipmentBlocked).HandleExceptions();
            __instance.WaitOneFrame(nextFrame);
        }

        public static Il2CppTasks.Task UnloadChamber(Slot chamber, InventoryController inventoryController, bool equipmentBlocked)
        {
            if (chamber.ContainedItem is not Ammo ammoItem)
            {
                return Il2CppTasks.Task.CompletedTask;
            }

            Il2CppCollections.List<CompoundItem> destinations = [];
            if (!equipmentBlocked)
            {
                destinations.Add(inventoryController.Inventory.Equipment);
            }

            if (inventoryController.Inventory.Stash != null)
            {
                destinations.Add(inventoryController.Inventory.Stash);
            }

            if (destinations.Count > 1)
            {
                // Prefer wherever the weapon is (uses not because false is ordered first)
                destinations = destinations.OrderBy(d => !d.TryFindItem(chamber.ParentItem.Id, out _)).ToIl2CppList();
            }

            var operation = ItemManipulator.QuickFindAppropriatePlace(
                ammoItem,
                inventoryController,
                destinations,
                ItemManipulator.EMoveItemOrder.UnloadAmmo,
                true);


            if (operation.Succeeded)
            {
                return inventoryController.TryRunNetworkTransaction(operation).ContinueWith(t =>
                {
                    Singleton<GUISounds>.Instance.PlayItemSound(ammoItem.ItemSound, EInventorySoundType.drop, false);
                });
            }

            return Il2CppTasks.Task.CompletedTask;
        }
    }
}