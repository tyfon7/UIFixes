using System.Reflection;
using EFT.UI;
using HarmonyLib;
using SPTushonka.Reflection.Patching;

namespace UIFixes;

public static class RememberRepairerPatches
{
    public static ModulePatch[] Enable()
    {
        ModulePatch[] patches = [
            new RememberRepairerPatch()
        ];

        foreach (var patch in patches)
        {
            patch.Enable();
        }

        return patches;
    }

    public class RememberRepairerPatch : ModulePatch
    {
        protected override MethodBase GetTargetMethod()
        {
            return AccessTools.Method(typeof(RepairerParametersPanel), nameof(RepairerParametersPanel.Show));
        }

        [PatchPostfix]
        public static void Postfix(RepairerParametersPanel __instance)
        {
            __instance.UI.AddDisposable(__instance._tradersDropDown.OnValueChanged.Subscribe(index => Settings.LastRepairer.Value = index));

            if (Settings.LastRepairer.Value > -1)
            {
                __instance._tradersDropDown.UpdateValue(Settings.LastRepairer.Value);
            }
        }
    }
}