using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using EFT;
using EFT.CameraControl;
using Il2CppInterop.Runtime.InteropTypes.Arrays;
using SPTushonka.Reflection.Patching;
using UnityEngine;

namespace UIFixes;

// The following fixes are copied from Fika, and are only run if Fika isn't present (since Fika does these already)
public static class VariableScopeFixPatches
{
    public static void Enable()
    {
        if (!Plugin.FikaPresent() && Settings.VariableScopeFix.Value)
        {
            new FirearmsUpdateModsPatch().Enable();
            new FirearmsValidateScopeSmoothZoomPatch().Enable();
            new PlayerCameraLateUpdatePatch().Enable();
        }
    }

    public class FirearmsUpdateModsPatch : ModulePatch
    {
        protected override MethodBase GetTargetMethod()
        {
            return typeof(Firearms).GetMethod(nameof(Firearms.UpdateModsVisualControllers));
        }

        [PatchPrefix]
        public static bool Prefix(Firearms __instance)
        {
            if (__instance.Player != null && !__instance.Player.IsYourPlayer)
            {
                __instance._tacticalComboVisualControllers = ToIl2CppArray(__instance._weaponHierarchy.GetComponentsInChildren<TacticalComboVisualController>(false));
                __instance._sightModVisualControllers = ToIl2CppArray(__instance._weaponHierarchy.GetComponentsInChildren<SightModVisualControllers>(false));
                __instance._launcherViauslControllers = ToIl2CppArray(__instance._weaponHierarchy.GetComponentsInChildren<LauncherViauslController>(false));
                __instance._bipodViewController = __instance._weaponHierarchy.GetComponentsInChildren<BipodViewController>(false).FirstOrDefault();

                return false;
            }

            return true;
        }

        private static Il2CppReferenceArray<T> ToIl2CppArray<T>(IEnumerable<T> items) where T : Object
        {
            return items.ToIl2CppReferenceArray();
        }
    }

    public class FirearmsValidateScopeSmoothZoomPatch : ModulePatch
    {
        protected override MethodBase GetTargetMethod()
        {
            return typeof(Firearms).GetMethod(nameof(Firearms.ValidateScopeSmoothZoomUpdate));
        }

        [PatchPrefix]
        public static bool Prefix(Firearms __instance)
        {
            return __instance.Player == null || __instance.Player.IsYourPlayer;
        }
    }

    public class PlayerCameraLateUpdatePatch : ModulePatch
    {
        protected override MethodBase GetTargetMethod()
        {
            return typeof(PlayerCameraController).GetMethod(nameof(PlayerCameraController.LateUpdate));
        }

        [PatchPrefix]
        public static bool Prefix(PlayerCameraController __instance)
        {
            return __instance.Player == null || __instance.Player.IsYourPlayer;
        }
    }
}
