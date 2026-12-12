using NetHack3D.Core;
using Xunit;

namespace NetHack3D.Core.Tests;

public class MapFrameTests
{
    private const float Cap = 40f;

    /// <summary>A Level of rock with floor over the rectangle from (x0, y0) to (x1, y1), the Hero at its top-left.</summary>
    private static MinimapModel Explored(int x0, int y0, int x1, int y1)
    {
        var s = Fixtures.Map(TerrainKind.Stone, new TilePos(x0, y0));
        for (int y = y0; y <= y1; y++)
        for (int x = x0; x <= x1; x++)
            s.Terrain[new TilePos(x, y).Index] = (byte)TerrainKind.Floor;
        return MinimapModel.Build(s);
    }

    [Fact]
    public void AWhollyExploredLevel_ShowsItAll_AsLargeAsFits()
    {
        var f = MapFrame.Fit(Explored(0, 0, 79, 20), 1600f, 600f, Cap);
        Assert.Equal((0, 0, 80, 21), (f.X, f.Y, f.Cols, f.Rows));
        Assert.Equal(20f, f.Cell); // 1600 / 80, under 600 / 21
    }

    [Fact]
    public void ASmallPatchInACorner_IsFramedLarge_AndTheFrameStaysOnTheLevel()
    {
        var f = MapFrame.Fit(Explored(70, 15, 75, 19), 1200f, 600f, Cap);
        Assert.Equal(Cap, f.Cell);
        Assert.Equal((30, 15), (f.Cols, f.Rows)); // 1200 / 40, 600 / 40: the room filled
        Assert.Equal((50, 6), (f.X, f.Y)); // pushed back from the Level's right and bottom edges
        for (int y = 15; y <= 19; y++)
        for (int x = 70; x <= 75; x++)
            Assert.True(f.Contains(new TilePos(x, y)));
    }

    [Fact]
    public void AMidSizedArea_KeepsAMarginRoundIt()
    {
        var f = MapFrame.Fit(Explored(20, 5, 59, 14), 1200f, 600f, Cap); // 40 × 10, with the margin 44 × 14
        Assert.Equal(1200f / 44, f.Cell);
        Assert.True(f.X <= 18 && f.X + f.Cols >= 62 && f.Y <= 3 && f.Y + f.Rows >= 17, $"{f}");
    }

    [Fact]
    public void TheWholeLevel_AsLargeAsFits()
    {
        var f = MapFrame.Whole(1600f, 600f);
        Assert.Equal((0, 0, 80, 21, 20f), (f.X, f.Y, f.Cols, f.Rows, f.Cell));
    }

    [Fact]
    public void APointAndATile_RoundTrip_AndOffTheFrameIsNoTile()
    {
        var f = MapFrame.Fit(Explored(70, 15, 75, 19), 1200f, 600f, Cap);
        var t = new TilePos(72, 17);
        var (px, py) = f.CentreOf(t);
        Assert.Equal(t, f.TileAt(px, py));
        Assert.Null(f.TileAt(-1f, 10f));
        Assert.Null(f.TileAt(f.Cols * f.Cell + 1, 10f));
        Assert.Equal(new TilePos(f.X, f.Y + f.Rows - 1), f.Clamp(new TilePos(0, 20)));
    }
}
