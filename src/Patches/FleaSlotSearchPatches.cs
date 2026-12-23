using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Threading.Tasks;
using Comfort.Common;
using Diz.Utils;
using EFT;
using EFT.HandBook;
using EFT.UI.Ragfair;
using HarmonyLib;
using SPTushonka.Reflection.Patching;

namespace UIFixes;

public static class FleaSlotSearchPatches
{
    public static void Enable()
    {
        new HandbookWorkaroundPatch().Enable();
        new LinkedSlotSearchPatch().Enable();
        new MyOffersPatch().Enable();
    }

    // Ragfair search strings are round-tripped through the handbook, so keeping the added suffix requires these shenanigans
    public class HandbookWorkaroundPatch : ModulePatch
    {
        protected override MethodBase GetTargetMethod()
        {
            return AccessTools.Method(typeof(RagFair), nameof(RagFair.SetSearches));
        }

        [PatchPrefix]
        public static void Prefix(RagFair __instance, Il2CppInterop.Runtime.InteropTypes.Arrays.Il2CppReferenceArray<RagfairSearch> searches, ref string __state)
        {
            if (!Settings.EnableSlotSearch.Value)
            {
                return;
            }

            var search = searches.FirstOrDefault(s => s.Type == EFilterType.LinkedSearch && s.StringValue.Contains(":"));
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
                for (int i = 0; i < searches.Length; i++)
                {
                    if (searches[i] == search)
                    {
                        searches[i] = new(EFilterType.LinkedSearch, __state, search.Add);
                        break;
                    }
                }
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
        public static bool Prefix(EftClientBackendSession __instance, ref Il2CppSystem.Threading.Tasks.Task<Result<OffersList>> __result, int page, int limit, int sortType, bool direction, int currency, int priceFrom, int priceTo, int quantityFrom, int quantityTo, int conditionFrom, int conditionTo, bool oneHourExpiration, bool removeBartering, int offerOwnerType, bool onlyFunctional, string handbookId, string linkedSearchId, string neededSearchId, Il2CppSystem.Collections.Generic.Dictionary<string, int> buildItems, int buildCount, bool updateOfferCount)
        {
            if (string.IsNullOrEmpty(linkedSearchId) || !linkedSearchId.Contains(":"))
            {
                return true;
            }

            var completionSource = new Il2CppSystem.Threading.Tasks.TaskCompletionSource<Result<OffersList>>();

            __instance.Send<OffersList>(new SendRequest
            {
                Url = __instance._backendUrls.RagFair + "/uifixes/ragfair/find",
                ParseInBackground = true,
                Params = CreateFindParams(page, limit, sortType, direction, currency, priceFrom, priceTo, quantityFrom, quantityTo, conditionFrom, conditionTo, oneHourExpiration, removeBartering, offerOwnerType, onlyFunctional, handbookId, linkedSearchId, neededSearchId, buildItems, buildCount, updateOfferCount),
                Retries = new byte?(1)
            }, (Callback<OffersList>)(Action<Result<OffersList>>)(result => completionSource.SetFromRequestResult<Result<OffersList>>(result)));

            __result = completionSource.Task;

            return false;
        }

        private static Il2CppSystem.Collections.Generic.Dictionary<string, Il2CppSystem.Object> CreateFindParams(int page, int limit, int sortType, bool direction, int currency, int priceFrom, int priceTo, int quantityFrom, int quantityTo, int conditionFrom, int conditionTo, bool oneHourExpiration, bool removeBartering, int offerOwnerType, bool onlyFunctional, string handbookId, string linkedSearchId, string neededSearchId, Il2CppSystem.Collections.Generic.Dictionary<string, int> buildItems, int buildCount, bool updateOfferCount)
        {
            var parameters = new Il2CppSystem.Collections.Generic.Dictionary<string, Il2CppSystem.Object>();
            parameters["page"] = Box(page);
            parameters["limit"] = Box(limit);
            parameters["sortType"] = Box(sortType);
            parameters["sortDirection"] = Box(direction ? 1 : 0);
            parameters["currency"] = Box(currency);
            parameters["priceFrom"] = Box(priceFrom);
            parameters["priceTo"] = Box(priceTo);
            parameters["quantityFrom"] = Box(quantityFrom);
            parameters["quantityTo"] = Box(quantityTo);
            parameters["conditionFrom"] = Box(conditionFrom);
            parameters["conditionTo"] = Box(conditionTo);
            parameters["oneHourExpiration"] = Box(oneHourExpiration);
            parameters["removeBartering"] = Box(removeBartering);
            parameters["offerOwnerType"] = Box(offerOwnerType);
            parameters["onlyFunctional"] = Box(onlyFunctional);
            parameters["updateOfferCount"] = Box(updateOfferCount);
            parameters["handbookId"] = handbookId;
            parameters["linkedSearchId"] = linkedSearchId;
            parameters["neededSearchId"] = neededSearchId;
            parameters["buildItems"] = buildItems;
            parameters["buildCount"] = Box(buildCount);
            return parameters;
        }

        private static unsafe Il2CppSystem.Object Box(int value)
        {
            int local = value;
            System.IntPtr boxed = Il2CppInterop.Runtime.IL2CPP.il2cpp_value_box(Il2CppInterop.Runtime.Il2CppClassPointerStore<Il2CppSystem.Int32>.NativeClassPtr, (System.IntPtr)(&local));
            return new Il2CppSystem.Object(boxed);
        }

        private static unsafe Il2CppSystem.Object Box(bool value)
        {
            bool local = value;
            System.IntPtr boxed = Il2CppInterop.Runtime.IL2CPP.il2cpp_value_box(Il2CppInterop.Runtime.Il2CppClassPointerStore<Il2CppSystem.Boolean>.NativeClassPtr, (System.IntPtr)(&local));
            return new Il2CppSystem.Object(boxed);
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