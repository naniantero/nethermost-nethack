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
    private bool _hasGoldIcon;
    private bool _hasAcIcon;

    public LevelInfo()
    {
        MouseFilter = MouseFilterEnum.Ignore;
        AddThemeStyleboxOverride("panel", new StyleBoxEmpty());
        var row = new HBoxContainer { MouseFilter = MouseFilterEnum.Ignore };
        row.AddThemeConstantOverride("separation", HudTheme.SpaceXl);
        AddChild(row);

        _labels["dlvl"] = AddCell(row, null, HudTheme.ParchmentText);
        var goldIcon = HudTheme.MakeIconRect("stat_gold", new Vector2(14, 14), HudTheme.GoldAccent);
        _hasGoldIcon = goldIcon != null;
        _labels["gold"] = AddCell(row, goldIcon, HudTheme.GoldAccent);
        _labels["turn"] = AddCell(row, null, HudTheme.MutedSepia);
        var acIcon = HudTheme.MakeIconRect("stat_ac", new Vector2(14, 14), new Color(0.78f, 0.84f, 0.92f));
        _hasAcIcon = acIcon != null;
        _labels["ac"] = AddCell(row, acIcon, new Color(0.86f, 0.88f, 0.92f));
    }

    private static Label AddCell(HBoxContainer row, TextureRect? icon, Color color)
    {
        var box = new HBoxContainer { MouseFilter = MouseFilterEnum.Ignore };
        box.AddThemeConstantOverride("separation", HudTheme.SpaceS);
        if (icon != null)
        {
            icon.SizeFlagsVertical = SizeFlags.ShrinkCenter;
            box.AddChild(icon);
        }
        var l = Vitals.TextLabel(HudTheme.TextBody, color);
        l.AddThemeConstantOverride("outline_size", 3);
        box.AddChild(l);
        row.AddChild(box);
        return l;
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
        _labels["gold"].Text = _hasGoldIcon ? gold : "◆ " + gold;
        _labels["turn"].Text = turn != "" ? "Turn " + turn : "";
        _labels["ac"].Text = _hasAcIcon ? ac : "⛨ " + ac;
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
