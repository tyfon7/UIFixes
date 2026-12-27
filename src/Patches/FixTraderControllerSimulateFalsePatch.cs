using System.Reflection;
using Diz.LanguageExtensions;
using EFT.InventoryLogic;
using HarmonyLib;
using SPTushonka.Reflection.Patching;

namespace UIFixes;

public static class FixTraderControllerPatches
{
    private static bool BlockPartialTransfers = false;

    public static void Enable()
    {
        Plugin.TryEnable(new ExecutePossibleActionSimulateFalsePatch());
        Plugin.TryEnable(new BlockPartialTransfersPatch());
    }

    public class ExecutePossibleActionSimulateFalsePatch : ModulePatch
    {
        protected override MethodBase GetTargetMethod()
        {
            return AccessTools.Method(typeof(ItemController), nameof(ItemController.ExecutePossibleAction), [typeof(ItemContext), typeof(Item), typeof(bool), typeof(bool)]);
        }

        [PatchPrefix]
        [HarmonyPriority(Priority.Last)]
        public static void Prefix(ItemContext itemContext, ref bool __state)
        {
            if (!itemContext.SplitAvailable)
            {
                BlockPartialTransfers = true;
                __state = true;
            }
        }

        [PatchPostfix]
        [HarmonyPriority(Priority.Last)]
        public static void Postfix(ItemContext itemContext, bool simulate, OperationResult __result, bool __state)
        {
            if (__state)
            {
                BlockPartialTransfers = false;
            }

            if (!simulate && __result != null && __result.Succeeded && __result.Value != null && !itemContext.IsOperationAllowed(__result.Value))
            {
                __result.Value.RollBack();
            }
        }
    }

    public class BlockPartialTransfersPatch : ModulePatch
    {
        protected override MethodBase GetTargetMethod()
        {
            return AccessTools.Method(typeof(ItemManipulator), nameof(ItemManipulator.TransferOrMerge));
        }

        // Copied from original but without TransferMax call - just Merge
        [PatchPrefix]
        public static bool Prefix(Item item, Item targetItem, ItemController itemController, bool simulate, ref OperationResult<ITransferOrMergeResult> __result)
        {
            if (!BlockPartialTransfers)
            {
                return true;
            }

            OperationResult<MergeResult> operation = ItemManipulator.Merge(item, targetItem, itemController, simulate);
            if (operation.Succeeded)
            {
                __result = operation.Cast<MergeResult, ITransferOrMergeResult>();
                return false;
            }

            __result = operation.Error;
            return false;
        }
    }
}