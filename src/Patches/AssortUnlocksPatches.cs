using System;
using System.Collections.Generic;
using System.Reflection;
using System.Threading.Tasks;
using EFT;
using EFT.UI;
using EFT.UI.Ragfair;
using HarmonyLib;
using Newtonsoft.Json;
using SPTushonka.Common.Http;
using SPTushonka.Reflection.Patching;

namespace UIFixes;

public static class AssortUnlocksPatches
{
    public static ModulePatch[] Enable()
    {
        ModulePatch[] patches = [
            new AssortUnlocksPatch()
        ];

        foreach (var patch in patches)
        {
            patch.Enable();
        }

        return patches;
    }

    public class AssortUnlocksPatch : ModulePatch
    {
        private static bool Loading = false;
        private static Il2CppCollections.Dictionary<string, string> AssortUnlocks = null;

        protected override MethodBase GetTargetMethod()
        {
            return AccessTools.Method(typeof(OfferView), nameof(OfferView.AvailableOfferStatus));
        }

        [PatchPostfix]
        public static void Postfix(OfferView __instance)
        {
            if (!Settings.ShowRequiredQuest.Value)
            {
                return;
            }

            if (AssortUnlocks == null && !Loading)
            {
                Loading = true;

                Task<string> response = RequestHandler.GetJsonAsync("/uifixes/assortUnlocks");
                response.ContinueWith(task =>
                {
                    string json = task.Result;
                    if (!string.IsNullOrEmpty(json))
                    {
                        try
                        {
                            AssortUnlocks = JsonConvert.DeserializeObject<Il2CppCollections.Dictionary<string, string>>(json);
                        }
                        catch (Exception ex)
                        {
                            Logger.LogError(ex);
                        }
                    }

                    Loading = false;
                });
            }

            if (__instance.Offer.Locked)
            {
                if (AssortUnlocks != null && AssortUnlocks.TryGetValue(__instance.Offer.Item.Id, out string questName))
                {
                    __instance._hoverTooltipArea.SetMessageText(__instance._hoverTooltipArea.Message + " (" + questName.Localized() + ")", true);
                }
            }
        }
    }
}