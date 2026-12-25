using System.Reflection;
using EFT;
using EFT.Builds;
using EFT.InventoryLogic;
using EFT.UI.Builds;
using HarmonyLib;
using SPTushonka.Reflection.Patching;

namespace UIFixes;

public static class MagPresetsPatches
{
    public static ModulePatch[] Enable()
    {
        ModulePatch[] patches = [
            new LoadMagPresetsPatch(),
            new RequirePresetNamePatch()
        ];

        foreach (var patch in patches)
        {
            patch.Enable();
        }

        return patches;
    }

    public class LoadMagPresetsPatch : ModulePatch
    {
        protected override MethodBase GetTargetMethod()
        {
            return AccessTools.Method(typeof(MagPreset), nameof(MagPreset.GetUserContainers));
        }

        // This method returns a list of places to search for ammo. For whatever reason, it only looks
        // in equipment if stash + sorting table are not present. 
        // Can't just add equipment because that includes equipped slots and it likes to pull the chambered bullet out of equipped guns
        [PatchPostfix]
        public static void Postfix(Inventory inventory, Il2CppCollections.List<CompoundItem> __result)
        {
            if (!__result.Contains(inventory.Equipment))
            {
                var vest = inventory.Equipment.GetSlot(EquipmentSlot.TacticalVest);
                if (vest.ContainedItem is CompoundItem vestCompoundItem)
                {
                    __result.Add(vestCompoundItem);
                }

                var pockets = inventory.Equipment.GetSlot(EquipmentSlot.Pockets);
                if (pockets.ContainedItem is CompoundItem pocketsCompoundItem)
                {
                    __result.Add(pocketsCompoundItem);
                }

                var backpack = inventory.Equipment.GetSlot(EquipmentSlot.Backpack);
                if (backpack.ContainedItem is CompoundItem backpackCompoundItem)
                {
                    __result.Add(backpackCompoundItem);
                }

                var secureContainer = inventory.Equipment.GetSlot(EquipmentSlot.SecuredContainer);
                if (secureContainer.ContainedItem is CompoundItem secureContainerCompoundItem)
                {
                    __result.Add(secureContainerCompoundItem);
                }
            }
        }
    }

    // Disable the save button until you give the preset a name
    public class RequirePresetNamePatch : ModulePatch
    {
        protected override MethodBase GetTargetMethod()
        {
            return AccessTools.Method(typeof(MagPresetsWindow), nameof(MagPresetsWindow.UpdateButtonsState));
        }

        [PatchPostfix]
        public static void Postfix(MagPresetsWindow __instance)
        {
            if (string.IsNullOrEmpty(__instance._presetEditor.PresetName))
            {
                string tooltip = __instance._saveButton._tooltip;
                string nameRequiredError = "<color=red>" + "MagPreset/SetNameWindowPlaceholder".Localized() + "</color>";
                int index = tooltip.IndexOf("MagPreset/Tooltip/HasNoChanges".Localized());
                if (index >= 0)
                {
                    tooltip = tooltip.Insert(index, nameRequiredError + "\n");
                }
                else
                {
                    tooltip += nameRequiredError;
                }

                __instance._saveButton.SetAvailability(false, tooltip);
            }
        }
    }
}