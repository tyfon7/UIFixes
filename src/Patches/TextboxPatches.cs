using System.Reflection;
using EFT.InputSystem;
using HarmonyLib;
using Il2CppInterop.Runtime.InteropTypes;
using SPTushonka.Reflection.Patching;
using UnityEngine;

namespace UIFixes;

public static class TextboxPatches
{
    public static void Enable()
    {
        new SuppressAlphanumericCommandsPatch().Enable();
    }

    public class SuppressAlphanumericCommandsPatch : ModulePatch
    {
        protected override MethodBase GetTargetMethod()
        {
            return AccessTools.DeclaredMethod(typeof(InputKey), nameof(InputKey.Update));
        }

        [PatchPrefix]
        public static bool Prefix(InputKey __instance)
        {
            if (!Settings.SuppressKeybindsInTextbox.Value)
            {
                return true;
            }

            if (__instance.Key < KeyCode.Alpha0 || __instance.Key > KeyCode.Tilde)
            {
                return true;
            }

            if (!Plugin.TextboxActive())
            {
                return true;
            }

            var matrix = InputManager.UpdateInputMatrix.TryCast<Il2CppInterop.Runtime.InteropTypes.Arrays.Il2CppReferenceArray<Il2CppInterop.Runtime.InteropTypes.Arrays.Il2CppStructArray<ECommand>>>();
            if (matrix != null)
            {
                __instance.Press = (EKeyPress)matrix[0][(int)__instance.Press];
            }
            return false;
        }
    }
}