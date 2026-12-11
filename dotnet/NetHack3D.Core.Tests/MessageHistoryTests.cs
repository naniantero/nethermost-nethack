using NetHack3D.Core;
using Xunit;

namespace NetHack3D.Core.Tests;

public class MessageHistoryTests
{
    [Fact]
    public void Lines_come_back_oldest_first_with_their_type()
    {
        var h = new MessageHistory();
        h.Add(new[] { "You hit the jackal.", "f - a scroll labeled ELBIB YLOH.", "You hear the footsteps of a guard on patrol." });

        Assert.Equal(new[]
        {
            new MessageLine("You hit the jackal.", MessageKind.Combat),
            new MessageLine("f - a scroll labeled ELBIB YLOH.", MessageKind.Item),
            new MessageLine("You hear the footsteps of a guard on patrol.", MessageKind.System),
        }, h.Lines());
    }

    [Theory]
    [InlineData("The jackal bites!", MessageKind.Combat)]
    [InlineData("You kill the newt!", MessageKind.Combat)]
    [InlineData("The grid bug is killed!", MessageKind.Combat)]
    [InlineData("You are hit by an arrow!", MessageKind.Combat)]
    [InlineData("You see here a scroll labeled ELBIB YLOH.", MessageKind.Item)]
    [InlineData("There are several objects here.", MessageKind.Item)]
    [InlineData("Things that are here:", MessageKind.Item)]
    [InlineData("You see here 3 uncursed daggers.", MessageKind.Item)]
    [InlineData("g - 3 uncursed daggers.", MessageKind.Item)]
    [InlineData("$ - 12 gold pieces.", MessageKind.Item)]
    [InlineData("You hear the footsteps of a guard on patrol.", MessageKind.System)]
    [InlineData("Hello Hero, welcome to NetHack!  You are a neutral human Valkyrie.", MessageKind.System)]
    [InlineData("There is a staircase down here.", MessageKind.System)]
    [InlineData("You feel hungry.", MessageKind.System)]
    [InlineData("You miss it.", MessageKind.Combat)]
    public void A_line_gets_its_type_from_the_text(string text, MessageKind kind)
    {
        Assert.Equal(kind, MessageHistory.KindOf(text));
    }

    [Fact]
    public void Only_the_newest_lines_are_kept()
    {
        var h = new MessageHistory(capacity: 3);
        h.Add(new[] { "one", "two" });
        h.Add(new[] { "three", "four" });

        Assert.Equal(new[] { "two", "three", "four" }, h.Lines().Select(l => l.Text));
    }

    [Fact]
    public void A_tab_shows_only_its_type_and_no_tab_shows_all()
    {
        var h = new MessageHistory();
        h.Add(new[] { "You hit the jackal.", "f - a scroll labeled FOO.", "You feel hungry.", "The jackal bites!" });

        Assert.Equal(new[] { "You hit the jackal.", "The jackal bites!" },
            h.Lines(MessageKind.Combat).Select(l => l.Text));
        Assert.Equal(4, h.Lines(null).Count);
    }
}
