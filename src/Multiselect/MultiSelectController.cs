using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using EFT.InventoryLogic;
using EFT.UI;

namespace UIFixes;

// This class exists to create a layer between MultiSelectInterop and the MultiSelect implementation.
public static class MultiSelectController
{
    public static int GetCount()
    {
        return MultiSelect.Count;
    }

    public static IEnumerable<Item> GetItems()
    {
        return MultiSelect.SortedItemContexts().Select(ic => ic.Item);
    }

    public static Task Apply(Func<Item, Task> func, ItemUiContext itemUiContext = null)
    {
        itemUiContext ??= ItemUiContext.Instance;
        var taskSerializer = itemUiContext.gameObject.AddComponent<ItemTaskSerializer>();
        return taskSerializer.Initialize(GetItems(), func);
    }
}

public class ItemTaskSerializer : TaskSerializerBase
{
    public ItemTaskSerializer(System.IntPtr pointer) : base(pointer) { }

    public Task Initialize(IEnumerable<Item> items, Func<Item, object> func, Func<Item, bool> canContinue = null)
    {
        return StartSerial(items, func, canContinue);
    }

    public void LateUpdate() => Tick();
    public void OnDisable() => Cancel();
}