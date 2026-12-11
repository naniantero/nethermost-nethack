namespace NetHack3D.Core;

/// <summary>
/// The debris meshes: the first <see cref="Stones"/> of <see cref="All"/> are stones, the rest slabs; a piece's reach
/// is how far its mesh spreads at scale 1 (it is kept inside its Tile).
/// </summary>
public readonly record struct DebrisKinds(int Stones, int All, float StoneReach, float SlabReach);

/// <summary>One stone or slab: which mesh, where (map coordinates, Tiles centred on integers), its scale and its turn.</summary>
public readonly record struct DebrisPiece(int Variant, float X, float Z, float ScaleX, float ScaleY, float ScaleZ, float Yaw);

/// <summary>
/// Fallen stones on floors and in corridors, scattered from each Tile's hash so a Tile always looks the same. Pure:
/// LevelView places the meshes.
/// </summary>
public static class Debris
{
    private static readonly TilePos[] Sides = { new(-1, 0), new(1, 0), new(0, -1), new(0, 1) };

    /// <summary>A Tile's fixed hash: it seeds its debris and turns its floor block.</summary>
    public static long TileHash(int x, int y) => ((long)x * 73856093L) ^ ((long)y * 19349663L);

    /// <summary>
    /// A floor Tile's debris, added to <paramref name="into"/>: on one Tile in seventeen, one in four by a wall,
    /// one to three stones (or a collapse of three to seven with slabs) against the wall beside it.
    /// </summary>
    public static void OnFloor(ReadOnlySpan<byte> terrain, int x, int y, DebrisKinds kinds, List<DebrisPiece> into)
    {
        long hash = TileHash(x, y);
        float wallX = 0, wallZ = 0;
        foreach (var side in Sides)
        {
            if (MapConstants.TerrainAt(terrain, x + side.X, y + side.Y) == TerrainKind.Wall)
            {
                wallX += side.X;
                wallZ += side.Y;
            }
        }
        bool open = wallX == 0 && wallZ == 0;
        if ((hash >> 6) % 100 >= (open ? 6 : 25))
            return;

        var rng = Seeded(hash);
        float edgeX, edgeZ;
        if (open)
            (edgeX, edgeZ) = FromAngle(rng.NextSingle() * MathF.Tau);
        else
        {
            float length = MathF.Sqrt(wallX * wallX + wallZ * wallZ);
            (edgeX, edgeZ) = (wallX / length, wallZ / length);
        }
        float at = 0.18f + rng.NextSingle() * 0.13f;
        float anchorX = edgeX * at, anchorZ = edgeZ * at;
        bool collapse = rng.Next(4) == 0;
        int count = collapse ? rng.Next(3, 8) : rng.Next(1, 4);
        for (int i = 0; i < count; i++)
        {
            bool slab = collapse && (i == 0 || rng.Next(4) == 0);
            int variant = slab ? rng.Next(kinds.Stones, kinds.All) : rng.Next(kinds.Stones);
            float scale = i == 0 ? 0.78f + rng.NextSingle() * 0.4f : 0.32f + rng.NextSingle() * 0.44f;
            var (dirX, dirZ) = FromAngle(rng.NextSingle() * MathF.Tau);
            float spread = i == 0 ? 0 : 0.09f + rng.NextSingle() * 0.15f;
            Add(into, kinds, variant, slab, x, y, anchorX + dirX * spread, anchorZ + dirZ * spread, scale, scale, scale, rng);
        }
    }

    /// <summary>
    /// A corridor Tile's debris, added to <paramref name="into"/>: bare one time in ten, else three to eight stones
    /// (or a rockfall of nine to sixteen) along one rock bank.
    /// </summary>
    public static void InCorridor(ReadOnlySpan<byte> terrain, int x, int y, DebrisKinds kinds, List<DebrisPiece> into)
    {
        var rng = Seeded(TileHash(x, y));
        if (rng.Next(10) == 0)
            return;

        // A straight can have rock on both sides. Pick a bank instead of averaging them.
        var bank = Sides[rng.Next(Sides.Length)];
        int banks = 0;
        foreach (var side in Sides)
        {
            var neighbour = MapConstants.TerrainAt(terrain, x + side.X, y + side.Y);
            if (neighbour is TerrainKind.Stone or TerrainKind.None or TerrainKind.Wall && rng.Next(++banks) == 0)
                bank = side;
        }

        float normalX = bank.X, normalZ = bank.Y;
        float alongX = normalZ, alongZ = -normalX;
        bool rockfall = rng.Next(4) == 0;
        int count = rockfall ? rng.Next(9, 17) : rng.Next(3, 9);
        float centre = rng.NextSingle() * 0.5f - 0.25f;
        for (int i = 0; i < count; i++)
        {
            bool large = rockfall && i < 2;
            bool slab = large || rng.Next(5) == 0;
            int variant = slab ? rng.Next(kinds.Stones, kinds.All) : rng.Next(kinds.Stones);
            float length = large ? 0.8f + rng.NextSingle() * 0.4f : 0.25f + rng.NextSingle() * 0.53f;
            // Gravel, narrow splinters and flat flakes have different silhouettes in torchlight.
            float scaleY = length * (0.45f + rng.NextSingle() * 0.8f);
            float scaleZ = length * (0.38f + rng.NextSingle() * 0.68f);
            float across = 0.13f + rng.NextSingle() * 0.31f;
            if (!rockfall && rng.Next(3) == 0)
                across = -across;
            float drift = rockfall ? centre + (rng.NextSingle() - 0.5f) * 0.50f : rng.NextSingle() - 0.5f;
            Add(into, kinds, variant, slab, x, y, normalX * across + alongX * drift, normalZ * across + alongZ * drift,
                length, scaleY, scaleZ, rng);
        }
    }

    private static System.Random Seeded(long hash) => new(unchecked((int)(hash ^ (hash >> 32))));

    private static (float X, float Z) FromAngle(float angle) => (MathF.Cos(angle), MathF.Sin(angle));

    private static void Add(List<DebrisPiece> into, DebrisKinds kinds, int variant, bool slab, int x, int y,
        float offsetX, float offsetZ, float scaleX, float scaleY, float scaleZ, System.Random rng)
    {
        float reach = slab ? kinds.SlabReach : kinds.StoneReach;
        float limit = 0.49f - reach * Math.Max(scaleX, scaleZ);
        offsetX = Clamp(offsetX, -limit, limit);
        offsetZ = Clamp(offsetZ, -limit, limit);
        float yaw = rng.NextSingle() * MathF.Tau;
        into.Add(new DebrisPiece(variant, x + offsetX, y + offsetZ, scaleX, scaleY, scaleZ, yaw));
    }

    // Not Math.Clamp: that throws when limit is negative.
    private static float Clamp(float v, float min, float max) => v < min ? min : v > max ? max : v;
}
