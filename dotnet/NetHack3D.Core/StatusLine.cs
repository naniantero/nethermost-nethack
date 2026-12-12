using System.Text.RegularExpressions;

namespace NetHack3D.Core;

/// <summary>
/// Reading the Core's status line (<see cref="Snapshot.Status"/>, keyed as the Bridge names the fields: "ene", "ac", "gold"…):
/// a field's value without its prefix, its number, the Hero's Pw.
/// </summary>
public static class StatusLine
{
    /// <summary>The key of the Core's turn count ("T:123"), shown with the time option.</summary>
    private const string TurnKey = "time";

    /// <summary>The key of the Core's level ("Dlvl:6", "Home 1").</summary>
    private const string LevelKey = "leveldesc";

    private static readonly Regex FirstNumber = new(@"-?\d+", RegexOptions.Compiled);

    /// <summary>A status field without its "St:" style prefix: "AC:-3" → "-3".</summary>
    private static string Value(string field)
    {
        int colon = field.IndexOf(':');
        return (colon >= 0 ? field[(colon + 1)..] : field).Trim();
    }

    /// <summary>Field <paramref name="key"/> without its "AC:" style prefix; "" when the status has no such field.</summary>
    public static string Field(Snapshot s, string key) =>
        s.Status.TryGetValue(key, out var v) ? Value(v) : "";

    /// <summary>The number in field <paramref name="key"/>: "HP:9" → 9, "(16)" → 16, "" or no field → 0.</summary>
    public static int Number(Snapshot s, string key)
    {
        if (!s.Status.TryGetValue(key, out var field))
            return 0;
        var m = FirstNumber.Match(field);
        return m.Success && int.TryParse(m.Value, out int v) ? v : 0;
    }

    /// <summary>The Level as the status line names it ("Dlvl 6", "Home 1"); "Dlvl" and the depth when it has no such field.</summary>
    public static string Level(Snapshot s) =>
        s.Status.TryGetValue(LevelKey, out var v) && v != "" ? v.Replace(":", " ") : $"Dlvl {s.Depth}";

    /// <summary>The level under a "Dlvl" caption: "6" for "Dlvl:6", the Core's words elsewhere ("Home 1"); the depth when the status has no such field.</summary>
    public static string LevelFigure(Snapshot s) => Field(s, LevelKey) is { Length: > 0 } v ? v : s.Depth.ToString();

    /// <summary>The Core's turn count now; 0 when the status has none.</summary>
    public static int Turn(Snapshot s) => Number(s, TurnKey);

    /// <summary>The Hero's Pw now.</summary>
    public static int Pw(Snapshot s) => Number(s, "ene");
}
