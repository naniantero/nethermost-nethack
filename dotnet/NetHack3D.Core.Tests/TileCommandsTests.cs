using NetHack3D.Core;
using Xunit;

namespace NetHack3D.Core.Tests;

public class TileCommandsTests
{
    private static Snapshot FloorRoom() => Fixtures.Map(hero: new TilePos(10, 5));

    private static string KeysOf(IEnumerable<CommandEntry> entries, string label) =>
        entries.FirstOrDefault(x => x.Label == label) is { } e ? Fixtures.Keys(e) : "<none>";

    [Fact]
    public void OwnTile_CommandsAndStairs()
    {
        var s = FloorRoom();
        var me = TileCommands.ForTile(s, new TilePos(10, 5));
        var lbls = Fixtures.Labels(me);
        Assert.Contains("Pick up", lbls);
        Assert.Contains("Search", lbls);
        Assert.DoesNotContain("Pray", lbls); // in More… (agent-tester issue 51)
        Assert.Contains("More…", lbls);
        Assert.Equal(((char)0xF0).ToString(), KeysOf(TileCommands.More(), "Pray"));
        Assert.DoesNotContain("Go down", lbls);

        s.Terrain[s.Hero.Index] = (byte)TerrainKind.StairsDown;
        Assert.Equal("Go down", TileCommands.ForTile(s, new TilePos(10, 5))[0].Label);
    }

    [Fact]
    public void OwnTile_OpenAndClose_ForTheDoorsBeside()
    {
        // The pad's Ⓐ ring is the Hero's: it offers Open beside a closed door (issue 42), its direction answered, the
        // door named by its side (agent-tester issue 94: never read as the pile underfoot).
        var s = FloorRoom();
        Assert.DoesNotContain(Fixtures.Labels(TileCommands.ForTile(s, s.Hero)), l => l.StartsWith("Open"));
        s.Terrain[new TilePos(11, 4).Index] = (byte)TerrainKind.DoorClosed;
        var me = TileCommands.ForTile(s, s.Hero);
        var open = me.Single(e => e.Label == "Open door NE");
        Assert.Equal("o", Fixtures.Keys(open));
        Assert.Equal(new[] { new Answer(CoreText.DirectionAsk, 'u') }, open.Answers);
        Assert.True(Fixtures.Labels(me).ToList().IndexOf("Open door NE") < Fixtures.Labels(me).ToList().IndexOf("Pick up"));

        s.Terrain[new TilePos(9, 5).Index] = (byte)TerrainKind.DoorClosed; // two: the Core's direction ring asks which
        Assert.Null(TileCommands.ForTile(s, s.Hero).Single(e => e.Label == "Open door").Answers);

        s.Terrain[new TilePos(9, 5).Index] = (byte)TerrainKind.DoorOpen;
        var close = TileCommands.ForTile(s, s.Hero).Single(e => e.Label == "Close door W");
        Assert.Equal("c", Fixtures.Keys(close));
        Assert.Equal(new[] { new Answer(CoreText.DirectionAsk, 'h') }, close.Answers);
    }

    [Fact]
    public void OwnTile_PickUpBeforeTheDoors_WhenThingsLieThere()
    {
        // Agent-tester issue 94: on a pile beside a door, the pad's Ⓐ Ⓐ picks up rather than trying the door.
        var s = Fixtures.Map(hero: new TilePos(10, 5), here: new[] { Fixtures.Item("", ")", "a dagger", glyph: -1) });
        s.Terrain[new TilePos(11, 4).Index] = (byte)TerrainKind.DoorClosed;
        s.Terrain[new TilePos(9, 5).Index] = (byte)TerrainKind.DoorOpen;
        var labels = Fixtures.Labels(TileCommands.ForTile(s, s.Hero)).ToList();
        Assert.True(labels.IndexOf("Pick up") < labels.IndexOf("Open door NE"), string.Join(", ", labels));
        Assert.True(labels.IndexOf("Pick up") < labels.IndexOf("Close door W"), string.Join(", ", labels));
    }

    [Theory]
    [InlineData("Open door NE", "Open door")]
    [InlineData("Close door W", "Close door")]
    [InlineData("Open door", "Open door")]
    [InlineData("Pick up", "Pick up")]
    public void WithoutSide_DropsADoorsSide(string label, string plain) => Assert.Equal(plain, TileCommands.WithoutSide(label));

    [Fact]
    public void OwnTile_EnhanceFirst_OnlyWhileASkillCanRise()
    {
        var s = FloorRoom();
        s.Terrain[s.Hero.Index] = (byte)TerrainKind.StairsDown;
        Assert.DoesNotContain("Enhance", Fixtures.Labels(TileCommands.ForTile(s, s.Hero)));

        var me = TileCommands.ForTile(s, s.Hero, canEnhance: true);
        Assert.Equal("Enhance", me[0].Label);
        Assert.Equal(((char)0xE5).ToString(), KeysOf(me, "Enhance")); // M-e
        Assert.Equal("Go down", me[1].Label);

        Assert.DoesNotContain("Enhance", Fixtures.Labels(TileCommands.ForTile(s, new TilePos(11, 5), canEnhance: true)));
    }

    [Fact]
    public void AdjacentMonster_AttackAndNoPlainStep()
    {
        var s = FloorRoom();
        s.Monsters[new TilePos(11, 5).Index] = 0;
        var east = TileCommands.ForTile(s, new TilePos(11, 5));
        Assert.Equal("Fl", KeysOf(east, "Attack"));
        Assert.DoesNotContain("Step", Fixtures.Labels(east));
    }

    [Fact]
    public void Doors_OpenCloseKick()
    {
        var s = FloorRoom();
        s.Terrain[new TilePos(9, 4).Index] = (byte)TerrainKind.DoorClosed;
        var nw = TileCommands.ForTile(s, new TilePos(9, 4));
        Assert.Equal("oy", KeysOf(nw, "Open"));
        Assert.Equal((char)4 + "y", KeysOf(nw, "Kick"));

        s.Terrain[new TilePos(9, 4).Index] = (byte)TerrainKind.DoorOpen;
        Assert.Equal("cy", KeysOf(TileCommands.ForTile(s, new TilePos(9, 4)), "Close"));
    }

    [Fact]
    public void Dig_WithADiggingTool_OnRockBesideAndDownHere()
    {
        // Issue 44: Hub, Items, pick-axe, Apply and a wedge cost five taps a Tile; the rock's own ring digs.
        var pick = Fixtures.Item("x", "(", "a pick-axe (alternate weapon; not wielded)");
        var s = Fixtures.Map(hero: new TilePos(10, 5), invent: new[] { Fixtures.Item("a", ")", "a long sword"), pick });
        s.Terrain[new TilePos(11, 5).Index] = (byte)TerrainKind.Wall;
        s.Terrain[new TilePos(10, 6).Index] = (byte)TerrainKind.Stone;
        var east = TileCommands.ForTile(s, new TilePos(11, 5));
        var dig = east[0];
        Assert.Equal("Dig", dig.Label);
        Assert.Equal("a", Fixtures.Keys(dig));
        Assert.Equal("x", dig.Pick);
        Assert.Equal(new[] { new Answer(CoreText.DirectionAsk, 'l') }, dig.Answers);
        Assert.Equal('j', TileCommands.ForTile(s, new TilePos(10, 6))[0].Answers![0].Key);
        Assert.DoesNotContain("Dig", Fixtures.Labels(TileCommands.ForTile(s, new TilePos(9, 5)))); // floor
        var down = TileCommands.ForTile(s, s.Hero).Single(e => e.Label == "Dig down");
        Assert.Equal(new[] { new Answer(CoreText.DirectionAsk, '>') }, down.Answers);

        var mattock = Fixtures.Map(hero: new TilePos(10, 5), invent: new[] { Fixtures.Item("m", "(", "a broad pick") });
        mattock.Terrain[new TilePos(11, 5).Index] = (byte)TerrainKind.Wall;
        Assert.Equal("m", TileCommands.ForTile(mattock, new TilePos(11, 5))[0].Pick); // a dwarvish mattock, unidentified

        var none = Fixtures.Map(hero: new TilePos(10, 5));
        none.Terrain[new TilePos(11, 5).Index] = (byte)TerrainKind.Wall;
        Assert.DoesNotContain("Dig", Fixtures.Labels(TileCommands.ForTile(none, new TilePos(11, 5))));
        Assert.DoesNotContain("Dig down", Fixtures.Labels(TileCommands.ForTile(none, none.Hero)));
    }

    [Fact]
    public void Step_OfAMoveKey()
    {
        Assert.Equal(new TilePos(1, 0), TileCommands.Step('l'));
        Assert.Equal(new TilePos(-1, -1), TileCommands.Step('y'));
        Assert.Equal(new TilePos(0, 1), TileCommands.Step('J')); // running ends at the door too
        Assert.Null(TileCommands.Step('s'));
    }

    [Fact]
    public void Step_AndRing_AgreeOnAllEightKeys()
    {
        var keys = new Dictionary<char, TilePos>
        {
            ['y'] = new(-1, -1), ['k'] = new(0, -1), ['u'] = new(1, -1), ['h'] = new(-1, 0),
            ['l'] = new(1, 0), ['b'] = new(-1, 1), ['j'] = new(0, 1), ['n'] = new(1, 1),
        };
        var s = FloorRoom();
        foreach (var (key, d) in keys)
        {
            Assert.Equal(d, TileCommands.Step(key));
            Assert.Equal(key.ToString(), KeysOf(TileCommands.ForTile(s, s.Hero + d), "Step"));
        }
    }

    [Fact]
    public void Object_AdjacentAndFarTravelAndHints()
    {
        var s = FloorRoom();
        s.GClass[new TilePos(10, 6).Index] = (byte)GlyphClass.Object;
        Assert.Equal("j,", KeysOf(TileCommands.ForTile(s, new TilePos(10, 6)), "Step, pick up"));

        var far = TileCommands.ForTile(s, new TilePos(20, 5));
        Assert.Equal(new TilePos(20, 5), far[0].Travel);
        Assert.DoesNotContain("Go and pick up", Fixtures.Labels(far));

        s.GClass[new TilePos(20, 5).Index] = (byte)GlyphClass.Object;
        var farObj = TileCommands.ForTile(s, new TilePos(20, 5));
        var go = farObj.First(e => e.Label == "Go and pick up");
        Assert.Equal(new TilePos(20, 5), go.Travel);
        Assert.Equal(new[] { (int)',' }, go.Then);

        Assert.Equal(new[] { "Go and pick up" }, TileCommands.Hint(s, new TilePos(20, 5)));
        Assert.Equal(new[] { "Step", "Step, pick up" }, TileCommands.Hint(s, new TilePos(10, 6)));

        var more = far[^1].More!;
        Assert.Equal(new[] { "Items", "Wear", "Actions", "Info", "Pray", "# Command" }, Fixtures.Labels(more));
        Assert.All(more, g => Assert.True(g.More == null || g.More.Count <= 8));
    }

    [Fact]
    public void More_reaches_a_text_prompt_by_touch_the_hash_list_and_Engrave()
    {
        var more = TileCommands.More();
        Assert.Equal("#", KeysOf(more, "# Command"));
        var actions = more.First(g => g.Label == "Actions").More!;
        Assert.Equal("E", KeysOf(actions, "Engrave"));
        Assert.Contains("Enhance", Fixtures.Labels(more.First(g => g.Label == "Info").More!)); // Engrave took its place
    }

    [Fact]
    public void DescribeAndIsPlain()
    {
        var s = FloorRoom();
        static string FakeGlyph(int g) => g switch
        {
            1 => "floor of a room",
            2 => "wall",
            3 => "arrow trap",
            _ => "",
        };

        Assert.Equal("You", TileCommands.Describe(s, s.Hero, FakeGlyph));
        var east = new TilePos(11, 5);
        s.Glyphs[east.Index] = 1;
        Assert.True(TileCommands.IsPlain(s, east, FakeGlyph));
        Assert.False(TileCommands.IsPlain(s, s.Hero, FakeGlyph));

        s.GClass[east.Index] = (byte)GlyphClass.Monster;
        Assert.False(TileCommands.IsPlain(s, east, FakeGlyph));

        s.GClass[east.Index] = (byte)GlyphClass.Terrain;
        s.Glyphs[east.Index] = 2;
        Assert.True(TileCommands.IsPlain(s, east, FakeGlyph));

        s.Glyphs[east.Index] = 3;
        Assert.False(TileCommands.IsPlain(s, east, FakeGlyph));

        // Unexplored tile never invokes glyphName even with a stale glyph.
        s.GClass[east.Index] = (byte)GlyphClass.Unexplored;
        s.Glyphs[east.Index] = 5000;
        Assert.True(TileCommands.IsPlain(s, east, _ => throw new Exception("should not be called")));
        Assert.Equal("", TileCommands.Describe(s, east, _ => throw new Exception("should not be called")));
    }

    [Fact]
    public void A_Tiles_tip_is_its_name_then_its_hint_line_and_nothing_on_a_plain_Tile()
    {
        var s = FloorRoom();
        static string Name(int g) => g switch { 1 => "floor of a room", 3 => "arrow trap", _ => "dagger" };
        var plain = new TilePos(11, 5);
        s.Glyphs[plain.Index] = 1;
        Assert.Equal("", TileCommands.TipText(s, plain, Name));

        var near = new TilePos(10, 6); // a step away, a dagger on it
        s.GClass[near.Index] = (byte)GlyphClass.Object;
        s.Glyphs[near.Index] = 7;
        Assert.Equal("dagger\nStep · Step, pick up", TileCommands.TipText(s, near, Name));
        Assert.Equal("dagger\n🖱 right: Step · Step, pick up", TileCommands.TipText(s, near, Name, hintPrefix: "🖱 right: "));

        var trap = new TilePos(30, 8); // far: Travel and More… only, no hint line
        s.Glyphs[trap.Index] = 3;
        Assert.Equal("arrow trap", TileCommands.TipText(s, trap, Name));
        Assert.Equal("arrow trap", TileCommands.TipText(s, trap, Name, hintPrefix: "🖱 right: ")); // no hint, no prefix

        Assert.DoesNotContain("Enhance", TileCommands.TipText(s, s.Hero, Name));
        Assert.Contains("Enhance", TileCommands.TipText(s, s.Hero, Name, canEnhance: true));
    }

    [Fact]
    public void An_entrys_keycap_is_its_first_key_when_that_can_stand_on_a_keycap()
    {
        Assert.Equal("w", new CommandEntry("Wield", new[] { (int)'w' }).KeyCap);
        Assert.Equal("#", new CommandEntry("Rub", new[] { (int)'#', (int)'r' }).KeyCap);
        Assert.Equal("", new CommandEntry("Travel").KeyCap);
        Assert.Equal("", new CommandEntry("Nothing", System.Array.Empty<int>()).KeyCap);
        Assert.Equal("", new CommandEntry("Space", new[] { (int)' ' }).KeyCap);
        Assert.Equal("", new CommandEntry("Ctrl", new[] { KeyCodes.Ctrl('d') }).KeyCap);
    }
}
