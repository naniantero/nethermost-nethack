namespace NetHack3D.Core;

/// <summary>
/// Where the pad's triggers jump the Map view's cursor (agent-tester issue 81), as the keys' getpos jumps (`<` `>`
/// stairs, `_` altars, `d` doors, `m` monsters): stairs, doors, features and creatures the Hero knows of, nearest first.
/// </summary>
public static class MapJumps
{
    /// <summary>The known stairs, doors, features and creatures but the Hero, nearest the Hero first (Chebyshev, then
    /// straight-line distance, then map order).</summary>
    public static IReadOnlyList<TilePos> Points(Snapshot s)
    {
        var found = new List<TilePos>();
        for (int i = 0; i < s.Terrain.Length; i++)
        {
            if (i == s.Hero.Index || !MapConstants.Known(s.Flags, i))
                continue;
            var t = (TerrainKind)s.Terrain[i];
            bool creature = MapConstants.CanSee(s.Flags, i) && s.Monsters[i] >= 0;
            if (creature || t is TerrainKind.StairsUp or TerrainKind.StairsDown or TerrainKind.Feature || MapConstants.IsDoor(t))
                found.Add(TilePos.FromIndex(i));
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
