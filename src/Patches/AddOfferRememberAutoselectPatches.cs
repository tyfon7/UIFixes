using System.Reflection;
using EFT.UI;
using EFT.UI.Ragfair;
using HarmonyLib;
using SPTushonka.Reflection.Patching;

namespace UIFixes;

public static class AddOfferRememberAutoselectPatches
{
    private static readonly string PlayerPrefKey = "UIFixes.AddOffer.AutoselectSimilar";

    public static void Enable()
    {
        new RestoreAutoselectPatch().Enable();

        Settings.RememberAutoselectSimilar.Subscribe(enabled =>
        {
            if (!enabled)
            {
                Prefs.DeleteKey(PlayerPrefKey);
            }
        });
    }

    public static class RememberAutoselectPatch
    {
        public static void Postfix(bool value)
        {
            if (Settings.RememberAutoselectSimilar.Value)
            {
                Prefs.SetInt(PlayerPrefKey, value ? 1 : 0);
            }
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
            if (Settings.RememberAutoselectSimilar.Value && Prefs.HasKey(PlayerPrefKey))
            {
                __instance._autoSelectSimilar.UpdateValue(Prefs.GetInt(PlayerPrefKey) == 1);
            }
        }

        [PatchPostfix]
        public static void Postfix(AddOfferWindow __instance)
        {
            __instance._autoSelectSimilar.onValueChanged.AddListener(RememberAutoselectPatch.Postfix);
        }
    }
}