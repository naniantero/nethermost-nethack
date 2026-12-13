using NetHack3D.Core;
using Xunit;

namespace NetHack3D.Core.Tests;

public class NewcomerHintsTests : IDisposable
{
    private readonly List<string> _paths = new();

    public void Dispose()
    {
        foreach (var path in _paths)
            if (File.Exists(path))
                File.Delete(path);
    }

    private static readonly TilePos Hero = new(10, 5);

    private static Snapshot Room(int hp = 16, int hpMax = 16, string hunger = "", TilePos? hero = null, params string[] messages) =>
        Fixtures.Map(hero: hero ?? Hero, glyphFill: 0, flags: (byte)(TileFlags.CanSee | TileFlags.Seen), hp: hp, hpMax: hpMax,
            status: hunger != "" ? new Dictionary<string, string> { ["hunger"] = hunger } : null, messages: messages);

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

    private string TempPath()
    {
        string path = Path.Combine(Path.GetTempPath(), $"hints_test_{Guid.NewGuid():N}.cfg");
        _paths.Add(path);
        return path;
    }

    /// <summary>A store whose start hint is already seen, for testing the others.</summary>
    private NewcomerHints PastStart(string? path = null)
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

    /// <summary>Rock all round, a corridor running west from the Hero to <paramref name="westTo"/>, more corridor east if <paramref name="eastOpen"/>.</summary>
    private static Snapshot Corridor(int westTo, bool eastOpen)
    {
        var s = Fixtures.Map(fill: TerrainKind.Stone, hero: Hero, glyphFill: 0, flags: (byte)(TileFlags.CanSee | TileFlags.Seen));
        for (int x = westTo; x <= Hero.X + (eastOpen ? 1 : 0); x++)
            s.Terrain[new TilePos(x, Hero.Y).Index] = (byte)TerrainKind.Corridor;
        return s;
    }

    [Fact]
    public void ACorridorThatEndsAtTheHero_HintsToSearch()
    {
        var h = PastStart();
        Assert.Null(h.Next(Corridor(westTo: 5, eastOpen: true), Name));
        var card = h.Next(Corridor(westTo: 5, eastOpen: false), Name);
        Assert.Equal("dead_end", card?.Id);
        Assert.Contains("Ⓨ", card!.PadText);
        Assert.Contains(" s ", card.KeysText);
    }

    /// <summary>
    /// Rock all round, a corridor coming from the west along the row above the Hero, turning down at the Hero's column:
    /// the Hero stands one step past the bend, the bend's corridor on her north-west as well as her north.
    /// (Seed 4201, Dlvl 9, the start room's east corridor.)
    /// </summary>
    private static Snapshot PastABend(bool southOpen)
    {
        var s = Fixtures.Map(fill: TerrainKind.Stone, hero: Hero, glyphFill: 0, flags: (byte)(TileFlags.CanSee | TileFlags.Seen));
        for (int x = Hero.X - 4; x <= Hero.X; x++)
            s.Terrain[new TilePos(x, Hero.Y - 1).Index] = (byte)TerrainKind.Corridor;
        s.Terrain[Hero.Index] = (byte)TerrainKind.Corridor;
        if (southOpen)
            s.Terrain[(Hero + new TilePos(0, 1)).Index] = (byte)TerrainKind.Corridor;
        return s;
    }

    [Fact]
    public void ACorridorThatEndsJustPastABend_HintsToSearch()
    {
        var h = PastStart();
        Assert.Null(h.Next(PastABend(southOpen: true), Name));
        Assert.Equal("dead_end", h.Next(PastABend(southOpen: false), Name)?.Id);
    }

    [Fact]
    public void TheCornerOfABend_IsNoDeadEnd()
    {
        var h = PastStart();
        var s = Fixtures.Map(fill: TerrainKind.Stone, hero: Hero, glyphFill: 0, flags: (byte)(TileFlags.CanSee | TileFlags.Seen));
        foreach (var d in new[] { new TilePos(-1, 0), new TilePos(0, 0), new TilePos(0, 1) }) // in from the west, on to the south
            s.Terrain[(Hero + d).Index] = (byte)TerrainKind.Corridor;
        Assert.Null(h.Next(s, Name));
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
    public void TheLowHpCard_CarriesPray_OnlyWhileHpIsLow()
    {
        // Issue 82: Pray on the card that names it (developer, 2026-12-13); it stays in More… too.
        var h = PastStart();
        var card = h.Next(Room(hp: 3, hpMax: 18), Name)!;
        Assert.Equal("low_hp", card.Id);
        Assert.Same(Commands.Pray, card.Action);
        Assert.Contains(Commands.Pray, TileCommands.More().SelectMany(e => e.More ?? new[] { e }));

        var healed = h.Follow(card, Room(hp: 18, hpMax: 18), Name)!;
        Assert.Equal("low_hp", healed.Id);
        Assert.Null(healed.Action);
        Assert.Same(Commands.Pray, h.Follow(healed, Room(hp: 2, hpMax: 18), Name)!.Action);
    }

    [Fact]
    public void OtherCards_CarryNoAction()
    {
        var h = new NewcomerHints(TempPath());
        Assert.Null(h.Next(Room(), Name)!.Action);
    }

    [Fact]
    public void TheMonsterCard_TellsThePadWhereItsCursorIs()
    {
        // Issue 84: the pad's only cursor is the Map view's; its tip names the creature.
        var h = PastStart();
        var s = Room();
        Put(s, new TilePos(14, 7), GlyphClass.Monster, 1);
        var card = h.Next(s, Name)!;
        Assert.Equal("monster", card.Id);
        Assert.Contains("open the Map in the Hub (Start)", card.TextFor(pad: true, keysShown: true));
    }

    [Fact]
    public void ADeadHero_GetsNoLowHpHint()
    {
        var h = PastStart();
        Assert.Null(h.Next(Room(hp: 0, hpMax: 38), Name));
        Assert.Null(h.Next(Room(hp: -3, hpMax: 38), Name));
        Assert.Equal("low_hp", h.Next(Room(hp: 12, hpMax: 38), Name)?.Id);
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

        var there = Room(hero: stairs);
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
        Assert.Equal(11, NewcomerHints.Total);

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

    /// <summary>Every card, from one Snapshot with everything in it.</summary>
    private List<NewcomerHint> AllCards()
    {
        var h = new NewcomerHints(TempPath());
        var s = Room(hp: 3, hpMax: 16, hunger: "Hungry", messages: "You try to move the boulder, but in vain.");
        Put(s, new TilePos(14, 7), GlyphClass.Monster, 1);
        Put(s, new TilePos(20, 8), GlyphClass.Terrain, 5, TerrainKind.StairsDown);
        Put(s, new TilePos(22, 8), GlyphClass.Terrain, 3, TerrainKind.Feature);
        Put(s, new TilePos(24, 8), GlyphClass.Terrain, 4, TerrainKind.Feature);
        Put(s, new TilePos(26, 8), GlyphClass.Terrain, 6, TerrainKind.DoorClosed);
        for (int dy = -1; dy <= 1; dy++) // the Hero at a corridor's dead end, its way in to the west
        for (int dx = -1; dx <= 1; dx++)
            s.Terrain[(Hero + new TilePos(dx, dy)).Index] = (byte)((dx, dy) switch
            {
                (0, 0) or (-1, 0) => TerrainKind.Corridor,
                _ => TerrainKind.Stone,
            });
        var cards = new List<NewcomerHint>();
        while (h.Next(s, Name, canEnhance: true) is { } card)
            cards.Add(card);
        Assert.Equal(NewcomerHints.Total, cards.Count);
        return cards;
    }

    [Fact]
    public void OnATouchScreen_NoHintNamesAMouseOrKeys()
    {
        string[] notTouch = { "click", "mouse", "arrow", "press", "type", "Ctrl", "(s", "(q", "(d", "(#", " e," };
        var cards = AllCards();
        foreach (var card in cards)
            foreach (string w in notTouch)
                Assert.False(card.TouchText.Contains(w, StringComparison.OrdinalIgnoreCase), $"{card.Id}: '{w}' in \"{card.TouchText}\"");
        Assert.Contains("Tap", cards[0].TouchText);
        Assert.DoesNotContain("Esc", NewcomerHints.OffNote(pad: false, keysShown: false));
        Assert.Contains("Select", NewcomerHints.OffNote(pad: true, keysShown: false)); // a pad on a phone
    }

    [Fact]
    public void NoHintNamesWhatIsGone_TheHotbar_ADPadWalk()
    {
        foreach (var card in AllCards())
            foreach (string text in new[] { card.PadText, card.KeysText, card.TouchText })
                foreach (string gone in new[] { "hotbar", "LB/RB", "D-pad" })
                    Assert.DoesNotContain(gone, text, StringComparison.OrdinalIgnoreCase);
    }

    [Theory]
    [InlineData(false, true, "keys")]
    [InlineData(true, true, "pad")]
    [InlineData(false, false, "touch")]
    [InlineData(true, false, "pad")] // a pad on a phone: its buttons, as the HUD's pad keycaps there
    public void ACardSpeaksToTheDeviceInUse(bool pad, bool keysShown, string words)
    {
        var card = new NewcomerHint("x", "X", "pad", "keys", "touch", null);
        Assert.Equal(words, card.TextFor(pad, keysShown));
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

    [Fact]
    public void TheWelcomeCard_GoesOnceTheHeroHasMoved()
    {
        var h = new NewcomerHints(TempPath());
        var card = h.Next(Room(), Name)!;
        Assert.Equal("start", card.Id);
        Assert.Equal(card, h.Follow(card, Room(), Name)); // a turn spent on the spot: still there
        Assert.Null(h.Follow(card, Room(hero: Hero + new TilePos(1, 0)), Name));
    }

    [Fact]
    public void TheWelcomeCard_NamesBrightnessOnEveryDevice()
    {
        // Issue 07: a dark Level is the player's to lift (Brightness in Settings), and the card says where.
        var card = new NewcomerHints(TempPath()).Next(Room(), Name)!;
        foreach (var text in new[] { card.PadText, card.KeysText, card.TouchText })
            Assert.EndsWith(NewcomerHints.TooDark, text);
    }

    [Fact]
    public void ABoulderThatWontMove_GivesTheBoulderHintOnce()
    {
        // Agent-tester issue 96: "You try to move the boulder, but in vain." says nothing of what to do next.
        var h = PastStart();
        var card = h.Next(Room(messages: "You try to move the boulder, but in vain."), Name)!;
        Assert.Equal("boulder", card.Id);
        foreach (var text in new[] { card.PadText, card.KeysText, card.TouchText })
            Assert.Contains("push it from another side", text);
        Assert.Equal(card, h.Follow(card, Room(), Name)); // stays until Got it
        Assert.Null(h.Next(Room(messages: "You try to move the boulder, but in vain."), Name));
    }
}
