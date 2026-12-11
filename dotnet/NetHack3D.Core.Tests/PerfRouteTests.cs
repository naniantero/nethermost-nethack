using NetHack3D.Core.Bench;
using Xunit;

namespace NetHack3D.Core.Tests;

public class PerfRouteTests
{
    private static byte[] Blank() => Enumerable.Repeat((byte)TerrainKind.Stone, MapConstants.Cols * MapConstants.Rows).ToArray();

    private static void Fill(byte[] t, int x0, int y0, int x1, int y1, TerrainKind k)
    {
        for (int y = y0; y <= y1; y++)
            for (int x = x0; x <= x1; x++) t[new TilePos(x, y).Index] = (byte)k;
    }

    private static void Set(byte[] t, TilePos p, TerrainKind k) => t[p.Index] = (byte)k;

    private static readonly TilePos Far = new(70, 18);

    [Fact]
    public void TwoRoomsWithStairsGiveDownUpThenCentres()
    {
        var t = Blank();
        Fill(t, 2, 2, 6, 6, TerrainKind.Floor);
        Fill(t, 7, 4, 19, 4, TerrainKind.Corridor);
        Fill(t, 20, 2, 24, 6, TerrainKind.Floor);
        var down = new TilePos(2, 2);
        var up = new TilePos(24, 6);
        Set(t, down, TerrainKind.StairsDown);
        Set(t, up, TerrainKind.StairsUp);
        Assert.Equal(new[] { down, up, new TilePos(4, 4), new TilePos(22, 4) }, PerfRoute.Targets(t, Far));
    }

    [Fact]
    public void ThreeTileNookIsNotARoom()
    {
        var t = Blank();
        Fill(t, 2, 2, 4, 2, TerrainKind.Floor);
        Assert.Empty(PerfRoute.Targets(t, Far));
    }

    [Fact]
    public void NoStairsGivesRoomCentresOnly()
    {
        var t = Blank();
        Fill(t, 2, 2, 6, 6, TerrainKind.Floor);
        Fill(t, 20, 2, 24, 6, TerrainKind.Floor);
        Assert.Equal(new[] { new TilePos(4, 4), new TilePos(22, 4) }, PerfRoute.Targets(t, Far));
    }

    [Fact]
    public void LShapedRoomCentreIsAFloorTile()
    {
        var t = Blank();
        Fill(t, 2, 2, 3, 10, TerrainKind.Floor);
        Fill(t, 4, 9, 10, 10, TerrainKind.Floor);
        var targets = PerfRoute.Targets(t, Far);
        var c = Assert.Single(targets);
        Assert.Equal((byte)TerrainKind.Floor, t[c.Index]);
    }

    [Fact]
    public void HeroTileAndDuplicatesAreRemoved()
    {
        var t = Blank();
        Fill(t, 2, 2, 6, 6, TerrainKind.Floor);
        Set(t, new TilePos(2, 2), TerrainKind.StairsDown);
        // hero on the down stairs: dropped
        Assert.Equal(new[] { new TilePos(4, 4) }, PerfRoute.Targets(t, new TilePos(2, 2)));
    }

    [Fact]
    public void ExtraStairsFollowTheFirstPair()
    {
        var t = Blank();
        Set(t, new TilePos(30, 10), TerrainKind.StairsDown);
        Set(t, new TilePos(10, 10), TerrainKind.StairsDown);
        Set(t, new TilePos(40, 10), TerrainKind.StairsUp);
        Set(t, new TilePos(5, 12), TerrainKind.StairsUp);
        Assert.Equal(
            new[] { new TilePos(10, 10), new TilePos(40, 10), new TilePos(30, 10), new TilePos(5, 12) },
            PerfRoute.Targets(t, Far));
    }
}
