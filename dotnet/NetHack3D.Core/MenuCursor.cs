namespace NetHack3D.Core;

/// <summary>A place for the Menu's keys' cursor: a line (its index), or footer button k (0 the Primary).</summary>
public readonly record struct MenuStop(int Line, int Foot)
{
    public static MenuStop OnLine(int line) => new(line, -1);
    public static MenuStop OnFooter(int k) => new(-1, k);
}

/// <summary>
/// The Menu window's cursor sums and its hint sentence: ↑↓ over a list's pickable lines, the arrows over a grid of
/// tiles in groups, Tab over the lines then the footer buttons. Pure: MenuOverlay keeps the cursor and draws it.
/// </summary>
public static class MenuCursor
{
    /// <summary>↑ (-1) or ↓ (+1) in a list: the next pickable line, wrapping; from nowhere the first or last. Null: stay.</summary>
    public static int? ListStep(IReadOnlyList<MenuLine> lines, int cursor, int dy)
    {
        if (dy == 0)
            return null;
        int step = dy;
        int n = lines.Count;
        int i = cursor;
        for (int k = 0; k < n; k++)
        {
            i = i >= 0 ? MapConstants.PosMod(i + step, n) : (step > 0 ? 0 : n - 1);
            if (lines[i].Selectable)
                break;
        }
        return i >= 0 && i < n && lines[i].Selectable ? i : null;
    }

    /// <summary>
    /// The tile one step from `cursor` in a grid of `cols` columns, or null to stay. Sideways follows reading order
    /// across groups; up and down keep the column, moving into the previous or next group past a group's edge.
    /// From nowhere, or off the tiles, the first tile.
    /// </summary>
    public static int? GridStep(IReadOnlyList<IReadOnlyList<int>> groups, int cursor, int dx, int dy, int cols)
    {
        if (groups.Count == 0)
            return null;
        if (cursor < 0)
            return groups[0][0];

        int gi = -1;
        int pos = -1;
        for (int g = 0; g < groups.Count; g++)
        {
            pos = IndexOf(groups[g], cursor);
            if (pos >= 0)
            {
                gi = g;
                break;
            }
        }
        if (gi < 0)
            return groups[0][0];

        var group = groups[gi];
        if (dx != 0)
        {
            var flat = groups.SelectMany(g => g).ToList();
            int k = flat.IndexOf(cursor) + dx;
            return k >= 0 && k < flat.Count ? flat[k] : null;
        }
        if (dy > 0)
        {
            if (pos + cols < group.Count)
                return group[pos + cols];
            if (pos / cols < (group.Count - 1) / cols)
                return group[^1]; // the last row is shorter
            if (gi + 1 < groups.Count)
            {
                var next = groups[gi + 1];
                return next[Math.Min(pos % cols, next.Count - 1)];
            }
        }
        else if (dy < 0)
        {
            if (pos - cols >= 0)
                return group[pos - cols];
            if (gi > 0)
            {
                var prev = groups[gi - 1];
                int lastRow = (prev.Count - 1) / cols;
                return prev[Math.Min(lastRow * cols + pos % cols, prev.Count - 1)];
            }
        }
        return null;
    }

    /// <summary>
    /// Tab (+1) / Shift-Tab (-1): the pickable lines in order (none in a menu that only shows), then the `footers`
    /// buttons, round again; from nowhere the first or last stop. Null: nothing to stop on.
    /// </summary>
    public static MenuStop? Tab(IReadOnlyList<MenuLine> lines, bool pickable, int footers, MenuStop? at, int d)
    {
        var stops = new List<MenuStop>();
        if (pickable)
            for (int i = 0; i < lines.Count; i++)
                if (lines[i].Selectable)
                    stops.Add(MenuStop.OnLine(i));
        for (int k = 0; k < footers; k++)
            stops.Add(MenuStop.OnFooter(k));
        if (stops.Count == 0)
            return null;
        int from = at is { } s ? stops.IndexOf(s) : -1;
        int to = from < 0 ? (d > 0 ? 0 : stops.Count - 1) : MapConstants.PosMod(from + d, stops.Count);
        return stops[to];
    }

    /// <summary>
    /// The footer's hint with its keys in `{key}` markup: the letters' range ("Click or press {a}–{c} to select",
    /// {.} all, {-} none in a pick-any menu), the pad's Ⓐ, or a tap where keys don't show; "" for a menu that only shows.
    /// </summary>
    public static string Hint(MenuHow how, IReadOnlyList<MenuLine> lines, bool pad, bool keysShown)
    {
        if (how is not (MenuHow.One or MenuHow.Any))
            return "";
        string verb = how == MenuHow.Any ? "select" : "pick";
        var letters = lines.Where(l => l.Selectable && l.Letter != "").Select(l => l.Letter).ToList();
        string keys = letters.Count switch
        {
            0 => "",
            1 => $"{{{letters[0]}}}",
            _ => $"{{{letters[0]}}}–{{{letters[^1]}}}",
        };
        string text = pad ? $"{{Ⓐ}} {verb}s" // a phone's pad too: its Ⓐ is the one keycap shown there
            : !keysShown ? $"Tap to {verb}"
            : keys == "" ? $"Click to {verb}"
            : $"Click or press {keys} to {verb}";
        if (how == MenuHow.Any && !pad && keysShown)
            text += "   {.} all   {-} none";
        return text;
    }

    private static int IndexOf(IReadOnlyList<int> list, int value)
    {
        for (int i = 0; i < list.Count; i++)
            if (list[i] == value)
                return i;
        return -1;
    }
}
