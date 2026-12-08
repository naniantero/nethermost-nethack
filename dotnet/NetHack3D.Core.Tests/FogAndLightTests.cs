using NetHack3D.Core;
using Xunit;

namespace NetHack3D.Core.Tests;

public class FogAndLightTests
{
    private const int C = MapConstants.Cols;
    private const int R = MapConstants.Rows;
    private const byte LitSeen = (byte)(TileFlags.Lit | TileFlags.Seen);

    private static (byte[] Terrain, byte[] Flags) Level(TerrainKind tFill, byte fFill)
    {
        var t = new byte[C * R];
        Array.Fill(t, (byte)tFill);
        var f = new byte[C * R];
        Array.Fill(f, fFill);
        return (t, f);
    }

    private static (byte[] Terrain, byte[] Flags) FogRoom(byte extra = 0)
    {
        var (t, f) = Level(TerrainKind.Floor, (byte)((byte)TileFlags.Seen | extra));
        for (int y = 5; y < 15; y++)
            for (int x = 10; x < 30; x++)
                f[y * C + x] |= (byte)TileFlags.CanSee;
        return (t, f);
    }

    private static void CarveRoom(byte[] t, byte[] f, int x0, int y0, int x1, int y1, byte flags = LitSeen)
    {
        for (int y = y0; y <= y1; y++)
        {
            for (int x = x0; x <= x1; x++)
            {
                bool border = x == x0 || x == x1 || y == y0 || y == y1;
                t[y * C + x] = (byte)(border ? TerrainKind.Wall : TerrainKind.Floor);
                f[y * C + x] = flags;
            }
        }
    }

    [Fact]
    public void FogMask_BaseAndCorridorAndVisibility()
    {
        var (t, f) = FogRoom();
        var data = FogMaskLogic.BuildBaseRgba8(t, f);
        Assert.Equal(C * R * 4, data.Length);

        int deepIn = (10 * C + 20) * 4;
        Assert.True(data[deepIn] >= 253);
        Assert.Equal(0, data[deepIn + 2]);
        Assert.Equal(255, data[deepIn + 3]);

        int deepOut = (10 * C + 50) * 4;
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
            ct[10 * C + x] = (byte)TerrainKind.Corridor;
            cf[10 * C + x] = (byte)(TileFlags.Seen | TileFlags.CanSee);
        }
        var corData = FogMaskLogic.BuildBaseRgba8(ct, cf);
        Assert.True(corData[(10 * C + 20) * 4] >= 230);

        // Visibility mask
        var (vt, vf) = Level(TerrainKind.Stone, 0);
        for (int y = 5; y < 10; y++)
        {
            for (int x = 10; x < 16; x++)
            {
                bool edge = y == 5 || y == 9 || x == 10 || x == 15;
                vt[y * C + x] = (byte)(edge ? TerrainKind.Wall : TerrainKind.Floor);
                vf[y * C + x] = (byte)(TileFlags.Seen | TileFlags.CanSee);
            }
        }
        vt[9 * C + 12] = (byte)TerrainKind.DoorClosed; // along X
        vt[7 * C + 10] = (byte)TerrainKind.DoorClosed; // along Z
        vt[7 * C + 15] = (byte)TerrainKind.DoorOpen;
        vt[2 * C + 2] = (byte)TerrainKind.None;
        vt[2 * C + 3] = (byte)TerrainKind.None;
        vf[2 * C + 3] = (byte)TileFlags.CanSee;
        vf[1 * C + 2] = (byte)TileFlags.Seen;

        var vis = FogMaskLogic.BuildVisibilityRgba8(vt, vf);
        Assert.Equal(255, vis[(7 * C + 12) * 4]);     // floor open
        Assert.Equal(0, vis[(5 * C + 12) * 4]);       // wall closed
        Assert.Equal(255, vis[(1 * C + 1) * 4 + 2]);  // unseen stone unexplored
        Assert.Equal(0, vis[(1 * C + 2) * 4 + 2]);    // seen stone not unexplored
        Assert.Equal(255, vis[(7 * C + 15) * 4]);     // open door open
        Assert.Equal(128, vis[(9 * C + 12) * 4 + 1]); // closed door along X
        Assert.Equal(255, vis[(7 * C + 10) * 4 + 1]); // closed door along Z
        Assert.Equal(0, vis[(2 * C + 2) * 4]);        // unseen T_NONE closed
        Assert.Equal(255, vis[(2 * C + 2) * 4 + 2]);  // unseen T_NONE unexplored
        Assert.Equal(255, vis[(2 * C + 3) * 4]);      // seen T_NONE open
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
        t[5 * C + 20] = (byte)TerrainKind.DoorClosed;
        Assert.DoesNotContain(LightLayout.Torches(t, f), tr => tr.Tile.Y == 5 && Math.Abs(tr.Tile.X - 20) <= 1);

        // Stable subset when partially seen
        var (t2, f2) = Level(TerrainKind.Stone, 0);
        CarveRoom(t2, f2, 10, 5, 30, 12);
        var full = LightLayout.Torches(t2, f2);
        for (int x = 21; x <= 30; x++)
            f2[5 * C + x] = (byte)TileFlags.Lit;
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
}
