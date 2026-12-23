using System.Collections.Generic;
using EFT.InventoryLogic;

namespace UIFixes;

public static class ItemCacheHelper
{
    private static readonly List<Item> AllItemsCache = [];

    public static void UpdateAllItemsCache(InventoryController inventoryController)
    {
        AllItemsCache.Clear();
        var assembled = new Il2CppSystem.Collections.Generic.List<Item>();
        inventoryController.Inventory.Stash.GetAllAssembledItemsNonAlloc(assembled);
        inventoryController.Inventory.QuestStashItems.GetAllAssembledItemsNonAlloc(assembled);
        inventoryController.Inventory.QuestRaidItems.GetAllAssembledItemsNonAlloc(assembled);
        foreach (var item in assembled)
        {
            AllItemsCache.Add(item);
        }
    }

    public static List<Item> GetAllItemsCache()
    {
        return AllItemsCache;
    }
}