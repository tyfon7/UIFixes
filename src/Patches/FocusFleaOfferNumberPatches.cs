using System;
using System.Reflection;
using EFT.UI.Ragfair;
using HarmonyLib;
using SPTushonka.Reflection.Patching;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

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

            __instance.GetOrAddComponent<QuantityMouseListener>().Init(
                __instance._inputField,
                delta => ChangeQuantity(__instance._inputField, delta));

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

            __instance.GetOrAddComponent<QuantityMouseListener>().Init(
                __instance._inputField,
                delta => ChangeQuantity(__instance._inputField, delta));

            __instance._inputField.contentType = TMP_InputField.ContentType.IntegerNumber;
            __instance._inputField.ActivateInputField();
            __instance._inputField.Select();
        }
    }

    private static void ChangeQuantity(TMP_InputField inputField, int delta)
    {
        // The input's own validation takes care of the max
        int.TryParse(inputField.text, out int quantity);
        inputField.text = Math.Max(1, quantity + delta).ToString();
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

    // Change purchase quantity with mousewheel
    public class QuantityMouseListener : MonoBehaviour
    {
        private TMP_InputField _inputField;
        private Action<int> _changeQuantity;

        public QuantityMouseListener(IntPtr pointer) : base(pointer) { }

        public void Init(TMP_InputField inputField, Action<int> changeQuantity)
        {
            _inputField = inputField;
            _changeQuantity = changeQuantity;
        }

        public void Update()
        {
            float scroll = Input.mouseScrollDelta.y;
            if (Mathf.Abs(scroll) <= float.Epsilon || _inputField == null)
            {
                return;
            }

            // Not interactable while a purchase is processing
            if (!_inputField.isActiveAndEnabled || !_inputField.IsInteractable() || !IsHovered())
            {
                return;
            }

            _changeQuantity(scroll > 0 ? 1 : -1);
            _inputField.MoveTextEnd(false);
        }

        private bool IsHovered()
        {
            var inputModule = EventSystem.current?.currentInputModule?.TryCast<PointerInputModule>();
            GameObject hovered = inputModule?.GetLastPointerEventData(-1)?.pointerEnter; // -1 is the mouse
            if (hovered == null || !hovered.transform.IsChildOf(transform))
            {
                return false;
            }

            // Leave the wheel alone over a separate scroll area, like the item list in the flea barter window
            ScrollRect scrollRect = hovered.GetComponentInParent<ScrollRect>();
            return scrollRect == null || _inputField.transform.IsChildOf(scrollRect.transform);
        }
    }
}