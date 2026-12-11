using NetHack3D.Core;
using Xunit;

namespace NetHack3D.Core.Tests;

public class KeyMapTests
{
    [Theory]
    [InlineData(KeyMap.Left, 'h')]
    [InlineData(KeyMap.Down, 'j')]
    [InlineData(KeyMap.Up, 'k')]
    [InlineData(KeyMap.Right, 'l')]
    [InlineData(KeyMap.Home, 'y')]
    [InlineData(KeyMap.PageUp, 'u')]
    [InlineData(KeyMap.End, 'b')]
    [InlineData(KeyMap.PageDown, 'n')]
    [InlineData(KeyMap.Kp1, 'b')]
    [InlineData(KeyMap.Kp2, 'j')]
    [InlineData(KeyMap.Kp3, 'n')]
    [InlineData(KeyMap.Kp4, 'h')]
    [InlineData(KeyMap.Kp5, '.')]
    [InlineData(KeyMap.Kp6, 'l')]
    [InlineData(KeyMap.Kp7, 'y')]
    [InlineData(KeyMap.Kp8, 'k')]
    [InlineData(KeyMap.Kp9, 'u')]
    public void Arrows_and_the_keypad_move_and_with_Shift_run(long key, char move)
    {
        Assert.Equal(move, KeyMap.Command(key, 0, shift: false, ctrl: false));
        Assert.Equal(char.ToUpperInvariant(move), KeyMap.Command(key, 0, shift: true, ctrl: true));
    }

    [Fact]
    public void Esc_Enter_and_Backspace_stand_for_themselves()
    {
        Assert.Equal(KeyCodes.Esc, KeyMap.Command(KeyMap.Escape, 0, false, false));
        Assert.Equal(KeyCodes.Enter, KeyMap.Command(KeyMap.Enter, 0, false, false));
        Assert.Equal(KeyCodes.Enter, KeyMap.Command(KeyMap.KpEnter, 0, false, false));
        Assert.Equal(KeyCodes.Backspace, KeyMap.Command(KeyMap.Backspace, 0, false, true));
    }

    [Fact]
    public void Ctrl_with_a_letter_is_that_control_key_else_the_typed_character()
    {
        Assert.Equal(KeyCodes.CtrlX, KeyMap.Command('X', 'x', shift: false, ctrl: true));
        Assert.Equal(KeyCodes.Ctrl('a'), KeyMap.Command('A', 0, shift: true, ctrl: true));
        Assert.Equal('x', KeyMap.Command('X', 'x', shift: false, ctrl: false));
        Assert.Equal('X', KeyMap.Command('X', 'X', shift: true, ctrl: false));
        Assert.Equal('>', KeyMap.Command('.', '>', shift: true, ctrl: false));
        Assert.Equal('1', KeyMap.Command('1', '1', shift: false, ctrl: true)); // not a letter: what it types
    }

    [Fact]
    public void A_key_typing_nothing_or_past_ASCII_sends_nothing()
    {
        Assert.Equal(0, KeyMap.Command(KeyMap.Special | 0x1C, 0, false, false)); // F1
        Assert.Equal(0, KeyMap.Command('A', 'ä', false, false));
        Assert.Equal(0, KeyMap.Command('@', 0, false, true));
        Assert.Equal(0, KeyMap.Command('[', 0, false, true));
    }
}
