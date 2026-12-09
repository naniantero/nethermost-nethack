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
/// ↓ Map); LB/RB, Tab/Shift-Tab step between the views in tab order, wrapping, past any view that
/// isn't there.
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

    /// <summary>The next (+1) or previous (-1) view that `available` allows.</summary>
    public static HubTab Step(HubTab from, int step, Func<HubTab, bool>? available = null)
    {
        var all = Enum.GetValues<HubTab>();
        int at = Array.IndexOf(all, from);
        for (int i = 1; i <= all.Length; i++)
        {
            var t = all[MapConstants.PosMod(at + Math.Sign(step) * i, all.Length)];
            if (available == null || available(t))
                return t;
        }
        return from;
    }
}
