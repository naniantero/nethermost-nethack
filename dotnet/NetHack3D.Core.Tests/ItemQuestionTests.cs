using NetHack3D.Core;
using Xunit;

namespace NetHack3D.Core.Tests;

public class ItemQuestionTests
{
    private static InventoryItem Item(string letter, string name) =>
        new(letter, ")", 0, ")", 0, 1, "", "", name);

    private static readonly InventoryItem[] Pack =
    {
        Item("a", "a +1 spear (weapon in right hand)"),
        Item("b", "a +0 dagger (alternate weapon; not wielded)"),
        Item("d", "an uncursed food ration"),
    };

    private static MenuLine Obj(string letter, string text) => new(letter, text, true, false, ")", 0, true);
    private static MenuLine Head(string text) => new("", text, false, false, "", 0, false);
    private static MenuLine Extra(string letter, string text) => new(letter, text, true, false, "", 0, false);

    [Fact]
    public void AnItemMenuOfThePackBecomesAQuestion()
    {
        var menu = new MenuData(1, "What do you want to wield?", new[]
        {
            Head("Weapons"),
            Obj("a", "a +1 spear (weapon in right hand)"),
            Obj("b", "a +0 dagger (alternate weapon; not wielded)"),
            Head("Special"),
            Extra("-", "your bare hands"),
            Extra("*", "(list everything)"),
        });

        var q = ItemQuestion.From(menu, Pack);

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
        var menu = new MenuData(1, "What do you want to use or apply?", new[]
        {
            Obj("a", "a +1 spear (weapon in right hand)"),
            Head("Special"),
            Extra("?", "(list likely candidates)"),
        });

        var q = ItemQuestion.From(menu, Pack)!;

        Assert.Empty(q.Extras);
        Assert.Null(q.Answer("d"));
    }

    private static MenuData WieldWithEverything() => new(1, "What do you want to wield?", new[]
    {
        Head("Weapons"),
        Obj("a", "a +1 spear (weapon in right hand)"),
        Obj("b", "a +0 dagger (alternate weapon; not wielded)"),
        Head("Special"),
        Extra("-", "your bare hands"),
        Extra("*", "(list everything)"),
    });

    [Fact]
    public void AMenuOfManyPicksStaysADialog()
    {
        var menu = new MenuData(2, "What would you like to drop?", new[] { Obj("a", "a +1 spear (weapon in right hand)") });
        Assert.Null(ItemQuestion.From(menu, Pack));
    }

    [Fact]
    public void ObjectsNotInThePackStayADialog()
    {
        // A floor or container list reuses letters a, b…: its names do not match the pack's.
        var menu = new MenuData(1, "Take what?", new[] { Obj("a", "a crossbow bolt") });
        Assert.Null(ItemQuestion.From(menu, Pack));
    }

    [Fact]
    public void AMenuWithoutObjectsStaysADialog()
    {
        var menu = new MenuData(1, "Choose which spell to cast", new[] { Extra("a", "force bolt") });
        Assert.Null(ItemQuestion.From(menu, Pack));
    }
}
