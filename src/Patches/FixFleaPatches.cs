using System;
using System.Linq;
using System.Reflection;
using System.Threading.Tasks;
using EFT.HandBook;
using EFT.UI;
using EFT.UI.Ragfair;
using HarmonyLib;
using SPTushonka.Reflection.Patching;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace UIFixes;

public static class FixFleaPatches
{
    private static Il2CppTasks.Task SearchFilterTask;

    public static ModulePatch[] Enable()
    {
        ModulePatch[] patches = [
            new OfferViewTweaksPatch(),

            new SearchFilterPatch(),
            new SearchPatch(),
            new SearchKeyPatch(),
            new SearchKeyHandbookPatch()
        ];

        foreach (var patch in patches)
        {
            patch.Enable();
        }

        return patches;
    }

    public class OfferViewTweaksPatch : ModulePatch
    {
        protected override MethodBase GetTargetMethod()
        {
            return AccessTools.Method(typeof(OfferView), nameof(OfferView.Awake));
        }

        [PatchPostfix]
        public static void Postfix(OfferView __instance)
        {
            // Intercept clicks on the actions area
            var blocker = __instance.transform.Find("Actions").gameObject.GetOrAddComponent<Button>();
            blocker.transition = Selectable.Transition.None;

            // But enable clicks specifically on the minimize button
            var minimizeButton = __instance.transform.Find("Actions/MinimizeButton").gameObject.GetOrAddComponent<Button>();
            minimizeButton.onClick.AddListener(() => __instance.OnPointerClick(null));

            // Stop expiration clock from dancing around
            var timeLeft = __instance._expirationTimePanel.transform.Find("TimeLeft").GetComponent<HorizontalLayoutGroup>();
            timeLeft.childControlWidth = false;
        }
    }

    public class SearchFilterPatch : ModulePatch
    {
        protected override MethodBase GetTargetMethod()
        {
            return AccessTools.Method(typeof(BrowseCategoriesPanel), nameof(BrowseCategoriesPanel.Filter));
        }

        [PatchPostfix]
        public static void Postfix(Il2CppTasks.Task __result)
        {
            SearchFilterTask = __result;
        }
    }

    public class SearchPatch : ModulePatch
    {
        protected override MethodBase GetTargetMethod()
        {
            return AccessTools.Method(typeof(RagfairCategoriesPanel), nameof(RagfairCategoriesPanel.FindById));
        }

        [PatchPrefix]
        public static bool Prefix(RagfairCategoriesPanel __instance, string arg)
        {
            if (!Settings.ClearFiltersOnSearch.Value)
            {
                return true;
            }

            if (arg.StartsWith("#") || __instance.Ragfair == null || __instance.ViewListType != EViewListType.AllOffers)
            {
                return true;
            }

            if (SearchFilterTask != null && !SearchFilterTask.IsCompleted)
            {
                Action<Il2CppTasks.Task> onContinue = t => DoSearch(__instance);
                SearchFilterTask.ContinueWith(onContinue, Il2CppTasks.TaskScheduler.FromCurrentSynchronizationContext());
                return true;
            }

            if (__instance.FilteredNodes.Values.Sum(node => node.Count) > 0)
            {
                return true;
            }

            DoSearch(__instance);
            return false;
        }

        private static void DoSearch(RagfairCategoriesPanel panel)
        {
            if (panel.FilteredNodes.Values.Sum(node => node.Count) > 0)
            {
                return;
            }

            panel.Ragfair.CancellableFilters.Clear();

            FilterRule filterRule = panel.Ragfair.GetPreferredRule(EViewListType.AllOffers);
            filterRule.HandbookId = string.Empty;

            panel.Ragfair.AddSearchesInRule(filterRule, true);
        }
    }

    public class SearchKeyPatch : ModulePatch
    {
        protected override MethodBase GetTargetMethod()
        {
            return AccessTools.Method(typeof(RagfairCategoriesPanel), nameof(RagfairCategoriesPanel.Awake));
        }

        [PatchPostfix]
        public static void Postfix(RagfairCategoriesPanel __instance)
        {
            __instance.SearchInputField.GetOrAddComponent<SearchKeyListener>();
        }
    }

    // Have to target HandbookCategoriesPanel specifically because even though it inherits from BrowseCategoriesPanel,
    // BSG couldn't be bothered to call base.Awake()
    public class SearchKeyHandbookPatch : ModulePatch
    {
        protected override MethodBase GetTargetMethod()
        {
            return AccessTools.Method(typeof(HandbookCategoriesPanel), nameof(HandbookCategoriesPanel.Awake));
        }

        [PatchPostfix]
        public static void Postfix(HandbookCategoriesPanel __instance)
        {
            __instance.SearchInputField.GetOrAddComponent<SearchKeyListener>();
        }
    }
}