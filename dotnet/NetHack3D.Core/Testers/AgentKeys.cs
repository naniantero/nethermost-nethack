namespace NetHack3D.Core.Testers;

/// <summary>
/// A key an agent tester asked for: a named key (<see cref="Named"/>, Godot's key name) or a character (<see cref="Char"/>),
/// with its modifiers.
/// </summary>
public sealed record KeySpec(string? Named, char Char, bool Ctrl = false, bool Shift = false, bool Meta = false);

/// <summary>Reads the agent port's key and stick words: "s", "S", "ctrl+d", "Esc", "shift+Tab"; "N".."NW".</summary>
public static class AgentKeys
{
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
            return new KeySpec(null, c, ctrl, shift || char.IsUpper(c), meta);
        }
        if (Names.TryGetValue(key, out var named)) return new KeySpec(named, named == "Space" ? ' ' : '\0', ctrl, shift, meta);
        if (key.Length is 2 or 3 && (key[0] is 'F' or 'f') && int.TryParse(key[1..], out int f) && f is >= 1 and <= 12)
            return new KeySpec("F" + f, '\0', ctrl, shift, meta);
        return null;
    }

    /// <summary>A stick push for a compass word (N, NE, … NW), y down as on a pad; null for anything else.</summary>
    public static (float X, float Y)? Stick(string dir)
    {
        const float D = 0.70710677f;
        return dir switch
        {
            "N" => (0f, -1f),
            "NE" => (D, -D),
            "E" => (1f, 0f),
            "SE" => (D, D),
            "S" => (0f, 1f),
            "SW" => (-D, D),
            "W" => (-1f, 0f),
            "NW" => (-D, -D),
            _ => null,
        };
    }
}
