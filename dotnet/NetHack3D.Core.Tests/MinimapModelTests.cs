using NetHack3D.Core;
using Xunit;

namespace NetHack3D.Core.Tests;

public class MinimapModelTests
{
    private static Snapshot Level(TilePos hero, params (int X, int Y, TerrainKind T)[] tiles)
    {
        var terrain = new byte[MapConstants.TileCount];
        System.Array.Fill(terrain, (byte)TerrainKind.Stone);
        foreach (var (x, y, t) in tiles)
            terrain[y * MapConstants.Cols + x] = (byte)t;
        var monsters = new int[MapConstants.TileCount];
        System.Array.Fill(monsters, -1);
        return new Snapshot
        {
            Terrain = terrain,
            Flags = new byte[MapConstants.TileCount],
            GClass = new byte[MapConstants.TileCount],
            Chars = new int[MapConstants.TileCount],
            Monsters = monsters,
            Hero = hero,
        };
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

    [Theory]
    [InlineData(0f, 0f, 0, 0)]
    [InlineData(399.9f, 104.9f, 79, 20)]
    [InlineData(27f, 12f, 5, 2)] // 400×105 map: 5 px a tile
    public void A_point_on_the_drawn_map_names_its_tile(float px, float py, int x, int y)
    {
        Assert.Equal(new TilePos(x, y), MinimapModel.TileAt(px, py, 400f, 105f));
    }

    [Theory]
    [InlineData(-1f, 10f)]
    [InlineData(400f, 10f)]
    [InlineData(10f, 105f)]
    public void A_point_off_the_drawn_map_names_no_tile(float px, float py)
    {
        Assert.Null(MinimapModel.TileAt(px, py, 400f, 105f));
    }

    [Fact]
    public void Tiles_in_the_Heros_sight_are_told_from_remembered_ones()
    {
        var s = Level(new TilePos(5, 5), (5, 5, TerrainKind.Floor), (6, 5, TerrainKind.Floor));
        s.Flags[5 * MapConstants.Cols + 5] = (byte)(TileFlags.CanSee | TileFlags.Seen);
        s.Flags[5 * MapConstants.Cols + 6] = (byte)TileFlags.Seen;

        var m = MinimapModel.Build(s);

        Assert.True(m.InSight(5, 5));
        Assert.False(m.InSight(6, 5));
    }

    [Fact]
    public void A_monster_on_the_stairs_keeps_the_stairs_marker_under_its_own()
    {
        var s = Level(new TilePos(5, 5), (5, 5, TerrainKind.Floor), (6, 5, TerrainKind.StairsDown));
        s.GClass[5 * MapConstants.Cols + 6] = (byte)GlyphClass.Monster;
        s.Flags[5 * MapConstants.Cols + 6] = (byte)TileFlags.CanSee;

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
        int I(int x, int y) => y * MapConstants.Cols + x;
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
}
