using System;
using System.Linq;
using System.Reflection;
using Comfort.Common;
using EFT;
using EFT.Communications;
using EFT.InventoryLogic;
using EFT.UI;
using EFT.UI.DragAndDrop;
using HarmonyLib;
using SPTushonka.Reflection.Patching;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;

namespace UIFixes;

public static class ContextMenuShortcutPatches
{
    private static TMP_InputField LastSelectedInput = null;

    public static ModulePatch[] Enable()
    {
        ModulePatch[] patches = [
            new ItemUiContextPatch(),
            new RotateKeybindPatch(),
            new HideoutItemViewRegisterContextPatch(),

            new TradingPanelRegisterContextPatch(),
            new TradingPanelUnregisterContextPatch(),
        ];

        foreach (var patch in patches)
        {
            patch.Enable();
        }

        return patches;
    }

    public class ItemUiContextPatch : ModulePatch
    {
        private static ContextInteractions<EItemInfoButton> Interactions;

        protected override MethodBase GetTargetMethod()
        {
            return AccessTools.Method(typeof(ItemUiContext), nameof(ItemUiContext.Update));
        }

        [PatchPostfix]
        public static void Postfix(ItemUiContext __instance)
        {
            // Need an item context to operate on
            ItemContext itemContext = __instance.CurrentItemContext;

            // Unity doesn't send pointer exit to inactive objects, so the context can get stuck if its screen is hidden
            if (itemContext != null && !IsHovered(itemContext))
            {
                __instance.UnregisterCurrentItemContext(itemContext);
                itemContext = null;
            }

            // itemContext is what the mouse is over
            // __instance._dragItemContext is the currently dragged item
            // Only do anything if the mouse is over an item and nothing is being dragged
            if (itemContext == null)
            {
                if (Settings.ItemContextBlocksTextInputs.Value && LastSelectedInput != null)
                {
                    LastSelectedInput.readOnly = false;
                    LastSelectedInput = null;
                }

                return;
            }

            if (__instance._dragItemContext != null)
            {
                return;
            }

            var textbox = Plugin.ActiveTextbox();
            if (textbox != null && !textbox.readOnly)
            {
                // Keybinds don't work if a textbox has focus - setting the textbox to readonly seems the best way to fix this
                // without changing selection and causing weird side effects
                if (Settings.ItemContextBlocksTextInputs.Value && textbox != LastSelectedInput)
                {
                    textbox.readOnly = true;
                    LastSelectedInput = textbox;
                }
                else
                {
                    return;
                }
            }

            if (!Settings.ItemContextBlocksTextInputs.Value && Plugin.TextboxActive())
            {
                return;
            }

            if (Settings.InspectKeyBind.Value.IsDown())
            {
                TryInteraction(__instance, itemContext, EItemInfoButton.Inspect);
            }

            if (Settings.OpenKeyBind.Value.IsDown())
            {
                TryInteraction(__instance, itemContext, EItemInfoButton.Open);
            }

            if (Settings.TopUpKeyBind.Value.IsDown())
            {
                TryInteraction(__instance, itemContext, EItemInfoButton.TopUp);
            }

            if (Settings.UseKeyBind.Value.IsDown())
            {
                TryInteraction(__instance, itemContext, EItemInfoButton.Use);
            }

            if (Settings.UseAllKeyBind.Value.IsDown())
            {
                TryInteraction(__instance, itemContext, EItemInfoButton.UseAll, [EItemInfoButton.Use]);
            }

            if (Settings.ReloadKeyBind.Value.IsDown())
            {
                TryInteraction(__instance, itemContext, EItemInfoButton.Reload);
            }

            if (Settings.UnloadKeyBind.Value.IsDown())
            {
                TryInteraction(__instance, itemContext, EItemInfoButton.Unload, [EItemInfoButton.UnloadAmmo]);
            }

            if (Settings.InstallKeyBind.Value.IsDown())
            {
                TryInteraction(__instance, itemContext, EItemInfoButton.Install);
            }

            if (Settings.UninstallKeyBind.Value.IsDown())
            {
                TryInteraction(__instance, itemContext, EItemInfoButton.Uninstall);
            }

            if (Settings.UnpackKeyBind.Value.IsDown())
            {
                TryInteraction(__instance, itemContext, EItemInfoButton.Unpack);
            }

            if (Settings.FilterByKeyBind.Value.IsDown())
            {
                TryInteraction(__instance, itemContext, EItemInfoButton.FilterSearch);
            }

            if (Settings.LinkedSearchKeyBind.Value.IsDown())
            {
                TryInteraction(__instance, itemContext, EItemInfoButton.LinkedSearch);
            }

            if (Settings.RequiredSearchKeyBind.Value.IsDown())
            {
                TryInteraction(__instance, itemContext, EItemInfoButton.NeededSearch);
            }

            if (Settings.SortingTableKeyBind.Value.IsDown())
            {
                MoveToFromSortingTable(itemContext, __instance);
            }

            if (Settings.ExamineKeyBind.Value.IsDown())
            {
                TryInteraction(__instance, itemContext, EItemInfoButton.Examine,
                    [EItemInfoButton.Fold, EItemInfoButton.Unfold, EItemInfoButton.TurnOn, EItemInfoButton.TurnOff, EItemInfoButton.CheckMagazine]);
            }

            if (Settings.AddOfferKeyBind.Value.IsDown())
            {
                TryInteraction(__instance, itemContext, EItemInfoButton.AddOffer);
            }

            if (Settings.PinKeyBind.Value.IsDown())
            {
                TryInteraction(__instance, itemContext, itemContext.Item.PinLockState == EItemPinLockState.Pinned ? EItemInfoButton.SetUnPin : EItemInfoButton.SetPin);
            }

            if (Settings.LockKeyBind.Value.IsDown())
            {
                TryInteraction(__instance, itemContext, itemContext.Item.PinLockState == EItemPinLockState.Locked ? EItemInfoButton.SetUnLock : EItemInfoButton.SetLock);
            }

            Interactions = null;
        }

        private static bool IsHovered(ItemContext itemContext)
        {
            var inputModule = EventSystem.current?.currentInputModule?.TryCast<PointerInputModule>();
            if (inputModule == null || !inputModule.GetPointerData(PointerInputModule.kMouseLeftId, out PointerEventData pointer, false))
            {
                return false;
            }

            GameObject hovered = pointer.pointerEnter;
            if (hovered == null || !hovered.activeInHierarchy)
            {
                return false;
            }

            return hovered.GetComponentsInParent<ItemView>().Any(v => v.ItemContext == itemContext) ||
                hovered.GetComponentInParent<TradingRequisitePanel>()?._itemContext == itemContext;
        }

        private static void TryInteraction(ItemUiContext itemUiContext, ItemContext itemContext, EItemInfoButton interaction, EItemInfoButton[] fallbackInteractions = null)
        {
            Interactions ??= itemUiContext.GetItemContextInteractions(itemContext);
            if (!Interactions.ExecuteInteraction(interaction) && fallbackInteractions != null)
            {
                foreach (var fallbackInteraction in fallbackInteractions)
                {
                    if (Interactions.ExecuteInteraction(fallbackInteraction))
                    {
                        return;
                    }
                }
            }
        }

        private static void MoveToFromSortingTable(ItemContext itemContext, ItemUiContext itemUiContext)
        {
            Item item = itemContext.Item;
            if (item.Owner is not InventoryController controller)
            {
                return;
            }

            SortingTable sortingTable = controller.Inventory.SortingTable;
            bool isInSortingTable = sortingTable != null && item.Parent.Container.ParentItem == sortingTable;

            var operation = isInSortingTable ?
                itemUiContext.QuickFindAppropriatePlace(itemContext, controller, false, true, true) :
                itemUiContext.QuickMoveToSortingTable(itemContext, controller, true);
            if (operation.Succeeded && controller.CanExecute(operation.Value))
            {
                if (operation.Value is IDestroyResult destroyResult && destroyResult.ItemsDestroyRequired)
                {
                    NotificationManager.DisplayWarningNotification(new DiscardLimitsReachedError(item, destroyResult.ItemsToDestroy).GetLocalizedDescription());
                    return;
                }

                controller.RunNetworkTransaction(operation.Value, null);
                if (itemUiContext.Tooltip != null)
                {
                    itemUiContext.Tooltip.Close();
                }

                Singleton<GUISounds>.Instance.PlayItemSound(item.ItemSound, EInventorySoundType.pickup, false);
            }
        }
    }

    public class RotateKeybindPatch : ModulePatch
    {
        protected override MethodBase GetTargetMethod()
        {
            return AccessTools.Method(typeof(DraggedItemView), nameof(DraggedItemView.RotateByInput));
        }

        // Rotate is hardcoded to R in this method, so just replace the whole thing
        [PatchPrefix]
        public static bool Prefix(DraggedItemView __instance)
        {
            if (Settings.RotateKeyBind.Value.MainKey == KeyCode.None)
            {
                return true;
            }

            if (Settings.RotateKeyBind.Value.IsDown())
            {
                __instance.RotateItem((__instance.ItemContext.ItemRotation == ItemRotation.Horizontal) ? ItemRotation.Vertical : ItemRotation.Horizontal);

                // BSG does this on mouse move, but forgot to do it on rotate, so the highlighted position is way off. Now better!
                var rectTransform = __instance.transform.RectTransform();
                Vector2 position = __instance.transform.position;
                Vector2 offset = rectTransform.rect.size * rectTransform.pivot * rectTransform.lossyScale;
                __instance.ItemContext.SetPosition(position, position - offset);

                if (__instance._currentContainerUnderCursor != null)
                {
                    __instance._currentContainerUnderCursor.HighlightItemViewPosition(__instance.ItemContext, __instance._currentTargetItemContext, false);
                }
            }

            return false;
        }
    }

    // HideoutItemViews don't register themselves with ItemUiContext for some reason
    public class HideoutItemViewRegisterContextPatch : ModulePatch
    {
        protected override MethodBase GetTargetMethod()
        {
            return AccessTools.DeclaredMethod(typeof(HideoutItemView), nameof(HideoutItemView.OnPointerEnter));
        }

        [PatchPostfix]
        public static void Postfix(HideoutItemView __instance)
        {
            // Without waiting, this somehow causes a race condition and doesn't work.
            Action registerContext = () => __instance.ItemUiContext.RegisterCurrentItemContext(__instance.ItemContext);
            __instance.WaitForEndOfFrame(registerContext);
        }
    }

    public class TradingPanelRegisterContextPatch : ModulePatch
    {
        protected override MethodBase GetTargetMethod()
        {
            return AccessTools.Method(typeof(TradingRequisitePanel), nameof(TradingRequisitePanel._Awake_b__10_0)); // OnHoverStart
        }

        [PatchPostfix]
        public static void Postfix(TradingRequisitePanel __instance)
        {
            __instance._itemUiContext.RegisterCurrentItemContext(__instance._itemContext);
        }
    }

    public class TradingPanelUnregisterContextPatch : ModulePatch
    {
        protected override MethodBase GetTargetMethod()
        {
            return AccessTools.Method(typeof(TradingRequisitePanel), nameof(TradingRequisitePanel._Awake_b__10_1)); // OnHoverEnd
        }

        [PatchPostfix]
        public static void Postfix(TradingRequisitePanel __instance)
        {
            __instance._itemUiContext.UnregisterCurrentItemContext(__instance._itemContext);
        }
    }
}