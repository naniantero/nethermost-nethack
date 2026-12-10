using System.Collections.Generic;
using System.Text.RegularExpressions;
using Godot;
using Godot.Collections;

namespace NetHack3D;

/// <summary>
/// The Hero's vitals at the bottom centre, above the bottom row: HP bar on the left, Pw bar on the
/// right, their inner ends tucked under the Lvl diamond with a thin XP bar under it, and the
/// condition icons in the bars' row, before the HP bar, each with a tooltip. The numbers come from the Core's status fields ("HP:9", "(16)"); this only
/// draws them. The look: bronze frames, gradient fills, a serif face.
/// </summary>
[GlobalClass]
public partial class Vitals : Control
{
    public static readonly Vector2 BAR = new(250, 20);
    private const float Tuck = 8.0f; // a bar's inner end is Tuck + 3 from the diamond's centre: wholly under the diamond
    private const float Diamond = 36.0f; // the Lvl diamond's side: its half-diagonal (25.5) covers the bars' rounded inner ends
    public const float WIDTH = 2.0f * (250.0f + 3.0f + Tuck); // the two bars, meeting under the diamond (3: where their old frames were)
    public const float ICON = 34.0f;
    private const float BarsY = 18.0f; // the bars' top in the control: room for the diamond's tip (centre 8 below, 25.5 up)
    public const float HEIGHT = BarsY + 20.0f + 20.0f; // the diamond's tip to just under the XP bar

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
    private bool _hasApplied;
    private float _hpLag = 1.0f;
    private float _pwLag = 1.0f;
    private float _hpLagHold;
    private float _pwLagHold;
    private float _hpHealFlash;
    private float _pwHealFlash;
    private readonly Array<Dictionary> _icons = new();

    private readonly ShaderMaterial _hpMat;
    private readonly Label _hpLabel;
    private readonly ShaderMaterial _pwMat;
    private readonly Label _pwLabel;
    private readonly Label _levelLabel;
    private readonly ShaderMaterial _xpMat;
    private readonly HBoxContainer _iconRow;

    private static readonly System.Collections.Generic.Dictionary<string, string> IconNames = new()
    {
        ["Satiated"] = "cond_hungry",
        ["Hungry"] = "cond_hungry",
        ["Weak"] = "cond_hungry",
        ["Fainting"] = "cond_hungry",
        ["Fainted"] = "cond_hungry",
        ["Burdened"] = "cond_burdened",
        ["Stressed"] = "cond_burdened",
        ["Strained"] = "cond_burdened",
        ["Overtaxed"] = "cond_burdened",
        ["Overloaded"] = "cond_burdened",
        ["Conf"] = "cond_confused",
        ["Stun"] = "cond_stunned",
        ["Blind"] = "cond_blind",
        ["Hallu"] = "cond_hallu",
        ["Stone"] = "cond_stone",
        ["Slime"] = "cond_slime",
        ["FoodPois"] = "cond_poison",
        ["TermIll"] = "cond_poison",
        ["InLava"] = "cond_fire",
        ["Lev"] = "cond_levitate",
        ["Fly"] = "cond_levitate",
        ["Deaf"] = "cond_deaf",
        ["Zzz"] = "cond_sleep",
        ["Parlyz"] = "cond_sleep",
    };

    /// <summary>Centred, its bottom `fromBottom` pixels above the screen's bottom.</summary>
    public void SetBottom(float fromBottom)
    {
        OffsetTop = -fromBottom - HEIGHT;
        OffsetBottom = -fromBottom;
    }


    /// <summary>What shows on screen: the bars and level diamond, and the status icons before the HP bar.
    /// A tip or popover below them clears this.</summary>
    public Rect2 ShownRect()
    {
        var r = GetGlobalRect();
        int n = 0;
        foreach (Node c in _iconRow.GetChildren())
            if (!c.IsQueuedForDeletion())
                n++;
        if (n == 0)
            return r;
        float w = n * ICON + (n - 1) * HudTheme.TileGap;
        var icons = new Rect2(r.Position.X + IconRowRight - w, r.Position.Y + IconY, w, ICON);
        return r.Merge(icons);
    }

    private const float IconRowWidth = 6 * ICON + 5 * HudTheme.TileGap; // room for six icons, right-aligned
    /// <summary>How far the vitals reach left of the screen's centre: half the bars and the six status icons' room.</summary>
    public const float LeftReach = WIDTH / 2.0f - IconRowRight + IconRowWidth;
    private const float IconRowRight = -3.0f - HudTheme.TileGap; // the icons end TileGap (and 3) before the HP bar
    private const float IconY = BarsY + 10.0f - ICON / 2.0f; // centred on the bars

    private const float MarkSize = 18.0f;
    private readonly TipPanel _diamond;
    private readonly Panel _enhanceMark;
    private Tween? _markPulse;
    private bool _canEnhance;

    /// <summary>The level diamond was clicked while a skill can rise: Main runs #enhance.</summary>
    public event System.Action? EnhancePressed;

    /// <summary>True while the diamond shows that a skill can rise.</summary>
    public bool CanEnhance => _canEnhance;

    /// <summary>
    /// A skill can rise (SkillAdvance.Ready): the diamond's frame turns gold with a ▲ mark, its tip
    /// says so and a click runs #enhance; off, it is the plain level diamond again.
    /// </summary>
    public void SetCanEnhance(bool on)
    {
        if (on == _canEnhance)
            return;
        _canEnhance = on;
        DiamondFrame(on);
        _diamond.MouseFilter = on ? MouseFilterEnum.Stop : MouseFilterEnum.Ignore;
        _diamond.MouseDefaultCursorShape = on ? CursorShape.PointingHand : CursorShape.Arrow;
        _diamond.TooltipText = on ? "A skill can rise\nClick: Enhance" : "";
        _enhanceMark.Visible = on;
        _markPulse?.Kill();
        _markPulse = null;
        _enhanceMark.Modulate = Colors.White;
        if (on && _enhanceMark.IsInsideTree())
        {
            _markPulse = _enhanceMark.CreateTween().SetLoops();
            _markPulse.TweenProperty(_enhanceMark, "modulate", new Color(1, 1, 1, 0.55f), 0.8)
                .SetTrans(Tween.TransitionType.Sine).SetEase(Tween.EaseType.InOut);
            _markPulse.TweenProperty(_enhanceMark, "modulate", Colors.White, 0.8)
                .SetTrans(Tween.TransitionType.Sine).SetEase(Tween.EaseType.InOut);
        }
    }

    private void DiamondFrame(bool gold) =>
        HudTheme.ApplyPanelShader(_diamond, HudTheme.ObsidianDeep, borderPx: 2.0f, cornerRadius: 2.0f, cornerAccent: 1.0f, margin: 0,
            frameMid: gold ? HudTheme.GoldAccent : null, frameBright: gold ? HudTheme.HoverGold : null);

    public Vitals()
    {
        MouseFilter = MouseFilterEnum.Ignore;
        SetAnchorsAndOffsetsPreset(LayoutPreset.CenterBottom);
        OffsetLeft = -WIDTH / 2.0f;
        OffsetRight = WIDTH / 2.0f;
        SetBottom(HudTheme.Edge);

        _iconRow = new HBoxContainer
        {
            MouseFilter = MouseFilterEnum.Ignore,
            Alignment = BoxContainer.AlignmentMode.End,
            Position = new Vector2(IconRowRight - IconRowWidth, IconY),
            Size = new Vector2(IconRowWidth, ICON),
        };
        _iconRow.AddThemeConstantOverride("separation", HudTheme.TileGap);
        AddChild(_iconRow);

        float y = BarsY;
        (_hpMat, _hpLabel) = MakeBar(new Vector2(0, y), new Color(0.06f, 0.025f, 0.025f, 0.92f),
            new Color(0.88f, 0.21f, 0.16f), new Color(0.42f, 0.05f, 0.05f), mirrorX: false);
        (_pwMat, _pwLabel) = MakeBar(new Vector2(WIDTH - BAR.X, y), new Color(0.025f, 0.03f, 0.075f, 0.92f),
            new Color(0.32f, 0.56f, 0.98f), new Color(0.07f, 0.15f, 0.48f), mirrorX: true);

        _diamond = new TipPanel
        {
            Size = new Vector2(Diamond, Diamond),
            PivotOffset = new Vector2(Diamond / 2.0f, Diamond / 2.0f),
            Rotation = Mathf.Pi / 4.0f,
            Position = new Vector2((WIDTH - Diamond) / 2.0f, y + 8.0f - Diamond / 2.0f),
            MouseFilter = MouseFilterEnum.Ignore,
            ZIndex = 1, // over the bars' inner ends
        };
        DiamondFrame(false);
        _diamond.GuiInput += e =>
        {
            if (_canEnhance && e is InputEventMouseButton { Pressed: true, ButtonIndex: MouseButton.Left })
            {
                _diamond.AcceptEvent();
                EnhancePressed?.Invoke();
            }
        };
        AddChild(_diamond);

        // The mark of a skill that can rise: a gold disc with a dark ▲, on the diamond's upper right.
        _enhanceMark = new Panel
        {
            Size = new Vector2(MarkSize, MarkSize),
            Position = new Vector2(WIDTH / 2.0f + 9.0f, y + 8.0f - 25.5f - 2.0f),
            MouseFilter = MouseFilterEnum.Ignore,
            ZIndex = 2,
            Visible = false,
        };
        _enhanceMark.AddThemeStyleboxOverride("panel", new StyleBoxFlat
        {
            BgColor = HudTheme.GoldAccent,
            CornerRadiusTopLeft = (int)(MarkSize / 2), CornerRadiusTopRight = (int)(MarkSize / 2),
            CornerRadiusBottomLeft = (int)(MarkSize / 2), CornerRadiusBottomRight = (int)(MarkSize / 2),
        });
        _enhanceMark.AddChild(new Polygon2D
        {
            Color = HudTheme.ObsidianDeep,
            Polygon = new[] { new Vector2(MarkSize / 2, 4.5f), new Vector2(MarkSize - 4.5f, MarkSize - 5.5f), new Vector2(4.5f, MarkSize - 5.5f) },
        });
        AddChild(_enhanceMark);

        _levelLabel = TextLabel(HudTheme.TextTitle, HudTheme.GoldAccent);
        _levelLabel.HorizontalAlignment = HorizontalAlignment.Center;
        _levelLabel.VerticalAlignment = VerticalAlignment.Center;
        // The line box centres ascent + descent; the digits have no descent, so 2 px down puts them on the diamond's centre.
        _levelLabel.Position = new Vector2((WIDTH - Diamond) / 2.0f, y - 8.0f + 2.0f);
        _levelLabel.Size = new Vector2(Diamond, 32);
        _levelLabel.ZIndex = 1;
        AddChild(_levelLabel);

        const float xw = 110.0f; // under the bars' inner ends
        var xpFrame = new Panel
        {
            Position = new Vector2((WIDTH - xw) / 2.0f - 2.0f, y + 29.0f),
            Size = new Vector2(xw + 4.0f, 8.0f),
            MouseFilter = MouseFilterEnum.Ignore,
        };
        HudTheme.ApplyPanelShader(xpFrame, HudTheme.ObsidianDeep, borderPx: 1.0f, cornerRadius: 2.0f, cornerAccent: 0.0f, margin: 0);
        AddChild(xpFrame);

        _xpMat = HudTheme.MakeBarMaterial(
            new Vector2(xw, 4.0f),
            new Color(0.98f, 0.82f, 0.36f),
            new Color(0.62f, 0.44f, 0.14f),
            new Color(0.10f, 0.08f, 0.05f, 0.9f),
            mirrorX: false);
        _xpMat.SetShaderParameter("fill_ratio", 0.0f);
        _xpMat.SetShaderParameter("lag_ratio", 0.0f);
        var xpRect = new ColorRect
        {
            Position = new Vector2((WIDTH - xw) / 2.0f, y + 31.0f),
            Size = new Vector2(xw, 4.0f),
            Material = _xpMat,
            MouseFilter = MouseFilterEnum.Ignore,
        };
        AddChild(xpRect);
    }

    public override void _Process(double delta)
    {
        float dt = (float)delta;
        bool active = false;

        float hpTarget = HpFraction();
        if (_hpLag > hpTarget + 0.001f)
        {
            active = true;
            if (_hpLagHold > 0f)
                _hpLagHold = Mathf.Max(0f, _hpLagHold - dt);
            else
                _hpLag = Mathf.MoveToward(_hpLag, hpTarget, dt * 1.15f);
            _hpMat.SetShaderParameter("lag_ratio", _hpLag);
        }

        float pwTarget = PwFraction();
        if (_pwLag > pwTarget + 0.001f)
        {
            active = true;
            if (_pwLagHold > 0f)
                _pwLagHold = Mathf.Max(0f, _pwLagHold - dt);
            else
                _pwLag = Mathf.MoveToward(_pwLag, pwTarget, dt * 1.15f);
            _pwMat.SetShaderParameter("lag_ratio", _pwLag);
        }

        if (_hpHealFlash > 0.001f)
        {
            active = true;
            _hpHealFlash = Mathf.Max(0f, _hpHealFlash - dt * 2.8f);
            _hpMat.SetShaderParameter("heal_flash", _hpHealFlash);
        }

        if (_pwHealFlash > 0.001f)
        {
            active = true;
            _pwHealFlash = Mathf.Max(0f, _pwHealFlash - dt * 2.8f);
            _pwMat.SetShaderParameter("heal_flash", _pwHealFlash);
        }

        if (!active)
            SetProcess(false);
    }

    private static readonly Dictionary KindColorsDict = new()
    {
        ["deadly"] = KindColors["deadly"],
        ["bad"] = KindColors["bad"],
        ["info"] = KindColors["info"],
    };

    public static Color frame_color() => HudTheme.BronzeMid;
    public static Color text_color() => HudTheme.ParchmentText;
    public static Dictionary kind_color() => KindColorsDict;
    public static string icon_kind(string name) =>
        IconDefs.TryGetValue(name, out var def) ? def.Kind : "info";


    /// <summary>
    /// A label in the HUD's serif face, outlined so it reads over the 3D view.
    /// </summary>
    public static Label TextLabel(int px, Color color)
    {
        var l = new Label { MouseFilter = MouseFilterEnum.Ignore };
        l.AddThemeFontOverride("font", HudButton.SerifFont);
        l.AddThemeFontSizeOverride("font_size", px);
        l.AddThemeColorOverride("font_color", color);
        l.AddThemeConstantOverride("outline_size", HudTheme.OverViewOutline);
        l.AddThemeColorOverride("font_outline_color", HudTheme.OverViewOutlineColor);
        return l;
    }

    public static Label text_label(int px, Color color) => TextLabel(px, color);

    private (ShaderMaterial Mat, Label Label) MakeBar(Vector2 pos, Color bg, Color top, Color bottom, bool mirrorX)
    {
        var mat = HudTheme.MakeGlassBarMaterial(BAR, top, bottom, bg, mirrorX);
        var m = new Vector2(HudTheme.GlassBarMargin, HudTheme.GlassBarMargin);
        var fill = new ColorRect
        {
            Position = pos - m,
            Size = BAR + 2 * m,
            Material = mat,
            MouseFilter = MouseFilterEnum.Ignore,
        };
        AddChild(fill);

        var l = TextLabel(HudTheme.TextBody, new Color(1.0f, 0.95f, 0.88f));
        l.HorizontalAlignment = HorizontalAlignment.Center;
        l.VerticalAlignment = VerticalAlignment.Center;
        l.Position = pos + new Vector2(0, -1);
        l.Size = new Vector2(BAR.X, BAR.Y);
        AddChild(l);
        return (mat, l);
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
        float hpFrac = HpFraction();
        float pwFrac = PwFraction();

        if (!_hasApplied)
        {
            _hasApplied = true;
            _hpLag = hpFrac;
            _pwLag = pwFrac;
        }
        else
        {
            if (hpFrac < _hpLag - 0.001f)
            {
                _hpLagHold = 0.24f;
                SetProcess(true);
            }
            else if (hpFrac > _hpLag + 0.001f)
            {
                _hpLag = hpFrac;
                _hpHealFlash = 0.75f;
                SetProcess(true);
            }

            if (pwFrac < _pwLag - 0.001f)
            {
                _pwLagHold = 0.24f;
                SetProcess(true);
            }
            else if (pwFrac > _pwLag + 0.001f)
            {
                _pwLag = pwFrac;
                _pwHealFlash = 0.65f;
                SetProcess(true);
            }
        }

        _hpMat.SetShaderParameter("fill_ratio", hpFrac);
        _hpMat.SetShaderParameter("lag_ratio", _hpLag);
        _hpMat.SetShaderParameter("pulse_strength", hpFrac > 0f && hpFrac <= 0.30f ? 1.0f : 0.0f);
        _hpLabel.Text = HpText();

        _pwMat.SetShaderParameter("fill_ratio", pwFrac);
        _pwMat.SetShaderParameter("lag_ratio", _pwLag);
        _pwLabel.Text = PwText();

        _levelLabel.Text = _level.ToString();
        _xpMat.SetShaderParameter("fill_ratio", _xp);
        _xpMat.SetShaderParameter("lag_ratio", _xp);

        foreach (Node c in _iconRow.GetChildren())
        {
            _iconRow.RemoveChild(c);
            c.QueueFree();
        }
        foreach (Dictionary icon in _icons)
            _iconRow.AddChild(IconTile(icon));
    }

    /// <summary>
    /// A framed square with the icon's symbol, coloured by how urgent it is; hovering shows its tip.
    /// </summary>
    private static Control IconTile(Dictionary icon)
    {
        var tile = new TipPanel { CustomMinimumSize = new Vector2(ICON, ICON) };
        string kind = icon["kind"].AsString();
        string name = icon["name"].AsString();
        string tip = icon["tip"].AsString();
        Color c = KindColors[kind];
        Color bg = new(c.R * 0.22f, c.G * 0.20f, c.B * 0.18f, 0.92f);
        HudTheme.ApplyPanelShader(
            tile,
            bg,
            borderPx: HudTheme.SlotBorder,
            cornerRadius: HudTheme.SlotRadius,
            cornerAccent: kind == "deadly" ? 1.0f : 0.45f,
            margin: 0,
            frameMid: kind == "deadly" ? c : HudTheme.BronzeMid,
            frameBright: kind == "deadly" ? c.Lightened(0.25f) : HudTheme.BronzeBright);
        tile.TooltipText = tip;

        TextureRect? svg = IconNames.TryGetValue(name, out var iconKey)
            ? HudTheme.MakeIconRect(iconKey, new Vector2(20, 20), c)
            : null;
        if (svg != null)
        {
            svg.Position = new Vector2((ICON - 20) * 0.5f, (ICON - 20) * 0.5f);
            tile.AddChild(svg);
        }
        else
        {
            var l = HudText.Glyph(Glyphs.TryGetValue(name, out var glyph) ? glyph : (name.Length >= 2 ? name[..2] : name),
                HudTheme.GlyphRow, c);
            l.HorizontalAlignment = HorizontalAlignment.Center;
            l.VerticalAlignment = VerticalAlignment.Center;
            l.Size = new Vector2(ICON, ICON);
            tile.AddChild(l);
        }

        if (kind == "deadly")
        {
            tile.TreeEntered += () =>
            {
                var tw = tile.CreateTween().SetLoops();
                tw.TweenProperty(tile, "modulate", new Color(1.18f, 0.88f, 0.88f, 1.0f), 0.45)
                    .SetTrans(Tween.TransitionType.Sine).SetEase(Tween.EaseType.InOut);
                tw.TweenProperty(tile, "modulate", Colors.White, 0.45)
                    .SetTrans(Tween.TransitionType.Sine).SetEase(Tween.EaseType.InOut);
            };
        }
        return tile;
    }

    public float HpFraction() => Fraction(_hp, _hpMax);
    public float hp_fraction() => HpFraction();

    public string HpText() => $"{_hp} / {_hpMax}";
    public string hp_text() => HpText();

    /// <summary>The Hero's Pw now, from the last status.</summary>
    public int Pw => _pw;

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

    /// <summary>Status icon i's tile, for tests; null past the row.</summary>
    public Control? IconTile(int i)
    {
        int n = 0;
        foreach (Node c in _iconRow.GetChildren())
            if (!c.IsQueuedForDeletion() && n++ == i)
                return (Control)c;
        return null;
    }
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
