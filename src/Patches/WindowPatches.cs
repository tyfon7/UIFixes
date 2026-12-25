using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using EFT;
using EFT.Achievements;
using EFT.HealthSystem;
using EFT.InputSystem;
using EFT.InventoryLogic;
using EFT.Prestige;
using EFT.Quests;
using EFT.UI;
using HarmonyLib;
using SPTushonka.Reflection.Patching;
using SPTushonka.Reflection.Utils;
using UnityEngine;
using UnityEngine.UI;

namespace UIFixes;

public static class WindowPatches
{
    public static ModulePatch[] Enable()
    {
        ModulePatch[] patches = [
            new WindowOpenPatch(nameof(ItemUiContext.Inspect)),
            new WindowOpenPatch(nameof(ItemUiContext.OpenItem)), // grids
            new WindowClosePatch(),

            new InventoryShowPatch(),
            new InventoryClosePatch(),
            // TODO: Handle changing tabs in character screen?

            new KeepWindowOnScreenPatch(nameof(ItemUiContext.Inspect)),
            new KeepWindowOnScreenPatch(nameof(ItemUiContext.EditTag)),
            new KeepWindowOnScreenPatch(nameof(ItemUiContext.OpenInsuranceWindow)),
            new KeepWindowOnScreenPatch(nameof(ItemUiContext.OpenRepairWindow)),
            new KeepWindowOnScreenPatch(nameof(ItemUiContext.OpenItem)), // grids

            new KeepTopOnScreenPatch(),
        ];

        foreach (var patch in patches)
        {
            patch.Enable();
        }

        return patches;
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

    public class WindowClosePatch : ModulePatch
    {
        protected override MethodBase GetTargetMethod()
        {
            return AccessTools.Method(typeof(Window<>).MakeGenericType([typeof(WindowContext)]), nameof(Window<>.CloseAsync));
        }

        [PatchPostfix]
        public static void Postfix(Window<WindowContext> __instance)
        {
            WindowManager.Instance.OnClose(__instance);
        }
    }

    public class InventoryShowPatch : ModulePatch
    {
        protected override MethodBase GetTargetMethod()
        {
            return AccessTools.DeclaredMethod(
                typeof(InventoryScreen),
                nameof(InventoryScreen.Show),
                [typeof(IHealthController), typeof(InventoryController), typeof(QuestController), typeof(AchievementsController), typeof(PrestigeController), typeof(CompoundItem), typeof(EInventoryTab), typeof(IEftSession), typeof(ItemContext), typeof(bool)]);
        }

        [PatchPostfix]
        public static void Postfix(InventoryScreen __instance)
        {
            // Only restore windows out of raid
            if (Plugin.InRaid())
            {
                WindowManager.Instance.Clear();
                return;
            }

            Action restore = () =>
            {
                Plugin.Instance.Log.LogInfo("Trying to restore windows");
                WindowManager.Instance.RestoreWindows(__instance._itemContext);
            };

            __instance.WaitOneFrame(restore);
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
            Plugin.Instance.Log.LogInfo("Saving windows");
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
}