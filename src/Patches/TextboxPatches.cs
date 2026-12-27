using System.Reflection;
using EFT.InputSystem;
using HarmonyLib;
using SPTushonka.Reflection.Patching;
using UnityEngine;

namespace UIFixes;

public static class TextboxPatches
{
    public static ModulePatch[] Enable()
    {
        ModulePatch[] patches = [
            new SuppressAlphanumericCommandsPatch()
       ];

        foreach (var patch in patches)
        {
            patch.Enable();
        }

        return patches;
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

            var array = InputManager.UpdateInputMatrix.Cast<Il2CppSystem.Array>();
            __instance.Press = array.GetValue(0, (int)__instance.Press).Unbox<EKeyPress>();

            //__instance.Press = InputManager.UpdateInputMatrix[0, (int)__instance.Press];
            return false;
        }
    }
}