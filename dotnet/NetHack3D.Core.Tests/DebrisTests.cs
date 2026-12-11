using NetHack3D.Core;
using Xunit;

namespace NetHack3D.Core.Tests;

public class DebrisTests
{
    private const int C = MapConstants.Cols;
    // EnvMesh's reaches; any positive values do.
    private static readonly DebrisKinds Kinds = new(Stones: 3, All: 5, StoneReach: 0.105f, SlabReach: 0.19f);

    private static List<DebrisPiece> Floor(byte[] t, int x, int y)
    {
        var into = new List<DebrisPiece>();
        Debris.OnFloor(t, x, y, Kinds, into);
        return into;
    }

    private static List<DebrisPiece> Corridor(byte[] t, int x, int y)
    {
        var into = new List<DebrisPiece>();
        Debris.InCorridor(t, x, y, Kinds, into);
        return into;
    }

    /// <summary>A floor map with the debris of (x, y), a wall west of it.</summary>
    private static List<DebrisPiece> FloorByWall(int x, int y)
    {
        var t = Fixtures.Map(TerrainKind.Floor).Terrain;
        t[y * C + x - 1] = (byte)TerrainKind.Wall;
        return Floor(t, x, y);
    }

    private static IEnumerable<(int X, int Y)> Inner()
    {
        for (int y = 1; y < MapConstants.Rows - 1; y++)
            for (int x = 1; x < C - 1; x++)
                yield return (x, y);
    }

    [Fact]
    public void A_Tile_gets_the_same_debris_every_time()
    {
        var t = Fixtures.Map(TerrainKind.Corridor).Terrain;
        Assert.Equal(Corridor(t, 12, 7), Corridor(t, 12, 7));
        Assert.NotEqual(Corridor(t, 12, 7), Corridor(t, 13, 7));
    }

    [Fact]
    public void Open_floor_has_debris_on_one_Tile_in_seventeen_floor_by_a_wall_on_one_in_four()
    {
        var open = Fixtures.Map(TerrainKind.Floor).Terrain;
        var walled = Fixtures.Map(TerrainKind.Wall).Terrain;
        foreach (var (x, y) in Inner())
        {
            long share = (Debris.TileHash(x, y) >> 6) % 100;
            Assert.Equal(share < 6, Floor(open, x, y).Count > 0);
            Assert.Equal(share < 25, FloorByWall(x, y).Count > 0);
            walled[y * C + x] = (byte)TerrainKind.Floor; // walls on opposite sides cancel: open floor
            Assert.Equal(share < 6, Floor(walled, x, y).Count > 0);
            walled[y * C + x] = (byte)TerrainKind.Wall;
        }
    }

    [Fact]
    public void Floor_debris_lies_against_the_wall_beside_it()
    {
        int seen = 0;
        foreach (var (x, y) in Inner())
        {
            var pieces = FloorByWall(x, y);
            if (pieces.Count == 0)
                continue;
            seen++;
            Assert.True(pieces[0].X < x - 0.17f, $"{x},{y}: {pieces[0].X}"); // the first, biggest stone: at the wall
            Assert.Equal(y, pieces[0].Z, 4);
        }
        Assert.True(seen > 100);
    }

    [Fact]
    public void Floor_has_one_to_three_stones_or_a_collapse_of_three_to_seven_with_slabs()
    {
        bool collapse = false, plain = false;
        foreach (var (x, y) in Inner())
        {
            var pieces = FloorByWall(x, y);
            if (pieces.Count == 0)
                continue;
            bool slabs = pieces.Exists(p => p.Variant >= Kinds.Stones);
            Assert.InRange(pieces.Count, 1, 7);
            if (slabs)
            {
                collapse = true;
                Assert.True(pieces[0].Variant >= Kinds.Stones); // a collapse starts with a slab
                Assert.InRange(pieces.Count, 3, 7);
            }
            else
            {
                Assert.InRange(pieces.Count, 1, 3);
                plain = true;
            }
        }
        Assert.True(collapse && plain);
    }

    [Fact]
    public void A_corridor_Tile_is_bare_one_time_in_ten_else_has_three_to_sixteen_pieces()
    {
        var t = Fixtures.Map(TerrainKind.Stone).Terrain;
        int bare = 0, tiles = 0;
        foreach (var (x, y) in Inner())
        {
            t[y * C + x] = (byte)TerrainKind.Corridor;
            var pieces = Corridor(t, x, y);
            t[y * C + x] = (byte)TerrainKind.Stone;
            tiles++;
            if (pieces.Count == 0)
                bare++;
            else
                Assert.InRange(pieces.Count, 3, 16);
        }
        Assert.InRange(bare, tiles / 20, tiles / 5);
    }

    [Theory]
    [InlineData(TerrainKind.Stone)]
    [InlineData(TerrainKind.Wall)]
    [InlineData(TerrainKind.None)]
    public void Corridor_debris_lies_along_its_one_rock_bank_mostly_against_it(TerrainKind rock)
    {
        // Floor round each corridor Tile, rock only to its north.
        var t = Fixtures.Map(TerrainKind.Floor).Terrain;
        int against = 0, across = 0;
        foreach (var (x, y) in Inner())
        {
            t[y * C + x] = (byte)TerrainKind.Corridor;
            t[(y - 1) * C + x] = (byte)rock;
            var pieces = Corridor(t, x, y);
            t[y * C + x] = (byte)TerrainKind.Floor;
            t[(y - 1) * C + x] = (byte)TerrainKind.Floor;
            foreach (var p in pieces)
            {
                Assert.True(MathF.Abs(p.Z - y) >= 0.13f - 1e-5f, $"{x},{y}: {p.Z}"); // off the centre line, never along it
                if (p.Z < y)
                    against++;
                else
                    across++;
            }
        }
        Assert.True(across > 0 && against > 2 * across, $"{against} against, {across} across");
    }

    [Fact]
    public void Every_piece_stays_inside_its_Tile()
    {
        var corridor = Fixtures.Map(TerrainKind.Stone).Terrain;
        foreach (var (x, y) in Inner())
        {
            corridor[y * C + x] = (byte)TerrainKind.Corridor;
            var pieces = FloorByWall(x, y);
            pieces.AddRange(Corridor(corridor, x, y));
            corridor[y * C + x] = (byte)TerrainKind.Stone;
            foreach (var p in pieces)
            {
                float reach = p.Variant >= Kinds.Stones ? Kinds.SlabReach : Kinds.StoneReach;
                float limit = 0.49f - reach * MathF.Max(p.ScaleX, p.ScaleZ) + 1e-5f;
                Assert.InRange(p.X - x, -limit, limit);
                Assert.InRange(p.Z - y, -limit, limit);
                Assert.InRange(p.Variant, 0, Kinds.All - 1);
            }
        }
    }
}
