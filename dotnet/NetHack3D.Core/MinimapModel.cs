namespace NetHack3D.Core;

/// <summary>What one minimap tile is drawn as.</summary>
public enum MinimapCell : byte
{
    Unexplored,
    Floor,
    Corridor,
    Wall,
    Door,
    Water,
    Lava,
    Tree,
    Bars,
}

public enum MinimapMarkerKind : byte
{
    StairsDown,
    StairsUp,
    Altar,
    Fountain,
    Feature, // sink, throne, grave: no marker of its own
    Boulder, // seen or remembered: Sokoban's puzzle reads on the Map
    Trap,    // a seen or remembered trap, a pit too
    Monster, // one the Hero sees now
    Hero,
}

public readonly record struct MinimapMarker(TilePos At, MinimapMarkerKind Kind);

/// <summary>
/// The minimap's view of a Snapshot: what each of the 80×21 tiles is drawn as.
/// </summary>
public sealed class MinimapModel
{
    private readonly MinimapCell[] _cells;
    private readonly bool[] _inSight;

    /// <summary>In map order, a monster after the stairs it stands on, the Hero last: later ones draw on top.</summary>
    public IReadOnlyList<MinimapMarker> Markers { get; }

    private MinimapModel(MinimapCell[] cells, bool[] inSight, IReadOnlyList<MinimapMarker> markers)
    {
        _cells = cells;
        _inSight = inSight;
        Markers = markers;
    }

    public static MinimapModel Build(Snapshot s)
    {
        var cells = new MinimapCell[MapConstants.TileCount];
        for (int i = 0; i < cells.Length && i < s.Terrain.Length; i++)
            cells[i] = CellOf((TerrainKind)s.Terrain[i]);
        var inSight = new bool[MapConstants.TileCount];
        for (int i = 0; i < inSight.Length && i < s.Flags.Length; i++)
            inSight[i] = MapConstants.CanSee(s.Flags, i);
        var markers = new List<MinimapMarker>();
        for (int i = 0; i < cells.Length && i < s.Terrain.Length; i++)
        {
            var at = TilePos.FromIndex(i);
            if (at == s.Hero)
                continue;
            if (TerrainMarker(s, i) is MinimapMarkerKind terrain)
                markers.Add(new MinimapMarker(at, terrain));
            if (ThingMarker(s, i) is MinimapMarkerKind thing)
                markers.Add(new MinimapMarker(at, thing));
            if (s.GClass[i] == (byte)GlyphClass.Monster && MapConstants.CanSee(s.Flags, i))
                markers.Add(new MinimapMarker(at, MinimapMarkerKind.Monster));
        }
        markers.Add(new MinimapMarker(s.Hero, MinimapMarkerKind.Hero));
        return new MinimapModel(cells, inSight, markers);
    }

    public MinimapCell CellAt(int x, int y) =>
        new TilePos(x, y).InBounds ? _cells[y * MapConstants.Cols + x] : MinimapCell.Unexplored;

    /// <summary>The Hero sees the tile now; others are drawn dimmer, as remembered.</summary>
    public bool InSight(int x, int y) =>
        new TilePos(x, y).InBounds && _inSight[y * MapConstants.Cols + x];

    private static MinimapMarkerKind? TerrainMarker(Snapshot s, int i)
    {
        return (TerrainKind)s.Terrain[i] switch
        {
            TerrainKind.StairsDown => MinimapMarkerKind.StairsDown,
            TerrainKind.StairsUp => MinimapMarkerKind.StairsUp,
            TerrainKind.Feature => FeatureKinds.Of(s.Chars[i]) switch
            {
                FeatureKind.Altar => MinimapMarkerKind.Altar,
                FeatureKind.Fountain => MinimapMarkerKind.Fountain,
                _ => MinimapMarkerKind.Feature,
            },
            _ => null,
        };
    }

    /// <summary>A boulder or a trap the Map shows, from the Glyph the Hero sees or remembers there.</summary>
    private static MinimapMarkerKind? ThingMarker(Snapshot s, int i)
    {
        var g = (GlyphClass)s.GClass[i];
        if (g == GlyphClass.Object && s.Chars[i] == MapConstants.BoulderChar)
            return MinimapMarkerKind.Boulder;
        if (TerrainShapes.IsTrap(g, s.Chars[i]) || (TerrainKind)s.Terrain[i] == TerrainKind.Pit)
            return MinimapMarkerKind.Trap;
        return null;
    }

    private static MinimapCell CellOf(TerrainKind t) => t switch
    {
        TerrainKind.Stone => MinimapCell.Unexplored,
        TerrainKind.Wall => MinimapCell.Wall,
        TerrainKind.Corridor => MinimapCell.Corridor,
        _ when MapConstants.IsDoor(t) => MinimapCell.Door,
        TerrainKind.Water => MinimapCell.Water,
        TerrainKind.Lava => MinimapCell.Lava,
        TerrainKind.Tree => MinimapCell.Tree,
        TerrainKind.Bars => MinimapCell.Bars,
        _ => MinimapCell.Floor,
    };
}
