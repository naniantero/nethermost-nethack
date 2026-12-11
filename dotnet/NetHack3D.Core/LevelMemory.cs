namespace NetHack3D.Core;

/// <summary>
/// What the Hero remembers of each Level (dungeon, depth): the terrain seen so far (a Tile the Core no longer
/// shows keeps what it last showed) and the feature at each feature Tile (from when its terrain last showed, so an
/// object dropped on an altar keeps it an altar). Pure: LevelView builds the world from it.
/// </summary>
public sealed class LevelMemory
{
    /// <summary>One Level's memory: its terrain and its feature Tiles' map symbols (Tile index → symbol).</summary>
    private sealed class Memory
    {
        public byte[] Known = Array.Empty<byte>();
        public readonly Dictionary<int, int> Features = new();
    }

    private static readonly (int Dnum, int Depth) NoLevel = (-1, -1);

    private readonly Dictionary<(int Dnum, int Depth), Memory> _levels = new();
    private (int Dnum, int Depth) _level = NoLevel;
    private Memory _current = new();

    /// <summary>This Level's terrain as remembered (TerrainKind per Tile); empty before the first Snapshot.</summary>
    public byte[] Known => _current.Known;

    /// <summary>The Snapshot's terrain and features merged into its Level's memory; true when the Level changed.</summary>
    public bool Note(Snapshot s)
    {
        var key = (s.Dnum, s.Depth);
        bool changed = key != _level;
        _level = key;
        if (changed)
        {
            if (!_levels.TryGetValue(key, out var m))
            {
                m = new Memory();
                _levels[key] = m;
            }
            _current = m;
        }
        var known = Merge(_current.Known, s.Terrain);
        int hero = s.Hero.Index;
        if (s.Hero.InBounds && hero < known.Length && (TerrainKind)known[hero] == TerrainKind.Stone)
            known[hero] = (byte)TerrainKind.None; // the Hero stands on it: not rock
        _current.Known = known;
        RememberFeatures(s);
        return changed;
    }

    /// <summary>A new game: every Level forgotten.</summary>
    public void Clear()
    {
        _level = NoLevel;
        _levels.Clear();
        _current = new Memory();
    }

    /// <summary>The feature remembered at Tile index i; an altar until its symbol is known.</summary>
    public FeatureKind FeatureAt(int i) => _current.Features.TryGetValue(i, out int ch) ? FeatureKinds.Of(ch) : FeatureKind.Altar;

    /// <summary>The new terrain, with what is known kept where it shows None; another size: the new terrain alone.</summary>
    public static byte[] Merge(byte[] known, byte[] terrain)
    {
        var outArr = (byte[])terrain.Clone();
        if (known.Length != terrain.Length)
            return outArr;
        for (int i = 0; i < outArr.Length; i++)
        {
            if (outArr[i] == (byte)TerrainKind.None)
                outArr[i] = known[i];
        }
        return outArr;
    }

    private void RememberFeatures(Snapshot s)
    {
        var terrain = s.Terrain;
        var gclass = s.GClass;
        var chars = s.Chars;
        for (int i = 0; i < terrain.Length && i < chars.Length; i++)
        {
            if ((TerrainKind)terrain[i] == TerrainKind.Feature && (GlyphClass)gclass[i] == GlyphClass.Terrain)
                _current.Features[i] = chars[i];
        }
    }
}
