using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using Comfort.Common;
using EFT;
using EFT.Hideout;
using EFT.InventoryLogic;
using EFT.UI;
using EFT.UI.DragAndDrop;
using HarmonyLib;
using SPTushonka.Reflection.Il2Cpp;
using SPTushonka.Reflection.Patching;

namespace UIFixes;

public static class WishlistPatches
{
    private static bool InPatch = false;

    public static void Enable()
    {
        new AreaDatasPatch().Enable();
        new RequirementsPatch().Enable();

        // The following are all to prevent non-FIR items that are auto-wishlisted for FIR hideout requirements
        new ItemSpecificationWishlistPatch().Enable();
        new TraderPurchaseWishlistItemPatch().Enable();
        new GridItemViewWishlistPatch().Enable();
        new WishlistGridViewShowPatch().Enable();
    }

    public static class IsInWishlistPatch
    {
        public static Item ItemToCheck = null;

        private static bool? FiRRequired;

        private static bool IsFiRRequired()
        {
            if (!FiRRequired.HasValue)
            {
                var hideout = Singleton<HideoutRepresentation>.Instance;

                // Find the first ItemRequirement and assume all the others are the same
                foreach (var areaData in hideout?.AreaDatas ?? [])
                {
                    var stages = areaData?.Template?.Stages ?? [];
                    foreach (var stage in stages.Values)
                    {
                        foreach (var requirement in stage.Requirements ?? [])
                        {
                            // Not counting money, since that's never FIR
                            if (requirement is ItemRequirement itemRequirement && itemRequirement.Item is not Money)
                            {
                                FiRRequired = itemRequirement.IsSpawnedInSession;

                                Plugin.Instance.Logger.LogDebug($"UIFixes: Found item requirement with FiR = {FiRRequired.Value}");
                                return FiRRequired.Value;
                            }
                        }
                    }
                }

                Plugin.Instance.Logger.LogWarning("UIFixes: Failed to detect if hideout upgrades require FIR");
                FiRRequired = false; // False will cause the normal behavior, so fall back to that
            }

            return FiRRequired.Value;
        }

        public static bool ShouldHideNonFir(WishlistManager wishlist, Item item)
        {
            if (!Settings.AutoWishlistCheckFiR.Value || item == null || wishlist == null)
            {
                return false;
            }

            if (wishlist._userItems.ContainsKey(item.TemplateId))
            {
                return false;
            }

            bool inWishlist = wishlist.IsInWishlist(item.TemplateId, true, out EWishlistGroup group);

            if (!inWishlist || group != EWishlistGroup.Hideout)
            {
                return false;
            }

            return IsFiRRequired() && !item.SpawnedInSession;
        }
    }

    public class AreaDatasPatch : ModulePatch
    {
        protected override MethodBase GetTargetMethod()
        {
            return AccessTools.Property(typeof(HideoutRepresentation), nameof(HideoutRepresentation.AreaDatas)).GetMethod;
        }

        [PatchPostfix]
        public static void Postfix(ref Il2CppSystem.Collections.Generic.List<AreaData> __result)
        {
            if (!InPatch || Settings.AutoWishlistUpgrades.Value != AutoWishlistBehavior.Visible)
            {
                return;
            }

            __result = __result.Where(IsVisible).ToIl2CppList();
        }

        // This logic copied from AreaWorldPanel.SetInfo(), which determines if the area icon is rendered in the hideout world
        private static bool IsVisible(AreaData data)
        {
            InPatch = false; // In this particular level of hell, I have to disable the RequirementsPatch below so I can get the unfiltered requirements

            var areaRequirements = data.NextStage.Requirements.OfType<AreaRequirement>();

            bool visible = true;
            if (!areaRequirements.All(r => r.Fulfilled) && data.CurrentLevel < 1)
            {
                visible = false;
            }
            else
            {
                visible = data.Requirements.All(r => r.Fulfilled);
            }

            InPatch = true;

            return visible;
        }
    }

    public class RequirementsPatch : ModulePatch
    {
        protected override MethodBase GetTargetMethod()
        {
            return AccessTools.Method(typeof(RelatedRequirements), nameof(RelatedRequirements.GetEnumerator));
        }

        [PatchPostfix] // This is a postfix to avoid conflicting with HIP
        public static void Postfix(ref IEnumerator<Requirement> __result)
        {
            if (Settings.AutoWishlistUpgrades.Value == AutoWishlistBehavior.Normal || !InPatch)
            {
                return;
            }

            // The autowishlist feature will skip over the returned items if there is an unfulfilled area or rep requirement. Just remove all those
            __result = FilterNonItemRequirements(__result).GetEnumerator();
        }

        private static IEnumerable<Requirement> FilterNonItemRequirements(IEnumerator<Requirement> enumerator)
        {
            while (enumerator.MoveNext())
            {
                if (enumerator.Current is ItemRequirement)
                {
                    yield return enumerator.Current;
                }
            }
        }
    }

    public class ItemSpecificationWishlistPatch : ModulePatch
    {
        protected override MethodBase GetTargetMethod()
        {
            return AccessTools.Method(typeof(ItemSpecificationPanel), nameof(ItemSpecificationPanel.Show));
        }

        [PatchPrefix]
        public static void Prefix(ItemContext itemContext)
        {
            IsInWishlistPatch.ItemToCheck = itemContext.Item;
            InPatch = true;
        }

        [PatchPostfix]
        public static void Postfix(ItemSpecificationPanel __instance)
        {
            var item = IsInWishlistPatch.ItemToCheck;
            IsInWishlistPatch.ItemToCheck = null;
            InPatch = false;

            if (item != null && __instance._wishlistIcon != null && IsInWishlistPatch.ShouldHideNonFir(__instance._wishlist, item))
            {
                __instance._wishlistIcon.gameObject.SetActive(false);
            }
        }
    }

    public class TraderPurchaseWishlistItemPatch : ModulePatch
    {
        protected override MethodBase GetTargetMethod()
        {
            return AccessTools.Method(typeof(TraderDealScreen), nameof(TraderDealScreen.TryShowWishlistPurchaseNotification));
        }

        [PatchPrefix]
        public static bool Prefix(TraderDealScreen __instance, Item item)
        {
            IsInWishlistPatch.ItemToCheck = item;
            return !IsInWishlistPatch.ShouldHideNonFir(__instance._itemUiContext?.WishlistManager, item);
        }

        [PatchPostfix]
        public static void Postfix()
        {
            IsInWishlistPatch.ItemToCheck = null;
        }
    }

    public class GridItemViewWishlistPatch : ModulePatch
    {
        protected override MethodBase GetTargetMethod()
        {
            return AccessTools.Method(typeof(GridItemView), nameof(GridItemView.NewGridItemView));
        }

        [PatchPrefix]
        public static void Prefix(Item item)
        {
            IsInWishlistPatch.ItemToCheck = item;
            InPatch = true;
        }

        [PatchPostfix]
        public static void Postfix(GridItemView __instance)
        {
            var item = IsInWishlistPatch.ItemToCheck;
            IsInWishlistPatch.ItemToCheck = null;
            InPatch = false;

            if (item != null && __instance._wishlistView != null && IsInWishlistPatch.ShouldHideNonFir(__instance._wishlistManager, item))
            {
                __instance._wishlistView.gameObject.SetActive(false);
            }
        }
    }

    public class WishlistGridViewShowPatch : ModulePatch
    {
        protected override MethodBase GetTargetMethod()
        {
            return AccessTools.Method(typeof(UI.DragAndDrop.ItemViews.WishlistGridView), nameof(UI.DragAndDrop.ItemViews.WishlistGridView.Show));
        }

        [PatchPrefix]
        public static void Prefix()
        {
            InPatch = true;
        }

        [PatchPostfix]
        public static void Postfix(UI.DragAndDrop.ItemViews.WishlistGridView __instance, WishlistManager manager)
        {
            InPatch = false;
            var item = IsInWishlistPatch.ItemToCheck;
            if (item != null && IsInWishlistPatch.ShouldHideNonFir(manager, item))
            {
                __instance.gameObject.SetActive(false);
            }
        }
    }
}