namespace NetHack3D.Core;

/// <summary>
/// Where the pad's triggers jump the Map view's cursor (agent-tester issue 81), as the keys' getpos jumps (`<` `>`
/// stairs, `_` altars, `d` doors, `m` monsters): what the Map view marks (<see cref="MinimapModel"/>: stairs, features,
/// creatures in sight;
/// not its boulders and traps, which a Sokoban level has dozens of) and its doors, nearest first.
/// </summary>
public static class MapJumps
{
    /// <summary>The Map's markers but the Hero's, boulders and traps, and its doors, nearest the Hero first (Chebyshev, then straight-line
    /// distance, then map order).</summary>
    public static IReadOnlyList<TilePos> Points(Snapshot s)
    {
        var map = MinimapModel.Build(s);
        var found = map.Markers
            .Where(m => m.Kind is not (MinimapMarkerKind.Hero or MinimapMarkerKind.Boulder or MinimapMarkerKind.Trap)).Select(m => m.At).ToHashSet();
        for (int i = 0; i < MapConstants.TileCount && i < s.Terrain.Length; i++)
        {
            var p = TilePos.FromIndex(i);
            if (p != s.Hero && map.CellAt(p.X, p.Y) == MinimapCell.Door)
                found.Add(p);
        }
        return found
            .OrderBy(p => Math.Max(Math.Abs(p.X - s.Hero.X), Math.Abs(p.Y - s.Hero.Y)))
            .ThenBy(p => (p.X - s.Hero.X) * (p.X - s.Hero.X) + (p.Y - s.Hero.Y) * (p.Y - s.Hero.Y))
            .ThenBy(p => p.Index)
            .ToList();
    }

    /// <summary>The point after the cursor's (`dir` 1) or before it (-1), round the list; from a Tile not in it, the
    /// first or the last. Null when there is none.</summary>
    public static TilePos? Next(IReadOnlyList<TilePos> points, TilePos cursor, int dir)
    {
        if (points.Count == 0)
            return null;
        int at = -1;
        for (int k = 0; k < points.Count; k++)
            if (points[k] == cursor)
                at = k;
        if (at < 0)
            return dir > 0 ? points[0] : points[^1];
        return points[((at + dir) % points.Count + points.Count) % points.Count];
    }
}
