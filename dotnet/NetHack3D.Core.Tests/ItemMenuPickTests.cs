using NetHack3D.Core;
using Xunit;

namespace NetHack3D.Core.Tests;

public class ItemMenuPickTests
{
    private static MenuLine Line(string letter, bool selectable = true) =>
        new(letter, letter, selectable, false, "", 0, true);

    private static MenuData Menu(params MenuLine[] lines) => new(1, "What do you want to throw?", lines);

    [Fact]
    public void PicksTheLetterWhenListed()
    {
        var m = Menu(Line("Weapons", false), Line("a"), Line("b"));
        Assert.Equal(new ItemMenuPick(2, false), ItemMenuPick.For(m, "b"));
    }

    [Fact]
    public void ListsEverythingWhenTheLetterIsNotSuggested()
    {
        // force_invmenu lists only likely items; a potion to throw sits behind "* (list everything)".
        var m = Menu(Line("Weapons", false), Line("a"), Line("Special", false), Line("*"));
        Assert.Equal(new ItemMenuPick(3, true), ItemMenuPick.For(m, "e"));
    }

    [Fact]
    public void GivesUpWhenNeitherTheLetterNorListAllIsThere()
    {
        var m = Menu(Line("a"), Line("?"));
        Assert.Null(ItemMenuPick.For(m, "e"));
        Assert.Null(ItemMenuPick.For(m, ""));
    }
}
