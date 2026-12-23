using System;
using System.Linq;
using System.Reflection;
using System.Threading.Tasks;
using EFT.Builds;
using EFT.InventoryLogic;
using EFT.UI;
using HarmonyLib;
using SPTushonka.Reflection.Patching;
using SPTushonka.Reflection.Utils;
using UnityEngine;

namespace UIFixes;

public static class LoadMultipleMagazinesPatches
{
    private static Il2CppInterop.Runtime.InteropTypes.Arrays.Il2CppReferenceArray<ItemFilter> CombinedFilters;

    public static void Enable()
    {
        new LoadMagContextInteractionsCtorPatch().Enable();
        new LoadBarrelContextInteractionsCtorPatch().Enable();
        new CheckItemFilterPatch().Enable();
        new LoadAmmoPatch().Enable();
        new FilterMagPresetsPatch().Enable();
        new LoadPresetPatch().Enable();
    }

    public static class FindCompatibleAmmoPatch
    {
        public static void Prefix()
        {
            if (MultiSelect.Active)
            {
                CombinedFilters = MultiSelect.SortedItemContexts()
                    .Select(itemContext => itemContext.Item)
                    .OfType<Magazine>()
                    .SelectMany(mag => mag.Cartridges.Filters)
                    .ToIl2CppReferenceArray();
            }
        }

        public static void Postfix()
        {
            CombinedFilters = null;
        }
    }

    public class LoadMagContextInteractionsCtorPatch : ModulePatch
    {
        protected override MethodBase GetTargetMethod()
        {
            return AccessTools.Constructor(typeof(LoadMagContextInteractions), [typeof(Magazine), typeof(ItemContext), typeof(ItemUiContext)]);
        }

        [PatchPrefix]
        public static void Prefix()
        {
            FindCompatibleAmmoPatch.Prefix();
        }

        [PatchPostfix]
        public static void Postfix()
        {
            FindCompatibleAmmoPatch.Postfix();
        }
    }

    public class LoadBarrelContextInteractionsCtorPatch : ModulePatch
    {
        protected override MethodBase GetTargetMethod()
        {
            return AccessTools.Constructor(typeof(LoadBarrelContextInteractions), [typeof(Weapon), typeof(ItemContext), typeof(ItemUiContext)]);
        }

        [PatchPrefix]
        public static void Prefix()
        {
            FindCompatibleAmmoPatch.Prefix();
        }

        [PatchPostfix]
        public static void Postfix()
        {
            FindCompatibleAmmoPatch.Postfix();
        }
    }

    public class CheckItemFilterPatch : ModulePatch
    {
        protected override MethodBase GetTargetMethod()
        {
            return AccessTools.Method(typeof(ItemFilterExtension), nameof(ItemFilterExtension.CheckItem));
        }

        [PatchPrefix]
        public static void Prefix(ref Il2CppInterop.Runtime.InteropTypes.Arrays.Il2CppReferenceArray<ItemFilter> filters)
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
            return AccessTools.Method(typeof(LoadMagContextInteractions), nameof(LoadMagContextInteractions.Load));
        }

        [PatchPrefix]
        public static bool Prefix(LoadMagContextInteractions __instance, string ammoTemplateId, ref Il2CppSystem.Threading.Tasks.Task __result)
        {
            if (!MultiSelect.Active)
            {
                return true;
            }

            __result = MultiSelect.LoadAmmoAll(__instance.UIContext, ammoTemplateId, false).ToIl2CppTask();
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
                CombinedFilters = MultiSelect.SortedItemContexts()
                    .Select(itemContext => itemContext.Item)
                    .OfType<Magazine>()
                    .SelectMany(mag => mag.Cartridges.Filters)
                    .ToIl2CppReferenceArray();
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