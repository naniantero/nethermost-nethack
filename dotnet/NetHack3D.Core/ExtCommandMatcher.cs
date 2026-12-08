namespace NetHack3D.Core;

/// <summary>One of the Core's extended (`#`) commands, as the Bridge lists them.</summary>
public sealed record ExtCommand(string Name, string Description);

/// <summary>
/// Autocomplete for the `#` command list: what the typed text matches, and
/// what Tab completes it to.
/// </summary>
public static class ExtCommandMatcher
{
    /// <summary>Names starting with the text first, then names containing it; list order within each.</summary>
    public static IReadOnlyList<ExtCommand> Match(IEnumerable<ExtCommand> commands, string typed)
    {
        string t = typed.Trim();
        var starts = new List<ExtCommand>();
        var contains = new List<ExtCommand>();
        foreach (var c in commands)
        {
            int at = c.Name.IndexOf(t, StringComparison.OrdinalIgnoreCase);
            if (at == 0)
                starts.Add(c);
            else if (at > 0)
                contains.Add(c);
        }
        starts.AddRange(contains);
        return starts;
    }

    /// <summary>The longest start all names starting with the text share; the text itself if none start with it.</summary>
    public static string Complete(IEnumerable<ExtCommand> commands, string typed)
    {
        string t = typed.Trim();
        string? shared = null;
        foreach (var c in commands)
        {
            if (!c.Name.StartsWith(t, StringComparison.OrdinalIgnoreCase))
                continue;
            if (shared is null)
            {
                shared = c.Name;
                continue;
            }
            int n = 0;
            while (n < shared.Length && n < c.Name.Length && char.ToLowerInvariant(shared[n]) == char.ToLowerInvariant(c.Name[n]))
                n++;
            shared = shared[..n];
        }
        return shared ?? typed;
    }
}
