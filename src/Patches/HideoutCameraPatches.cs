using System.Reflection;
using Comfort.Common;
using EFT.Hideout;
using EFT.UI;
using EFT.UI.Screens;
using HarmonyLib;
using SPTushonka.Reflection.Patching;
using UnityEngine;

namespace UIFixes;

public static class HideoutCameraPatches
{
    public static ModulePatch[] Enable()
    {
        ModulePatch[] patches = [
            new HideoutCameraPatch(),
            new HideoutZoomPatch()
        ];

        foreach (var patch in patches)
        {
            patch.Enable();
        }

        return patches;
    }

    // They fixed edge scrolling and panning, but they forgot rotate!
    public class HideoutCameraPatch : ModulePatch
    {
        protected override MethodBase GetTargetMethod()
        {
            return AccessTools.Method(typeof(HideoutCameraController), nameof(HideoutCameraController.LateUpdate));
        }

        [PatchPrefix]
        public static bool Prefix(HideoutCameraController __instance)
        {
            return !__instance.AreaSelected &&
                EftScreenManager.Instance?.CurrentScreenController?.ScreenType is EEftScreenType.Hideout &&
                !Singleton<CommonUI>.Instance.ChatScreen.gameObject.activeInHierarchy;
        }
    }

    // Stop hideout zoom from the mousewheel when the mouse is on another screen
    public class HideoutZoomPatch : ModulePatch
    {
        protected override MethodBase GetTargetMethod()
        {
            return AccessTools.Method(typeof(HideoutCameraController), nameof(HideoutCameraController.Zoom));
        }

        [PatchPrefix]
        public static bool Prefix()
        {
            // Unity reports the mouse position as on the edge when it leaves the game
            return Input.mousePosition.x > 0 && Input.mousePosition.y > 0 && Input.mousePosition.x < Screen.width && Input.mousePosition.y < Screen.height;
        }
    }
}