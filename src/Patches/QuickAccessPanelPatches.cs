using System.Reflection;
using Bsg.GameSettings;
using Comfort.Common;
using EFT.InputSystem;
using EFT.InventoryLogic;
using EFT.Settings;
using EFT.Settings.Control;
using EFT.UI;
using EFT.UI.DragAndDrop;
using EFT.UI.Settings;
using HarmonyLib;
using SPTushonka.Reflection.Patching;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace UIFixes;

public static class QuickAccessPanelPatches
{
    public static void Enable()
    {
        new BoundItemViewTextPatch().Enable();
        new BoundSlotViewTextPatch().Enable();
        new FastAccessGrenadeItemViewTextPatch().Enable();
        new BindPanelTextPatch().Enable();
        new RotationPatch().Enable();

        new FixVisibilityPatch().Enable();
        new TranslateCommandHackPatch().Enable();
        new LeaveHideoutPatch().Enable();
    }

    // Shorten the keybind on the quickbar
    public class BoundItemViewTextPatch : ModulePatch
    {
        protected override MethodBase GetTargetMethod()
        {
            return AccessTools.Method(typeof(BoundItemView), nameof(BoundItemView.Show));
        }

        [PatchPostfix]
        public static void Postfix(BoundItemView __instance, ItemUiContext itemUiContext)
        {
            if (__instance.HotKey == null || __instance.HotKey.text == null)
            {
                return;
            }

            ApplyWeaponBindName(__instance.HotKey, __instance.BoundIndex);
            var bindPanel = __instance.HotKey.transform.parent.gameObject;
            ShortenText(bindPanel, __instance.HotKey, itemUiContext);
        }
    }

    public class BoundSlotViewTextPatch : ModulePatch
    {
        protected override MethodBase GetTargetMethod()
        {
            return AccessTools.Method(typeof(BoundSlotView), nameof(BoundSlotView.Show));
        }

        [PatchPostfix]
        public static void Postfix(BoundSlotView __instance, ItemUiContext itemUiContext)
        {
            if (__instance.HotKey == null || __instance.HotKey.text == null)
            {
                return;
            }

            ApplyWeaponBindName(__instance.HotKey, __instance.BoundIndex);
            var bindPanel = __instance.HotKey.transform.parent.gameObject;
            ShortenText(bindPanel, __instance.HotKey, itemUiContext);
        }
    }

    public class FastAccessGrenadeItemViewTextPatch : ModulePatch
    {
        protected override MethodBase GetTargetMethod()
        {
            return AccessTools.Method(typeof(FastAccessGrenadeItemView), nameof(FastAccessGrenadeItemView.Show));
        }

        [PatchPostfix]
        public static void Postfix(FastAccessGrenadeItemView __instance, ItemUiContext itemUiContext)
        {
            if (__instance.HotKey == null || __instance.HotKey.text == null)
            {
                return;
            }

            var bindPanel = __instance.HotKey.transform.parent.gameObject;
            ShortenText(bindPanel, __instance.HotKey, itemUiContext);
        }
    }

    // Shorten the quickbind on the equipment item itself
    public class BindPanelTextPatch : ModulePatch
    {
        protected override MethodBase GetTargetMethod()
        {
            return AccessTools.Method(typeof(BindPanel), nameof(BindPanel.Show));
        }

        [PatchPostfix]
        public static void Postfix(BindPanel __instance, EBoundItem slotName)
        {
            ApplyWeaponBindName(__instance._hotKey, slotName);
            // Required because there's some kind of late adjustment that screws with the offset
            ShortenText(__instance.gameObject, __instance._hotKey, ItemUiContext.Instance);
        }
    }

    private static void ApplyWeaponBindName(TextMeshProUGUI hotkey, EBoundItem boundItem)
    {
        if (hotkey == null)
        {
            return;
        }

        var settings = Singleton<SettingsManager>.Instance.Control.Settings;
        switch (boundItem)
        {
            case EBoundItem.Item1:
                hotkey.text = settings.GetKeyName(EGameKey.SecondaryWeapon, false);
                break;
            case EBoundItem.Item2:
                hotkey.text = settings.GetKeyName(EGameKey.PrimaryWeaponFirst, false);
                break;
            case EBoundItem.Item3:
                hotkey.text = settings.GetKeyName(EGameKey.PrimaryWeaponSecond, false);
                break;
        }
    }

    private static void ShortenText(GameObject bindPanel, TextMeshProUGUI hotkey, ItemUiContext itemUiContext)
    {
        if (hotkey == null || hotkey.text == null)
        {
            return;
        }

        if (Settings.ShortenKeyBinds.Value && hotkey.text.Length > 2 && hotkey.text != "...")
        {
            var originalText = hotkey.text;
            hotkey.text = "...";
            hotkey.fontSize = 22f;
            hotkey.margin = new(0f, 0f, 0f, 14f);

            var hoverTrigger = bindPanel.GetOrAddComponent<HoverTrigger>();
            hoverTrigger.OnHoverStart += _ =>
            {
                if (itemUiContext.Tooltip != null)
                {
                    itemUiContext.Tooltip.Show(originalText);
                }
            };

            hoverTrigger.OnHoverEnd += _ =>
            {
                if (itemUiContext.Tooltip != null)
                {
                    itemUiContext.Tooltip.Close();
                }
            };
        }
        else if (bindPanel.GetComponent<HoverTrigger>() is HoverTrigger hoverTrigger)
        {
            hotkey.fontSize = 14f;
            hotkey.margin = new(0f, 0f, 0f, 0f);
            UnityEngine.Object.Destroy(hoverTrigger);
        }
    }

    // Don't rotate items on the quickbar if they're already square
    public class RotationPatch : ModulePatch
    {
        protected override MethodBase GetTargetMethod()
        {
            return AccessTools.Method(typeof(QuickSlotItemView), nameof(QuickSlotItemView.UpdateScale));
        }

        [PatchPostfix]
        public static void Postfix(QuickSlotItemView __instance)
        {
            if (!__instance.IconScale.HasValue)
            {
                return;
            }

            // Still need to be scaled though!
            IntVec2 cellSize = __instance.Item.CalculateCellSize();
            if (cellSize.X == cellSize.Y)
            {
                Transform transform = __instance.MainImage.transform;
                transform.localRotation = Quaternion.identity;

                Vector3 size = __instance.MainImage.rectTransform.rect.size;
                Vector2 iconScale = __instance.IconScale.Value;
                float xScale = iconScale.x / Mathf.Abs(size.x);
                float yScale = iconScale.y / Mathf.Abs(size.y);
                transform.localScale = Vector3.one * Mathf.Min(xScale, yScale);
            }
        }
    }

    public class FixVisibilityPatch : ModulePatch
    {
        public static bool Ignorable = false;

        protected override MethodBase GetTargetMethod()
        {
            return AccessTools.Method(typeof(InventoryScreenQuickAccessPanel), nameof(InventoryScreenQuickAccessPanel.SetVisibility));
        }

        // This method is a mess. The visibility setting has to be ignored in some cases, respected in others
        // In most calls, visible=true must be followed regardless of setting preference, e.g. mag selection
        // When coming from translatecommand, which is when you hit a quickbind key, visible=true can be ignored if the setting is never
        // Ironically this is also the only time that autohide matters, since the other places will explicitly call hide
        // visible=false can always be ignored if setting is always
        [PatchPrefix]
        public static bool Prefix(InventoryScreenQuickAccessPanel __instance, bool visible)
        {
            GameSetting<EVisibilityMode> quickSlotsVisibility = Singleton<SettingsManager>.Instance.Game.Settings.QuickSlotsVisibility;

            bool shouldShow = visible && !__instance.IsDisabled;
            bool blocked = Ignorable && quickSlotsVisibility == EVisibilityMode.Never;

            if (shouldShow && !blocked)
            {
                bool autohide = Ignorable && quickSlotsVisibility == EVisibilityMode.Autohide;
                __instance.AnimatedShow(autohide);

            }
            else if (!shouldShow && quickSlotsVisibility != EVisibilityMode.Always)
            {
                __instance.AnimatedHide();
            }

            return false;
        }
    }

    public class TranslateCommandHackPatch : ModulePatch
    {
        protected override MethodBase GetTargetMethod()
        {
            return AccessTools.Method(typeof(InventoryScreenQuickAccessPanel), nameof(InventoryScreenQuickAccessPanel.TranslateCommand));
        }

        [PatchPrefix]
        public static void Prefix(ECommand command)
        {
            FixVisibilityPatch.Ignorable = QuickUseSelectorUtil.SlotBySelectCommandDictionary.ContainsKey(command);
        }

        [PatchPostfix]
        public static void Postfix()
        {
            FixVisibilityPatch.Ignorable = false;
        }
    }

    public class LeaveHideoutPatch : ModulePatch
    {
        protected override MethodBase GetTargetMethod()
        {
            return AccessTools.Method(typeof(EftBattleUIScreen.HideoutBattleUIScreenController), nameof(EftBattleUIScreen.HideoutBattleUIScreenController.CloseAction));
        }

        // Upon entering the hideout (in first person), the quickbar is disabled. BSG never re-enables it!
        [PatchPostfix]
        public static void Postfix(EftBattleUIScreen.HideoutBattleUIScreenController __instance)
        {
            __instance.OnShootingRangeStatus(true);
        }
    }
}