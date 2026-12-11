using System.Collections.Generic;
using System.Text.RegularExpressions;
using Godot;
using Godot.Collections;

namespace NetHack3D;

/// <summary>
/// The Hero's vitals at the bottom centre, above the bottom row: HP bar on the left, Pw bar on the
/// right, their inner ends tucked under the Lvl diamond with a thin XP bar under it, and the
/// condition icons in the bars' row, before the HP bar, each with a tooltip. The numbers come from the Core's status fields ("HP:9", "(16)"); this only
/// draws them. The look: glass-tube bars (HudTheme.MakeGlassBarMaterial), bronze-framed condition icons, a serif face.
/// </summary>
[GlobalClass]
public partial class Vitals : Control
{
    private const float BarLength = 250.0f;
    private const float BarHeight = 20.0f;
    public static readonly Vector2 BAR = new(BarLength, BarHeight);
    private const float Tuck = 8.0f; // a bar's inner end is Tuck + 3 from the diamond's centre: wholly under the diamond
    private const float Diamond = 36.0f; // the Lvl diamond's side: its half-diagonal (DiamondReach) covers the bars' rounded inner ends
    public const float WIDTH = 2.0f * (BarLength + 3.0f + Tuck); // the two bars, meeting under the diamond (3: where their old frames were)
    public const float ICON = 34.0f;
    private const float BarsY = 18.0f; // the bars' top in the control: room for the diamond's tip (DiamondCentreY below, DiamondReach up)
    private const float XpRoom = 20.0f; // under the bars: the XP bar's frame (XpTop + XpHeight + 2 XpFrame - BarHeight) and 3 px of air
    public const float HEIGHT = BarsY + BarHeight + XpRoom; // the diamond's tip to just under the XP bar
    private const float DiamondCentreY = 8.0f; // the diamond's centre below the bars' top
    private const float DiamondReach = 25.5f; // the diamond's half-diagonal: its tip above (and below) its centre
    private const float MarkX = 9.0f; // the enhance mark's left edge, right of the diamond's centre
    private const float LevelLabelHeight = 32.0f;
    private const float XpWidth = 110.0f; // the XP bar, under the bars' inner ends
    private const float XpHeight = 4.0f;
    private const float XpTop = 29.0f; // the XP bar's frame below the bars' top
    private const float XpFrame = 2.0f; // the frame round the XP bar
    private const float LowHpShare = 0.30f; // HP at or under this share of its max pulses the bar

    private static readonly Color MarkPulseLow = new(1, 1, 1, 0.55f); // the ▲ enhance mark's pulse, at its faintest
    private static readonly Color DeadlyPulseHigh = new(1.18f, 0.88f, 0.88f, 1.0f); // a deadly icon's pulse, at its reddest

    private static readonly System.Collections.Generic.Dictionary<string, Color> KindColors = new()
    {
        ["deadly"] = HudTheme.StatusDeadly,
        ["bad"] = HudTheme.StatusBad,
        ["info"] = HudTheme.StatusNote,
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
    private readonly Array<Dictionary> _icons = new();

    private readonly Bar _hpBar;
    private readonly Bar _pwBar;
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

    /// <summary>What shows on screen: the bars and level diamond, and the status icons before the HP bar; for tests.</summary>
    public Rect2 ShownRect()
    {
        var r = GetGlobalRect();
        int n = _iconRow.GetChildCount(); // old tiles leave the row before they are freed
        if (n == 0)
            return r;
        float w = n * ICON + (n - 1) * HudTheme.TileGap;
        var icons = new Rect2(r.Position.X + IconRowRight - w, r.Position.Y + IconY, w, ICON);
        return r.Merge(icons);
    }

    /// <summary>The level diamond's centre on screen, where a click raises a skill; for tests.</summary>
    public Vector2 DiamondCenter() => _diamond.GetGlobalTransform() * (_diamond.Size / 2.0f);

    private const float IconRowWidth = 6 * ICON + 5 * HudTheme.TileGap; // room for six icons, right-aligned
    /// <summary>How far the vitals reach left of the screen's centre: half the bars and the six status icons' room.</summary>
    public const float LeftReach = WIDTH / 2.0f - IconRowRight + IconRowWidth;
    private const float IconRowRight = -3.0f - HudTheme.TileGap; // the icons end TileGap (and 3) before the HP bar
    private const float IconY = BarsY + BarHeight / 2.0f - ICON / 2.0f; // centred on the bars

    private const float MarkSize = 18.0f;
    private readonly TipPanel _diamond;
    private readonly ShaderMaterial _diamondMat;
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
            _markPulse.TweenProperty(_enhanceMark, "modulate", MarkPulseLow, 0.8)
                .SetTrans(Tween.TransitionType.Sine).SetEase(Tween.EaseType.InOut);
            _markPulse.TweenProperty(_enhanceMark, "modulate", Colors.White, 0.8)
                .SetTrans(Tween.TransitionType.Sine).SetEase(Tween.EaseType.InOut);
        }
    }

    private void DiamondFrame(bool gold) =>
        HudTheme.SetPanelFrame(_diamondMat, gold ? HudTheme.GoldAccent : null, gold ? HudTheme.HoverGold : null);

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
        var (hpMat, hpLabel) = MakeBar(new Vector2(0, y), HudTheme.HpTrough, HudTheme.HpFillTop, HudTheme.HpFillBottom, mirrorX: false);
        _hpBar = new Bar(hpMat, hpLabel, healFlash: 0.75f);
        var (pwMat, pwLabel) = MakeBar(new Vector2(WIDTH - BAR.X, y), HudTheme.PwTrough, HudTheme.PwFillTop, HudTheme.PwFillBottom, mirrorX: true);
        _pwBar = new Bar(pwMat, pwLabel, healFlash: 0.65f);

        _diamond = new TipPanel
        {
            Size = new Vector2(Diamond, Diamond),
            PivotOffset = new Vector2(Diamond / 2.0f, Diamond / 2.0f),
            Rotation = Mathf.Pi / 4.0f,
            Position = new Vector2((WIDTH - Diamond) / 2.0f, y + DiamondCentreY - Diamond / 2.0f),
            MouseFilter = MouseFilterEnum.Ignore,
            ZIndex = 1, // over the bars' inner ends
        };
        _diamondMat = HudTheme.ApplyPanelShader(_diamond, HudTheme.ObsidianDeep, borderPx: 2.0f, cornerRadius: 2.0f, cornerAccent: 1.0f, margin: 0);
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
            Position = new Vector2(WIDTH / 2.0f + MarkX, y + DiamondCentreY - DiamondReach - 2.0f), // its top 2 px over the diamond's tip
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
        _levelLabel.Position = new Vector2((WIDTH - Diamond) / 2.0f, y + DiamondCentreY - LevelLabelHeight / 2.0f + 2.0f);
        _levelLabel.Size = new Vector2(Diamond, LevelLabelHeight);
        _levelLabel.ZIndex = 1;
        AddChild(_levelLabel);

        var xpFrame = new Panel
        {
            Position = new Vector2((WIDTH - XpWidth) / 2.0f - XpFrame, y + XpTop),
            Size = new Vector2(XpWidth + 2 * XpFrame, XpHeight + 2 * XpFrame),
            MouseFilter = MouseFilterEnum.Ignore,
        };
        HudTheme.ApplyPanelShader(xpFrame, HudTheme.ObsidianDeep, borderPx: 1.0f, cornerRadius: 2.0f, cornerAccent: 0.0f, margin: 0);
        AddChild(xpFrame);

        _xpMat = HudTheme.MakeBarMaterial(
            new Vector2(XpWidth, XpHeight),
            HudTheme.XpFillTop,
            HudTheme.XpFillBottom,
            HudTheme.XpTrough,
            mirrorX: false);
        _xpMat.SetShaderParameter("fill_ratio", 0.0f);
        _xpMat.SetShaderParameter("lag_ratio", 0.0f);
        var xpRect = new ColorRect
        {
            Position = new Vector2((WIDTH - XpWidth) / 2.0f, y + XpTop + XpFrame),
            Size = new Vector2(XpWidth, XpHeight),
            Material = _xpMat,
            MouseFilter = MouseFilterEnum.Ignore,
        };
        AddChild(xpRect);
    }

    public override void _Process(double delta)
    {
        float dt = (float)delta;
        bool hp = _hpBar.Tick(dt, HpFraction());
        bool pw = _pwBar.Tick(dt, PwFraction());
        if (!hp && !pw)
            SetProcess(false);
    }

    /// <summary>
    /// A label in the HUD's serif face, outlined so it reads over the 3D view.
    /// </summary>
    public static Label TextLabel(int px, Color color)
    {
        var l = new Label { MouseFilter = MouseFilterEnum.Ignore };
        l.AddThemeFontOverride("font", HudButton.SerifFont);
        l.AddThemeFontSizeOverride("font_size", px);
        l.AddThemeColorOverride("font_color", color);
        HudText.Outline(l);
        return l;
    }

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

        var l = TextLabel(HudTheme.TextBody, HudTheme.BarFigures);
        l.HorizontalAlignment = HorizontalAlignment.Center;
        l.VerticalAlignment = VerticalAlignment.Center;
        l.Position = pos + new Vector2(0, -1);
        l.Size = BAR;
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

    private void DrawValues()
    {
        float hpFrac = HpFraction();
        float pwFrac = PwFraction();

        bool first = !_hasApplied;
        _hasApplied = true;
        bool hpRuns = _hpBar.Set(hpFrac, first);
        bool pwRuns = _pwBar.Set(pwFrac, first);
        if (hpRuns || pwRuns)
            SetProcess(true);

        _hpBar.Show(hpFrac, HpText());
        _hpBar.Pulse(hpFrac > 0f && hpFrac <= LowHpShare);
        _pwBar.Show(pwFrac, PwText());

        _levelLabel.Text = _level.ToString();
        _xpMat.SetShaderParameter("fill_ratio", _xp);
        _xpMat.SetShaderParameter("lag_ratio", _xp);

        HudTheme.Clear(_iconRow);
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
            var l = HudText.Glyph(name.Length >= 2 ? name[..2] : name,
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
                tw.TweenProperty(tile, "modulate", DeadlyPulseHigh, 0.45)
                    .SetTrans(Tween.TransitionType.Sine).SetEase(Tween.EaseType.InOut);
                tw.TweenProperty(tile, "modulate", Colors.White, 0.45)
                    .SetTrans(Tween.TransitionType.Sine).SetEase(Tween.EaseType.InOut);
            };
        }
        return tile;
    }

    public float HpFraction() => Fraction(_hp, _hpMax);

    public string HpText() => $"{_hp} / {_hpMax}";

    /// <summary>The Hero's Pw now, from the last status.</summary>
    public int Pw => _pw;

    public float PwFraction() => Fraction(_pw, _pwMax);

    public string PwText() => $"{_pw} / {_pwMax}";

    /// <summary>Status icon i's tile, for tests; null past the row.</summary>
    public Control? IconTile(int i) =>
        i >= 0 && i < _iconRow.GetChildCount() ? _iconRow.GetChild<Control>(i) : null;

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

    /// <summary>
    /// The HP or Pw bar: on a loss the lost part stays a moment, then drains behind the fill (the lag);
    /// on a gain the bar fills at once and flashes.
    /// </summary>
    private sealed class Bar
    {
        private const float Epsilon = 0.001f; // a change smaller than this is no change
        private const float LagHoldSeconds = 0.24f;
        private const float LagDrainPerSecond = 1.15f;
        private const float FlashFadePerSecond = 2.8f;

        private readonly ShaderMaterial _mat;
        private readonly Label _label;
        private readonly float _healFlash;
        private float _lag = 1.0f;
        private float _hold;
        private float _flash;

        public Bar(ShaderMaterial mat, Label label, float healFlash)
        {
            _mat = mat;
            _label = label;
            _healFlash = healFlash;
        }

        /// <summary>A new fraction: true when the lag or flash now has to run (`first`: the bar starts there, still).</summary>
        public bool Set(float frac, bool first)
        {
            if (first)
            {
                _lag = frac;
                return false;
            }
            if (frac < _lag - Epsilon)
            {
                _hold = LagHoldSeconds;
                return true;
            }
            if (frac > _lag + Epsilon)
            {
                _lag = frac;
                _flash = _healFlash;
                return true;
            }
            return false;
        }

        public void Show(float frac, string text)
        {
            _mat.SetShaderParameter("fill_ratio", frac);
            _mat.SetShaderParameter("lag_ratio", _lag);
            _label.Text = text;
        }

        /// <summary>The low-HP pulse on or off.</summary>
        public void Pulse(bool on) => _mat.SetShaderParameter("pulse_strength", on ? 1.0f : 0.0f);

        /// <summary>One frame of the lag and flash; false once both are done.</summary>
        public bool Tick(float dt, float target)
        {
            bool active = false;
            if (_lag > target + Epsilon)
            {
                active = true;
                if (_hold > 0f)
                    _hold = Mathf.Max(0f, _hold - dt);
                else
                    _lag = Mathf.MoveToward(_lag, target, dt * LagDrainPerSecond);
                _mat.SetShaderParameter("lag_ratio", _lag);
            }
            if (_flash > Epsilon)
            {
                active = true;
                _flash = Mathf.Max(0f, _flash - dt * FlashFadePerSecond);
                _mat.SetShaderParameter("heal_flash", _flash);
            }
            return active;
        }
    }
}
