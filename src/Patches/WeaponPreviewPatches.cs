using System.Reflection;
using EFT.UI.WeaponModding;
using HarmonyLib;
using SPTushonka.Reflection.Patching;

namespace UIFixes;

public static class WeaponPreviewPatches
{
    public static void Enable()
    {
        Plugin.TryEnable(new WeaponPreviewCameraNearClipPatch());
    }

    public class WeaponPreviewCameraNearClipPatch : ModulePatch
    {
        protected override MethodBase GetTargetMethod()
        {
            return AccessTools.Method(typeof(WeaponPreview), nameof(WeaponPreview.SetupItemPreview));
        }

        [PatchPostfix]
        public static void Postfix(WeaponPreview __instance)
        {
            if (__instance.WeaponPreviewCamera != null)
            {
                __instance.WeaponPreviewCamera.nearClipPlane = 0.01f;
            }
        }
    }
}
