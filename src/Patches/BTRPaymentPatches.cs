using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using EFT;
using EFT.InventoryLogic;
using EFT.Quests;
using HarmonyLib;
using SPTushonka.Reflection.Patching;

namespace UIFixes;

public static class BTRPaymentPatches
{
    public static void Enable()
    {
        new PurchaseTraderServicePaymentSlotsPatch().Enable();
    }

    // PaymentSlots is inlined into PurchaseTraderService, so seed the uncached slot list first
    public class PurchaseTraderServicePaymentSlotsPatch : ModulePatch
    {
        private static readonly EquipmentSlot[] PaymentSlots = [EquipmentSlot.Backpack, EquipmentSlot.TacticalVest, EquipmentSlot.Pockets, EquipmentSlot.SecuredContainer];

        protected override MethodBase GetTargetMethod()
        {
            return AccessTools.Method(typeof(ItemManipulator), nameof(ItemManipulator.PurchaseTraderService));
        }

        [PatchPrefix]
        public static void Prefix(InventoryController inventoryController)
        {
            var equipment = inventoryController?.Inventory?.Equipment;
            if (equipment == null)
            {
                return;
            }

            equipment._paymentSlots = PaymentSlots.Select(equipment.GetSlot).ToIl2CppList();
        }
    }
}