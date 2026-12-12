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
/// The on-screen keyboard a gamepad types getlin and `#` answers with. Given the question's recent answers
/// (<see cref="RecentAnswers"/>), they are a row over the keys and the cursor starts there: one press puts one in the field.
/// </summary>
public sealed class PadKeyboard
{
    private readonly IReadOnlyList<string> _recent;
    private static readonly string[] Letters = { "1234567890", "qwertyuiop", "asdfghjkl'", "zxcvbnm,.-" };
    private static readonly string[] Signs = { "1234567890", "!?@#$%&*()", "+-=/\\:;\"'_", "<>[]{}|~,." };
    /// <summary>The bottom row: wide keys, each over two columns of the rows above.</summary>
    private static readonly string[] Bottom = { "⇧", "#+=", "space", "⌫", "OK" };
    private const int Cols = 10;
    private const int KeyRows = 5;
    private int _row;
    private int _x; // the column, kept while moving up and down

    /// <summary>The keys alone, the cursor on the top letter row.</summary>
    public PadKeyboard() : this(Array.Empty<string>())
    {
    }

    /// <summary>With <paramref name="recent"/> answers (newest first) as a row over the keys, the cursor on the first.</summary>
    public PadKeyboard(IReadOnlyList<string> recent)
    {
        _recent = recent;
        _row = HasRecent ? 0 : 1; // the recent answers, else the top letter row
    }

    /// <summary>Whether <see cref="Rows"/>' first row is the recent answers.</summary>
    public bool HasRecent => _recent.Count > 0;

    private int Top => HasRecent ? 1 : 0; // the digits' row
    private int RowCount => Top + KeyRows;
    private bool OnBottom => _row == RowCount - 1;
    private bool OnRecent => HasRecent && _row == 0;
    public bool Shifted { get; private set; }
    public bool Symbols { get; private set; }
    public string HotLabel => Rows[_row][Hot.Key];

    /// <summary>The highlighted key: its row and its place in that row (as in Rows).</summary>
    public (int Row, int Key) Hot => (_row, OnBottom ? _x / 2 : OnRecent ? Math.Min(_x, _recent.Count - 1) : _x);

    /// <summary>The key labels to draw, top row first (the recent answers, if any); the last row is the wide bottom keys.</summary>
    public IReadOnlyList<IReadOnlyList<string>> Rows
    {
        get
        {
            var rows = new List<IReadOnlyList<string>>();
            if (HasRecent)
                rows.Add(_recent);
            foreach (string row in Symbols ? Signs : Letters)
                rows.Add(row.Select(c => (Shifted ? char.ToUpperInvariant(c) : c).ToString()).ToArray());
            rows.Add(Bottom.Select(b => b == "#+=" && Symbols ? "abc" : b).ToArray());
            return rows;
        }
    }

    /// <summary>Move the highlight; it wraps round every edge.</summary>
    public void Move(int dx, int dy)
    {
        _row = MapConstants.PosMod(_row + dy, RowCount);
        _x = OnBottom ? MapConstants.PosMod(_x / 2 + dx, Bottom.Length) * 2
            : OnRecent && dx != 0 ? MapConstants.PosMod(Hot.Key + dx, _recent.Count) // up or down through it keeps the column
            : MapConstants.PosMod(_x + dx, Cols);
    }

    public PadEdit Handle(PadAction action, string text) => action switch
    {
        PadAction.Delete => new(text.Length > 0 ? text[..^1] : text, false),
        PadAction.Space => new(text + " ", false),
        PadAction.Submit => new(text, true),
        PadAction.Shift => Toggle(text, shift: true),
        PadAction.Page => Toggle(text, shift: false),
        _ => Press(text),
    };

    private PadEdit Press(string text) => OnRecent ? Recall() : HotLabel switch
    {
        "space" => Handle(PadAction.Space, text),
        "⌫" => Handle(PadAction.Delete, text),
        "OK" => Handle(PadAction.Submit, text),
        "⇧" => Handle(PadAction.Shift, text),
        "#+=" or "abc" => Handle(PadAction.Page, text),
        _ => Type(text),
    };

    private PadEdit Recall()
    {
        Shifted = false;
        return new(HotLabel, false);
    }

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
