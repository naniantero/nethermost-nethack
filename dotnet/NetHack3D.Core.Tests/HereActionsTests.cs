using NetHack3D.Core;
using Xunit;

namespace NetHack3D.Core.Tests;

public class HereActionsTests
{
    private static InventoryItem Item(string name, string cls = ")") => new("", cls, -1, cls, 7, 1, "", "", name);

    private static Snapshot Here(string feature = "", params InventoryItem[] items) => new()
    {
        Here = items,
        HereTotal = items.Length,
        HereFeature = feature,
    };

    private static string[] Labels(Snapshot s) => HereActions.For(s).Select(e => e.Label).ToArray();

    [Fact]
    public void BareFloor_NoActions()
    {
        Assert.Empty(HereActions.For(Here()));
        Assert.False(HereActions.Worth(Here()));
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
        Assert.Equal(new[] { TileCommands.Meta('l') }, HereActions.For(s)[1].Keys);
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

    [Theory]
    [InlineData(',', ",")]
    [InlineData('>', ">")]
    [InlineData(0xEC, "M-l")]
    [InlineData(4, "^D")]
    public void KeyLabel_AsNetHackWritesIt(int key, string label) =>
        Assert.Equal(label, HereActions.KeyLabel(new[] { key }));

    private static MenuLine Text(string t) => new("", t, false, false, "", 7, false);

    [Fact]
    public void Title_CountFirst_FeatureLeads()
    {
        Assert.Equal("2 things here", HereActions.Title(Here("", Item("a dagger"), Item("a dark potion"))));
        Assert.Equal("1 thing here", HereActions.Title(Here("", Item("a dagger"))));
        Assert.Equal("Fountain · 1 thing", HereActions.Title(Here("fountain", Item("a dagger"))));
        Assert.Equal("Fountain", HereActions.Title(Here("fountain")));
    }

    [Fact]
    public void ThingsHereWindow_SkippedWhenThePanelListsThemAll()
    {
        var two = Here("", Item("an orcish helm"), Item("a dark potion"));
        var list = new MenuData(0, "", new[] { Text("Things that are here:"), Text("an orcish helm"), Text("a dark potion") });
        Assert.True(HereActions.PanelListsWindow(list, two, rows: 4));

        var withFeature = new MenuData(0, "", new[] { Text("There is a fountain here."), Text(""), Text("Things that are here:"), Text("a dagger") });
        Assert.True(HereActions.PanelListsWindow(withFeature, Here("fountain", Item("a dagger")), rows: 4));

        var five = Here("", Item("a"), Item("b"), Item("c"), Item("d"), Item("e"));
        Assert.False(HereActions.PanelListsWindow(list, five, rows: 4)); // the panel shows "+N more"
        Assert.False(HereActions.PanelListsWindow(new MenuData(0, "", new[] { Text("Hero's attributes:") }), two, rows: 4));
        Assert.False(HereActions.PanelListsWindow(new MenuData(1, "", new[] { Text("Things that are here:"), new MenuLine("a", "a dagger", true, false, "", 7, false) }), two, rows: 4));
    }
}
