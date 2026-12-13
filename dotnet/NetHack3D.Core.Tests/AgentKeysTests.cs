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

    [Theory]
    [InlineData("key", false)]
    [InlineData("pad", false)]
    [InlineData("stick", false)]
    [InlineData("pad,stick", false)] // a button or trigger held while the stick is pushed
    [InlineData("key,pad", true)]
    [InlineData("key,stick", true)]
    [InlineData("zoom", false)]
    [InlineData("zoom,key", true)]
    [InlineData("zoom,pad", true)]
    [InlineData("zoom,stick", true)]
    public void TooMany_AKeyGoesAlone(string named, bool tooMany) =>
        Assert.Equal(tooMany, AgentKeys.TooMany(k => named.Split(',').Contains(k)));

    [Fact]
    public void Zoom_ReadsOutAndIn()
    {
        Assert.Equal(1, AgentKeys.Zoom("out"));
        Assert.Equal(-1, AgentKeys.Zoom("In"));
        Assert.Null(AgentKeys.Zoom("back"));
    }
}
