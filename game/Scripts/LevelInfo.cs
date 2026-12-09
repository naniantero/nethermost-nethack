using Godot;
using Godot.Collections;

namespace NetHack3D;

/// <summary>
/// Where the Hero is and how it stands, a panel of four tiles under the map:
/// Depth, Turn, Gold and Armor (AC) from the Core's status fields. Each tile names its value
/// in small capitals over a large number.
/// </summary>
[GlobalClass]
public partial class LevelInfo : PanelContainer
{
    /// <summary>A Depth value longer than this ("Astral Plane") is set at body size to fit its tile.</summary>
    private const int SHORT_VALUE = 5;

    private Dictionary _values = new()
    {
        ["dlvl"] = "",
        ["gold"] = "",
        ["turn"] = "",
        ["ac"] = "",
    };

    private readonly System.Collections.Generic.Dictionary<string, Label> _labels = new();
    private const string TileMeta = "tile"; // a value Label's tile, which carries the tip

    private static readonly FontVariation CapsFont = new()
    {
        BaseFont = HudButton.SerifFont,
        SpacingGlyph = 2,
    };

    public LevelInfo()
    {
        MouseFilter = MouseFilterEnum.Ignore;
        HudTheme.ApplyDockedFrame(this, margin: 0);
        var row = new HBoxContainer { MouseFilter = MouseFilterEnum.Ignore };
        row.AddThemeConstantOverride("separation", 0);
        AddChild(row);

        _labels["dlvl"] = AddTile(row, "Depth", "Dungeon level", null, HudTheme.ParchmentText);
        AddDivider(row);
        _labels["turn"] = AddTile(row, "Turn", "Game turns so far", null, HudTheme.ParchmentText);
        AddDivider(row);
        _labels["gold"] = AddTile(row, "Gold", "Gold carried",
            HudTheme.MakeIconRect("stat_gold", new Vector2(14, 14), HudTheme.GoldAccent), HudTheme.GoldAccent);
        AddDivider(row);
        _labels["ac"] = AddTile(row, "Armor", "Armor class: lower is better",
            HudTheme.MakeIconRect("stat_ac", new Vector2(14, 14), new Color(0.78f, 0.84f, 0.92f)), new Color(0.86f, 0.88f, 0.92f));
    }

    private static Label AddTile(HBoxContainer row, string name, string tip, TextureRect? icon, Color color)
    {
        var margin = new TipMargin { SizeFlagsHorizontal = SizeFlags.ExpandFill, TooltipText = tip, MouseFilter = MouseFilterEnum.Pass };
        margin.AddThemeConstantOverride("margin_left", 10);
        margin.AddThemeConstantOverride("margin_right", HudTheme.SpaceS);
        margin.AddThemeConstantOverride("margin_top", 7);
        margin.AddThemeConstantOverride("margin_bottom", 6);
        row.AddChild(margin);
        var col = new VBoxContainer { MouseFilter = MouseFilterEnum.Ignore };
        col.AddThemeConstantOverride("separation", 1);
        margin.AddChild(col);

        var key = HudText.Make(TextRole.Caption);
        key.AddThemeFontOverride("font", CapsFont);
        key.Text = name.ToUpperInvariant();
        col.AddChild(key);

        var box = new HBoxContainer { MouseFilter = MouseFilterEnum.Ignore };
        box.AddThemeConstantOverride("separation", HudTheme.SpaceS);
        if (icon != null)
        {
            icon.SizeFlagsVertical = SizeFlags.ShrinkCenter;
            box.AddChild(icon);
        }
        var value = HudText.Make(TextRole.Title, color: color);
        value.TextOverrunBehavior = TextServer.OverrunBehavior.TrimEllipsis;
        value.ClipText = true;
        value.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        box.AddChild(value);
        col.AddChild(box);
        value.SetMeta(TileMeta, margin);
        return value;
    }

    private static void AddDivider(HBoxContainer row) => row.AddChild(new ColorRect
    {
        Color = new Color(HudTheme.BronzeDark, 0.9f),
        CustomMinimumSize = new Vector2(1, 0),
        SizeFlagsVertical = Control.SizeFlags.Fill,
        MouseFilter = MouseFilterEnum.Ignore,
    });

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
        string depth = DepthText(dlvl);
        _labels["dlvl"].Text = depth;
        _labels["dlvl"].AddThemeFontSizeOverride("font_size", depth.Length > SHORT_VALUE ? HudTheme.TextBody : HudTheme.TextTitle);
        ((Control)_labels["dlvl"].GetMeta(TileMeta)).TooltipText =
            depth.Length > SHORT_VALUE ? "Dungeon level\n" + depth : "Dungeon level"; // a long name may be cut short
        _labels["gold"].Text = gold;
        _labels["turn"].Text = turn;
        _labels["ac"].Text = ac;
    }

    public void apply(Dictionary s) => Apply(s);

    /// <summary>"Dlvl 3" -> "3"; a named level ("Home 1", "Astral Plane") stays whole.</summary>
    internal static string DepthText(string dlvl) =>
        dlvl.StartsWith("Dlvl ") ? dlvl["Dlvl ".Length..].Trim() : dlvl;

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
