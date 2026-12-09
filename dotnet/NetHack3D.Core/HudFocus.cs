namespace NetHack3D.Core;

/// <summary>A HUD area the gamepad can focus, in the focus ring's order (clockwise from the top).</summary>
public enum HudArea
{
    Map,
    Hotbar,
    Inventory,
    Minimap,
}

/// <summary>
/// What the HUD shows now, as far as the gamepad's focus cares: the Hotbar's slot and tab
/// counts, the Inventory column's tile count per class group (each group starts a new row of
/// `InventoryColumns`), whether the column is shown, where the Hero is (the Minimap
/// cursor starts there) and whether the Minimap has shrunk to its map button (narrow screens).
/// </summary>
public readonly record struct HudLayout(
    int HotbarSlots,
    int HotbarTabs,
    IReadOnlyList<int> InventoryGroups,
    bool InventoryShown,
    TilePos Hero,
    int InventoryColumns = 2,
    int HotbarTab = 0,
    int HotbarPages = 1,
    int HotbarPage = 0,
    bool MinimapCollapsed = false);

/// <summary>
/// The gamepad's focus on the HUD. LB/RB step through the areas shown; within the focused area the
/// D-pad moves: the Hotbar slot (left/right, turning the page past either end) and tab (up/down), an Inventory tile in its grid,
/// or a cursor on the Minimap.
/// </summary>
public sealed class HudFocus
{
    public HudArea Area { get; private set; } = HudArea.Map;
    public int Slot { get; private set; }
    public int Tab { get; private set; }
    public int Page { get; private set; }
    public int Tile { get; private set; }
    public TilePos Cursor { get; private set; }

    /// <summary>LB (-1) / RB (+1): the previous or next area that is shown, round the ring.</summary>
    public void Cycle(int step, HudLayout layout)
    {
        var areas = Choices(layout);
        int at = Math.Max(0, areas.IndexOf(Area));
        Focus(areas[MapConstants.PosMod(at + Math.Sign(step), areas.Count)], layout);
    }

    public void Focus(HudArea area, HudLayout layout)
    {
        Area = area;
        if (area == HudArea.Minimap)
            Cursor = layout.Hero;
        if (area == HudArea.Hotbar)
            (Tab, Page) = (layout.HotbarTab, layout.HotbarPage);
    }

    /// <summary>The HUD changed: keep the focus on something that is still there.</summary>
    public void Fit(HudLayout layout)
    {
        if (!Choices(layout).Contains(Area))
            Area = HudArea.Map;
        Tile = Math.Clamp(Tile, 0, Math.Max(0, layout.InventoryGroups.Sum() - 1));
        Slot = Math.Clamp(Slot, 0, Math.Max(0, layout.HotbarSlots - 1));
    }

    public void Move(int dx, int dy, HudLayout layout)
    {
        switch (Area)
        {
            case HudArea.Hotbar:
                HotbarStep(dx, layout);
                int tab = Math.Clamp(Tab + dy, 0, Math.Max(0, layout.HotbarTabs - 1));
                if (tab != Tab)
                    (Tab, Page) = (tab, 0);
                break;
            case HudArea.Inventory:
                Tile = InventoryStep(Tile, dx, dy, GridCells(layout));
                break;
            case HudArea.Minimap when !layout.MinimapCollapsed:
                Cursor = new TilePos(
                    Math.Clamp(Cursor.X + dx, 0, MapConstants.Cols - 1),
                    Math.Clamp(Cursor.Y + dy, 0, MapConstants.Rows - 1));
                break;
        }
    }

    private void HotbarStep(int dx, HudLayout layout)
    {
        int last = Math.Max(0, layout.HotbarSlots - 1);
        int slot = Slot + dx;
        Page = Math.Clamp(layout.HotbarPage, 0, Math.Max(0, layout.HotbarPages - 1));
        if (slot > last && Page < layout.HotbarPages - 1)
            (Page, slot) = (Page + 1, 0);
        else if (slot < 0 && Page > 0)
            (Page, slot) = (Page - 1, last);
        Slot = Math.Clamp(slot, 0, last);
    }

    /// <summary>(row, column) of each Inventory tile, in tile order.</summary>
    private static List<(int Row, int Col)> GridCells(HudLayout layout)
    {
        int cols = Math.Max(1, layout.InventoryColumns);
        var cells = new List<(int, int)>();
        int row = 0;
        foreach (int n in layout.InventoryGroups)
        {
            for (int i = 0; i < n; i++)
                cells.Add((row + i / cols, i % cols));
            row += (n + cols - 1) / cols;
        }
        return cells;
    }

    private static int InventoryStep(int tile, int dx, int dy, List<(int Row, int Col)> cells)
    {
        if (cells.Count == 0)
            return 0;
        tile = Math.Clamp(tile, 0, cells.Count - 1);
        var (row, col) = cells[tile];
        if (dy != 0)
        {
            int target = row + Math.Sign(dy);
            int best = -1;
            for (int i = 0; i < cells.Count; i++)
                if (cells[i].Row == target
                    && (best < 0 || Math.Abs(cells[i].Col - col) < Math.Abs(cells[best].Col - col)))
                    best = i;
            if (best >= 0)
                tile = best;
            (row, col) = cells[tile];
        }
        if (dx != 0)
        {
            int i = cells.IndexOf((row, col + Math.Sign(dx)));
            if (i >= 0)
                tile = i;
        }
        return tile;
    }

    public static List<HudArea> Choices(HudLayout layout)
    {
        var result = new List<HudArea> { HudArea.Map };
        if (layout.HotbarSlots > 0)
            result.Add(HudArea.Hotbar);
        if (layout.InventoryShown && layout.InventoryGroups.Sum() > 0)
            result.Add(HudArea.Inventory);
        result.Add(HudArea.Minimap);
        return result;
    }
}
