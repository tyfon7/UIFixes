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
    public static void Enable()
    {
        Plugin.TryEnable(new MoneyPatch());
        Plugin.TryEnable(new BarterPatch());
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
            allKeybind.Init(__instance._Awake_b__29_1);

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
            allKeybind.Init(__instance.AutoSelectButtonPressedHandler);

            __instance._inputField.contentType = TMP_InputField.ContentType.IntegerNumber;
            __instance._inputField.ActivateInputField();
            __instance._inputField.Select();
        }
    }

    public class AllButtonKeybind : MonoBehaviour
    {
        public AllButtonKeybind(IntPtr ptr) : base(ptr) { }

        private Action _purchaseAllAction;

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