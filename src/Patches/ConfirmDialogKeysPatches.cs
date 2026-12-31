using System;
using System.Reflection;
using EFT.InputSystem;
using EFT.UI;
using EFT.UI.Ragfair;
using HarmonyLib;
using SPTushonka.Reflection.Patching;
using UnityEngine;
using UnityEngine.UI;

namespace UIFixes;

public static class ConfirmDialogKeysPatches
{
    // Accepting a dialog can close it immediately, don't let the same key press reach whatever is under it
    private static int LastAcceptFrame = -1;

    public static ModulePatch[] Enable()
    {
        ModulePatch[] patches = [
            new DialogWindowPatch(),
            // These 2 override Update() so they'd skip DialogWindowPatch
            new DialogWindowOverridePatch(typeof(PaginationWindow)),
            new DialogWindowOverridePatch(typeof(AcceptQuestChangeWindow)),
            new ItemUiContextWindowPatch(),
            new ErrorScreenPatch(),
            new AddOfferPatch(),
            new TraderDealPatch(),

            new ClickOutPatch(),
            new ClickOutSplitDialogPatch(),
            new ClickOutItemsListPatch(),
            new ClickOutErrorScreenPatch()
        ];

        foreach (var patch in patches)
        {
            patch.Enable();
        }

        return patches;
    }

    // Close dialogs with enter/space
    // Note that this patch generates a warning from harmony, but it appears to be ok. Not sure how else to do this.
    public class DialogWindowPatch : ModulePatch
    {
        protected override MethodBase GetTargetMethod()
        {
            return AccessTools.Method(typeof(BaseMessageWindow).BaseType, nameof(BaseMessageWindow.Update));
        }

        [PatchPostfix]
        public static void Postfix(DialogWindow<DialogWindowContext> __instance)
        {
            // Special case for StashSearchWindow
            if (__instance is StashSearchWindow)
            {
                return;
            }

            // Another dialog might be on top of this one
            if (!__instance._availableToAccept || !CanProcessInput(__instance))
            {
                return;
            }

            if (Input.GetKeyDown(KeyCode.Return) || Input.GetKeyDown(KeyCode.KeypadEnter) || Input.GetKeyDown(KeyCode.Space))
            {
                LastAcceptFrame = Time.frameCount;
                __instance.Accept();
                return;
            }
        }
    }

    public class DialogWindowOverridePatch(Type type) : ModulePatch
    {
        protected override MethodBase GetTargetMethod()
        {
            return AccessTools.DeclaredMethod(type, nameof(BaseMessageWindow.Update));
        }

        [PatchPostfix]
        public static void Postfix(DialogWindow<DialogWindowContext> __instance)
        {
            DialogWindowPatch.Postfix(__instance);
        }
    }

    // Close dialogs with enter/space
    public class ItemUiContextWindowPatch : ModulePatch
    {
        protected override MethodBase GetTargetMethod()
        {
            return AccessTools.Method(typeof(ItemUiContext), nameof(ItemUiContext.Update));
        }

        [PatchPostfix]
        public static void Postfix(ItemUiContext __instance)
        {
            if (Input.GetKeyDown(KeyCode.Return) || Input.GetKeyDown(KeyCode.KeypadEnter) || Input.GetKeyDown(KeyCode.Space))
            {
                if (__instance._splitDialog != null && __instance._splitDialog.gameObject.activeSelf)
                {
                    __instance._splitDialog.Accept();
                    return;
                }

                if (__instance.ItemsListWindow.isActiveAndEnabled)
                {
                    __instance.ItemsListWindow.Close();
                    return;
                }
            }
        }
    }

    // Close dialogs with enter/space
    public class ErrorScreenPatch : ModulePatch
    {
        protected override MethodBase GetTargetMethod()
        {
            return AccessTools.Method(typeof(ErrorScreen), nameof(ErrorScreen.Awake));
        }

        [PatchPostfix]
        public static void Postfix(ErrorScreen __instance)
        {
            __instance.gameObject.AddComponent<CloseListener>();
        }

        private class CloseListener : MonoBehaviour
        {
            private ErrorScreen _errorScreen;

            public CloseListener(IntPtr pointer) : base(pointer) { }

            public void Awake()
            {
                _errorScreen = gameObject.GetComponent<ErrorScreen>();
            }

            public void Update()
            {
                if (_errorScreen == null)
                {
                    return;
                }

                if (Input.GetKeyDown(KeyCode.Return) || Input.GetKeyDown(KeyCode.KeypadEnter) || Input.GetKeyDown(KeyCode.Space))
                {
                    _errorScreen.CloseSilent();
                }
            }
        }
    }

    // Complete add offer dialog with enter/space
    public class AddOfferPatch : ModulePatch
    {
        protected override MethodBase GetTargetMethod()
        {
            return AccessTools.Method(typeof(AddOfferWindow), nameof(AddOfferWindow.Update));
        }

        [PatchPostfix]
        public static void Postfix(AddOfferWindow __instance)
        {
            if (!__instance._addOfferButton.isActiveAndEnabled || !__instance._addOfferButton.Interactable)
            {
                return;
            }

            if (Input.GetKeyDown(KeyCode.Return) || Input.GetKeyDown(KeyCode.KeypadEnter) || Input.GetKeyDown(KeyCode.Space))
            {
                __instance.AddOffer();
            }
        }
    }

    // This screen handles space to make the deal, and can run on the same frame as a dialog confirm
    // This patch prevents that
    public class TraderDealPatch : ModulePatch
    {
        protected override MethodBase GetTargetMethod()
        {
            return AccessTools.Method(typeof(TraderDealScreen), nameof(TraderDealScreen.Update));
        }

        [PatchPrefix]
        public static bool Prefix()
        {
            return CanProcessInput(null);
        }
    }

    // Close modal dialogs by clicking outside them
    public class ClickOutPatch : ModulePatch
    {
        protected override MethodBase GetTargetMethod()
        {
            return AccessTools.DeclaredMethod(typeof(BaseMessageWindow), nameof(BaseMessageWindow.Show));
        }

        [PatchPostfix]
        public static void Postfix(BaseMessageWindow __instance)
        {
            if (!Settings.ClickOutOfDialogs.Value || __instance is not MessageWindow window)
            {
                return;
            }

            // Note the space after firewall, because unity doesn't trim names and BSG is incompetent.
            // Also for some reason some MessageWindows have a Window child and some don't.
            Transform firewall = window.transform.Find("Firewall ") ?? window.transform.Find("Window/Firewall ");
            Button button = firewall?.gameObject.GetOrAddComponent<Button>();
            if (button != null)
            {
                button.transition = Selectable.Transition.None;

                Action onClose = window.Close;
                button.onClick.AddListener(onClose);

                window.UI.AddOnDispose(() => button.onClick.RemoveListener(onClose));
            }
        }
    }

    // Close modal dialogs by clicking outside them
    public class ClickOutSplitDialogPatch : ModulePatch
    {
        protected override MethodBase GetTargetMethod()
        {
            // Using UpdateAcceptSubscription because there's 2 Show(), and they have 10+ args and f that
            return AccessTools.Method(typeof(SplitDialog), nameof(SplitDialog.UpdateAcceptSubscription));
        }

        [PatchPostfix]
        public static void Postfix(SplitDialog __instance)
        {
            if (!Settings.ClickOutOfDialogs.Value)
            {
                return;
            }

            Button button = __instance.transform.Find("Background")?.gameObject.GetOrAddComponent<Button>();
            if (button != null)
            {
                button.transition = Selectable.Transition.None;
                button.onClick.RemoveAllListeners(); // There's no disposable here so keeping the listener count down
                Action onClick = __instance._cancelAction.Invoke;
                button.onClick.AddListener(onClick);
            }
        }
    }

    // Close modal dialogs by clicking outside them
    public class ClickOutItemsListPatch : ModulePatch
    {
        protected override MethodBase GetTargetMethod()
        {
            return AccessTools.Method(typeof(ItemsListWindow), nameof(ItemsListWindow.Show));
        }

        [PatchPostfix]
        public static void Postfix(ItemsListWindow __instance)
        {
            if (!Settings.ClickOutOfDialogs.Value)
            {
                return;
            }

            // Note the space after firewall, because unity doesn't trim names and BSG is incompetent
            Transform firewall = __instance.transform.Find("Firewall ");
            Button button = firewall?.gameObject.GetOrAddComponent<Button>();
            if (button != null)
            {
                button.transition = Selectable.Transition.None;

                Action onClose = __instance.Close;
                button.onClick.AddListener(onClose);

                __instance.UI.AddOnDispose(() => button.onClick.RemoveListener(onClose));

            }
        }
    }

    // Close modal dialogs by clicking outside them
    public class ClickOutErrorScreenPatch : ModulePatch
    {
        protected override MethodBase GetTargetMethod()
        {
            return AccessTools.DeclaredMethod(typeof(ErrorScreen), nameof(ErrorScreen.Show));
        }

        [PatchPostfix]
        public static void Postfix(ErrorScreen __instance)
        {
            if (!Settings.ClickOutOfDialogs.Value)
            {
                return;
            }

            // Note the space after firewall, because unity doesn't trim names and BSG is incompetent
            Transform firewall = __instance.transform.Find("Firewall ");
            Button button = firewall?.gameObject.GetOrAddComponent<Button>();
            if (button != null)
            {
                button.transition = Selectable.Transition.None;
                Action onClose = __instance.CloseSilent;
                button.onClick.AddListener(onClose);

                __instance.UI.AddOnDispose(() => button.onClick.RemoveListener(onClose));
            }
        }
    }

    private static bool CanProcessInput(InputNode window)
    {
        return Time.frameCount != LastAcceptFrame && UIEventSystem.Instance.CanProcessWindowInput(window);
    }
}