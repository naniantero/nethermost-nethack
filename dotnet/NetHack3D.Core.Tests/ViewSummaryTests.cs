using NetHack3D.Core.Testers;
using Xunit;

namespace NetHack3D.Core.Tests;

public class ViewSummaryTests
{
    private static readonly TilePos Hero = new(10, 10);
    private static string NoNames(int glyph) => "";

    /// <summary>A lit room of seen Floor around the Hero, in view, no monsters.</summary>
    private static Snapshot Room() =>
        Fixtures.Map(TerrainKind.Floor, Hero, flags: (byte)(TileFlags.Seen | TileFlags.CanSee));

    private static void Monster(Snapshot s, int x, int y, int glyph = 100, char ch = 'd')
    {
        int i = new TilePos(x, y).Index;
        s.Monsters[i] = glyph;
        s.Glyphs[i] = glyph;
        s.GClass[i] = (byte)GlyphClass.Monster;
        s.Chars[i] = ch;
    }

    private static void Item(Snapshot s, int x, int y, int glyph = 200, char ch = ')')
    {
        int i = new TilePos(x, y).Index;
        s.Glyphs[i] = glyph;
        s.GClass[i] = (byte)GlyphClass.Object;
        s.Chars[i] = ch;
    }

    private static void Terrain(Snapshot s, int x, int y, TerrainKind k, char ch = '.')
    {
        int i = new TilePos(x, y).Index;
        s.Terrain[i] = (byte)k;
        s.Chars[i] = ch;
    }

    [Theory]
    [InlineData(-3, -2, "3 W 2 N")]
    [InlineData(4, 0, "4 E")]
    [InlineData(0, 1, "1 S")]
    [InlineData(0, 0, "here")]
    public void Offset_WordsAPlaceFromTheHero(int dx, int dy, string words) =>
        // Agent-tester issue 93: the Map cursor's place, worded as the view line words a door or creature.
        Assert.Equal(words, ViewSummary.Offset(dx, dy));

    [Fact]
    public void Lines_PetReadsAsYourPet()
    {
        // The 3D view marks the pet with a ring (issue 41): the view line says what the ring says.
        var s = Room();
        Monster(s, 12, 9, glyph: 700);
        Monster(s, 8, 10, glyph: 100);
        string Name(int g) => g == 700 ? "tame kitten" : "jackal";
        Assert.Equal(new[] { "a creature 2 W", "your pet 2 E 1 N" }, ViewSummary.Lines(s, Name));
    }

    [Fact]
    public void Lines_UnseenAttackerReadsAsSomethingUnseen()
    {
        // Blind and bitten, NetHack marks the biter's Tile 'I' (mhitu.c map_invisible); the 3D view draws it as mist.
        // It is a memory, so it reads out of view too (issue 80).
        var s = Room();
        int i = new TilePos(11, 10).Index;
        s.GClass[i] = (byte)GlyphClass.Monster;
        s.Chars[i] = 'I';
        s.Flags[i] = (byte)TileFlags.Seen;
        Assert.Equal(new[] { "something unseen 1 E" }, ViewSummary.Lines(s, NoNames));
    }

    [Fact]
    public void Lines_CreatureDirection()
    {
        var s = Room();
        Monster(s, 12, 9);
        Assert.Equal(new[] { "a creature 2 E 1 N" }, ViewSummary.Lines(s, NoNames));
    }

    [Fact]
    public void Lines_BoulderReadsAsBoulder()
    {
        // The game draws every ` object as a boulder (ItemMesh "rock"), so the text says what the player sees.
        var s = Room();
        Item(s, 11, 10, ch: '`');
        Assert.Equal(new[] { "a boulder 1 E" }, ViewSummary.Lines(s, NoNames));
    }

    [Fact]
    public void Lines_HeroTileIsNotACreature()
    {
        var s = Room();
        Monster(s, Hero.X, Hero.Y);
        Assert.Empty(ViewSummary.Lines(s, NoNames));
    }

    [Fact]
    public void Lines_NoNames()
    {
        var s = Room();
        Monster(s, 10, 7, glyph: 321, ch: 'd');
        Item(s, 7, 10, glyph: 1999, ch: ')');
        Terrain(s, 10, 14, TerrainKind.StairsDown, '>');
        Terrain(s, 13, 13, TerrainKind.Feature, '{');
        Terrain(s, 11, 11, TerrainKind.DoorOpen, '|');
        int trap = new TilePos(8, 8).Index;
        s.Chars[trap] = '^';
        Assert.Equal(new[]
        {
            "a door 1 E 1 S",
            "a trap 2 W 2 N",
            "a creature 3 N",
            "an item 3 W",
            "a fountain 3 E 3 S",
            "stairs down 4 S",
        }, ViewSummary.Lines(s, NoNames));
    }

    [Fact]
    public void Lines_ItemUnderYou()
    {
        var s = Room();
        var under = new Snapshot
        {
            Terrain = s.Terrain, Flags = s.Flags, GClass = s.GClass, Chars = s.Chars, Monsters = s.Monsters,
            Glyphs = s.Glyphs, Hero = Hero, HereTotal = 2,
        };
        Item(under, Hero.X, Hero.Y);
        Assert.Equal(new[] { "an item under you" }, ViewSummary.Lines(under, NoNames));
    }

    [Fact]
    public void Lines_StairsHere()
    {
        var s = Room();
        Terrain(s, Hero.X, Hero.Y, TerrainKind.StairsUp, '<');
        Assert.Equal(new[] { "stairs up here" }, ViewSummary.Lines(s, NoNames));
    }

    [Fact]
    public void Lines_StairsKeptPastCap()
    {
        var s = Room();
        for (int k = 0; k < 20; k++) Monster(s, 11 + k % 10, 11 + k / 10);
        Terrain(s, 40, 10, TerrainKind.StairsDown, '>');
        var lines = ViewSummary.Lines(s, NoNames, max: 15);
        Assert.Equal(15, lines.Count);
        Assert.Equal("stairs down 30 E", lines[^1]);
    }

    [Fact]
    public void Lines_UnseenCreatureLeftOut()
    {
        var s = Room();
        Monster(s, 12, 9);
        s.Flags[new TilePos(12, 9).Index] = (byte)TileFlags.Seen;
        Assert.Empty(ViewSummary.Lines(s, NoNames));
    }

    /// <summary>Unknown stone round the Hero, with seen Tiles of `kind` along a row.</summary>
    private static Snapshot Dark(TerrainKind kind, int y, params int[] xs)
    {
        var s = Fixtures.Map(TerrainKind.Stone, Hero);
        foreach (int x in xs)
        {
            Terrain(s, x, y, kind, '#');
            s.Flags[new TilePos(x, y).Index] = (byte)TileFlags.Seen;
        }
        return s;
    }

    [Fact]
    public void Lines_CorridorsOpenEndListed()
    {
        // The Hero on a corridor running east: its far end goes on out of view; the Hero's own end isn't listed.
        var s = Dark(TerrainKind.Corridor, 10, 10, 11, 12, 13);
        Assert.Equal(new[] { "a corridor 3 E" }, ViewSummary.Lines(s, NoNames));
    }

    [Fact]
    public void Lines_CorridorsEndPastABendListed()
    {
        // East, then a bend south: the end past the bend is listed, not the bend.
        var s = Dark(TerrainKind.Corridor, 10, 10, 11, 12, 13);
        Terrain(s, 13, 11, TerrainKind.Corridor, '#');
        s.Flags[new TilePos(13, 11).Index] = (byte)TileFlags.Seen;
        Assert.Equal(new[] { "a corridor 3 E 1 S" }, ViewSummary.Lines(s, NoNames));
    }

    [Fact]
    public void Lines_CorridorFromADoorListed()
    {
        var s = Dark(TerrainKind.Floor, 10, 8, 9, 10, 11, 12);
        foreach (int y in new[] { 9, 11 })
            for (int x = 8; x <= 12; x++)
            {
                Terrain(s, x, y, TerrainKind.Floor);
                s.Flags[new TilePos(x, y).Index] = (byte)TileFlags.Seen;
            }
        foreach (var (x, k) in new[] { (13, TerrainKind.Doorway), (14, TerrainKind.Corridor) })
        {
            Terrain(s, x, 10, k, '#');
            s.Flags[new TilePos(x, 10).Index] = (byte)TileFlags.Seen;
        }
        Assert.Equal(new[] { "a door 3 E", "a corridor 4 E" }, ViewSummary.Lines(s, NoNames));
    }

    [Fact]
    public void Lines_CorridorsMiddleLeftOut()
    {
        // Seen end to end between two doors: no open end.
        var s = Dark(TerrainKind.Corridor, 10, 10, 11, 12, 13);
        Terrain(s, 9, 10, TerrainKind.DoorOpen, '|');
        Terrain(s, 14, 10, TerrainKind.DoorOpen, '|');
        s.Flags[new TilePos(9, 10).Index] = (byte)TileFlags.Seen;
        s.Flags[new TilePos(14, 10).Index] = (byte)TileFlags.Seen;
        Assert.Equal(new[] { "a door 1 W", "a door 4 E" }, ViewSummary.Lines(s, NoNames));
    }

    [Fact]
    public void Lines_FarDoorLeftOut()
    {
        var s = Room();
        Terrain(s, 19, 10, TerrainKind.DoorClosed, '+');
        Assert.Empty(ViewSummary.Lines(s, NoNames));
    }

    [Fact]
    public void Lines_NearestWaterOnly()
    {
        var s = Room();
        Terrain(s, 12, 10, TerrainKind.Water, '}');
        Terrain(s, 13, 10, TerrainKind.Water, '}');
        Assert.Equal(new[] { "water 2 E" }, ViewSummary.Lines(s, NoNames));
    }

    [Fact]
    public void Lines_UnseenStairsLeftOut()
    {
        var s = Room();
        Terrain(s, 20, 10, TerrainKind.StairsDown, '>');
        s.Flags[new TilePos(20, 10).Index] = 0;
        Assert.Empty(ViewSummary.Lines(s, NoNames));
    }
}
