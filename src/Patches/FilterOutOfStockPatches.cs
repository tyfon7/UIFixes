using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using Comfort.Common;
using EFT;
using EFT.InventoryLogic;
using EFT.UI;
using EFT.UI.DragAndDrop;
using HarmonyLib;
using Il2CppInterop.Runtime;
using Il2CppInterop.Runtime.InteropTypes.Arrays;
using SPTushonka.Reflection.Il2Cpp;
using SPTushonka.Reflection.Patching;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace UIFixes;

public static class FilterOutOfStockPatches
{
    private static GameObject OutOfStockPanel;

    public static ModulePatch[] Enable()
    {
        ModulePatch[] patches = [
            new CreateButtonPatch(),
            new ShowButtonPatch(),

            new FilterPanelPatch()
        ];

        foreach (var patch in patches)
        {
            patch.Enable();
        }

        return patches;
    }

    public class CreateButtonPatch : ModulePatch
    {
        protected override MethodBase GetTargetMethod()
        {
            return AccessTools.Method(typeof(TraderDealScreen), nameof(TraderDealScreen.Awake));
        }

        [PatchPostfix]
        public static void Postfix(TraderDealScreen __instance)
        {
            OutOfStockPanel = new GameObject("OutOfStockPanel", [Il2CppType.Of<RectTransform>()]);
            OutOfStockPanel.transform.SetParent(__instance.transform.Find("Left Person/Possessions Grid"), false);
            OutOfStockPanel.transform.SetAsLastSibling();
            OutOfStockPanel.SetActive(true);

            RectTransform panelTranform = OutOfStockPanel.RectTransform();
            panelTranform.pivot = new Vector2(1f, 1f);
            panelTranform.anchorMin = panelTranform.anchorMax = new Vector2(1f, 0f);
            panelTranform.anchoredPosition = new Vector2(0f, 0f);
            panelTranform.sizeDelta = new Vector2(200, 30);

            HorizontalLayoutGroup layoutGroup = OutOfStockPanel.AddComponent<HorizontalLayoutGroup>();
            layoutGroup.childForceExpandHeight = layoutGroup.childForceExpandWidth = false;
            layoutGroup.childControlHeight = false;
            layoutGroup.childControlWidth = true;
            layoutGroup.childAlignment = TextAnchor.MiddleRight;

            Image checkbox = UnityEngine.Object.Instantiate(__instance.transform.Find("TradeControll/Tabs/FillButton/Default/Icon_Box").GetComponent<Image>(), OutOfStockPanel.transform, false);
            checkbox.RectTransform().sizeDelta = new Vector2(20f, 20f);
            checkbox.preserveAspect = true;
            Image check = UnityEngine.Object.Instantiate(__instance.transform.Find("TradeControll/Tabs/FillButton/Checkmark").GetComponent<Image>(), checkbox.transform, false);
            check.RectTransform().anchoredPosition = new Vector2(-2f, 0f);
            check.RectTransform().sizeDelta = new Vector2(13f, 12f);
            check.gameObject.SetActive(Settings.ShowOutOfStock.Value);

            LocalizedText text = UnityEngine.Object.Instantiate(__instance._updateAssort.transform.Find("TextWhite").GetComponent<LocalizedText>(), OutOfStockPanel.transform, false);
            text._stringCase = EStringCase.Upper;
            text.LocalizationKey = "OUT OF STOCK";

            TextMeshProUGUI textMesh = text.GetComponent<TextMeshProUGUI>();
            textMesh.enableAutoSizing = false;
            textMesh.fontSize = 14f;

            Image background = OutOfStockPanel.AddComponent<Image>();
            background.color = Color.clear;

            Button button = OutOfStockPanel.AddComponent<Button>();
            button.navigation = new Navigation() { mode = Navigation.Mode.None };
            button.onClick.AddListener(() =>
            {
                Settings.ShowOutOfStock.Value = !Settings.ShowOutOfStock.Value;
                check.gameObject.SetActive(Settings.ShowOutOfStock.Value);

                Singleton<GUISounds>.Instance.PlayUISound(EUISoundType.ButtonOver);
                __instance._traderGridView.ApplyFilterAndRefresh(); // Refreshes the grid
                __instance._traderGridView.InvokeFilterChanged(); // Resets scrolling position, which has the necessary side effect of refreshing what the scrollview is masking
            });
        }
    }

    public class ShowButtonPatch : ModulePatch
    {
        protected override MethodBase GetTargetMethod()
        {
            return AccessTools.Method(typeof(TraderDealScreen), nameof(TraderDealScreen.Show));
        }

        [PatchPostfix]
        public static void Postfix()
        {
            OutOfStockPanel.SetActive(Settings.ShowOutOfStockCheckbox.Value);
        }
    }

    public class FilterPanelPatch : ModulePatch
    {
        protected override MethodBase GetTargetMethod()
        {
            return AccessTools.DeclaredMethod(typeof(HandbookFilterPanel), nameof(HandbookFilterPanel.GetFilteredItems));
        }

        [PatchPostfix]
        public static void Postfix(ref Il2CppCollections.IEnumerable<Item> __result)
        {
            if (Settings.ShowOutOfStock.Value)
            {
                return;
            }

            __result = __result.Where(item => item.StackObjectsCount > 0).ToIl2CppList();
        }
    }
}