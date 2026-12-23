using System.Reflection;
using EFT.UI;
using EFT.UI.Ragfair;
using HarmonyLib;
using SPTushonka.Reflection.Patching;
using UnityEngine;
using UnityEngine.UI;

namespace UIFixes;

public static class ConfirmDialogKeysPatches
{
    public static void Enable()
    {
        new DialogWindowShowPatch().Enable();
        new ItemUiContextWindowPatch().Enable();
        new ErrorScreenPatch().Enable();
        new AddOfferPatch().Enable();

        new ClickOutPatch().Enable();
        new ClickOutSplitDialogPatch().Enable();
        new ClickOutItemsListPatch().Enable();
        new ClickOutErrorScreenPatch().Enable();
    }

    // DialogWindow.Update is inlined into a Unity invoke thunk, so listen from a component attached on Show
    public class DialogWindowShowPatch : ModulePatch
    {
        protected override MethodBase GetTargetMethod()
        {
            return AccessTools.Method(typeof(DialogWindow<DialogWindowContext>), nameof(DialogWindow<DialogWindowContext>.Show), [typeof(string), typeof(bool), typeof(bool)]);
        }

        [PatchPostfix]
        public static void Postfix(DialogWindow<DialogWindowContext> __instance)
        {
            if (__instance is StashSearchWindow)
            {
                return;
            }

            __instance.GetOrAddComponent<DialogWindowKeyListener>();
        }
    }

    public class DialogWindowKeyListener : MonoBehaviour
    {
        public DialogWindowKeyListener(System.IntPtr pointer) : base(pointer)
        {
        }

        public void Update()
        {
            var window = GetComponent<DialogWindow<DialogWindowContext>>();
            if (window == null || window is StashSearchWindow || !window._availableToAccept)
            {
                return;
            }

            if (Input.GetKeyDown(KeyCode.Return) || Input.GetKeyDown(KeyCode.KeypadEnter) || Input.GetKeyDown(KeyCode.Space))
            {
                window.Accept();
            }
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

    // ErrorScreen.Show has several parameters. The parameterless Show belongs to Window<T> and is not implemented here.
    private static MethodBase ErrorScreenShow()
    {
        return AccessTools.DeclaredMethod(typeof(ErrorScreen), nameof(ErrorScreen.Show), [
            typeof(string), typeof(string), typeof(float), typeof(ErrorScreen.EButtonType), typeof(bool)
        ]);
    }

    // Close dialogs with enter/space
    public class ErrorScreenPatch : ModulePatch
    {
        protected override MethodBase GetTargetMethod()
        {
            return ErrorScreenShow();
        }

        [PatchPostfix]
        public static void Postfix(ErrorScreen __instance)
        {
            __instance.gameObject.GetOrAddComponent<ErrorScreenKeyListener>();
        }
    }

    public class ErrorScreenKeyListener : MonoBehaviour
    {
        public ErrorScreenKeyListener(System.IntPtr pointer) : base(pointer)
        {
        }

        public void Update()
        {
            var screen = GetComponent<ErrorScreen>();
            if (screen != null && (Input.GetKeyDown(KeyCode.Return) || Input.GetKeyDown(KeyCode.KeypadEnter) || Input.GetKeyDown(KeyCode.Space)))
            {
                screen.CloseSilent();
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
            if (!Settings.ClickOutOfDialogs.Value || __instance is not MessageWindow)
            {
                return;
            }

            // Note the space after firewall, because unity doesn't trim names and BSG is incompetent.
            // Also for some reason some MessageWindows have a Window child and some don't.
            Transform firewall = __instance.transform.Find("Firewall ") ?? __instance.transform.Find("Window/Firewall ");
            Button button = firewall?.gameObject.GetOrAddComponent<Button>();
            if (button != null)
            {
                button.transition = Selectable.Transition.None;
                button.onClick.AddListener(__instance.Close);
                __instance.R().UI.AddManagedDisposable(button.onClick.RemoveAllListeners);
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
                button.onClick.AddListener(__instance._Awake_b__11_0);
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
                button.onClick.AddListener(__instance.Close);
                __instance.R().UI.AddManagedDisposable(button.onClick.RemoveAllListeners);
            }
        }
    }

    // Close modal dialogs by clicking outside them
    public class ClickOutErrorScreenPatch : ModulePatch
    {
        protected override MethodBase GetTargetMethod()
        {
            return ErrorScreenShow();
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
                button.onClick.AddListener(__instance.CloseSilent);
                __instance.R().UI.AddManagedDisposable(button.onClick.RemoveAllListeners);
            }
        }
    }
}