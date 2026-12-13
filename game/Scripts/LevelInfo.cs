using Godot;
using Godot.Collections;
using NetHack3D.Core;

namespace NetHack3D;

/// <summary>
/// How the Hero stands, a panel of four tiles in the top-left corner beside the Hub button:
/// Dlvl, Turn, Gold and Armor (AC) from the Core's status fields. Each tile names its value
/// in the heading face's capitals over a large number, both centred (developer's choice 2026-12-10). The depth reads
/// as the status line's: the number on a plain Dlvl, the Core's words elsewhere ("Home 1"). A click or tap on it
/// folds it to the Dlvl tile and back (<see cref="Tapped"/>; Main keeps the choice, developer's choice 2026-12-13).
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
    private readonly HBoxContainer _row;
    // At the row's right end: left to fold, right to unfold; lit while pressed, as the Here panel's.
    private readonly TextureRect _chevron = HudTheme.MakeIconRect("ui_chevron_left", new Vector2(HudTheme.IconCommand, HudTheme.IconCommand), HudTheme.BronzeBright)!;
    private bool _pressing;
    private const int ChevronPad = 6; // the chevron in from the frame's right side
    private const string FoldTip = "\nClick: fold or unfold";

    /// <summary>A click or tap on the panel: Main folds or unfolds it.</summary>
    public event System.Action? Tapped;

    /// <summary>A tile's least width: room for a five-digit turn count.</summary>
    private const float TILE_W = 84;
    private const int TileSidePad = 10; // a tile's words in from its sides
    private const int TileTopPad = 10; // from its top
    private const int TileBottomPad = 10;
    private const int TileLineGap = -6; // between a tile's caption and its figure: the figure close under it, as one label (developer's choice 2026-12-13)
    private static readonly Color AcIcon = new(0.78f, 0.84f, 0.92f); // near each other and the sheet's AC (ticket 52, decision 4)
    private static readonly Color AcText = new(0.86f, 0.88f, 0.92f);

    private static readonly FontVariation CapsFont = new()
    {
        BaseFont = HudButton.DisplayFont,
        SpacingGlyph = 1,
    };

    public LevelInfo()
    {
        MouseFilter = MouseFilterEnum.Stop;
        MouseDefaultCursorShape = CursorShape.PointingHand;
        HudTheme.ApplyDockedFrame(this, margin: 0);
        var row = _row = new HBoxContainer { MouseFilter = MouseFilterEnum.Ignore };
        row.AddThemeConstantOverride("separation", 0);
        AddChild(row);

        _labels["dlvl"] = AddTile(row, "Dlvl", "Dungeon level: how deep you are", null, HudTheme.ParchmentText);
        AddDivider(row);
        _labels["turn"] = AddTile(row, "Turn", "Game turns so far", null, HudTheme.ParchmentText);
        AddDivider(row);
        _labels["gold"] = AddTile(row, "Gold", "Gold carried",
            HudTheme.MakeIconRect("stat_gold", HudTheme.IconBadgeSize, HudTheme.GoldAccent), HudTheme.GoldAccent);
        AddDivider(row);
        _labels["ac"] = AddTile(row, "Armor", "Armor class: lower is better",
            HudTheme.MakeIconRect("stat_ac", HudTheme.IconBadgeSize, AcIcon), AcText);
        var end = new MarginContainer { MouseFilter = MouseFilterEnum.Ignore };
        end.AddThemeConstantOverride("margin_right", ChevronPad);
        _chevron.SizeFlagsVertical = SizeFlags.ShrinkCenter;
        _chevron.MouseFilter = MouseFilterEnum.Ignore;
        end.AddChild(_chevron);
        row.AddChild(end);
    }

    private static Label AddTile(HBoxContainer row, string name, string tip, TextureRect? icon, Color color)
    {
        var margin = new TipMargin
        {
            SizeFlagsHorizontal = SizeFlags.ExpandFill,
            CustomMinimumSize = new Vector2(TILE_W, 0),
            TooltipText = tip + FoldTip,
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

    /// <summary>Shows only the Dlvl tile, or every tile; the panel shrinks to what shows, the chevron at its end.</summary>
    public void SetFolded(bool folded)
    {
        for (int i = 1; i < _row.GetChildCount() - 1; i++) // past Dlvl, short of the chevron: the dividers and the other tiles
            _row.GetChild<Control>(i).Visible = !folded;
        _chevron.Texture = HudTheme.LoadIcon(folded ? "ui_chevron_right" : "ui_chevron_left");
        Size = Vector2.Zero;
    }

    /// <summary>Only the Dlvl tile shows, for tests.</summary>
    public bool Folded() => !_row.GetChild<Control>(1).Visible;

    /// <summary>A press and release on the panel folds or unfolds it; the chevron lights while pressed, and a press
    /// dragged off before its release does nothing (as the Here panel's title row).</summary>
    public override void _GuiInput(InputEvent e)
    {
        if (e is not InputEventMouseButton { ButtonIndex: MouseButton.Left } mb)
            return;
        AcceptEvent();
        if (mb.Pressed)
        {
            _pressing = true;
            _chevron.Modulate = HudTheme.HoverGold;
            return;
        }
        if (!_pressing)
            return;
        _pressing = false;
        _chevron.Modulate = HudTheme.BronzeBright;
        if (new Rect2(Vector2.Zero, Size).HasPoint(mb.Position))
            Tapped?.Invoke();
    }

    private static void AddDivider(HBoxContainer row) => row.AddChild(HudTheme.Divider(vertical: true));

    /// <summary>
    /// Shows the Snapshot's status; a Snapshot without one leaves the last shown.
    /// </summary>
    public void Apply(Snapshot s)
    {
        if (s.Status.Count == 0)
            return;
        string dlvl = StatusLine.LevelFigure(s);
        string gold = StatusLine.Field(s, "gold");
        string turn = StatusLine.Field(s, "time");
        string ac = StatusLine.Field(s, "ac");
        _values = new Dictionary
        {
            ["dlvl"] = dlvl,
            ["gold"] = gold,
            ["turn"] = turn,
            ["ac"] = ac,
        };
        _labels["dlvl"].Text = dlvl;
        _labels["gold"].Text = gold;
        _labels["turn"].Text = turn;
        _labels["ac"].Text = ac;
    }

    /// <summary>
    /// The shown values, without their icons: {dlvl, gold, turn, ac}.
    /// </summary>
    public Dictionary Values() => _values;
}
