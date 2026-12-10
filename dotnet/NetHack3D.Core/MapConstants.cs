namespace NetHack3D.Core;

public readonly record struct TilePos(int X, int Y)
{
    public static readonly TilePos Zero = new(0, 0);

    public int Index => Y * MapConstants.Cols + X;
    public bool InBounds => X >= 0 && X < MapConstants.Cols && Y >= 0 && Y < MapConstants.Rows;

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
    Lit = 4,
    Seen = 8,
}

public static class MapConstants
{
    public const int Cols = 80;
    public const int Rows = 21;
    public const int TileCount = Cols * Rows;

    /// <summary>Inventory class display order (NetHack's pack order; the Items view's All tab).</summary>
    public const string InventoryOrder = "$\")[%?+!=/(*`0_";

    public static TerrainKind TerrainAt(ReadOnlySpan<byte> terrain, int x, int y)
    {
        if (x < 0 || x >= Cols || y < 0 || y >= Rows)
            return TerrainKind.None;
        return (TerrainKind)terrain[y * Cols + x];
    }

    /// <summary>
    /// Walkable: a T_NONE tile counts, since a glyph (Hero, monster, object)
    /// stands on ground; outside the map does not.
    /// </summary>
    private static bool IsGround(ReadOnlySpan<byte> terrain, int x, int y)
    {
        if (x < 0 || x >= Cols || y < 0 || y >= Rows)
            return false;
        var t = (TerrainKind)terrain[y * Cols + x];
        return t != TerrainKind.Stone && t != TerrainKind.Wall;
    }

    public static bool IsWall(ReadOnlySpan<byte> terrain, int x, int y)
    {
        if (x < 0 || x >= Cols || y < 0 || y >= Rows)
            return false;
        var t = (TerrainKind)terrain[y * Cols + x];
        return t is TerrainKind.Wall or TerrainKind.DoorClosed or TerrainKind.DoorOpen or TerrainKind.Doorway;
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

    public static int PosMod(int a, int b)
    {
        int m = a % b;
        return m < 0 ? m + b : m;
    }
}
