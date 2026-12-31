using System;
using System.Linq;
using System.Reflection;
using Comfort.Common;
using Diz.LanguageExtensions;
using EFT;
using EFT.InventoryLogic;
using EFT.UI;
using EFT.UI.DragAndDrop;
using EFT.UI.WeaponModding;
using HarmonyLib;
using Il2CppInterop.Runtime.Injection;
using SPTushonka.Reflection.Patching;

namespace UIFixes;

public static class WeaponModdingPatches
{
    private const string MultitoolTypeId = "66abb0743f4d8b145b1612c1";

    // Set while the game is checking a slot or weapon that can be fully modified
    private static bool AllPartsModdable = false;

    public static ModulePatch[] Enable()
    {
        ModulePatch[] patches = [
            new SwapModsPatch(),

            new ModEquippedPatch(),
            new ModdingScreenLockPatch(),
            new InspectLockPatch(),
            new ApplyModPatch(),
            new RaidModdablePatch(),
            new VitalPartsPatch(),
            new MovePathCheckPatch(),
            new MissingPartsPatch(),
            new MoveCanExecutePatch(),
            new ArmorSlotAcceptRaidPatch(),
            new EquippedPlateLockPatch(),

            new InAssemblePatch(),
            new LongerFullIdPatch(),
        ];

        foreach (var patch in patches)
        {
            patch.Enable();
        }

        return patches;
    }

    public class SwapModsPatch : ModulePatch
    {
        protected override MethodBase GetTargetMethod()
        {
            return AccessTools.DeclaredMethod(typeof(WeaponModdingManipulation), nameof(WeaponModdingManipulation.Select));
        }

        [PatchPrefix]
        public static bool Prefix(WeaponModdingManipulation __instance, Item item, Slot slot, bool simulate, ref Error error, ref bool __result)
        {
            if (item == null || slot.ContainedItem == null || item == slot.ContainedItem)
            {
                return true;
            }

            var operation = ItemManipulator.Swap(item, slot.ContainedItem.Parent, slot.ContainedItem, item.Parent, __instance.InventoryController, simulate);
            if (operation.Failed)
            {
                return true;
            }

            if (!simulate)
            {
                __instance.InventoryController.TryRunNetworkTransaction(operation, null);
            }

            error = null;
            __result = true;
            return false;
        }
    }

    // Allow equipped weapons to be modded, edited and disassembled from the context menu
    public class ModEquippedPatch : ModulePatch
    {
        protected override MethodBase GetTargetMethod()
        {
            return AccessTools.Method(typeof(ItemContextInteractionsSwitcher), nameof(ItemContextInteractionsSwitcher.IsInteractive));
        }

        [PatchPostfix]
        public static void Postfix(ItemContextInteractionsSwitcher __instance, EItemInfoButton button, ref IResult __result)
        {
            if (__result.Succeed || !Settings.ModifyEquippedWeapons.Value || Plugin.InRaid() || __instance._item is not Weapon)
            {
                return;
            }

            // Only override the equipped check, there are other reasons these can be disabled
            bool equippedError = button switch
            {
                EItemInfoButton.Modding or EItemInfoButton.EditBuild => __result.Error == "You can't edit equipped weapon",
                EItemInfoButton.Disassemble => __result.Error == "You can't disassemble equipped item",
                _ => false
            };

            if (equippedError)
            {
                __result = SuccessfulResult.New;
            }
        }
    }

    // The modding screen locks the vital parts of equipped weapons
    public class ModdingScreenLockPatch : ModulePatch
    {
        protected override MethodBase GetTargetMethod()
        {
            return AccessTools.Method(typeof(ModdingScreenSlotView), nameof(ModdingScreenSlotView.SetLockedStatus));
        }

        [PatchPrefix]
        public static void Prefix(ModdingScreenSlotView __instance, ref bool locked)
        {
            if (locked && CanFullyModify(__instance._item, __instance._inventoryController))
            {
                locked = false;
            }
        }
    }

    // Unlocks the slots in the inspect window
    public class InspectLockPatch : ModulePatch
    {
        // The armor holding the plate currently being checked, if it can be modified
        public static Item UnlockedArmor = null;

        protected override MethodBase GetTargetMethod()
        {
            return AccessTools.Method(typeof(ItemSpecificationPanel), nameof(ItemSpecificationPanel.GetModLockedState));
        }

        [PatchPrefix]
        public static void Prefix(ItemSpecificationPanel __instance, Slot slot, out bool __state)
        {
            __state = AllPartsModdable;
            AllPartsModdable = CanFullyModify(slot.ParentItem, __instance._itemController);
            UnlockedArmor = Settings.ModifyEquippedPlates.Value && slot.ContainedItem is ArmorPlate ? __instance._item : null;
        }

        [PatchPostfix]
        public static void Postfix(
            ItemSpecificationPanel __instance,
            Slot slot,
            bool __state,
            ref Il2CppCollections.KeyValuePair<EModLockedState, ModSlotView.TooltipData> __result)
        {
            AllPartsModdable = __state;
            UnlockedArmor = null;

            // Replace the generic raid message if there's a more specific reason
            var tooltip = __result.value;
            string raidLock = "Raid lock".Localized();
            if (tooltip.Error == null || !tooltip.Error.Contains(raidLock))
            {
                return;
            }

            if (!CanFullyModify(slot.ParentItem, __instance._itemController, out InventoryError error) && error != null)
            {
                tooltip.Error = tooltip.Error.Replace(raidLock, error.GetLocalizedDescription());
                __result.value = tooltip;
            }
        }
    }

    // Dropping a mod onto a weapon (or another mod)
    public class ApplyModPatch : ModulePatch
    {
        protected override MethodBase GetTargetMethod()
        {
            return AccessTools.Method(typeof(CompoundItem), nameof(CompoundItem.Apply));
        }

        [PatchPrefix]
        public static void Prefix(CompoundItem __instance, ItemController itemController, Item item, out bool __state)
        {
            __state = AllPartsModdable;

            // The mod might also be coming off of another weapon
            AllPartsModdable = item is Mod &&
                Plugin.InRaid() &&
                CanFullyModify(__instance, itemController) &&
                (item.CurrentAddress?.Container is not Slot fromSlot || CanFullyModify(fromSlot.ParentItem, itemController));
        }

        [PatchPostfix]
        public static void Postfix(CompoundItem __instance, ItemController itemController, Item item, bool __state, ref OperationResult __result)
        {
            AllPartsModdable = __state;

            if (__result.Error is not NotRaidModdableError && __result.Error is not NotModdableWithoutMultitoolError)
            {
                return;
            }

            if (!CanFullyModify(__instance, itemController, out InventoryError error) && error != null)
            {
                __result = error;
            }
        }
    }

    // Only takes effect inside of InspectLockPatch and ApplyModPatch, both of which really call this.
    public class RaidModdablePatch : ModulePatch
    {
        protected override MethodBase GetTargetMethod()
        {
#pragma warning disable SPT0002 // Mod.CanBeMoved has its own copy of this, MoveCanExecutePatch handles that
            return AccessTools.Property(typeof(Mod), nameof(Mod.RaidModdable)).GetMethod;
#pragma warning restore SPT0002
        }

        [PatchPostfix]
        public static void Postfix(ref bool __result)
        {
            __result = __result || AllPartsModdable;
        }
    }

    // Same as above, if there are no vital parts then nothing is locked for being vital
    public class VitalPartsPatch : ModulePatch
    {
        protected override MethodBase GetTargetMethod()
        {
            return AccessTools.Property(typeof(CompoundItem), nameof(CompoundItem.VitalParts)).GetMethod;
        }

        [PatchPrefix]
        public static bool Prefix(ref Il2CppCollections.IEnumerable<Slot> __result)
        {
            if (!AllPartsModdable)
            {
                return true;
            }

            __result = new Il2CppCollections.List<Slot>();
            return false;
        }
    }

    // Every move and swap goes through this. In raid it rejects vital slots and mods that aren't raid moddable
    public class MovePathCheckPatch : ModulePatch
    {
        protected override MethodBase GetTargetMethod()
        {
            return AccessTools.Method(typeof(ItemManipulator), nameof(ItemManipulator.MovePathCheck));
        }

        [PatchPostfix]
        public static void Postfix(Item item, ItemAddress to, ItemController itemController, ref Option<None> __result)
        {
            if (__result.Error is not NotRaidModdableError && __result.Error is not CannotModifyVitalInRaidError)
            {
                return;
            }

            if (item is not Mod mod)
            {
                return;
            }

            Slot fromSlot = item.CurrentAddress?.Container as Slot;
            Slot toSlot = to.Container as Slot;

            if (!CanUseSlot(mod, fromSlot, itemController, out InventoryError error) || !CanUseSlot(mod, toSlot, itemController, out error))
            {
                if (error != null)
                {
                    __result = error;
                }

                return;
            }

            // The rejection skipped the rest of the checks
            var destinationCheck = ItemManipulator.DestinationCheck(item.Parent, to, itemController);
            __result = destinationCheck.Failed ? destinationCheck.Error : default(Option<None>);
        }

        private static bool CanUseSlot(Mod mod, Slot slot, ItemController itemController, out InventoryError error)
        {
            error = null;
            return slot == null || (mod.RaidModdable && !slot.Required) || CanFullyModify(slot.ParentItem, itemController, out error);
        }
    }

    // Allow attaching parts that are missing their own vital parts, e.g. a receiver with no barrel
    public class MissingPartsPatch : ModulePatch
    {
        protected override MethodBase GetTargetMethod()
        {
            return AccessTools.Method(typeof(ItemManipulator), nameof(ItemManipulator.CheckMissingParts));
        }

        [PatchPostfix]
        public static void Postfix(Item item, ItemAddress to, ItemController itemController, ref Slot.MissingVitalPartsError error, ref bool __result)
        {
            if (__result || item is not Mod || to.Container is not Slot slot)
            {
                return;
            }

            // CompoundItem.Apply passes the address of the weapon itself, rather than the slot on the weapon
            Item target = slot.ParentItem is InventoryEquipment ? slot.ContainedItem : slot.ParentItem;
            if (CanFullyModify(target, itemController))
            {
                error = null;
                __result = true;
            }
        }
    }

    // The final check before the move is executed; Mod.CanBeMoved repeats the raid checks
    public class MoveCanExecutePatch : ModulePatch
    {
        protected override MethodBase GetTargetMethod()
        {
            return AccessTools.Method(typeof(MoveResult), nameof(MoveResult.CanExecute));
        }

        [PatchPostfix]
        public static void Postfix(MoveResult __instance, ItemController itemController, ref bool __result)
        {
            if (__result || !Plugin.InRaid() || __instance.Item is not Mod || __instance.To.Container is not Slot slot)
            {
                return;
            }

            __result = CanFullyModify(slot.ParentItem, itemController) && __instance.Item.CheckAction(__instance.To).Succeeded;
        }
    }

    // Armor plate slots reject everything when equipped and in raid
    public class ArmorSlotAcceptRaidPatch : ModulePatch
    {
        protected override MethodBase GetTargetMethod()
        {
            return AccessTools.Method(typeof(ArmorSlot), nameof(ArmorSlot.CanAcceptRaid));
        }

        [PatchPostfix]
        public static void Postfix(ref InventoryError error, ref bool __result)
        {
            if (Settings.ModifyEquippedPlates.Value)
            {
                error = null;
                __result = true;
            }
        }
    }

    // The inspect window locks installed plates if the armor is equipped. Only takes effect inside of InspectLockPatch
    public class EquippedPlateLockPatch : ModulePatch
    {
        protected override MethodBase GetTargetMethod()
        {
            return AccessTools.Method(typeof(InventoryExtension), nameof(InventoryExtension.IsItemEquipped));
        }

        [PatchPostfix]
        public static void Postfix(Item item, ref bool __result)
        {
            if (InspectLockPatch.UnlockedArmor != null && item == InspectLockPatch.UnlockedArmor)
            {
                __result = false;
            }
        }
    }

    // Track if assembling for LongerFullIdPatch below
    public class InAssemblePatch : ModulePatch
    {
        public static bool Assembling = false;

        protected override MethodBase GetTargetMethod()
        {
            return AccessTools.Method(typeof(WeaponAssembler), nameof(WeaponAssembler.AssembleAsync));
        }

        [PatchPrefix]
        public static void Prefix()
        {
            Assembling = true;
        }

        [PatchPostfix]
        public static void Postfix()
        {
            Assembling = false;
        }
    }

    // While assembling, change Slot.FullId to also append the parent's slot ID, to disambiguate
    public class LongerFullIdPatch : ModulePatch
    {
        protected override MethodBase GetTargetMethod()
        {
            return AccessTools.Property(typeof(Slot), nameof(Slot.FullId)).GetMethod;
        }

        [PatchPrefix]
        public static bool Prefix(Slot __instance, ref string __result)
        {
            if (!InAssemblePatch.Assembling)
            {
                return true;
            }

            __result = FullSlotPath(__instance);

            return false;
        }
    }

    // Builds a full slot/parent path up to the weapon, for a truly unique name
    private static string FullSlotPath(Slot slot)
    {
        string fullId = $"{slot.ID} in {slot.ParentItem.TemplateId}";

        if (slot.ParentItem is Weapon)
        {
            return fullId;
        }

        if (slot.ParentItem.Parent?.Container is Slot parentSlot)
        {
            return $"{fullId} in {FullSlotPath(parentSlot)}";
        }

        return fullId;
    }

    // Whether the settings allow any part of this weapon (or loose weapon part) to be modified, beyond what the game normally allows
    public static bool CanFullyModify(Item item, ItemController itemController)
    {
        return CanFullyModify(item, itemController, out _);
    }

    // error is only set if there's a more specific reason than being in raid
    private static bool CanFullyModify(Item item, ItemController itemController, out InventoryError error)
    {
        error = null;

        Item rootItem = item?.GetRootItemNotEquipment();
        if (rootItem is not Weapon && rootItem is not Mod)
        {
            return false;
        }

        if (itemController is not InventoryController inventoryController)
        {
            return false;
        }

        bool equipped = inventoryController.IsItemEquipped(rootItem);
        if (!Plugin.InRaid())
        {
            return equipped && Settings.ModifyEquippedWeapons.Value;
        }

        // Never touch the vital parts of equipped weapons in raid
        if (equipped)
        {
            error = Settings.ModifyRaidWeapons.Value != ModRaidWeapon.Never ? new EquippedWeaponError() : null;
            return false;
        }

        switch (Settings.ModifyRaidWeapons.Value)
        {
            case ModRaidWeapon.Always:
                return true;
            case ModRaidWeapon.WithTool:
                if (inventoryController.Inventory.Equipment.GetAllItems().Any(i => i.Template.IsChildOf(MultitoolTypeId)))
                {
                    return true;
                }

                error = new NotModdableWithoutMultitoolError(item);
                return false;
            default:
                return false;
        }
    }

    private class EquippedWeaponError : InventoryError
    {
        public EquippedWeaponError() : base(ClassInjector.DerivedConstructorPointer<EquippedWeaponError>())
        {
            ClassInjector.DerivedConstructorBody(this);
            ClassInjector.InvokeBaseConstructor<InventoryError>(this);
        }

        public EquippedWeaponError(IntPtr ptr) : base(ptr) { }

        public override string ToString()
        {
            return "Can't modify equipped weapon in raid";
        }

        public override string GetLocalizedDescription()
        {
            return "You can't edit equipped weapon".Localized();
        }
    }
}