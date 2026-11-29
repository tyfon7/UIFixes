using System;
using System.Linq;
using System.Text;
using EFT;
using EFT.InventoryLogic;
using EFT.UI;
using UnityEngine;

namespace UIFixes;

public class MultiSelectDebug : MonoBehaviour
{
    public MultiSelectDebug(IntPtr pointer) : base(pointer) { }

    private GUIStyle _guiStyle;
    private Rect _guiRect = new(20, 70, 0, 0);

    GUIContent _guiContent;

    public void OnGUI()
    {
        if (!MultiSelect.Enabled || !Settings.ShowMultiSelectDebug.Value)
        {
            return;
        }

        _guiStyle ??= new GUIStyle(GUI.skin.box)
        {
            alignment = TextAnchor.MiddleLeft,
            fontSize = 14,
            margin = new RectOffset(3, 3, 3, 3),
            richText = true
        };

        _guiContent ??= new GUIContent();

        StringBuilder builder = new();

        builder.Append("<b>MultiSelect</b>\n");
        builder.AppendFormat("Active: <color={0}>{1}</color>\n", MultiSelect.Active ? "green" : "red", MultiSelect.Active);
        builder.AppendFormat("Hovered: <color=aqua>{0}</color>\n", FormatItemContext(ItemUiContext.Instance.CurrentItemContext));
        builder.AppendFormat("Items: <color=yellow>{0}</color>\n", MultiSelect.Count);

        foreach (MultiSelectItem item in MultiSelect.SortedItems())
        {
            builder.AppendFormat("{0}\n", FormatItemContext(item.Context));
        }

        if (MultiSelect.SecondaryItems.Any())
        {
            builder.AppendFormat("Secondary Items: <color=yellow>{0}</color>\n", MultiSelect.SecondaryCount);
            foreach (MultiSelectItem item in MultiSelect.SecondaryItems)
            {
                builder.AppendFormat("x{0} {1}\n", item.Item.StackObjectsCount, item.Item.ToString());
            }
        }

        if (MultiSelect.TaskSerializer != null && !MultiSelect.TaskSerializer.IsCompleted())
        {
            builder.Append("<color=yellow>TaskSerializer active</color>\n");
        }

        if (MultiSelect.LoadUnloadSerializer != null && !MultiSelect.LoadUnloadSerializer.IsCompleted())
        {
            builder.Append("<color=red>Load/Unload TaskSerializer active</color>\n");
        }

        _guiContent.text = builder.ToString();

        _guiRect.size = _guiStyle.CalcSize(_guiContent);

        GUI.Box(_guiRect, _guiContent, _guiStyle);
    }

    private string FormatItemContext(ItemContext itemContext)
    {
        if (itemContext == null)
        {
            return "null";
        }

        ItemAddress address = itemContext is DragItemContext dragItemContext ? dragItemContext.ItemAddress : itemContext.Item.CurrentAddress;
        LocationInGrid location = address is GridItemAddress gridAddress ? gridAddress.LocationInGrid : null;
        string locationString = location != null ? $"({location.x}, {location.y})" : "(slot)";

        return $"x{itemContext.Item.StackObjectsCount} {(address != null ? address.Container.ID : "")} {locationString} {itemContext.Item.Name.Localized()}";
    }
}