namespace NetHack3D.Core;

/// <summary>What a stone Tile is built as: nothing, a rock block, or a low front rock (the camera looks over it).</summary>
public enum RockKind { None, Rock, FrontRock }

/// <summary>
/// Which block a Tile's terrain gets from its neighbours: rock along corridors, front doors, and which Tiles show a
/// Card instead of 3D. Pure grid logic; LevelView places the blocks.
/// </summary>
public static class TerrainShapes
{
    /// <summary>A trap's map symbol.</summary>
    public const char TrapChar = '^';
    private const int UnseenChar = 'I'; // the remembered unseen creature's map symbol (default symset)

    /// <summary>
    /// A stone Tile next to a corridor, once seen (without flags of map size: always): a front rock where the camera looks
    /// over it (south of the corridor, or the inner corner of a bend), else rock. Other Tiles: None.
    /// </summary>
    public static RockKind RockAt(ReadOnlySpan<byte> terrain, ReadOnlySpan<byte> flags, int x, int y)
    {
        if (MapConstants.TerrainAt(terrain, x, y) != TerrainKind.Stone)
            return RockKind.None;
        if (flags.Length == MapConstants.TileCount && !MapConstants.Known(flags, new TilePos(x, y).Index))
            return RockKind.None;
        bool near = false;
        for (int dy = -1; dy <= 1; dy++)
        {
            for (int dx = -1; dx <= 1; dx++)
            {
                if (MapConstants.TerrainAt(terrain, x + dx, y + dy) == TerrainKind.Corridor)
                    near = true;
            }
        }
        if (!near)
            return RockKind.None;
        if (MapConstants.IsFrontWall(terrain, x, y))
            return RockKind.FrontRock;
        for (int dy = -1; dy <= 1; dy += 2)
        {
            for (int dx = -1; dx <= 1; dx += 2)
            {
                if (MapConstants.TerrainAt(terrain, x + dx, y) == TerrainKind.Corridor
                    && MapConstants.TerrainAt(terrain, x, y + dy) == TerrainKind.Corridor
                    && MapConstants.TerrainAt(terrain, x + dx, y + dy) != TerrainKind.Corridor)
                    return RockKind.FrontRock;
            }
        }
        return RockKind.Rock;
    }

    /// <summary>A door with a front wall beside it (west or east): it is built low, as the wall.</summary>
    public static bool IsFrontDoor(ReadOnlySpan<byte> terrain, int x, int y)
    {
        for (int dx = -1; dx <= 1; dx += 2)
        {
            if (MapConstants.TerrainAt(terrain, x + dx, y) == TerrainKind.Wall && MapConstants.IsFrontWall(terrain, x + dx, y))
                return true;
        }
        return false;
    }

    /// <summary>A Tile showing a monster, an object, an effect or a trap gets a Card; stairs and features read as 3D.</summary>
    public static bool GetsCard(GlyphClass g, int ch) =>
        g is GlyphClass.Monster or GlyphClass.Object or GlyphClass.Effect || IsTrap(g, ch);

    /// <summary>A Tile showing a trap (<see cref="TrapChar"/>).</summary>
    public static bool IsTrap(GlyphClass g, int ch) => g == GlyphClass.Terrain && ch == TrapChar;

    /// <summary>
    /// NetHack's remembered unseen creature (its 'I' marker, from fighting something invisible): a monster-class Tile
    /// with no species. Drawn as mist, not a Card.
    /// </summary>
    public static bool IsUnseenMarker(GlyphClass g, int mon, int ch) => g == GlyphClass.Monster && mon < 0 && ch == UnseenChar;
}
