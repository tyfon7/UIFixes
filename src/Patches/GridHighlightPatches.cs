using System.Reflection;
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
    public static ModulePatch[] Enable()
    {
        ModulePatch[] patches = [
            new NoFitOutlinePatch(),
            new HideNoFitOutlinePatch(),
            new SilencePixelPerfectSpriteScalerPatch()
       ];

        foreach (var patch in patches)
        {
            patch.Enable();
        }

        return patches;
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

            borderRect.anchoredPosition = new Vector2(minX * 63, -minY * 63);
            borderRect.sizeDelta = new Vector2((maxX - minX) * 63, (maxY - minY) * 63);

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
            return AccessTools.Method(typeof(GridView), nameof(GridView.DisableHighlight));
        }

        [PatchPostfix]
        public static void Postfix(GridView __instance)
        {
            var border = __instance.transform.Find("NoFitBorder");
            if (border == null)
            {
                return;
            }

            border.gameObject.SetActive(false);
        }
    }

    public class SilencePixelPerfectSpriteScalerPatch : ModulePatch
    {
        protected override MethodBase GetTargetMethod()
        {
            return AccessTools.Method(typeof(PixelPerfectSpriteScaler), nameof(PixelPerfectSpriteScaler.Awake));
        }

        // Completely reimplementing to remove a chatty log error
        [PatchPrefix]
        public static bool Prefix(PixelPerfectSpriteScaler __instance)
        {
            // base.Awake(); // Doesn't do anything anyway
            __instance._image = __instance.gameObject.GetComponent<Image>();
            __instance._rectTransform = __instance.gameObject.GetComponent<RectTransform>();
            __instance._defaultOffsetMin = __instance._rectTransform.offsetMin;
            __instance._defaultOffsetMax = __instance._rectTransform.offsetMax;
            Vector2 anchorMin = __instance._rectTransform.anchorMin;
            Vector2 anchorMax = __instance._rectTransform.anchorMax;
            bool flag = __instance._sidesToScale.HasFlag(PixelPerfectSpriteScaler.EScaleSide.Top) && !anchorMax.y.ApproxEquals(1f);
            bool flag2 = __instance._sidesToScale.HasFlag(PixelPerfectSpriteScaler.EScaleSide.Left) && !anchorMin.x.ApproxEquals(0f);
            bool flag3 = __instance._sidesToScale.HasFlag(PixelPerfectSpriteScaler.EScaleSide.Bottom) && !anchorMin.y.ApproxEquals(0f);
            bool flag4 = __instance._sidesToScale.HasFlag(PixelPerfectSpriteScaler.EScaleSide.Right) && !anchorMax.x.ApproxEquals(1f);
            if (flag || flag2 || flag3 || flag4)
            {
                __instance.enabled = false;
                // Debug.LogError("PixelPerfectSpriteScaler is placed on a wrong Image " + __instance.gameObject.name + "\n" + __instance.GetFullPath());
            }

            return false;
        }
    }
}