namespace NetHack3D.Core;

/// <summary>A HUD area the gamepad can focus, in the focus ring's order (clockwise from the top).</summary>
public enum HudArea
{
    Map,
    Hotbar,
    Minimap,
}

/// <summary>
/// What the HUD shows now, as far as the gamepad's focus cares: the Hotbar's slot and tab
/// counts, where the Hero is (the Minimap cursor starts there) and whether the Minimap has shrunk
/// to its map button (narrow screens).
/// </summary>
public readonly record struct HudLayout(
    int HotbarSlots,
    int HotbarTabs,
    TilePos Hero,
    int HotbarTab = 0,
    int HotbarPages = 1,
    int HotbarPage = 0,
    bool MinimapCollapsed = false);

/// <summary>
/// The gamepad's focus on the HUD. LB/RB step through the areas shown; within the focused area the
/// D-pad moves: the Hotbar slot (left/right, turning the page past either end) and tab (up/down),
/// or a cursor on the Minimap.
/// </summary>
public sealed class HudFocus
{
    public HudArea Area { get; private set; } = HudArea.Map;
    public int Slot { get; private set; }
    public int Tab { get; private set; }
    public int Page { get; private set; }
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

    public static List<HudArea> Choices(HudLayout layout)
    {
        var result = new List<HudArea> { HudArea.Map };
        if (layout.HotbarSlots > 0)
            result.Add(HudArea.Hotbar);
        result.Add(HudArea.Minimap);
        return result;
    }
}
