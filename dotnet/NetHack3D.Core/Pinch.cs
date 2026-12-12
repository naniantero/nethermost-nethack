namespace NetHack3D.Core;

/// <summary>
/// The fingers on the 3D view: while two are down, the change in their spread zooms the camera (the player's zoom;
/// agent-tester issue 07, developer's choice 2026-12-12). The two lowest finger indices down count.
/// </summary>
public sealed class Pinch
{
    private const float MinSpread = 10f; // spreads under this many points give no ratio (two fingers on one spot)

    private readonly SortedDictionary<int, (float X, float Y)> _at = new();

    /// <summary>Two fingers or more are down (for tests).</summary>
    public bool Active => _at.Count >= 2;

    /// <summary>A finger came down or went up.</summary>
    public void Touch(int index, float x, float y, bool down)
    {
        if (down)
            _at[index] = (x, y);
        else
            _at.Remove(index);
    }

    /// <summary>A finger moved: the zoom factor it makes (the spread before over the spread now: over 1 pulls back), or 1.</summary>
    public float Drag(int index, float x, float y)
    {
        if (!_at.ContainsKey(index))
            return 1f;
        float before = Spread();
        _at[index] = (x, y);
        float after = Spread();
        return before >= MinSpread && after >= MinSpread ? before / after : 1f;
    }

    /// <summary>Every finger up: a new game.</summary>
    public void Clear() => _at.Clear();

    private float Spread()
    {
        if (_at.Count < 2)
            return 0f;
        using var e = _at.Values.GetEnumerator();
        e.MoveNext();
        var a = e.Current;
        e.MoveNext();
        var b = e.Current;
        return MathF.Sqrt((a.X - b.X) * (a.X - b.X) + (a.Y - b.Y) * (a.Y - b.Y));
    }
}
