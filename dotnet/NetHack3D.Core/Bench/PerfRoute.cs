namespace NetHack3D.Core.Bench;

/// <summary>Where the perf run walks: the stairs and the middle of every room, so the camera passes most of a Level.</summary>
public static class PerfRoute
{
    /// <summary>A floor region smaller than this is a nook, not a room.</summary>
    public const int MinRoomTiles = 4;

    /// <summary>The Tiles to travel to, in order: down stairs, up stairs, then each room's centre; no duplicates, never the Hero's own Tile.</summary>
    public static IReadOnlyList<TilePos> Targets(byte[] terrain, TilePos hero)
    {
        var all = new List<TilePos>();
        var down = StairsOf(terrain, TerrainKind.StairsDown);
        var up = StairsOf(terrain, TerrainKind.StairsUp);
        all.AddRange(down.Take(1));
        all.AddRange(up.Take(1));
        all.AddRange(down.Skip(1)); // branch stairs, after the main pair
        all.AddRange(up.Skip(1));
        foreach (var region in FloorRegions(terrain))
            if (region.Count >= MinRoomTiles) all.Add(Centre(region));
        var seen = new HashSet<TilePos> { hero };
        return all.Where(seen.Add).ToList();
    }

    private static List<TilePos> StairsOf(byte[] terrain, TerrainKind kind)
    {
        var found = new List<TilePos>();
        for (int i = 0; i < terrain.Length; i++)
            if (terrain[i] == (byte)kind) found.Add(TilePos.FromIndex(i));
        return found;
    }

    /// <summary>The 4-connected regions of Floor Tiles, each in discovery order, regions ordered by their first Tile in row-major order.</summary>
    private static List<List<TilePos>> FloorRegions(byte[] terrain)
    {
        var regions = new List<List<TilePos>>();
        var seen = new bool[terrain.Length];
        for (int i = 0; i < terrain.Length; i++)
        {
            if (seen[i] || terrain[i] != (byte)TerrainKind.Floor) continue;
            var region = new List<TilePos>();
            var queue = new Queue<TilePos>();
            seen[i] = true;
            queue.Enqueue(TilePos.FromIndex(i));
            while (queue.Count > 0)
            {
                var p = queue.Dequeue();
                region.Add(p);
                foreach (var n in Neighbours(p))
                {
                    if (!n.InBounds || seen[n.Index] || terrain[n.Index] != (byte)TerrainKind.Floor) continue;
                    seen[n.Index] = true;
                    queue.Enqueue(n);
                }
            }
            regions.Add(region);
        }
        return regions;
    }

    private static IEnumerable<TilePos> Neighbours(TilePos p)
    {
        yield return new TilePos(p.X + 1, p.Y);
        yield return new TilePos(p.X - 1, p.Y);
        yield return new TilePos(p.X, p.Y + 1);
        yield return new TilePos(p.X, p.Y - 1);
    }

    /// <summary>The region Tile nearest the region's mean; ties go to the lowest Terrain index.</summary>
    private static TilePos Centre(List<TilePos> region)
    {
        double mx = region.Average(t => t.X), my = region.Average(t => t.Y);
        return region.OrderBy(t => (t.X - mx) * (t.X - mx) + (t.Y - my) * (t.Y - my)).ThenBy(t => t.Index).First();
    }
}
