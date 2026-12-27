using System.Linq;
using System.Reflection;
using EFT;
using EFT.CameraControl;
using HarmonyLib;
using Il2CppInterop.Runtime.InteropTypes.Arrays;
using SPTushonka.Reflection.Patching;

namespace UIFixes;

// Copied from Fika; only run if Fika isn't present (Fika does these already).
public static class VariableScopeFixPatches
{
    public static void Enable()
    {
        if (!Plugin.FikaPresent() && Settings.VariableScopeFix.Value)
        {
            Plugin.TryEnable(new FirearmsUpdateModsPatch());
            Plugin.TryEnable(new FirearmsValidateScopeSmoothZoomPatch());
            Plugin.TryEnable(new PlayerCameraLateUpdatePatch());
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
                __instance._tacticalComboVisualControllers = new Il2CppReferenceArray<TacticalComboVisualController>(__instance._weaponHierarchy.GetComponentsInChildrenActiveIgnoreFirstLevel<TacticalComboVisualController>().ToArray());
                __instance._sightModVisualControllers = new Il2CppReferenceArray<SightModVisualControllers>(__instance._weaponHierarchy.GetComponentsInChildrenActiveIgnoreFirstLevel<SightModVisualControllers>().ToArray());
                __instance._launcherViauslControllers = new Il2CppReferenceArray<LauncherViauslController>(__instance._weaponHierarchy.GetComponentsInChildrenActiveIgnoreFirstLevel<LauncherViauslController>().ToArray());
                __instance._bipodViewController = __instance._weaponHierarchy.GetComponentsInChildrenActiveIgnoreFirstLevel<BipodViewController>().FirstOrDefault();

                return false;
            }

            return true;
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

    // 4.1 transpiler truncated PlayerCameraController.LateUpdate after the first ~11 IL instructions
    // (skipping the rest of the optic camera work for non-local issues). Prefix equivalent: skip LateUpdate
    // for anyone who is not the local player. OpticRetrice.UpdateTransform is gone in 1.3.5 (type missing;
    // ScopeReticle is data-only).
    public class PlayerCameraLateUpdatePatch : ModulePatch
    {
        protected override MethodBase GetTargetMethod()
        {
            return typeof(PlayerCameraController).GetMethod(nameof(PlayerCameraController.LateUpdate));
        }

        [PatchPrefix]
        public static bool Prefix(PlayerCameraController __instance)
        {
            var player = __instance.Player;
            if (player != null && !player.IsYourPlayer)
            {
                return false;
            }

            return true;
        }
    }
}
