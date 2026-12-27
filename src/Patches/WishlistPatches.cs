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
using SPTushonka.Reflection.Patching;

namespace UIFixes;

public static class WishlistPatches
{
    private static bool InPatch = false;

    public static void Enable()
    {
        Plugin.TryEnable(new IsInWishlistPatch());
        Plugin.TryEnable(new AreaDatasPatch());
        Plugin.TryEnable(new RequirementsPatch());

        // The following are all to prevent non-FIR items that are auto-wishlisted for FIR hideout requirements
        Plugin.TryEnable(new ItemSpecificationWishlistPatch());
        Plugin.TryEnable(new TraderPurchaseWishlistItemPatch());
        Plugin.TryEnable(new GridItemViewWishlistPatch());
    }

    public class IsInWishlistPatch : ModulePatch
    {
        public static Item ItemToCheck = null;

        private static bool? FiRRequired;

        protected override MethodBase GetTargetMethod()
        {
            return AccessTools.Method(typeof(WishlistManager), nameof(WishlistManager.IsInWishlist));
        }

        [PatchPrefix]
        public static void Prefix()
        {
            InPatch = true;
        }

        [PatchPostfix]
        public static void Postfix(WishlistManager __instance, ref EWishlistGroup group, ref bool __result)
        {
            InPatch = false;

            var itemToCheck = ItemToCheck;
            ItemToCheck = null;

            if (!Settings.AutoWishlistCheckFiR.Value || itemToCheck == null || group != EWishlistGroup.Hideout)
            {
                return;
            }

            // If its in this dictionary, it's manually wishlisted
            if (__instance._userItems.ContainsKey(itemToCheck.TemplateId))
            {
                return;
            }

            if (IsFiRRequired() && !itemToCheck.SpawnedInSession)
            {
                __result = false;
            }
        }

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

            var filtered = new Il2CppSystem.Collections.Generic.List<AreaData>();
            foreach (var data in __result)
            {
                if (IsVisible(data))
                {
                    filtered.Add(data);
                }
            }

            __result = filtered;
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
        public static void Postfix(ref Il2CppSystem.Collections.Generic.IEnumerator<Requirement> __result)
        {
            if (Settings.AutoWishlistUpgrades.Value == AutoWishlistBehavior.Normal || !InPatch)
            {
                return;
            }

            // The autowishlist feature will skip over the returned items if there is an unfulfilled area or rep requirement. Just remove all those
            var list = new Il2CppSystem.Collections.Generic.List<Requirement>();
            if (__result != null)
            {
                while (__result.MoveNext())
                {
                    if (__result.Current is ItemRequirement)
                    {
                        list.Add(__result.Current);
                    }
                }
            }

            __result = list.GetEnumerator();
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
        }

        [PatchPostfix]
        public static void Postfix()
        {
            IsInWishlistPatch.ItemToCheck = null;
        }
    }

    public class TraderPurchaseWishlistItemPatch : ModulePatch
    {
        protected override MethodBase GetTargetMethod()
        {
            return AccessTools.Method(typeof(TraderDealScreen), nameof(TraderDealScreen.TryShowWishlistPurchaseNotification));
        }

        [PatchPrefix]
        public static void Prefix(Item item)
        {
            IsInWishlistPatch.ItemToCheck = item;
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
        }

        [PatchPostfix]
        public static void Postfix()
        {
            IsInWishlistPatch.ItemToCheck = null;
        }
    }
}