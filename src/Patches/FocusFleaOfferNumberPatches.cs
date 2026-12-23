using System;
using System.Reflection;
using EFT.UI.Ragfair;
using HarmonyLib;
using SPTushonka.Reflection.Patching;
using TMPro;
using UnityEngine;

namespace UIFixes;

public static class FocusFleaOfferNumberPatches
{
    public static ModulePatch[] Enable()
    {
        ModulePatch[] patches = [
            new MoneyPatch(),
            new BarterPatch()
        ];

        foreach (var patch in patches)
        {
            patch.Enable();
        }

        return patches;
    }

    public class MoneyPatch : ModulePatch
    {
        protected override MethodBase GetTargetMethod()
        {
            return AccessTools.DeclaredMethod(typeof(HandoverRagfairMoneyWindow), nameof(HandoverRagfairMoneyWindow.Show));
        }

        [PatchPostfix]
        public static void Postfix(HandoverRagfairMoneyWindow __instance)
        {
            AllButtonKeybind allKeybind = __instance.GetOrAddComponent<AllButtonKeybind>();
            allKeybind.Init(__instance._allItemsButton.onClick.Invoke);

            __instance._inputField.contentType = TMP_InputField.ContentType.IntegerNumber;
            __instance._inputField.ActivateInputField();
            __instance._inputField.Select();
        }
    }

    public class BarterPatch : ModulePatch
    {
        protected override MethodBase GetTargetMethod()
        {
            return AccessTools.DeclaredMethod(typeof(HandoverExchangeableItemsWindow), nameof(HandoverExchangeableItemsWindow.Show));
        }

        [PatchPostfix]
        public static void Postfix(HandoverExchangeableItemsWindow __instance)
        {
            AllButtonKeybind allKeybind = __instance.GetOrAddComponent<AllButtonKeybind>();
            allKeybind.Init(__instance._allItemsButton.onClick.Invoke);

            __instance._inputField.contentType = TMP_InputField.ContentType.IntegerNumber;
            __instance._inputField.ActivateInputField();
            __instance._inputField.Select();
        }
    }

    public class AllButtonKeybind : MonoBehaviour
    {
        private Action _purchaseAllAction;

        public AllButtonKeybind(IntPtr pointer) : base(pointer) { }

        public void Init(Action purchaseAllAction)
        {
            _purchaseAllAction = purchaseAllAction;
        }

        public void Update()
        {
            if (Settings.PurchaseAllKeybind.Value.IsDown())
            {
                _purchaseAllAction();
            }
        }
    }
}