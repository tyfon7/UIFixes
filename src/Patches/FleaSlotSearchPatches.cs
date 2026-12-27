using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Text.Json;
using System.Threading.Tasks;
using Comfort.Common;
using EFT;
using EFT.HandBook;
using EFT.UI.Ragfair;
using HarmonyLib;
using Il2CppInterop.Runtime.InteropTypes.Arrays;
using SPTushonka.Common.Http;
using SPTushonka.Reflection.Patching;

namespace UIFixes;

public static class FleaSlotSearchPatches
{
    public static void Enable()
    {
        Plugin.TryEnable(new HandbookWorkaroundPatch());
        Plugin.TryEnable(new LinkedSlotSearchPatch());
        Plugin.TryEnable(new MyOffersPatch());
    }

    // Ragfair search strings are round-tripped through the handbook, so keeping the added suffix requires these shenanigans
    public class HandbookWorkaroundPatch : ModulePatch
    {
        protected override MethodBase GetTargetMethod()
        {
            return AccessTools.Method(typeof(RagFair), nameof(RagFair.SetSearches));
        }

        [PatchPrefix]
        public static void Prefix(RagFair __instance, Il2CppReferenceArray<RagfairSearch> searches, ref string __state)
        {
            if (!Settings.EnableSlotSearch.Value || searches == null)
            {
                return;
            }

            RagfairSearch search = null;
            int searchIndex = -1;
            for (int i = 0; i < searches.Length; i++)
            {
                var candidate = searches[i];
                if (candidate != null && candidate.Type == EFilterType.LinkedSearch && candidate.StringValue.Contains(":"))
                {
                    search = candidate;
                    searchIndex = i;
                    break;
                }
            }

            if (search != null)
            {
                __state = search.StringValue.Split(':')[0];
                HandbookNode node = __instance._handbook[__state];
                if (node != null)
                {
                    // If the id is in the handbook (any mod slots on actual items), 
                    // fake out the id so the filter is generated with the slot suffix
                    node.Data.Id = search.StringValue;
                }
                else
                {
                    // If the id is not, like equipment slots, inject a dummy node
                    HandbookData dummyData = new()
                    {
                        Id = search.StringValue
                    };
                    HandbookNode dummyNode = new()
                    {
                        Data = dummyData,
                        IsDummy = true
                    };
                    __instance._handbook.StructuredItems.AddVirtual(__state, dummyNode);
                }
                searches[searchIndex] = new(EFilterType.LinkedSearch, __state, search.Add);
            }
        }

        [PatchPostfix]
        public static void Postfix(RagFair __instance, ref string __state)
        {
            if (!Settings.EnableSlotSearch.Value)
            {
                return;
            }

            if (__state != null)
            {
                HandbookNode node = __instance._handbook[__state];
                if (node.IsDummy)
                {
                    // We injected this dummy node, remove it
                    __instance._handbook.StructuredItems.RemoveVirtual(__state);
                }
                else
                {
                    // Restore the Id back to its normal value
                    node.Data.Id = __state;
                }
            }
        }
    }

    // I'm not even trying to make this pretty. Just copied from session implementation
    public class LinkedSlotSearchPatch : ModulePatch
    {
        protected override MethodBase GetTargetMethod()
        {
            return AccessTools.DeclaredMethod(typeof(EftClientBackendSession), nameof(EftClientBackendSession.GetOffers));
        }

        [PatchPrefix]
        public static bool Prefix(ref Il2CppSystem.Threading.Tasks.Task<Result<OffersList>> __result, int page, int limit, int sortType, bool direction, int currency, int priceFrom, int priceTo, int quantityFrom, int quantityTo, int conditionFrom, int conditionTo, bool oneHourExpiration, bool removeBartering, int offerOwnerType, bool onlyFunctional, string handbookId, string linkedSearchId, string neededSearchId, Il2CppSystem.Collections.Generic.Dictionary<string, int> buildItems, int buildCount, bool updateOfferCount)
        {
            if (string.IsNullOrEmpty(linkedSearchId) || !linkedSearchId.Contains(":"))
            {
                return true;
            }

            __result = FetchLinkedOffers(page, limit, sortType, direction, currency, priceFrom, priceTo, quantityFrom, quantityTo, conditionFrom, conditionTo, oneHourExpiration, removeBartering, offerOwnerType, onlyFunctional, handbookId, linkedSearchId, neededSearchId, buildItems, buildCount, updateOfferCount).ToIl2Cpp();
            return false;
        }

        private static async Task<Result<OffersList>> FetchLinkedOffers(int page, int limit, int sortType, bool direction, int currency, int priceFrom, int priceTo, int quantityFrom, int quantityTo, int conditionFrom, int conditionTo, bool oneHourExpiration, bool removeBartering, int offerOwnerType, bool onlyFunctional, string handbookId, string linkedSearchId, string neededSearchId, Il2CppSystem.Collections.Generic.Dictionary<string, int> buildItems, int buildCount, bool updateOfferCount)
        {
            var managedBuildItems = new Dictionary<string, int>();
            if (buildItems != null)
            {
                foreach (var pair in buildItems)
                {
                    managedBuildItems[pair.Key] = pair.Value;
                }
            }

            var payload = new Dictionary<string, object>
            {
                ["page"] = page,
                ["limit"] = limit,
                ["sortType"] = sortType,
                ["sortDirection"] = direction ? 1 : 0,
                ["currency"] = currency,
                ["priceFrom"] = priceFrom,
                ["priceTo"] = priceTo,
                ["quantityFrom"] = quantityFrom,
                ["quantityTo"] = quantityTo,
                ["conditionFrom"] = conditionFrom,
                ["conditionTo"] = conditionTo,
                ["oneHourExpiration"] = oneHourExpiration,
                ["removeBartering"] = removeBartering,
                ["offerOwnerType"] = offerOwnerType,
                ["onlyFunctional"] = onlyFunctional,
                ["updateOffers"] = updateOfferCount,
                ["handbookId"] = handbookId,
                ["linkedSearchId"] = linkedSearchId,
                ["neededSearchId"] = neededSearchId,
                ["buildItems"] = managedBuildItems,
                ["buildCount"] = buildCount
            };

            string json = await RequestHandler.PostJsonAsync("/uifixes/ragfair/find", JsonSerializer.Serialize(payload));
            OffersList offers = json.ParseJsonTo<OffersList>(null);
            Result<OffersList> result = default;
            result.Value = offers;
            return result;
        }
    }

    // In normal flows, displaying my offers will clear filters
    // After adding an offer, this method gets called without doing that, which would be harmless except for my linked search id
    // But can't just force the filters to clear since you might be on the normal ragfair page
    // So just don't do this at all unless you're on the my offers page
    public class MyOffersPatch : ModulePatch
    {
        protected override MethodBase GetTargetMethod()
        {
            return AccessTools.Method(typeof(RagFair), nameof(RagFair.FilterMyOffers));
        }

        [PatchPrefix]
        public static bool Prefix(RagFair __instance)
        {
            return __instance.FilterRule.ViewListType == EViewListType.MyOffers;
        }
    }
}