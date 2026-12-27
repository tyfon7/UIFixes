using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Threading.Tasks;
using Comfort.Common;
using Diz.LanguageExtensions;
using EFT;
using EFT.Communications;
using EFT.InventoryLogic;
using EFT.InventoryLogic.Operations;
using EFT.Trading;
using EFT.UI;
using EFT.UI.DragAndDrop;
using EFT.UI.Insurance;
using EFT.UI.Ragfair;
using HarmonyLib;
using Il2CppInterop.Runtime.Injection;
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

    // Last CanAccept layout the user saw. Drop must use these cells, not a second search.
    private static readonly Dictionary<Item, PreviewDest> PreviewDests = [];
    private static Dictionary<Item, PreviewDest> DropDests;
    private static Item DropTargetItem;

    private struct PreviewDest
    {
        public Grid Grid;
        public int X;
        public int Y;
        public ItemRotation Rotation;
    }

    // Prevents QuickFind from attempting a merge
    public static bool DisableMerge = false;

    // Prevents quick moves from considering the current container
    public static bool IgnoreItemParent = false;

    private static bool DisableMagnify = false; // Causes issues during multi drag

    private static readonly Color ValidMoveColor = new(0.06f, 0.38f, 0.06f, 0.57f);

    public static void Enable()
    {
        // Initialization
        Plugin.TryEnable(new InitializeCommonUIPatch());
        Plugin.TryEnable(new InitializeMenuUIPatch());

        // Selection
        Plugin.TryEnable(new SelectOnMouseDownPatch());
        Plugin.TryEnable(new DeselectOnTradingItemViewClickPatch());
        Plugin.TryEnable(new HandleItemViewInitPatch());
        Plugin.TryEnable(new HandleItemViewKillPatch());
        Plugin.TryEnable(new BeginDragPatch());
        Plugin.TryEnable(new EndDragPatch());
        Plugin.TryEnable(new DeselectOnLockPatch());
        Plugin.TryEnable(new SelectAllPatch());

        // Workarounds
        Plugin.TryEnable(new DisableSplitPatch());
        Plugin.TryEnable(new DisableSplitTargetPatch());
        Plugin.TryEnable(new DisableMagnifyPatch());
        Plugin.TryEnable(new MoveOperationDontForgetAboutPinsPatch());
        Plugin.TryEnable(new RememberPinOperationsPatch());

        // Actions
        Plugin.TryEnable(new ItemViewClickPatch());
        Plugin.TryEnable(new ContextActionsPatch());
        Plugin.TryEnable(new MoreContextActionsPatch());
        Plugin.TryEnable(new ContextActionsInteractivePatch());
        Plugin.TryEnable(new AddOfferPatch());
        Plugin.TryEnable(new StopProcessesPatch());

        // GridView
        Plugin.TryEnable(new GridViewCanAcceptPatch());
        Plugin.TryEnable(new GridViewAcceptItemPatch());
        Plugin.TryEnable(new GridViewPickTargetPatch());
        Plugin.TryEnable(new GridViewForceLocationPatch());
        Plugin.TryEnable(new GridViewDisableHighlightPatch());
        Plugin.TryEnable(new GridViewClearTooltipPatch());

        // SlotView
        Plugin.TryEnable(new SlotViewCanAcceptPatch());
        Plugin.TryEnable(new SlotViewAcceptItemPatch());

        // Bullets are special
        Plugin.TryEnable(new LoadMagazinePatch());
        Plugin.TryEnable(new LoadWeaponWithAmmoPatch());
        Plugin.TryEnable(new LoadMultiBarrelWeaponPatch());

        // TradingTableGridView
        Plugin.TryEnable(new TradingTableCanAcceptPatch());
        Plugin.TryEnable(new TradingTableAcceptItemPatch());
        Plugin.TryEnable(new TradingTableGetHighlightColorPatch());

        // Various location finding
        Plugin.TryEnable(new FindSpotKeepRotationPatch());
        Plugin.TryEnable(new FindPlaceToPutPatch());
        Plugin.TryEnable(new AdjustQuickFindFlagsPatch());
        Plugin.TryEnable(new ReorderContainersPatch());
        Plugin.TryEnable(new AllowFindSameSpotPatch());

        // Cylinders
        Plugin.TryEnable(new ReloadCylinderPatch());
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
            var itemUiContext = __instance.ItemUiContext;
            var itemController = __instance.ItemController;
            if (!MultiSelect.Active || button != PointerEventData.InputButton.Left || itemUiContext == null || !__instance.IsSearched)
            {
                return true;
            }

            bool ctrlDown = Input.GetKey(KeyCode.LeftControl) || Input.GetKey(KeyCode.RightControl);
            bool shiftDown = Input.GetKey(KeyCode.LeftShift) || Input.GetKey(KeyCode.RightShift);
            bool altDown = Input.GetKey(KeyCode.LeftAlt) || Input.GetKey(KeyCode.RightAlt);

            if (ctrlDown && !shiftDown && !altDown)
            {
                QuickMove(__instance, itemUiContext, itemController);
                return false;
            }

            if (altDown && !shiftDown && !ctrlDown)
            {
                MultiSelect.EquipAll(itemUiContext, true);
                return false;
            }

            if (shiftDown && !ctrlDown && !altDown)
            {
                if (Settings.DefaultSortingTableBind.Value)
                {
                    QuickMove(__instance, itemUiContext, itemController, true);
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
            foreach (var selectedItemContext in MultiSelect.SortedItemContexts())
            {
                OperationResult operation = moveToSortingTable ?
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
                __instance.ItemUiContext.R().DragItemContext != null) // something is being dragged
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
                MultiSelect.ItemContexts.Where(ic => ic.Item != itemToSelect),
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
            if (__instance.Profile == ItemUiContext.Instance.Session.Profile)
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
        public static bool Prefix(GridView __instance, DragItemContext itemContext, ItemContext targetItemContext, ref OperationResult operation, ref bool __result)
        {
            if (InPatch || !MultiSelect.Active)
            {
                return true;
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
            if (itemAddress.Container == __instance.Grid && __instance.Grid.GetItemLocation(item) == hoveredLocation)
            {
                return false;
            }

            GridItemAddress hoveredAddress = new Grid.ProtectedGridItemAddress(__instance.Grid, hoveredLocation);
            if (item.CheckAction(hoveredAddress).Failed)
            {
                return false;
            }

            Item targetItem = __instance.GetTargetItem(targetItemContext);
            DisableMerge = targetItem == null;
            DisableMagnify = true;
            bool isGridPlacement = targetItem == null;

            // If everything selected is the same type and is a stackable type, allow partial success
            bool allowPartialSuccess = targetItem != null && itemContext.Item is StackableItem && MultiSelect.ItemContexts.All(ic => ic.Item.TemplateId == itemContext.Item.TemplateId);

            Stack<OperationResult> operations = new();
            var pendingDests = new List<(Item item, Grid grid, int x, int y, ItemRotation rotation)>();
            foreach (DragItemContext selectedItemContext in MultiSelect.SortedItemContexts(itemContext))
            {
                GridItemAddress dest = hoveredAddress;
                if (isGridPlacement)
                {
                    dest = GetTargetGridAddress(itemContext, selectedItemContext, hoveredAddress) ?? hoveredAddress;
                    FindOrigin = dest;
                    FindVerticalFirst = selectedItemContext.ItemRotation == ItemRotation.Vertical;
                }

                if (targetItem is SortingTable)
                {
                    operation = __instance._itemUiContext.QuickMoveToSortingTable(selectedItemContext, __instance._itemController, false /* simulate */);
                }
                else
                {
                    operation = targetItem != null
                        ? __instance._itemController.ExecutePossibleAction(selectedItemContext, targetItem, false /* splitting */, false /* simulate */)
                        : __instance._itemController.ExecutePossibleAction(selectedItemContext, dest, false /* splitting */, false /* simulate */);
                }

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
                    if (isGridPlacement)
                    {
                        GridItemAddress placed = null;
                        if (operation.Value is MoveResult moveResult)
                        {
                            placed = moveResult.To as GridItemAddress;
                        }

                        placed ??= dest;
                        if (placed?.Grid != null)
                        {
                            var loc = placed.LocationInGrid;
                            pendingDests.Add((selectedItemContext.Item, placed.Grid, loc.x, loc.y, loc.r));
                        }

                        if (targetItem != null) // originally null: remaining items after the dragged one
                        {
                            ShowPreview(__instance, selectedItemContext, operation);
                        }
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
                PreviewDests.Clear();
                foreach (var pending in pendingDests)
                {
                    PreviewDests[pending.item] = new PreviewDest
                    {
                        Grid = pending.grid,
                        X = pending.x,
                        Y = pending.y,
                        Rotation = pending.rotation
                    };
                }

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

        // GridView.HighlightItemViewPosition has a blacklist of errors it won't show, but it shows other types.
        // Wrapping an error can get past that
        private class DisplayableErrorWrapper : InventoryError
        {
            private readonly InventoryError _error;

            public DisplayableErrorWrapper(IntPtr pointer) : base(pointer)
            {
            }

            public DisplayableErrorWrapper(InventoryError error)
                : base(ClassInjector.DerivedConstructorPointer<DisplayableErrorWrapper>())
            {
                ClassInjector.DerivedConstructorBody(this);
                ClassInjector.InvokeBaseConstructor<InventoryError>(this);
                _error = error;
            }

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

    public class GridViewAcceptItemPatch : ModulePatch
    {
        protected override MethodBase GetTargetMethod()
        {
            return AccessTools.Method(typeof(GridView), nameof(GridView.AcceptItem));
        }

        [PatchPrefix]
        public static bool Prefix(GridView __instance, DragItemContext itemContext, ItemContext targetItemContext, ref Il2CppSystem.Threading.Tasks.Task __result)
        {
            // Need to fully implement AcceptItem for the sorting table - normally that just uses null targetItemContext
            if (InPatch && targetItemContext?.Item is SortingTable)
            {
                MoveToSortingTable(__instance, itemContext, __instance._itemUiContext, __instance._itemController);
                __result = Task.CompletedTask.ToIl2Cpp();
                return false;
            }

            if (InPatch || !MultiSelect.Active)
            {
                return true;
            }

            InPatch = true;
            Item picked = __instance.GetTargetItem(targetItemContext);
            bool gridPlacement = picked == null || picked == __instance.Grid.ParentItem;
            DisableMerge = gridPlacement;
            DisableMagnify = true;

            LocationInGrid hoveredLocation = __instance.CalculateItemLocation(itemContext);
            GridItemAddress hoveredAddress = new Grid.ProtectedGridItemAddress(__instance.Grid, hoveredLocation);

            if (gridPlacement && __instance.Grid.ParentItem is SortingTable)
            {
                targetItemContext = new DefaultItemContext(__instance.Grid.ParentItem, EItemViewType.Empty);
                gridPlacement = false;
            }

            MultiSelect.CombineSecondary();
            var items = MultiSelect.SortedItemContexts(itemContext).ToList();
            MsLog($"drop gridPlacement={gridPlacement} items={items.Count} dests={PreviewDests.Count} picked={picked?.LocalizedName() ?? "null"}");

            GridView gridView = __instance;
            ItemContext dropTargetContext = targetItemContext;
            bool placeOnGrid = gridPlacement;
            Item parentItem = __instance.Grid.ParentItem;
            // CanAccept already picked cells and drew them. Snapshot now: AcceptItem
            // can re-enter CanAccept and wipe PreviewDests mid-drop.
            var dests = new Dictionary<Item, PreviewDest>(PreviewDests);

            async Task PlaceAll()
            {
                try
                {
                    bool first = true;
                    foreach (var selectedItemContext in items)
                    {
                        FindOrigin = GetTargetGridAddress(itemContext, selectedItemContext, hoveredAddress);
                        FindVerticalFirst = selectedItemContext.ItemRotation == ItemRotation.Vertical;
                        try
                        {
                            if (placeOnGrid)
                            {
                                await PlaceOnGrid(gridView, selectedItemContext, hoveredAddress, parentItem, dests);
                                continue;
                            }

                            ItemContext target = ResolveAcceptTarget(gridView, dropTargetContext);
                            MsLog($"accept {selectedItemContext.Item?.LocalizedName()} target={target?.Item?.LocalizedName() ?? "null"}");
                            var merge = gridView.AcceptItem(selectedItemContext, target);
                            if (merge != null)
                            {
                                await merge.AsManaged();
                            }

                            if (first)
                            {
                                first = false;
                                GridViewPickTargetPatch.FallbackResult = parentItem;
                            }

                            if (Plugin.InRaid() && selectedItemContext.Item is Ammo)
                            {
                                if (dropTargetContext?.Item is Magazine)
                                {
                                    await (LoadMagazinePatch.CurrentTask ?? Task.CompletedTask);
                                    LoadMagazinePatch.CurrentTask = null;
                                }
                                else if (dropTargetContext?.Item is Weapon weapon)
                                {
                                    if (weapon.SupportsInternalReload)
                                    {
                                        await (LoadWeaponWithAmmoPatch.CurrentTask ?? Task.CompletedTask);
                                        LoadWeaponWithAmmoPatch.CurrentTask = null;
                                    }
                                    else if (weapon.IsMultiBarrel)
                                    {
                                        await (LoadMultiBarrelWeaponPatch.CurrentTask ?? Task.CompletedTask);
                                        LoadMultiBarrelWeaponPatch.CurrentTask = null;
                                    }
                                }
                            }
                        }
                        catch (Exception ex)
                        {
                            MsLog($"accept exception: {ex}");
                        }
                        finally
                        {
                            FindOrigin = null;
                            FindVerticalFirst = false;
                        }
                    }
                }
                finally
                {
                    InPatch = false;
                    FindOrigin = null;
                    FindVerticalFirst = false;
                    DisableMerge = false;
                    DisableMagnify = false;
                    GridViewForceLocationPatch.Active = false;
                    GridViewPickTargetPatch.FallbackResult = null;
                    PreviewDests.Clear();
                    DropDests = null;
                    DropTargetItem = null;
                    HidePreviews();
                    MsLog("drop done");
                }
            }

            __result = PlaceAll().ToIl2Cpp();
            return false;
        }

        private static void MsLog(string message)
        {
            Plugin.Instance?.Logger.LogWarning("MultiSelect " + message);
        }

        /// <summary>
        /// Commit one item through vanilla AcceptItem so GridView rebuilds icons.
        /// Cell comes from the last CanAccept preview; a second QuickFind on the
        /// parent container packed a 2x3 block into a row.
        /// </summary>
        private static async Task PlaceOnGrid(
            GridView gridView,
            DragItemContext selectedItemContext,
            GridItemAddress dest,
            Item parent,
            Dictionary<Item, PreviewDest> dests)
        {
            Grid grid;
            int x;
            int y;
            ItemRotation rotation;
            GridView targetView = gridView;
            PreviewDest preview = default;
            bool fromPreview = dests != null && dests.TryGetValue(selectedItemContext.Item, out preview) && preview.Grid != null;

            if (fromPreview)
            {
                grid = preview.Grid;
                x = preview.X;
                y = preview.Y;
                rotation = preview.Rotation;
                targetView = GridViewFor(gridView, grid);
                MsLog($"place preview {selectedItemContext.Item?.LocalizedName()} {x},{y} grid={grid.GridWidth}x{grid.GridHeight}");
            }
            else
            {
                var controller = gridView._itemController;
                FindOrigin = dest;
                var operation = parent != null
                    ? controller.ExecutePossibleAction(selectedItemContext, parent, false, true)
                    : controller.ExecutePossibleAction(selectedItemContext, dest, false, true);

                if (operation.Failed)
                {
                    operation.Value?.RollBack();
                    operation = parent != null
                        ? controller.ExecutePossibleAction(selectedItemContext, parent, false, false)
                        : controller.ExecutePossibleAction(selectedItemContext, dest, false, false);
                    if (operation.Succeeded)
                    {
                        operation.Value?.RollBack();
                    }
                }

                GridItemAddress placed = (operation.Value as MoveResult)?.To as GridItemAddress;
                placed ??= dest;
                grid = placed?.Grid ?? dest?.Grid ?? gridView.Grid;
                x = placed?.LocationInGrid.x ?? -1;
                y = placed?.LocationInGrid.y ?? -1;
                rotation = placed?.LocationInGrid.r ?? selectedItemContext.ItemRotation;
                targetView = GridViewFor(gridView, grid);
                MsLog($"place probe {selectedItemContext.Item?.LocalizedName()} {x},{y} grid={grid?.GridWidth}x{grid?.GridHeight} ok={operation.Succeeded} err={operation.Error}");

                if (operation.Failed)
                {
                    MsLog($"place skip {selectedItemContext.Item?.LocalizedName()}");
                    return;
                }
            }

            if (grid == null || x < 0 || y < 0 || x >= grid.GridWidth || y >= grid.GridHeight)
            {
                MsLog($"place skip {selectedItemContext.Item?.LocalizedName()}");
                return;
            }

            selectedItemContext.ItemRotation = rotation;
            AimDragAtCell(targetView, selectedItemContext, x, y);
            GridViewForceLocationPatch.Hits = 0;
            GridViewForceLocationPatch.Forced = new LocationInGrid(x, y, rotation);
            GridViewForceLocationPatch.Active = true;
            var savedFallback = GridViewPickTargetPatch.FallbackResult;
            GridViewPickTargetPatch.FallbackResult = null;
            try
            {
                var accept = targetView.AcceptItem(selectedItemContext, null);
                if (accept != null)
                {
                    await accept.AsManaged();
                }
            }
            finally
            {
                GridViewForceLocationPatch.Active = false;
                GridViewPickTargetPatch.FallbackResult = savedFallback;
            }

            var sourceView = MultiSelect.GetView(selectedItemContext.Item);
            if (sourceView != null && sourceView.Container != targetView)
            {
                sourceView.Kill();
            }

            MsLog($"place accept {selectedItemContext.Item?.LocalizedName()} locHits={GridViewForceLocationPatch.Hits}");
        }

        private static GridView GridViewFor(GridView from, Grid grid)
        {
            if (from == null || grid == null || from.Grid == grid)
            {
                return from;
            }

            Transform root = from.transform.parent != null ? from.transform.parent : from.transform;
            foreach (var gv in root.GetComponentsInChildren<GridView>())
            {
                if (gv.Grid == grid)
                {
                    return gv;
                }
            }

            return from;
        }

        private static void AimDragAtCell(GridView gridView, DragItemContext itemContext, int x, int y)
        {
            if (gridView.transform is not RectTransform rect)
            {
                return;
            }

            Vector2 local = new((x + 0.5f) * 63f, -(y + 0.5f) * 63f);
            Vector3 world = rect.TransformPoint(local);
            var canvas = gridView.GetComponentInParent<Canvas>();
            Camera cam = canvas != null && canvas.renderMode != RenderMode.ScreenSpaceOverlay ? canvas.worldCamera : null;
            Vector2 screen = RectTransformUtility.WorldToScreenPoint(cam, world);
            itemContext.SetPosition(screen, screen);
        }

        /// <summary>
        /// GetTargetItem is inlined into AcceptItem. Apply the same postfix here and pass a
        /// context whose Item matches, so the inlined copy sees FallbackResult / the hovered item.
        /// </summary>
        private static ItemContext ResolveAcceptTarget(GridView gridView, ItemContext targetItemContext)
        {
            Item picked = gridView.GetTargetItem(targetItemContext);
            picked ??= GridViewPickTargetPatch.FallbackResult;
            if (picked == null)
            {
                return null;
            }

            if (targetItemContext != null && targetItemContext.Item == picked)
            {
                return targetItemContext;
            }

            return new DefaultItemContext(picked, EItemViewType.Empty);
        }

        private static void MoveToSortingTable(GridView gridView, DragItemContext itemContext, ItemUiContext itemUiContext, ItemController itemController)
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
            if (GridViewForceLocationPatch.Active)
            {
                __result = null;
                return;
            }

            __result ??= FallbackResult;
        }
    }

    public class GridViewForceLocationPatch : ModulePatch
    {
        public static bool Active;
        public static LocationInGrid Forced;
        public static int Hits;

        protected override MethodBase GetTargetMethod()
        {
            return AccessTools.Method(typeof(GridView), nameof(GridView.CalculateItemLocation));
        }

        [PatchPrefix]
        public static bool Prefix(ref LocationInGrid __result)
        {
            if (!Active)
            {
                return true;
            }

            Hits++;
            __result = Forced;
            return false;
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
            foreach (DragItemContext itemContext in MultiSelect.SortedItemContexts())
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
        public static bool Prefix(SlotView __instance, ItemContext targetItemContext, ref Il2CppSystem.Threading.Tasks.Task __result)
        {
            if (InPatch || !MultiSelect.Active)
            {
                return true;
            }

            InPatch = true;

            var slotView = __instance;
            var slotViewName = __instance.transform.name;
            var parentTransform = __instance.transform.parent;
            var host = ItemUiContext.Instance != null
                ? ItemUiContext.Instance.gameObject
                : (__instance is ModSlotView ? parentTransform.gameObject : __instance.gameObject);
            var serializer = MultiSelect.CreateTaskSerializer(host);
            var managed = serializer.Initialize(
                MultiSelect.SortedItemContexts(),
                async selectedItemContext =>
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
                    if (!Plugin.InRaid() || selectedItemContext.Item is not Ammo)
                    {
                        using var watcher = NetworkTransactionWatcher.WatchNext();
                        await slotView.AcceptItem(selectedItemContext, targetItemContext).AsManaged();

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
                    await slotView.AcceptItem(selectedItemContext, targetItemContext).AsManaged(); // Will return immediately
                    if (targetItemContext?.Item is Magazine)
                    {
                        await (LoadMagazinePatch.CurrentTask ?? Task.CompletedTask);
                        LoadMagazinePatch.CurrentTask = null;
                    }
                    else if (targetItemContext?.Item is Weapon weapon)
                    {
                        if (weapon.SupportsInternalReload)
                        {
                            await (LoadWeaponWithAmmoPatch.CurrentTask ?? Task.CompletedTask);
                            LoadWeaponWithAmmoPatch.CurrentTask = null;
                        }
                        else if (weapon.IsMultiBarrel)
                        {
                            await (LoadMultiBarrelWeaponPatch.CurrentTask ?? Task.CompletedTask);
                            LoadMultiBarrelWeaponPatch.CurrentTask = null;
                        }
                    }
                });
            __result = managed.ToIl2Cpp();

            managed.ContinueWith(_ => { InPatch = false; });

            return false;
        }
    }

    public class LoadMagazinePatch : ModulePatch
    {
        public static Task<IResult> CurrentTask;

        protected override MethodBase GetTargetMethod()
        {
            return AccessTools.DeclaredMethod(typeof(Player.PlayerInventoryController), nameof(Player.PlayerInventoryController.LoadMagazine));
        }

        [PatchPostfix]
        public static void Postfix(Il2CppSystem.Threading.Tasks.Task<IResult> __result)
        {
            CurrentTask = __result?.AsManaged();
        }
    }
    public class LoadWeaponWithAmmoPatch : ModulePatch
    {
        public static Task<IResult> CurrentTask;

        protected override MethodBase GetTargetMethod()
        {
            return AccessTools.DeclaredMethod(typeof(Player.PlayerInventoryController), nameof(Player.PlayerInventoryController.LoadWeaponWithAmmo));
        }

        [PatchPostfix]
        public static void Postfix(Il2CppSystem.Threading.Tasks.Task<IResult> __result)
        {
            CurrentTask = __result?.AsManaged();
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

            List<Ammo> ammo = [];
            foreach (var itemContext in MultiSelect.ItemContexts)
            {
                if (itemContext.Item is Ammo ammoItem)
                {
                    ammo.Add(ammoItem);
                }
            }

            ammoPack = new AmmoPack(Il2.List(ammo.ToArray()));
        }
    }

    public class LoadMultiBarrelWeaponPatch : ModulePatch
    {
        public static Task<IResult> CurrentTask;

        protected override MethodBase GetTargetMethod()
        {
            return AccessTools.DeclaredMethod(typeof(Player.PlayerInventoryController), nameof(Player.PlayerInventoryController.LoadMultiBarrelWeapon));
        }

        [PatchPostfix]
        public static void Postfix(Il2CppSystem.Threading.Tasks.Task<IResult> __result)
        {
            CurrentTask = __result?.AsManaged();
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
            foreach (DragItemContext selectedItemContext in MultiSelect.SortedItemContexts(itemContext))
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
                            Il2.List(__instance.Grid.ParentItem as CompoundItem),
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
        public static bool Prefix(TradingTableGridView __instance, DragItemContext itemContext, ref Il2CppSystem.Threading.Tasks.Task __result)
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
            foreach (DragItemContext selectedItemContext in MultiSelect.SortedItemContexts(itemContext, false))
            {
                FindOrigin = GetTargetGridAddress(itemContext, selectedItemContext, hoveredAddress);
                FindVerticalFirst = selectedItemContext.ItemRotation == ItemRotation.Vertical;

                OperationResult operation = ItemManipulator.QuickFindAppropriatePlace(
                    selectedItemContext.Item,
                    __instance._traderAssortment.TraderController,
                    Il2.List(__instance.Grid.ParentItem as CompoundItem),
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
            __result = Task.CompletedTask.ToIl2Cpp();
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

            __result = MultiSelect.ItemContexts.All(ic => __instance._traderAssortment.CanPrepareItemToSell(ic.Item))
                ? R.GridView.ValidMoveColor
                : R.GridView.InvalidOperationColor;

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
            return AccessTools.Method(typeof(ItemManipulator), nameof(ItemManipulator.QuickFindAppropriatePlace));
        }

        [PatchPrefix]
        public static void Prefix(ref Il2CppSystem.Collections.Generic.IEnumerable<CompoundItem> targets)
        {
            if (!MultiSelect.Active || FindOrigin == null || targets == null)
            {
                return;
            }

            if (!ContainsOriginGrid(targets))
            {
                return;
            }

            AllowFindSameSpotPatch.DisableItemAddressEquals = true;

            var list = new List<CompoundItem>();
            foreach (var target in targets)
            {
                list.Add(target);
            }

            int guard = 0;
            while (list.Count > 0 && !ContainsOriginGrid(list[0]))
            {
                list.Add(list[0]);
                list.RemoveAt(0);
                if (++guard > list.Count)
                {
                    break;
                }
            }

            targets = list.ToIl2CppList();
        }

        private static bool ContainsOriginGrid(CompoundItem item)
        {
            if (item?.Containers == null || FindOrigin?.Grid == null)
            {
                return false;
            }

            foreach (var container in item.Containers)
            {
                if (container == FindOrigin.Grid)
                {
                    return true;
                }
            }

            return false;
        }

        private static bool ContainsOriginGrid(Il2CppSystem.Collections.Generic.IEnumerable<CompoundItem> targets)
        {
            foreach (var target in targets)
            {
                if (ContainsOriginGrid(target))
                {
                    return true;
                }
            }

            return false;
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
        public static bool Prefix(Grid __instance, int itemMainSize, int itemSecondSize, ItemRotation rotation, int firstDimensionSize, int secondDimensionSize, Il2CppSystem.Collections.Generic.List<int> firstDimensionSpaces, // For each cell (left to right, top to bottom), how many spaces are open in that dimension (including that cell)
            Il2CppSystem.Collections.Generic.List<int> secondDimensionSpaces, // For each cell (left to right, top to bottom), how many spaces are open in that dimension
            bool invertDimensions,
            ref LocationInGrid __result)
        {
            if (!MultiSelect.Active || FindOrigin == null || FindOrigin.Grid != __instance)
            {
                return true;
            }

            int firstStart = FindOrigin != null ? invertDimensions ? FindOrigin.LocationInGrid.x : FindOrigin.LocationInGrid.y : 0;
            int secondStart = FindOrigin != null ? invertDimensions ? FindOrigin.LocationInGrid.y : FindOrigin.LocationInGrid.x : 0;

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
                                return false;
                            }
                            __result = new LocationInGrid(firstDim, secondDim, rotation);
                            return false;
                        }
                    }
                }
            }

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
        preview.color = gridView.R().ItemController.Examined(itemContext.Item) ? Color.white : new Color(0f, 0f, 0f, 0.85f);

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
            LocationInGrid itemLocation = MultiGrid.GetGridLocation(itemGridAddress);
            LocationInGrid selectedLocation = MultiGrid.GetGridLocation(selectedGridAddress);
            LocationInGrid hoveredLocation = MultiGrid.GetGridLocation(hoveredGridAddress);

            int xDelta = selectedLocation.x - itemLocation.x;
            int yDelta = selectedLocation.y - itemLocation.y;

            LocationInGrid newLocation = new(hoveredLocation.x + xDelta, hoveredLocation.y + yDelta, selectedLocation.r);

            return MultiGrid.GetRealAddress(hoveredGridAddress.Grid, newLocation);
        }

        return hoveredGridAddress;
    }
}