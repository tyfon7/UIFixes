using System.Linq;
using System.Reflection;
using EFT.Builds;
using EFT.InventoryLogic;
using EFT.UI;
using EFT.UI.DragAndDrop;
using HarmonyLib;
using SPTushonka.Reflection.Patching;

namespace UIFixes;

public class LoadAmmoInRaidPatches
{
    public static ModulePatch[] Enable()
    {
        ModulePatch[] patches = [
            new EnableContextMenuPatch(),
            new SlowLoadingPatch()
        ];

        foreach (var patch in patches)
        {
            patch.Enable();
        }

        return patches;
    }

    public class EnableContextMenuPatch : ModulePatch
    {
        protected override MethodBase GetTargetMethod()
        {
            return AccessTools.Method(typeof(ItemContextInteractionsSwitcher), nameof(ItemContextInteractionsSwitcher.IsActive));
        }

        [PatchPrefix]
        public static bool Prefix(ItemContextInteractionsSwitcher __instance, EItemInfoButton button, ref bool __result)
        {
            if (button != EItemInfoButton.LoadAmmo || !Plugin.InRaid() || !Settings.EnableLoadAmmoInRaid.Value)
            {
                return true;
            }

            // Doing these in raid would be a) somewhat cheaty, and b) a ton of work
            if (__instance.Weapon != null && (__instance.Weapon.SupportsInternalReload || __instance.Weapon.ReloadMode == Weapon.EReloadMode.OnlyBarrel))
            {
                return true;
            }

            __result = MagBuildsStorage.TryFindPresetSource(__instance._item).Succeeded;
            return false;
        }
    }

    public class SlowLoadingPatch : ModulePatch
    {
        protected override MethodBase GetTargetMethod()
        {
            return AccessTools.Method(typeof(ItemUiContext), nameof(ItemUiContext.LoadAmmoByType));
        }

        // This code is a mix of ItemUiContext.LoadAmmoByType, but then switching over to GridView.AcceptItem
        [PatchPrefix]
        public static bool Prefix(ItemUiContext __instance, Magazine magazine, string ammoTemplateId, ref Il2CppTasks.Task __result)
        {
            if (!Plugin.InRaid() || !Settings.EnableLoadAmmoInRaid.Value)
            {
                return true;
            }

            InventoryEquipment equipment = __instance._inventoryController.Inventory.Equipment;

            Il2CppCollections.List<Ammo> ammo = [];
            equipment.GetAllAssembledItems(ammo);

            // Just do the first stack
            Ammo bullets = ammo.Where(a => a.TemplateId == ammoTemplateId && a.Parent.Container is not Slot)
                .OrderBy(a => a.SpawnedInSession)
                .ThenBy(a => a.StackObjectsCount)
                .FirstOrDefault();

            if (bullets != null)
            {
                int count = GridView.Method_Internal_Static_Int32_Magazine_Ammo_PDM_0(magazine, bullets);
                __result = __instance._inventoryController.LoadMagazine(bullets, magazine, count, false);
            }
            else
            {
                __result = Il2CppTasks.Task.CompletedTask;
            }

            return false;
        }
    }
}