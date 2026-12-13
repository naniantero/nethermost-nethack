using NetHack3D.Core;
using Xunit;

namespace NetHack3D.Core.Tests;

public class HereActionsTests
{
    private static InventoryItem Item(string name, string cls = ")") => Fixtures.Item("", cls, name, glyph: -1); // a floor thing: no letter, no glyph

    private static Snapshot Here(string feature = "", params InventoryItem[] items) => new()
    {
        Here = items,
        HereTotal = items.Length,
        HereFeature = feature,
    };

    private static string[] Labels(Snapshot s) => Fixtures.Labels(HereActions.For(s));

    [Fact]
    public void BareFloor_NoActions()
    {
        Assert.Empty(HereActions.For(Here()));
        Assert.False(HereActions.Worth(Here()));
    }

    [Theory]
    [InlineData("staircase down to level 3", true)]
    [InlineData("staircase up out of the dungeon", true)]
    [InlineData("branch ladder up to the Gnomish Mines", true)]
    [InlineData("fountain", false)]
    [InlineData("", false)]
    public void OnStairs_StairsAndLadders(string feature, bool stairs)
    {
        // Agent-tester issue 99: the Here panel starts folded on stairs for the keys too.
        Assert.Equal(stairs, HereActions.OnStairs(Here(feature)));
    }

    [Fact]
    public void InAPit_WithAPickAxe_DigDownComesFirst()
    {
        // Issue 44: dig.c stops a dig down at the pit; the second apply is the Here panel's Primary, one tap.
        var pick = Fixtures.Item("x", "(", "a pick-axe");
        var s = Fixtures.Map(hero: new TilePos(10, 5), invent: new[] { pick });
        s.Flags[s.Hero.Index] |= (byte)TileFlags.InPit;
        var first = HereActions.For(s)[0];
        Assert.Equal("Dig down", first.Label);
        Assert.Equal("x", first.Pick);
        Assert.True(HereActions.Worth(s));

        var noPit = Fixtures.Map(hero: new TilePos(10, 5), invent: new[] { pick });
        Assert.Empty(HereActions.For(noPit));
        var noPick = Fixtures.Map(hero: new TilePos(10, 5));
        noPick.Flags[noPick.Hero.Index] |= (byte)TileFlags.InPit;
        Assert.Empty(HereActions.For(noPick));
    }

    [Fact]
    public void Items_PickUp()
    {
        var s = Here("", Item("a dagger"));
        Assert.Equal(new[] { "Pick up" }, Labels(s));
        Assert.Equal(new[] { (int)',' }, HereActions.For(s)[0].Keys);
        Assert.True(HereActions.Worth(s));
    }

    [Fact]
    public void Container_PickUpThenLoot()
    {
        var s = Here("", Item("a large box", "("), Item("a dagger"));
        Assert.Equal(new[] { "Pick up", "Loot" }, Labels(s));
        Assert.Equal(new[] { KeyCodes.Meta('l') }, HereActions.For(s)[1].Keys);
    }

    [Fact]
    public void Stairs_GoFirst_ThenPickUp()
    {
        Assert.Equal(new[] { "Go down" }, Labels(Here("staircase down")));
        Assert.Equal(new[] { "Go up" }, Labels(Here("ladder up")));
        Assert.Equal(new[] { "Go up" }, Labels(Here("staircase up out of the dungeon")));
        Assert.Equal(new[] { "Go down" }, Labels(Here("branch staircase down to the Gnomish Mines")));
        Assert.Equal(new[] { "Go up" }, Labels(Here("staircase up to level 2")));
        Assert.Equal(new[] { "Go down", "Pick up" }, Labels(Here("staircase down", Item("a dagger"), Item("a large box", "("))));
    }

    [Fact]
    public void Features_TheirOwnVerbs()
    {
        Assert.Equal(new[] { "Quaff", "Dip" }, Labels(Here("fountain")));
        Assert.Equal(new[] { "Pick up", "Quaff" }, Labels(Here("fountain", Item("a dagger"))));
        Assert.Equal(new[] { "Drop items", "Offer" }, Labels(Here("altar to Tyr (lawful)")));
        Assert.Equal(new[] { "Sit" }, Labels(Here("opulent throne")));
        Assert.Equal(new[] { "Quaff" }, Labels(Here("sink")));
    }

    [Fact]
    public void Doorways_AreNotWorthAPanel()
    {
        Assert.False(HereActions.Worth(Here("doorway")));
        Assert.False(HereActions.Worth(Here("open door")));
        Assert.True(HereActions.Worth(Here("open door", Item("a dagger"))));
    }

    [Fact]
    public void Title_CountFirst_FeatureLeads_OneThingByName()
    {
        Assert.Equal("2 things here", HereActions.Title(Here("", Item("a dagger"), Item("a dark potion"))));
        Assert.Equal("Dagger", HereActions.Title(Here("", Item("a dagger"))));
        Assert.Equal("Fountain · Dagger", HereActions.Title(Here("fountain", Item("a dagger"))));
        Assert.Equal("Fountain", HereActions.Title(Here("fountain")));
        Assert.Equal("1 thing here", HereActions.Title(new Snapshot { HereTotal = 1 })); // one thing, its name not given
        Assert.Equal("2 things here", HereActions.Title(new Snapshot { Here = new[] { Item("a dagger") }, HereTotal = 2 })); // only one named
    }

    [Theory]
    [InlineData(1, 0, 0)] // the title names it: no row, no "+1 more"
    [InlineData(2, 2, 0)]
    [InlineData(4, 4, 0)] // Rows rows fit
    [InlineData(5, 3, 2)] // one row gives way to "+2 more"
    public void Rows_TheThingsListedAndTheRestCounted(int things, int rows, int more)
    {
        var items = Enumerable.Range(0, things).Select(i => Item($"a dagger {i}")).ToArray();
        Assert.Equal((rows, more), HereActions.Rows(Here("", items), 4));
    }

    [Fact]
    public void ThingsHereWindow_SkippedWhenThePanelListsThemAll()
    {
        var two = Here("", Item("an orcish helm"), Item("a dark potion"));
        var list = new MenuData(MenuHow.None, "", new[] { Fixtures.Head("Things that are here:"), Fixtures.Head("an orcish helm"), Fixtures.Head("a dark potion") });
        Assert.True(HereActions.PanelListsWindow(list, two, rows: 4));

        var withFeature = new MenuData(MenuHow.None, "", new[] { Fixtures.Head("There is a fountain here."), Fixtures.Head(""), Fixtures.Head("Things that are here:"), Fixtures.Head("a dagger") });
        Assert.True(HereActions.PanelListsWindow(withFeature, Here("fountain", Item("a dagger")), rows: 4));

        var five = Here("", Item("a"), Item("b"), Item("c"), Item("d"), Item("e"));
        Assert.False(HereActions.PanelListsWindow(list, five, rows: 4)); // the panel shows "+N more"
        Assert.False(HereActions.PanelListsWindow(new MenuData(MenuHow.None, "", new[] { Fixtures.Head("Hero's attributes:") }), two, rows: 4));
        Assert.False(HereActions.PanelListsWindow(new MenuData(MenuHow.One, "", new[] { Fixtures.Head("Things that are here:"), Fixtures.Pick("a", "a dagger") }), two, rows: 4));
    }
}
