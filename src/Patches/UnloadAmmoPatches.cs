using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using EFT;
using EFT.HealthSystem;
using EFT.InventoryLogic;
using EFT.UI;
using HarmonyLib;
using SPTushonka.Reflection.Il2Cpp;
using SPTushonka.Reflection.Patching;

namespace UIFixes;

public static class UnloadAmmoPatches
{
    public static ModulePatch[] Enable()
    {
        ModulePatch[] patches = [
            new TradingPlayerPatch(),
            new TransferPlayerPatch(),
            new NoScavStashPatch()
        ];

        foreach (var patch in patches)
        {
            patch.Enable();
        }

        return patches;
    }

    // Adds the unload action to items in the player trading window
    public class TradingPlayerPatch : ModulePatch
    {
        protected override MethodBase GetTargetMethod()
        {
            return AccessTools.DeclaredProperty(typeof(TradingPlayerContextInteractions), nameof(TradingPlayerContextInteractions.AvailableInteractions)).GetMethod;
        }

        [PatchPostfix]
        public static void Postfix(ref Il2CppCollections.IEnumerable<EItemInfoButton> __result)
        {
            var list = __result.ToIl2CppList();
            list.Insert(list.IndexOf(EItemInfoButton.Repair), EItemInfoButton.UnloadAmmo);
            __result = list;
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
        public static void Postfix(ref Il2CppCollections.IEnumerable<EItemInfoButton> __result)
        {
            var list = __result.ToIl2CppList();
            list.Insert(list.IndexOf(EItemInfoButton.Fold), EItemInfoButton.UnloadAmmo);
            __result = list;
        }
    }

    // Scav transfer window now appears to use the scav's controller properly, but if their equipment is full it puts ammo into their stash. Why do scavs have a stash?
    public class NoScavStashPatch : ModulePatch
    {
        protected override MethodBase GetTargetMethod()
        {
            return AccessTools.Constructor(
                typeof(ScavengerInventoryScreen.ScavengerInventoryScreenController),
                [typeof(OfflineInventoryController), typeof(OfflineInventoryController), typeof(IHealthController), typeof(Stash), typeof(IEftSession)]);
        }

        [PatchPrefix]
        public static void Prefix(InventoryController scavController)
        {
            scavController.Inventory.Stash = null;
        }
    }
}