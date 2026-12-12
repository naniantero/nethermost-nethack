using NetHack3D.Core.Testers;
using Xunit;

namespace NetHack3D.Core.Tests;

public class AgentKeysTests
{
    [Fact]
    public void Parse_LowerLetter() => Assert.Equal(new KeySpec(null, 's'), AgentKeys.Parse("s"));

    [Fact]
    public void Parse_UpperLetterIsShift() => Assert.Equal(new KeySpec(null, 'S', Shift: true), AgentKeys.Parse("S"));

    [Fact]
    public void Parse_ShiftLetterTypesTheCapital() =>
        Assert.Equal(new KeySpec(null, 'L', Shift: true), AgentKeys.Parse("shift+l"));

    [Fact]
    public void Parse_Ctrl() => Assert.Equal(new KeySpec(null, 'd', Ctrl: true), AgentKeys.Parse("ctrl+d"));

    [Fact]
    public void Parse_Punctuation() => Assert.Equal(new KeySpec(null, '<'), AgentKeys.Parse("<"));

    [Fact]
    public void Parse_NamedKeys()
    {
        Assert.Equal(new KeySpec("Escape", '\0'), AgentKeys.Parse("Esc"));
        Assert.Equal(new KeySpec("Enter", '\0'), AgentKeys.Parse("enter"));
        Assert.Equal(new KeySpec("Tab", '\0', Shift: true), AgentKeys.Parse("shift+Tab"));
        Assert.Equal(new KeySpec("F1", '\0'), AgentKeys.Parse("F1"));
        Assert.Equal(new KeySpec("Up", '\0'), AgentKeys.Parse("Up"));
        Assert.Equal(new KeySpec("Space", ' '), AgentKeys.Parse("Space"));
    }

    [Fact]
    public void Parse_UnknownIsNull()
    {
        Assert.Null(AgentKeys.Parse("Hyper"));
        Assert.Null(AgentKeys.Parse(""));
    }

    [Fact]
    public void Stick_Directions()
    {
        Assert.Equal((0f, -1f), AgentKeys.Stick("N"));
        var se = AgentKeys.Stick("SE")!.Value;
        Assert.InRange(se.X, 0.707f, 0.708f);
        Assert.InRange(se.Y, 0.707f, 0.708f);
        Assert.Null(AgentKeys.Stick("up"));
    }
}
