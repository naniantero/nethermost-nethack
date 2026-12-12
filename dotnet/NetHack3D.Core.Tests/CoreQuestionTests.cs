using NetHack3D.Core.Bench;
using Xunit;

namespace NetHack3D.Core.Tests;

public class CoreQuestionTests
{
    private static Snapshot Ask(string prompt = "", MenuData? menu = null, TextInputRequest? text = null, TilePos? getpos = null) =>
        new() { Prompt = prompt, Menu = menu, TextInput = text, Getpos = getpos };

    private static MenuData Menu(string prompt) => new(MenuHow.One, prompt, new[] { Fixtures.Pick("a", "x") });

    private static TextInputRequest Text(string prompt) => new("getlin", prompt, Array.Empty<ExtCommand>());

    [Fact]
    public void KeyIsTheTextOrTheKindOfQuestion()
    {
        Assert.Equal("", CoreQuestion.Key(Ask()));
        Assert.Equal("What now?", CoreQuestion.Key(Ask("What now?")));
        Assert.Equal("Pick one", CoreQuestion.Key(Ask("ignored", menu: Menu("Pick one"))));
        Assert.Equal("<menu>", CoreQuestion.Key(Ask(menu: Menu(""))));
        Assert.Equal("<getpos>", CoreQuestion.Key(Ask(getpos: new TilePos(1, 1))));
        Assert.Equal("<textinput>", CoreQuestion.Key(Ask(text: Text("To what level?"))));
    }

    [Fact]
    public void AskingWhenAnyQuestionIsOpen()
    {
        Assert.False(CoreQuestion.Asking(Ask()));
        Assert.True(CoreQuestion.Asking(Ask("Really attack?")));
        Assert.True(CoreQuestion.Asking(Ask(menu: Menu(""))));
        Assert.True(CoreQuestion.Asking(Ask(text: Text(""))));
        Assert.True(CoreQuestion.Asking(Ask(getpos: new TilePos(1, 1))));
    }

    [Fact]
    public void DieIsWizardModesQuestion()
    {
        Assert.True(CoreQuestion.IsDie(Ask("Die? [yn] (n)")));
        Assert.False(CoreQuestion.IsDie(Ask("Really step onto that land mine?")));
        Assert.False(CoreQuestion.IsDie(Ask()));
    }

    [Fact]
    public void DeathIsTheHerosOwnLine()
    {
        Assert.True(CoreQuestion.IsDeath("You die..."));
        Assert.False(CoreQuestion.IsDeath("The soldier dies!"));
        Assert.False(CoreQuestion.IsDeath("You kill the soldier! The soldier dies."));
        Assert.False(CoreQuestion.IsDeath("Your kitten dies!"));
    }

    [Fact]
    public void SameQuestionInARowIsStuck()
    {
        var q = new CoreQuestion();
        for (int i = 0; i < CoreQuestion.StuckAfter - 1; i++) q.See(Ask("What now?"));
        Assert.False(q.Stuck);
        q.See(Ask("What now?"));
        Assert.True(q.Stuck);
        Assert.Equal(CoreQuestion.StuckAfter, q.Repeats);
        Assert.Equal("What now?", q.Last);
    }

    [Fact]
    public void AnotherQuestionOrNoneStartsANewCount()
    {
        var q = new CoreQuestion();
        for (int i = 0; i < CoreQuestion.StuckAfter - 1; i++) q.See(Ask("What now?"));
        q.See(Ask("Other?"));
        Assert.Equal(1, q.Repeats);
        q.See(Ask());
        Assert.Equal(0, q.Repeats);
        Assert.Equal("", q.Last);
        q.See(Ask("What now?"));
        Assert.Equal(1, q.Repeats);
    }
}
