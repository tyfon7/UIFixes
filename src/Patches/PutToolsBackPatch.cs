using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using EFT;
using EFT.InventoryLogic;
using HarmonyLib;
using Il2CppInterop.Runtime.InteropTypes.Arrays;
using JsonType;
using SPTushonka.Reflection.Patching;

namespace UIFixes;

public class PutToolsBackPatch : ModulePatch
{
    protected override MethodBase GetTargetMethod()
    {
        return AccessTools.Method(typeof(ProfileUpdatesHandler), nameof(ProfileUpdatesHandler.ManageNewItems));
    }

    // The patched method can't handle new items that aren't in stash root.
    // Find items that are in subcontainers and handle them first - the patched method will ignore items that have a CurrentAddress
    // This is a subset of the original method - doesn't handle slots, equipment containers, etc.
    [PatchPrefix]
    public static void Prefix(ProfileUpdatesHandler __instance, ref Il2CppReferenceArray<FlatItem> newItems)
    {
        if (newItems == null || newItems.Length == 0)
        {
            return;
        }

        var items = new List<FlatItem>(newItems.Length);
        foreach (var item in newItems)
        {
            items.Add(item);
        }

        Inventory inventory = __instance._profile.Inventory;
        Stash stash = inventory.Stash;
        if (inventory == null || stash == null)
        {
            return;
        }

        IEnumerable<MongoID> topLevelContainerIds = [
            inventory.Stash.Id,
            inventory.Equipment.Id,
            inventory.QuestRaidItems.Id,
            inventory.QuestStashItems.Id,
            inventory.SortingTable.Id,
        ];

        IEnumerable<MongoID> hideoutStashIds = inventory.HideoutAreaStashes.Values.Select(compoundItem => (MongoID)compoundItem.Id);

        // Handled items are either in these top level containers or are nested inside each other (mods, attachments, etc)
        var handledContainerIds = items.Select(i => i._id).Concat(topLevelContainerIds).Concat(hideoutStashIds);
        var unhandledItems = items.Where(i => i.parentId.HasValue && !handledContainerIds.Contains(i.parentId.Value)).ToArray();

        if (unhandledItems.Length == 0)
        {
            return;
        }

        // Change the parameter to remove the items handled here
        newItems = new Il2CppReferenceArray<FlatItem>(items.Except(unhandledItems).ToArray());

        List<Item> stashItems = [.. stash.GetNotMergedItems()];

        var tree = __instance._itemFactory.FlatItemsToTree(new Il2CppReferenceArray<FlatItem>(unhandledItems), true, null);
        foreach (Item item in tree.Items.Values.Where(i => i.CurrentAddress == null))
        {
            var newItem = unhandledItems.First(i => i._id == item.Id);
            if (string.IsNullOrEmpty(newItem.parentId?.ToString()) && string.IsNullOrEmpty(newItem.slotId?.ToString()))
            {
                continue;
            }

            // Assuming here that unhandled items are trying to go into containers in the stash - find that container
            Item parent = stashItems.FirstOrDefault(i => i.Id.ToString() == newItem.parentId?.ToString());
            if (parent is not ContainerCollection containerCollection ||
                containerCollection.GetContainer(newItem.slotId) is not Grid grid)
            {
                continue;
            }

            LocationInGrid location = ItemDeserializer.CreateItemLocation<LocationInGrid>(newItem.location);
            ItemAddress itemAddress = new Grid.ProtectedGridItemAddress(grid, location);

            var operation = ItemManipulator.Add(item, itemAddress, __instance._inventoryController, false);
            if (operation.Succeeded)
            {
                operation.Value.RaiseEvents(__instance._inventoryController, CommandStatus.Begin);
                operation.Value.RaiseEvents(__instance._inventoryController, CommandStatus.Succeed);
            }
        }
    }
}