using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Threading.Tasks;
using Comfort.Common;
using EFT;
using EFT.InventoryLogic;
using EFT.UI;
using HarmonyLib;
using Il2CppInterop.Runtime.Injection;
using SPTushonka.Reflection.Patching;

namespace UIFixes;

public static class BarrelOnlyPatches
{
    public static void Enable()
    {
        new LoadBarrelPatch().Enable();

        new LoadAmmoIsActivePatch().Enable();
        new LoadAmmoIsInteractivePatch().Enable();
        new LoadAmmoSubInteractionsPatch().Enable();
        new UnloadAmmoPatch().Enable();
    }

    public class LoadBarrelPatch : ModulePatch
    {
        public static bool InPatch = false;

        protected override MethodBase GetTargetMethod()
        {
            return AccessTools.DeclaredMethod(typeof(ItemController), nameof(ItemController.LoadMultiBarrelWeapon));
        }

        [PatchPrefix]
        public static bool Prefix(ItemController __instance, Weapon weapon, Ammo ammo, int ammoCount, ref Il2CppSystem.Threading.Tasks.Task<IResult> __result)
        {
            if (InPatch || ammoCount < 1)
            {
                return true;
            }

            InPatch = true;

            if (Singleton<GUISounds>.Instantiated)
            {
                Singleton<GUISounds>.Instance.PlayUILoadSound();
            }

            // ammoCount is incoming stack size, adust to make sense
            ammoCount = Math.Min(ammoCount, weapon.FreeChamberSlotsCount);
            Task task;
            if (ammoCount > 1)
            {
                var taskSerializer = ItemUiContext.Instance.gameObject.AddComponent<LoadTaskSerializer>();

                // Pass in loadCount - 1 symbolically, in reality this will only ever load 1 at a time
                task = taskSerializer.Initialize(
                    Enumerable.Range(0, ammoCount),
                    i => __instance.LoadMultiBarrelWeapon(weapon, ammo, ammoCount - i).AsManaged());
            }
            else
            {
                // BSG doesn't handle 1 bullet correctly, and will have already moved the stack into the weapon
                task = ammo.Parent.Container.ParentItem == weapon ? Task.CompletedTask : __instance.LoadMultiBarrelWeapon(weapon, ammo, 1).AsManaged();
            }

            __result = task.ContinueWith(t =>
            {
                InPatch = false;
                return SuccessfulResult.New;
            }).ToIl2CppTask();

            return false;
        }

        private class LoadTaskSerializer : TaskSerializerBase
        {
            public LoadTaskSerializer(System.IntPtr pointer) : base(pointer) { }

            public Task Initialize(IEnumerable<int> items, Func<int, object> func, Func<int, IResult, bool> canContinue = null)
            {
                return StartSerial(items, func, canContinue);
            }

            public void LateUpdate() => Tick();
            public void OnDisable() => Cancel();
        }
    }

    public class LoadAmmoIsActivePatch : ModulePatch
    {
        protected override MethodBase GetTargetMethod()
        {
            return AccessTools.Method(typeof(ItemContextInteractionsSwitcher), nameof(ItemContextInteractionsSwitcher.IsActive));
        }

        [PatchPrefix]
        public static bool Prefix(ItemContextInteractionsSwitcher __instance, EItemInfoButton button, ref bool __result)
        {
            if (!Settings.LoadAmmoOnInternalMags.Value)
            {
                return true;
            }

            if (__instance.Gameplay || (button != EItemInfoButton.LoadAmmo && button != EItemInfoButton.UnloadAmmo))
            {
                return true;
            }

            if (__instance.Weapon == null || __instance.Weapon.ReloadMode != Weapon.EReloadMode.OnlyBarrel)
            {
                return true;
            }

            __result = true;
            return false;
        }
    }

    public class LoadAmmoIsInteractivePatch : ModulePatch
    {
        protected override MethodBase GetTargetMethod()
        {
            return AccessTools.Method(typeof(ItemContextInteractionsSwitcher), nameof(ItemContextInteractionsSwitcher.IsInteractive));
        }

        [PatchPrefix]
        public static bool Prefix(ItemContextInteractionsSwitcher __instance, EItemInfoButton button, ref IResult __result)
        {
            if (!Settings.LoadAmmoOnInternalMags.Value)
            {
                return true;
            }

            if (button != EItemInfoButton.LoadAmmo && button != EItemInfoButton.UnloadAmmo)
            {
                return true;
            }

            if (__instance.Weapon == null || __instance.Weapon.ReloadMode != Weapon.EReloadMode.OnlyBarrel)
            {
                return true;
            }

            if (button == EItemInfoButton.LoadAmmo && __instance.Weapon.FreeChamberSlotsCount == 0)
            {
                __result = new FailedResult("InventoryError/You can't load ammo into this item", 0);
                return false;
            }

            if (button == EItemInfoButton.UnloadAmmo && __instance.Weapon.ChamberAmmoCount == 0)
            {
                __result = new FailedResult("InventoryError/You can't unload from this item", 0);
                return false;
            }

            __result = SuccessfulResult.New;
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
            if (parentInteraction != EItemInfoButton.LoadAmmo ||
                __instance.ItemContext.Item is not Weapon weapon ||
                weapon.ReloadMode != Weapon.EReloadMode.OnlyBarrel)
            {
                return true;
            }

            subInteractionsWrapper.SetSubInteractions(new BarrelLoadAmmoInteractions(weapon, __instance.ItemUiContext));
            ContextMenuPatches.PositionContextMenuFlyout(subInteractionsWrapper);
            return false;
        }

        public class BarrelLoadAmmoInteractions : ContextInteractions<EItemInfoButton>
        {
            public BarrelLoadAmmoInteractions(System.IntPtr pointer) : base(pointer)
            {
            }

            public override bool HasIcons => false;

            private readonly bool _foundAny = false;
            private readonly Weapon _weapon;
            private readonly ItemUiContext _itemUiContext;

            public BarrelLoadAmmoInteractions(Weapon weapon, ItemUiContext itemUiContext)
                : base(ClassInjector.DerivedConstructorPointer<BarrelLoadAmmoInteractions>())
            {
                ClassInjector.DerivedConstructorBody(this);
                ClassInjector.InvokeBaseConstructor<ContextInteractions<EItemInfoButton>>(this, itemUiContext);
                _weapon = weapon;
                _itemUiContext = itemUiContext;

                foreach (var (ammoTemplateId, count) in FindCompatibleAmmo())
                {
                    _foundAny = true;
                    string nameKey = ammoTemplateId + " Name";
                    string text = string.Format("<b><color=#C6C4B2>{0}</color> <color=#ADB8BC>({1})</color></b>", nameKey.Localized(), count);

                    base.AddDynamicInteraction(ammoTemplateId, text, (Il2CppSystem.Action)(() => LoadAmmo(ammoTemplateId).HandleExceptions()), null, null, null);
                }

                if (!_foundAny)
                {
                    base.AddDynamicInteraction("UIFixesNoCompatibleAmmo", "InventoryError/NoCompatibleAmmo".Localized(), null, null, null, null);
                }
            }

            // BSG never wrote this for barrel-only guns
            private Dictionary<string, int> FindCompatibleAmmo()
            {
                var inventory = _itemUiContext.R().Inventory;

                List<Ammo> ammo = inventory.Stash.GetAllAssembledItemsManaged<Ammo>();
                ammo.AddRange(inventory.Equipment.GetAllAssembledItemsManaged<Ammo>());

                Dictionary<string, int> results = [];
                foreach (var ammoItem in ammo)
                {
                    if (_itemUiContext.IsAvailable(ammoItem) && CheckCompatability(ammoItem))
                    {
                        if (!results.TryGetValue(ammoItem.TemplateId, out int existingCount))
                        {
                            existingCount = 0;
                        }

                        results[ammoItem.TemplateId] = existingCount + ammoItem.StackObjectsCount;
                    }
                }

                return results;
            }

            private bool CheckCompatability(Ammo ammo)
            {
                return _weapon.Chambers[0].Filters.CheckItemFilter(ammo);
            }

            public async Task LoadAmmo(string ammoTemplateId)
            {
                var inventory = _itemUiContext.R().Inventory;

                // try from stash, then equipment
                if (!await TryLoadFromContainer(inventory.Stash, ammoTemplateId))
                {
                    await TryLoadFromContainer(inventory.Equipment, ammoTemplateId);
                }

                if (Singleton<GUISounds>.Instantiated)
                {
                    Singleton<GUISounds>.Instance.PlayUILoadSound();
                }
            }

            private async Task<bool> TryLoadFromContainer(CompoundItem container, string ammoTemplateId)
            {
                List<Ammo> ammo = container.GetAllAssembledItemsManaged<Ammo>();

                var matchingAmmo = ammo.Where(a => a.TemplateId == ammoTemplateId && _itemUiContext.IsAvailable(a))
                    .OrderBy(a => a.SpawnedInSession)
                    .ThenBy(a => a.StackObjectsCount);

                var traderController = _itemUiContext.R().ItemController;

                foreach (var ammoItem in matchingAmmo)
                {
                    int stackCount;
                    do
                    {
                        stackCount = ammoItem.StackObjectsCount;
                        if (stackCount == 0)
                        {
                            break;

                        }

                        var operation = _weapon.Apply(traderController, ammoItem, int.MaxValue, true);
                        if (operation.Failed)
                        {
                            return true;
                        }

                        var result = await traderController.TryRunNetworkTransaction(operation).AsManaged();
                        if (result.Failed || _weapon.FreeChamberSlotsCount == 0)
                        {
                            return true;
                        }
                    } while (stackCount != ammoItem.StackObjectsCount);
                }

                return false;
            }

            public override Il2CppSystem.Collections.Generic.IEnumerable<EItemInfoButton> AllInteractions
            {
                get { return new Il2CppSystem.Collections.Generic.List<EItemInfoButton>(); }
            }

            public override void ExecuteInteractionInternal(EItemInfoButton interaction)
            {
            }

            public override bool IsActive(EItemInfoButton button)
            {
                return false;
            }

            public override IResult IsInteractive(EItemInfoButton button)
            {
                return new FailedResult("InventoryError/NoCompatibleAmmo", 0);
            }
        }
    }

    public class UnloadAmmoPatch : ModulePatch
    {
        protected override MethodBase GetTargetMethod()
        {
            return AccessTools.Method(typeof(ItemUiContext), nameof(ItemUiContext.UnloadAmmo));
        }

        [PatchPrefix]
        public static bool Prefix(ItemUiContext __instance, ItemContext itemContext, ref Il2CppSystem.Threading.Tasks.Task __result)
        {
            if (itemContext.Item is not Weapon weapon || weapon.ReloadMode != Weapon.EReloadMode.OnlyBarrel)
            {
                return true;
            }

            var equipmentBlocked = itemContext.ViewType == EItemViewType.InventoryDuringMatching;

            var taskSerializer = ItemUiContext.Instance.gameObject.AddComponent<UnloadChambersTaskSerializer>();
            __result = taskSerializer.Initialize(
                weapon.Chambers,
                c => UnloadChamber(c, __instance._inventoryController, equipmentBlocked)).ToIl2CppTask();

            return false;
        }

        public static async Task UnloadChamber(Slot chamber, InventoryController inventoryController, bool equipmentBlocked)
        {
            if (chamber.ContainedItem is not Ammo ammoItem)
            {
                return;
            }

            List<CompoundItem> destinations = [];
            if (!equipmentBlocked)
            {
                destinations.Add(inventoryController.Inventory.Equipment);
            }

            if (inventoryController.Inventory.Stash != null)
            {
                destinations.Add(inventoryController.Inventory.Stash);
            }

            var operation = ItemManipulator.QuickFindAppropriatePlace(
                ammoItem,
                inventoryController,
                destinations.ToIl2CppList(),
                ItemManipulator.EMoveItemOrder.UnloadAmmo,
                true);


            if (!operation.Failed)
            {
                await inventoryController.TryRunNetworkTransaction(operation).AsManaged();
                Singleton<GUISounds>.Instance.PlayItemSound(ammoItem.ItemSound, EInventorySoundType.drop, false);
            }

            return;
        }

        private class UnloadChambersTaskSerializer : TaskSerializerBase
        {
            public UnloadChambersTaskSerializer(System.IntPtr pointer) : base(pointer) { }

            public Task Initialize(IEnumerable<Slot> items, Func<Slot, object> func, Func<Slot, bool> canContinue = null)
            {
                return StartSerial(items, func, canContinue);
            }

            public void LateUpdate() => Tick();
            public void OnDisable() => Cancel();
        }
    }
}