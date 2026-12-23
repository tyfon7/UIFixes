using System;
using System.Reflection;
using Diz.Binding;
using EFT.InventoryLogic;
using EFT.UI;
using EFT.UI.DragAndDrop;
using EFT.UI.Ragfair;
using EFT.UI.WeaponModding;
using HarmonyLib;
using Il2CppSystem.Collections.Generic;
using UnityEngine;

namespace UIFixes;

public static class R
{
    public static void Init()
    {
        DialogWindow.InitTypes();
        CompactCharacteristicPanel.InitTypes();
        GridView.InitTypes();
        InteractionButtonsContainer.InitTypes();
        RagfairScreen.InitTypes();
        CategoryView.InitTypes();
        ItemUiContext.InitTypes();
        TradingItemView.InitTypes();
        ModSlotView.InitTypes();
        WeaponPreview.InitTypes();
    }

    public abstract class Wrapper(object value)
    {
        public object Value { get; protected set; } = value;
    }

    public class UIElement(object value) : Wrapper(value)
    {
        public UIParent UI => ((EFT.UI.UIElement)Value).UI;
    }

    public class UIInputNode(object value) : Wrapper(value)
    {
        public UIParent UI => ((EFT.UI.UIInputNode)Value).UI;
    }

    public class DialogWindow(object value) : UIInputNode(value)
    {
        public static Type Type { get; private set; }
        private static MethodInfo AcceptMethod;

        public static void InitTypes()
        {
            Type = typeof(DialogWindow<DialogWindowContext>);
            AcceptMethod = AccessTools.DeclaredMethod(Type, "Accept");
        }

        public void Accept() => AcceptMethod.Invoke(Value, []);
    }

    public class CompactCharacteristicPanel(object value) : UIElement(value)
    {
        public static Type Type { get; private set; }

        public static void InitTypes()
        {
            Type = typeof(EFT.UI.CompactCharacteristicPanel);
        }

        public ItemAttribute ItemAttribute => ((EFT.UI.CompactCharacteristicPanel)Value).ItemAttribute;
        public ItemAttribute CompareItemAttribute => ((EFT.UI.CompactCharacteristicPanel)Value).CompareItemAttribute;
    }

    public class GridView(object value) : Wrapper(value)
    {
        public static Type Type { get; private set; }

        public static void InitTypes()
        {
            Type = typeof(EFT.UI.DragAndDrop.GridView);
        }

        public ItemController ItemController => ((EFT.UI.DragAndDrop.GridView)Value)._itemController;
        public bool NonInteractable => ((EFT.UI.DragAndDrop.GridView)Value)._nonInteractable;
        public static Color ValidMoveColor => EFT.UI.DragAndDrop.GridView.ValidMoveColor;
        public static Color InvalidOperationColor => EFT.UI.DragAndDrop.GridView.InvalidOperationColor;
        public static Color SwapColor => EFT.UI.DragAndDrop.GridView._swapColor;
        public Dictionary<string, ItemView> ItemViews => ((EFT.UI.DragAndDrop.GridView)Value).ItemViews;
    }

    public class InteractionButtonsContainer(object value) : UIElement(value)
    {
        public static Type Type { get; private set; }

        public static void InitTypes()
        {
            Type = typeof(EFT.UI.InteractionButtonsContainer);
        }

        public SimpleContextMenu ContextMenu => ((EFT.UI.InteractionButtonsContainer)Value)._subMenu;
        public SimpleContextMenuButton ContextMenuButton => ((EFT.UI.InteractionButtonsContainer)Value)._subMenuButton;
    }

    public class RagfairScreen(object value) : UIInputNode(value)
    {
        public static Type Type { get; private set; }

        public static void InitTypes()
        {
            Type = typeof(EFT.UI.Ragfair.RagfairScreen);
        }

        public OfferViewList OfferViewList => ((EFT.UI.Ragfair.RagfairScreen)Value)._selectedTab;
    }

    public class CategoryView(object value) : Wrapper(value)
    {
        public static Type Type { get; private set; }

        public static void InitTypes()
        {
            Type = typeof(EFT.UI.Ragfair.CategoryView);
        }

        public bool IsOpen => ((EFT.UI.Ragfair.CategoryView)Value)._categoryOpen;
    }

    public class ItemUiContext(object value) : Wrapper(value)
    {
        public static Type Type { get; private set; }

        public static void InitTypes()
        {
            Type = typeof(EFT.UI.ItemUiContext);
        }

        public ItemController ItemController => ((EFT.UI.ItemUiContext)Value)._itemController;
        public InventoryController InventoryController => ((EFT.UI.ItemUiContext)Value)._inventoryController;
        public Inventory Inventory => ((EFT.UI.ItemUiContext)Value)._inventory;
        public InventoryEquipment InventoryEquipment => ((EFT.UI.ItemUiContext)Value)._equipment;
        public DragItemContext DragItemContext => ((EFT.UI.ItemUiContext)Value)._dragItemContext;
        public ContextInteractions<EItemInfoButton> ItemInfoInteractions
        {
            get => ((EFT.UI.ItemUiContext)Value)._currentContextInteractions;
            set => ((EFT.UI.ItemUiContext)Value)._currentContextInteractions = value;
        }
    }

    public class TradingItemView(object value) : Wrapper(value)
    {
        public static Type Type { get; private set; }

        public static void InitTypes()
        {
            Type = typeof(EFT.UI.DragAndDrop.TradingItemView);
        }

        public bool IsBeingSold => ((EFT.UI.DragAndDrop.TradingItemView)Value)._isBeingSold.Value;
    }

    public class ModSlotView(object value) : UIElement(value)
    {
        public static Type Type { get; private set; }

        public static void InitTypes()
        {
            Type = typeof(EFT.UI.DragAndDrop.ModSlotView);
        }

        public EFT.UI.DragAndDrop.ModSlotView.TooltipData TooltipData => ((EFT.UI.DragAndDrop.ModSlotView)Value)._tooltipData;
    }

    public class WeaponPreview(object value) : Wrapper(value)
    {
        public static Type Type { get; private set; }

        public static void InitTypes()
        {
            Type = typeof(EFT.UI.WeaponModding.WeaponPreview);
        }

        public Transform PreviewPivot => ((EFT.UI.WeaponModding.WeaponPreview)Value)._previewPivot;
    }
}

public static class RExtentensions
{
    public static R.UIElement R(this UIElement value) => new(value);
    public static R.UIInputNode R(this UIInputNode value) => new(value);
    public static R.CompactCharacteristicPanel R(this CompactCharacteristicPanel value) => new(value);
    public static R.GridView R(this GridView value) => new(value);
    public static R.InteractionButtonsContainer R(this InteractionButtonsContainer value) => new(value);
    public static R.RagfairScreen R(this RagfairScreen value) => new(value);
    public static R.CategoryView R(this CategoryView value) => new(value);
    public static R.ItemUiContext R(this ItemUiContext value) => new(value);
    public static R.TradingItemView R(this TradingItemView value) => new(value);
    public static R.ModSlotView R(this ModSlotView value) => new(value);
    public static R.WeaponPreview R(this WeaponPreview value) => new(value);
}
