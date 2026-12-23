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
                try
                {
                    if (task.IsFaulted)
                    {
                        Logger.LogError(task.Exception);
                        return;
                    }

                    string json = task.Result;
                    if (!String.IsNullOrEmpty(json))
                    {
                        AssortUnlocks = ParseUnlocks(json);
                    }
                }
                catch (Exception ex)
                {
                    Logger.LogError(ex);
                }
                finally
                {
                    Loading = false;
                }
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

    // Parse with managed System.Text.Json. The game's IL2CPP Newtonsoft types cannot be touched from the thread pool.
    private static Dictionary<string, string> ParseUnlocks(string json)
    {
        var unlocks = new Dictionary<string, string>();
        using JsonDocument document = JsonDocument.Parse(json);
        JsonElement root = document.RootElement;
        if (root.ValueKind == JsonValueKind.Object && root.TryGetProperty("data", out JsonElement data) && data.ValueKind == JsonValueKind.Object)
        {
            root = data;
        }

        if (root.ValueKind != JsonValueKind.Object)
        {
            return unlocks;
        }

        foreach (JsonProperty property in root.EnumerateObject())
        {
            unlocks[property.Name] = property.Value.ValueKind == JsonValueKind.String
                ? property.Value.GetString()
                : property.Value.ToString();
        }

        return unlocks;
    }
}
