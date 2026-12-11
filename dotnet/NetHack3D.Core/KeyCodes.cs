namespace NetHack3D.Core;

/// <summary>
/// The key codes NetHack reads, by name: the control keys the game sends and the Ctrl-/Meta-letter arithmetic.
/// Character keys that read as themselves (',', 's', 'i') stay literals.
/// </summary>
public static class KeyCodes
{
    /// <summary>What the keyboard's own keys send (Main.KeyToCommand), and what the game sends to cancel.</summary>
    public const int Backspace = 8, Enter = 13, Esc = 27;

    /// <summary>Ctrl-&lt;letter&gt; is the letter's place in the alphabet: Ctrl-A is 1.</summary>
    private const int CtrlBase = 'a' - 1;

    /// <summary>Meta-&lt;letter&gt; sets the top bit.</summary>
    private const int MetaBit = 0x80;

    /// <summary>Ctrl-P: #prevmsg, the message history.</summary>
    public const int CtrlP = 'p' - CtrlBase;

    /// <summary>Ctrl-X: #attributes, the character sheet.</summary>
    public const int CtrlX = 'x' - CtrlBase;

    /// <summary>Ctrl-&lt;letter&gt;.</summary>
    public static int Ctrl(char c) => c - CtrlBase;

    /// <summary>Meta-&lt;letter&gt;: NetHack's default keys for #pray, #chat and friends.</summary>
    public static int Meta(char c) => c | MetaBit;

    /// <summary>A key sequence as NetHack's own help writes it: ",", "M-l", "^D".</summary>
    public static string Label(IReadOnlyList<int> keys) =>
        string.Concat(keys.Select(k => k >= MetaBit ? "M-" + (char)(k & (MetaBit - 1))
            : k < ' ' ? "^" + (char)(k - 1 + 'A')
            : ((char)k).ToString()));

    /// <summary>A visible ASCII character, not space: one that can stand on a keycap.</summary>
    public static bool Printable(int key) => key is > 32 and < 127;

    /// <summary>A key as the text on its keycap: the character when Printable, else null.</summary>
    public static string? Cap(int key) => Printable(key) ? ((char)key).ToString() : null;
}
