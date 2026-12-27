using System;
using System.Linq;
using System.Reflection;
using EFT.UI;
using HarmonyLib;
using SPTushonka.Reflection.Patching;
using UnityEngine;

namespace UIFixes;

public static class CursorPatches
{
    public static void Enable()
    {
        Plugin.TryEnable(new UnlockCursorPatch());
    }

    public class UnlockCursorPatch : ModulePatch
    {
        private static readonly FullScreenMode[] WindowedModes = [FullScreenMode.Windowed, FullScreenMode.MaximizedWindow, FullScreenMode.FullScreenWindow];

        protected override MethodBase GetTargetMethod()
        {
            return AccessTools.Method(typeof(CursorSwitcher), nameof(CursorSwitcher.SetCursorLockMode));
        }

        [PatchPrefix]
        public static bool Prefix(bool cursorVisible, FullScreenMode fullscreenMode)
        {
            Cursor.lockState = cursorVisible ?
                Settings.UnlockCursor.Value && WindowedModes.Contains(fullscreenMode) ? CursorLockMode.None : CursorLockMode.Confined :
                CursorLockMode.Locked;

            CursorSwitcher.LockModeChangedField?.Invoke();

            return false;
        }
    }
}