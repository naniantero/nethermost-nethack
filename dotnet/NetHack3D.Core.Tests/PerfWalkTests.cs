using NetHack3D.Core.Bench;
using Xunit;

namespace NetHack3D.Core.Tests;

public class PerfWalkTests
{
    private static readonly TilePos Hero = new(10, 5);

    [Fact]
    public void NothingInTheWayNoKey() => Assert.Null(PerfWalk.BlockerKey(Fixtures.Map(hero: Hero)));

    [Fact]
    public void MonsterNextToTheHeroIsAttacked()
    {
        var s = Fixtures.Map(hero: Hero);
        s.Monsters[(Hero + new TilePos(1, 1)).Index] = 7;
        Assert.Equal('n', PerfWalk.BlockerKey(s));
    }

    [Fact]
    public void MonsterBeforeDoor()
    {
        var s = Fixtures.Map(hero: Hero);
        s.Terrain[(Hero + new TilePos(0, -1)).Index] = (byte)TerrainKind.DoorClosed;
        s.Monsters[(Hero + new TilePos(-1, 0)).Index] = 3;
        Assert.Equal('h', PerfWalk.BlockerKey(s));
    }

    [Fact]
    public void ClosedDoorStraightAheadIsOpened()
    {
        var s = Fixtures.Map(hero: Hero);
        s.Terrain[(Hero + new TilePos(0, 1)).Index] = (byte)TerrainKind.DoorClosed;
        Assert.Equal('j', PerfWalk.BlockerKey(s));
    }

    [Fact]
    public void DiagonalDoorIsLeft()
    {
        var s = Fixtures.Map(hero: Hero);
        s.Terrain[(Hero + new TilePos(1, -1)).Index] = (byte)TerrainKind.DoorClosed;
        Assert.Null(PerfWalk.BlockerKey(s));
    }

    [Fact]
    public void HeroOnTheEdgeLooksOnlyInBounds()
    {
        var s = Fixtures.Map(hero: new TilePos(0, 0));
        Assert.Null(PerfWalk.BlockerKey(s));
    }
}
