using System.Linq;
using System.Reflection;
using System.Threading.Tasks;
using EFT;
using EFT.HandBook;
using EFT.UI;
using EFT.UI.Ragfair;
using HarmonyLib;
using SPTushonka.Reflection.Il2Cpp;
using SPTushonka.Reflection.Patching;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace UIFixes;

public static class FixFleaPatches
{
    private static Task SearchFilterTask;

    public static void Enable()
    {
        // These are anal AF
        new DoNotToggleOnMouseOverPatch().Enable();
        new ToggleOnOpenPatch().Enable();
        new DropdownHeightPatch().Enable();

        new OfferViewTweaksPatch().Enable();

        new SearchFilterPatch().Enable();
        new SearchPatch().Enable();
        new SearchKeyPatch().Enable();
        new SearchKeyRagfairPatch().Enable();
        new SearchKeyHandbookPatch().Enable();
    }

    // The chevrons on categories change direction at the wrong times
    public class DoNotToggleOnMouseOverPatch : ModulePatch
    {
        protected override MethodBase GetTargetMethod()
        {
            return AccessTools.DeclaredMethod(typeof(NodeBaseView), nameof(NodeBaseView.PointerEnterHandler));
        }

        [PatchPostfix]
        public static void Postfix(NodeBaseView __instance)
        {
            if (__instance is not CategoryView category || category._categoryOpen)
            {
                return;
            }

            category._toggleImage.sprite = category._closeSprite;
        }
    }

    public class ToggleOnOpenPatch : ModulePatch
    {
        protected override MethodBase GetTargetMethod()
        {
            return AccessTools.Method(typeof(CategoryView), nameof(CategoryView.OpenCategory));
        }

        [PatchPostfix]
        public static void Postfix(CategoryView __instance)
        {
            if (__instance._categoryOpen)
            {
                __instance._toggleImage.sprite = __instance._openSprite;
            }
        }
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
        public static void Postfix(Il2CppSystem.Threading.Tasks.Task __result)
        {
            SearchFilterTask = __result.AsManaged();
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
                SearchFilterTask.ContinueWith(t => DoSearch(__instance), TaskScheduler.FromCurrentSynchronizationContext());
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
            return AccessTools.Method(typeof(BrowseCategoriesPanel), nameof(BrowseCategoriesPanel.Show));
        }

        [PatchPostfix]
        public static void Postfix(BrowseCategoriesPanel __instance)
        {
            __instance.SearchInputField.GetOrAddComponent<SearchKeyListener>();
        }
    }

    public class SearchKeyRagfairPatch : ModulePatch
    {
        protected override MethodBase GetTargetMethod()
        {
            return AccessTools.Method(typeof(RagfairCategoriesPanel), nameof(RagfairCategoriesPanel.Show), [
                typeof(string),
                typeof(RagFair),
                typeof(Handbook),
                typeof(HandbookNodes),
                typeof(HandbookNodes),
                typeof(HandbookNodes),
                typeof(SimpleContextMenu),
                typeof(EViewListType),
                typeof(EWindowType),
                typeof(Il2CppSystem.Action<NodeBaseView, string>),
                typeof(Il2CppSystem.Action<NodeBaseView, string>),
                typeof(Il2CppSystem.Action<string>)
            ]);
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
            return AccessTools.Method(typeof(HandbookCategoriesPanel), nameof(HandbookCategoriesPanel.Show), [
                typeof(RagFair),
                typeof(Handbook),
                typeof(HandbookNodes),
                typeof(HandbookNodes),
                typeof(ItemUiContext),
                typeof(Il2CppSystem.Action<NodeBaseView, string>),
                typeof(Profile)
            ]);
        }

        [PatchPostfix]
        public static void Postfix(HandbookCategoriesPanel __instance)
        {
            __instance.SearchInputField.GetOrAddComponent<SearchKeyListener>();
        }
    }

    public class DropdownHeightPatch : ModulePatch
    {
        protected override MethodBase GetTargetMethod()
        {
            return AccessTools.DeclaredMethod(typeof(DropDownBox), nameof(DropDownBox.Show));
        }

        [PatchPostfix]
        public static void Postfix(DropDownBox __instance)
        {
            if (__instance._maxVisibleHeight == 120f)
            {
                __instance._maxVisibleHeight = 150f;
            }
        }
    }
}