using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Threading.Tasks;
using EFT.Builds;
using EFT.InventoryLogic;
using EFT.UI;
using HarmonyLib;
using Il2CppInterop.Runtime.InteropTypes.Arrays;
using SPTushonka.Reflection.Patching;
using SPTushonka.Reflection.Utils;
using UnityEngine;

namespace UIFixes;

public static class LoadMultipleMagazinesPatches
{
    private static Il2CppReferenceArray<ItemFilter> CombinedFilters;

    private static Il2CppReferenceArray<ItemFilter> CollectMultiSelectFilters()
    {
        var filters = new List<ItemFilter>();
        foreach (var itemContext in MultiSelect.SortedItemContexts())
        {
            if (itemContext.Item is not Magazine magazine || magazine.Cartridges?.Filters == null)
            {
                continue;
            }

            foreach (var filter in magazine.Cartridges.Filters)
            {
                filters.Add(filter);
            }
        }

        return new Il2CppReferenceArray<ItemFilter>(filters.ToArray());
    }

    public static void Enable()
    {
        Plugin.TryEnable(new FindCompatibleAmmoPatch());
        Plugin.TryEnable(new CheckItemFilterPatch());
        Plugin.TryEnable(new LoadAmmoPatch());
        Plugin.TryEnable(new FilterMagPresetsPatch());
        Plugin.TryEnable(new LoadPresetPatch());
    }

    public class FindCompatibleAmmoPatch : ModulePatch
    {
        protected override MethodBase GetTargetMethod()
        {
            return AccessTools.DeclaredMethod(
                typeof(ItemUiContext),
                nameof(ItemUiContext.FindCompatibleAmmo),
                [typeof(Magazine)]);
        }

        [PatchPrefix]
        public static void Prefix()
        {
            if (MultiSelect.Active)
            {
                CombinedFilters = CollectMultiSelectFilters();
            }
        }

        [PatchPostfix]
        public static void Postfix()
        {
            CombinedFilters = null;
        }
    }

    public class CheckItemFilterPatch : ModulePatch
    {
        protected override MethodBase GetTargetMethod()
        {
            return AccessTools.Method(typeof(ItemFilterExtension), nameof(ItemFilterExtension.CheckItem));
        }

        [PatchPrefix]
        public static void Prefix(ref Il2CppReferenceArray<ItemFilter> filters)
        {
            if (CombinedFilters == null)
            {
                return;
            }

            filters = CombinedFilters;
        }
    }

    public class LoadAmmoPatch : ModulePatch
    {
        protected override MethodBase GetTargetMethod()
        {
            return AccessTools.DeclaredMethod(typeof(LoadAmmoContextInteractions), nameof(LoadAmmoContextInteractions.LoadAmmo));
        }

        [PatchPrefix]
        public static bool Prefix(LoadAmmoContextInteractions __instance, string ammoTemplateId, ref Il2CppSystem.Threading.Tasks.Task __result)
        {
            if (!MultiSelect.Active)
            {
                return true;
            }

            __result = MultiSelect.LoadAmmoAll(__instance.UIContext, ammoTemplateId, false).ToIl2Cpp();
            return false;
        }
    }

    public class FilterMagPresetsPatch : ModulePatch
    {
        protected override MethodBase GetTargetMethod()
        {
            return AccessTools.Method(typeof(MagPresetContextInteractions), nameof(MagPresetContextInteractions.IsPresetCompatible));
        }

        [PatchPrefix]
        public static void Prefix()
        {
            if (MultiSelect.Active)
            {
                CombinedFilters = CollectMultiSelectFilters();
            }
        }

        [PatchPostfix]
        public static void Postfix()
        {
            CombinedFilters = null;
        }
    }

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

            if (Input.GetKey(KeyCode.LeftShift) || Input.GetKey(KeyCode.LeftShift) || Input.GetKey(KeyCode.LeftControl) || Input.GetKey(KeyCode.RightControl))
            {
                return true;
            }

            var magazines = MultiSelect.SortedItemContexts().Select(itemContext => itemContext.Item).OfType<Magazine>();
            __instance._uiContext.ApplyMagPreset(preset, magazines.ToIl2CppList()).HandleExceptions();

            return false;
        }
    }
}