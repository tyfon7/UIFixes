using System.Reflection;
using EFT.InventoryLogic;
using EFT.UI;
using HarmonyLib;
using SPTushonka.Reflection.Patching;

namespace UIFixes;

public static class RevolverPatches
{
    public static ModulePatch[] Enable()
    {
        ModulePatch[] patches = [
            new DisablePresetPatch()
        ];

        foreach (var patch in patches)
        {
            patch.Enable();
        }

        return patches;
    }

    // Presets fundamentally don't know how to apply to cylinders and I ain't doing that
    public class DisablePresetPatch : ModulePatch
    {
        protected override MethodBase GetTargetMethod()
        {
            return AccessTools.Method(typeof(ItemContextInteractionsSwitcher), nameof(ItemContextInteractionsSwitcher.IsActive));
        }

        [PatchPostfix]
        public static void Postfix(ItemContextInteractionsSwitcher __instance, EItemInfoButton button, ref bool __result)
        {
            if (button == EItemInfoButton.ApplyMagPreset && __instance.Weapon is Revolver)
            {
                __result = false;
            }
        }
    }
}