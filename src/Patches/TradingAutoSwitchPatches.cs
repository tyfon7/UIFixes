using System;
using System.Linq;
using System.Reflection;
using Comfort.Common;
using EFT.Trading;
using EFT.UI;
using EFT.UI.DragAndDrop;
using HarmonyLib;
using SPTushonka.Reflection.Patching;
using UnityEngine;
using UnityEngine.EventSystems;
using static EFT.UI.TraderScreensGroup;
using static EFT.UI.TradingScreen;

namespace UIFixes;

public static class TradingAutoSwitchPatches
{
    private static Tab BuyTab;
    private static Tab SellTab;

    public static void Enable()
    {
        Plugin.TryEnable(new GetBuySellTabsPatch());
        Plugin.TryEnable(new SwitchOnClickPatch());
        Plugin.TryEnable(new RefreshOnSwitchPatch());

        Plugin.TryEnable(new RestoreTraderPatch());
        Plugin.TryEnable(new RestoreTabPatch());
        Plugin.TryEnable(new RememberTraderAndTabPatch());
    }

    // Get references to the buy/sell tabs
    public class GetBuySellTabsPatch : ModulePatch
    {
        protected override MethodBase GetTargetMethod()
        {
            return AccessTools.Method(typeof(TraderDealScreen), nameof(TraderDealScreen.Show));
        }

        [PatchPostfix]
        public static void Postfix(TraderDealScreen __instance)
        {
            BuyTab = __instance._buyTab;
            SellTab = __instance._sellTab;

            __instance.R().UI.AddDisposable(Il2.Act(() =>
            {
                BuyTab = null;
                SellTab = null;
            }));
        }
    }

    // Basically reimplementing this method for the two cases I want to handle
    // Key difference being not to check the current trading mode
    public class SwitchOnClickPatch : ModulePatch
    {
        protected override MethodBase GetTargetMethod()
        {
            return AccessTools.Method(typeof(TradingItemView), nameof(TradingItemView.OnClick));
        }

        [PatchPrefix]
        public static bool Prefix(TradingItemView __instance, PointerEventData.InputButton button, bool doubleClick)
        {
            if (!Settings.AutoSwitchTrading.Value || SellTab == null || BuyTab == null)
            {
                return true;
            }

            if (__instance._traderAssortment == null)
            {
                return true;
            }

            if (button != PointerEventData.InputButton.Left || __instance._itemViewType == ETradingItemViewType.TradingTable)
            {
                return true;
            }

            bool ctrlPressed = Input.GetKey(KeyCode.LeftControl) || Input.GetKey(KeyCode.RightControl);
            if (!ctrlPressed && doubleClick)
            {
                return true;
            }

            try
            {
                if (!__instance._canSelect && ctrlPressed)
                {
                    SellTab.OnPointerClick(null);
                    if (__instance._traderAssortment.QuickFindTradingAppropriatePlace(__instance.Item, null))
                    {
                        __instance.ItemContext?.CloseDependentWindows();
                        __instance.HideTooltip();
                        Singleton<GUISounds>.Instance.PlayItemSound(__instance.Item.ItemSound, EInventorySoundType.pickup, false);
                    }

                    return false;
                }

                if (__instance._canSelect)
                {
                    BuyTab.OnPointerClick(null);
                    __instance._traderAssortment.SelectItem(__instance.Item);

                    return false;
                }
            }
            catch (Exception e)
            {
                Logger.LogError(e);
            }

            return true;
        }
    }

    // BSG has a bug with or without my changes that the Deal button doesn't light up when swapping to Sell and there are items already there
    // On switching back and forth, the for sale items aren't grayed out anymore. I can't figure out how they get set/unset
    public class RefreshOnSwitchPatch : ModulePatch
    {
        protected override MethodBase GetTargetMethod()
        {
            return AccessTools.Method(typeof(TraderDealScreen), nameof(TraderDealScreen.TraderModeChanged));
        }

        [PatchPostfix]
        public static void Postfix(TraderDealScreen __instance)
        {
            if (__instance._trader.CurrentAssortment == null)
            {
                return;
            }

            // Normally this is invoked on selected item change, etc. 
            __instance._trader.CurrentAssortment.PreparedItemsChanged.Invoke();
            __instance._trader.CurrentAssortment.PreparedSumChanged.Invoke();
        }
    }

    public class RestoreTraderPatch : ModulePatch
    {
        protected override MethodBase GetTargetMethod()
        {
            return AccessTools.Method(typeof(TraderScreensGroup), nameof(TraderScreensGroup.Show));
        }

        [PatchPrefix]
        public static void Prefix(TraderScreensGroup __instance, TraderScreenController controller)
        {
            var data = __instance.GetComponent<LastTraderTabData>();
            if (data == null)
            {
                return;
            }

            // If the setting is off destroy the data
            if (!Settings.RememberLastTrader.Value)
            {
                UnityEngine.Object.DestroyImmediate(data);
                return;
            }

            // controller.Trader is null when first opening the trader screen, it's already set when returning to it as a previous screen
            if (controller.Trader == null && !string.IsNullOrEmpty(data.LastTraderId))
            {
                controller.Trader = controller.TradersList.FirstOrDefault(t => t.Id == data.LastTraderId);
            }
        }
    }

    public class RestoreTabPatch : ModulePatch
    {
        protected override MethodBase GetTargetMethod()
        {
            // method_4 is called near the end of TraderScreensGroup.Show(), right before SelectTrader(), which sets the trader and tab
            return AccessTools.Method(typeof(TraderScreensGroup), nameof(TraderScreensGroup.SelectTrader));
        }

        [PatchPrefix]
        public static void Postfix(TraderScreensGroup __instance)
        {
            var data = __instance.GetComponent<LastTraderTabData>();
            if (data == null)
            {
                return;
            }

            if (data.LastTraderMode != ETraderMode.Trade)
            {
                __instance._traderMode = data.LastTraderMode;
                __instance.SetMode(__instance._traderMode);
            }
        }
    }

    public class RememberTraderAndTabPatch : ModulePatch
    {
        protected override MethodBase GetTargetMethod()
        {
            return AccessTools.Method(typeof(TraderScreensGroup), nameof(TraderScreensGroup.Close));
        }

        [PatchPrefix]
        public static void Prefix(TraderScreensGroup __instance)
        {
            if (!Settings.RememberLastTrader.Value)
            {
                return;
            }

            var data = __instance.GetOrAddComponent<LastTraderTabData>();
            data.LastTraderId = __instance.Trader.Id;
            data.LastTraderMode = __instance._traderMode;
        }
    }

    public class LastTraderTabData : MonoBehaviour
    {
        public LastTraderTabData(IntPtr ptr) : base(ptr) { }

        public string LastTraderId { get; set; }
        public ETraderMode LastTraderMode { get; set; }
    }
}