using Xunit;

namespace NetHack3D.Core.Tests;

public class MapJumpsTests
{
    private static readonly TilePos Hero = new(10, 10);

    private static Snapshot Level()
    {
        var s = Fixtures.Map(TerrainKind.Floor, Hero, flags: (byte)(TileFlags.Seen | TileFlags.CanSee));
        s.Terrain[new TilePos(30, 10).Index] = (byte)TerrainKind.StairsDown;
        s.Terrain[new TilePos(12, 10).Index] = (byte)TerrainKind.DoorClosed;
        s.Terrain[new TilePos(20, 5).Index] = (byte)TerrainKind.Feature;
        int mon = new TilePos(15, 10).Index;
        s.Monsters[mon] = 100;
        s.GClass[mon] = (byte)GlyphClass.Monster;
        return s;
    }

    [Fact]
    public void Points_AreStairsDoorsFeaturesAndCreatures_NearestFirst()
    {
        // Issue 81: the pad's triggers jump the Map cursor as the keys' getpos < > _ m d do.
        Assert.Equal(new[] { new TilePos(12, 10), new TilePos(15, 10), new TilePos(20, 5), new TilePos(30, 10) },
            MapJumps.Points(Level()));
    }

    [Fact]
    public void Points_LeaveOutACreatureOutOfSight_AndTheHero()
    {
        // The jumps land on what the Map view draws (MinimapModel): a creature only in sight.
        var s = Level();
        s.Flags[new TilePos(15, 10).Index] = (byte)TileFlags.Seen;
        s.GClass[Hero.Index] = (byte)GlyphClass.Monster;
        Assert.DoesNotContain(new TilePos(15, 10), MapJumps.Points(s));
        Assert.DoesNotContain(Hero, MapJumps.Points(s));
    }

    [Fact]
    public void Points_LeaveOutBouldersAndTraps()
    {
        // Issue 90 marks them on the Map; a Sokoban level's dozens would bury the stairs, doors and creatures.
        var s = Level();
        int boulder = new TilePos(11, 10).Index, trap = new TilePos(11, 11).Index;
        s.GClass[boulder] = (byte)GlyphClass.Object;
        s.Chars[boulder] = MapConstants.BoulderChar;
        s.Terrain[trap] = (byte)TerrainKind.Pit;
        Assert.Equal(new[] { new TilePos(12, 10), new TilePos(15, 10), new TilePos(20, 5), new TilePos(30, 10) },
            MapJumps.Points(s));
    }

    [Fact]
    public void Next_StepsOnFromTheCursor_AndWrapsRound()
    {
        var points = MapJumps.Points(Level());
        Assert.Equal(new TilePos(12, 10), MapJumps.Next(points, Hero, 1)); // on a plain Tile: the nearest
        Assert.Equal(new TilePos(15, 10), MapJumps.Next(points, new TilePos(12, 10), 1));
        Assert.Equal(new TilePos(12, 10), MapJumps.Next(points, new TilePos(30, 10), 1));
        Assert.Equal(new TilePos(30, 10), MapJumps.Next(points, new TilePos(12, 10), -1));
        Assert.Equal(new TilePos(30, 10), MapJumps.Next(points, Hero, -1)); // back from a plain Tile: the farthest
        Assert.Null(MapJumps.Next(new List<TilePos>(), Hero, 1));
    }
}
