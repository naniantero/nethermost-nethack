namespace NetHack3D.Core;

/// <summary>What a pad button does on the on-screen keyboard (D-pad moves; see Move).</summary>
public enum PadAction
{
    Press,  // A: the highlighted key
    Delete, // X: the last letter
    Space,  // Y
    Submit, // Start: answer with the text
    Shift,  // LT: the next letter in capitals
    Page,   // letters or signs
}

/// <summary>The text after a pad action, and whether it answers the prompt.</summary>
public readonly record struct PadEdit(string Text, bool Submit);

/// <summary>
/// The on-screen keyboard a gamepad types getlin and `#` answers with.
/// </summary>
public sealed class PadKeyboard
{
    private static readonly string[] Letters = { "1234567890", "qwertyuiop", "asdfghjkl'", "zxcvbnm,.-" };
    private static readonly string[] Signs = { "1234567890", "!?@#$%&*()", "+-=/\\:;\"'_", "<>[]{}|~,." };
    /// <summary>The bottom row: wide keys, each over two columns of the rows above.</summary>
    private static readonly string[] Bottom = { "⇧", "#+=", "space", "⌫", "OK" };
    private const int Cols = 10;
    private const int RowCount = 5;
    private int _row = 1;
    private int _x; // the column, kept while moving up and down

    private bool OnBottom => _row == RowCount - 1;
    public bool Shifted { get; private set; }
    public bool Symbols { get; private set; }
    public string HotLabel => Rows[_row][Hot.Key];

    /// <summary>The highlighted key: its row and its place in that row (as in Rows).</summary>
    public (int Row, int Key) Hot => (_row, OnBottom ? _x / 2 : _x);

    /// <summary>The key labels to draw, top row first; the last row is the wide bottom keys.</summary>
    public IReadOnlyList<IReadOnlyList<string>> Rows
    {
        get
        {
            var rows = new List<IReadOnlyList<string>>();
            foreach (string row in Symbols ? Signs : Letters)
                rows.Add(row.Select(c => (Shifted ? char.ToUpperInvariant(c) : c).ToString()).ToArray());
            rows.Add(Bottom.Select(b => b == "#+=" && Symbols ? "abc" : b).ToArray());
            return rows;
        }
    }

    /// <summary>Move the highlight; it wraps round every edge.</summary>
    public void Move(int dx, int dy)
    {
        _row = Mod(_row + dy, RowCount);
        _x = OnBottom ? Mod(_x / 2 + dx, Bottom.Length) * 2 : Mod(_x + dx, Cols);
    }

    private static int Mod(int a, int n) => ((a % n) + n) % n;

    public PadEdit Handle(PadAction action, string text) => action switch
    {
        PadAction.Delete => new(text.Length > 0 ? text[..^1] : text, false),
        PadAction.Space => new(text + " ", false),
        PadAction.Submit => new(text, true),
        PadAction.Shift => Toggle(text, shift: true),
        PadAction.Page => Toggle(text, shift: false),
        _ => Press(text),
    };

    private PadEdit Press(string text) => HotLabel switch
    {
        "space" => Handle(PadAction.Space, text),
        "⌫" => Handle(PadAction.Delete, text),
        "OK" => Handle(PadAction.Submit, text),
        "⇧" => Handle(PadAction.Shift, text),
        "#+=" or "abc" => Handle(PadAction.Page, text),
        _ => Type(text),
    };

    private PadEdit Type(string text)
    {
        string key = HotLabel;
        Shifted = false;
        return new(text + key, false);
    }

    private PadEdit Toggle(string text, bool shift)
    {
        if (shift)
            Shifted = !Shifted;
        else
            Symbols = !Symbols;
        return new(text, false);
    }
}
