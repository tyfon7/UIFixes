using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using Comfort.Common;
using Diz.LanguageExtensions;
using EFT;
using EFT.Communications;
using EFT.InventoryLogic;
using EFT.InventoryLogic.Operations;
using EFT.UI;
using EFT.UI.DragAndDrop;
using EFT.UI.Insurance;
using EFT.UI.Ragfair;
using HarmonyLib;
using Il2CppInterop.Runtime.Injection;
using Il2CppInterop.Runtime.InteropTypes;
using SPTushonka.Reflection.Patching;
using SPTushonka.Reflection.Utils;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace UIFixes;

public static class MultiSelectPatches
{
    // Used to prevent infinite recursion of CanAccept/AcceptItem
    private static bool InPatch = false;

    // Keep track of preview images when dragging
    private static readonly List<Image> Previews = [];

    // Point that various QuickFindPlace overrides should start at
    private static GridItemAddress FindOrigin = null;
    private static bool FindVerticalFirst = false;

    // Prevents QuickFind from attempting a merge
    public static bool DisableMerge = false;

    // Prevents quick moves from considering the current container
    public static bool IgnoreItemParent = false;

    private static bool DisableMagnify = false; // Causes issues during multi drag

    private static readonly Color ValidMoveColor = new(0.06f, 0.38f, 0.06f, 0.57f);

    public static void Enable()
    {
        // Initialization
        new InitializeCommonUIPatch().Enable();
        new InitializeMenuUIPatch().Enable();

        // Selection
        new SelectOnMouseDownPatch().Enable();
        new DeselectOnTradingItemViewClickPatch().Enable();
        new HandleItemViewInitPatch().Enable();
        new HandleItemViewKillPatch().Enable();
        new BeginDragPatch().Enable();
        new EndDragPatch().Enable();
        new KillDraggedItemViewPatch().Enable();
        new DeselectOnLockPatch().Enable();
        new SelectAllPatch().Enable();

        // Workarounds
        new DisableSplitPatch().Enable();
        new DisableSplitTargetPatch().Enable();
        new DisableMagnifyPatch().Enable();
        new MoveOperationDontForgetAboutPinsPatch().Enable();
        new RememberPinOperationsPatch().Enable();

        // Actions
        new ItemViewClickPatch().Enable();
        new ContextActionsPatch().Enable();
        new MoreContextActionsPatch().Enable();
        new ContextActionsInteractivePatch().Enable();
        new AddOfferPatch().Enable();
        new StopProcessesPatch().Enable();

        // GridView
        new GridViewCanAcceptPatch().Enable();
        new GridViewAcceptOncePatch().Enable(); // Debugging
        new ExecutePossibleActionPatch().Enable(); // Debugging
        new GridViewAcceptItemPatch().Enable();
        new GridViewPickTargetPatch().Enable();
        new GridViewDisableHighlightPatch().Enable();
        new GridViewClearTooltipPatch().Enable();

        // SlotView
        new SlotViewCanAcceptPatch().Enable();
        new SlotViewAcceptItemPatch().Enable();

        // Bullets are special
        new LoadMagazinePatch().Enable();
        new LoadWeaponWithAmmoPatch().Enable();
        new LoadMultiBarrelWeaponPatch().Enable();

        // TradingTableGridView
        new TradingTableCanAcceptPatch().Enable();
        new TradingTableAcceptItemPatch().Enable();
        new TradingTableGetHighlightColorPatch().Enable();

        // Various location finding
        new FindSpotKeepRotationPatch().Enable();
        new FindPlaceToPutPatch().Enable();
        new AdjustQuickFindFlagsPatch().Enable();
        new ReorderContainersPatch().Enable();
        new AllowFindSameSpotPatch().Enable();

        // Cylinders
        new ReloadCylinderPatch().Enable();
    }

    public class InitializeCommonUIPatch : ModulePatch
    {
        protected override MethodBase GetTargetMethod()
        {
            return AccessTools.Method(typeof(CommonUI), nameof(CommonUI.Awake));
        }

        [PatchPostfix]
        public static void Postfix(CommonUI __instance)
        {
            Settings.EnableMultiSelect.Bind(enabled =>
            {
                if (enabled)
                {
                    MultiSelect.Initialize();
                }

                var inventoryMultiSelect = __instance.InventoryScreen.transform.Find("Items Panel").gameObject.GetOrAddComponent<DrawMultiSelect>();
                inventoryMultiSelect.enabled = enabled;
                inventoryMultiSelect.Block<AddOfferWindow>();

                __instance.TransferItemsInRaidScreen.GetOrAddComponent<DrawMultiSelect>().enabled = enabled;
                __instance.TransferItemsScreen.GetOrAddComponent<DrawMultiSelect>().enabled = enabled;
                __instance.ScavengerInventoryScreen.GetOrAddComponent<DrawMultiSelect>().enabled = enabled;
            });

            Settings.ShowMultiSelectDebug.Bind(enabled =>
            {
                if (enabled)
                {
                    Singleton<PreloaderUI>.Instance.GetOrAddComponent<MultiSelectDebug>();
                }
                else
                {
                    var debug = Singleton<PreloaderUI>.Instance.GetComponent<MultiSelectDebug>();
                    UnityEngine.Object.Destroy(debug);
                }
            });
        }
    }

    public class InitializeMenuUIPatch : ModulePatch
    {
        protected override MethodBase GetTargetMethod()
        {
            return AccessTools.Method(typeof(MenuUI), nameof(MenuUI.Awake));
        }

        [PatchPostfix]
        public static void Postfix(MenuUI __instance)
        {
            Settings.EnableMultiSelect.Bind(enabled =>
            {
                __instance.TraderScreensGroup.transform.Find("TraderDealScreen").gameObject.GetOrAddComponent<DrawMultiSelect>().enabled = enabled;
                __instance.HideoutMannequinEquipmentScreen.GetOrAddComponent<DrawMultiSelect>().enabled = enabled;
                __instance.HideoutCircleOfCultistsScreen.GetOrAddComponent<DrawMultiSelect>().enabled = enabled;
                __instance.HideoutAreaTransferItemsScreen.GetOrAddComponent<DrawMultiSelect>().enabled = enabled;
            });
        }
    }

    public class SelectOnMouseDownPatch : ModulePatch
    {
        protected override MethodBase GetTargetMethod()
        {
            return AccessTools.Method(typeof(ItemView), nameof(ItemView.OnPointerDown));
        }

        [PatchPostfix]
        public static void Postfix(ItemView __instance, PointerEventData eventData)
        {
            if (!MultiSelect.Enabled || __instance is RagfairNewOfferItemView || __instance is InsuranceItemView)
            {
                return;
            }

            bool ctrlDown = Input.GetKey(KeyCode.LeftControl) || Input.GetKey(KeyCode.RightControl);
            bool shiftDown = Input.GetKey(KeyCode.LeftShift) || Input.GetKey(KeyCode.RightShift);
            bool altDown = Input.GetKey(KeyCode.LeftAlt) || Input.GetKey(KeyCode.RightAlt);

            // If sorting table is open and default shift-click behavior is enabled, don't multiselect
            bool couldBeSortingTableMove = false;
            if (Settings.DefaultSortingTableBind.Value &&
                shiftDown &&
                eventData.button == PointerEventData.InputButton.Left &&
                __instance.ItemController is InventoryController inventoryController)
            {
                SortingTable sortingTable = inventoryController.Inventory.SortingTable;
                if (sortingTable != null && sortingTable.IsNotEmpty && !Plugin.InRaid())
                {
                    couldBeSortingTableMove = true;
                }
            }

            if (Settings.EnableMultiClick.Value &&
                !couldBeSortingTableMove &&
                __instance is GridItemView gridItemView &&
                eventData.button == PointerEventData.InputButton.Left &&
                shiftDown && !ctrlDown && !altDown)
            {
                MultiSelect.Toggle(gridItemView);
                return;
            }

            // Mainly this tests for when selection box is rebound to another mouse button, to enable secondary selection
            if (!couldBeSortingTableMove && shiftDown && Settings.SelectionBoxKey.Value.IsDownIgnoreOthers())
            {
                return;
            }

            if (__instance is not GridItemView gridItemView2 || !MultiSelect.IsSelected(gridItemView2))
            {
                MultiSelect.Clear();
            }
        }
    }

    public class ItemViewClickPatch : ModulePatch
    {
        protected override MethodBase GetTargetMethod()
        {
            return AccessTools.Method(typeof(GridItemView), nameof(GridItemView.OnClick));
        }

        [PatchPrefix]
        [HarmonyPriority(Priority.Last)] // Run last so that other click handlers run before I potentially clear the multi-select
        public static bool Prefix(GridItemView __instance, PointerEventData.InputButton button)
        {
            if (!MultiSelect.Active || button != PointerEventData.InputButton.Left || __instance.ItemUiContext == null || !__instance.IsSearched)
            {
                return true;
            }

            bool ctrlDown = Input.GetKey(KeyCode.LeftControl) || Input.GetKey(KeyCode.RightControl);
            bool shiftDown = Input.GetKey(KeyCode.LeftShift) || Input.GetKey(KeyCode.RightShift);
            bool altDown = Input.GetKey(KeyCode.LeftAlt) || Input.GetKey(KeyCode.RightAlt);

            if (ctrlDown && !shiftDown && !altDown)
            {
                QuickMove(__instance, __instance.ItemUiContext, __instance.ItemController);
                return false;
            }

            if (altDown && !shiftDown && !ctrlDown)
            {
                MultiSelect.EquipAll(__instance.ItemUiContext, true);
                return false;
            }

            if (shiftDown && !ctrlDown && !altDown)
            {
                if (Settings.DefaultSortingTableBind.Value)
                {
                    QuickMove(__instance, __instance.ItemUiContext, __instance.ItemController, true);
                    return false;
                }

                return true;
            }

            // if neither ctrl or shift is down, this is a click to clear
            MultiSelect.Clear();
            return true;
        }

        private static void QuickMove(GridItemView gridItemView, ItemUiContext itemUiContext, ItemController itemController, bool moveToSortingTable = false)
        {
            bool succeeded = true;
            DisableMerge = !Settings.MultiQuickMoveMerge.Value;
            IgnoreItemParent = true;
            Stack<OperationResult> operations = new();
            foreach (var item in MultiSelect.SortedItems())
            {
                OperationResult operation = moveToSortingTable ?
                    itemUiContext.QuickMoveToSortingTable(item.Context, itemController, false /*simulate*/) :
                    itemUiContext.QuickFindAppropriatePlace(item.Context, itemController, false /*forceStash*/, false /*showWarnings*/, false /*simulate*/);
                if (operation.Succeeded)
                {
                    operations.Push(operation);
                }

                // Operations can succeed but then not be allowed to execute for various reasons
                if (operation.Failed || !itemController.CanExecute(operation.Value))
                {
                    succeeded = false;
                    break;
                }

                // Check for partial stack move, move the rest
                if (operation.Value is TransferResult transferResult && transferResult.Item.StackObjectsCount > 0)
                {

                    operation = moveToSortingTable ?
                        itemUiContext.QuickMoveToSortingTable(selectedItemContext, itemController, false /*simulate*/) :
                        itemUiContext.QuickFindAppropriatePlace(selectedItemContext, itemController, false /*forceStash*/, false /*showWarnings*/, false /*simulate*/);
                    if (operation.Succeeded)
                    {
                        operations.Push(operation);
                    }

                    // Operations can succeed but then not be allowed to execute for various reasons
                    if (operation.Failed || !itemController.CanExecute(operation.Value))
                    {
                        succeeded = false;
                        break;
                    }
                }

                if (operation.Value is IDestroyResult destroyResult && destroyResult.ItemsDestroyRequired)
                {
                    NotificationManager.DisplayWarningNotification(new DiscardLimitsReachedError(gridItemView.Item, destroyResult.ItemsToDestroy).GetLocalizedDescription(), ENotificationDurationType.Default);
                    succeeded = false;
                    break;
                }
            }

            DisableMerge = false;
            IgnoreItemParent = false;

            if (succeeded)
            {
                string itemSound = gridItemView.Item.ItemSound;

                // We didn't simulate because we needed each result to depend on the last, but we have to undo before we actually do :S
                Stack<OperationResult> networkOps = new();
                while (operations.Any())
                {
                    OperationResult operation = operations.Pop();
                    operation.Value.RollBack();
                    networkOps.Push(operation);
                }

                while (networkOps.Any())
                {
                    itemController.RunNetworkTransaction(networkOps.Pop().Value, null);
                }

                itemUiContext.Tooltip?.Close();

                Singleton<GUISounds>.Instance.PlayItemSound(itemSound, EInventorySoundType.pickup, false);
            }
            else
            {
                while (operations.Any())
                {
                    operations.Pop().Value?.RollBack();
                }
            }
        }
    }

    public class SelectAllPatch : ModulePatch
    {
        protected override MethodBase GetTargetMethod()
        {
            return AccessTools.DeclaredMethod(typeof(ItemView), nameof(ItemView.Update));
        }

        [PatchPostfix]
        public static void Postfix(ItemView __instance)
        {
            if (!MultiSelect.Enabled || __instance is not GridItemView gridItemView || !gridItemView.IsSearched)
            {
                return;
            }

            if (!Settings.SelectAllOfTypeKeyBind.Value.IsDown())
            {
                return;
            }

            if (__instance.Item == null || //empty 
                __instance.ItemUiContext == null || // UI not initialized
                __instance.ItemUiContext.CurrentItemContext != __instance.ItemContext || // different item is under cursor
                __instance.ItemUiContext._dragItemContext != null) // something is being dragged
            {
                return;
            }

            // Some places have a GridsView, some have one grid
            GridView[] grids = null;
            var gridsView = __instance.GetComponentInParent<ContainedGridsView>();
            if (gridsView != null)
            {
                grids = gridsView.GridViews;
            }
            else
            {
                var grid = __instance.GetComponentInParent<GridView>();
                if (grid != null)
                {
                    grids = [grid];
                }
            }

            MultiSelect.SelectAll(__instance.Item.TemplateId, grids);
        }
    }

    public class ContextActionsPatch : ModulePatch
    {
        protected override MethodBase GetTargetMethod()
        {
            return AccessTools.Method(typeof(BaseItemContextInteractions), nameof(BaseItemContextInteractions.ExecuteInteractionInternal));
        }

        [PatchPrefix]
        public static bool Prefix(BaseItemContextInteractions __instance, EItemInfoButton interaction)
        {
            if (!MultiSelect.Active)
            {
                return true;
            }

            switch (interaction)
            {
                case EItemInfoButton.Unload:
                    MultiSelect.UnloadAll(__instance.ItemUiContext, false);
                    return false;
                case EItemInfoButton.Equip:
                    MultiSelect.EquipAll(__instance.ItemUiContext, false);
                    return false;
                case EItemInfoButton.Unequip:
                    MultiSelect.UnequipAll(__instance.ItemUiContext, false);
                    return false;
                case EItemInfoButton.UnloadAmmo:
                    MultiSelect.UnloadAmmoAll(__instance.ItemUiContext, false);
                    return false;
                case EItemInfoButton.Uninstall:
                    MultiSelect.UninstallAll(__instance.ItemUiContext, false);
                    return false;
                case EItemInfoButton.Unpack:
                    MultiSelect.UnpackAll(__instance.ItemUiContext, false);
                    return false;
                case EItemInfoButton.SetPin:
                case EItemInfoButton.SetUnPin:
                    MultiSelect.PinAll(__instance.ItemUiContext);
                    return false;
                case EItemInfoButton.SetLock:
                case EItemInfoButton.SetUnLock:
                    MultiSelect.LockAll(__instance.ItemUiContext);
                    return false;
                default:
                    // Add Offer is implemented in its own patch
                    return true;
            }
        }
    }

    public class MoreContextActionsPatch : ModulePatch
    {
        protected override MethodBase GetTargetMethod()
        {
            return AccessTools.Method(typeof(BaseInventoryItemContextInteractions), nameof(BaseInventoryItemContextInteractions.ExecuteInteractionInternal));
        }

        [PatchPrefix]
        public static bool Prefix(BaseInventoryItemContextInteractions __instance, EItemInfoButton interaction)
        {
            if (!MultiSelect.Active)
            {
                return true;
            }

            switch (interaction)
            {
                case EItemInfoButton.Load:
                    MultiSelect.LoadAll(__instance.ItemUiContext, __instance._collections, false);
                    return false;
                case EItemInfoButton.Install:
                    MultiSelect.InstallAll(__instance.ItemUiContext, false);
                    return false;
                default:
                    return true;
            }
        }
    }

    public class ContextActionsInteractivePatch : ModulePatch
    {
        protected override MethodBase GetTargetMethod()
        {
            return AccessTools.Method(typeof(BaseItemContextInteractions), nameof(BaseItemContextInteractions.IsInteractive));
        }

        // Postfix so it only runs on failure and can possibly retain original error
        [PatchPostfix]
        public static void Postfix(BaseItemContextInteractions __instance, EItemInfoButton button, ref IResult __result)
        {
            if (__result.Succeed || !MultiSelect.Active || MultiSelect.CountingInteractions)
            {
                return;
            }

            if (MultiSelect.InteractionCount(button, __instance.ItemUiContext) > 0)
            {
                __result = SuccessfulResult.New;
            }
        }
    }

    public class AddOfferPatch : ModulePatch
    {
        protected override MethodBase GetTargetMethod()
        {
            return AccessTools.DeclaredMethod(typeof(AddOfferWindow), nameof(AddOfferWindow.Show));
        }

        [PatchPostfix]
        public static void Postfix(AddOfferWindow __instance, Item itemToSelect, ItemUiContext itemUiContext)
        {
            if (itemToSelect == null || !MultiSelect.Active || !MultiSelect.AreSameTemplate())
            {
                return;
            }

            var taskSerializer = MultiSelect.CreateTaskSerializer(itemUiContext.gameObject);
            taskSerializer.Initialize(
                MultiSelect.Items.Where(i => i.Item != itemToSelect),
                ic => __instance._offerContext.SelectItem(ic.Item));
        }
    }

    public class StopProcessesPatch : ModulePatch
    {
        protected override MethodBase GetTargetMethod()
        {
            return AccessTools.DeclaredMethod(typeof(Player.PlayerInventoryController), nameof(Player.PlayerInventoryController.StopProcesses));
        }

        [PatchPostfix]
        public static void Postfix(Player.PlayerInventoryController __instance)
        {
            if (__instance.Profile == PatchConstants.BackEndSession.Profile)
            {
                MultiSelect.StopLoading();
            }
        }
    }

    // TradingItemView overrides GridItemView.OnClick and doesn't call base
    public class DeselectOnTradingItemViewClickPatch : ModulePatch
    {
        protected override MethodBase GetTargetMethod()
        {
            return AccessTools.Method(typeof(TradingItemView), nameof(TradingItemView.OnClick));
        }

        [PatchPostfix]
        public static void Postfix(TradingItemView __instance, PointerEventData.InputButton button)
        {
            if (__instance is not TradingPlayerItemView)
            {
                return;
            }

            // Mousedown handles most things, just need to handle the non-shift click of a selected item
            if (button == PointerEventData.InputButton.Left && !Input.GetKey(KeyCode.LeftShift) && !Input.GetKey(KeyCode.RightShift))
            {
                MultiSelect.Clear();
            }
        }
    }

    public class HandleItemViewInitPatch : ModulePatch
    {
        protected override MethodBase GetTargetMethod()
        {
            return AccessTools.DeclaredMethod(typeof(ItemView), nameof(ItemView.Init));
        }

        [PatchPostfix]
        public static void Postfix(ItemView __instance)
        {
            if (!MultiSelect.Active || __instance is not GridItemView gridItemView)
            {
                return;
            }

            MultiSelect.OnNewItemView(gridItemView);
        }
    }

    public class HandleItemViewKillPatch : ModulePatch
    {
        protected override MethodBase GetTargetMethod()
        {
            return AccessTools.Method(typeof(ItemView), nameof(ItemView.Kill));
        }

        [PatchPrefix]
        public static void Prefix(ItemView __instance)
        {
            if (!MultiSelect.Active)
            {
                return;
            }

            if (__instance is GridItemView gridItemView)
            {
                MultiSelect.OnKillItemView(gridItemView);
            }
        }
    }

    public class BeginDragPatch : ModulePatch
    {
        protected override MethodBase GetTargetMethod()
        {
            return AccessTools.Method(typeof(ItemView), nameof(ItemView.OnBeginDrag));
        }

        [PatchPrefix]
        public static bool Prefix()
        {
            // Disable drag if shift is down
            return !Input.GetKey(KeyCode.LeftShift) && !Input.GetKey(KeyCode.RightShift);
        }

        [PatchPostfix]
        public static void Postfix(ItemView __instance)
        {
            if (!MultiSelect.Active)
            {
                return;
            }

            MultiSelect.ShowDragCount(__instance.DraggedItemView);
        }
    }

    public class EndDragPatch : ModulePatch
    {
        protected override MethodBase GetTargetMethod()
        {
            return AccessTools.Method(typeof(ItemView), nameof(ItemView.OnEndDrag));
        }

        [PatchPostfix]
        public static void Postfix()
        {
            HidePreviews();
        }
    }

    public class KillDraggedItemViewPatch : ModulePatch
    {
        protected override MethodBase GetTargetMethod()
        {
            return AccessTools.Method(typeof(DraggedItemView), nameof(DraggedItemView.Kill));
        }

        [PatchPostfix]
        public static void Postfix(DraggedItemView __instance)
        {
            MultiSelect.HideDragCount(__instance);
        }
    }

    public class DeselectOnLockPatch : ModulePatch
    {
        protected override MethodBase GetTargetMethod()
        {
            return AccessTools.Method(typeof(ItemManipulator), nameof(ItemManipulator.SetPinLockState));
        }

        [PatchPostfix]
        public static void Postfix(Item item, EItemPinLockState state, bool simulate)
        {
            if (state == EItemPinLockState.Locked && !simulate)
            {
                MultiSelect.OnItemLocked(item);
            }
        }
    }

    // MagnifyIfPossible gets called when a dynamic grid (sorting table) resizes. It causes GridViews to be killed and recreated asynchronously (!)
    // This causes all sorts of issues with multiselect move, as there are race conditions and items get dropped and views duplicated
    // I'm not 100% sure what it does, it appears to be trying to unload items that may now be out of sight, an optimization I'm willing
    // to sacrifice for this actually work properly.
    public class DisableMagnifyPatch : ModulePatch
    {
        protected override MethodBase GetTargetMethod()
        {
            return AccessTools.Method(typeof(GridView), nameof(GridView.MagnifyIfPossible), []);
        }

        [PatchPrefix]
        public static bool Prefix()
        {
            return !DisableMagnify;
        }
    }

    // ItemManipulator.Move doesn't properly rollback pin changes in the case of errors. The pin changes get remembered by the MoveResult,
    // but if there is an error before that object is created, the list of pin operations is dropped on the ground
    private static readonly Stack<IRollable> MovePinOperations = [];

    public class MoveOperationDontForgetAboutPinsPatch : ModulePatch
    {
        protected override MethodBase GetTargetMethod()
        {
            return AccessTools.Method(typeof(ItemManipulator), nameof(ItemManipulator.Move));
        }

        [PatchPrefix]
        public static bool Prefix(Item item, ref OperationResult<MoveResult> __result, bool __runOriginal, out bool __state)
        {
            __state = false;
            if (!__runOriginal)
            {
                return false;
            }

            // Move needs a source address. A world item's address can have no parent item.
            if (item is { CurrentAddress: null })
            {
                __result = new NoPossibleActionsError(item);
                return false;
            }

            __state = true;
            RememberPinOperationsPatch.Enabled = true;
            return true;
        }

        [PatchPostfix]
        public static void Postfix(OperationResult<MoveResult> __result, bool simulate, bool __state)
        {
            if (!__state)
            {
                return;
            }

            if (!simulate && __result.Failed)
            {
                while (MovePinOperations.Count > 0)
                {
                    MovePinOperations.Pop().RollBack();
                }
            }
            else
            {
                MovePinOperations.Clear();
            }

            RememberPinOperationsPatch.Enabled = false;
        }
    }

    public class RememberPinOperationsPatch : ModulePatch
    {
        public static bool Enabled = false;

        protected override MethodBase GetTargetMethod()
        {
            return AccessTools.Method(typeof(ItemManipulator), nameof(ItemManipulator.SetPinLockState));
        }

        [PatchPostfix]
        public static void Postfix(OperationResult<SetPinLockResult> __result, bool simulate)
        {
            if (Enabled && !simulate && __result.Succeeded)
            {
                MovePinOperations.Push(__result.Value);
            }
        }
    }

    public class GridViewCanAcceptPatch : ModulePatch
    {
        protected override MethodBase GetTargetMethod()
        {
            return AccessTools.Method(typeof(GridView), nameof(GridView.CanAccept));
        }

        [PatchPrefix]
        public static bool Prefix(
            GridView __instance,
            DragItemContext itemContext,
            ItemContext targetItemContext,
            ref OperationResult operation,
            ref bool __result)
        {
            if (!MultiSelect.Active)
            {
                return true;
            }

            if (InPatch)
            {
                Plugin.Instance.Log.LogDebug($"CanAccept real method started. item={itemContext.Item}, target={targetItemContext?.Item}");
                return true;
            }
            else
            {
                Plugin.Instance.Log.LogDebug($"CanAccept patch started. item={itemContext.Item}, target={targetItemContext?.Item}");
            }

            MultiGrid.Cache(__instance);

            // Reimplementing this in order to control the simulate param. Need to *not* simulate, 
            // then rollback myself in order to test multiple items going in
            operation = default;
            __result = false;

            HidePreviews();

            if (__instance.Grid == null || __instance._nonInteractable)
            {
                return false;
            }

            if (targetItemContext != null && !targetItemContext.ModificationAvailable)
            {
                operation = new Grid.ModificationUnavailable(__instance.Grid);
                return false;
            }

            Item item = itemContext.Item;
            ItemAddress itemAddress = itemContext.ItemAddress;
            if (itemAddress == null)
            {
                return false;
            }

            LocationInGrid hoveredLocation = __instance.CalculateItemLocation(itemContext);
            if ((Il2CppObjectBase)itemAddress.Container == __instance.Grid && __instance.Grid.GetItemLocation(item) == hoveredLocation)
            {
                return false;
            }

            GridItemAddress hoveredAddress = new Grid.ProtectedGridItemAddress(__instance.Grid, hoveredLocation);
            if (item.CheckAction(hoveredAddress).Failed)
            {
                return false;
            }

            Plugin.Instance.Log.LogDebug($"CanAccept patch past all checks, beginning processing");

            Item targetItem = targetItemContext != null ? __instance.GetTargetItem(targetItemContext) : null;

            DisableMerge = targetItem == null;
            DisableMagnify = true;
            bool isGridPlacement = targetItem == null;

            // If everything selected is the same type and is a stackable type, allow partial success
            bool allowPartialSuccess = targetItem != null &&
                itemContext.Item is StackableItem &&
                MultiSelect.Items.All(i => i.Item.TemplateId == itemContext.Item.TemplateId);

            Stack<OperationResult> operations = new();
            foreach (DragItemContext dragItemContext in MultiSelect.SortedItems(itemContext).Select(i => i.Context))
            {
                if (isGridPlacement)
                {
                    FindOrigin = GetTargetGridAddress(itemContext, dragItemContext, hoveredAddress);
                    Plugin.Instance.Log.LogDebug($"CanAcceptPatch processing {dragItemContext.Item} FindOrigin={FindOrigin}");

                    FindVerticalFirst = dragItemContext.ItemRotation == ItemRotation.Vertical;
                }

                if (targetItem is SortingTable)
                {
                    operation = __instance._itemUiContext.QuickMoveToSortingTable(dragItemContext, __instance._itemController, false /* simulate */);
                }
                else
                {
                    operation = targetItem != null
                        ? __instance._itemController.ExecutePossibleAction(dragItemContext, targetItem, false /* splitting */, false /* simulate */)
                        : __instance._itemController.ExecutePossibleAction(dragItemContext, hoveredAddress, false /* splitting */, false /* simulate */);
                }

                Plugin.Instance.Log.LogDebug($"CanAcceptPatch {dragItemContext.Item} operation succeeded={operation.Succeeded}");
                FindOrigin = null;
                FindVerticalFirst = false;

                // Moving item to the same place, not a problem. Use a no-op move
                if (operation.Error is ItemManipulator.ItemAlreadyThereError)
                {
                    operation = new(new IgnoreDiscardLimitsResult());
                }

                if (__result = operation.Succeeded)
                {
                    operations.Push(operation);
                    if (targetItem != null && isGridPlacement) // targetItem was originally null so this is the rest of the items
                    {
                        ShowPreview(__instance, dragItemContext, operation);
                    }
                }
                else
                {
                    if (operation.Error is NoFreeSpaceError noRoomError)
                    {
                        // Wrap this error to display it
                        operation = new(new DisplayableErrorWrapper(noRoomError));
                    }

                    break;
                }

                // Set this after the first one
                targetItem ??= __instance.Grid.ParentItem;
            }

            Plugin.Instance.Log.LogDebug($"CanAccept successes: {operations.Count}/{MultiSelect.Count}");

            DisableMerge = false;

            if (allowPartialSuccess && operations.Any())
            {
                __result = true;
            }

            if (!__result)
            {
                HidePreviews();
            }
            else
            {
                // In success, we want operation to be the first (last in stack), to represent the item being dragged
                operation = operations.Last();
            }

            // Didn't simulate so now undo
            while (operations.Any())
            {
                operations.Pop().Value?.RollBack();
            }

            DisableMagnify = false;

            // result and operation are set to the last one that completed - so success if they all passed, or the first failure
            return false;
        }

        [PatchPostfix]
        public static void Postfix(ref OperationResult operation)
        {
            if (InPatch)
            {
                string result = operation.Succeeded ? "success" : operation.Error.ToString();
                Plugin.Instance.Log.LogDebug($"CanAccept real method postfix result: {result}");
            }
        }

        // GridView.HighlightItemViewPosition has a blacklist of errors it won't show, but it shows other types.
        // Wrapping an error can get past that
        private class DisplayableErrorWrapper : InventoryError
        {
            private readonly InventoryError _error;

            public DisplayableErrorWrapper(InventoryError error) : base(ClassInjector.DerivedConstructorPointer<DisplayableErrorWrapper>())
            {
                _error = error;
            }

            public DisplayableErrorWrapper(IntPtr ptr) : base(ptr) { }

            public override string ToString()
            {
                return _error.ToString();
            }

            public override string GetLocalizedDescription()
            {
                return _error.GetLocalizedDescription();
            }
        }
    }

    public class GridViewAcceptOncePatch : ModulePatch
    {
        protected override MethodBase GetTargetMethod()
        {
            return AccessTools.Method(typeof(GridView), nameof(GridView.AcceptOnce));
        }

        [PatchPrefix]
        public static void Prefix(DragItemContext itemContext, ItemContext targetItemContext)
        {
            if (!MultiSelect.Active)
            {
                return;
            }

            Plugin.Instance.Log.LogDebug($"AcceptOnce started. item={itemContext.Item}, target={targetItemContext?.Item}");
        }

        [PatchPostfix]
        public static async void Postfix(Il2CppTasks.Task<OperationResult> __result)
        {
            if (!MultiSelect.Active)
            {
                return;
            }

            await __result;

            string result = __result.Result.Succeeded ? "success" : __result.Result.Error.ToString();
            Plugin.Instance.Log.LogDebug($"AcceptOnce result: {result}");
        }
    }

    public class ExecutePossibleActionPatch : ModulePatch
    {
        protected override MethodBase GetTargetMethod()
        {
            return AccessTools.Method(typeof(ItemController), nameof(ItemController.ExecutePossibleAction), [typeof(ItemContext), typeof(ItemAddress), typeof(bool), typeof(bool)]);
        }

        [PatchPrefix]
        public static void Prefix(ItemContext itemContext, ItemAddress to, bool partialTransferOnly, bool simulate)
        {
            Plugin.Instance.Log.LogDebug("ExecutePossibleAction start");
        }

        [PatchPostfix]
        public static void Postfix()
        {
            Plugin.Instance.Log.LogDebug("ExecutePossibleAction end");
        }
    }

    public class GridViewAcceptItemPatch : ModulePatch
    {
        protected override MethodBase GetTargetMethod()
        {
            return AccessTools.Method(typeof(GridView), nameof(GridView.AcceptItem));
        }

        [PatchPrefix]
        public static bool Prefix(
            GridView __instance,
            DragItemContext itemContext,
            ItemContext targetItemContext,
            ref Il2CppTasks.Task __result)
        {
            // Need to fully implement AcceptItem for the sorting table - normally that just uses null targetItemContext
            if (InPatch && targetItemContext?.Item is SortingTable)
            {
                MoveToSortingTable(itemContext, __instance._itemUiContext, __instance._itemController);
                __result = Il2CppTasks.Task.CompletedTask;
                return false;
            }

            if (!MultiSelect.Active)
            {
                return true;
            }

            if (InPatch)
            {
                Plugin.Instance.Log.LogDebug($"AcceptItem real method started. item={itemContext.Item}, target={targetItemContext?.Item}");
                return true;
            }
            else
            {
                Plugin.Instance.Log.LogDebug($"AcceptItem patch started. item={itemContext.Item}, target={targetItemContext?.Item}");
            }

            InPatch = true;
            DisableMerge = targetItemContext == null;

            LocationInGrid hoveredLocation = __instance.CalculateItemLocation(itemContext);
            GridItemAddress hoveredAddress = new Grid.ProtectedGridItemAddress(__instance.Grid, hoveredLocation);

            if (targetItemContext == null && __instance.Grid.ParentItem is SortingTable)
            {
                // Sorting table will need a targetItemContext. Dunno if this is the right type but all it needs is the .Item property
                targetItemContext = new DefaultItemContext(__instance.Grid.ParentItem, EItemViewType.Empty);
            }

            var serializer = MultiSelect.CreateTaskSerializer(__instance.gameObject);
            __result = serializer.Initialize(
                MultiSelect.SortedItems(itemContext),
                async item =>
                {
                    Plugin.Instance.Log.LogDebug($"AcceptItem processing item: {item.Item}");
                    FindOrigin = GetTargetGridAddress(itemContext, item.Context, hoveredAddress);
                    Plugin.Instance.Log.LogDebug($"AcceptItem FindOrigin: {FindOrigin}");
                    FindVerticalFirst = item.Context.ItemRotation == ItemRotation.Vertical;

                    // Depending on a bunch of stuff and special cases for bullets, need to await different things
                    if (!Plugin.InRaid() || item.Item is not Ammo)
                    {
                        using var watcher = NetworkTransactionWatcher.WatchNext();
                        await __instance.AcceptItem(item.Context, targetItemContext);

                        // I have no way of knowing that AcceptItem succeeded - it doesn't wait
                        // To allow partial success, there will be failures
                        // The network call should have least started by now in the success case
                        if (watcher.Started())
                        {
                            await watcher.Task;
                        }

                        return;
                    }

                    // InRaid and dealing with bullets
                    await __instance.AcceptItem(item.Context, targetItemContext); // Will return immediately
                    if (targetItemContext?.Item is Magazine)
                    {
                        await (LoadMagazinePatch.CurrentTask ?? Il2CppTasks.Task.CompletedTask);
                        LoadMagazinePatch.CurrentTask = null;
                    }
                    else if (targetItemContext?.Item is Weapon weapon)
                    {
                        if (weapon.SupportsInternalReload)
                        {
                            await (LoadWeaponWithAmmoPatch.CurrentTask ?? Il2CppTasks.Task.CompletedTask);
                            LoadWeaponWithAmmoPatch.CurrentTask = null;
                        }
                        else if (weapon.IsMultiBarrel)
                        {
                            await (LoadMultiBarrelWeaponPatch.CurrentTask ?? Il2CppTasks.Task.CompletedTask);
                            LoadMultiBarrelWeaponPatch.CurrentTask = null;
                        }
                    }
                });

            // Setting the fallback after initializing means it only applies after the first item is already moved
            GridViewPickTargetPatch.FallbackResult = __instance.Grid.ParentItem;

            Action<Il2CppTasks.Task> continuation = _ =>
            {
                InPatch = false;
                FindOrigin = null;
                FindVerticalFirst = false;
                DisableMerge = false;
                GridViewPickTargetPatch.FallbackResult = null;
            };
            __result.ContinueWith(continuation);

            return false;
        }

        private static void MoveToSortingTable(DragItemContext itemContext, ItemUiContext itemUiContext, ItemController itemController)
        {
            OperationResult operation = itemUiContext.QuickMoveToSortingTable(itemContext, itemController, true);
            if (operation.Failed || !itemController.CanExecute(operation.Value))
            {
                return;
            }

            itemController.RunNetworkTransaction(operation.Value, null);

            itemUiContext.Tooltip?.Close();

            Singleton<GUISounds>.Instance.PlayItemSound(itemContext.Item.ItemSound, EInventorySoundType.pickup, false);
        }
    }

    public class AdjustQuickFindFlagsPatch : ModulePatch
    {
        protected override MethodBase GetTargetMethod()
        {
            return AccessTools.Method(typeof(ItemManipulator), nameof(ItemManipulator.QuickFindAppropriatePlace));
        }

        [PatchPrefix]
        [HarmonyPriority(Priority.Last)] // Run after QuickMoveToContainer, which makes assumptions based on the order field
        public static void Prefix(ref ItemManipulator.EMoveItemOrder order)
        {
            if (!MultiSelect.Active)
            {
                return;
            }

            if (DisableMerge)
            {
                order &= ~ItemManipulator.EMoveItemOrder.TryMerge;
            }

            if (IgnoreItemParent)
            {
                order |= ItemManipulator.EMoveItemOrder.IgnoreItemParent;
            }
        }
    }

    public class GridViewPickTargetPatch : ModulePatch
    {
        public static Item FallbackResult = null;

        protected override MethodBase GetTargetMethod()
        {
            return AccessTools.Method(typeof(GridView), nameof(GridView.GetTargetItem));
        }

        [PatchPostfix]
        public static void Postfix(ref Item __result)
        {
            __result ??= FallbackResult;
        }
    }

    public class GridViewDisableHighlightPatch : ModulePatch
    {
        protected override MethodBase GetTargetMethod()
        {
            return AccessTools.Method(typeof(GridView), nameof(GridView.DisableHighlight));
        }

        [PatchPostfix]
        public static void Postfix()
        {
            HidePreviews();
        }
    }

    // BSG forgets to clear their own tooltip if there's no error. They only clear it if there IS an error that they don't care about
    public class GridViewClearTooltipPatch : ModulePatch
    {
        protected override MethodBase GetTargetMethod()
        {
            return AccessTools.Method(typeof(GridView), nameof(GridView.HighlightItemViewPosition));
        }

        [PatchPrefix]
        public static void Prefix(GridView __instance)
        {
            if (__instance._itemUiContext.Tooltip.isActiveAndEnabled)
            {
                __instance._itemUiContext.Tooltip.Close();
            }
        }
    }

    public class SlotViewCanAcceptPatch : ModulePatch
    {
        protected override MethodBase GetTargetMethod()
        {
            return AccessTools.Method(typeof(SlotView), nameof(SlotView.CanAccept));
        }

        [PatchPrefix]
        public static bool Prefix(SlotView __instance, ItemContext targetItemContext, ref OperationResult operation, ref bool __result)
        {
            if (InPatch || !MultiSelect.Active)
            {
                return true;
            }

            // Reimplementing this in order to control the simulate param. Need to *not* simulate, then rollback myself in order to test
            // multiple items going in
            if (targetItemContext != null && !targetItemContext.ModificationAvailable ||
                __instance.ParentItemContext != null && !__instance.ParentItemContext.ModificationAvailable)
            {
                operation = new Grid.ModificationUnavailable(__instance.Slot);
                return false;
            }

            Stack<OperationResult> operations = new();
            foreach (DragItemContext itemContext in MultiSelect.SortedItems().Select(i => i.Context))
            {
                __result = itemContext.CanAccept(__instance.Slot, __instance.ItemController, out operation, false /* simulate */);
                if (operation.Succeeded)
                {
                    operations.Push(operation);
                }
                else if (operation.Error is ItemManipulator.ItemAlreadyThereError)
                {
                    // Moving item to the same place, cool, not a problem
                    __result = true;
                }
                else
                {
                    break;
                }
            }

            // Didn't simulate so now undo
            while (operations.Any())
            {
                operations.Pop().Value?.RollBack();
            }

            // result and operation are set to the last one that completed - so success if they all passed, or the first failure
            return false;
        }
    }

    public class SlotViewAcceptItemPatch : ModulePatch
    {
        protected override MethodBase GetTargetMethod()
        {
            return AccessTools.Method(typeof(SlotView), nameof(SlotView.AcceptItem));
        }

        [PatchPrefix]
        public static bool Prefix(SlotView __instance, ItemContext targetItemContext, ref Il2CppTasks.Task __result)
        {
            if (InPatch || !MultiSelect.Active)
            {
                return true;
            }

            InPatch = true;

            var slotView = __instance;
            var slotViewName = __instance.transform.name;
            var parentTransform = __instance.transform.parent;
            var serializer = MultiSelect.CreateTaskSerializer(__instance is ModSlotView ? parentTransform.gameObject : __instance.gameObject);
            __result = serializer.Initialize(
                MultiSelect.SortedItems(),
                async item =>
                {
                    // There is a case with SlotViews where the slot view is recreated after each item, so I need to check and refind the instance)
                    if (slotView == null)
                    {
                        if (parentTransform == null)
                        {
                            return;
                        }

                        var child = parentTransform.Find(slotViewName);
                        if (child != null)
                        {
                            slotView = child.GetComponent<SlotView>();
                        }

                        if (slotView == null)
                        {
                            return;
                        }
                    }

                    // Depending on a bunch of stuff and special cases for bullets, need to await different things
                    if (!Plugin.InRaid() || item.Item is not Ammo)
                    {
                        using var watcher = NetworkTransactionWatcher.WatchNext();
                        await slotView.AcceptItem(item.Context, targetItemContext);

                        // I have no way of knowing that AcceptItem succeeded -it doesn't wait
                        // To allow partial success, there will be failures
                        // The network call should have least started by now in the success case
                        if (watcher.Started())
                        {
                            await watcher.Task;
                        }

                        return;
                    }

                    // InRaid and dealing with bullets
                    await slotView.AcceptItem(item.Context, targetItemContext); // Will return immediately
                    if (targetItemContext?.Item is Magazine)
                    {
                        await (LoadMagazinePatch.CurrentTask ?? Il2CppTasks.Task.CompletedTask);
                        LoadMagazinePatch.CurrentTask = null;
                    }
                    else if (targetItemContext?.Item is Weapon weapon)
                    {
                        if (weapon.SupportsInternalReload)
                        {
                            await (LoadWeaponWithAmmoPatch.CurrentTask ?? Il2CppTasks.Task.CompletedTask);
                            LoadWeaponWithAmmoPatch.CurrentTask = null;
                        }
                        else if (weapon.IsMultiBarrel)
                        {
                            await (LoadMultiBarrelWeaponPatch.CurrentTask ?? Il2CppTasks.Task.CompletedTask);
                            LoadMultiBarrelWeaponPatch.CurrentTask = null;
                        }
                    }
                });

            Action<Il2CppTasks.Task> continuation = _ => InPatch = false;
            __result.ContinueWith(continuation);

            return false;
        }
    }

    public class LoadMagazinePatch : ModulePatch
    {
        public static Il2CppTasks.Task<IResult> CurrentTask;

        protected override MethodBase GetTargetMethod()
        {
            return AccessTools.DeclaredMethod(typeof(Player.PlayerInventoryController), nameof(Player.PlayerInventoryController.LoadMagazine));
        }

        [PatchPostfix]
        public static void Postfix(Il2CppTasks.Task<IResult> __result)
        {
            CurrentTask = __result;
        }
    }
    public class LoadWeaponWithAmmoPatch : ModulePatch
    {
        public static Il2CppTasks.Task<IResult> CurrentTask;

        protected override MethodBase GetTargetMethod()
        {
            return AccessTools.DeclaredMethod(typeof(Player.PlayerInventoryController), nameof(Player.PlayerInventoryController.LoadWeaponWithAmmo));
        }

        [PatchPostfix]
        public static void Postfix(Il2CppTasks.Task<IResult> __result)
        {
            CurrentTask = __result;
        }
    }

    public class ReloadCylinderPatch : ModulePatch
    {
        protected override MethodBase GetTargetMethod()
        {
            return AccessTools.DeclaredMethod(typeof(Player.FirearmController), nameof(Player.FirearmController.ReloadCylinderMagazine));
        }

        [PatchPrefix]
        public static void Prefix(ref AmmoPack ammoPack)
        {
            if (!MultiSelect.Active)
            {
                return;
            }

            Il2CppCollections.List<Ammo> ammo = [];
            foreach (var item in MultiSelect.Items)
            {
                if (item.Item is Ammo ammoItem)
                {
                    ammo.Add(ammoItem);
                }
            }

            ammoPack = new AmmoPack(ammo);
        }
    }

    public class LoadMultiBarrelWeaponPatch : ModulePatch
    {
        public static Il2CppTasks.Task<IResult> CurrentTask;

        protected override MethodBase GetTargetMethod()
        {
            return AccessTools.DeclaredMethod(typeof(Player.PlayerInventoryController), nameof(Player.PlayerInventoryController.LoadMultiBarrelWeapon));
        }

        [PatchPostfix]
        public static void Postfix(Il2CppTasks.Task<IResult> __result)
        {
            CurrentTask = __result;
        }
    }

    public class TradingTableCanAcceptPatch : ModulePatch
    {
        protected override MethodBase GetTargetMethod()
        {
            return AccessTools.Method(typeof(TradingTableGridView), nameof(TradingTableGridView.CanAccept));
        }

        [PatchPrefix]
        public static bool Prefix(TradingTableGridView __instance, DragItemContext itemContext, ref OperationResult operation, ref bool __result)
        {
            if (!MultiSelect.Active)
            {
                return true;
            }

            operation = default;
            __result = false;

            HidePreviews();

            bool firstItem = true;

            LocationInGrid hoveredLocation = __instance.CalculateItemLocation(itemContext);
            GridItemAddress hoveredAddress = new Grid.ProtectedGridItemAddress(__instance.Grid, hoveredLocation);

            DisableMerge = true;

            Stack<OperationResult> operations = new();
            foreach (DragItemContext selectedItemContext in MultiSelect.SortedItems(itemContext).Select(i => i.Context))
            {
                if (__instance._traderAssortment.CanPrepareItemToSell(selectedItemContext.Item))
                {
                    FindOrigin = GetTargetGridAddress(itemContext, selectedItemContext, hoveredAddress);
                    FindVerticalFirst = selectedItemContext.ItemRotation == ItemRotation.Vertical;

                    operation = firstItem ?
                        ItemManipulator.Move(
                            selectedItemContext.Item,
                            new Grid.ProtectedGridItemAddress(__instance.Grid, __instance.CalculateItemLocation(selectedItemContext)),
                            __instance._traderAssortment.TraderController,
                            false) :
                        ItemManipulator.QuickFindAppropriatePlace(
                            selectedItemContext.Item,
                            __instance._traderAssortment.TraderController,
                            new Il2CppCollections.List<CompoundItem> { __instance.Grid.ParentItem },
                            ItemManipulator.EMoveItemOrder.Apply,
                            false);

                    FindVerticalFirst = false;

                    if (__result = operation.Succeeded)
                    {
                        operations.Push(operation);
                        if (!firstItem) // targetItem was originally null so this is the rest of the items
                        {
                            ShowPreview(__instance, selectedItemContext, operation);
                        }
                    }
                    else
                    {
                        break;
                    }
                }
                else
                {
                    operation = default;
                    __result = false;
                    break;
                }

                firstItem = false;
            }

            DisableMerge = false;
            FindOrigin = null;

            if (!__result)
            {
                HidePreviews();
            }

            // Didn't simulate so now undo
            while (operations.Any())
            {
                operations.Pop().Value?.RollBack();
            }

            return false;
        }
    }

    public class TradingTableAcceptItemPatch : ModulePatch
    {
        protected override MethodBase GetTargetMethod()
        {
            return AccessTools.Method(typeof(TradingTableGridView), nameof(TradingTableGridView.AcceptItem));
        }

        [PatchPrefix]
        public static bool Prefix(TradingTableGridView __instance, DragItemContext itemContext, ref Il2CppTasks.Task __result)
        {
            if (!MultiSelect.Active)
            {
                return true;
            }

            LocationInGrid hoveredLocation = __instance.CalculateItemLocation(itemContext);
            GridItemAddress hoveredAddress = new Grid.ProtectedGridItemAddress(__instance.Grid, hoveredLocation);

            itemContext.DragCancelled();
            __instance._traderAssortment.PrepareToSell(itemContext.Item, hoveredLocation);
            itemContext.CloseDependentWindows();

            DisableMerge = true;

            // For the rest of the items, still need to use quickfind
            foreach (DragItemContext selectedItemContext in MultiSelect.SortedItems(itemContext, false).Select(i => i.Context))
            {
                FindOrigin = GetTargetGridAddress(itemContext, selectedItemContext, hoveredAddress);
                FindVerticalFirst = selectedItemContext.ItemRotation == ItemRotation.Vertical;

                OperationResult operation = ItemManipulator.QuickFindAppropriatePlace(
                    selectedItemContext.Item,
                    __instance._traderAssortment.TraderController,
                    new Il2CppCollections.List<CompoundItem> { __instance.Grid.ParentItem },
                    ItemManipulator.EMoveItemOrder.Apply,
                    true);

                FindVerticalFirst = false;

                if (operation.Failed || operation.Value is not MoveResult moveOperation || moveOperation.To is not GridItemAddress gridAddress)
                {
                    break;
                }

                __instance._traderAssortment.PrepareToSell(selectedItemContext.Item, gridAddress.LocationInGrid);
            }

            DisableMerge = false;
            FindOrigin = null;

            MultiSelect.Clear(); // explicitly clear since the items are no longer selectable
            __result = Il2CppTasks.Task.CompletedTask;
            return false;
        }
    }

    // Reimplement this method because BSG ignores the operation that is passed in and re-does the entire logic, 
    // like the dumb assholes they are
    public class TradingTableGetHighlightColorPatch : ModulePatch
    {
        protected override MethodBase GetTargetMethod()
        {
            return AccessTools.Method(typeof(TradingTableGridView), nameof(TradingTableGridView.GetHighlightColor));
        }

        [PatchPrefix]
        public static bool Prefix(TradingTableGridView __instance, ItemContext targetItemContext, ref Color __result)
        {
            if (!MultiSelect.Active || targetItemContext != null)
            {
                return true;
            }

            __result = MultiSelect.Items.All(i => __instance._traderAssortment.CanPrepareItemToSell(i.Item))
                ? GridView.ValidMoveColor
                : GridView.InvalidOperationColor;

            return false;
        }
    }

    public class DisableSplitPatch : ModulePatch
    {
        protected override MethodBase GetTargetMethod()
        {
            return AccessTools.Method(typeof(ItemController), nameof(ItemController.ExecutePossibleAction), [typeof(ItemContext), typeof(Item), typeof(bool), typeof(bool)]);
        }

        [PatchPrefix]
        public static void Prefix(ref bool partialTransferOnly)
        {
            if (MultiSelect.Active)
            {
                partialTransferOnly = false;
            }
        }
    }

    public class DisableSplitTargetPatch : ModulePatch
    {
        protected override MethodBase GetTargetMethod()
        {
            return AccessTools.Method(
                typeof(ItemController),
                nameof(ItemController.ExecutePossibleAction), [typeof(ItemContext), typeof(ItemAddress), typeof(bool), typeof(bool)]);
        }

        [PatchPrefix]
        public static void Prefix(ref bool partialTransferOnly)
        {
            if (MultiSelect.Active)
            {
                partialTransferOnly = false;
            }
        }
    }

    // Reorder the grids to start with the same grid as FindOrigin, then loop around
    public class ReorderContainersPatch : ModulePatch
    {
        protected override MethodBase GetTargetMethod()
        {
            return AccessTools.Method(
                typeof(ItemManipulator.__c__DisplayClass3_0),
                nameof(ItemManipulator.__c__DisplayClass3_0.Method_Internal_OperationResult_1_IItemOperationResult_IEnumerable_1_IContainer_PDM_0));
        }

        [PatchPrefix]
        public static void Prefix(ref Il2CppCollections.IEnumerable<IContainer> containersToPut)
        {
            if (!MultiSelect.Active || FindOrigin == null)
            {
                return;
            }

            if (!containersToPut.Any(g => (Il2CppObjectBase)g == FindOrigin.Grid))
            {
                Plugin.Instance.Log.LogDebug("ReorderContainersPatch: None of the grids are FindOrigin's grid, bad comparison??");
                return;
            }

            // TODO: Same spot moves - this is a gross implementation, I'm bypassing a check in GridView.CanAccept that checks if the 
            // target location is the same as the starting location, which would fail the CanAccept. This bypasses that... but ew.
            // AllowFindSameSpotPatch.DisableItemAddressEquals = true;

            var list = containersToPut.ToIl2CppList();
            while ((Il2CppObjectBase)list[0] != FindOrigin.Grid)
            {
                list.Add(list[0]);
                list.RemoveAt(0);
            }

            containersToPut = list;
        }

        [PatchPostfix]
        public static void Postfix()
        {
            AllowFindSameSpotPatch.DisableItemAddressEquals = false;
        }
    }

    // This is an insane way of doing this, but inside of the above method, I want ItemAddress.Equals to always return false, to allow
    // same place moves. 
    public class AllowFindSameSpotPatch : ModulePatch
    {
        public static bool DisableItemAddressEquals = false;

        protected override MethodBase GetTargetMethod()
        {
            return AccessTools.DeclaredMethod(typeof(ItemAddress), nameof(ItemAddress.Equals));
        }

        [PatchPrefix]
        public static bool Prefix(ref bool __result)
        {
            if (!DisableItemAddressEquals)
            {
                return true;
            }

            DisableItemAddressEquals = false; // Only do it one time (this is so hacky)
            __result = false;
            return false;
        }
    }

    // Finds a spot for an item in a grid. Starts at FindOrigin and goes right/down, then loops around
    public class FindPlaceToPutPatch : ModulePatch
    {
        protected override MethodBase GetTargetMethod()
        {
            return AccessTools.Method(typeof(Grid), nameof(Grid.GetFreeLocation));
        }

        [PatchPrefix]
        public static bool Prefix(
            Grid __instance,
            int itemMainSize,
            int itemSecondSize,
            ItemRotation rotation,
            int firstDimensionSize,
            int secondDimensionSize,
            Il2CppCollections.List<int> firstDimensionSpaces, // For each cell (left to right, top to bottom), how many spaces are open in that dimension (including that cell)
            Il2CppCollections.List<int> secondDimensionSpaces, // For each cell (left to right, top to bottom), how many spaces are open in that dimension
            bool invertDimensions,
            ref LocationInGrid __result)
        {
            if (!MultiSelect.Active)
            {
                return true;
            }

            Plugin.Instance.Log.LogDebug($"FindPlaceToPutPatch FindOrigin={FindOrigin}");
            if (FindOrigin == null || FindOrigin.Grid != __instance)
            {
                return true;
            }

            int firstStart = FindOrigin != null ? invertDimensions ? FindOrigin.LocationInGrid.x : FindOrigin.LocationInGrid.y : 0;
            int secondStart = FindOrigin != null ? invertDimensions ? FindOrigin.LocationInGrid.y : FindOrigin.LocationInGrid.x : 0;

            Plugin.Instance.Log.LogDebug($"FindPlaceToPutPatch: Starting... firstStart={firstStart}, secondStart={secondStart}");

            // Walks the first dimension until it finds a row/column with enough space, 
            // then walks down that row/column until it finds a column/row with enough space
            // Starts at origin, wraps around
            for (int i = 0; i < firstDimensionSize; i++)
            {
                int firstDim = (firstStart + i) % firstDimensionSize; // loop around from start
                for (int j = 0; j < secondDimensionSize; j++)
                {
                    // second dimension starts at FindOrigin, but after first dimension increases, starts back at 0
                    // e.g. there wasn't room on the first row, then on the second row we start with first column
                    int secondDim = firstDim == firstStart ? (secondStart + j) % secondDimensionSize : j;
                    if (secondDim + itemSecondSize > secondDimensionSize)
                    {
                        continue;
                    }

                    // Open spaces is a look-ahead number of open spaces in that dimension
                    // -1 means "infinite", the grid can stretch in that direction (and there's no item further in that direction)
                    int secondDimOpenSpaces = invertDimensions ?
                        secondDimensionSpaces[secondDim * firstDimensionSize + firstDim] :
                        secondDimensionSpaces[firstDim * secondDimensionSize + secondDim];
                    if (secondDimOpenSpaces >= itemSecondSize || secondDimOpenSpaces == -1)
                    {
                        bool enoughSpace = true;
                        for (int k = secondDim; enoughSpace && k < secondDim + itemSecondSize; k++)
                        {
                            int firstDimOpenSpaces = invertDimensions ?
                                firstDimensionSpaces[k * firstDimensionSize + firstDim] :
                                firstDimensionSpaces[firstDim * secondDimensionSize + k];
                            enoughSpace &= firstDimOpenSpaces >= itemMainSize || firstDimOpenSpaces == -1;
                        }

                        if (enoughSpace)
                        {
                            if (!invertDimensions)
                            {
                                __result = new LocationInGrid(secondDim, firstDim, rotation);
                                Plugin.Instance.Log.LogDebug($"FindPlaceToPutPatch found a spot: {__result}");
                                return false;
                            }
                            __result = new LocationInGrid(firstDim, secondDim, rotation);
                            Plugin.Instance.Log.LogDebug($"FindPlaceToPutPatch found a spot: {__result}");
                            return false;
                        }
                    }
                }
            }

            Plugin.Instance.Log.LogDebug($"FindPlaceToPutPatch failed?");

            __result = null;
            return false;
        }
    }

    // FindFreeSpaceInGrid is called to find a spot, first with horizontal rotation then with vertical
    // Based on the FindRotation, changing the value can effectively switch the order it searches in
    public class FindSpotKeepRotationPatch : ModulePatch
    {
        protected override MethodBase GetTargetMethod()
        {
            return AccessTools.Method(typeof(Grid), nameof(Grid.FindFreeSpaceInGrid));
        }

        [PatchPrefix]
        public static void Prefix(ref int itemWidth, ref int itemHeight, ref ItemRotation rotation)
        {
            if (!MultiSelect.Active || !FindVerticalFirst)
            {
                return;
            }

            (itemWidth, itemHeight) = (itemHeight, itemWidth);
            rotation = rotation == ItemRotation.Horizontal ? ItemRotation.Vertical : ItemRotation.Horizontal;
        }
    }

    private static void ShowPreview(GridView gridView, DragItemContext itemContext, OperationResult operation)
    {
        GridItemAddress gridAddress = null;
        if (operation.Value is MoveResult moveOperation)
        {
            gridAddress = moveOperation.To as GridItemAddress;
        }
        else if (operation.Value is IgnoreDiscardLimitsResult noopMove)
        {
            gridAddress = itemContext.ItemAddress as GridItemAddress;
        }
        else
        {
            return;
        }

        if (gridAddress == null)
        {
            return;
        }

        if (gridAddress.Grid != gridView.Grid)
        {
            GridView otherGridView = gridView.transform.parent.GetComponentsInChildren<GridView>().FirstOrDefault(gv => gv.Grid == gridAddress.Grid);
            if (otherGridView != null)
            {
                ShowPreview(otherGridView, itemContext, operation);
            }

            return;
        }

        Color backgroundColor = operation.Value is IgnoreDiscardLimitsResult ? ValidMoveColor : gridView.GetHighlightColor(itemContext, operation, null);

        ShowPreview(gridView, itemContext, gridAddress, backgroundColor);
    }

    private static void ShowPreview(GridView gridView, DragItemContext itemContext, GridItemAddress gridAddress, Color backgroundColor)
    {
        Image preview = UnityEngine.Object.Instantiate(gridView._highlightPanel, gridView.transform, false);
        preview.gameObject.SetActive(true);
        Previews.Add(preview);

        var itemIcon = ItemViewFactory.LoadItemIcon(itemContext.Item);
        preview.sprite = itemIcon.Sprite;
        preview.SetNativeSize();
        preview.color = gridView._itemController.Examined(itemContext.Item) ? Color.white : new Color(0f, 0f, 0f, 0.85f);

        Quaternion quaternion = (gridAddress.LocationInGrid.r == ItemRotation.Horizontal) ? ItemViewFactory.HorizontalRotation : ItemViewFactory.VerticalRotation;
        preview.transform.rotation = quaternion;

        var itemSize = itemContext.Item.CalculateRotatedSize(gridAddress.LocationInGrid.r);
        LocationInGrid locationInGrid = gridAddress.LocationInGrid;

        RectTransform rectTransform = preview.rectTransform;
        rectTransform.localScale = Vector3.one;
        rectTransform.pivot = new Vector2(0.5f, 0.5f);
        rectTransform.anchorMin = new Vector2(0f, 1f);
        rectTransform.anchorMax = new Vector2(0f, 1f);
        rectTransform.anchoredPosition = new Vector2(locationInGrid.x * 63f, -locationInGrid.y * 63f) + new Vector2(itemSize.X * 63f / 2, -itemSize.Y * 63f / 2);

        Image background = UnityEngine.Object.Instantiate(preview, gridView.transform, false);
        background.sprite = null;
        background.color = backgroundColor;
        background.gameObject.SetActive(true);
        Previews.Add(background);

        preview.transform.SetAsLastSibling();
    }

    private static void HidePreviews()
    {
        foreach (Image preview in Previews)
        {
            if (preview != null)
            {
                UnityEngine.Object.Destroy(preview.gameObject);
            }
        }

        Previews.Clear();
    }

    private static GridItemAddress GetTargetGridAddress(
        DragItemContext itemContext, DragItemContext selectedItemContext, GridItemAddress hoveredGridAddress)
    {
        if (Settings.MultiSelectStrat.Value == MultiSelectStrategy.FirstOpenSpace)
        {
            return null;
        }

        if (Settings.MultiSelectStrat.Value == MultiSelectStrategy.OriginalSpacing &&
            itemContext.Item != selectedItemContext.Item &&
            itemContext.ItemAddress is GridItemAddress itemGridAddress &&
            selectedItemContext.ItemAddress is GridItemAddress selectedGridAddress &&
            itemGridAddress.Container.ParentItem == selectedGridAddress.Container.ParentItem)
        {
            // Shared a parent with the dragged item - try to keep position
            LocationInGrid itemLocation = MultiGrid.GetGridLocation(itemGridAddress); // the dragged item's starting location
            LocationInGrid selectedLocation = MultiGrid.GetGridLocation(selectedGridAddress); // the currently processes items starting location
            LocationInGrid hoveredLocation = MultiGrid.GetGridLocation(hoveredGridAddress); // the location in the target container's "meta grid"

            int xDelta = selectedLocation.x - itemLocation.x;
            int yDelta = selectedLocation.y - itemLocation.y;

            LocationInGrid newLocation = new(hoveredLocation.x + xDelta, hoveredLocation.y + yDelta, selectedLocation.r); // target location in the "meta grid"

            return MultiGrid.GetRealAddress(hoveredGridAddress.Grid, newLocation);
        }

        return hoveredGridAddress;
    }
}