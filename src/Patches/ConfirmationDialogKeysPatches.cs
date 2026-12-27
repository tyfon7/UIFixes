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
        Plugin.TryEnable(new DialogWindowPatch());
        Plugin.TryEnable(new ItemUiContextWindowPatch());
        Plugin.TryEnable(new AddOfferPatch());

        Plugin.TryEnable(new ClickOutPatch());
        Plugin.TryEnable(new ClickOutSplitDialogPatch());
        Plugin.TryEnable(new ClickOutItemsListPatch());
        Plugin.TryEnable(new ClickOutErrorScreenPatch());
    }

    // Close dialogs with enter/space
    // Note that this patch generates a warning from harmony, but it appears to be ok. Not sure how else to do this.
    public class DialogWindowPatch : ModulePatch
    {
        protected override MethodBase GetTargetMethod()
        {
            return AccessTools.DeclaredMethod(typeof(DialogWindow<DialogWindowContext>), "Update");
        }

        [PatchPostfix]
        public static void Postfix(Il2CppSystem.Object __instance)
        {
            if (__instance is StashSearchWindow)
            {
                return;
            }

            var available = AccessTools.Property(R.DialogWindow.Type, "_availableToAccept")?.GetValue(__instance);
            if (available is not true)
            {
                return;
            }

            if (Input.GetKeyDown(KeyCode.Return) || Input.GetKeyDown(KeyCode.KeypadEnter) || Input.GetKeyDown(KeyCode.Space))
            {
                new R.DialogWindow(__instance).Accept();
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
            if (!Settings.ClickOutOfDialogs.Value)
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
                button.onClick.AddListener((UnityEngine.Events.UnityAction)(() => __instance.Close()));
                __instance.R().UI.AddDisposable(Il2.Act(() => button.onClick.RemoveAllListeners()));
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
                button.onClick.AddListener((UnityEngine.Events.UnityAction)(() => __instance._Awake_b__11_0()));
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
                button.onClick.AddListener((UnityEngine.Events.UnityAction)(() => __instance.Close()));
                __instance.R().UI.AddDisposable(Il2.Act(() => button.onClick.RemoveAllListeners()));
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
                button.onClick.AddListener((UnityEngine.Events.UnityAction)(() => __instance.CloseSilent()));
                __instance.R().UI.AddDisposable(Il2.Act(() => button.onClick.RemoveAllListeners()));
            }
        }
    }
}