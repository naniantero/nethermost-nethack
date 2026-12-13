using System.Collections.Generic;
using System.Linq;
using Godot;
using NetHack3D.Core;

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
    private const float Diamond = 50.0f; // the Lvl diamond's side: its half-diagonal (DiamondReach) covers the bars' rounded inner ends
    public const float WIDTH = 2.0f * (BarLength + 3.0f + Tuck); // the two bars, meeting under the diamond (3: where their old frames were)
    public const float ICON = 34.0f;
    private const float BarsY = DiamondReach - DiamondCentreY; // the bars' top in the control: room for the diamond's tip (DiamondCentreY below, DiamondReach up)
    private const float XpRoom = XpTop + XpHeight + 2 * XpFrame - BarHeight + 3; // under the bars: the XP bar's frame (XpTop + XpHeight + 2 XpFrame - BarHeight) and 3 px of air
    public const float HEIGHT = BarsY + BarHeight + XpRoom; // the diamond's tip to just under the XP bar
    private const float DiamondCentreY = BarHeight / 2; // the diamond's centre below the bars' top
    private const float DiamondReach = 36.0f; // half-diagonal rounded up to a whole pixel
    private const float MarkX = 13.0f; // the enhance mark's left edge, right of the diamond's centre
    private const float LevelLabelHeight = 32.0f;
    private const float LevelCaptionRise = 9.0f; // the Lvl caption's centre above the diamond's centre
    private const float LevelFigureDrop = 6.0f; // the level number's centre below it, under the caption
    private const float XpWidth = 110.0f; // the XP bar, under the bars' inner ends
    private const float XpHeight = 4.0f;
    private const float XpTop = DiamondCentreY + DiamondReach; // the XP bar's frame below the bars' top
    private const float XpFrame = 2.0f; // the frame round the XP bar

    private static readonly Color MarkPulseLow = new(1, 1, 1, 0.55f); // the ▲ enhance mark's pulse, at its faintest
    private static readonly Color DeadlyPulseHigh = new(1.18f, 0.88f, 0.88f, 1.0f); // a deadly icon's pulse, at its reddest

    private static readonly System.Collections.Generic.Dictionary<ConditionKind, Color> KindColors = new()
    {
        [ConditionKind.Deadly] = HudTheme.StatusDeadly,
        [ConditionKind.Bad] = HudTheme.StatusBad,
        [ConditionKind.Info] = HudTheme.StatusNote,
    };

    private int _hp;
    private int _hpMax;
    private int _pw;
    private int _pwMax;
    private int _level;
    private float _xp; // progress to the next level, 0..1
    private bool _hasApplied;
    private readonly List<Condition> _icons = new(); // the status words shown as icons, in order (Conditions.Of)

    /// <summary>Node names of the HP bar's, the Pw bar's and the level diamond's text, for readers of the HUD (the agent testers).</summary>
    public const string HpTextName = "HpText", PwTextName = "PwText", LevelTextName = "LevelText";

    /// <summary>The level diamond's caption, over its number, and its node's name (the agent testers read it with the number).</summary>
    public const string LevelCaption = "LVL", LevelCaptionName = "LevelCaption";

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
        SetBottom(HudTheme.BottomEdge); // Main.LayoutBottom again on every resize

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
        hpLabel.Name = HpTextName;
        _hpBar = new Bar(hpMat, hpLabel, "HP", healFlash: 0.75f);
        var (pwMat, pwLabel) = MakeBar(new Vector2(WIDTH - BAR.X, y), HudTheme.PwTrough, HudTheme.PwFillTop, HudTheme.PwFillBottom, mirrorX: true);
        pwLabel.Name = PwTextName;
        _pwBar = new Bar(pwMat, pwLabel, "Pw", healFlash: 0.65f);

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
        // A fine inset line around the level, separated from the bevel by a dark groove.
        var inset = new Panel
        {
            Position = new Vector2(3, 3),
            Size = _diamond.Size - new Vector2(6, 6),
            MouseFilter = MouseFilterEnum.Ignore,
        };
        HudTheme.ApplyPanelShader(inset, new Color("282034"), borderPx: 1, cornerRadius: 1,
            cornerAccent: 0.6f, margin: 0);
        _diamond.AddChild(inset);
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

        _levelLabel = TextLabel(HudTheme.TextTitle, HudTheme.BarFigures);
        _levelLabel.Name = LevelTextName;
        _levelLabel.HorizontalAlignment = HorizontalAlignment.Center;
        _levelLabel.VerticalAlignment = VerticalAlignment.Center;
        // The line box centres ascent + descent; the digits have no descent, so 2 px down puts them where they're meant.
        _levelLabel.Position = new Vector2((WIDTH - Diamond) / 2.0f, y + DiamondCentreY + LevelFigureDrop - LevelLabelHeight / 2.0f + 2.0f);
        _levelLabel.Size = new Vector2(Diamond, LevelLabelHeight);
        _levelLabel.ZIndex = 1;
        AddChild(_levelLabel);

        // Keep the caption upright over the rotated panel.
        var levelCaption = HudText.Make(TextRole.Caption, LevelCaption, HudTheme.GoldAccent);
        levelCaption.Name = LevelCaptionName;
        HudText.Outline(levelCaption);
        levelCaption.HorizontalAlignment = HorizontalAlignment.Center;
        levelCaption.VerticalAlignment = VerticalAlignment.Center;
        levelCaption.Position = new Vector2((WIDTH - Diamond) / 2.0f, y + DiamondCentreY - LevelCaptionRise - LevelLabelHeight / 2.0f);
        levelCaption.Size = new Vector2(Diamond, LevelLabelHeight);
        levelCaption.ZIndex = 1;
        AddChild(levelCaption);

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
            HudTheme.XpTrough);
        _xpMat.SetShaderParameter("fill_ratio", 0.0f);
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

        var l = TextLabel(HudTheme.TextLarge, HudTheme.BarFigures);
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
    public void Apply(Snapshot s)
    {
        if (s.Status.Count == 0)
            return;
        // The status line's figures, not Snapshot.Hp: the bars show what the bottom line says.
        _hp = StatusLine.Number(s, "hp");
        _hpMax = StatusLine.Number(s, "hpmax");
        _pw = StatusLine.Pw(s);
        _pwMax = StatusLine.Number(s, "enemax");
        _level = StatusLine.Number(s, "xp");

        // The Core sends the percent only with a percent rule on experience (nethackrc).
        int expPercent = s.StatusInfo.TryGetValue("exp", out var exp) ? exp.Percent : 0;
        _xp = Mathf.Clamp(expPercent / 100.0f, 0.0f, 1.0f);

        var icons = Conditions.Of(s);
        // The same icons keep their tiles (and a deadly one its pulse); a new list builds the row again.
        if (!icons.SequenceEqual(_icons))
        {
            _icons.Clear();
            _icons.AddRange(icons);
            HudTheme.Clear(_iconRow);
            foreach (var c in _icons)
                _iconRow.AddChild(MakeIcon(c));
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
        _hpBar.Pulse(Conditions.LowHp(_hp, _hpMax));
        _pwBar.Show(pwFrac, PwText());

        _levelLabel.Text = _level.ToString();
        _xpMat.SetShaderParameter("fill_ratio", _xp);
    }

    /// <summary>
    /// A framed square with the icon's symbol, coloured by how urgent it is; hovering shows its tip.
    /// </summary>
    private static Control MakeIcon(Condition cond)
    {
        var tile = new TipPanel { CustomMinimumSize = new Vector2(ICON, ICON) };
        bool deadly = cond.Kind == ConditionKind.Deadly;
        Color c = KindColors[cond.Kind];
        Color bg = new(c.R * 0.22f, c.G * 0.20f, c.B * 0.18f, 0.92f);
        HudTheme.ApplyPanelShader(
            tile,
            bg,
            borderPx: HudTheme.SlotBorder,
            cornerRadius: HudTheme.SlotRadius,
            cornerAccent: deadly ? 1.0f : 0.45f,
            margin: 0,
            frameMid: deadly ? c : HudTheme.BronzeMid,
            frameBright: deadly ? c.Lightened(0.25f) : HudTheme.BronzeBright);
        tile.TooltipText = cond.Tip;

        TextureRect? svg = IconNames.TryGetValue(cond.Name, out var iconKey)
            ? HudTheme.MakeIconRect(iconKey, new Vector2(20, 20), c)
            : null;
        if (svg != null)
        {
            svg.Position = new Vector2((ICON - 20) * 0.5f, (ICON - 20) * 0.5f);
            tile.AddChild(svg);
        }
        else
        {
            var l = HudText.Glyph(cond.Name.Length >= 2 ? cond.Name[..2] : cond.Name,
                HudTheme.GlyphRow, c);
            l.HorizontalAlignment = HorizontalAlignment.Center;
            l.VerticalAlignment = VerticalAlignment.Center;
            l.Size = new Vector2(ICON, ICON);
            tile.AddChild(l);
        }

        if (deadly)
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

    public float PwFraction() => Fraction(_pw, _pwMax);

    public string PwText() => $"{_pw} / {_pwMax}";

    /// <summary>Status icon i's tile, for tests; null past the row.</summary>
    public Control? IconTile(int i) =>
        i >= 0 && i < _iconRow.GetChildCount() ? _iconRow.GetChild<Control>(i) : null;

    private static float Fraction(int n, int most) =>
        most > 0 ? Mathf.Clamp((float)n / most, 0.0f, 1.0f) : 0.0f;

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
        private readonly string _caption;
        private readonly float _healFlash;
        private float _lag = 1.0f;
        private float _hold;
        private float _flash;

        /// <param name="caption">The word before the figures ("HP"): the bars differ by more than colour.</param>
        public Bar(ShaderMaterial mat, Label label, string caption, float healFlash)
        {
            _mat = mat;
            _label = label;
            _caption = caption;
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
            _label.Text = $"{_caption} {text}";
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
