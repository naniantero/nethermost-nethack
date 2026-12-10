namespace NetHack3D.Core;

/// <summary>A Hub view, in tab order: the compass read clockwise from the left.</summary>
public enum HubTab
{
    Items,
    Character,
    Spells,
    Map,
}

/// <summary>
/// Moving round the Hub: a direction picks a view on the compass (← Items, → Spells, ↑ Character,
/// ↓ Map); LB/RB, Tab/Shift-Tab step between the views in tab order, wrapping.
/// </summary>
public static class HubNav
{
    /// <summary>The view in a stick or arrow direction (screen y down), or null at rest.</summary>
    public static HubTab? At(float x, float y)
    {
        if (x == 0 && y == 0)
            return null;
        if (Math.Abs(x) >= Math.Abs(y))
            return x < 0 ? HubTab.Items : HubTab.Spells;
        return y < 0 ? HubTab.Character : HubTab.Map;
    }

    /// <summary>The next (+1) or previous (-1) view, wrapping.</summary>
    public static HubTab Step(HubTab from, int step)
    {
        var all = Enum.GetValues<HubTab>();
        return all[MapConstants.PosMod(Array.IndexOf(all, from) + Math.Sign(step), all.Length)];
    }
}
