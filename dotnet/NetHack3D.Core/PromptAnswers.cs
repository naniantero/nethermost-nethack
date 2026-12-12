namespace NetHack3D.Core;

/// <param name="Up">A direction ring's `<` (getdir takes up and down), beside the compass.</param>
/// <param name="Down">A direction ring's `>`.</param>
public sealed record PromptRing(
    IReadOnlyList<CommandEntry> Entries,
    string Title,
    CommandEntry? Center,
    CommandEntry? Up = null,
    CommandEntry? Down = null);

/// <summary>
/// A Command ring that answers the Core's open prompt, so touch and gamepad
/// can answer what the keyboard answers: "In what direction?" gets a compass
/// (the middle is the Hero's own Tile, Up and Down beside it), a yes/no-style prompt one entry per choice.
/// A direction prompt that lists its likely keys ("dig? [hb>]", dig.c) dims the rest: still there, as the Items
/// view dims what the Core didn't offer.
/// </summary>
public static class PromptAnswers
{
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

        int escIdx = choices.IndexOf((char)KeyCodes.Esc);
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

        if (prompt.Contains(CoreText.DirectionAsk, StringComparison.Ordinal))
        {
            string? listed = ListedKeys(prompt);
            CommandEntry Dir(string label, char key) =>
                new(label, Keys: new[] { (int)key }, Offered: listed == null || listed.Contains(key));
            var entries = TileCommands.MoveKeys.Select(m => Dir(m.Label, m.Key)).ToArray();
            return new PromptRing(entries, "Self", Dir("Self", '.'), Dir("Up", '<'), Dir("Down", '>'));
        }

        return null;
    }

    /// <summary>The keys a prompt lists at its end ("… dig? [hb>]"), or null when it lists none.</summary>
    private static string? ListedKeys(string prompt)
    {
        string p = prompt.TrimEnd();
        int open = p.LastIndexOf('[');
        return p.EndsWith(']') && open >= 0 ? p[(open + 1)..^1] : null;
    }

    private static string ShortTitle(string prompt) =>
        prompt.Length <= 14 ? prompt : "?";
}
