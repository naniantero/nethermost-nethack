using System.Collections.Generic;
using System.Text.RegularExpressions;
using Godot;
using Godot.Collections;

namespace NetHack3D;

/// <summary>
/// The Hero's vitals at the bottom centre, above the hotbar: HP bar on the left, Pw bar on the
/// right, Lvl in a diamond with a thin XP bar under it, and a row of condition icons above, each
/// with a tooltip. The numbers come from the Core's status fields ("HP:9", "(16)"); this only
/// draws them. The look: bronze frames, gradient fills, a serif face.
/// </summary>
[GlobalClass]
public partial class Vitals : Control
{
    public const float WIDTH = 640.0f;
    public static readonly Vector2 BAR = new(250, 20);
    public const float ICON = 34.0f;
    public const float ABOVE_BOTTOM = 110.0f; // pixels from the screen's bottom to the bars; the hotbar goes under
    public static readonly Color FRAME = new(0.62f, 0.5f, 0.3f);
    public static readonly Color TEXT = new(0.92f, 0.85f, 0.7f);

    public static readonly System.Collections.Generic.Dictionary<string, Color> KindColors = new()
    {
        ["deadly"] = new Color(1.0f, 0.35f, 0.28f),
        ["bad"] = new Color(0.85f, 0.4f, 0.9f),
        ["info"] = new Color(0.9f, 0.75f, 0.45f),
    };

    /// <summary>
    /// A symbol per icon; the others show their first two letters.
    /// </summary>
    public static readonly System.Collections.Generic.Dictionary<string, string> Glyphs = new()
    {
        ["Satiated"] = "◍",
        ["Hungry"] = "◌",
        ["Weak"] = "◌",
        ["Fainting"] = "◌",
        ["Fainted"] = "◌",
        ["Burdened"] = "⚖",
        ["Stressed"] = "⚖",
        ["Strained"] = "⚖",
        ["Overtaxed"] = "⚖",
        ["Overloaded"] = "⚖",
        ["Conf"] = "?",
        ["Stun"] = "✶",
        ["Blind"] = "◉",
        ["Hallu"] = "✺",
        ["Stone"] = "◆",
        ["Slime"] = "≈",
        ["Lev"] = "↑",
        ["Fly"] = "↑",
        ["Deaf"] = "♪",
        ["Zzz"] = "z",
    };

    /// <summary>
    /// What each status word means and how to fix it, and how urgent it is: deadly ones kill soon,
    /// bad ones hurt, info ones only tell. Keys are the Core's texts: hunger, burden, conditions.
    /// </summary>
    public static readonly System.Collections.Generic.Dictionary<string, (string Kind, string Tip)> IconDefs = new()
    {
        ["Satiated"] = ("info", "Satiated: eating more can choke you."),
        ["Hungry"] = ("info", "Hungry: eat something soon."),
        ["Weak"] = ("bad", "Weak: you are starving. Eat something now."),
        ["Fainting"] = ("deadly", "Fainting: you are starving. Eat something or pray."),
        ["Fainted"] = ("deadly", "Fainted: you are starving. Eat something or pray."),
        ["Burdened"] = ("info", "Burdened: you carry too much and move slower. Drop something."),
        ["Stressed"] = ("bad", "Stressed: you carry far too much. Drop something."),
        ["Strained"] = ("bad", "Strained: you carry far too much. Drop something."),
        ["Overtaxed"] = ("deadly", "Overtaxed: you can barely move. Drop something."),
        ["Overloaded"] = ("deadly", "Overloaded: you can't move. Drop something."),
        ["Stone"] = ("deadly", "Stoning: you are turning to stone. Eat a lizard corpse or something acidic, or pray."),
        ["Slime"] = ("deadly", "Sliming: you are turning into green slime. Burn it off with fire, or pray."),
        ["Strngl"] = ("deadly", "Strangled: take off the amulet, or pray."),
        ["FoodPois"] = ("deadly", "Food poisoning: deadly soon. Pray, apply a unicorn horn, or drink healing."),
        ["TermIll"] = ("deadly", "Terminally ill: deadly soon. Pray, apply a unicorn horn, or drink healing."),
        ["InLava"] = ("deadly", "In lava: get out now."),
        ["Grab"] = ("deadly", "Grabbed: it can drown you. Kill it or get away from the water."),
        ["Submrg"] = ("bad", "Underwater: get out before you drown."),
        ["Conf"] = ("bad", "Confused: you stumble and some spells and scrolls go wrong. Wait, or apply a unicorn horn."),
        ["Stun"] = ("bad", "Stunned: you move at random. Wait, or apply a unicorn horn."),
        ["Blind"] = ("bad", "Blind: you can't see. Wait, take off the blindfold, or apply a unicorn horn."),
        ["Hallu"] = ("bad", "Hallucinating: what you see is wrong. Wait, or apply a unicorn horn."),
        ["Parlyz"] = ("bad", "Paralyzed: you can't move."),
        ["Zzz"] = ("bad", "Asleep: you can't move."),
        ["Out"] = ("bad", "Unconscious: you can't move."),
        ["Held"] = ("bad", "Held: a monster holds you. Kill it to get free."),
        ["Trap"] = ("bad", "Trapped: keep moving to get free."),
        ["Teth"] = ("bad", "Tethered to a buried ball: keep moving to get free."),
        ["WLegs"] = ("bad", "Wounded legs: you can't kick or ride. Rest or heal."),
        ["Iron"] = ("bad", "Iron burns you: let go of the iron."),
        ["Deaf"] = ("info", "Deaf: you can't hear."),
        ["Lev"] = ("info", "Levitating: you can't pick things up or go down stairs."),
        ["Fly"] = ("info", "Flying."),
        ["Ride"] = ("info", "Riding."),
        ["Slip"] = ("info", "Slippery fingers: you will drop what you hold."),
        ["Glow"] = ("info", "Glowing hands: your next hit confuses the monster."),
        ["Icy"] = ("info", "On ice: you may slip."),
        ["UHold"] = ("info", "You hold a monster."),
        ["Bare"] = ("info", "Bare-handed."),
        ["Busy"] = ("info", "Busy."),
    };

    private static readonly Regex NumRegex = new(@"-?\d+", RegexOptions.Compiled);

    private int _hp;
    private int _hpMax;
    private int _pw;
    private int _pwMax;
    private int _level;
    private float _xp; // progress to the next level, 0..1
    private readonly Array<Dictionary> _icons = new();

    private readonly TextureRect _hpFill;
    private readonly Label _hpLabel;
    private readonly TextureRect _pwFill;
    private readonly Label _pwLabel;
    private readonly Label _levelLabel;
    private readonly ColorRect _xpFill;
    private readonly HBoxContainer _iconRow;

    public Vitals()
    {
        MouseFilter = MouseFilterEnum.Ignore;
        SetAnchorsAndOffsetsPreset(LayoutPreset.CenterBottom);
        OffsetLeft = -WIDTH / 2.0f;
        OffsetRight = WIDTH / 2.0f;
        OffsetTop = -ABOVE_BOTTOM - ICON - 16.0f; // icons row, then the bars ABOVE_BOTTOM from the bottom
        OffsetBottom = -ABOVE_BOTTOM + BAR.Y + 20.0f;

        _iconRow = new HBoxContainer { MouseFilter = MouseFilterEnum.Ignore };
        _iconRow.AddThemeConstantOverride("separation", 6);
        AddChild(_iconRow);

        float y = ICON + 16.0f;
        (_hpFill, _hpLabel) = MakeBar(new Vector2(0, y), new Color(0.06f, 0.03f, 0.03f, 0.85f),
            new Color(0.85f, 0.2f, 0.15f), new Color(0.45f, 0.05f, 0.05f));
        (_pwFill, _pwLabel) = MakeBar(new Vector2(WIDTH - BAR.X, y), new Color(0.03f, 0.03f, 0.08f, 0.85f),
            new Color(0.35f, 0.55f, 1.0f), new Color(0.08f, 0.15f, 0.5f));

        var diamond = new Panel
        {
            Size = new Vector2(30, 30),
            PivotOffset = new Vector2(15, 15),
            Rotation = Mathf.Pi / 4.0f,
            Position = new Vector2(WIDTH / 2.0f - 15.0f, y - 8.0f),
            MouseFilter = MouseFilterEnum.Ignore,
        };
        diamond.AddThemeStyleboxOverride("panel", FrameBox(new Color(0.1f, 0.08f, 0.05f, 0.95f), 2));
        AddChild(diamond);

        _levelLabel = TextLabel(18, new Color(1.0f, 0.88f, 0.55f));
        _levelLabel.HorizontalAlignment = HorizontalAlignment.Center;
        _levelLabel.Position = new Vector2(WIDTH / 2.0f - 15.0f, y - 5.0f);
        _levelLabel.Size = new Vector2(30, 24);
        AddChild(_levelLabel);

        float xw = WIDTH - 2.0f * BAR.X - 30.0f;
        var xpBack = new ColorRect
        {
            Color = new Color(0.2f, 0.17f, 0.1f),
            Position = new Vector2((WIDTH - xw) / 2.0f, y + 30.0f),
            Size = new Vector2(xw, 3),
            MouseFilter = MouseFilterEnum.Ignore,
        };
        AddChild(xpBack);

        _xpFill = new ColorRect
        {
            Color = new Color(0.95f, 0.78f, 0.35f),
            Position = xpBack.Position,
            Size = new Vector2(0, 3),
            MouseFilter = MouseFilterEnum.Ignore,
        };
        AddChild(_xpFill);
    }

    /// <summary>
    /// A bronze-framed box, shared with the Minimap and other HUD panels.
    /// </summary>
    public static StyleBoxFlat FrameBox(Color bg, int border = 1)
    {
        var sb = new StyleBoxFlat
        {
            BgColor = bg,
            BorderColor = FRAME,
        };
        sb.SetBorderWidthAll(border);
        sb.SetCornerRadiusAll(2);
        sb.SetContentMarginAll(8);
        return sb;
    }

    private static readonly Dictionary KindColorsDict = new()
    {
        ["deadly"] = KindColors["deadly"],
        ["bad"] = KindColors["bad"],
        ["info"] = KindColors["info"],
    };

    public static StyleBoxFlat frame_box(Color bg, int border = 1) => FrameBox(bg, border);
    public static Color frame_color() => FRAME;
    public static Color text_color() => TEXT;
    public static Dictionary kind_color() => KindColorsDict;
    public static string icon_kind(string name) =>
        IconDefs.TryGetValue(name, out var def) ? def.Kind : "info";

    private static readonly SystemFont SerifFont = new()
    {
        FontNames = new[] { "Palatino", "Georgia", "DejaVu Serif", "serif" },
    };

    /// <summary>
    /// A label in the HUD's serif face, outlined so it reads over the 3D view.
    /// </summary>
    public static Label TextLabel(int px, Color color)
    {
        var l = new Label { MouseFilter = MouseFilterEnum.Ignore };
        l.AddThemeFontOverride("font", SerifFont);
        l.AddThemeFontSizeOverride("font_size", px);
        l.AddThemeColorOverride("font_color", color);
        l.AddThemeConstantOverride("outline_size", 4);
        l.AddThemeColorOverride("font_outline_color", new Color(0, 0, 0, 0.9f));
        return l;
    }

    public static Label text_label(int px, Color color) => TextLabel(px, color);

    private (TextureRect Fill, Label Label) MakeBar(Vector2 pos, Color bg, Color top, Color bottom)
    {
        var frame = new Panel
        {
            Position = pos - new Vector2(3, 3),
            Size = BAR + new Vector2(6, 6),
            MouseFilter = MouseFilterEnum.Ignore,
        };
        frame.AddThemeStyleboxOverride("panel", FrameBox(bg, 2));
        AddChild(frame);

        var g = new Gradient();
        g.SetColor(0, top);
        g.SetColor(1, bottom);
        var gt = new GradientTexture2D
        {
            Gradient = g,
            FillTo = new Vector2(0, 1),
            Width = 4,
            Height = 32,
        };
        var fill = new TextureRect
        {
            Texture = gt,
            ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
            StretchMode = TextureRect.StretchModeEnum.Scale,
            Position = pos,
            Size = new Vector2(0, BAR.Y),
            MouseFilter = MouseFilterEnum.Ignore,
        };
        AddChild(fill);

        var l = TextLabel(15, new Color(1.0f, 0.95f, 0.9f));
        l.HorizontalAlignment = HorizontalAlignment.Center;
        l.Position = pos + new Vector2(0, -1);
        l.Size = new Vector2(BAR.X, BAR.Y);
        AddChild(l);
        return (fill, l);
    }

    /// <summary>
    /// Shows the Snapshot's status; a Snapshot without one leaves the last shown.
    /// </summary>
    public void Apply(Dictionary s)
    {
        if (!s.ContainsKey("status"))
            return;
        var st = s["status"].AsGodotDictionary();
        _hp = ParseInt(GetString(st, "hp"));
        _hpMax = ParseInt(GetString(st, "hpmax"));
        _pw = ParseInt(GetString(st, "ene"));
        _pwMax = ParseInt(GetString(st, "enemax"));
        _level = ParseInt(GetString(st, "xp"));

        // The Core sends the percent only with a percent rule on experience (nethackrc).
        int expPercent = 0;
        if (s.TryGetValue("status_info", out var siVar))
        {
            var si = siVar.AsGodotDictionary();
            if (si.TryGetValue("exp", out var expVar))
            {
                var exp = expVar.AsGodotDictionary();
                if (exp.TryGetValue("percent", out var pctVar))
                    expPercent = pctVar.AsInt32();
            }
        }
        _xp = Mathf.Clamp(expPercent / 100.0f, 0.0f, 1.0f);

        _icons.Clear();
        var words = new List<string>
        {
            GetString(st, "hunger"),
            GetString(st, "cap"),
        };
        if (s.TryGetValue("conditions", out var condVar))
            words.AddRange(condVar.AsStringArray());

        foreach (string w in words)
        {
            if (string.IsNullOrEmpty(w) || w == "Not Hungry")
                continue;
            var (kind, tip) = IconDefs.TryGetValue(w, out var def) ? def : ("info", w);
            _icons.Add(new Dictionary
            {
                ["name"] = w,
                ["kind"] = kind,
                ["tip"] = tip,
            });
        }
        DrawValues();
    }

    public void apply(Dictionary s) => Apply(s);

    private void DrawValues()
    {
        float left = BAR.X * HpFraction();
        _hpFill.Size = new Vector2(left, _hpFill.Size.Y);
        _hpLabel.Text = HpText();

        float right = BAR.X * PwFraction(); // Pw fills from the right, mirroring HP
        _pwFill.Size = new Vector2(right, _pwFill.Size.Y);
        _pwFill.Position = new Vector2(WIDTH - right, _pwFill.Position.Y);
        _pwLabel.Text = PwText();

        _levelLabel.Text = _level.ToString();
        _xpFill.Size = new Vector2((WIDTH - 2.0f * BAR.X - 30.0f) * _xp, _xpFill.Size.Y);

        foreach (Node c in _iconRow.GetChildren())
            c.QueueFree();
        foreach (Dictionary icon in _icons)
            _iconRow.AddChild(IconTile(icon));
    }

    /// <summary>
    /// A framed square with the icon's symbol, coloured by how urgent it is; hovering shows its tip.
    /// </summary>
    private static Control IconTile(Dictionary icon)
    {
        var tile = new Panel { CustomMinimumSize = new Vector2(ICON, ICON) };
        string kind = icon["kind"].AsString();
        string name = icon["name"].AsString();
        string tip = icon["tip"].AsString();
        Color c = KindColors[kind];
        var sb = FrameBox(new Color(c.R * 0.3f, c.G * 0.3f, c.B * 0.3f, 0.9f));
        sb.BorderColor = kind == "deadly" ? c : FRAME;
        tile.AddThemeStyleboxOverride("panel", sb);
        tile.TooltipText = tip;

        var l = TextLabel(18, c);
        l.Text = Glyphs.TryGetValue(name, out var glyph) ? glyph : (name.Length >= 2 ? name[..2] : name);
        l.HorizontalAlignment = HorizontalAlignment.Center;
        l.VerticalAlignment = VerticalAlignment.Center;
        l.Size = new Vector2(ICON, ICON);
        tile.AddChild(l);
        return tile;
    }

    public float HpFraction() => Fraction(_hp, _hpMax);
    public float hp_fraction() => HpFraction();

    public string HpText() => $"{_hp} / {_hpMax}";
    public string hp_text() => HpText();

    public float PwFraction() => Fraction(_pw, _pwMax);
    public float pw_fraction() => PwFraction();

    public string PwText() => $"{_pw} / {_pwMax}";
    public string pw_text() => PwText();

    public int Level() => _level;
    public int level() => Level();

    public float XpFraction() => _xp;
    public float xp_fraction() => XpFraction();

    /// <summary>
    /// The condition icons, most pressing first as the Core orders them: {name, kind, tip}.
    /// </summary>
    public Array<Dictionary> Icons() => _icons;
    public Array<Dictionary> icons() => Icons();

    private static float Fraction(int n, int most) =>
        most > 0 ? Mathf.Clamp((float)n / most, 0.0f, 1.0f) : 0.0f;

    /// <summary>
    /// The number in a Core field: "HP:9" -> 9, "(16)" -> 16, "" -> 0.
    /// </summary>
    private static int ParseInt(string text)
    {
        var m = NumRegex.Match(text);
        return m.Success && int.TryParse(m.Value, out int v) ? v : 0;
    }

    private static string GetString(Dictionary d, string key) =>
        d.TryGetValue(key, out var v) ? v.AsString() : "";
}
