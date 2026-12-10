using NetHack3D.Core;
using Xunit;

namespace NetHack3D.Core.Tests;

public class SkillAdvanceTests
{
    private static Snapshot With(params string[] messages) => new() { Messages = messages };

    private static Snapshot WithMenu(string prompt) =>
        new() { Menu = new MenuData(1, prompt, Array.Empty<MenuLine>()) };

    [Fact]
    public void NothingToRaise_AtFirst()
    {
        Assert.False(new SkillAdvance().Ready);
    }

    [Theory]
    [InlineData("You feel more confident in your weapon skills.")]
    [InlineData("You feel more confident in your spell casting skills.")]
    [InlineData("You feel more confident in your fighting skills.")]
    [InlineData("You feel more confident in your skills.")]
    public void ConfidentMessage_MakesASkillReady(string message)
    {
        var skills = new SkillAdvance();
        skills.Note(With("You hit the jackal!", message));
        Assert.True(skills.Ready);
    }

    [Fact]
    public void Raising_TheLastOne_EndsIt()
    {
        var skills = new SkillAdvance();
        skills.Note(With("You feel more confident in your weapon skills."));
        skills.Note(With("You are now more skilled in long sword."));
        Assert.False(skills.Ready);
    }

    [Fact]
    public void Raising_OneOfSeveral_KeepsIt()
    {
        var skills = new SkillAdvance();
        skills.Note(With("You feel more confident in your weapon skills."));
        skills.Note(With("You are now most skilled in dagger.", "You feel you could be more dangerous!"));
        Assert.True(skills.Ready);
    }

    [Theory]
    [InlineData("Current skills:")]
    [InlineData("Current skills:  (0 slots available)")] // debug mode adds the slots
    public void EnhanceMenu_WithNothingToPick_EndsIt(string prompt)
    {
        var skills = new SkillAdvance();
        skills.Note(With("You feel more confident in your weapon skills."));
        skills.Note(WithMenu(prompt));
        Assert.False(skills.Ready);
    }

    [Fact]
    public void EnhanceMenu_Escaped_KeepsIt()
    {
        var skills = new SkillAdvance();
        skills.Note(With("You feel more confident in your weapon skills."));
        skills.Note(WithMenu("Pick a skill to advance:"));
        skills.Note(With());
        Assert.True(skills.Ready);
    }

    [Fact]
    public void NewGame_Forgets()
    {
        var skills = new SkillAdvance();
        skills.Note(With("You feel more confident in your weapon skills."));
        skills.Clear();
        Assert.False(skills.Ready);
    }
}
