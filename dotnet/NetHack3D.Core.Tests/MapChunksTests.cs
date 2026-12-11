using NetHack3D.Core;
using Xunit;

namespace NetHack3D.Core.Tests;

public class MapChunksTests
{
    [Fact]
    public void Of_CornerTilesLandInFirstAndLastChunk()
    {
        Assert.Equal(0, MapChunks.Of(0, 0));
        Assert.Equal(MapChunks.Count - 1, MapChunks.Of(MapConstants.Cols - 1, MapConstants.Rows - 1));
    }

    [Fact]
    public void Of_TilesOfOneChunkShareIt_NeighbourChunksDiffer()
    {
        Assert.Equal(MapChunks.Of(0, 0), MapChunks.Of(MapChunks.Width - 1, MapChunks.Height - 1));
        Assert.NotEqual(MapChunks.Of(MapChunks.Width - 1, 0), MapChunks.Of(MapChunks.Width, 0));
        Assert.NotEqual(MapChunks.Of(0, MapChunks.Height - 1), MapChunks.Of(0, MapChunks.Height));
    }

    [Fact]
    public void Of_EveryTileInRange()
    {
        for (int y = 0; y < MapConstants.Rows; y++)
            for (int x = 0; x < MapConstants.Cols; x++)
                Assert.InRange(MapChunks.Of(x, y), 0, MapChunks.Count - 1);
    }

    [Fact]
    public void Of_OffMapTilesClampToTheEdgeChunk()
    {
        Assert.Equal(MapChunks.Of(0, 0), MapChunks.Of(-1, -3));
        Assert.Equal(MapChunks.Count - 1, MapChunks.Of(MapConstants.Cols + 2, MapConstants.Rows + 2));
    }
}
