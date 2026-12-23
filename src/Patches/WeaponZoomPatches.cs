using System.Reflection;
using Comfort.Common;
using EFT;
using EFT.UI;
using EFT.UI.WeaponModding;
using HarmonyLib;
using SPTushonka.Reflection.Patching;
using UnityEngine.EventSystems;

namespace UIFixes;

public static class WeaponZoomPatches
{
    public static ModulePatch[] Enable()
    {
        ModulePatch[] patches = [
            new EditBuildScreenZoomPatch(),
            new WeaponModdingScreenZoomPatch(),

            new NoInventoryZoomPatch()
        ];

        foreach (var patch in patches)
        {
            patch.Enable();
        }

        return patches;
    }

    public class EditBuildScreenZoomPatch : ModulePatch
    {
        protected override MethodBase GetTargetMethod()
        {
            return AccessTools.Method(typeof(EditBuildScreen), nameof(EditBuildScreen.Awake));
        }

        [PatchPrefix]
        public static void Prefix(EditBuildScreen __instance)
        {
            var scrollTrigger = __instance.gameObject.AddComponent<ScrollTrigger>();
            scrollTrigger.OnOnScroll += eventData =>
            {
                if (!Settings.WeaponZoomScroll.Value)
                {
                    return;
                }

                if (__instance._weaponPreview != null && __instance != null)
                {
                    __instance._weaponPreview.Zoom(eventData.scrollDelta.y * 0.12f);
                    __instance.UpdatePositions();
                }
            };
        }
    }

    public class WeaponModdingScreenZoomPatch : ModulePatch
    {
        protected override MethodBase GetTargetMethod()
        {
            return AccessTools.Method(typeof(WeaponModdingScreen), nameof(WeaponModdingScreen.Awake));
        }

        [PatchPrefix]
        public static void Prefix(WeaponModdingScreen __instance)
        {
            if (!Settings.WeaponZoomScroll.Value)
            {
                return;
            }

            var scrollTrigger = __instance.gameObject.AddComponent<ScrollTrigger>();
            scrollTrigger.OnOnScroll += eventData =>
            {
                if (__instance._weaponPreview != null && __instance != null)
                {
                    __instance._weaponPreview.Zoom(eventData.scrollDelta.y * 0.12f);
                    __instance.UpdatePositions();
                }
            };
        }
    }

    public class NoInventoryZoomPatch : ModulePatch
    {
        protected override MethodBase GetTargetMethod()
        {
            return AccessTools.Method(typeof(ScopeZoomHandler), nameof(ScopeZoomHandler.Update));
        }

        [PatchPrefix]
        public static bool Prefix()
        {
            if (!Settings.PreventScopeZoomFromInventory.Value)
            {
                return true;
            }

            Player player = Singleton<GameWorld>.Instance?.MainPlayer;
            return player == null || !player.IsInventoryOpened;
        }
    }
}