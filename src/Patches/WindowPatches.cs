using System;
using System.Collections;
using System.Threading.Tasks;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using EFT.InputSystem;
using EFT.InventoryLogic;
using EFT.UI;
using HarmonyLib;
using Il2CppInterop.Runtime.InteropTypes;
using SPTushonka.Reflection.Il2Cpp;
using SPTushonka.Reflection.Patching;
using SPTushonka.Reflection.Utils;
using UnityEngine;
using UnityEngine.UI;

namespace UIFixes;

public static class WindowPatches
{
    public static void Enable()
    {
        new WindowOpenPatch(nameof(ItemUiContext.Inspect)).Enable();
        new WindowOpenPatch(nameof(ItemUiContext.OpenItem)).Enable(); // grids
        new WindowCloseNotifyPatch(typeof(GridWindow)).Enable();
        new WindowCloseNotifyPatch(typeof(InfoWindow)).Enable();
        new WindowCloseNotifyPatch(typeof(RepairWindow)).Enable();
        new WindowCloseNotifyPatch(typeof(EditTagWindow)).Enable();
        new WindowCloseNotifyPatch(typeof(EFT.UI.Insurance.InsuranceWindow)).Enable();

        new InventoryShowPatch().Enable();
        new InventoryClosePatch().Enable();

        new KeepWindowOnScreenPatch(nameof(ItemUiContext.Inspect)).Enable();
        new KeepWindowOnScreenPatch(nameof(ItemUiContext.EditTag)).Enable();
        new KeepWindowOnScreenPatch(nameof(ItemUiContext.OpenInsuranceWindow)).Enable();
        new KeepWindowOnScreenPatch(nameof(ItemUiContext.OpenRepairWindow)).Enable();
        new KeepWindowOnScreenPatch(nameof(ItemUiContext.OpenItem)).Enable(); // grids

        new KeepTopOnScreenPatch().Enable();

        new BorderPrioritizedWindow().Enable();
    }

    public class WindowOpenPatch(string methodName) : ModulePatch
    {
        protected override MethodBase GetTargetMethod()
        {
            return AccessTools.Method(typeof(ItemUiContext), methodName);
        }

        [PatchPostfix]
        public static void Postfix(ItemUiContext __instance)
        {
            if (__instance._windows.LastOrDefault() is ItemUiContext.WindowData windowData)
            {
                WindowManager.Instance.OnOpen(windowData);
            }
        }
    }

    // CloseAsync is inlined, so notify from each window Close that still has its own body
    public class WindowCloseNotifyPatch(Type windowType) : ModulePatch
    {
        protected override MethodBase GetTargetMethod()
        {
            return AccessTools.DeclaredMethod(windowType, nameof(Window<WindowContext>.Close));
        }

        [PatchPostfix]
        public static void Postfix(Il2CppObjectBase __instance)
        {
            UIInputNode window = __instance.TryCast<UIInputNode>();
            if (window != null)
            {
                WindowManager.Instance.OnClose(window);
            }
        }
    }

    public class InventoryShowPatch : ModulePatch
    {
        protected override MethodBase GetTargetMethod()
        {
            return AccessTools.DeclaredMethod(typeof(InventoryScreen), nameof(InventoryScreen.Show), [
                typeof(EFT.HealthSystem.IHealthController),
                typeof(InventoryController),
                typeof(EFT.Quests.QuestController),
                typeof(EFT.Achievements.AchievementsController),
                typeof(EFT.Prestige.PrestigeController),
                typeof(CompoundItem),
                typeof(EInventoryTab),
                typeof(EFT.IEftSession),
                typeof(ItemContext),
                typeof(bool)
            ]);
        }

        [PatchPostfix]
        public static async void Postfix(InventoryScreen __instance)
        {
            // Only restore windows out of raid
            if (Plugin.InRaid())
            {
                WindowManager.Instance.Clear();
                return;
            }

            await Task.Yield();
            await Task.Yield();
            WindowManager.Instance.RestoreWindows(__instance._itemContext);
        }
    }

    public class InventoryClosePatch : ModulePatch
    {
        protected override MethodBase GetTargetMethod()
        {
            return AccessTools.DeclaredMethod(typeof(InventoryScreen), nameof(InventoryScreen.Close));
        }

        [PatchPrefix]
        public static void Prefix()
        {
            WindowManager.Instance.SaveWindows();
        }
    }

    public class KeepWindowOnScreenPatch(string methodName) : ModulePatch
    {
        protected override MethodBase GetTargetMethod()
        {
            return AccessTools.Method(typeof(ItemUiContext), methodName);
        }

        [PatchPostfix]
        public static void Postfix(ItemUiContext __instance)
        {
            if (__instance._children.LastOrDefault() is UIInputNode newWindow)
            {
                newWindow.CorrectPosition();
            }
        }
    }

    // Duplicates the function but specifically checks top only.
    // The existing code checks bottom before top, which prefers to keep bottom on screen
    // We want the top on the screen
    public class KeepTopOnScreenPatch : ModulePatch
    {
        protected override MethodBase GetTargetMethod()
        {
            return AccessTools.Method(
                typeof(RectTransformExtensions),
                nameof(RectTransformExtensions.CorrectPositionResolution),
                [typeof(RectTransform), typeof(RectTransform), typeof(MarginsRect)]);
        }

        [PatchPostfix]
        public static void Postfix(RectTransform transform, RectTransform referenceTransform, MarginsRect margins)
        {
            MarginsRect distanceToBorders = transform.GetDistanceToBorders(referenceTransform, margins);
            if (distanceToBorders.Top.Negative())
            {
                Vector2 vector = transform.position;
                vector.y += distanceToBorders.Top;
                Vector2 vector2 = transform.GetTopLeftToPivotDelta() * transform.lossyScale;
                Vector2 vector3 = vector + vector2;
                Vector2 vector4 = new((float)Math.Round(vector3.x), (float)Math.Round(vector3.y));
                transform.position = vector4 - vector2;
            }
        }
    }

    public class BorderPrioritizedWindow : ModulePatch
    {
        protected override MethodBase GetTargetMethod()
        {
            return AccessTools.Method(typeof(GridWindow), nameof(GridWindow.SetSelectedAsTargetVisual));
        }

        [PatchPostfix]
        public static void Postfix(GridWindow __instance, bool selected)
        {
            if (!Settings.HighlightPrioritizedWindowBorder.Value)
            {
                return;
            }

            // border is not normally changed so I couldn't find a cached property
            var border = __instance.transform.Find("Border")?.GetComponent<Image>();
            if (border == null)
            {
                return;
            }

            border.color = selected ? __instance._iconColorSelected : __instance._iconColorIdle;
        }
    }
}