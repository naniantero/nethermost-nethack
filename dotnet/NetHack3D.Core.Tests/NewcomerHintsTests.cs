using NetHack3D.Core;
using Xunit;

namespace NetHack3D.Core.Tests;

public class NewcomerHintsTests
{
    private static readonly TilePos Hero = new(10, 5);

    private static Snapshot Room(int hp = 16, int hpMax = 16, string hunger = "", params string[] messages)
    {
        int n = MapConstants.TileCount;
        var terrain = new byte[n];
        Array.Fill(terrain, (byte)TerrainKind.Floor);
        var flags = new byte[n];
        Array.Fill(flags, (byte)(TileFlags.CanSee | TileFlags.Seen));
        var mons = new int[n];
        Array.Fill(mons, -1);
        var glyphs = new int[n];
        Array.Fill(glyphs, 0);
        var status = new Dictionary<string, string>();
        if (hunger != "")
            status["hunger"] = hunger;
        return new Snapshot
        {
            Terrain = terrain,
            Flags = flags,
            GClass = new byte[n],
            Monsters = mons,
            Glyphs = glyphs,
            Hero = Hero,
            Hp = hp,
            HpMax = hpMax,
            Status = status,
            Messages = messages,
        };
    }

    /// <summary>Glyph 0 is floor; the test puts other names at glyph numbers it picks.</summary>
    private static readonly Dictionary<int, string> Names = new()
    {
        [0] = "floor of a room",
        [1] = "jackal",
        [2] = "tame kitten",
        [3] = "altar",
        [4] = "fountain",
        [5] = "staircase down",
        [6] = "closed door",
    };

    private static string Name(int g) => Names.TryGetValue(g, out var s) ? s : "";

    private static void Put(Snapshot s, TilePos at, GlyphClass g, int glyph, TerrainKind? t = null)
    {
        s.GClass[at.Index] = (byte)g;
        s.Glyphs[at.Index] = glyph;
        if (t is TerrainKind k)
            s.Terrain[at.Index] = (byte)k;
    }

    private static string TempPath() => Path.Combine(Path.GetTempPath(), $"hints_test_{Guid.NewGuid():N}.cfg");

    /// <summary>A store whose start hint is already seen, for testing the others.</summary>
    private static NewcomerHints PastStart(string? path = null)
    {
        var h = new NewcomerHints(path ?? TempPath());
        Assert.Equal("start", h.Next(Room(), Name)?.Id);
        return h;
    }

    [Fact]
    public void TheFirstHintIsHowToMove_AndItShowsOnce()
    {
        var h = new NewcomerHints(TempPath());
        var card = h.Next(Room(), Name);
        Assert.Equal("start", card?.Id);
        Assert.Null(card!.Target);
        Assert.Null(h.Next(Room(), Name));
    }

    [Fact]
    public void AHostileMonsterInView_PointsAtIt_ButAPetDoesNot()
    {
        var h = PastStart();
        var s = Room();
        Put(s, new TilePos(12, 5), GlyphClass.Monster, 2);
        Assert.Null(h.Next(s, Name));

        Put(s, new TilePos(14, 7), GlyphClass.Monster, 1);
        var card = h.Next(s, Name);
        Assert.Equal("monster", card?.Id);
        Assert.Equal(new TilePos(14, 7), card!.Target);
    }

    [Fact]
    public void AMonsterOutOfSight_GivesNoHint()
    {
        var h = PastStart();
        var s = Room();
        var at = new TilePos(14, 7);
        Put(s, at, GlyphClass.Monster, 1);
        s.Flags[at.Index] = (byte)TileFlags.Seen;
        Assert.Null(h.Next(s, Name));
    }

    [Fact]
    public void HpUnderAThird_ComesBeforeTheMonsterInView()
    {
        var h = PastStart();
        Assert.Null(h.Next(Room(hp: 6, hpMax: 16), Name));
        var s = Room(hp: 5, hpMax: 16);
        Put(s, new TilePos(14, 7), GlyphClass.Monster, 1);
        var card = h.Next(s, Name);
        Assert.Equal("low_hp", card?.Id);
        Assert.Null(card!.Target);
        Assert.Equal("monster", h.Next(s, Name)?.Id);
    }

    [Fact]
    public void ASkillThatCanRise_GivesTheEnhanceHint_Once()
    {
        var h = PastStart();
        Assert.Null(h.Next(Room(), Name));
        var card = h.Next(Room(), Name, canEnhance: true);
        Assert.Equal("enhance", card?.Id);
        Assert.Null(card!.Target);
        Assert.Contains("Ⓐ", card.PadText);
        Assert.Contains("Enhance", card.KeysText);
        Assert.Null(h.Next(Room(), Name, canEnhance: true));
    }

    [Fact]
    public void Hunger_GivesTheEatHint()
    {
        var h = PastStart();
        Assert.Equal("hungry", h.Next(Room(hunger: "Hungry"), Name)?.Id);
    }

    [Fact]
    public void AnItemUnderTheHero_GivesNoHint_TheHerePanelShowsIt()
    {
        var h = PastStart();
        Assert.Null(h.Next(Room(messages: "You see here a dagger."), Name));
        Assert.Null(h.Next(Room(messages: "There are several objects here."), Name));
    }

    [Fact]
    public void ATileHint_Closes_WhenTheHeroStandsOnItsTile()
    {
        var h = PastStart();
        var s = Room();
        var stairs = new TilePos(13, 5);
        Put(s, stairs, GlyphClass.Terrain, 5, TerrainKind.StairsDown);
        var card = h.Next(s, Name);
        Assert.Equal("stairs", card?.Id);

        var there = Room();
        there = new Snapshot
        {
            Terrain = there.Terrain, Flags = there.Flags, GClass = there.GClass, Monsters = there.Monsters,
            Glyphs = there.Glyphs, Hp = 16, HpMax = 16, Hero = stairs,
        };
        there.Terrain[stairs.Index] = (byte)TerrainKind.StairsDown;
        // Another staircase still in view: the card about these closes all the same.
        Put(there, new TilePos(20, 5), GlyphClass.Terrain, 5, TerrainKind.StairsDown);
        Assert.Null(h.Follow(card!, there, Name));
    }

    [Fact]
    public void SeenHints_StaySeenAfterARestart()
    {
        string path = TempPath();
        PastStart(path);
        var again = new NewcomerHints(path);
        Assert.True(again.On);
        Assert.Null(again.Next(Room(), Name));
    }

    [Fact]
    public void NoMoreHints_StopsThem_AndIsSaved()
    {
        string path = TempPath();
        var h = new NewcomerHints(path);
        h.TurnOff();
        Assert.False(h.On);
        Assert.Null(h.Next(Room(), Name));
        var again = new NewcomerHints(path);
        Assert.False(again.On);
        Assert.Null(again.Next(Room(hunger: "Hungry"), Name));
    }

    [Fact]
    public void TurningHintsBackOn_BringsTheUnseenOnes_AndIsSaved()
    {
        string path = TempPath();
        var h = PastStart(path);
        h.TurnOff();
        h.TurnOn();
        Assert.True(h.On);
        Assert.Null(h.Next(Room(), Name));
        Assert.Equal("hungry", h.Next(Room(hunger: "Hungry"), Name)?.Id);
        Assert.True(new NewcomerHints(path).On);
    }

    [Fact]
    public void ForgettingSeenHints_ShowsThemAgain_AndIsSaved()
    {
        string path = TempPath();
        var h = PastStart(path);
        Assert.Equal("hungry", h.Next(Room(hunger: "Hungry"), Name)?.Id);
        Assert.Equal(2, h.SeenCount);
        Assert.Equal(9, NewcomerHints.Total);

        h.ForgetSeen();
        Assert.Equal(0, h.SeenCount);
        Assert.Equal(0, new NewcomerHints(path).SeenCount);
        Assert.Equal("start", h.Next(Room(), Name)?.Id);
    }

    [Theory]
    [InlineData("stairs", 5, TerrainKind.StairsDown)]
    [InlineData("altar", 3, TerrainKind.Feature)]
    [InlineData("fountain", 4, TerrainKind.Feature)]
    [InlineData("door", 6, TerrainKind.DoorClosed)]
    public void APlaceInView_PointsAtIt(string id, int glyph, TerrainKind terrain)
    {
        var h = PastStart();
        var s = Room();
        var at = new TilePos(20, 8);
        Put(s, at, GlyphClass.Terrain, glyph, terrain);
        var card = h.Next(s, Name);
        Assert.Equal(id, card?.Id);
        Assert.Equal(at, card!.Target);
    }

    [Fact]
    public void TheDoorHint_GoesOnceTheDoorIsOpen()
    {
        var h = PastStart();
        var s = Room();
        var at = new TilePos(20, 8);
        Put(s, at, GlyphClass.Terrain, 6, TerrainKind.DoorClosed);
        var card = h.Next(s, Name)!;
        var opened = Room();
        Put(opened, at, GlyphClass.Terrain, 0, TerrainKind.DoorOpen);
        Assert.Equal(card, h.Follow(card, s, Name));
        Assert.Null(h.Follow(card, opened, Name));
    }

    [Fact]
    public void TheMonsterHint_FollowsTheMonster_AndGoesWhenItDoes()
    {
        var h = PastStart();
        var s = Room();
        Put(s, new TilePos(20, 8), GlyphClass.Monster, 1);
        var card = h.Next(s, Name)!;
        var moved = Room();
        Put(moved, new TilePos(21, 8), GlyphClass.Monster, 1);
        Assert.Equal(new TilePos(21, 8), h.Follow(card, moved, Name)?.Target);
        Assert.Null(h.Follow(card, Room(), Name));
    }

    [Fact]
    public void AHintAboutNoTile_StaysUntilGotIt()
    {
        var h = PastStart();
        var card = h.Next(Room(hunger: "Hungry"), Name)!;
        Assert.Equal("hungry", card.Id);
        Assert.Equal(card, h.Follow(card, Room(), Name));
    }
}
