using NetHack3D.Core;
using Xunit;

namespace NetHack3D.Core.Tests;

public class ItemQuestionTests
{
    private static readonly InventoryItem[] Pack =
    {
        Fixtures.Item("a", name: "a +1 spear (weapon in right hand)"),
        Fixtures.Item("b", name: "a +0 dagger (alternate weapon; not wielded)"),
        Fixtures.Item("d", name: "an uncursed food ration"),
    };

    [Fact]
    public void AnItemMenuOfThePackBecomesAQuestion()
    {
        var q = ItemQuestion.From(WieldWithEverything(), Pack);

        Assert.NotNull(q);
        Assert.Equal("What do you want to wield?", q!.Title);
        Assert.Equal(1, q.IndexOf("a"));
        Assert.Equal(2, q.IndexOf("b"));
        Assert.Null(q.IndexOf("d"));
        Assert.Equal(new[] { new ItemQuestionExtra(4, "-", "your bare hands") }, q.Extras);
    }

    [Fact]
    public void AnOfferedItemIsAnsweredOnItsOwnLine()
    {
        var q = ItemQuestion.From(WieldWithEverything(), Pack)!;
        Assert.Equal(new ItemMenuPick(1, false), q.Answer("a"));
    }

    [Fact]
    public void AnItemLeftOutIsAnsweredThroughListEverything()
    {
        // The food ration is no likely weapon: "*" shows the whole pack, then its letter is picked.
        var q = ItemQuestion.From(WieldWithEverything(), Pack)!;
        Assert.Equal(new ItemMenuPick(5, true), q.Answer("d"));
    }

    [Fact]
    public void ListLikelyCandidatesIsNoExtra()
    {
        var menu = new MenuData(MenuHow.One, "What do you want to use or apply?", new[]
        {
            Fixtures.Obj("a", "a +1 spear (weapon in right hand)"),
            Fixtures.Head("Special"),
            Fixtures.Pick("?", "(list likely candidates)"),
        });

        var q = ItemQuestion.From(menu, Pack)!;

        Assert.Empty(q.Extras);
        Assert.Null(q.Answer("d"));
    }

    private static MenuData WieldWithEverything() => new(MenuHow.One, "What do you want to wield?", new[]
    {
        Fixtures.Head("Weapons"),
        Fixtures.Obj("a", "a +1 spear (weapon in right hand)"),
        Fixtures.Obj("b", "a +0 dagger (alternate weapon; not wielded)"),
        Fixtures.Head("Special"),
        Fixtures.Pick("-", "your bare hands"),
        Fixtures.Pick("*", "(list everything)"),
    });

    [Fact]
    public void AMenuOfManyPicksStaysADialog()
    {
        var menu = new MenuData(MenuHow.Any, "What would you like to drop?", new[] { Fixtures.Obj("a", "a +1 spear (weapon in right hand)") });
        Assert.Null(ItemQuestion.From(menu, Pack));
    }

    [Fact]
    public void ObjectsNotInThePackStayADialog()
    {
        // A floor or container list reuses letters a, b…: its names do not match the pack's.
        var menu = new MenuData(MenuHow.One, "Take what?", new[] { Fixtures.Obj("a", "a crossbow bolt") });
        Assert.Null(ItemQuestion.From(menu, Pack));
    }

    [Fact]
    public void AMenuWithoutObjectsStaysADialog()
    {
        var menu = new MenuData(MenuHow.One, "Choose which spell to cast", new[] { Fixtures.Pick("a", "force bolt") });
        Assert.Null(ItemQuestion.From(menu, Pack));
    }

    [Fact]
    public void AnExtraLineIsAnsweredOnItsOwnLine()
    {
        var q = ItemQuestion.From(WieldWithEverything(), Pack)!;
        Assert.Equal(new ItemMenuPick(4, false), q.Answer(q.Extras[0]));
    }

    [Theory]
    [InlineData("your bare hands", "Bare hands")]
    [InlineData("  your bare hands (wielded) ", "Bare hands (wielded)")]
    [InlineData("(list everything)", "List everything")]
    [InlineData("the floor", "The floor")]
    public void AnExtraLineIsLabelledWithoutItsParenthesesOrYour(string text, string label)
    {
        Assert.Equal(label, new ItemQuestionExtra(0, "-", text).Label);
    }
}
