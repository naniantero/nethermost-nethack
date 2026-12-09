using NetHack3D.Core;
using Xunit;

namespace NetHack3D.Core.Tests;

public class PadKeyboardTests
{
    [Fact]
    public void Pressing_types_the_highlighted_key_at_the_end()
    {
        var k = new PadKeyboard();
        Assert.Equal("q", k.HotLabel);
        k.Move(2, 0);
        Assert.Equal(new PadEdit("Elbe", false), k.Handle(PadAction.Press, "Elb"));
    }

    [Fact]
    public void Moving_wraps_round_the_edges_and_down_onto_the_wide_bottom_keys()
    {
        var k = new PadKeyboard();
        k.Move(-1, 0);
        Assert.Equal("p", k.HotLabel);
        k.Move(0, -3);
        Assert.Equal("-", k.HotLabel); // up past the digits and the bottom keys, round to the last letter row
        k.Move(0, 1);
        Assert.Equal("OK", k.HotLabel); // the bottom keys each span two columns
        k.Move(1, 0);
        Assert.Equal("⇧", k.HotLabel);
        k.Move(1, 0);
        Assert.Equal("#+=", k.HotLabel);
        k.Move(0, 1);
        Assert.Equal("3", k.HotLabel); // the column is kept: #+= spans 2..3, back up at its left
    }

    [Fact]
    public void Delete_space_and_ok_work_from_their_buttons_and_their_keys()
    {
        var k = new PadKeyboard();
        Assert.Equal(new PadEdit("Elber", false), k.Handle(PadAction.Delete, "Elbere"));
        Assert.Equal(new PadEdit("", false), k.Handle(PadAction.Delete, ""));
        Assert.Equal(new PadEdit("a ", false), k.Handle(PadAction.Space, "a"));
        Assert.Equal(new PadEdit("a", true), k.Handle(PadAction.Submit, "a"));

        k.Move(0, 3); // bottom row, ⇧
        k.Move(2, 0);
        Assert.Equal(new PadEdit("a ", false), k.Handle(PadAction.Press, "a"));
        k.Move(1, 0);
        Assert.Equal(new PadEdit("", false), k.Handle(PadAction.Press, "a"));
        k.Move(1, 0);
        Assert.Equal(new PadEdit("a", true), k.Handle(PadAction.Press, "a"));
    }

    [Fact]
    public void Shift_capitalises_the_next_letter_only()
    {
        var k = new PadKeyboard();
        k.Move(2, 0); // e
        k.Handle(PadAction.Shift, "");
        Assert.True(k.Shifted);
        Assert.Equal("E", k.HotLabel);
        Assert.Equal("E", k.Handle(PadAction.Press, "").Text);
        Assert.False(k.Shifted);
        Assert.Equal("Ee", k.Handle(PadAction.Press, "E").Text);

        k.Move(0, 3);
        k.Move(-1, 0); // the ⇧ key works like LT
        k.Handle(PadAction.Press, "");
        Assert.True(k.Shifted);
        k.Handle(PadAction.Press, "");
        Assert.False(k.Shifted); // pressed again: off
    }

    [Fact]
    public void The_symbol_page_swaps_the_letters_for_signs()
    {
        var k = new PadKeyboard();
        Assert.Equal("qwertyuiop", string.Concat(k.Rows[1]));
        k.Move(1, 3); // #+=
        k.Handle(PadAction.Press, "");
        Assert.True(k.Symbols);
        Assert.Equal("abc", k.HotLabel);
        Assert.Equal("1234567890", string.Concat(k.Rows[0]));
        Assert.Equal("!?@#$%&*()", string.Concat(k.Rows[1]));
        k.Move(-1, -3); // ?
        Assert.Equal("!?", k.Handle(PadAction.Press, "!").Text);
        k.Handle(PadAction.Page, "");
        Assert.False(k.Symbols);
    }
}
