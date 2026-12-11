namespace NetHack3D.Core;

/// <summary>
/// Which Command a key press sends: arrows, Home/End/PgUp/PgDn and the keypad move (Shift: run), Esc, Enter
/// and Backspace stand for themselves, Ctrl with a letter is that control key, else the typed character. Pure:
/// Main hands it Godot's key code and character.
/// </summary>
public static class KeyMap
{
    /// <summary>
    /// Godot's key codes (its Key enum, as Godot's core/os/keyboard.h builds them: Special | n) for the keys with a
    /// meaning here; a letter's code is its ASCII capital. Public for the ring suite's pin against Godot and the Core tests.
    /// </summary>
    public const long Special = 1 << 22;
    public const long Escape = Special | 0x01, Backspace = Special | 0x04, Enter = Special | 0x05, KpEnter = Special | 0x06;
    public const long Home = Special | 0x0D, End = Special | 0x0E, Left = Special | 0x0F, Up = Special | 0x10;
    public const long Right = Special | 0x11, Down = Special | 0x12, PageUp = Special | 0x13, PageDown = Special | 0x14;
    public const long Kp1 = Special | 0x87, Kp2 = Special | 0x88, Kp3 = Special | 0x89, Kp4 = Special | 0x8A;
    public const long Kp5 = Special | 0x8B, Kp6 = Special | 0x8C, Kp7 = Special | 0x8D, Kp8 = Special | 0x8E, Kp9 = Special | 0x8F;

    private static readonly Dictionary<long, char> Moves = new()
    {
        [Left] = 'h', [Down] = 'j', [Up] = 'k', [Right] = 'l',
        [Home] = 'y', [PageUp] = 'u', [End] = 'b', [PageDown] = 'n',
        [Kp4] = 'h', [Kp2] = 'j', [Kp8] = 'k', [Kp6] = 'l',
        [Kp7] = 'y', [Kp9] = 'u', [Kp1] = 'b', [Kp3] = 'n', [Kp5] = '.',
    };

    /// <summary>The Command key for a press of <paramref name="keycode"/> typing <paramref name="unicode"/>; 0: none.</summary>
    public static int Command(long keycode, long unicode, bool shift, bool ctrl)
    {
        if (Moves.TryGetValue(keycode, out char d))
            return shift ? char.ToUpperInvariant(d) : d;
        switch (keycode)
        {
            case Escape: return KeyCodes.Esc;
            case Enter:
            case KpEnter: return KeyCodes.Enter;
            case Backspace: return KeyCodes.Backspace;
        }
        if (ctrl && keycode >= 'A' && keycode <= 'Z')
            return KeyCodes.Ctrl(char.ToLowerInvariant((char)keycode));
        if (unicode > 0 && unicode < 128)
            return (int)unicode;
        return 0;
    }
}
