using System.Reflection;
using EFT.Trading;
using EFT.UI.DragAndDrop;
using HarmonyLib;
using SPTushonka.Reflection.Patching;

namespace UIFixes;

public static class TradingHighlightPatches
{
    public static void Enable()
    {
        Plugin.TryEnable(new RequisiteChangePatch());
        Plugin.TryEnable(new ClosePatch());
    }

    public class RequisiteChangePatch : ModulePatch
    {
        protected override MethodBase GetTargetMethod()
        {
            return AccessTools.Method(typeof(TradingGridView), nameof(TradingGridView.LateInit));
        }

        [PatchPostfix]
        public static void Postfix(TradingGridView __instance)
        {
            if (__instance._traderAssortment != null)
            {
                __instance._traderAssortment.RequisiteChanged += __instance.RequisiteChangedHandler;
            }
        }
    }

    public class ClosePatch : ModulePatch
    {
        protected override MethodBase GetTargetMethod()
        {
            return AccessTools.Method(typeof(TradingGridView), nameof(TradingGridView.Close));
        }

        [PatchPrefix]
        public static void Prefix(TradingGridView __instance)
        {
            if (__instance._traderAssortment != null)
            {
                __instance._traderAssortment.RequisiteChanged -= __instance.RequisiteChangedHandler;
            }
        }
    }
}