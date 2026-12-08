using Godot;
using Godot.Collections;

namespace NetHack3D;

/// <summary>
/// Where the Hero is and how it stands, a row under the map in the Minimap's frame:
/// Dlvl, gold, turn, AC from the Core's status fields.
/// </summary>
[GlobalClass]
public partial class LevelInfo : PanelContainer
{
    private Dictionary _values = new()
    {
        ["dlvl"] = "",
        ["gold"] = "",
        ["turn"] = "",
        ["ac"] = "",
    };

    private readonly System.Collections.Generic.Dictionary<string, Label> _labels = new();

    public LevelInfo()
    {
        MouseFilter = MouseFilterEnum.Ignore;
        AddThemeStyleboxOverride("panel", new StyleBoxEmpty());
        var grid = new GridContainer { Columns = 4, MouseFilter = MouseFilterEnum.Ignore };
        grid.AddThemeConstantOverride("h_separation", 22);
        AddChild(grid);
        foreach (string k in new[] { "dlvl", "gold", "turn", "ac" })
        {
            var l = Vitals.TextLabel(14, Vitals.TEXT);
            grid.AddChild(l);
            _labels[k] = l;
        }
    }

    /// <summary>
    /// Shows the Snapshot's status; a Snapshot without one leaves the last shown.
    /// </summary>
    public void Apply(Dictionary s)
    {
        if (!s.ContainsKey("status"))
            return;
        var st = s["status"].AsGodotDictionary();
        string dlvl = GetString(st, "leveldesc").Replace(":", " ");
        string gold = AfterColon(GetString(st, "gold"));
        string turn = AfterColon(GetString(st, "time"));
        string ac = AfterColon(GetString(st, "ac"));
        _values = new Dictionary
        {
            ["dlvl"] = dlvl,
            ["gold"] = gold,
            ["turn"] = turn,
            ["ac"] = ac,
        };
        _labels["dlvl"].Text = dlvl;
        _labels["gold"].Text = "◆ " + gold;
        _labels["turn"].Text = turn != "" ? "Turn " + turn : "";
        _labels["ac"].Text = "⛨ " + ac;
    }

    public void apply(Dictionary s) => Apply(s);

    /// <summary>
    /// The shown values, without their icons: {dlvl, gold, turn, ac}.
    /// </summary>
    public Dictionary Values() => _values;
    public Dictionary values() => Values();

    private static string GetString(Dictionary d, string key) =>
        d.TryGetValue(key, out var v) ? v.AsString() : "";

    /// <summary>
    /// "AC:-3" -> "-3"; "" -> "".
    /// </summary>
    private static string AfterColon(string text)
    {
        int idx = text.IndexOf(':');
        if (idx < 0)
            return text;
        int next = text.IndexOf(':', idx + 1);
        return next >= 0 ? text.Substring(idx + 1, next - idx - 1) : text.Substring(idx + 1);
    }
}
