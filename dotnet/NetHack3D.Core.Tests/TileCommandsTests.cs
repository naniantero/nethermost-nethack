using NetHack3D.Core;
using Xunit;

namespace NetHack3D.Core.Tests;

public class TileCommandsTests
{
    private const int W = MapConstants.Cols;

    private static Snapshot FloorRoom()
    {
        int n = MapConstants.TileCount;
        var terrain = new byte[n];
        Array.Fill(terrain, (byte)TerrainKind.Floor);
        var gclass = new byte[n];
        var mons = new int[n];
        Array.Fill(mons, -1);
        var glyphs = new int[n];
        Array.Fill(glyphs, -1);
        return new Snapshot
        {
            Terrain = terrain,
            GClass = gclass,
            Monsters = mons,
            Glyphs = glyphs,
            Hero = new TilePos(10, 5),
        };
    }

    private static string[] Labels(IEnumerable<CommandEntry> entries) =>
        entries.Select(e => e.Label).ToArray();

    private static string KeysOf(IEnumerable<CommandEntry> entries, string label)
    {
        var e = entries.FirstOrDefault(x => x.Label == label);
        if (e?.Keys is null) return "<none>";
        return new string(e.Keys.Select(k => (char)k).ToArray());
    }

    [Fact]
    public void OwnTile_CommandsAndStairs()
    {
        var s = FloorRoom();
        var me = TileCommands.ForTile(s, new TilePos(10, 5));
        var lbls = Labels(me);
        Assert.Contains("Pick up", lbls);
        Assert.Contains("Search", lbls);
        Assert.Contains("Pray", lbls);
        Assert.Contains("More…", lbls);
        Assert.Equal(((char)0xF0).ToString(), KeysOf(me, "Pray"));
        Assert.DoesNotContain("Go down", lbls);

        s.Terrain[5 * W + 10] = (byte)TerrainKind.StairsDown;
        Assert.Equal("Go down", TileCommands.ForTile(s, new TilePos(10, 5))[0].Label);
    }

    [Fact]
    public void OwnTile_EnhanceFirst_OnlyWhileASkillCanRise()
    {
        var s = FloorRoom();
        s.Terrain[5 * W + 10] = (byte)TerrainKind.StairsDown;
        Assert.DoesNotContain("Enhance", Labels(TileCommands.ForTile(s, s.Hero)));

        var me = TileCommands.ForTile(s, s.Hero, canEnhance: true);
        Assert.Equal("Enhance", me[0].Label);
        Assert.Equal(((char)0xE5).ToString(), KeysOf(me, "Enhance")); // M-e
        Assert.Equal("Go down", me[1].Label);

        Assert.DoesNotContain("Enhance", Labels(TileCommands.ForTile(s, new TilePos(11, 5), canEnhance: true)));
    }

    [Fact]
    public void AdjacentMonster_AttackAndNoPlainStep()
    {
        var s = FloorRoom();
        s.Monsters[5 * W + 11] = 0;
        var east = TileCommands.ForTile(s, new TilePos(11, 5));
        Assert.Equal("Fl", KeysOf(east, "Attack"));
        Assert.DoesNotContain("Step", Labels(east));
    }

    [Fact]
    public void Doors_OpenCloseKick()
    {
        var s = FloorRoom();
        s.Terrain[4 * W + 9] = (byte)TerrainKind.DoorClosed;
        var nw = TileCommands.ForTile(s, new TilePos(9, 4));
        Assert.Equal("oy", KeysOf(nw, "Open"));
        Assert.Equal((char)4 + "y", KeysOf(nw, "Kick"));

        s.Terrain[4 * W + 9] = (byte)TerrainKind.DoorOpen;
        Assert.Equal("cy", KeysOf(TileCommands.ForTile(s, new TilePos(9, 4)), "Close"));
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
    public void Object_AdjacentAndFarTravelAndHints()
    {
        var s = FloorRoom();
        s.GClass[6 * W + 10] = (byte)GlyphClass.Object;
        Assert.Equal("j,", KeysOf(TileCommands.ForTile(s, new TilePos(10, 6)), "Step, pick up"));

        var far = TileCommands.ForTile(s, new TilePos(20, 5));
        Assert.Equal(new TilePos(20, 5), far[0].Travel);
        Assert.DoesNotContain("Go and pick up", Labels(far));

        s.GClass[5 * W + 20] = (byte)GlyphClass.Object;
        var farObj = TileCommands.ForTile(s, new TilePos(20, 5));
        var go = farObj.First(e => e.Label == "Go and pick up");
        Assert.Equal(new TilePos(20, 5), go.Travel);
        Assert.Equal(new[] { (int)',' }, go.Then);

        Assert.Equal(new[] { "Go and pick up" }, TileCommands.Hint(s, new TilePos(20, 5)));
        Assert.Equal(new[] { "Step", "Step, pick up" }, TileCommands.Hint(s, new TilePos(10, 6)));

        var more = far[^1].More!;
        Assert.Equal(new[] { "Items", "Wear", "Actions", "Info" }, Labels(more));
        Assert.All(more, g => Assert.True(g.More!.Count <= 8));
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
        s.Glyphs[5 * W + 11] = 1;
        Assert.True(TileCommands.IsPlain(s, new TilePos(11, 5), FakeGlyph));
        Assert.False(TileCommands.IsPlain(s, s.Hero, FakeGlyph));

        s.GClass[5 * W + 11] = (byte)GlyphClass.Monster;
        Assert.False(TileCommands.IsPlain(s, new TilePos(11, 5), FakeGlyph));

        s.GClass[5 * W + 11] = (byte)GlyphClass.Terrain;
        s.Glyphs[5 * W + 11] = 2;
        Assert.True(TileCommands.IsPlain(s, new TilePos(11, 5), FakeGlyph));

        s.Glyphs[5 * W + 11] = 3;
        Assert.False(TileCommands.IsPlain(s, new TilePos(11, 5), FakeGlyph));

        // Unexplored tile never invokes glyphName even with a stale glyph.
        s.GClass[5 * W + 11] = (byte)GlyphClass.Unexplored;
        s.Glyphs[5 * W + 11] = 5000;
        Assert.True(TileCommands.IsPlain(s, new TilePos(11, 5), _ => throw new Exception("should not be called")));
        Assert.Equal("", TileCommands.Describe(s, new TilePos(11, 5), _ => throw new Exception("should not be called")));
    }
}
