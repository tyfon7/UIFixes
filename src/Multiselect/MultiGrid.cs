using System;
using System.Collections.Generic;
using System.Linq;
using EFT.InventoryLogic;
using EFT.UI.DragAndDrop;
using UnityEngine;

namespace UIFixes;

public static class MultiGrid
{
    private static readonly Dictionary<string, Dictionary<string, Vector2Int>> GridOffsets = [];
    private static readonly Dictionary<string, Dictionary<int, Dictionary<int, string>>> GridsByLocation = [];

    public static LocationInGrid GetGridLocation(GridItemAddress realAddress)
    {
        if (!IsMultiGrid(realAddress))
        {
            return realAddress.LocationInGrid;
        }

        Vector2Int gridOffset = GridOffsets[realAddress.Container.ParentItem.TemplateId][realAddress.Grid.ID];
        return new LocationInGrid(realAddress.LocationInGrid.x + gridOffset.x, realAddress.LocationInGrid.y + gridOffset.y, realAddress.LocationInGrid.r);
    }

    public static GridItemAddress GetRealAddress(Grid originGrid, LocationInGrid multigridLocation)
    {
        if (!IsMultiGrid(originGrid.ParentItem))
        {
            // Clamp to the last valid cell (width/height are counts, not max index)
            int maxX = Math.Max(0, originGrid.GridWidth - 1);
            int maxY = Math.Max(0, originGrid.GridHeight - 1);
            multigridLocation.x = Math.Max(0, Math.Min(maxX, multigridLocation.x));
            multigridLocation.y = Math.Max(0, Math.Min(maxY, multigridLocation.y));

            return new Grid.ProtectedGridItemAddress(originGrid, multigridLocation);
        }

        var gridsByLocation = GridsByLocation[originGrid.ParentItem.TemplateId];

        // Clamp to known "meta" grid
        // Grids with gaps will "miss", so fall back to known good
        int x = Math.Max(0, Math.Min(gridsByLocation.Keys.Max(), multigridLocation.x));
        if (!gridsByLocation.ContainsKey(x))
        {
            x = gridsByLocation.Keys.First();
        }

        int y = Math.Max(0, Math.Min(gridsByLocation[x].Keys.Max(), multigridLocation.y));
        if (!gridsByLocation[x].ContainsKey(y))
        {
            y = gridsByLocation[x].Keys.First();
        }

        string gridId = gridsByLocation[x][y];
        Grid grid = originGrid.ParentItem.Grids.Single(g => g.ID == gridId);
        Vector2Int offsets = GridOffsets[originGrid.ParentItem.TemplateId][gridId];

        LocationInGrid location = new(x - offsets.x, y - offsets.y, multigridLocation.r);
        return new Grid.ProtectedGridItemAddress(grid, location);
    }

    public static void Cache(GridView initialGridView)
    {
        if (initialGridView == null)
        {
            return;
        }

        Item parent = initialGridView.Grid.ParentItem;
        if (GridOffsets.ContainsKey(parent.TemplateId) || !IsMultiGrid(parent))
        {
            return;
        }

        Dictionary<string, Vector2Int> gridOffsets = [];
        Dictionary<int, Dictionary<int, string>> gridsByLocation = [];

        // Sometimes the parent's pivot is 0,1; sometimes it's 0,0. Thanks BSG
        RectTransform parentView = initialGridView.transform.parent.RectTransform();
        Vector2 parentPosition = parentView.pivot.y == 1 ? parentView.position : new Vector2(parentView.position.x, parentView.position.y + parentView.sizeDelta.y);

        Vector2 gridSize = new(64f * parentView.lossyScale.x, 64f * parentView.lossyScale.y);

        foreach (GridView gridView in parentView.GetComponentsInChildren<GridView>())
        {
            if (gridOffsets.ContainsKey(gridView.Grid.ID))
            {
                Plugin.Instance.Logger.LogWarning($"Item template {parent.TemplateId} has multiple grids with the same ID: {gridView.Grid.ID}. Expect weirdness.");
                continue;
            }

            // Get absolute offsets
            float xOffset = gridView.transform.position.x - parentPosition.x;
            float yOffset = -(gridView.transform.position.y - parentPosition.y); // invert y since grid coords are upper-left origin

            int x = (int)Math.Round(xOffset / gridSize.x, MidpointRounding.AwayFromZero);
            int y = (int)Math.Round(yOffset / gridSize.y, MidpointRounding.AwayFromZero);

            gridOffsets.Add(gridView.Grid.ID, new Vector2Int(x, y));

            // Populate reverse lookup
            for (int i = 0; i < gridView.Grid.GridWidth; i++)
            {
                if (!gridsByLocation.ContainsKey(x + i))
                {
                    gridsByLocation.Add(x + i, []);
                }

                var rowGrids = gridsByLocation[x + i];
                for (int j = 0; j < gridView.Grid.GridHeight; j++)
                {
                    if (rowGrids.ContainsKey(y + j))
                    {
                        Plugin.Instance.Logger.LogWarning($"Item template {parent.TemplateId} has overlapping grids! Expect weirdness.");
                        continue;
                    }

                    rowGrids.Add(y + j, gridView.Grid.ID);
                }
            }
        }

        GridOffsets.Add(parent.TemplateId, gridOffsets);
        GridsByLocation.Add(parent.TemplateId, gridsByLocation);
    }

    private static bool IsMultiGrid(GridItemAddress itemAddress)
    {
        return IsMultiGrid(itemAddress.Container.ParentItem);
    }

    private static bool IsMultiGrid(Item item)
    {
        return item is CompoundItem compoundItem && compoundItem.Grids.Length > 1;
    }
}