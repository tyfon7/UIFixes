using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using Comfort.Common;
using Diz.LanguageExtensions;
using EFT;
using EFT.InventoryLogic;
using EFT.UI;
using EFT.UI.DragAndDrop;
using HarmonyLib;
using SPTushonka.Reflection.Il2Cpp;
using SPTushonka.Reflection.Patching;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using static EFT.Player;

namespace UIFixes;

public static class SwapPatches
{
    // Source container for the drag - grab this early to check it
    private static IContainerView SourceContainer;

    // Whether it's being called from the "check every slot" loop
    private static bool InHighlight = false;

    // Whether it's been called already in this GridView.AcceptItem stack. Needed to enforce we only check once
    private static bool InAcceptItem = false;
    private static bool CalledInAcceptItem = false;

    // Hacky way of tricking AcceptItem
    private static ItemContext LastAcceptItemTargetContext;

    // The most recent CheckItemFilter result - needed to differentiate "No room" from incompatible
    private static string LastCheckItemFilterId;
    private static bool LastCheckItemFilterResult;

    // The most recent GridItemView that was hovered - needed to forcibly update hover state after swap
    private static GridItemView LastHoveredGridItemView;

    private static readonly EOwnerType[] BannedOwnerTypes = [EOwnerType.Mail, EOwnerType.Trader];

    public static bool BlockSwaps = false;

    public static ModulePatch[] Enable()
    {
        ModulePatch[] patches = [
            new DetectSwapSourceContainerPatch(),
            new CleanupSwapSourceContainerPatch(),

            new ToggleForceSwapPatch(),
            new HighlightSwapSourcePatch(),

            // Grids
            new GridViewAcceptItemPatch(),
            new GridViewCanAcceptSwapPatch(),
            new GridViewForceTrickTargetPatch(),

            // Slots
            new SlotCanAcceptSwapPatch(),
            new DetectGridHighlightPrecheckPatch(),
            new DetectSlotHighlightPrecheckPatch(),

            new WeaponApplyPatch(),

            new DetectFilterForSwapPatch(),
            new FixNoGridErrorPatch(),
            new SwapOperationRaiseEventsPatch(),
            new SilenceChattyItemRemovedExceptionPatch(),
            new SilenceChattyRefreshItemExceptionPatch(),
            new RememberSwapGridHoverPatch(),
            new InspectWindowUpdateStatsOnSwapPatch(),
            new FixAddModFirearmOperationPatch(),
            new HideScaryTooltipPatch(),
            new ScavInventorySplitPatch()
        ];

        foreach (var patch in patches)
        {
            patch.Enable();
        }

        return patches;
    }

    private static bool ValidPrerequisites(DragItemContext itemContext, Item targetItem, OperationResult operation, bool prefix)
    {
        if (!Settings.SwapItems.Value)
        {
            return false;
        }

        // Haha no
        if (MultiSelect.Active)
        {
            return false;
        }

        if (BlockSwaps)
        {
            return false;
        }

        if (InHighlight || itemContext == null || targetItem == null || (!prefix && operation.Succeeded))
        {
            return false;
        }

        if (BannedOwnerTypes.Contains(itemContext.Item.Owner.OwnerType) || BannedOwnerTypes.Contains(targetItem.Owner.OwnerType))
        {
            return false;
        }

        if (itemContext.Item == targetItem || targetItem.GetAllParentItems().Contains(itemContext.Item))
        {
            return false;
        }

        // Check if the source container is a non-interactable GridView. Specifically for StashSearch, but may exist in other scenarios?
        if (SourceContainer != null && SourceContainer is GridView gridView && gridView._nonInteractable)
        {
            return false;
        }

        var error = prefix ? null : operation.Error;

        // Since 3.9 containers and items with slots return the same "no free room" error. If the item doesn't have grids it's not a container.
        bool isContainer = targetItem is CompoundItem compoundItem && compoundItem.Grids.Length > 0;
        if (Settings.SwapImpossibleContainers.Value && isContainer && error is NoFreeSpaceError)
        {
            // Disallow in-raid, unless it's an equipment slot
            if (Plugin.InRaid() && targetItem.Parent.Container.ParentItem is not InventoryEquipment)
            {
                return false;
            }

            // Check if it isn't allowed in that container, if so try to swap
            if (LastCheckItemFilterId == itemContext.Item.Id && !LastCheckItemFilterResult)
            {
                return true;
            }

            // Check if it would ever fit no matter what, if not try to swap
            if (!CouldEverFit(itemContext, targetItem))
            {
                return true;
            }
        }

        // These errors are normal when dragging an item onto another that it can't interact with
        // Slot.ItemFiltersWontAllowError occurs when dragging onto equipped items that have slots
        return error is NoPossibleActionsError or CannotApplyItemError or NoPossibleActionsError or Slot.ItemFiltersWontAllowError or null;
    }

    private static bool CouldEverFit(DragItemContext itemContext, Item containerItem)
    {
        Item item = itemContext.Item;
        if (containerItem is not CompoundItem container)
        {
            return false;
        }

        var size = item.CalculateCellSize();
        var rotatedSize = item.CalculateRotatedSize(itemContext.ItemRotation == ItemRotation.Horizontal ? ItemRotation.Vertical : ItemRotation.Horizontal);

        foreach (Grid grid in container.Grids)
        {
            if (size.X <= grid.GridWidth && size.Y <= grid.GridHeight ||
                rotatedSize.X <= grid.GridWidth && rotatedSize.Y <= grid.GridHeight)
            {
                return true;
            }
        }

        return false;
    }

    private static bool IsForceSwapPressed()
    {
        return Settings.ForceSwapModifier.Value switch
        {
            ModifierKey.Shift => Input.GetKey(KeyCode.LeftShift) || Input.GetKey(KeyCode.RightShift),
            ModifierKey.Control => Input.GetKey(KeyCode.LeftControl) || Input.GetKey(KeyCode.RightControl),
            ModifierKey.Alt => Input.GetKey(KeyCode.LeftAlt) || Input.GetKey(KeyCode.RightAlt),
            _ => false,
        };
    }

    private static bool DidForceSwapChange()
    {
        return Settings.ForceSwapModifier.Value switch
        {
            ModifierKey.Shift => Input.GetKeyUp(KeyCode.LeftShift) || Input.GetKeyUp(KeyCode.RightShift) || Input.GetKeyDown(KeyCode.LeftShift) || Input.GetKeyDown(KeyCode.RightShift),
            ModifierKey.Control => Input.GetKeyUp(KeyCode.LeftControl) || Input.GetKeyUp(KeyCode.RightControl) || Input.GetKeyDown(KeyCode.LeftControl) || Input.GetKeyDown(KeyCode.RightControl),
            ModifierKey.Alt => Input.GetKeyUp(KeyCode.LeftAlt) || Input.GetKeyUp(KeyCode.RightAlt) || Input.GetKeyDown(KeyCode.LeftAlt) || Input.GetKeyDown(KeyCode.RightAlt),
            _ => false,
        };
    }

    // Grabs the source container of a drag for later use
    public class DetectSwapSourceContainerPatch : ModulePatch
    {
        protected override MethodBase GetTargetMethod()
        {
            return AccessTools.Method(typeof(ItemView), nameof(ItemView.OnBeginDrag));
        }

        [PatchPrefix]
        public static void Prefix(ItemView __instance)
        {
            SourceContainer = __instance.Container;
        }
    }

    // Releases reference on drag end
    public class CleanupSwapSourceContainerPatch : ModulePatch
    {
        protected override MethodBase GetTargetMethod()
        {
            return AccessTools.Method(typeof(ItemView), nameof(ItemView.OnEndDrag));
        }

        [PatchPostfix]
        public static void Postfix()
        {
            SourceContainer = null;
        }
    }

    public class ToggleForceSwapPatch : ModulePatch
    {
        protected override MethodBase GetTargetMethod()
        {
            return AccessTools.Method(typeof(DraggedItemView), nameof(DraggedItemView.Update));
        }

        [PatchPostfix]
        public static void Postfix(DraggedItemView __instance)
        {
            if (DidForceSwapChange())
            {
                __instance._uiContext.CheckCompatibleItems(); // Rerun highlighting
                if (__instance._currentContainerUnderCursor != null)
                {
                    // Clear tooltip since the following won't
                    __instance._uiContext.Tooltip.Close();
                    __instance._currentContainerUnderCursor.HighlightItemViewPosition(__instance.ItemContext, __instance._currentTargetItemContext, false);
                    UpdateSwapHighlight(__instance, __instance._currentContainerUnderCursor, __instance._currentTargetItemContext);
                }
            }
        }
    }

    public class HighlightSwapSourcePatch : ModulePatch
    {
        protected override MethodBase GetTargetMethod()
        {
            return AccessTools.Method(typeof(DraggedItemView), nameof(DraggedItemView.UpdateTargetUnderCursor));
        }

        // Prefix so the throttling logic works
        [PatchPrefix]
        public static void Prefix(
            DraggedItemView __instance,
            IContainerView containerUnderCursor,
            ItemContext itemUnderCursor)
        {
            // Copy logic to avoid running unless pointer location changes
            GridView gridView = containerUnderCursor as GridView;
            LocationInGrid locationInGrid = gridView != null ? gridView.CalculateItemLocation(__instance.ItemContext) : null;
            if (containerUnderCursor == __instance._currentContainerUnderCursor && itemUnderCursor == __instance._currentTargetItemContext && locationInGrid == __instance._currentLocationInGrid)
            {
                return;
            }

            UpdateSwapHighlight(__instance, containerUnderCursor, itemUnderCursor);
        }
    }

    private static void UpdateSwapHighlight(DraggedItemView draggedItemView, IContainerView containerUnderCursor, ItemContext itemUnderCursor)
    {
        if (!Settings.ExtraSwapFeedback.Value)
        {
            return;
        }

        // Only if coming from a grid
        if (draggedItemView.ItemContext.ItemAddress is not GridItemAddress gridItemAddress)
        {
            return;
        }

        var highlightPanel = GetSecondHighlight();
        if (highlightPanel != null)
        {
            highlightPanel.gameObject.SetActive(false);
        }

        if (containerUnderCursor == null || itemUnderCursor == null || itemUnderCursor.Item == draggedItemView.ItemContext.Item)
        {
            return;
        }

        Color color;
        ItemRotation rotation = ItemRotation.Horizontal;
        Item targetItem;

        containerUnderCursor.CanAccept(draggedItemView.ItemContext, itemUnderCursor, out OperationResult operation);
        if (operation.Succeeded && operation.Value is SwapResult swapOperation)
        {
            // show blue highlight
            color = GridView._swapColor;
            targetItem = swapOperation.Item2; // It's not necessarily itemUnderCursor, e.g. swapping mags on a weapon
            if (swapOperation.To2 is GridItemAddress gridAddress)
            {
                rotation = gridAddress.LocationInGrid.r;
            }
        }
        else if (operation.Error is Grid.PlaceTakenByAnotherItemError error && // compare x and y but NOT r (rotation). Same x,y, same grid, only swap would error like this
            error._location.x == gridItemAddress.LocationInGrid.x &&
            error._location.y == gridItemAddress.LocationInGrid.y &&
            error._grid == gridItemAddress.Grid)
        {
            // show red highlight
            color = GridView.InvalidOperationColor;
            targetItem = error._item;
        }
        else
        {
            return;
        }

        color.a *= 0.75f; // Knock off 25% alpha
        highlightPanel ??= GetSecondHighlight(true);
        highlightPanel.color = color;

        var panelRect = highlightPanel.RectTransform();
        panelRect.localScale = Vector3.one;
        panelRect.pivot = new Vector2(0f, 1f);
        panelRect.anchorMin = new Vector2(0f, 1f);
        panelRect.anchorMax = new Vector2(0f, 1f);
        panelRect.localPosition = Vector3.zero;

        IntVec2 xycellSizeStruct = targetItem.CalculateRotatedSize(rotation);
        LocationInGrid panelLocation = gridItemAddress.LocationInGrid;

        int minX = panelLocation.x;
        int minY = panelLocation.y;
        int maxX = minX + xycellSizeStruct.X;
        int maxY = minY + xycellSizeStruct.Y;
        panelRect.anchoredPosition = new Vector2(minX * 63, -minY * 63);
        panelRect.sizeDelta = new Vector2((maxX - minX) * 63, (maxY - minY) * 63);

        highlightPanel.gameObject.SetActive(true);
        return;
    }

    private static Image GetSecondHighlight(bool create = false)
    {
        if (SourceContainer is not GridView sourceGridView)
        {
            return null;
        }

        var transform = sourceGridView.transform.Find("SwapHighlightPanel");
        var panel = transform != null ? transform.GetComponent<Image>() : null;
        if (panel == null && create)
        {
            var template = sourceGridView._highlightPanel;
            panel = UnityEngine.Object.Instantiate(template, sourceGridView.transform);
            panel.name = "SwapHighlightPanel";
            panel.transform.SetSiblingIndex(template.transform.GetSiblingIndex());
        }

        return panel;
    }

    public class GridViewAcceptItemPatch : ModulePatch
    {
        protected override MethodBase GetTargetMethod()
        {
            return AccessTools.Method(typeof(GridView), nameof(GridView.AcceptItem));
        }

        [PatchPrefix]
        public static void Prefix(ref ItemContext targetItemContext)
        {
            InAcceptItem = true;
            CalledInAcceptItem = false;

            if (IsForceSwapPressed())
            {
                LastAcceptItemTargetContext = targetItemContext;
                targetItemContext = null;
            }
        }

        [PatchPostfix]
        public static async void Postfix(Il2CppTasks.Task __result)
        {
            await __result;
            InAcceptItem = false;
            LastAcceptItemTargetContext = null;
        }
    }

    // If force swap is pressed, forcing this method to return null will trick AcceptItem to not run its special handling of ammo
    public class GridViewForceTrickTargetPatch : ModulePatch
    {
        protected override MethodBase GetTargetMethod()
        {
            return AccessTools.Method(typeof(GridView), nameof(GridView.AcceptOnce));
        }

        [PatchPrefix]
        public static void Prefix(ref ItemContext targetItemContext)
        {
            var force = IsForceSwapPressed();
            if (InAcceptItem && force)
            {
                targetItemContext = LastAcceptItemTargetContext;
                LastAcceptItemTargetContext = null;
            }
        }
    }

    // For swapping with items in a grid
    public class GridViewCanAcceptSwapPatch : ModulePatch
    {
        protected override MethodBase GetTargetMethod()
        {
            return AccessTools.Method(typeof(GridView), nameof(GridView.CanAccept));
        }

        // Essentially doing what happens in Grid.FindFreeSpaceInGrid, which checks if any of the squares are already taken
        // This looks at the squares taken by the two items and sees if any are the same
        private static bool ItemsOverlap(Item itemA, ItemAddress itemAddressA, Item itemB, ItemAddress itemAddressB)
        {
            if (itemAddressA.Container != itemAddressB.Container)
            {
                return false;
            }

            if (itemAddressA is GridItemAddress gridItemAddressA && itemAddressB is GridItemAddress gridItemAddressB)
            {
                LocationInGrid locationA = gridItemAddressA.LocationInGrid;
                LocationInGrid locationB = gridItemAddressB.LocationInGrid;
                Grid grid = gridItemAddressA.Grid;

                var itemASize = itemA.CalculateRotatedSize(locationA.r);
                var itemASlots = new List<int>();
                for (int y = 0; y < itemASize.Y; y++)
                {
                    for (int x = 0; x < itemASize.X; x++)
                    {
                        itemASlots.Add((locationA.y + y) * grid.GridWidth + locationA.x + x);
                    }
                }

                var itemBSize = itemB.CalculateRotatedSize(locationB.r);
                for (int y = 0; y < itemBSize.Y; y++)
                {
                    for (int x = 0; x < itemBSize.X; x++)
                    {
                        int num = (locationB.y + y) * grid.GridWidth + locationB.x + x;
                        if (itemASlots.Contains(num))
                        {
                            return true;
                        }
                    }
                }
            }

            return false;
        }

        [PatchPrefix]
        public static bool Prefix(
            GridView __instance,
            DragItemContext itemContext,
            ItemContext targetItemContext,
            ref OperationResult operation,
            ref bool __result)
        {
            if (IsForceSwapPressed())
            {
                __result = CanSwap(__instance, itemContext, targetItemContext, __instance._itemController, ref operation, __instance.ItemViews, true);
                return false;
            }

            return true;
        }

        [PatchPostfix]
        public static void Postfix(
            GridView __instance,
            DragItemContext itemContext,
            ItemContext targetItemContext,
            ref OperationResult operation,
            ref bool __result)
        {
            // Unsure if this runs when the prefix returns false, so only do anything if !force
            if (!IsForceSwapPressed() && CanSwap(__instance, itemContext, targetItemContext, __instance._itemController, ref operation, __instance.ItemViews, false))
            {
                __result = true;
            }
        }

        private static bool CanSwap(
            GridView gridView,
            DragItemContext itemContext,
            ItemContext targetItemContext,
            ItemController itemController,
            ref OperationResult operation,
            Il2CppCollections.Dictionary<string, ItemView> itemViews,
            bool prefix)
        {
            // BSG's "move entire stacks" code loops inside AcceptItem - don't want this method to run on 2nd+ calls. Swap only happens
            // on the first. This still works fine with multi-select since that calls AcceptItem per item 
            if (InAcceptItem)
            {
                if (CalledInAcceptItem)
                {
                    return false;
                }

                CalledInAcceptItem = true;
            }

            if (!ValidPrerequisites(itemContext, targetItemContext?.Item, operation, prefix))
            {
                return false;
            }

            Item item = itemContext.Item;
            Item targetItem = targetItemContext.Item;
            ItemAddress itemAddress = item.Parent;
            ItemAddress targetItemAddress = targetItem.Parent;

            if (targetItemAddress == null)
            {
                return false;
            }

            // Repair kits are special
            if (itemViews.TryGetValue(targetItem.Id, out ItemView targetItemView))
            {
                if (targetItemView.CanInteract(itemContext))
                {
                    return false;
                }
            }

            // This is the location you're dragging it, including rotation
            LocationInGrid itemToLocation = gridView.CalculateItemLocation(itemContext);

            // Target is a grid because this is the GridView patch, i.e. you're dragging it over a grid
            var targetGridItemAddress = targetItemAddress as GridItemAddress;

            // LootRadius workaround - if the item is on the ground, the address is NOT a GridItemAddress
            if (targetGridItemAddress == null)
            {
                if (targetItemContext.Source?.Item is Stash stash && stash.Grid.ItemCollection.ContainsKey(targetItem))
                {
                    targetGridItemAddress = stash.Grid.CreateItemAddress(stash.Grid.ItemCollection[targetItem]);
                }
                else
                {
                    return false;
                }
            }

            ItemAddress itemToAddress = new Grid.ProtectedGridItemAddress(targetGridItemAddress.Grid, itemToLocation);

            ItemAddress targetToAddress;
            if (itemAddress is GridItemAddress gridItemAddress)
            {
                LocationInGrid targetToLocation = gridItemAddress.LocationInGrid.Clone();
                targetToLocation.r = targetGridItemAddress.LocationInGrid.r;

                targetToAddress = new Grid.ProtectedGridItemAddress(gridItemAddress.Grid, targetToLocation);
            }
            else if (itemAddress is SlotItemAddress slotItemAddress)
            {
                targetToAddress = new Slot.ProtectedSlotItemAddress(slotItemAddress.Slot);
            }
            else if (itemContext.Source?.Item is Stash stash && stash.Grid.ItemCollection.ContainsKey(item))
            {
                // LootRadius workaround
                targetToAddress = stash.Grid.CreateItemAddress(stash.Grid.ItemCollection[item]);
            }
            else
            {
                return false;
            }

            // Check that the destinations won't overlap (Swap won't check this)
            if (!ItemsOverlap(item, itemToAddress, targetItem, targetToAddress))
            {
                // Try original rotations
                operation = ItemManipulator.Swap(item, itemToAddress, targetItem, targetToAddress, itemController, true);
                if (operation.Succeeded)
                {
                    return true;
                }
            }
            else if (targetToAddress is GridItemAddress badTargetToAddress)
            {
                operation = new OperationResult(new Grid.PlaceTakenByAnotherItemError(targetItem, badTargetToAddress.LocationInGrid, badTargetToAddress.Grid));
            }

            // If the target is going to a grid, try rotating it. This address is already a new object, safe to modify
            if (targetToAddress is GridItemAddress targetToGridItemAddress)
            {
                targetToGridItemAddress.LocationInGrid.r = targetToGridItemAddress.LocationInGrid.r == ItemRotation.Horizontal ? ItemRotation.Vertical : ItemRotation.Horizontal;
                if (!ItemsOverlap(item, itemToAddress, targetItem, targetToAddress))
                {
                    var result = ItemManipulator.Swap(item, itemToAddress, targetItem, targetToAddress, itemController, true);
                    if (result.Succeeded)
                    {
                        // Only save this operation result if it succeeded, otherwise return the non-rotated result from above
                        operation = result;
                        return true;
                    }
                }
            }

            return false;
        }
    }

    // Operations signal their completion status by raising events when they are disposed. 
    // The Move operation, for example, builds a list of moved items that are no longer valid for binding, and raises unbind events when it completes successfully
    // Swap does not do that, because spaghetti, so do it here.
    public class SwapOperationRaiseEventsPatch : ModulePatch
    {
        protected override MethodBase GetTargetMethod()
        {
            return AccessTools.Method(typeof(SwapResult), nameof(SwapResult.RaiseEvents));
        }

        [PatchPostfix]
        public static void Postfix(SwapResult __instance, ItemController controller, CommandStatus status)
        {
            if (status != CommandStatus.Succeed || __instance.Item == null || __instance.Item2 == null || controller is not InventoryController inventoryController)
            {
                return;
            }

            if (!inventoryController.IsAtBindablePlace(__instance.Item))
            {
                var result = inventoryController.UnbindItemDirect(__instance.Item, false);
                if (result.Succeeded)
                {
                    result.Value.RaiseEvents(controller, CommandStatus.Begin);
                    result.Value.RaiseEvents(controller, CommandStatus.Succeed);
                }
            }

            if (!inventoryController.IsAtBindablePlace(__instance.Item2))
            {
                var result = inventoryController.UnbindItemDirect(__instance.Item2, false);
                if (result.Succeeded)
                {
                    result.Value.RaiseEvents(controller, CommandStatus.Begin);
                    result.Value.RaiseEvents(controller, CommandStatus.Succeed);
                }
            }

            if (LastHoveredGridItemView != null && LastHoveredGridItemView.ItemContext != null)
            {
                LastHoveredGridItemView.OnPointerEnter(new PointerEventData(EventSystem.current));
            }
        }
    }

    // In-raid, swapping with an equipped weapon pukes while raising one of the removed events
    // It's inside a "Safe" invoke, so the exception is suppressed, but it spams the error log.
    // This just silences that particular log event
    public class SilenceChattyItemRemovedExceptionPatch : ModulePatch
    {
        protected override MethodBase GetTargetMethod()
        {
            return AccessTools.Method(typeof(ItemRelatedViewExtensions), nameof(ItemRelatedViewExtensions.SafeOnItemRemovedInvoke));
        }

        [PatchPrefix]
        public static bool Prefix(IRemoveHandler handler, RemoveItemEventArgs obj)
        {
            try
            {
                handler.OnItemRemoved(obj);
            }
            catch (Exception)
            {
                // ItemRelatedViewExtensions.LogException<IRemoveHandler>(handler, ex, "SafeOnItemRemovedInvoke");
            }

            return false;
        }
    }

    public class SilenceChattyRefreshItemExceptionPatch : ModulePatch
    {
        protected override MethodBase GetTargetMethod()
        {
            return AccessTools.Method(typeof(ItemRelatedViewExtensions), nameof(ItemRelatedViewExtensions.SafeOnRefreshItemInvoke));
        }

        [PatchPrefix]
        public static bool Prefix(IRefreshHandler handler, RefreshItemEventArgs args)
        {
            try
            {
                handler.OnRefreshItem(args);
            }
            catch (Exception)
            {
                // ItemRelatedViewExtensions.LogException<IRefreshHandler>(handler, ex, "SafeOnRefreshItemInvoke");

            }

            return false;
        }
    }

    // Grab the last hovered GridItemView for later use
    public class RememberSwapGridHoverPatch : ModulePatch
    {
        protected override MethodBase GetTargetMethod()
        {
            return AccessTools.Method(typeof(GridItemView), nameof(GridItemView.OnPointerEnter));
        }

        [PatchPostfix]
        public static void Postfix(GridItemView __instance)
        {
            LastHoveredGridItemView = __instance;
        }
    }

    // Called when dragging an item onto an equipment slot
    // Handles any kind of ItemAddress as the target destination (aka where the dragged item came from)
    public class SlotCanAcceptSwapPatch : ModulePatch
    {
        protected override MethodBase GetTargetMethod()
        {
            return AccessTools.Method(typeof(DragItemContext), nameof(DragItemContext.CanAccept));
        }

        [PatchPrefix]
        public static bool Prefix(
            DragItemContext __instance,
            Slot slot,
            ref OperationResult operation,
            ItemController itemController,
            bool simulate,
            ref bool __result)
        {
            if (IsForceSwapPressed())
            {
                __result = CanSwap(__instance, slot, ref operation, itemController, simulate, true);
                return false;
            }

            return true;
        }

        // Do not use targetItemContext parameter, it's literally just __instance. Thanks, BSG!
        [PatchPostfix]
        public static void Postfix(
            DragItemContext __instance,
            Slot slot,
            ref OperationResult operation,
            ItemController itemController,
            bool simulate,
            ref bool __result)
        {
            // Unsure if this runs when the prefix returns false, so only do anything if !force
            if (!IsForceSwapPressed() && CanSwap(__instance, slot, ref operation, itemController, simulate, false))
            {
                __result = true;
            }
        }

        private static bool CanSwap(DragItemContext dragItemContext, Slot slot, ref OperationResult operation, ItemController itemController, bool simulate, bool prefix)
        {
            // Do a few more checks
            if (slot.ContainedItem == null || dragItemContext.Item == slot.ContainedItem || slot.ContainedItem.GetAllParentItems().Contains(dragItemContext.Item))
            {
                return false;
            }

            if (!ValidPrerequisites(dragItemContext, slot.ContainedItem, operation, prefix))
            {
                return false;
            }

            var item = dragItemContext.Item;
            var targetItem = slot.ContainedItem;
            var itemToAddress = new Slot.ProtectedSlotItemAddress(slot);
            var targetToAddress = item.Parent;

            // Repair kits again
            // Don't have access to ItemView to call CanInteract, but repair kits can't go into any slot I'm aware of, so...
            if (item is RepairKit)
            {
                return false;
            }

            // Make sure it's a grid or a slot we're sending the target to - LootRadius workaround
            if (targetToAddress is not GridItemAddress && targetToAddress is not SlotItemAddress)
            {
                if (dragItemContext.Source?.Item is Stash stash && stash.Grid.ItemCollection.ContainsKey(item))
                {
                    targetToAddress = stash.Grid.CreateItemAddress(stash.Grid.ItemCollection[item]);
                }
                else
                {
                    return false;
                }
            }

            var result = ItemManipulator.Swap(item, itemToAddress, targetItem, targetToAddress, itemController, simulate);
            if (result.Failed && result.Error is ItemManipulator.ResizeError)
            {
                // When the slot is a weapon mod slot and this swap would trigger a resize, the resize left/up code needs to run
                // TODO: Re-enable with resize patches
                // Item weapon = itemToAddress.GetRootItemNotEquipment();
                // if (weapon != null)
                // {
                //     WeaponModdingPatches.TryMoving(
                //         weapon,
                //         itemController,
                //         simulate,
                //         ref result,
                //         () => ItemManipulator.Swap(item, itemToAddress, targetItem, targetToAddress, itemController, simulate));
                // }
            }

            operation = result;
            return result.Succeeded;
        }
    }

    // Allow dragging magazines onto weapons and do a mag swap
    public class WeaponApplyPatch : ModulePatch
    {
        protected override MethodBase GetTargetMethod()
        {
            return AccessTools.Method(typeof(Weapon), nameof(Weapon.Apply));
        }

        [PatchPostfix]
        public static void Postfix(Weapon __instance, ItemController itemController, Item item, bool simulate, ref OperationResult __result)
        {
            if (!Settings.SwapItems.Value || MultiSelect.Active)
            {
                return;
            }

            // Check if the source container is a non-interactable GridView. Specifically for StashSearch, but may exist in other scenarios?
            if (SourceContainer != null && SourceContainer is GridView sourceGridView && sourceGridView._nonInteractable)
            {
                return;
            }

            if (__result.Succeeded || item is not Magazine || __result.Error is not Slot.SlotNotEmptyError)
            {
                return;
            }

            Slot magazineSlot = __instance.GetMagazineSlot();

            ItemAddress itemAddress = item.Parent;

            // LootRadius workaround
            if (SourceContainer is GridView gridView && itemAddress is not GridItemAddress)
            {
                if (gridView.Grid.ItemCollection.ContainsKey(item))
                {
                    itemAddress = gridView.Grid.CreateItemAddress(gridView.Grid.ItemCollection[item]);
                }
                else
                {
                    return;
                }
            }

            __result = ItemManipulator.Swap(item, magazineSlot.ContainedItem.Parent, magazineSlot.ContainedItem, itemAddress, itemController, simulate);
        }
    }

    // The patched method here is called when iterating over all slots to highlight ones that the dragged item can interact with
    // Since swap has no special highlight, I just skip the patch here (minor perf savings, plus makes debugging a million times easier)
    public class DetectGridHighlightPrecheckPatch : ModulePatch
    {
        protected override MethodBase GetTargetMethod()
        {
            return AccessTools.Method(typeof(GridItemView), nameof(GridItemView.ShowAcceptHighlight));
        }

        [PatchPrefix]
        public static void Prefix()
        {
            InHighlight = true;
        }

        [PatchPostfix]
        public static void Postfix()
        {
            InHighlight = false;
        }
    }

    // The patched method here is called when iterating over all slots to highlight ones that the dragged item can interact with
    // Since swap has no special highlight, I just skip the patch here (minor perf savings, plus makes debugging a million times easier)
    public class DetectSlotHighlightPrecheckPatch : ModulePatch
    {
        protected override MethodBase GetTargetMethod()
        {
            return AccessTools.Method(typeof(SlotView), nameof(SlotView.CheckAcceptHandler));

        }

        [PatchPrefix]
        public static void Prefix()
        {
            InHighlight = true;
        }

        [PatchPostfix]
        public static void Postfix()
        {
            InHighlight = false;
        }
    }

    // CanApply, when dealing with containers, eventually calls down into FindPlaceForItem, which calls CheckItemFilter. For reasons,
    // if an item fails the filters, it returns the error "no space", instead of "no action". Try to detect this in order to swap.
    public class DetectFilterForSwapPatch : ModulePatch
    {
        protected override MethodBase GetTargetMethod()
        {
            return AccessTools.Method(typeof(ItemFilterExtension), nameof(ItemFilterExtension.CheckItem));
        }

        [PatchPostfix]
        public static void Postfix(Item item, ref bool __result)
        {
            LastCheckItemFilterId = item.Id;
            LastCheckItemFilterResult = __result;
        }
    }

    // Since 3.9 EFT handles slots in addition to containers here, they get the wrong error
    public class FixNoGridErrorPatch : ModulePatch
    {
        protected override MethodBase GetTargetMethod()
        {
            return AccessTools.Method(
                typeof(ItemManipulator.__c__DisplayClass27_0),
                nameof(ItemManipulator.__c__DisplayClass27_0.Method_Internal_OperationResult_1_IItemOperationResult_IEnumerable_1_IContainer_PDM_0));
        }

        [PatchPostfix]
        public static void Postfix(ItemManipulator.__c__DisplayClass27_0 __instance, Il2CppCollections.IEnumerable<IContainer> containersToPut, ref OperationResult<IItemOperationResult> __result)
        {
            if (!containersToPut.Any(c => c is Grid) && __result.Error == __instance.noSpaceError)
            {
                __result = new(__instance.noActionsError);
            }
        }
    }

    // When dragging an item around, by default it updates an ItemSpecificationPanel when you drag an item on top of a slot
    // It doesn't do anything when you drag an item from a slot onto some other item elsewhere. But with swap, update the item panel then too.
    public class InspectWindowUpdateStatsOnSwapPatch : ModulePatch
    {
        protected override MethodBase GetTargetMethod()
        {
            return AccessTools.Method(typeof(DraggedItemView), nameof(DraggedItemView.UpdateTargetUnderCursor));
        }

        [PatchPostfix]
        public static void Postfix(DraggedItemView __instance, ItemContext itemUnderCursor)
        {
            if (__instance.ItemContext == null || itemUnderCursor?.Item == __instance.ItemContext.Item)
            {
                return;
            }

            if (SourceContainer is Component sourceComponent)
            {
                ItemSpecificationPanel panel = sourceComponent.GetComponentInParent<ItemSpecificationPanel>();
                if (panel != null && __instance.ItemContext.ItemAddress is SlotItemAddress slotItemAddress)
                {
                    // DragItemContext must be disposed after using, or its buggy implementation causes an infinite loop / stack overflow
                    using DragItemContext itemUnderCursorContext = itemUnderCursor != null ? new DragItemContext(itemUnderCursor, ItemRotation.Horizontal) : null;
                    panel.OnCompareRequired(slotItemAddress.Slot, itemUnderCursorContext);
                }
            }
        }
    }

    public class HideScaryTooltipPatch : ModulePatch
    {
        protected override MethodBase GetTargetMethod()
        {
            return AccessTools.Method(typeof(SimpleTooltip), nameof(SimpleTooltip.ShowInventoryError));
        }

        [PatchPrefix]
        public static bool Prefix(SimpleTooltip __instance, InventoryError error)
        {
            if (error is Grid.WontFitToGridError || error is Grid.PlaceTakenByAnotherItemError)
            {
                __instance.Close();
                return false;
            }

            return true;
        }
    }

    // Allow splitting on the scav transfer screen. This is needed for partial transfers to not turn into swaps
    // There's a slightly weird side-effect where multiple stack transfers into a container don't update the owner until you reopen the container
    public class ScavInventorySplitPatch : ModulePatch
    {
        protected override MethodBase GetTargetMethod()
        {
            return AccessTools.Property(typeof(ItemContext), nameof(ItemContext.SplitAvailable)).GetMethod;
        }

        [PatchPostfix]
        public static void Postfix(ItemContext __instance, ref bool __result)
        {
            if (__instance.ViewType == EItemViewType.ScavInventory)
            {
                __result = true;
            }
        }
    }

    public class FixAddModFirearmOperationPatch : ModulePatch
    {
        protected override MethodBase GetTargetMethod()
        {
            return AccessTools.Method(typeof(FirearmController.AddModOperation), nameof(FirearmController.AddModOperation.OnModChanged));
        }

        // This is the state machine's "adding mod" state
        // Unpatched, it fires off the success callback before returning to ready state
        // Patched to not be that stupid
        [PatchPrefix]
        public static bool Prefix(FirearmController.AddModOperation __instance)
        {
            if (__instance._onModChanged)
            {
                return false;
            }
            __instance._onModChanged = true;
            __instance.FirearmsAnimator.SetupMod(false);
            GameObject gameObject = Singleton<ObjectsFactory>.Instance.CreateItem(__instance._item, true);
            __instance.Firearms.SetupMod(__instance._slot, gameObject);
            __instance.FirearmsAnimator.Fold(__instance.Weapon.Folded);
            __instance.State = Player.EOperationState.Finished;

            // Begin change (moved from bottom)
            __instance.Controller.InitiateOperation<FirearmController.Idling>().Start(null);
            __instance.CheckUnderbarrelMode(gameObject);
            // End change

            __instance._callback.Succeed();

            __instance.Player.BodyAnimatorCommon.SetFloat(PlayerAnimator.WEAPON_SIZE_MODIFIER_PARAM_HASH, __instance.Weapon.CalculateCellSize().X);
            __instance.Player.UpdateFirstPersonGrip(GripPose.EGripType.Common, __instance.Controller.HandsHierarchy);

            if (__instance._item is Mod mod && mod.HasLightComponent)
            {
                __instance.Player.SendWeaponLightPacket();
            }

            __instance.Controller.WeaponModified();

            return false;
        }
    }
}