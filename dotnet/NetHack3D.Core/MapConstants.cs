namespace NetHack3D.Core;

public readonly record struct TilePos(int X, int Y)
{
    public static readonly TilePos Zero = new(0, 0);

    public int Index => Y * MapConstants.Cols + X;
    public bool InBounds => X >= 0 && X < MapConstants.Cols && Y >= 0 && Y < MapConstants.Rows;

    /// <summary>The Tile at a row-major map index (the inverse of <see cref="Index"/>).</summary>
    public static TilePos FromIndex(int i) => new(i % MapConstants.Cols, i / MapConstants.Cols);

    public static TilePos operator +(TilePos a, TilePos b) => new(a.X + b.X, a.Y + b.Y);
    public static TilePos operator -(TilePos a, TilePos b) => new(a.X - b.X, a.Y - b.Y);
}

/// <summary>NHB_T_* in bridge/nhbridge.h.</summary>
public enum TerrainKind : byte
{
    None = 0,
    Stone = 1,
    Wall = 2,
    Floor = 3,
    Corridor = 4,
    Doorway = 5,
    DoorOpen = 6,
    DoorClosed = 7,
    StairsUp = 8,
    StairsDown = 9,
    Feature = 10,
    Tree = 11,
    Bars = 12,
    Water = 13,
    Lava = 14,
    /// <summary>A pit or spiked pit: a hole in the floor.</summary>
    Pit = 15,
}

/// <summary>
/// The NetHack trap types (include/trap.h) the 3D view draws as a block, as <c>NetHackBridgeClient.TrapType</c> gives
/// them for a trap Glyph; NHB_TRAP_* in bridge/nhbridge.h. Any other trap comes as its trap.h number, unnamed here.
/// </summary>
public enum TrapKind
{
    None = 0,
    RollingBoulder = 7,
    SleepingGas = 8,
}

/// <summary>What a <see cref="TerrainKind.Feature"/> Tile holds, by its map symbol.</summary>
public enum FeatureKind
{
    Other,
    Altar,
    Fountain,
    Throne,
    Sink,
    Grave,
}

/// <summary>Map symbol → <see cref="FeatureKind"/>, for every view that draws or marks features.</summary>
public static class FeatureKinds
{
    /// <summary>The feature a map symbol shows (NetHack's default symbols).</summary>
    public static FeatureKind Of(int ch) => ch switch
    {
        '_' => FeatureKind.Altar,
        '{' => FeatureKind.Fountain,
        '\\' => FeatureKind.Throne,
        '#' => FeatureKind.Sink,
        '|' => FeatureKind.Grave,
        _ => FeatureKind.Other,
    };
}

/// <summary>NHB_G_* in bridge/nhbridge.h.</summary>
public enum GlyphClass : byte
{
    Terrain = 0,
    Monster = 1,
    Object = 2,
    Effect = 3,
    Unexplored = 4,
}

/// <summary>NHB_* tile flags in bridge/nhbridge.h.</summary>
[Flags]
public enum TileFlags : byte
{
    None = 0,
    CanSee = 1,
    CouldSee = 2, // the Hero's line of sight, in view or Dark; read by nothing yet, here so the enum mirrors NHB_* whole
    Lit = 4,
    Seen = 8,
    InPit = 16, // the Hero or a monster on this Tile is down in a pit (not flying over it)
}

public static class MapConstants
{
    /// <summary>NHB_COLS / NHB_ROWS in bridge/nhbridge.h.</summary>
    public const int Cols = 80;
    public const int Rows = 21;
    public const int TileCount = Cols * Rows;

    /// <summary>The boulder's map symbol: every object shown with it is drawn as a boulder.</summary>
    public const char BoulderChar = '`';

    /// <summary>Inventory class display order (NetHack's pack order; the Items view's All tab).</summary>
    public const string InventoryOrder = "$\")[%?+!=/(*`0_";

    public static TerrainKind TerrainAt(ReadOnlySpan<byte> terrain, int x, int y)
    {
        if (!new TilePos(x, y).InBounds)
            return TerrainKind.None;
        return (TerrainKind)terrain[y * Cols + x];
    }

    /// <summary>
    /// Walkable: a T_NONE tile counts, since a glyph (Hero, monster, object)
    /// stands on ground; outside the map does not.
    /// </summary>
    private static bool IsGround(ReadOnlySpan<byte> terrain, int x, int y)
    {
        if (!new TilePos(x, y).InBounds)
            return false;
        var t = (TerrainKind)terrain[y * Cols + x];
        return t != TerrainKind.Stone && t != TerrainKind.Wall;
    }

    public static bool IsWall(ReadOnlySpan<byte> terrain, int x, int y)
    {
        if (!new TilePos(x, y).InBounds)
            return false;
        var t = (TerrainKind)terrain[y * Cols + x];
        return t == TerrainKind.Wall || IsDoor(t);
    }

    public static bool IsFrontWall(ReadOnlySpan<byte> terrain, int x, int y)
    {
        if (IsGround(terrain, x, y - 1))
            return true;
        if (!(IsGround(terrain, x - 1, y - 1) || IsGround(terrain, x + 1, y - 1)))
            return false;
        for (int dy = 0; dy <= 1; dy++)
        {
            for (int dx = -1; dx <= 1; dx++)
            {
                if (IsGround(terrain, x + dx, y + dy))
                    return false;
            }
        }
        return true;
    }

    /// <summary>A doorway, open door or closed door: a gap in a wall.</summary>
    public static bool IsDoor(TerrainKind t) =>
        t is TerrainKind.Doorway or TerrainKind.DoorOpen or TerrainKind.DoorClosed;

    /// <summary>A door in a wall that runs along the row: a wall or door to its west or east.</summary>
    public static bool DoorInRow(ReadOnlySpan<byte> terrain, int x, int y) =>
        IsWall(terrain, x - 1, y) || IsWall(terrain, x + 1, y);

    /// <summary>The Tile is In view.</summary>
    public static bool CanSee(ReadOnlySpan<byte> flags, int i) => (flags[i] & (byte)TileFlags.CanSee) != 0;

    /// <summary>The Hero or a monster on the Tile is down in a pit.</summary>
    public static bool InPit(ReadOnlySpan<byte> flags, int i) => (flags[i] & (byte)TileFlags.InPit) != 0;

    /// <summary>The Tile is In view or Remembered.</summary>
    public static bool Known(ReadOnlySpan<byte> flags, int i) =>
        (flags[i] & (byte)(TileFlags.Seen | TileFlags.CanSee)) != 0;

    public static int PosMod(int a, int b)
    {
        int m = a % b;
        return m < 0 ? m + b : m;
    }
}
