using NetHack3D.Core.Testers;
using Xunit;

namespace NetHack3D.Core.Tests;

public class ScreenTextTests
{
    [Fact]
    public void Format_SectionsAndIds()
    {
        var sections = new[]
        {
            new ScreenSection("vitals", null, new[] { new ScreenItem(null, "HP 9/16"), new ScreenItem(null, "Pw 4/4") }),
            new ScreenSection("menu", "What do you want to eat?", new[]
            {
                new ScreenItem(12, "a - rothe corpse"),
                new ScreenItem(14, "Cancel", ItemState.Focused),
            }),
        };
        Assert.Equal(
            "[vitals] \"HP 9/16\"  \"Pw 4/4\"\n[menu \"What do you want to eat?\"] #12 \"a - rothe corpse\"  #14 \"Cancel\" (focused)\n[view] a creature 2 E 1 N",
            ScreenText.Format(sections, new[] { "a creature 2 E 1 N" }));
    }

    [Fact]
    public void Format_SkipsEmptySections()
    {
        var sections = new[]
        {
            new ScreenSection("tip", null, Array.Empty<ScreenItem>()),
            new ScreenSection("level", null, new[] { new ScreenItem(null, "Dlvl 3") }),
        };
        Assert.Equal("[level] \"Dlvl 3\"\n[view] stairs down 3 W", ScreenText.Format(sections, new[] { "stairs down 3 W" }));
    }

    [Fact]
    public void Format_KeycapAndDisabled()
    {
        var sections = new[] { new ScreenSection("hotbar", null, new[] { new ScreenItem(3, "Pick up", ItemState.Disabled, ",") }) };
        Assert.StartsWith("[hotbar] #3 \"Pick up\" (disabled) [key ,]", ScreenText.Format(sections, Array.Empty<string>()));
    }

    [Fact]
    public void Format_Dimmed()
    {
        // A row drawn faded (the Core didn't offer it) reads so: it is there, but not the likely answer.
        var sections = new[] { new ScreenSection("items", null, new[] { new ScreenItem(4, "a dagger", ItemState.Dimmed, "a") }) };
        Assert.StartsWith("[items] #4 \"a dagger\" (dimmed) [key a]", ScreenText.Format(sections, Array.Empty<string>()));
    }

    [Fact]
    public void Format_IconAndSelected()
    {
        var sections = new[]
        {
            new ScreenSection("hotbar", null, new[]
            {
                new ScreenItem(4, "Search", ItemState.Icon),
                new ScreenItem(5, "Items", ItemState.Selected | ItemState.Focused),
            }),
        };
        Assert.Equal("[hotbar] #4 icon \"Search\"  #5 \"Items\" (selected) (focused)", ScreenText.Format(sections, Array.Empty<string>()));
    }

    [Fact]
    public void Format_OneLinePerItem()
    {
        var sections = new[] { new ScreenSection("tip", null, new[] { new ScreenItem(null, "Hold A\nto pick up") }) };
        Assert.Equal("[tip] \"Hold A to pick up\"", ScreenText.Format(sections, Array.Empty<string>()));
    }
}
