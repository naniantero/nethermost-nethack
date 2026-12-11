using NetHack3D.Core;
using Xunit;

namespace NetHack3D.Core.Tests;

public class ItemMenuPickTests
{
    private static MenuData Menu(params MenuLine[] lines) => new(MenuHow.One, "What do you want to throw?", lines);

    [Fact]
    public void PicksTheLetterWhenListed()
    {
        var m = Menu(Fixtures.Head("Weapons"), Fixtures.Obj("a", "a"), Fixtures.Obj("b", "b"));
        Assert.Equal(new ItemMenuPick(2, false), ItemMenuPick.For(m, "b"));
    }

    [Fact]
    public void ListsEverythingWhenTheLetterIsNotSuggested()
    {
        // force_invmenu lists only likely items; a potion to throw sits behind "* (list everything)".
        var m = Menu(Fixtures.Head("Weapons"), Fixtures.Obj("a", "a"), Fixtures.Head("Special"), Fixtures.Pick("*", "(list everything)"));
        Assert.Equal(new ItemMenuPick(3, true), ItemMenuPick.For(m, "e"));
    }

    [Fact]
    public void GivesUpWhenNeitherTheLetterNorListAllIsThere()
    {
        var m = Menu(Fixtures.Obj("a", "a"), Fixtures.Obj("?", "?"));
        Assert.Null(ItemMenuPick.For(m, "e"));
        Assert.Null(ItemMenuPick.For(m, ""));
    }
}
