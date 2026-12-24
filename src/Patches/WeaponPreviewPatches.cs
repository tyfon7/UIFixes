using System;
using System.Reflection;
using EFT.UI.WeaponModding;
using HarmonyLib;
using SPTushonka.Reflection.Patching;

namespace UIFixes;

public static class WeaponPreviewPatches
{
    public static ModulePatch[] Enable()
    {
        ModulePatch[] patches = [
            new WeaponPreviewCameraNearClipPatch()
        ];

        foreach (var patch in patches)
        {
            patch.Enable();
        }

        return patches;
    }

    public class WeaponPreviewCameraNearClipPatch : ModulePatch
    {
        protected override MethodBase GetTargetMethod()
        {
            // this is called when WeaponPreview is opened and fully initialized,
            // WeaponPreview is used both by weapon modding screen, edit build screen, and item overview
            return AccessTools.Method(typeof(WeaponPreview), nameof(WeaponPreview.SetupItemPreview));
        }

        [PatchPrefix]
        public static void Prefix(WeaponPreview __instance, ref Il2CppSystem.Action onLoadingFinished)
        {
            var originalOnLoadingFinished = onLoadingFinished;
            Action action = () =>
            {
                originalOnLoadingFinished?.Invoke();
                __instance._weaponPreviewCamera.nearClipPlane = 0.01f;
            };

            onLoadingFinished = action;
        }
    }
}
