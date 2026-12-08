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
            inSight[i] = (s.Flags[i] & (byte)TileFlags.CanSee) != 0;
        var markers = new List<MinimapMarker>();
        for (int i = 0; i < cells.Length && i < s.Terrain.Length; i++)
        {
            var at = new TilePos(i % MapConstants.Cols, i / MapConstants.Cols);
            if (at == s.Hero)
                continue;
            if (TerrainMarker(s, i) is MinimapMarkerKind terrain)
                markers.Add(new MinimapMarker(at, terrain));
            if (s.GClass[i] == (byte)GlyphClass.Monster && (s.Flags[i] & (byte)TileFlags.CanSee) != 0)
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

    /// <summary>
    /// The tile under a point on a map drawn <paramref name="width"/>×<paramref name="height"/>
    /// from its top-left corner; null off the map.
    /// </summary>
    public static TilePos? TileAt(float px, float py, float width, float height)
    {
        if (px < 0 || py < 0 || px >= width || py >= height)
            return null;
        var t = new TilePos((int)(px * MapConstants.Cols / width), (int)(py * MapConstants.Rows / height));
        return t.InBounds ? t : null;
    }

    private static MinimapMarkerKind? TerrainMarker(Snapshot s, int i)
    {
        return (TerrainKind)s.Terrain[i] switch
        {
            TerrainKind.StairsDown => MinimapMarkerKind.StairsDown,
            TerrainKind.StairsUp => MinimapMarkerKind.StairsUp,
            TerrainKind.Feature => s.Chars[i] switch
            {
                '_' => MinimapMarkerKind.Altar,
                '{' => MinimapMarkerKind.Fountain,
                _ => MinimapMarkerKind.Feature,
            },
            _ => null,
        };
    }

    private static MinimapCell CellOf(TerrainKind t) => t switch
    {
        TerrainKind.Stone => MinimapCell.Unexplored,
        TerrainKind.Wall => MinimapCell.Wall,
        TerrainKind.Corridor => MinimapCell.Corridor,
        TerrainKind.Doorway or TerrainKind.DoorOpen or TerrainKind.DoorClosed => MinimapCell.Door,
        TerrainKind.Water => MinimapCell.Water,
        TerrainKind.Lava => MinimapCell.Lava,
        TerrainKind.Tree => MinimapCell.Tree,
        TerrainKind.Bars => MinimapCell.Bars,
        _ => MinimapCell.Floor,
    };
}
