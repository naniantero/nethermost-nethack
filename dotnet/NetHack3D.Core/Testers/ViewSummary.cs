namespace NetHack3D.Core.Testers;

/// <summary>
/// What a player tells from the 3D view without inspecting it, for the agent testers: "a creature 2 E 1 N",
/// "something unseen" (the mist of a remembered unseen creature), stairs, doors, corridors leading on, features, water, traps. Never a name, letter or coordinate from the Snapshot.
/// </summary>
public static class ViewSummary
{
    /// <summary>Doors, water and lava farther than this aren't worth a line.</summary>
    public const int NearTiles = 8;

    /// <summary>The line for an object under the Hero: no direction.</summary>
    private const string UnderYou = "an item under you";

    private readonly record struct Entry(string What, int Dx, int Dy, bool Stairs)
    {
        public int Reach => Math.Max(Math.Abs(Dx), Math.Abs(Dy));
        public int Dist2 => Dx * Dx + Dy * Dy;
    }

    /// <summary>The entries nearest first, at most <paramref name="max"/>, stairs always kept.</summary>
    /// <param name="glyphName">The Core's Glyph names, only to tell the pet (marked in the 3D view) from other creatures.</param>
    public static IReadOnlyList<string> Lines(Snapshot s, Func<int, string> glyphName, int max = 15)
    {
        var found = new List<Entry>();
        Entry? water = null, lava = null;
        int heroIdx = s.Hero.Index;
        for (int i = 0; i < s.Terrain.Length; i++)
        {
            var p = TilePos.FromIndex(i);
            int dx = p.X - s.Hero.X, dy = p.Y - s.Hero.Y;
            bool seen = MapConstants.Known(s.Flags, i);
            bool inView = MapConstants.CanSee(s.Flags, i);
            var cls = (GlyphClass)s.GClass[i];
            var terrain = (TerrainKind)s.Terrain[i];
            bool near = Math.Max(Math.Abs(dx), Math.Abs(dy)) <= NearTiles;

            if (i != heroIdx && inView && s.Monsters[i] >= 0)
                found.Add(new(Hostiles.IsPetName(glyphName(s.Glyphs[i])) ? "your pet" : "a creature", dx, dy, false));
            if (i != heroIdx && seen && TerrainShapes.IsUnseenMarker(cls, s.Monsters[i], s.Chars[i]))
                found.Add(new("something unseen", dx, dy, false));
            if (i != heroIdx && inView && cls == GlyphClass.Object)
                found.Add(new(s.Chars[i] == MapConstants.BoulderChar ? "a boulder" : "an item", dx, dy, false));
            if (!seen) continue;
            if (terrain == TerrainKind.StairsUp) found.Add(new("stairs up", dx, dy, true));
            else if (terrain == TerrainKind.StairsDown) found.Add(new("stairs down", dx, dy, true));
            else if (MapConstants.IsDoor(terrain) && near) found.Add(new("a door", dx, dy, false));
            else if (terrain == TerrainKind.Corridor && near && i != heroIdx && OpenEnd(s, p)) found.Add(new("a corridor", dx, dy, false));
            else if (terrain == TerrainKind.Feature && cls == GlyphClass.Terrain && Feature(s.Chars[i]) is string f)
                found.Add(new(f, dx, dy, false));
            else if (terrain == TerrainKind.Water && near) water = Nearer(water, new("water", dx, dy, false));
            else if (terrain == TerrainKind.Lava && near) lava = Nearer(lava, new("lava", dx, dy, false));
            if (TerrainShapes.IsTrap(cls, s.Chars[i])) found.Add(new("a trap", dx, dy, false));
        }
        if (water is Entry w) found.Add(w);
        if (lava is Entry l) found.Add(l);

        var ordered = found.OrderBy(e => e.Reach).ThenBy(e => e.Dist2).ToList();
        int stairs = ordered.Count(e => e.Stairs);
        int others = Math.Max(0, max - stairs);
        var kept = new List<Entry>();
        if (s.HereTotal > 0) { kept.Add(new(UnderYou, 0, 0, false)); others--; }
        foreach (var e in ordered)
        {
            if (e.Stairs) kept.Add(e);
            else if (others > 0) { kept.Add(e); others--; }
        }
        return kept.Select(Line).ToList();
    }

    /// <summary>
    /// A seen corridor Tile with one known way on (a corridor, a door, floor) among its four straight neighbours: it
    /// leads on out of what is known, or ends. Where a corridor is seen end to end each Tile has two (NetHack digs
    /// corridors in straight steps, so a diagonal neighbour is no way on).
    /// </summary>
    private static bool OpenEnd(Snapshot s, TilePos p)
    {
        int ways = 0;
        foreach (var d in Straight)
        {
            var n = p + d;
            if (n.InBounds && MapConstants.Known(s.Flags, n.Index)
                && (TerrainKind)s.Terrain[n.Index] is not (TerrainKind.Stone or TerrainKind.Wall or TerrainKind.None))
                ways++;
        }
        return ways == 1;
    }

    private static readonly TilePos[] Straight = { new(0, -1), new(1, 0), new(0, 1), new(-1, 0) };

    private static Entry Nearer(Entry? a, Entry b) => a is Entry x && x.Dist2 <= b.Dist2 ? x : b;

    private static string? Feature(int ch) => FeatureKinds.Of(ch) switch
    {
        FeatureKind.Altar => "an altar",
        FeatureKind.Fountain => "a fountain",
        FeatureKind.Throne => "a throne",
        FeatureKind.Sink => "a sink",
        FeatureKind.Grave => "a grave",
        _ => null,
    };

    private static string Line(Entry e) => e.What == UnderYou ? e.What : e.What + " " + Offset(e.Dx, e.Dy);

    /// <summary>A place from the Hero in steps: "3 W 2 N", "4 E", or "here".</summary>
    public static string Offset(int dx, int dy)
    {
        if (dx == 0 && dy == 0) return "here";
        var parts = new List<string>();
        if (dx != 0) parts.Add($"{Math.Abs(dx)} {(dx > 0 ? "E" : "W")}");
        if (dy != 0) parts.Add($"{Math.Abs(dy)} {(dy > 0 ? "S" : "N")}");
        return string.Join(' ', parts);
    }
}
