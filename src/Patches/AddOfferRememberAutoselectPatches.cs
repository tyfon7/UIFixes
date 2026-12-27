using System.Reflection;
using EFT.UI;
using EFT.UI.Ragfair;
using HarmonyLib;
using SPTushonka.Reflection.Patching;

namespace UIFixes;

public static class AddOfferRememberAutoselectPatches
{
    public static void Enable()
    {
        Plugin.TryEnable(new RememberAutoselectPatch());
        Plugin.TryEnable(new RestoreAutoselectPatch());
    }

    public class RememberAutoselectPatch : ModulePatch
    {
        protected override MethodBase GetTargetMethod()
        {
            return AccessTools.PropertySetter(typeof(AddOfferWindow), nameof(AddOfferWindow._autoSelectSimilar));
        }

        [PatchPostfix]
        public static void Postfix(AddOfferWindow __instance)
        {
            if (!Settings.RememberAutoselectSimilar.Value)
            {
                return;
            }

            var toggle = __instance._autoSelectSimilar;
            if (toggle == null)
            {
                return;
            }

            Settings.LastAutoselectSimilar.Value = toggle.CurrentValue();
        }
    }

    public class RestoreAutoselectPatch : ModulePatch
    {
        protected override MethodBase GetTargetMethod()
        {
            return AccessTools.Method(typeof(AddOfferWindow), nameof(AddOfferWindow.Awake));
        }

        [PatchPrefix]
        public static void Prefix(AddOfferWindow __instance)
        {
            if (Settings.RememberAutoselectSimilar.Value)
            {
                __instance._autoSelectSimilar.UpdateValue(Settings.LastAutoselectSimilar.Value);
            }
        }
    }
}