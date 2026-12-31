using System.Linq;
using System.Reflection;
using EFT.Builds;
using EFT.InventoryLogic;
using EFT.UI;
using HarmonyLib;
using Il2CppInterop.Runtime.InteropTypes.Arrays;
using SPTushonka.Reflection.Il2Cpp;
using SPTushonka.Reflection.Patching;
using UnityEngine;

namespace UIFixes;

public static class LoadMultipleMagazinesPatches
{
    // private static Il2CppReferenceArray<ItemFilter> CombinedFilters;

    public static ModulePatch[] Enable()
    {
        ModulePatch[] patches = [
            // new FindCompatibleAmmoPatch(),
            // new CheckItemFilterPatch(),
            new LoadAmmoPatch(),
            // new FilterMagPresetsPatch(),
            new LoadPresetPatch()
        ];

        foreach (var patch in patches)
        {
            patch.Enable();
        }

        return patches;
    }

    // public class FindCompatibleAmmoPatch : ModulePatch
    // {
    //     protected override MethodBase GetTargetMethod()
    //     {
    //         return AccessTools.Method(typeof(ItemUiContext), nameof(ItemUiContext.FindCompatibleAmmo), [typeof(Magazine)]);
    //     }

    //     [PatchPrefix]
    //     public static void Prefix()
    //     {
    //         if (MultiSelect.Active)
    //         {
    //             CombinedFilters = MultiSelect.SortedItems()
    //                 .Select(itemContext => itemContext.Item)
    //                 .OfType<Magazine>()
    //                 .SelectMany(mag => mag.Cartridges.Filters)
    //                 .ToArray();
    //         }
    //     }

    //     [PatchPostfix]
    //     public static void Postfix()
    //     {
    //         CombinedFilters = null;
    //     }
    // }

    // public class CheckItemFilterPatch : ModulePatch
    // {
    //     protected override MethodBase GetTargetMethod()
    //     {
    //         return AccessTools.Method(typeof(ItemFilterExtension), nameof(ItemFilterExtension.CheckItem));
    //     }

    //     [PatchPrefix]
    //     public static void Prefix(ref Il2CppReferenceArray<ItemFilter> filters)
    //     {
    //         if (CombinedFilters == null)
    //         {
    //             return;
    //         }

    //         filters = CombinedFilters;
    //     }
    // }

    public class LoadAmmoPatch : ModulePatch
    {
        protected override MethodBase GetTargetMethod()
        {
            return AccessTools.Method(typeof(LoadAmmoContextInteractions), nameof(LoadAmmoContextInteractions.LoadAmmo));
        }

        [PatchPrefix]
        public static bool Prefix(LoadAmmoContextInteractions __instance, string ammoTemplateId, ref Il2CppTasks.Task __result)
        {
            if (!MultiSelect.Active)
            {
                return true;
            }

            __result = MultiSelect.LoadAmmoAll(__instance.UIContext, ammoTemplateId, false);
            return false;
        }
    }

    // public class FilterMagPresetsPatch : ModulePatch
    // {
    //     protected override MethodBase GetTargetMethod()
    //     {
    //         return AccessTools.Method(typeof(MagPresetContextInteractions), nameof(MagPresetContextInteractions.IsPresetCompatible));
    //     }

    //     [PatchPrefix]
    //     public static void Prefix()
    //     {
    //         if (MultiSelect.Active)
    //         {
    //             CombinedFilters = MultiSelect.SortedItems()
    //                 .Select(itemContext => itemContext.Item)
    //                 .OfType<Magazine>()
    //                 .SelectMany(mag => mag.Cartridges.Filters)
    //                 .ToArray();
    //         }
    //     }

    //     [PatchPostfix]
    //     public static void Postfix()
    //     {
    //         CombinedFilters = null;
    //     }
    // }

    public class LoadPresetPatch : ModulePatch
    {
        protected override MethodBase GetTargetMethod()
        {
            return AccessTools.Method(typeof(MagPresetContextInteractions), nameof(MagPresetContextInteractions.PresetSelectHandler));
        }

        [PatchPrefix]
        public static bool Prefix(MagPresetContextInteractions __instance, MagPreset preset)
        {
            if (!MultiSelect.Active)
            {
                return true;
            }

            if (Input.GetKey(KeyCode.LeftShift) || Input.GetKey(KeyCode.RightShift) || Input.GetKey(KeyCode.LeftControl) || Input.GetKey(KeyCode.RightControl))
            {
                return true;
            }

            var magazines = MultiSelect.SortedItems().Select(itemContext => itemContext.Item).OfType<Magazine>().ToIl2CppList();
            __instance._uiContext.ApplyMagPreset(preset, magazines).HandleExceptions();

            return false;
        }
    }
}