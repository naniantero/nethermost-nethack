using NetHack3D.Core;
using Xunit;

namespace NetHack3D.Core.Tests;

public class MinimapModelTests
{
    private static Snapshot Level(TilePos hero, params (int X, int Y, TerrainKind T)[] tiles)
    {
        var s = Fixtures.Map(TerrainKind.Stone, hero);
        foreach (var (x, y, t) in tiles)
            s.Terrain[new TilePos(x, y).Index] = (byte)t;
        return s;
    }

    [Fact]
    public void Each_tile_gets_the_kind_the_map_draws()
    {
        var m = MinimapModel.Build(Level(new TilePos(5, 5),
            (5, 5, TerrainKind.Floor), (4, 5, TerrainKind.Wall), (6, 5, TerrainKind.Corridor),
            (7, 5, TerrainKind.DoorOpen), (8, 5, TerrainKind.Doorway), (9, 5, TerrainKind.DoorClosed),
            (10, 5, TerrainKind.Water), (11, 5, TerrainKind.StairsDown), (12, 5, TerrainKind.Feature)));

        Assert.Equal(MinimapCell.Unexplored, m.CellAt(0, 0));
        Assert.Equal(MinimapCell.Floor, m.CellAt(5, 5));
        Assert.Equal(MinimapCell.Wall, m.CellAt(4, 5));
        Assert.Equal(MinimapCell.Corridor, m.CellAt(6, 5));
        Assert.Equal(MinimapCell.Door, m.CellAt(7, 5));
        Assert.Equal(MinimapCell.Door, m.CellAt(8, 5));
        Assert.Equal(MinimapCell.Door, m.CellAt(9, 5));
        Assert.Equal(MinimapCell.Water, m.CellAt(10, 5));
        Assert.Equal(MinimapCell.Floor, m.CellAt(11, 5)); // stairs stand on floor; a marker shows them
        Assert.Equal(MinimapCell.Floor, m.CellAt(12, 5));
    }

    [Fact]
    public void Tiles_in_the_Heros_sight_are_told_from_remembered_ones()
    {
        var s = Level(new TilePos(5, 5), (5, 5, TerrainKind.Floor), (6, 5, TerrainKind.Floor));
        s.Flags[new TilePos(5, 5).Index] = (byte)(TileFlags.CanSee | TileFlags.Seen);
        s.Flags[new TilePos(6, 5).Index] = (byte)TileFlags.Seen;

        var m = MinimapModel.Build(s);

        Assert.True(m.InSight(5, 5));
        Assert.False(m.InSight(6, 5));
    }

    [Fact]
    public void A_monster_on_the_stairs_keeps_the_stairs_marker_under_its_own()
    {
        var s = Level(new TilePos(5, 5), (5, 5, TerrainKind.Floor), (6, 5, TerrainKind.StairsDown));
        s.GClass[new TilePos(6, 5).Index] = (byte)GlyphClass.Monster;
        s.Flags[new TilePos(6, 5).Index] = (byte)TileFlags.CanSee;

        var m = MinimapModel.Build(s);

        Assert.Equal(new[]
        {
            new MinimapMarker(new TilePos(6, 5), MinimapMarkerKind.StairsDown),
            new MinimapMarker(new TilePos(6, 5), MinimapMarkerKind.Monster),
            new MinimapMarker(new TilePos(5, 5), MinimapMarkerKind.Hero),
        }, m.Markers);
    }

    [Fact]
    public void Hero_stairs_altars_fountains_and_seen_monsters_get_markers()
    {
        var s = Level(new TilePos(5, 5),
            (5, 5, TerrainKind.Floor), (6, 5, TerrainKind.StairsDown), (7, 5, TerrainKind.StairsUp),
            (8, 5, TerrainKind.Feature), (9, 5, TerrainKind.Feature), (10, 5, TerrainKind.Feature),
            (11, 5, TerrainKind.Floor), (12, 5, TerrainKind.Floor));
        int I(int x, int y) => new TilePos(x, y).Index;
        s.Chars[I(8, 5)] = '_';
        s.Chars[I(9, 5)] = '{';
        s.Chars[I(10, 5)] = '\\'; // a throne: a feature without its own marker
        s.GClass[I(11, 5)] = (byte)GlyphClass.Monster;
        s.Flags[I(11, 5)] = (byte)TileFlags.CanSee;
        s.GClass[I(12, 5)] = (byte)GlyphClass.Monster; // remembered, not in sight
        s.GClass[I(5, 5)] = (byte)GlyphClass.Monster;  // the Hero
        s.Flags[I(5, 5)] = (byte)TileFlags.CanSee;

        var m = MinimapModel.Build(s);

        Assert.Equal(new[]
        {
            new MinimapMarker(new TilePos(6, 5), MinimapMarkerKind.StairsDown),
            new MinimapMarker(new TilePos(7, 5), MinimapMarkerKind.StairsUp),
            new MinimapMarker(new TilePos(8, 5), MinimapMarkerKind.Altar),
            new MinimapMarker(new TilePos(9, 5), MinimapMarkerKind.Fountain),
            new MinimapMarker(new TilePos(10, 5), MinimapMarkerKind.Feature),
            new MinimapMarker(new TilePos(11, 5), MinimapMarkerKind.Monster),
            new MinimapMarker(new TilePos(5, 5), MinimapMarkerKind.Hero),
        }, m.Markers);
    }

    [Fact]
    public void Boulders_and_traps_get_markers_remembered_ones_too() // agent-tester issue 90: Sokoban's puzzle on the Map
    {
        var s = Level(new TilePos(5, 5),
            (5, 5, TerrainKind.Floor), (6, 5, TerrainKind.Floor), (7, 5, TerrainKind.Floor), (8, 5, TerrainKind.Pit),
            (9, 5, TerrainKind.Floor));
        int I(int x, int y) => new TilePos(x, y).Index;
        s.GClass[I(6, 5)] = (byte)GlyphClass.Object;
        s.Chars[I(6, 5)] = MapConstants.BoulderChar; // remembered: not in sight
        s.GClass[I(7, 5)] = (byte)GlyphClass.Terrain;
        s.Chars[I(7, 5)] = TerrainShapes.TrapChar;   // a hole, say
        s.GClass[I(8, 5)] = (byte)GlyphClass.Terrain;
        s.GClass[I(9, 5)] = (byte)GlyphClass.Object;
        s.Chars[I(9, 5)] = ')';                      // any other object: no marker

        var m = MinimapModel.Build(s);

        Assert.Equal(new[]
        {
            new MinimapMarker(new TilePos(6, 5), MinimapMarkerKind.Boulder),
            new MinimapMarker(new TilePos(7, 5), MinimapMarkerKind.Trap),
            new MinimapMarker(new TilePos(8, 5), MinimapMarkerKind.Trap),
            new MinimapMarker(new TilePos(5, 5), MinimapMarkerKind.Hero),
        }, m.Markers);
    }
}
