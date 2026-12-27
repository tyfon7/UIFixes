using System;
using System.Collections.Generic;
using System.Reflection;
using System.Text.Json;
using System.Threading.Tasks;
using EFT;
using EFT.UI;
using EFT.UI.Ragfair;
using HarmonyLib;
using SPTushonka.Common.Http;
using SPTushonka.Reflection.Patching;

namespace UIFixes;

public class AssortUnlocksPatch : ModulePatch
{
    private static bool Loading = false;
    private static Dictionary<string, string> AssortUnlocks = null;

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
                        AssortUnlocks = JsonSerializer.Deserialize<Dictionary<string, string>>(json);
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
                var tooltip = __instance._hoverTooltipArea;
                tooltip.SetMessageText(tooltip.Message + " (" + questName.Localized() + ")", true);
            }
        }
    }
}
