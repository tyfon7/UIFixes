using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Threading.Tasks;
using Comfort.Common;
using EFT.InventoryLogic;
using EFT.UI;
using HarmonyLib;
using SPTushonka.Reflection.Patching;

namespace UIFixes;

public static class UnloadAmmoPatches
{
    public static void Enable()
    {
        new TradingPlayerPatch().Enable();
        new TransferPlayerPatch().Enable();
        new UnloadScavTransferPatch().Enable();
        new NoScavStashPatch().Enable();
    }

    // Adds the unload action to items in the player trading window
    public class TradingPlayerPatch : ModulePatch
    {
        protected override MethodBase GetTargetMethod()
        {
            return AccessTools.DeclaredProperty(typeof(TradingPlayerContextInteractions), nameof(TradingPlayerContextInteractions.AvailableInteractions)).GetMethod;
        }

        [PatchPostfix]
        public static void Postfix(ref Il2CppSystem.Collections.Generic.IEnumerable<EItemInfoButton> __result)
        {
            var list = __result.ToManagedList();
            int repairIndex = list.IndexOf(EItemInfoButton.Repair);
            list.Insert(repairIndex < 0 ? list.Count : repairIndex, EItemInfoButton.UnloadAmmo);
            __result = list.ToIl2CppList();
        }
    }

    // Adds the unload action to items in the player transfer window
    public class TransferPlayerPatch : ModulePatch
    {
        protected override MethodBase GetTargetMethod()
        {
            return AccessTools.DeclaredProperty(typeof(TransferItemPlayerContextInteractions), nameof(TransferItemPlayerContextInteractions.AvailableInteractions)).GetMethod;
        }

        [PatchPostfix]
        public static void Postfix(ref Il2CppSystem.Collections.Generic.IEnumerable<EItemInfoButton> __result)
        {
            var list = __result.ToManagedList();
            int foldIndex = list.IndexOf(EItemInfoButton.Fold);
            list.Insert(foldIndex < 0 ? list.Count : foldIndex, EItemInfoButton.UnloadAmmo);
            __result = list.ToIl2CppList();
        }
    }

    // The scav inventory screen has two inventory controllers, the player's and the scav's. Unload always uses the player's, which causes issues
    // because the bullets are never marked as "known" by the scav, so if you click back/next they show up as unsearched, with no way to search
    // This patch forces unload to use the controller of whoever owns the magazine.
    // TODO: This new "equipmentBlocked" flag is interesting - it appears to be set only during matching, but might be useful here?
    public class UnloadScavTransferPatch : ModulePatch
    {
        protected override MethodBase GetTargetMethod()
        {
            return AccessTools.DeclaredMethod(typeof(InventoryController), nameof(InventoryController.UnloadMagazine));
        }

        [PatchPrefix]
        public static bool Prefix(InventoryController __instance, Magazine magazine, bool equipmentBlocked, ref Il2CppSystem.Threading.Tasks.Task<IResult> __result)
        {
            if (ItemUiContext.Instance.ContextType != EItemUiContextType.ScavengerInventoryScreen)
            {
                return true;
            }

            if (Il2CppHelpers.Same(magazine.Owner, __instance) || magazine.Owner is not InventoryController ownerInventoryController)
            {
                return true;
            }

            __result = ownerInventoryController.UnloadMagazine(magazine, equipmentBlocked);
            return false;
        }
    }

    // Because of the above patch, unload uses the scav's inventory controller, which provides locations to unload ammo: equipment and stash. Why do scavs have a stash?
    // If the equipment is full, the bullets would go to the scav stash, aka a black hole, and are never seen again.
    // Remove the scav's stash
    public class NoScavStashPatch : ModulePatch
    {
        protected override MethodBase GetTargetMethod()
        {
            return AccessTools.GetDeclaredConstructors(typeof(ScavengerInventoryScreen.ScavengerInventoryScreenController))
                .Single(constructor => !constructor.IsStatic && constructor.GetParameters().All(parameter => parameter.ParameterType.Name != "IntPtr"));
        }

        [PatchPrefix]
        public static void Prefix(InventoryController scavController)
        {
            scavController.Inventory.Stash = null;
        }
    }
}