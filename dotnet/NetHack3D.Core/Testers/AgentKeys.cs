namespace NetHack3D.Core.Testers;

/// <summary>
/// A key an agent tester asked for: a named key (<see cref="Named"/>, Godot's key name) or a character (<see cref="Char"/>),
/// with its modifiers.
/// </summary>
public sealed record KeySpec(string? Named, char Char, bool Ctrl = false, bool Shift = false, bool Meta = false);

/// <summary>Reads the agent port's key, stick and zoom words: "s", "S", "ctrl+d", "Esc", "shift+Tab"; "N".."NW"; "out", "in".</summary>
public static class AgentKeys
{
    /// <summary>The refusal of a press that <see cref="TooMany"/> finds.</summary>
    public const string OnePress = "Press a key, a pad button, the stick or a zoom; only a pad button can go with the stick (held while it is pushed).";

    /// <summary>
    /// Whether a press (its arguments "key", "pad", "stick", "zoom") names more than it can: a key or a zoom with anything
    /// else. A pad button with the stick is held while the stick is pushed (the right trigger's run).
    /// </summary>
    public static bool TooMany(Func<string, bool> names) =>
        (names("key") || names("zoom")) && (names("pad") || names("stick") || (names("key") && names("zoom")));

    /// <summary>A zoom word: +1 for "out" (the camera pulls back), -1 for "in", null for anything else.</summary>
    public static int? Zoom(string word) =>
        word.Equals("out", StringComparison.OrdinalIgnoreCase) ? 1
        : word.Equals("in", StringComparison.OrdinalIgnoreCase) ? -1 : null;

    private static readonly Dictionary<string, string> Names = new(StringComparer.OrdinalIgnoreCase)
    {
        ["Esc"] = "Escape", ["Escape"] = "Escape", ["Enter"] = "Enter", ["Return"] = "Enter", ["Tab"] = "Tab",
        ["Up"] = "Up", ["Down"] = "Down", ["Left"] = "Left", ["Right"] = "Right", ["Backspace"] = "Backspace",
        ["Delete"] = "Delete", ["Home"] = "Home", ["End"] = "End", ["PageUp"] = "PageUp", ["PageDown"] = "PageDown",
        ["Space"] = "Space",
    };

    /// <summary>The key, or null for a word that names none.</summary>
    public static KeySpec? Parse(string text)
    {
        if (string.IsNullOrEmpty(text)) return null;
        bool ctrl = false, shift = false, meta = false;
        var parts = text.Length > 1 ? text.Split('+') : new[] { text };
        if (parts.Length > 1 && parts[^1] == "") parts = parts[..^2].Append("+").ToArray(); // "ctrl++"
        foreach (var mod in parts[..^1])
        {
            switch (mod.ToLowerInvariant())
            {
                case "ctrl": ctrl = true; break;
                case "shift": shift = true; break;
                case "cmd" or "meta": meta = true; break;
                default: return null;
            }
        }
        var key = parts[^1];
        if (key.Length == 1)
        {
            char c = key[0];
            if (c < ' ' || c > '~') return null;
            if (shift && !ctrl) c = char.ToUpperInvariant(c); // a keyboard types L for Shift+l; Ctrl+Shift+d is still ^D
            return new KeySpec(null, c, ctrl, shift || char.IsUpper(c), meta);
        }
        if (Names.TryGetValue(key, out var named)) return new KeySpec(named, named == "Space" ? ' ' : '\0', ctrl, shift, meta);
        if (key.Length is 2 or 3 && (key[0] is 'F' or 'f') && int.TryParse(key[1..], out int f) && f is >= 1 and <= 12)
            return new KeySpec("F" + f, '\0', ctrl, shift, meta);
        return null;
    }

    /// <summary>A full stick push for a compass word (<see cref="TileCommands.MoveKeys"/>' N, NE, … NW), y down as on a pad; null for anything else.</summary>
    public static (float X, float Y)? Stick(string dir)
    {
        foreach (var (step, _, label) in TileCommands.MoveKeys)
        {
            if (label != dir) continue;
            float len = MathF.Sqrt(step.X * step.X + step.Y * step.Y);
            return (step.X / len, step.Y / len);
        }
        return null;
    }
}
