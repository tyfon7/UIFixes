using System.Reflection;
using EFT.UI;
using HarmonyLib;
using SPTushonka.Reflection.Patching;

namespace UIFixes;

public static class RememberRepairerPatches
{
    public static void Enable()
    {
        Plugin.TryEnable(new RememberRepairerPatch());
        Plugin.TryEnable(new DefaultMaxRepairPatch());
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
            __instance.R().UI.AddDisposable(__instance._tradersDropDown.OnValueChanged.Subscribe(Il2.Act<int>(index =>
            {
                Settings.LastRepairerIndex.Value = index;
            })));

            if (Settings.LastRepairerIndex.Value >= 0)
            {
                __instance._tradersDropDown.UpdateValue(Settings.LastRepairerIndex.Value);
            }
        }
    }

    public class DefaultMaxRepairPatch : ModulePatch
    {
        protected override MethodBase GetTargetMethod()
        {
            return AccessTools.Method(typeof(RepairerParametersPanel), nameof(RepairerParametersPanel.TraderSelected));
        }

        [PatchPostfix]
        public static void Postfix(RepairerParametersPanel __instance)
        {
            __instance._conditionSlider._Awake_b__28_0(); // like clicking >>, aka select max value
        }
    }
}