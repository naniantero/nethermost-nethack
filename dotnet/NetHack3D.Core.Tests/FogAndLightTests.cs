using NetHack3D.Core;
using Xunit;

namespace NetHack3D.Core.Tests;

public class FogAndLightTests
{
    private const int C = MapConstants.Cols;
    private const int R = MapConstants.Rows;
    /// <summary>A tile's first byte in a fog image: one RGBA8 pixel per tile.</summary>
    private static int Px(int x, int y) => new TilePos(x, y).Index * 4;

    private const byte LitSeen = (byte)(TileFlags.Lit | TileFlags.Seen);

    private static (byte[] Terrain, byte[] Flags) Level(TerrainKind tFill, byte fFill)
    {
        var s = Fixtures.Map(tFill, flags: fFill);
        return (s.Terrain, s.Flags);
    }

    private static (byte[] Terrain, byte[] Flags) FogRoom(byte extra = 0)
    {
        var (t, f) = Level(TerrainKind.Floor, (byte)((byte)TileFlags.Seen | extra));
        for (int y = 5; y < 15; y++)
            for (int x = 10; x < 30; x++)
                f[new TilePos(x, y).Index] |= (byte)TileFlags.CanSee;
        return (t, f);
    }

    private static void CarveRoom(byte[] t, byte[] f, int x0, int y0, int x1, int y1, byte flags = LitSeen)
    {
        for (int y = y0; y <= y1; y++)
        {
            for (int x = x0; x <= x1; x++)
            {
                bool border = x == x0 || x == x1 || y == y0 || y == y1;
                t[new TilePos(x, y).Index] = (byte)(border ? TerrainKind.Wall : TerrainKind.Floor);
                f[new TilePos(x, y).Index] = flags;
            }
        }
    }

    [Fact]
    public void FogMask_BaseAndCorridorAndVisibility()
    {
        var (t, f) = FogRoom();
        var data = FogMaskLogic.BuildBaseRgba8(t, f);
        Assert.Equal(C * R * 4, data.Length);

        int deepIn = Px(20, 10);
        Assert.True(data[deepIn] >= 253);
        Assert.Equal(0, data[deepIn + 2]);
        Assert.Equal(255, data[deepIn + 3]);

        int deepOut = Px(50, 10);
        Assert.True(data[deepOut] <= 2);

        // Lit needs seen
        var (lt, lf) = FogRoom((byte)TileFlags.Lit);
        var litData = FogMaskLogic.BuildBaseRgba8(lt, lf);
        var (ut, uf) = Level(TerrainKind.Floor, (byte)TileFlags.Lit);
        var unseenData = FogMaskLogic.BuildBaseRgba8(ut, uf);
        Assert.True(litData[deepIn + 1] >= 253);
        Assert.True(unseenData[deepIn + 1] <= 2);

        // One-wide corridor stays bright via dilation
        var (ct, cf) = Level(TerrainKind.Stone, 0);
        for (int x = 5; x < 41; x++)
        {
            ct[new TilePos(x, 10).Index] = (byte)TerrainKind.Corridor;
            cf[new TilePos(x, 10).Index] = (byte)(TileFlags.Seen | TileFlags.CanSee);
        }
        var corData = FogMaskLogic.BuildBaseRgba8(ct, cf);
        Assert.True(corData[Px(20, 10)] >= 230);

        // Visibility mask
        var (vt, vf) = Level(TerrainKind.Stone, 0);
        for (int y = 5; y < 10; y++)
        {
            for (int x = 10; x < 16; x++)
            {
                bool edge = y == 5 || y == 9 || x == 10 || x == 15;
                vt[new TilePos(x, y).Index] = (byte)(edge ? TerrainKind.Wall : TerrainKind.Floor);
                vf[new TilePos(x, y).Index] = (byte)(TileFlags.Seen | TileFlags.CanSee);
            }
        }
        vt[new TilePos(12, 9).Index] = (byte)TerrainKind.DoorClosed; // along X
        vt[new TilePos(10, 7).Index] = (byte)TerrainKind.DoorClosed; // along Z
        vt[new TilePos(15, 7).Index] = (byte)TerrainKind.DoorOpen;
        vt[new TilePos(2, 2).Index] = (byte)TerrainKind.None;
        vt[new TilePos(3, 2).Index] = (byte)TerrainKind.None;
        vf[new TilePos(3, 2).Index] = (byte)TileFlags.CanSee;
        vf[new TilePos(2, 1).Index] = (byte)TileFlags.Seen;

        var vis = FogMaskLogic.BuildVisibilityRgba8(vt, vf);
        Assert.Equal(255, vis[Px(12, 7)]);     // floor open
        Assert.Equal(0, vis[Px(12, 5)]);       // wall closed
        Assert.Equal(255, vis[Px(1, 1) + 2]);  // unseen stone unexplored
        Assert.Equal(0, vis[Px(2, 1) + 2]);    // seen stone not unexplored
        Assert.Equal(255, vis[Px(15, 7)]);     // open door open
        Assert.Equal(128, vis[Px(12, 9) + 1]); // closed door along X
        Assert.Equal(255, vis[Px(10, 7) + 1]); // closed door along Z
        Assert.Equal(0, vis[Px(2, 2)]);        // unseen T_NONE closed
        Assert.Equal(255, vis[Px(2, 2) + 2]);  // unseen T_NONE unexplored
        Assert.Equal(255, vis[Px(3, 2)]);      // seen T_NONE open
    }

    [Fact]
    public void LightLayout_TorchesAndFlicker()
    {
        var (t, f) = Level(TerrainKind.Stone, 0);
        CarveRoom(t, f, 10, 5, 30, 12);
        var torches = LightLayout.Torches(t, f);
        Assert.NotEmpty(torches);
        Assert.All(torches, tr =>
        {
            Assert.Equal((byte)TerrainKind.Wall, t[tr.Tile.Index]);
            Assert.False(MapConstants.IsFrontWall(t, tr.Tile.X, tr.Tile.Y));
            Assert.True(LightLayout.LitGround(t, f, (tr.Tile + tr.Facing).Index));
            Assert.NotEqual(12, tr.Tile.Y);
        });

        int north = torches.Count(tr => tr.Tile.Y == 5);
        Assert.InRange(north, 3, 5);

        // No torch beside door
        t[new TilePos(20, 5).Index] = (byte)TerrainKind.DoorClosed;
        Assert.DoesNotContain(LightLayout.Torches(t, f), tr => tr.Tile.Y == 5 && Math.Abs(tr.Tile.X - 20) <= 1);

        // Stable subset when partially seen
        var (t2, f2) = Level(TerrainKind.Stone, 0);
        CarveRoom(t2, f2, 10, 5, 30, 12);
        var full = LightLayout.Torches(t2, f2);
        for (int x = 21; x <= 30; x++)
            f2[new TilePos(x, 5).Index] = (byte)TileFlags.Lit;
        var part = LightLayout.Torches(t2, f2);
        Assert.NotEmpty(part);
        Assert.All(part, tr => Assert.Contains(tr, full));

        // Dark room gets none
        var (t3, f3) = Level(TerrainKind.Stone, 0);
        CarveRoom(t3, f3, 10, 5, 30, 12, (byte)TileFlags.Seen);
        Assert.Empty(LightLayout.Torches(t3, f3));

        // Flicker range
        bool differ = false;
        for (int k = 0; k < 200; k++)
        {
            float at = k * 0.1f;
            float p0 = LightLayout.Flicker(at, 0f);
            float p1 = LightLayout.Flicker(at, 1.7f);
            Assert.InRange(p0, 1f - LightLayout.FlickerAmplitude - 0.0001f, 1f + LightLayout.FlickerAmplitude + 0.0001f);
            Assert.InRange(p1, 1f - LightLayout.FlickerAmplitude - 0.0001f, 1f + LightLayout.FlickerAmplitude + 0.0001f);
            if (MathF.Abs(p0 - p1) > 0.01f) differ = true;
        }
        Assert.True(differ);
    }

    [Fact]
    public void A_torch_is_seen_along_open_ground_and_from_its_own_tile()
    {
        var known = Level(TerrainKind.Floor, 0).Terrain;
        Assert.True(LightLayout.HasSight(known, 10f, 5f, 15f, 5f));
        Assert.True(LightLayout.HasSight(known, 10f, 5f, 14f, 8f));
        Assert.True(LightLayout.HasSight(known, 10.2f, 5.1f, 10.4f, 4.9f));
    }

    [Theory]
    [InlineData(TerrainKind.Wall, false)]
    [InlineData(TerrainKind.Stone, false)]
    [InlineData(TerrainKind.None, false)] // never seen: dark
    [InlineData(TerrainKind.DoorClosed, false)]
    [InlineData(TerrainKind.Tree, false)]
    [InlineData(TerrainKind.DoorOpen, true)]
    [InlineData(TerrainKind.Water, true)]
    public void Walls_stone_the_unknown_closed_doors_and_trees_block_a_torch(TerrainKind between, bool seen)
    {
        var known = Level(TerrainKind.Floor, 0).Terrain;
        known[new TilePos(12, 5).Index] = (byte)between;
        Assert.Equal(seen, LightLayout.HasSight(known, 10f, 5f, 15f, 5f));
    }

    [Fact]
    public void A_ray_through_a_corner_is_blocked_by_either_tile_beside_it()
    {
        var known = Level(TerrainKind.Floor, 0).Terrain;
        Assert.True(LightLayout.HasSight(known, 10f, 5f, 12f, 7f));
        known[new TilePos(11, 5).Index] = (byte)TerrainKind.Wall; // east of the first corner
        Assert.False(LightLayout.HasSight(known, 10f, 5f, 12f, 7f));
        known[new TilePos(11, 5).Index] = (byte)TerrainKind.Floor;
        known[new TilePos(10, 6).Index] = (byte)TerrainKind.Wall; // south of it
        Assert.False(LightLayout.HasSight(known, 10f, 5f, 12f, 7f));
    }

    [Fact]
    public void The_torchs_own_wall_blocks_unless_the_ray_ends_short_of_it()
    {
        var known = Level(TerrainKind.Floor, 0).Terrain;
        known[new TilePos(15, 5).Index] = (byte)TerrainKind.Wall;
        Assert.False(LightLayout.HasSight(known, 10f, 5f, 15f, 5f)); // the end Tile is checked
        Assert.True(LightLayout.HasSight(known, 10f, 5f, 14.4f, 5f)); // a flame 0.6 out from the wall rounds to the Tile before
        Assert.False(LightLayout.HasSight(known, 10f, 5f, 14.5f, 5f)); // half way rounds up, onto the wall
    }
}
