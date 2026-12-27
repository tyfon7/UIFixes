using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Threading.Tasks;
using Diz.LanguageExtensions;
using EFT.Builds;
using EFT.InventoryLogic;
using EFT.UI;
using HarmonyLib;
using SPTushonka.Reflection.Patching;

namespace UIFixes;

public static class InternalMagPatches
{
    public static bool InLoadAmmoByType = false;

    public static void Enable()
    {
        Plugin.TryEnable(new InternalReloadApplyItemPatch());
        Plugin.TryEnable(new IsLoadAmmoByTypePatch());

        Plugin.TryEnable(new AddLoadAmmoPatch());
        Plugin.TryEnable(new LoadAmmoIsActivePatch());

        Plugin.TryEnable(new UnloadChamberTooPatch());
    }

    public class InternalReloadApplyItemPatch : ModulePatch
    {
        protected override MethodBase GetTargetMethod()
        {
            return AccessTools.DeclaredMethod(typeof(Magazine), nameof(Magazine.ApplyItem));
        }

        [PatchPrefix]
        public static bool Prefix(Magazine __instance, ItemController itemController, Item item, int count, bool simulate, ref OperationResult __result)
        {
            if (InLoadAmmoByType && item is Ammo ammo)
            {
                __result = __instance.ApplyWithoutRestrictions(itemController, ammo, count, simulate);
                return false;
            }

            return true;
        }
    }

    public class IsLoadAmmoByTypePatch : ModulePatch
    {
        protected override MethodBase GetTargetMethod()
        {
            return AccessTools.Method(typeof(ItemUiContext), nameof(ItemUiContext.LoadAmmoByType));
        }

        [PatchPrefix]
        public static void Prefix()
        {
            InLoadAmmoByType = true;
        }

        [PatchPostfix]
        public static void Postfix(Il2CppSystem.Threading.Tasks.Task __result)
        {
            if (__result == null)
            {
                InLoadAmmoByType = false;
                return;
            }

            var managed = __result.AsManaged();
            if (managed == null)
            {
                InLoadAmmoByType = false;
                return;
            }

            managed.ContinueWith(_ => { InLoadAmmoByType = false; });
        }
    }

    public class AddLoadAmmoPatch : ModulePatch
    {
        protected override MethodBase GetTargetMethod()
        {
            return AccessTools.DeclaredProperty(typeof(Weapon), nameof(Weapon.ItemInteractionButtons)).GetMethod;
        }

        [PatchPostfix]
        public static void Postfix(Weapon __instance, ref Il2CppSystem.Collections.Generic.IEnumerable<EItemInfoButton> __result)
        {
            bool addLoadAmmo = (__instance.SupportsInternalReload || __instance.ReloadMode == Weapon.EReloadMode.OnlyBarrel)
                && Settings.LoadAmmoOnInternalMags.Value
                && !Plugin.InRaid();

            bool hideReload = __instance.ReloadMode != Weapon.EReloadMode.ExternalMagazine
                && __instance.ReloadMode != Weapon.EReloadMode.ExternalMagazineWithInternalReloadSupport
                && !Settings.ShowReloadOnInternalMags.Value;

            if (!addLoadAmmo && !hideReload)
            {
                return;
            }

            var list = new Il2CppSystem.Collections.Generic.List<EItemInfoButton>();
            if (__result != null)
            {
                foreach (var button in __result)
                {
                    if (hideReload && (button == EItemInfoButton.Reload || button == EItemInfoButton.Load))
                    {
                        continue;
                    }

                    list.Add(button);
                }
            }

            if (addLoadAmmo)
            {
                list.Add(EItemInfoButton.LoadAmmo);
            }

            __result = list;
        }
    }

    public class LoadAmmoIsActivePatch : ModulePatch
    {
        protected override MethodBase GetTargetMethod()
        {
            return AccessTools.Method(typeof(MagBuildsStorage), nameof(MagBuildsStorage.TryFindPresetSource));
        }

        [PatchPrefix]
        public static bool Prefix(Item selectedItem, ref Option<Item> __result)
        {
            if (!Settings.LoadAmmoOnInternalMags.Value)
            {
                return true;
            }

            if (selectedItem is Weapon weapon && weapon.SupportsInternalReload)
            {
                __result = weapon.GetCurrentMagazine();
                return false;
            }
            else if (selectedItem is Magazine)
            {
                __result = selectedItem;
                return false;
            }

            return true;
        }
    }

    public class UnloadChamberTooPatch : ModulePatch
    {
        protected override MethodBase GetTargetMethod()
        {
            return AccessTools.Method(typeof(ItemUiContext), nameof(ItemUiContext.UnloadAmmo));
        }

        [PatchPostfix]
        public static void Postfix(ItemUiContext __instance, ItemContext itemContext)
        {
            if (itemContext.Item is not Weapon weapon || !weapon.SupportsInternalReload)
            {
                return;
            }

            var chamber = weapon.FirstLoadedChamberSlot;
            if (chamber == null || chamber.ContainedItem == null)
            {
                return;
            }

            var equipmentBlocked = itemContext.ViewType == EItemViewType.InventoryDuringMatching;

            __instance.WaitOneFrame(Il2.Act(() => BarrelOnlyPatches.UnloadAmmoPatch.UnloadChamber(chamber, __instance._inventoryController, equipmentBlocked)));
        }
    }
}