using NetHack3D.Core;
using Xunit;

namespace NetHack3D.Core.Tests;

/// <summary>Agent-tester issue 47: last turn's log lines read as earlier, whether this turn spoke or not.</summary>
public class LogPressesTests
{
    private static Snapshot At(int turn, params string[] messages) =>
        new() { Status = new Dictionary<string, string> { [StatusLine.TurnKey] = turn.ToString() }, Messages = messages };

    [Fact]
    public void Lines_or_a_new_turn_start_a_press_a_silent_Snapshot_in_the_same_turn_does_not()
    {
        var p = new LogPresses();
        Assert.True(p.NewPress(At(7, "With great effort you move the boulder.")));
        Assert.False(p.NewPress(At(7))); // a prompt in the same turn
        Assert.True(p.NewPress(At(8))); // a step that says nothing
        Assert.True(p.NewPress(At(8, "You see here a dagger.")));
    }

    [Fact]
    public void Clear_forgets_the_turn()
    {
        var p = new LogPresses();
        p.NewPress(At(0));
        Assert.False(p.NewPress(At(0)));
        p.NewPress(At(5));
        p.Clear();
        Assert.True(p.NewPress(At(5)));
    }
}
