using System.Text.Json.Nodes;
using NetHack3D.Core.Testers;

namespace NetHack3D.Testers;

/// <summary>A tester's persona: its device (deck, desktop, phone), its input (pad, keys, touch) and its brief.</summary>
public sealed record Persona(string Id, string Device, string Input, string Brief);

/// <summary>Reads <c>testers/personas/*.md</c> and decides which tool calls a persona's input allows.</summary>
public static class Personas
{
    /// <summary>Every persona file in <paramref name="dir"/> (files starting with '_' too: the smoke's), by id.</summary>
    public static IReadOnlyDictionary<string, Persona> Load(string dir)
    {
        var all = new Dictionary<string, Persona>();
        foreach (var path in Directory.GetFiles(dir, "*.md"))
        {
            var id = Path.GetFileNameWithoutExtension(path);
            var (front, body) = Split(File.ReadAllText(path));
            all[id] = new Persona(id, front.GetValueOrDefault("device", "deck"), front.GetValueOrDefault("input", "pad"), body.Trim());
        }
        return all;
    }

    private static (Dictionary<string, string> Front, string Body) Split(string text)
    {
        var front = new Dictionary<string, string>();
        var lines = text.Replace("\r\n", "\n").Split('\n');
        if (lines.Length == 0 || lines[0].Trim() != "---") return (front, text);
        int i = 1;
        for (; i < lines.Length && lines[i].Trim() != "---"; i++)
        {
            int colon = lines[i].IndexOf(':');
            if (colon > 0) front[lines[i][..colon].Trim()] = lines[i][(colon + 1)..].Trim();
        }
        return (front, string.Join('\n', lines.Skip(i + 1)));
    }

    private const string PadOnly = "You're holding a controller: there's no keyboard, mouse or touch screen. Use the pad's buttons and stick.";
    private const string KeysOnly = "You have a keyboard and mouse, no controller or touch screen. Press keys, type, or click what's on screen.";
    private const string TouchOnly = "You're on a phone: there are no keys or buttons, only the touch screen. Tap what's on screen or the ground.";
    private const string NoField = "There's no text field on screen to type into.";


    /// <summary>
    /// Null when the persona's <paramref name="input"/> can make this call, otherwise a refusal in the player's terms.
    /// pad: press with pad or stick; keys: press with key, type, tap and tap_tile (the mouse); touch: tap, tap_tile, and
    /// type only while <paramref name="lastScreen"/> shows a text prompt. A press with only a zoom passes on every device
    /// (the right stick, the wheel, a pinch). A press names a key alone, or a pad button, the stick or both.
    /// </summary>
    public static string? Allows(string input, string tool, JsonObject args, string? lastScreen = null)
    {
        if (tool is not ("press" or "type" or "tap" or "tap_tile")) return null; // reading the screen isn't input
        if (tool == "press" && AgentKeys.TooMany(k => args[k] != null)) return AgentKeys.OnePress;
        if (tool == "press" && args["zoom"] != null) return null; // every device zooms: right stick, wheel, pinch
        switch (input)
        {
            case "pad":
                return tool == "press" && (args["pad"] != null || args["stick"] != null) ? null : PadOnly;
            case "keys":
                if (tool == "press") return args["key"] != null ? null : KeysOnly;
                return null; // type, tap and tap_tile: the keyboard and the mouse
            case "touch":
                if (tool is "tap" or "tap_tile") return null;
                if (tool == "type") return lastScreen?.Contains("[text prompt") == true ? null : NoField;
                return TouchOnly;
            default:
                return $"Unknown input '{input}'.";
        }
    }
}
