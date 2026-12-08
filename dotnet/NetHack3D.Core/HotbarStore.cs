using System.Globalization;
using System.Text;

namespace NetHack3D.Core;

/// <summary>
/// Saved hotbar settings in Godot ConfigFile-compatible INI format:
/// Common tab's Command labels (shared by every character) and Items/Spells pins
/// per character name. Every change saves at once. Pure C#, zero reflection (AOT-safe).
/// </summary>
public sealed class HotbarStore
{
    private readonly string _path;
    private List<string>? _common;
    private readonly Dictionary<string, Dictionary<string, Dictionary<int, string>>> _pins = new(StringComparer.Ordinal);

    public HotbarStore(string path)
    {
        _path = path;
        Load();
    }

    /// <summary>The Common tab's Command labels; "" is an empty slot.</summary>
    public List<string> Common() =>
        _common is not null ? new List<string>(_common) : new List<string>(HotbarSlots.DefaultCommon);

    /// <summary>Puts the Command `label` ("" empties it) in Common slot n.</summary>
    public void SetCommon(int n, string label)
    {
        var c = Common();
        while (c.Count <= n)
            c.Add(string.Empty);
        c[n] = label;
        _common = c;
        Save();
    }

    /// <summary>Slot number -> pinned letter, for a character's tab ("items", "spells").</summary>
    public Dictionary<int, string> Pins(string character, string tab)
    {
        if (_pins.TryGetValue(character, out var byTab) && byTab.TryGetValue(tab, out var map))
            return new Dictionary<int, string>(map);
        return new Dictionary<int, string>();
    }

    /// <summary>Pins `letter` to slot n; a letter pinned elsewhere moves.</summary>
    public void SetPin(string character, string tab, int n, string letter)
    {
        var map = GetOrCreatePinMap(character, tab);
        var toRemove = new List<int>();
        foreach (var kv in map)
        {
            if (kv.Value == letter)
                toRemove.Add(kv.Key);
        }
        foreach (int k in toRemove)
            map.Remove(k);
        map[n] = letter;
        Save();
    }

    public void Unpin(string character, string tab, int n)
    {
        var map = GetOrCreatePinMap(character, tab);
        map.Remove(n);
        Save();
    }

    /// <summary>Moves the pin in slot `from` to slot `to`; a pin already there swaps into `from`.</summary>
    public void MovePin(string character, string tab, int from, int to)
    {
        var map = GetOrCreatePinMap(character, tab);
        if (from == to || !map.TryGetValue(from, out var letter))
            return;
        if (map.TryGetValue(to, out var other))
            map[from] = other;
        else
            map.Remove(from);
        map[to] = letter;
        Save();
    }

    /// <summary>Swaps Common slots `from` and `to`.</summary>
    public void MoveCommon(int from, int to)
    {
        if (from == to)
            return;
        var c = Common();
        while (c.Count <= Math.Max(from, to))
            c.Add(string.Empty);
        (c[from], c[to]) = (c[to], c[from]);
        _common = c;
        Save();
    }

    private Dictionary<int, string> GetOrCreatePinMap(string character, string tab)
    {
        if (!_pins.TryGetValue(character, out var byTab))
        {
            byTab = new Dictionary<string, Dictionary<int, string>>(StringComparer.Ordinal);
            _pins[character] = byTab;
        }
        if (!byTab.TryGetValue(tab, out var map))
        {
            map = new Dictionary<int, string>();
            byTab[tab] = map;
        }
        return map;
    }

    private void Load()
    {
        if (!File.Exists(_path))
            return;

        string section = string.Empty;
        foreach (string rawLine in File.ReadLines(_path))
        {
            string line = rawLine.Trim();
            if (line.Length == 0 || line[0] == ';')
                continue;
            if (line[0] == '[' && line[^1] == ']')
            {
                section = line[1..^1];
                continue;
            }
            int eq = line.IndexOf('=');
            if (eq <= 0)
                continue;
            string key = line[..eq].Trim();
            string val = line[(eq + 1)..].Trim();

            if (section == "common" && key == "slots")
            {
                _common = ParseStringArray(val);
            }
            else if (section.StartsWith("pins:", StringComparison.Ordinal))
            {
                string character = section["pins:".Length..];
                var map = ParseIntStringDict(val);
                var target = GetOrCreatePinMap(character, key);
                target.Clear();
                foreach (var kv in map)
                    target[kv.Key] = kv.Value;
            }
        }
    }

    private void Save()
    {
        string? dir = Path.GetDirectoryName(_path);
        if (!string.IsNullOrEmpty(dir))
            Directory.CreateDirectory(dir);

        var sb = new StringBuilder();
        if (_common is not null)
        {
            sb.AppendLine("[common]");
            sb.Append("slots=[");
            for (int i = 0; i < _common.Count; i++)
            {
                if (i > 0) sb.Append(", ");
                sb.Append('"').Append(Escape(_common[i])).Append('"');
            }
            sb.AppendLine("]");
            sb.AppendLine();
        }

        foreach (var charKv in _pins)
        {
            sb.Append("[pins:").Append(charKv.Key).AppendLine("]");
            foreach (var tabKv in charKv.Value)
            {
                sb.Append(tabKv.Key).Append("={");
                bool first = true;
                foreach (var kv in tabKv.Value)
                {
                    if (!first) sb.Append(", ");
                    first = false;
                    sb.Append(kv.Key.ToString(CultureInfo.InvariantCulture))
                      .Append(": \"")
                      .Append(Escape(kv.Value))
                      .Append('"');
                }
                sb.AppendLine("}");
            }
            sb.AppendLine();
        }

        File.WriteAllText(_path, sb.ToString());
    }

    private static string Escape(string s) =>
        s.Replace("\\", "\\\\").Replace("\"", "\\\"");

    private static List<string> ParseStringArray(string s)
    {
        var result = new List<string>();
        int i = 0;
        while (i < s.Length)
        {
            int start = s.IndexOf('"', i);
            if (start < 0) break;
            var sb = new StringBuilder();
            i = start + 1;
            while (i < s.Length && s[i] != '"')
            {
                if (s[i] == '\\' && i + 1 < s.Length)
                {
                    i++;
                    sb.Append(s[i]);
                }
                else
                {
                    sb.Append(s[i]);
                }
                i++;
            }
            result.Add(sb.ToString());
            i++;
        }
        return result;
    }

    private static Dictionary<int, string> ParseIntStringDict(string s)
    {
        var result = new Dictionary<int, string>();
        int i = 0;
        while (i < s.Length)
        {
            while (i < s.Length && !char.IsDigit(s[i]) && s[i] != '-')
                i++;
            if (i >= s.Length) break;
            int numStart = i;
            if (s[i] == '-') i++;
            while (i < s.Length && char.IsDigit(s[i]))
                i++;
            if (!int.TryParse(s[numStart..i], NumberStyles.Integer, CultureInfo.InvariantCulture, out int key))
                break;
            int q1 = s.IndexOf('"', i);
            if (q1 < 0) break;
            var sb = new StringBuilder();
            i = q1 + 1;
            while (i < s.Length && s[i] != '"')
            {
                if (s[i] == '\\' && i + 1 < s.Length)
                {
                    i++;
                    sb.Append(s[i]);
                }
                else
                {
                    sb.Append(s[i]);
                }
                i++;
            }
            result[key] = sb.ToString();
            i++;
        }
        return result;
    }
}
