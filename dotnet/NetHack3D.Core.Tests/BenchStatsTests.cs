using NetHack3D.Core.Bench;
using Xunit;

namespace NetHack3D.Core.Tests;

public class BenchStatsTests
{
    [Fact]
    public void Of_OddCount() => Assert.Equal((5, 3), BenchStats.Of([5, 1, 3]));

    [Fact]
    public void Of_EvenCountTakesLowerMiddle() => Assert.Equal((4, 2), BenchStats.Of([4, 1, 3, 2]));

    [Fact]
    public void Of_Empty() => Assert.Equal((0, 0), BenchStats.Of([]));

    [Fact]
    public void TerrainHash_StableAndSensitive()
    {
        var h = TerrainHash.Of([1, 2, 3]);
        Assert.Equal(16, h.Length);
        Assert.Equal(h, TerrainHash.Of([1, 2, 3]));
        Assert.NotEqual(h, TerrainHash.Of([1, 2, 4]));
        Assert.Equal(h.ToLowerInvariant(), h);
    }

    [Fact]
    public void TerrainHash_EmptyIsFnvOffset() => Assert.Equal("cbf29ce484222325", TerrainHash.Of([]));
}
