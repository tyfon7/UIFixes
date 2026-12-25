using System.Reflection;
using EFT.HandBook;
using EFT.InventoryLogic;
using EFT.UI;
using EFT.UI.Ragfair;
using HarmonyLib;
using Il2CppInterop.Runtime.InteropTypes.Arrays;
using SPTushonka.Reflection.Patching;
using UnityEngine;

namespace UIFixes;

public static class AddOfferRememberAutoselectPatches
{
    public static ModulePatch[] Enable()
    {
        ModulePatch[] patches = [
            new RememberAutoselectPatch(),
            new RestoreAutoselectPatch()
        ];

        foreach (var patch in patches)
        {
            patch.Enable();
        }

        return patches;
    }

    public class RememberAutoselectPatch : ModulePatch
    {
        protected override MethodBase GetTargetMethod()
        {
            return AccessTools.Method(typeof(AddOfferWindow), nameof(AddOfferWindow.Awake));
        }

        [PatchPostfix]
        public static void Postfix(AddOfferWindow __instance)
        {
            __instance._autoSelectSimilar.onValueChanged.AddListener(value =>
            {
                if (Settings.RememberAutoselectSimilar.Value)
                {
                    Settings.AutoselectSimilar.Value = value;
                }
            });
        }
    }

    public class RestoreAutoselectPatch : ModulePatch
    {
        protected override MethodBase GetTargetMethod()
        {
            return AccessTools.Method(
                typeof(AddOfferWindow),
                nameof(AddOfferWindow.Show),
                [typeof(InventoryController), typeof(Il2CppReferenceArray<CompoundItem>), typeof(RagFair), typeof(Handbook), typeof(ItemUiContext), typeof(WeaponPreviewPool), typeof(Item)]);
        }

        [PatchPrefix]
        public static void Prefix(AddOfferWindow __instance)
        {
            if (Settings.RememberAutoselectSimilar.Value)
            {
                __instance._autoSelectSimilar.UpdateValue(Settings.AutoselectSimilar.Value);
            }
        }
    }
}