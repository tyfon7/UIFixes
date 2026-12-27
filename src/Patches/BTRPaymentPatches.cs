using System.Reflection;
using EFT.InventoryLogic;
using HarmonyLib;
using SPTushonka.Reflection.Patching;

namespace UIFixes;

public static class BTRPaymentPatches
{
    public static void Enable()
    {
        Plugin.TryEnable(new PaymentSlotsPatch());
    }

    // BSG devs are knuckleheads and copy pasted code. GrenadeThrowingSlots and PaymentSlots use the same cache.
    // This just makes payment slots bypass a cached value altogether since it's not called often
    public class PaymentSlotsPatch : ModulePatch
    {
        private static readonly EquipmentSlot[] PaymentSlots = [EquipmentSlot.Backpack, EquipmentSlot.TacticalVest, EquipmentSlot.Pockets, EquipmentSlot.SecuredContainer];

        protected override MethodBase GetTargetMethod()
        {
            return AccessTools.PropertyGetter(typeof(InventoryEquipment), nameof(InventoryEquipment.PaymentSlots));
        }

        [PatchPrefix]
        public static bool Prefix(InventoryEquipment __instance, ref Il2CppSystem.Collections.Generic.IReadOnlyList<Slot> __result)
        {
            var slots = new Il2CppSystem.Collections.Generic.List<Slot>();
            foreach (var equipmentSlot in PaymentSlots)
            {
                slots.Add(__instance.GetSlot(equipmentSlot));
            }

            __result = slots;
            return false;
        }
    }
}