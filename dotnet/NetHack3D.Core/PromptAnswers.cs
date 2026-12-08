namespace NetHack3D.Core;

public sealed record PromptRing(
    IReadOnlyList<CommandEntry> Entries,
    string Title,
    CommandEntry? Center);

/// <summary>
/// A Command ring that answers the Core's open prompt, so touch and gamepad
/// can answer what the keyboard answers: "In what direction?" gets a compass
/// (the middle is the Hero's own Tile), a yes/no-style prompt one entry per choice.
/// </summary>
public static class PromptAnswers
{
    private static readonly (string Label, string Key)[] Compass =
    {
        ("N", "k"), ("NE", "u"), ("E", "l"), ("SE", "n"),
        ("S", "j"), ("SW", "b"), ("W", "h"), ("NW", "y"),
    };

    private static readonly Dictionary<char, string> Names = new()
    {
        ['y'] = "Yes",
        ['n'] = "No",
        ['q'] = "Quit",
        ['a'] = "All",
    };

    public static PromptRing? ForPrompt(Snapshot s) => ForPrompt(s.Prompt, s.Choices);

    public static PromptRing? ForPrompt(string prompt, string choices)
    {
        if (string.IsNullOrEmpty(prompt))
            return null;

        int escIdx = choices.IndexOf((char)27);
        string visible = escIdx >= 0 ? choices[..escIdx] : choices;
        if (!string.IsNullOrEmpty(visible))
        {
            var entries = new List<CommandEntry>(visible.Length);
            foreach (char c in visible)
            {
                if (c == '#') // "type a count": keyboard only
                    continue;
                string label = Names.TryGetValue(c, out var name) ? name : c.ToString();
                entries.Add(new CommandEntry(label, Keys: new[] { (int)c }));
            }
            return new PromptRing(entries, ShortTitle(prompt), null);
        }

        if (prompt.Contains("direction", StringComparison.Ordinal))
        {
            var entries = new CommandEntry[Compass.Length];
            for (int i = 0; i < Compass.Length; i++)
                entries[i] = new CommandEntry(Compass[i].Label, Keys: new[] { (int)Compass[i].Key[0] });
            var center = new CommandEntry("Self", Keys: new[] { (int)'.' });
            return new PromptRing(entries, "Self", center);
        }

        return null;
    }

    private static string ShortTitle(string prompt) =>
        prompt.Length <= 14 ? prompt : "?";
}
