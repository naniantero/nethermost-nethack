using NetHack3D.Core;
using Xunit;

namespace NetHack3D.Core.Tests;

public class KeyCodesTests
{
    [Fact]
    public void ControlKeys_HaveNetHacksCodes()
    {
        Assert.Equal(8, KeyCodes.Backspace);
        Assert.Equal(13, KeyCodes.Enter);
        Assert.Equal(27, KeyCodes.Esc);
        Assert.Equal(16, KeyCodes.CtrlP);
        Assert.Equal(24, KeyCodes.CtrlX);
        Assert.Equal(KeyCodes.CtrlX, KeyCodes.Ctrl('x'));
        Assert.Equal(1, KeyCodes.Ctrl('a'));
        Assert.Equal(4, KeyCodes.Ctrl('d'));
    }

    [Fact]
    public void Meta_SetsTheHighBit() => Assert.Equal('e' + 128, KeyCodes.Meta('e'));

    [Theory]
    [InlineData(' ', false)]
    [InlineData('!', true)]
    [InlineData('a', true)]
    [InlineData('~', true)]
    [InlineData(127, false)]
    [InlineData(27, false)]
    [InlineData(0xE5, false)] // M-e
    public void Printable_IsVisibleAscii(int key, bool printable) => Assert.Equal(printable, KeyCodes.Printable(key));

    [Theory]
    [InlineData('w', "w")]
    [InlineData('#', "#")]
    [InlineData(' ', null)]
    [InlineData(27, null)]
    [InlineData(0xE5, null)] // M-e
    public void Cap_IsThePrintableKeyAsText(int key, string? cap) => Assert.Equal(cap, KeyCodes.Cap(key));

    [Theory]
    [InlineData(',', ",")]
    [InlineData('>', ">")]
    [InlineData(0xEC, "M-l")]
    [InlineData(4, "^D")]
    public void Label_AsNetHackWritesIt(int key, string label) =>
        Assert.Equal(label, KeyCodes.Label(new[] { key }));
}
