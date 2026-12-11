using Godot;
using Godot.Collections;
using NetHack3D.Core;

namespace NetHack3D;

/// <summary>
/// How the Hero stands, a panel of three tiles in the top-left corner beside the Hub button:
/// Turn, Gold and Armor (AC) from the Core's status fields. Each tile names its value
/// in the heading face's capitals over a large number, both centred (developer's choice 2026-12-10). The depth shows over the bottom HUD (Vitals), not here.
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

    /// <summary>A tile's least width: room for a five-digit turn count.</summary>
    private const float TILE_W = 84;
    private const int TileSidePad = 10; // a tile's words in from its sides
    private const int TileTopPad = 7; // from its top: a pixel more than the bottom, as the caps' line sits high
    private const int TileBottomPad = 6;
    private const int TileLineGap = 1; // between a tile's caption and its figure
    private static readonly Color AcIcon = new(0.78f, 0.84f, 0.92f); // near each other and the sheet's AC (ticket 52, decision 4)
    private static readonly Color AcText = new(0.86f, 0.88f, 0.92f);

    private static readonly FontVariation CapsFont = new()
    {
        BaseFont = HudButton.DisplayFont,
        SpacingGlyph = 1,
    };

    public LevelInfo()
    {
        MouseFilter = MouseFilterEnum.Ignore;
        HudTheme.ApplyDockedFrame(this, margin: 0);
        var row = new HBoxContainer { MouseFilter = MouseFilterEnum.Ignore };
        row.AddThemeConstantOverride("separation", 0);
        AddChild(row);

        _labels["turn"] = AddTile(row, "Turn", "Game turns so far", null, HudTheme.ParchmentText);
        AddDivider(row);
        _labels["gold"] = AddTile(row, "Gold", "Gold carried",
            HudTheme.MakeIconRect("stat_gold", HudTheme.IconBadgeSize, HudTheme.GoldAccent), HudTheme.GoldAccent);
        AddDivider(row);
        _labels["ac"] = AddTile(row, "Armor", "Armor class: lower is better",
            HudTheme.MakeIconRect("stat_ac", HudTheme.IconBadgeSize, AcIcon), AcText);
    }

    private static Label AddTile(HBoxContainer row, string name, string tip, TextureRect? icon, Color color)
    {
        var margin = new TipMargin
        {
            SizeFlagsHorizontal = SizeFlags.ExpandFill,
            CustomMinimumSize = new Vector2(TILE_W, 0),
            TooltipText = tip,
            MouseFilter = MouseFilterEnum.Pass,
        };
        margin.AddThemeConstantOverride("margin_left", TileSidePad);
        margin.AddThemeConstantOverride("margin_right", TileSidePad);
        margin.AddThemeConstantOverride("margin_top", TileTopPad);
        margin.AddThemeConstantOverride("margin_bottom", TileBottomPad);
        row.AddChild(margin);
        var col = new VBoxContainer { MouseFilter = MouseFilterEnum.Ignore };
        col.AddThemeConstantOverride("separation", TileLineGap);
        margin.AddChild(col);

        var key = HudText.Make(TextRole.Caption);
        key.AddThemeFontOverride("font", CapsFont);
        key.Text = name.ToUpperInvariant();
        key.HorizontalAlignment = HorizontalAlignment.Center;
        col.AddChild(key);

        var box = new HBoxContainer { MouseFilter = MouseFilterEnum.Ignore, Alignment = BoxContainer.AlignmentMode.Center };
        box.AddThemeConstantOverride("separation", HudTheme.SpaceS);
        if (icon != null)
        {
            icon.SizeFlagsVertical = SizeFlags.ShrinkCenter;
            box.AddChild(icon);
        }
        var value = HudText.Make(TextRole.Figure, color: color); // unclipped: a longer number widens its tile
        box.AddChild(value);
        col.AddChild(box);
        return value;
    }

    private static void AddDivider(HBoxContainer row) => row.AddChild(HudTheme.Divider(vertical: true));

    /// <summary>
    /// Shows the Snapshot's status; a Snapshot without one leaves the last shown.
    /// </summary>
    public void Apply(Dictionary s)
    {
        if (!s.ContainsKey("status"))
            return;
        var st = s["status"].AsGodotDictionary();
        string dlvl = GetString(st, "leveldesc").Replace(":", " ");
        string gold = CharacterSheet.FieldValue(GetString(st, "gold"));
        string turn = CharacterSheet.FieldValue(GetString(st, "time"));
        string ac = CharacterSheet.FieldValue(GetString(st, "ac"));
        _values = new Dictionary
        {
            ["dlvl"] = dlvl,
            ["gold"] = gold,
            ["turn"] = turn,
            ["ac"] = ac,
        };
        _labels["gold"].Text = gold;
        _labels["turn"].Text = turn;
        _labels["ac"].Text = ac;
    }

    /// <summary>
    /// The shown values, without their icons: {dlvl, gold, turn, ac}.
    /// </summary>
    public Dictionary Values() => _values;

    private static string GetString(Dictionary d, string key) =>
        d.TryGetValue(key, out var v) ? v.AsString() : "";
}
