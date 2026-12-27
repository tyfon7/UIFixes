using System.Collections.Generic;
using System.Linq;
using Diz.Binding;
using EFT.InventoryLogic;
using EFT.UI;
using EFT.UI.DragAndDrop;
using EFT.UI.Ragfair;
using EFT.UI.WeaponModding;
using HarmonyLib;
using UnityEngine;

namespace UIFixes;

public static class R
{
    public static void Init()
    {
        UIElement.InitUITypes();
        UIInputNode.InitUITypes();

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
        public static void InitUITypes()
        {
        }

        public UIParent UI => ((EFT.UI.UIElement)Value).UI;
    }

    public class UIInputNode(object value) : Wrapper(value)
    {
        public static void InitUITypes()
        {
        }

        public UIParent UI => ((EFT.UI.UIInputNode)Value).UI;
    }

    public class DialogWindow(object value) : UIInputNode(value)
    {
        public static Type Type { get; private set; }
        private static System.Reflection.MethodInfo AcceptMethod;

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

        private EFT.UI.DragAndDrop.GridView Inner => (EFT.UI.DragAndDrop.GridView)Value;

        public ItemController ItemController => Inner._itemController;
        public bool NonInteractable => Inner._nonInteractable;
        public static Color ValidMoveColor => EFT.UI.DragAndDrop.GridView.ValidMoveColor;
        public static Color InvalidOperationColor => EFT.UI.DragAndDrop.GridView.InvalidOperationColor;
        public static Color SwapColor => EFT.UI.DragAndDrop.GridView._swapColor;
        public Il2CppSystem.Collections.Generic.Dictionary<string, ItemView> ItemViews => Inner.ItemViews;
    }

    public class InteractionButtonsContainer(object value) : UIElement(value)
    {
        public static Type Type { get; private set; }

        public static void InitTypes()
        {
            Type = typeof(EFT.UI.InteractionButtonsContainer);
        }

        private EFT.UI.InteractionButtonsContainer Inner => (EFT.UI.InteractionButtonsContainer)Value;

        public SimpleContextMenu ContextMenu => Inner._subMenu;
        public SimpleContextMenuButton ContextMenuButton => Inner._subMenuButton;
    }

    public class RagfairScreen(object value) : UIInputNode(value)
    {
        public static Type Type { get; private set; }

        public static void InitTypes()
        {
            Type = typeof(EFT.UI.Ragfair.RagfairScreen);
        }

        private EFT.UI.Ragfair.RagfairScreen Inner => (EFT.UI.Ragfair.RagfairScreen)Value;

        public OfferViewList OfferViewList
        {
            get
            {
                if (Inner._allOffersList != null && Inner._allOffersList.isActiveAndEnabled)
                {
                    return Inner._allOffersList;
                }

                if (Inner._wishList != null && Inner._wishList.isActiveAndEnabled)
                {
                    return Inner._wishList;
                }

                if (Inner._myOffersList != null && Inner._myOffersList.isActiveAndEnabled)
                {
                    return Inner._myOffersList;
                }

                return Inner._allOffersList ?? Inner._wishList ?? Inner._myOffersList;
            }
        }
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

        private EFT.UI.ItemUiContext Inner => (EFT.UI.ItemUiContext)Value;

        public ItemController ItemController => Inner._itemController;
        public InventoryController InventoryController => Inner._inventoryController;
        public Inventory Inventory => Inner._inventory;
        public InventoryEquipment InventoryEquipment => Inner._equipment;
        public DragItemContext DragItemContext => Inner._dragItemContext;
        public ContextInteractions<EItemInfoButton> ItemInfoInteractions
        {
            get => Inner._currentContextInteractions as ContextInteractions<EItemInfoButton>;
            set => Inner._currentContextInteractions = value;
        }
    }

    public class TradingItemView(object value) : Wrapper(value)
    {
        public static Type Type { get; private set; }

        public static void InitTypes()
        {
            Type = typeof(EFT.UI.DragAndDrop.TradingItemView);
        }

        public bool IsBeingSold => ((EFT.UI.DragAndDrop.TradingItemView)Value)._isBeingSold;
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
