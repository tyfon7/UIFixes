using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using Diz.LanguageExtensions;
using EFT;
using EFT.InventoryLogic;
using EFT.UI;
using HarmonyLib;
using SPTushonka.Reflection.Patching;

namespace UIFixes;

public static class RebindConsumablesPatches
{
    private static readonly EquipmentSlot[] Slots = [EquipmentSlot.Pockets, EquipmentSlot.TacticalVest, EquipmentSlot.Backpack, EquipmentSlot.SecuredContainer, EquipmentSlot.ArmBand];

    public static ModulePatch[] Enable()
    {
        ModulePatch[] patches = [
            new RebindFoodMedsPatch(),
            new RebindGrenadesPatch()
        ];

        foreach (var patch in patches)
        {
            patch.Enable();
        }

        return patches;
    }

    public class RebindFoodMedsPatch : ModulePatch
    {
        protected override MethodBase GetTargetMethod()
        {
            return AccessTools.Method(typeof(ItemManipulator), nameof(ItemManipulator.Discard), [typeof(Item), typeof(ItemController), typeof(bool), typeof(bool)]);
        }

        [PatchPostfix]
        public static void Postfix(Item item, bool simulate, OperationResult<DiscardResult> __result)
        {
            if (!Settings.RebindConsumables.Value || simulate || !__result.Succeeded)
            {
                return;
            }

            if (item is not Meds && item is not FoodDrink)
            {
                return;
            }

            var unbindOperation = __result.Value._unbindResults.FirstOrDefault();
            Rebind(unbindOperation);
        }
    }

    public class RebindGrenadesPatch : ModulePatch
    {
        protected override MethodBase GetTargetMethod()
        {
            return AccessTools.Method(typeof(Player), nameof(Player.ThrowGrenade));
        }

        [PatchPostfix]
        public static void Postfix(bool simulate, OperationResult<Player.GrenadeThrowResult> __result)
        {
            if (!Settings.RebindGrenades.Value || simulate || !__result.Succeeded)
            {
                return;
            }

            var unbindOperation = __result.Value._discardResult._unbindResults.FirstOrDefault();
            Rebind(unbindOperation);
        }
    }

    private static void Rebind(UnbindResult unbindOperation)
    {
        if (unbindOperation == null)
        {
            return;
        }

        InventoryController controller = unbindOperation._controller;

        // Don't run the rebind on fika remote - the remote client will run this and send the rebind separately
        if (controller.IsObserved())
        {
            return;
        }

        Action rebind = () =>
        {
            List<Item> matchItems = [];
            controller.GetAcceptableItemsDeep(Slots, matchItems, g => g.TemplateId == unbindOperation.Item.TemplateId);

            var nextItem = matchItems.FirstOrDefault(g => controller.IsAtBindablePlace(g));
            if (nextItem != null)
            {
                controller.TryRunNetworkTransaction(BindResult.Run(controller, nextItem, unbindOperation.Index, true), null);
            }
        };

        ItemUiContext.Instance.WaitOneFrame(rebind);
    }
}