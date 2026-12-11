using NetHack3D.Core.Bench;
using Xunit;

namespace NetHack3D.Core.Tests;

public class SoakBotTests
{
    private static Snapshot Room(string prompt = "") => WithPrompt(Fixtures.Map(hero: new TilePos(10, 5)), prompt);

    private static Snapshot WithPrompt(Snapshot s, string prompt = "", MenuData? menu = null, TextInputRequest? text = null, TilePos? getpos = null) =>
        new()
        {
            Terrain = s.Terrain, Hero = s.Hero, Prompt = prompt, Menu = menu, TextInput = text, Getpos = getpos,
        };

    [Fact]
    public void SameSeedSameActions()
    {
        var a = new SoakBot(3);
        var b = new SoakBot(3);
        var snaps = Snaps();
        for (int i = 0; i < 500; i++) Assert.Equal(a.Next(snaps[i % snaps.Length]), b.Next(snaps[i % snaps.Length]));
    }

    private static Snapshot[] Snaps() => new[]
    {
        Room(),
        Fixtures.Map(TerrainKind.StairsDown, new TilePos(3, 3)),
        Fixtures.Map(TerrainKind.StairsUp, new TilePos(3, 3)),
    };

    [Fact]
    public void NeverForbiddenKeys()
    {
        var allowed = "hjklyubnHJKLYUBN><s,.y".Select(c => (int)c).Append(KeyCodes.Esc).ToHashSet();
        var snaps = Snaps();
        for (ulong seed = 1; seed <= 5; seed++)
        {
            var bot = new SoakBot(seed);
            for (int i = 0; i < 2_000; i++)
            {
                var act = bot.Next(snaps[i % snaps.Length]);
                if (act.Travel is null) Assert.Contains(act.Key, allowed);
            }
        }
    }

    [Fact]
    public void DieAnsweredYes() => Assert.Equal('y', new SoakBot(1).Next(Room("Die? [yn] (n)")).Key);

    [Fact]
    public void MenuEscaped() =>
        Assert.Equal(KeyCodes.Esc, new SoakBot(1).Next(WithPrompt(Room(), menu: new MenuData(MenuHow.One, "What?", new[] { Fixtures.Pick("a", "x") }))).Key);

    [Fact]
    public void TextInputEscaped() =>
        Assert.Equal(KeyCodes.Esc, new SoakBot(1).Next(WithPrompt(Room(), text: new TextInputRequest("getlin", "Name?", Array.Empty<ExtCommand>()))).Key);

    [Fact]
    public void GetposEscaped() =>
        Assert.Equal(KeyCodes.Esc, new SoakBot(1).Next(WithPrompt(Room(), getpos: new TilePos(1, 1))).Key);

    [Fact]
    public void UnknownPromptEscaped() => Assert.Equal(KeyCodes.Esc, new SoakBot(1).Next(Room("What now?")).Key);

    [Fact]
    public void Repeats()
    {
        var bot = new SoakBot(1);
        for (int i = 0; i < 19; i++) bot.Next(Room("What now?"));
        Assert.False(bot.Stuck);
        bot.Next(Room("What now?"));
        Assert.True(bot.Stuck);

        var bot2 = new SoakBot(1);
        for (int i = 0; i < 19; i++) bot2.Next(Room("What now?"));
        bot2.Next(Room("Other?"));
        bot2.Next(Room("What now?"));
        Assert.False(bot2.Stuck);

        var bot3 = new SoakBot(1);
        for (int i = 0; i < 19; i++) bot3.Next(Room("What now?"));
        bot3.Next(Room());
        bot3.Next(Room("What now?"));
        Assert.False(bot3.Stuck);
    }

    [Fact]
    public void PromptlessLoopsAreStuck()
    {
        var menu = new MenuData(MenuHow.One, "", new[] { Fixtures.Pick("a", "x") });
        var loops = new[]
        {
            WithPrompt(Room(), menu: menu),
            WithPrompt(Room(), getpos: new TilePos(1, 1)),
            WithPrompt(Room(), text: new TextInputRequest("getlin", "", Array.Empty<ExtCommand>())),
        };
        foreach (var snap in loops)
        {
            var bot = new SoakBot(1);
            for (int i = 0; i < 19; i++) bot.Next(snap);
            Assert.False(bot.Stuck);
            bot.Next(snap);
            Assert.True(bot.Stuck);
        }
        var reset = new SoakBot(1);
        for (int i = 0; i < 19; i++) reset.Next(loops[0]);
        reset.Next(Room());
        reset.Next(loops[0]);
        Assert.False(reset.Stuck);
    }

    [Fact]
    public void TravelTargetsSeenWalkable()
    {
        var snap = Fixtures.Map(TerrainKind.Stone, new TilePos(10, 5));
        snap.Terrain[new TilePos(12, 5).Index] = (byte)TerrainKind.Floor;
        snap.Terrain[new TilePos(30, 7).Index] = (byte)TerrainKind.Corridor;
        var bot = new SoakBot(5);
        int travels = 0;
        for (int i = 0; i < 2000; i++)
        {
            var act = bot.Next(snap);
            if (act.Travel is not { } t) continue;
            travels++;
            Assert.True(snap.Terrain[t.Index] is (byte)TerrainKind.Floor or (byte)TerrainKind.Corridor);
        }
        Assert.True(travels > 0);
    }
}
