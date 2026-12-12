using Godot;

namespace NetHack3D;

/// <summary>
/// The game's logo on the title screen (logo 1, "Engraved", developer's pick 2026-12-12): "Nethermost" in Cinzel
/// Decorative Bold (SIL OFL, Assets/Fonts/CinzelDecorative-OFL.txt), mixed case (its lowercase draws as small capitals),
/// filled with a vertical gold gradient (hud_logo.gdshader) over a black drop and a soft gold glow; under it two
/// hairlines fading outwards with a ◆ between them. Its size is the logo's own, outside the text scale.
/// </summary>
public partial class TitleLogo : VBoxContainer
{
    private const string Word = "Nethermost";
    /// <summary>The logo's size at the reference window (1280×800); a smaller one scales it down (<see cref="SetLogoSize"/>).</summary>
    public const int FullSize = 112;

    // The logo's own face, not a HUD role's (HudButton keeps those): nothing else draws in it.
    private static readonly FontFile Face = GD.Load<FontFile>("res://Assets/Fonts/CinzelDecorative-Bold.ttf");
    private static Shader? _shader;
    private static Shader GradientShader => _shader ??= GD.Load<Shader>("res://Shaders/hud_logo.gdshader");

    // At FullSize, as the picked artboard draws it; a smaller logo scales them with it.
    private const float Tracking = 0.04f;     // letter-spacing, of the size
    private const float Drop = 3f;            // the black shadow's drop
    private const float GlowReach = 48f;      // how far the gold glow reaches past the letters
    private const float GlowAlpha = 0.17f;
    private const float GlowMidAt = 0.55f, GlowMidAlpha = GlowAlpha * 0.4f; // a soft shoulder, not a cone
    private const float GlowTall = 0.5f;      // its reach above and below, of its reach to the sides (the word is long)
    private const float RuleGap = 18f;        // logo to the hairlines
    private const float RuleLength = 158f;
    private const float RuleSpace = 14f;      // hairline to the ◆
    private const int PipSize = 17;
    private const int MinPipSize = 8;
    private const int HairlineSteps = 64;     // the fading line's texture, stretched to its length

    private readonly FontVariation _font = new() { BaseFont = Face };
    private readonly Control _word = new() { MouseFilter = MouseFilterEnum.Ignore, SizeFlagsHorizontal = SizeFlags.ShrinkCenter };
    private readonly TextureRect _glow;
    private readonly Label _shadow;
    private readonly Label _gold;
    private readonly ShaderMaterial _gradient = new() { Shader = GradientShader };
    private readonly Control _ruleGap = new() { MouseFilter = MouseFilterEnum.Ignore };
    private readonly HBoxContainer _rule = new() { MouseFilter = MouseFilterEnum.Ignore, SizeFlagsHorizontal = SizeFlags.ShrinkCenter };
    private readonly TextureRect[] _hairlines = new TextureRect[2];
    private readonly Label _pip;
    private float _lineAbove;

    public TitleLogo()
    {
        MouseFilter = MouseFilterEnum.Ignore;
        AddThemeConstantOverride("separation", 0);
        AddChild(_word);
        _glow = new TextureRect
        {
            Texture = new GradientTexture2D
            {
                Fill = GradientTexture2D.FillEnum.Radial,
                FillFrom = new Vector2(0.5f, 0.5f),
                FillTo = new Vector2(0.5f, 0f), // the rect's edge: an ellipse as wide and tall as the glow's room
                Gradient = new Gradient
                {
                    Offsets = new[] { 0f, GlowMidAt, 1f },
                    Colors = new[] { HudTheme.GoldAccent with { A = GlowAlpha }, HudTheme.GoldAccent with { A = GlowMidAlpha }, HudTheme.GoldAccent with { A = 0 } },
                },
            },
            ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
            StretchMode = TextureRect.StretchModeEnum.Scale,
            MouseFilter = MouseFilterEnum.Ignore,
        };
        _word.AddChild(_glow);
        _shadow = Letters(Colors.Black);
        _word.AddChild(_shadow);
        _gold = Letters(Colors.White);
        _gold.Material = _gradient;
        _gradient.SetShaderParameter("gold", HudTheme.GoldAccent);
        _word.AddChild(_gold);

        AddChild(_ruleGap);
        AddChild(_rule);
        _hairlines[0] = Hairline(outwards: -1);
        _rule.AddChild(_hairlines[0]);
        _pip = new Label { Text = "◆", MouseFilter = MouseFilterEnum.Ignore, VerticalAlignment = VerticalAlignment.Center };
        _pip.AddThemeFontOverride("font", HudButton.SerifFont);
        _pip.AddThemeColorOverride("font_color", HudTheme.GoldAccent);
        _rule.AddChild(_pip);
        _hairlines[1] = Hairline(outwards: 1);
        _rule.AddChild(_hairlines[1]);
        SetLogoSize(FullSize);
    }

    private Label Letters(Color c)
    {
        var l = new Label { Text = Word, MouseFilter = MouseFilterEnum.Ignore };
        l.AddThemeFontOverride("font", _font);
        l.AddThemeColorOverride("font_color", c);
        return l;
    }

    /// <summary>A 1 px line fading out towards its outer end (`outwards` -1: the left one, 1: the right one).</summary>
    private static TextureRect Hairline(int outwards) => new()
    {
        Texture = new GradientTexture2D
        {
            Width = HairlineSteps,
            Height = 1,
            FillFrom = new Vector2(outwards < 0 ? 0 : 1, 0),
            FillTo = new Vector2(outwards < 0 ? 1 : 0, 0),
            Gradient = new Gradient { Colors = new[] { HudTheme.BronzeMid with { A = 0 }, HudTheme.BronzeMid } },
        },
        ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
        StretchMode = TextureRect.StretchModeEnum.Scale,
        SizeFlagsVertical = SizeFlags.ShrinkCenter,
        MouseFilter = MouseFilterEnum.Ignore,
    };

    /// <summary>From the top of the letters' line down to their em box (the logo's size): where the artboard measures from.</summary>
    public float LineAbove() => _lineAbove;

    /// <summary>The logo at `size` pixels (the letters' em); its drop, glow and hairlines scale with it.</summary>
    public void SetLogoSize(int size)
    {
        float k = size / (float)FullSize;
        _font.SpacingGlyph = Mathf.RoundToInt(Tracking * size);
        foreach (var l in new[] { _shadow, _gold })
            l.AddThemeFontSizeOverride("font_size", size);
        var box = _gold.GetMinimumSize();
        _gold.Position = Vector2.Zero;
        _gold.Size = box;
        _shadow.Position = new Vector2(0, Mathf.Round(Drop * k));
        _shadow.Size = box;
        float reach = GlowReach * k;
        _glow.Position = new Vector2(-reach, -reach * GlowTall);
        _glow.Size = box + new Vector2(2 * reach, 2 * reach * GlowTall);
        _word.CustomMinimumSize = box;
        // The gradient spans the em box centred on the line, as CSS's line-height 1 lays it out.
        float a = _font.GetAscent(size), d = _font.GetDescent(size);
        float top = _lineAbove = (a + d - size) / 2f;
        _gradient.SetShaderParameter("top", top);
        _gradient.SetShaderParameter("bottom", top + size);

        _ruleGap.CustomMinimumSize = new Vector2(0, Mathf.Max(0, Mathf.Round(RuleGap * k - top))); // from the em box's foot, not the line's
        _rule.AddThemeConstantOverride("separation", Mathf.RoundToInt(RuleSpace * k));
        foreach (var h in _hairlines)
            h.CustomMinimumSize = new Vector2(Mathf.Round(RuleLength * k), 1);
        _pip.AddThemeFontSizeOverride("font_size", Mathf.Max(MinPipSize, Mathf.RoundToInt(PipSize * k)));
    }
}
