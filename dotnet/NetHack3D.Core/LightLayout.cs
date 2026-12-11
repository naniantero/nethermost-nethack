namespace NetHack3D.Core;

public readonly record struct TorchPlacement(TilePos Tile, TilePos Facing);

/// <summary>
/// Where the light of lit areas goes: torches on the walls of seen, lit rooms.
/// Placement comes from Tile positions only, so a room keeps its torches as it is explored.
/// </summary>
public static class LightLayout
{
    private const int TorchPeriodX = 5;
    private const int TorchPeriodY = 4;
    public const float FlickerAmplitude = 0.15f;

    private static readonly TilePos[] Facings =
    {
        new(0, 1),
        new(1, 0),
        new(-1, 0),
    };

    public static bool LitGround(ReadOnlySpan<byte> terrain, ReadOnlySpan<byte> flags, int index)
    {
        byte f = flags[index];
        var t = (TerrainKind)terrain[index];
        return (f & (byte)TileFlags.Lit) != 0
            && (f & (byte)TileFlags.Seen) != 0
            && t != TerrainKind.Stone
            && t != TerrainKind.Wall;
    }

    public static List<TorchPlacement> Torches(ReadOnlySpan<byte> terrain, ReadOnlySpan<byte> flags)
    {
        var list = new List<TorchPlacement>();
        for (int y = 0; y < MapConstants.Rows; y++)
        {
            for (int x = 0; x < MapConstants.Cols; x++)
            {
                int i = y * MapConstants.Cols + x;
                if ((TerrainKind)terrain[i] != TerrainKind.Wall || (flags[i] & (byte)TileFlags.Seen) == 0)
                    continue;
                if (MapConstants.IsFrontWall(terrain, x, y) || BesideDoor(terrain, x, y))
                    continue;
                var facing = Facing(terrain, flags, x, y);
                if (facing == TilePos.Zero)
                    continue;
                bool keep = facing.Y == 1
                    ? MapConstants.PosMod(x + Hash(y, 1), TorchPeriodX) == 0
                    : MapConstants.PosMod(y + Hash(x, 2), TorchPeriodY) == 0;
                if (keep)
                    list.Add(new TorchPlacement(new TilePos(x, y), facing));
            }
        }
        return list;
    }

    /// <summary>
    /// A torch's light reaches from (fromX, fromZ) to (toX, toZ) over the known terrain: no wall, stone, unknown
    /// Tile, closed door or tree on the Tiles the ray crosses (Tiles centred on integers), the end Tile included; a
    /// ray through a corner is stopped by either Tile beside it.
    /// </summary>
    public static bool HasSight(ReadOnlySpan<byte> known, float fromX, float fromZ, float toX, float toZ)
    {
        int x = (int)MathF.Floor(fromX + 0.5f), z = (int)MathF.Floor(fromZ + 0.5f);
        int endX = (int)MathF.Floor(toX + 0.5f), endZ = (int)MathF.Floor(toZ + 0.5f);
        int stepX = Math.Sign(endX - x), stepZ = Math.Sign(endZ - z);
        float rayX = toX - fromX, rayZ = toZ - fromZ;
        while (x != endX || z != endZ)
        {
            float crossX = x == endX ? float.PositiveInfinity : (x + 0.5f * stepX - fromX) / rayX;
            float crossZ = z == endZ ? float.PositiveInfinity : (z + 0.5f * stepZ - fromZ) / rayZ;
            if (crossX == crossZ && (BlocksTorch(known, x + stepX, z) || BlocksTorch(known, x, z + stepZ)))
                return false;
            if (crossX <= crossZ)
                x += stepX;
            if (crossZ <= crossX)
                z += stepZ;
            if (BlocksTorch(known, x, z))
                return false;
        }
        return true;
    }

    private static bool BlocksTorch(ReadOnlySpan<byte> known, int x, int z) => MapConstants.TerrainAt(known, x, z) is
        TerrainKind.None or TerrainKind.Stone or TerrainKind.Wall or TerrainKind.DoorClosed or TerrainKind.Tree;

    public static float Flicker(float t, float phase)
    {
        float n = 0.5f * MathF.Sin(t * 7.3f + phase)
            + 0.3f * MathF.Sin(t * 13.1f + phase * 2.3f)
            + 0.2f * MathF.Sin(t * 3.7f + phase * 0.7f);
        return 1.0f + FlickerAmplitude * n;
    }

    private static TilePos Facing(ReadOnlySpan<byte> terrain, ReadOnlySpan<byte> flags, int x, int y)
    {
        foreach (var d in Facings)
        {
            var n = new TilePos(x, y) + d;
            if (n.InBounds && LitGround(terrain, flags, n.Index))
                return d;
        }
        return TilePos.Zero;
    }

    private static bool BesideDoor(ReadOnlySpan<byte> terrain, int x, int y)
    {
        for (int dy = -1; dy <= 1; dy++)
        {
            for (int dx = -1; dx <= 1; dx++)
            {
                if (MapConstants.IsDoor(MapConstants.TerrainAt(terrain, x + dx, y + dy)))
                    return true;
            }
        }
        return false;
    }

    private static int Hash(int a, int b) =>
        MapConstants.PosMod((a * 73856093) ^ (b * 19349663), 1000);
}
