namespace NetHack3D.Core.Bench;

/// <summary>
/// The bench's rules for the Core's questions, shared by the soak bot and the perf walk: what a Snapshot asks, wizard
/// mode's "Die?", and how many times in a row the same question came back.
/// </summary>
public sealed class CoreQuestion
{
    /// <summary>The same question this many times in a row, no question-free Snapshot between, means it can't be got out of.</summary>
    public const int StuckAfter = 20;

    /// <summary>Wizard mode's "Are you sure you want to die?" question: the soak bot answers yes, the perf walk no.</summary>
    public const string DiePrompt = "Die?";

    /// <summary>How the Core starts the Hero's death message ("You die..."); another creature's death reads "… dies!".</summary>
    public const string DeathLine = "You die";

    private string _last = "";

    /// <summary>How many times in a row <see cref="Last"/> has been seen; 0 after a Snapshot without a question.</summary>
    public int Repeats { get; private set; }

    /// <summary>The key of the last question seen, or "".</summary>
    public string Last => _last;

    /// <summary>True once the same question has been seen <see cref="StuckAfter"/> times in a row.</summary>
    public bool Stuck => Repeats >= StuckAfter;

    /// <summary>
    /// What <paramref name="s"/> asks, as a key two Snapshots share when they ask the same: the menu's or the prompt's
    /// text, else &lt;menu&gt;, &lt;getpos&gt; or &lt;textinput&gt; for one without text; "" when nothing is asked.
    /// </summary>
    public static string Key(Snapshot s)
    {
        string key = s.Menu?.Prompt ?? s.Prompt;
        if (key.Length > 0)
            return key;
        return s.Menu is not null ? "<menu>" : s.Getpos is not null ? "<getpos>" : s.TextInput is not null ? "<textinput>" : "";
    }

    /// <summary>True when <paramref name="s"/> waits for an answer: a menu, a getpos, a text input or a prompt.</summary>
    public static bool Asking(Snapshot s) => Key(s).Length > 0;

    /// <summary>True when <paramref name="s"/> asks wizard mode's <see cref="DiePrompt"/>.</summary>
    public static bool IsDie(Snapshot s) => s.Prompt.StartsWith(DiePrompt, StringComparison.Ordinal);

    /// <summary>True when a said <paramref name="line"/> is the Hero's own death (<see cref="DeathLine"/>).</summary>
    public static bool IsDeath(string line) => line.StartsWith(DeathLine, StringComparison.Ordinal);

    /// <summary>Counts <paramref name="s"/>'s question: one more if it is <see cref="Last"/>, else a new count (0 when nothing is asked).</summary>
    public void See(Snapshot s)
    {
        string key = Key(s);
        Repeats = key.Length > 0 && key == _last ? Repeats + 1 : key.Length > 0 ? 1 : 0;
        _last = key;
    }
}
