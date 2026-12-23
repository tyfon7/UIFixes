using System.Collections.Generic;
using System.Reflection;
using System.Reflection.Emit;
using Comfort.Common;
using EFT.InventoryLogic;
using EFT.UI;
using EFT.UI.DragAndDrop;
using HarmonyLib;
using SPTushonka.Reflection.Patching;
using UnityEngine;
using UnityEngine.UI;

namespace UIFixes;

public static class GridHighlightPatches
{
    public static void Enable()
    {
        new NoFitOutlinePatch().Enable();
        new HideNoFitOutlinePatch().Enable();
        new HideNoFitOutlineOnPreparePatch().Enable();
        new SilencePixelPerfectSpriteScalerPatch().Enable();
    }

    public class NoFitOutlinePatch : ModulePatch
    {
        private static GameObject Template;

        protected override MethodBase GetTargetMethod()
        {
            return AccessTools.Method(typeof(GridView), nameof(GridView.HighlightItemViewPosition));
        }

        [PatchPostfix]
        public static void PatchPostfix(GridView __instance, DragItemContext itemContext, bool preview)
        {
            if (!Settings.NoFitBorder.Value || preview)
            {
                return;
            }

            var border = __instance.transform.Find("NoFitBorder")?.gameObject;
            if (!__instance._highlightPanel.IsActive() || __instance._highlightPanel.color != GridView.InvalidOperationColor)
            {
                if (border != null)
                {
                    border.SetActive(false);
                }

                return;
            }

            if (border == null)
            {
                if (Template == null)
                {
                    Template = FindTemplate();
                    if (Template == null)
                    {
                        return;
                    }
                }

                border = UnityEngine.Object.Instantiate(Template, __instance.transform);
                border.name = "NoFitBorder";

                // Remove pixel perfect scaler, not needed
                var scaler = border.GetComponent<PixelPerfectSpriteScaler>();
                if (scaler != null)
                {
                    UnityEngine.Object.Destroy(scaler);
                }
            }

            IntVec2 xycellSizeStruct = itemContext.Item.CalculateRotatedSize(itemContext.ItemRotation);
            LocationInGrid locationInGrid = __instance.CalculateItemLocation(itemContext);
            float cellSize = Il2CppHelpers.CellSize;

            int minX = locationInGrid.x;
            int minY = locationInGrid.y;
            int maxX = minX + xycellSizeStruct.X;
            int maxY = minY + xycellSizeStruct.Y;

            if (minX >= 0 && minX <= __instance.Grid.GridWidth &&
                minY >= 0 && minY <= __instance.Grid.GridHeight &&
                maxX >= 0 && maxX <= __instance.Grid.GridWidth &&
                maxY >= 0 && maxY <= __instance.Grid.GridHeight)
            {
                border.SetActive(false);
                return;
            }

            var borderRect = border.RectTransform();
            borderRect.localScale = Vector3.one;
            borderRect.pivot = new Vector2(0f, 1f);
            borderRect.anchorMin = new Vector2(0f, 1f);
            borderRect.anchorMax = new Vector2(0f, 1f);
            borderRect.localPosition = Vector3.zero;

            borderRect.anchoredPosition = new Vector2(minX * cellSize, -minY * cellSize);
            borderRect.sizeDelta = new Vector2((maxX - minX) * cellSize, (maxY - minY) * cellSize);

            border.GetComponent<Image>().color = Color.red;
            border.gameObject.SetActive(true);
        }

        private static GameObject FindTemplate()
        {
            // Do this once to find a border to copy
            var someItemView = Singleton<CommonUI>.Instance.GetComponentInChildren<ItemView>();
            if (someItemView == null)
            {
                return null;
            }

            var border = someItemView.transform.Find("Border");
            if (border == null)
            {
                return null;
            }

            return border.gameObject;
        }
    }

    public class HideNoFitOutlinePatch : ModulePatch
    {
        protected override MethodBase GetTargetMethod()
        {
            // HideHighlightPanel shares a native body, so the postfix is skipped.
            // DisableHighlight has its own body and is what drag-end actually calls.
            return AccessTools.Method(typeof(GridView), nameof(GridView.DisableHighlight));
        }

        [PatchPostfix]
        public static void Postfix(GridView __instance)
        {
            HideNoFitOutline(__instance);
        }
    }

    public class HideNoFitOutlineOnPreparePatch : ModulePatch
    {
        protected override MethodBase GetTargetMethod()
        {
            return AccessTools.Method(typeof(GridView), "PrepareView");
        }

        [PatchPostfix]
        public static void Postfix(GridView __instance)
        {
            HideNoFitOutline(__instance);
        }
    }

    public static void HideNoFitOutline(GridView gridView)
    {
        if (gridView == null)
        {
            return;
        }

        var border = gridView.transform.Find("NoFitBorder");
        if (border != null)
        {
            border.gameObject.SetActive(false);
        }

        if (gridView._highlightPanel != null)
        {
            gridView._highlightPanel.gameObject.SetActive(false);
        }
    }

    public static void HideAllNoFitOutlines()
    {
        foreach (GridView gridView in Resources.FindObjectsOfTypeAll<GridView>())
        {
            HideNoFitOutline(gridView);
        }
    }

    public class SilencePixelPerfectSpriteScalerPatch : ModulePatch
    {
        protected override MethodBase GetTargetMethod()
        {
            return AccessTools.Method(typeof(PixelPerfectSpriteScaler), nameof(PixelPerfectSpriteScaler.Awake));
        }

        [PatchPrefix]
        public static bool Prefix(PixelPerfectSpriteScaler __instance)
        {
            __instance._image = __instance.GetComponent<UnityEngine.UI.Image>();
            __instance._rectTransform = __instance.GetComponent<RectTransform>();
            return false;
        }
    }
}