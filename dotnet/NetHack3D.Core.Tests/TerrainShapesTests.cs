using NetHack3D.Core;
using Xunit;

namespace NetHack3D.Core.Tests;

public class TerrainShapesTests
{
    private const int C = MapConstants.Cols;

    private static byte[] Filled(TerrainKind kind) => Fixtures.Map(kind).Terrain;

    // A corridor along row 5 from x 10 to 13; stone round it, seen above and below x 12.
    private static (byte[] Terrain, byte[] Flags) Corridor()
    {
        var t = Filled(TerrainKind.Stone);
        var f = new byte[MapConstants.TileCount];
        for (int x = 10; x < 14; x++)
        {
            t[5 * C + x] = (byte)TerrainKind.Corridor;
            f[5 * C + x] = (byte)(TileFlags.Seen | TileFlags.CanSee);
        }
        f[4 * C + 12] = (byte)TileFlags.Seen;
        f[6 * C + 12] = (byte)TileFlags.Seen;
        return (t, f);
    }

    [Fact]
    public void Seen_stone_beside_a_corridor_is_rock_south_of_it_front_rock()
    {
        var (t, f) = Corridor();
        Assert.Equal(RockKind.Rock, TerrainShapes.RockAt(t, f, 12, 4));
        Assert.Equal(RockKind.FrontRock, TerrainShapes.RockAt(t, f, 12, 6));
    }

    [Fact]
    public void Unseen_stone_is_nothing_until_seen_then_a_dead_end_is_rock()
    {
        var (t, f) = Corridor();
        Assert.Equal(RockKind.None, TerrainShapes.RockAt(t, f, 14, 5));
        f[5 * C + 14] = (byte)TileFlags.Seen;
        Assert.Equal(RockKind.Rock, TerrainShapes.RockAt(t, f, 14, 5));
    }

    [Fact]
    public void Stone_away_from_corridors_and_tiles_that_are_not_stone_are_nothing()
    {
        var (t, _) = Corridor();
        Assert.Equal(RockKind.None, TerrainShapes.RockAt(t, default, 30, 15));
        Assert.Equal(RockKind.None, TerrainShapes.RockAt(t, default, 11, 5)); // the corridor itself
        Assert.Equal(RockKind.Rock, TerrainShapes.RockAt(t, default, 14, 5)); // no flags: everything counts as seen
        Assert.Equal(RockKind.Rock, TerrainShapes.RockAt(t, new byte[3], 14, 5)); // nor flags of another size
    }

    [Fact]
    public void Stone_on_the_inner_corner_of_a_corridor_bend_is_front_rock()
    {
        // Corridor tiles at (10,5) and (11,6): stone (11,5) has corridor west and south, and the diagonal (10,6) is stone.
        var t = Filled(TerrainKind.Stone);
        t[5 * C + 10] = (byte)TerrainKind.Corridor;
        t[6 * C + 11] = (byte)TerrainKind.Corridor;
        Assert.Equal(RockKind.FrontRock, TerrainShapes.RockAt(t, default, 11, 5));
        t[6 * C + 10] = (byte)TerrainKind.Corridor; // the diagonal open too: an ordinary side
        Assert.Equal(RockKind.Rock, TerrainShapes.RockAt(t, default, 11, 5));
    }

    [Fact]
    public void A_door_between_front_walls_is_a_front_door()
    {
        // A room above row 5 (floor on row 4), its south wall on row 5 with a door at x 10.
        var t = Filled(TerrainKind.Stone);
        for (int x = 5; x < 16; x++)
        {
            t[4 * C + x] = (byte)TerrainKind.Floor;
            t[5 * C + x] = (byte)TerrainKind.Wall;
        }
        t[5 * C + 10] = (byte)TerrainKind.DoorClosed;
        Assert.True(TerrainShapes.IsFrontDoor(t, 10, 5));
        t[5 * C + 9] = (byte)TerrainKind.Stone; // a front wall on one side is enough: east
        Assert.True(TerrainShapes.IsFrontDoor(t, 10, 5));
        t[5 * C + 9] = (byte)TerrainKind.Wall;
        t[5 * C + 11] = (byte)TerrainKind.Stone; // or west
        Assert.True(TerrainShapes.IsFrontDoor(t, 10, 5));
    }

    [Fact]
    public void A_door_in_a_back_wall_or_a_side_wall_is_not_a_front_door()
    {
        // The room below row 5: row 5 is its north (back) wall.
        var back = Filled(TerrainKind.Stone);
        for (int x = 5; x < 16; x++)
        {
            back[6 * C + x] = (byte)TerrainKind.Floor;
            back[5 * C + x] = (byte)TerrainKind.Wall;
        }
        back[5 * C + 10] = (byte)TerrainKind.DoorClosed;
        Assert.False(TerrainShapes.IsFrontDoor(back, 10, 5));

        // A side wall along column 10: walls above and below the door, none beside it.
        var side = Filled(TerrainKind.Stone);
        for (int y = 2; y < 9; y++)
        {
            side[y * C + 10] = (byte)TerrainKind.Wall;
            side[y * C + 11] = (byte)TerrainKind.Floor;
        }
        side[5 * C + 10] = (byte)TerrainKind.DoorClosed;
        Assert.False(TerrainShapes.IsFrontDoor(side, 10, 5));
    }

    [Theory]
    [InlineData(GlyphClass.Monster, 'd', true)]
    [InlineData(GlyphClass.Object, ')', true)]
    [InlineData(GlyphClass.Effect, '*', true)]
    [InlineData(GlyphClass.Terrain, '^', true)] // a trap keeps its Card
    [InlineData(GlyphClass.Terrain, '>', false)] // stairs read as 3D
    [InlineData(GlyphClass.Terrain, '{', false)] // a feature too
    [InlineData(GlyphClass.Unexplored, ' ', false)]
    public void Monsters_objects_effects_and_traps_get_a_Card(GlyphClass g, char ch, bool card)
    {
        Assert.Equal(card, TerrainShapes.GetsCard(g, ch));
    }

    [Theory]
    [InlineData(GlyphClass.Monster, -1, 'I', true)] // remembered, unseen creature
    [InlineData(GlyphClass.Monster, 5, 'I', false)] // a real monster drawn as 'I' would keep its look
    [InlineData(GlyphClass.Monster, -1, '3', false)] // a warning digit
    [InlineData(GlyphClass.Object, -1, 'I', false)]
    public void Only_the_remembered_unseen_creature_is_an_unseen_marker(GlyphClass g, int mon, char ch, bool marker)
    {
        Assert.Equal(marker, TerrainShapes.IsUnseenMarker(g, mon, ch));
    }
}
