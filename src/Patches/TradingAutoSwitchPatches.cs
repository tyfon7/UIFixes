using System;
using System.Linq;
using System.Reflection;
using EFT.UI;
using HarmonyLib;
using SPTushonka.Reflection.Patching;
using UnityEngine;
using static EFT.UI.TraderScreensGroup;

namespace UIFixes;

public static class TradingAutoSwitchPatches
{
    public static ModulePatch[] Enable()
    {
        ModulePatch[] patches = [
            new RestoreTraderPatch(),
            new RestoreTabPatch(),
            new RememberTraderAndTabPatch()
        ];

        foreach (var patch in patches)
        {
            patch.Enable();
        }

        return patches;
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
            // SpawnCards is called near the end of TraderScreensGroup.Show(), right before SelectTrader(), which sets the trader and tab
            return AccessTools.Method(typeof(TraderScreensGroup), nameof(TraderScreensGroup.SpawnCards));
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
        public string LastTraderId { get; set; }
        public ETraderMode LastTraderMode { get; set; }

        public LastTraderTabData(IntPtr pointer) : base(pointer) { }
    }
}