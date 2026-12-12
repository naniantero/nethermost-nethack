namespace NetHack3D.Core;

/// <summary>What a <see cref="Reply"/> sends.</summary>
public enum ReplyKind
{
    /// <summary>Its keys, in order.</summary>
    Keys,

    /// <summary>The Menu answered with its lines (none: just dismissed).</summary>
    Menu,

    /// <summary>The Character sheet opens with the window's text, and the window is dismissed.</summary>
    Sheet,
}

/// <summary>An answer to the Core's question that goes without the player: <see cref="Values"/> are keys or Menu lines.</summary>
public sealed record Reply(ReplyKind Kind, int[] Values);

/// <summary>
/// The answers we owe the Core's next questions, from what we sent: a ring entry's answers and item letter,
/// the keys after a travel, the Character sheet after Ctrl-X, and the Tile the last move aimed at. Main tells it
/// what it sends, and asks it each Snapshot (<see cref="Next"/>) before the player is asked.
/// </summary>
public sealed class PendingReplies
{
    private string _pick = "";
    private readonly Queue<Answer> _answers = new();
    private (TilePos Tile, int[] Keys)? _then;
    private bool _sheetAsked;
    private int _lastKey;

    /// <summary>The Tile the last move aimed at (key, stick, click, travel): which door said "locked".</summary>
    public TilePos? Aimed { get; private set; }

    /// <summary>The last key sent was travel's `_`: getpos's button says "Travel here".</summary>
    public bool TravelAsked => _lastKey == '_';

    /// <summary>A ring entry chosen: its answers and item letter wait for the Core's questions (an entry without them clears the last).</summary>
    public void Expect(CommandEntry e)
    {
        _pick = e.Pick ?? "";
        _answers.Clear();
        if (e.Answers != null)
        {
            foreach (var a in e.Answers)
                _answers.Enqueue(a);
        }
    }

    /// <summary>A travel to `to` sent; `then` (if any) are the keys to send on arriving.</summary>
    public void Travel(TilePos to, int[]? then)
    {
        Aimed = to;
        if (then != null)
            _then = (to, then);
    }

    /// <summary>The Items view answered "list everything": its letter is picked from the full list that comes next.</summary>
    public void PickAgain(string letter) => _pick = letter;

    /// <summary>
    /// A click on Tile t sent, with the Snapshot it answers. On the map (no window, question or getpos), a Tile beside
    /// the Hero owes its direction: cmd.c `domouseaction` turns a click on a closed or locked door there into `doopen`
    /// or `dokick`, which ask "In what direction?", and the click already named it. A click is a new Command: a ring
    /// entry's answers still waiting go.
    /// </summary>
    public void Clicked(Snapshot? s, TilePos t)
    {
        Aimed = t;
        _answers.Clear();
        if (s is { Menu: null, Getpos: null, TextInput: null, Prompt.Length: 0 }
            && TileCommands.KeyOf(t - s.Hero) is char key)
            _answers.Enqueue(new Answer(CoreText.DirectionAsk, key));
    }

    /// <summary>A key sent, with the Snapshot it answers: a move key with no window open (or a direction asked) aims.</summary>
    public void Sent(Snapshot? s, int key)
    {
        if (s is { Menu: null } && (s.Prompt.Length == 0 || s.Prompt.Contains(CoreText.DirectionAsk, StringComparison.Ordinal)))
            Aimed = TileCommands.Step(key) is { } step ? s.Hero + step : null;
        _lastKey = key;
        _sheetAsked = key == KeyCodes.CtrlX;
    }

    /// <summary>
    /// The reply this Snapshot's question gets without the player, or null: in order, a ring entry's next answer,
    /// its item letter's line, the keys after a travel, the Character sheet, and the "Things that are here" window
    /// when the Here panel (<paramref name="hereRows"/> rows) lists them all. Each but the answers is spent on the
    /// Snapshot that reaches it.
    /// </summary>
    public Reply? Next(Snapshot s, int hereRows) =>
        AnswerNext(s) ?? PickItem(s) ?? AfterTravel(s) ?? OpenSheet(s) ?? SkipHereList(s, hereRows);

    /// <summary>A new game: nothing pending.</summary>
    public void Clear()
    {
        _pick = "";
        _answers.Clear();
        _then = null;
        _sheetAsked = false;
        _lastKey = 0;
        Aimed = null;
    }

    // The next of a ring entry's answers, when the Core asks its question; any other question (a "Lock it?" on a
    // door unlocked some other way) or none ends them, and the player answers. A Menu lets them wait.
    private Reply? AnswerNext(Snapshot s)
    {
        if (_answers.Count == 0 || s.Menu != null)
            return null;
        if (s.Prompt.Length == 0 || s.TextInput != null || s.Getpos != null
            || !s.Prompt.Contains(_answers.Peek().Ask, StringComparison.Ordinal))
        {
            _answers.Clear();
            return null;
        }
        return new Reply(ReplyKind.Keys, new[] { _answers.Dequeue().Key });
    }

    private Reply? PickItem(Snapshot s)
    {
        string letter = _pick;
        _pick = "";
        if (s.Menu == null || ItemMenuPick.For(s.Menu, letter) is not { } pick)
            return null;
        if (pick.Again)
            _pick = letter; // the full list comes next, with "?" in place of "*": no loop
        return new Reply(ReplyKind.Menu, new[] { pick.Index });
    }

    private Reply? AfterTravel(Snapshot s)
    {
        var then = _then;
        _then = null;
        if (then == null || s.Hero != then.Value.Tile || s.Prompt.Length > 0 || s.Menu != null)
            return null;
        return new Reply(ReplyKind.Keys, then.Value.Keys);
    }

    // The Core's Ctrl-X window, after our Ctrl-X: shown as the Character sheet and answered at once, so the Core
    // does not wait while the sheet is open.
    private Reply? OpenSheet(Snapshot s)
    {
        bool asked = _sheetAsked;
        _sheetAsked = false;
        if (!asked || s.Menu == null || !CharacterSheet.IsAttributesText(s.Menu))
            return null;
        return new Reply(ReplyKind.Sheet, Array.Empty<int>());
    }

    // The Core's "Things that are here:" window when the Here panel already lists them all: answered at once, the
    // panel is enough (developer's choice 2026-12-10).
    private static Reply? SkipHereList(Snapshot s, int hereRows)
    {
        if (s.Menu == null || !HereActions.PanelListsWindow(s.Menu, s, hereRows))
            return null;
        return new Reply(ReplyKind.Menu, Array.Empty<int>());
    }
}
