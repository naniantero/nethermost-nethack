using NetHack3D.Core;
using Xunit;

namespace NetHack3D.Core.Tests;

public class CommandsTests
{
    public static TheoryData<CommandEntry, string, string> All => new()
    {
        { Commands.Enhance, "Enhance", "M-e" },
        { Commands.PickUp, "Pick up", "," },
        { Commands.GoDown, "Go down", ">" },
        { Commands.GoUp, "Go up", "<" },
        { Commands.Loot, "Loot", "M-l" },
        { Commands.Offer, "Offer", "M-o" },
        { Commands.Sit, "Sit", "M-s" },
        { Commands.Kick, "Kick", "^D" },
        { Commands.Cast, "Cast", "Z" },
        { Commands.Quaff, "Quaff", "q" },
        { Commands.Fire, "Fire", "f" },
        { Commands.Search, "Search", "s" },
    };

    [Theory]
    [MemberData(nameof(All))]
    public void EachCommand_ItsLabelAndKeys(CommandEntry e, string label, string keys)
    {
        Assert.Equal(label, e.Label);
        Assert.Equal(keys, KeyCodes.Label(e.Keys!));
    }

    [Fact]
    public void Toward_AddsTheDirection()
    {
        var kick = Commands.Toward(Commands.Kick, "l");
        Assert.Equal("Kick", kick.Label);
        Assert.Equal(new[] { KeyCodes.Ctrl('d'), 'l' }, kick.Keys);
        Assert.Equal(new[] { KeyCodes.Ctrl('d') }, Commands.Kick.Keys); // the shared entry keeps its own key
    }
}
