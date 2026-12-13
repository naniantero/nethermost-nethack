using System.Collections.Generic;
using Godot;
using NetHack3D.Core;

namespace NetHack3D;

/// <summary>
/// Shared Forged Bronze &amp; Obsidian visual system for the HUD: palette tokens,
/// pixel-crisp canvas_item ShaderMaterials, SVG icon loading, and game-feel micro-tweens.
/// </summary>
public static class HudTheme
{
    // Forged Bronze & Obsidian palette
    public static readonly Color ObsidianBg = new(0.065f, 0.052f, 0.042f, 0.91f);
    public static readonly Color ObsidianDeep = new(0.045f, 0.036f, 0.028f, 0.95f);
    public static readonly Color BronzeBright = new(0.86f, 0.71f, 0.43f, 1.0f);
    public static readonly Color BronzeMid = new(0.56f, 0.43f, 0.24f, 1.0f);
    public static readonly Color BronzeDark = new(0.22f, 0.16f, 0.09f, 1.0f);
    public static readonly Color GoldAccent = new(0.96f, 0.82f, 0.48f, 1.0f);
    public static readonly Color ParchmentText = new(0.90f, 0.84f, 0.72f, 1.0f);
    public static readonly Color MutedSepia = new(0.60f, 0.52f, 0.40f, 1.0f);
    public static readonly Color HoverGold = new(1.0f, 0.85f, 0.4f, 1.0f);   // text under the pointer (framed buttons); a picked or selected Row
    public static readonly Color FieldWell = new(0.03f, 0.024f, 0.018f, 0.96f); // a text field's fill: darker than the dialog
    public static readonly Color CursorGold = new(1.0f, 0.82f, 0.4f, 1.0f);
    public static readonly Color ArmorSteel = new(0.84f, 0.88f, 0.94f, 1.0f); // AC: LevelInfo's tile and icon, the sheet's AC line (ticket 52, 4a)  // the keys'/pad's cursor and focus frame

    // Refined BUC border tones (uncursed stays quiet so blessed/cursed pop as real signal)
    public static readonly Color BucBlessed = new(0.38f, 0.76f, 0.96f, 1.0f);
    public static readonly Color BucCursed = new(0.92f, 0.28f, 0.22f, 1.0f);
    public static readonly Color WarnAmber = new(0.95f, 0.62f, 0.28f, 1.0f);  // a number that is chancy (a spell's failure %)
    public static readonly Color DangerRed = new(1.0f, 0.38f, 0.34f, 1.0f);   // a number that is bad (likely to fail, too little Pw)

    // Status icons by kind (Vitals' row; the sheet's conditions are "bad")
    public static readonly Color StatusDeadly = new(1.0f, 0.35f, 0.28f, 1.0f);
    public static readonly Color StatusBad = new(0.85f, 0.4f, 0.9f, 1.0f);
    public static readonly Color StatusNote = new(0.9f, 0.75f, 0.45f, 1.0f);

    // The vitals' bars (fill top, fill bottom, trough) and their figures
    public static readonly Color HpFillTop = new(0.88f, 0.21f, 0.16f, 1.0f);
    public static readonly Color HpFillBottom = new(0.42f, 0.05f, 0.05f, 1.0f);
    public static readonly Color HpTrough = new(0.06f, 0.025f, 0.025f, 0.92f);
    public static readonly Color PwFillTop = new(0.32f, 0.56f, 0.98f, 1.0f);
    public static readonly Color PwFillBottom = new(0.07f, 0.15f, 0.48f, 1.0f);
    public static readonly Color PwTrough = new(0.025f, 0.03f, 0.075f, 0.92f);
    public static readonly Color XpFillTop = new(0.98f, 0.82f, 0.36f, 1.0f);
    public static readonly Color XpFillBottom = new(0.62f, 0.44f, 0.14f, 1.0f);
    public static readonly Color XpTrough = new(0.10f, 0.08f, 0.05f, 0.9f);
    public static readonly Color BarFigures = new(1.0f, 0.95f, 0.88f, 1.0f); // "12(16)" on the HP and Pw bars

    // Message kinds: the fading log's tints and the history window's (two sets: ticket 52, decision 6)
    public static readonly Color LogCombat = new(0.98f, 0.82f, 0.72f, 1.0f);
    public static readonly Color LogItem = new(0.96f, 0.88f, 0.64f, 1.0f);
    public static readonly Color HistoryCombat = new(1.0f, 0.55f, 0.45f, 1.0f);
    public static readonly Color HistoryItem = new(0.95f, 0.82f, 0.45f, 1.0f);
    public static readonly Color MapBoulder = new(0.78f, 0.74f, 0.66f, 1.0f); // the Map view's `0` (agent-tester issue 90)
    public static readonly Color MapTrap = new(0.85f, 0.45f, 0.9f, 1.0f);     // the Map view's `^`: NetHack's trap magenta

    /// <summary>A spell school's colour: its star in the Spells view and its spell slots.</summary>
    private static readonly System.Collections.Generic.Dictionary<string, Color> SchoolColors = new()
    {
        ["attack"] = new Color(1.0f, 0.45f, 0.3f),
        ["healing"] = new Color(0.4f, 1.0f, 0.5f),
        ["divination"] = new Color(0.72f, 0.62f, 1.0f),
        ["enchantment"] = new Color(1.0f, 0.6f, 1.0f),
        ["clerical"] = new Color(1.0f, 0.95f, 0.6f),
        ["escape"] = new Color(0.6f, 1.0f, 1.0f),
        ["matter"] = new Color(0.9f, 0.7f, 0.4f),
    };

    public static Color SchoolColor(string school) => SchoolColors.TryGetValue(school, out var c) ? c : ParchmentText;

    /// <summary>A spell's fail figure: a sure spell reads plain; a chancy one in amber, a likely failure in red.</summary>
    public static Color FailColor(int fail) => SpellsList.RiskOf(fail) switch
    {
        FailRisk.Sure => ParchmentText,
        FailRisk.Chancy => WarnAmber,
        _ => DangerRed,
    };

    // Spacing: a 4-px grid. See docs/design-system.md for which goes where.
    public const int SpaceXs = 2;
    public const int SpaceS = 4;
    public const int SpaceM = 8;
    public const int SpaceL = 12;
    public const int SpaceXl = 16;
    public const int SpaceXxl = 24;

    public const int Edge = SpaceL;        // screen edge to a docked panel
    public const int PanelPad = SpaceL;    // docked panel's frame to its content (Here panel, getpos bar)
    public const int PopoverPad = SpaceM;  // tips, context lists
    public const int TilePad = 6;          // slot/tile frame to its content (the frame itself is ~2 px)
    public const int TileGap = 6;          // between tiles and slots
    public const int SectionGap = SpaceL;  // between groups in a panel
    public const int HeadingGap = SpaceM;  // section heading to its content
    public const int GroupGap = SpaceXl;   // between sections of a list (an item Menu's groups): twice HeadingGap
    public const int PanelGap = SpaceXl;   // between two docked panels
    public const int DialogPad = SpaceXl;  // a modal dialog's frame to its content (menus, sheet, settings)
    public const int RowGap = SpaceXs;     // between rows of a list (rows carry their own padding)
    public const int IconButton = 40;      // an Icon button's side (Hub, Favourites) until PlaceCorners gives them LevelInfo's height
    public static readonly Godot.Vector2 IconButtonSize = new(IconButton, IconButton);
    public const float BottomRow = 64 + 2 * PanelPad; // the bottom row's height under the vitals: the Here panel's least height

    // Type scale (serif). Use it through HudText roles; Vitals.TextLabel only for text over the 3D view
    public const int TextSmall = 12;    // letters, counts, slot names
    public const int TextBody = 14;     // info rows, list rows, section headings
    public const int TextLarge = 16;    // dialog list rows and buttons, message log, popover titles
    public const int TextKey = 13;      // the key in a keycap (HudButton.Keycap, JetBrains Mono): the one size off the scale
    public const int TextTitle = 20;    // dialog titles, single big numbers, on-screen keyboard keys

    // Glyphs (a NetHack character standing in for a thing) aren't text: they scale with their tile.
    public const int GlyphRow = 16;     // a glyph at the start of a text row (Vitals)
    public const int GlyphTile = 19;    // item tiles (an item Menu)
    public const int GlyphDoll = 28;    // Character sheet doll slots

    public const float TipGap = SpaceL; // a tip's distance from the thing it describes

    // Icons (24×24 SVGs) are drawn at these sizes.
    public const int IconBadge = 14;    // badges: the star, LevelInfo's gold and AC, the sheet's AC
    public static readonly Godot.Vector2 IconBadgeSize = new(IconBadge, IconBadge);
    public const int IconCommand = 22;  // a command's icon (Icon buttons, the Here panel's chevron), an item's class icon in a row or doll slot
    public const int IconTile = 16;     // an item tile's class icon (ItemTile, pick-up menu)
    public const int IconHub = 40;      // the Hub's four views over their names

    // Slot / tile frames (ApplySlotShader): one width, a strong one for a state that matters, a faint one for empty.
    public const float SlotBorder = 1.5f;
    public const float SlotBorderStrong = 2.0f; // filled doll slot
    public const float SlotBorderFaint = 1.0f;  // empty doll slot
    public const float SlotRadius = 2.5f;

    // Button heights (Primary, Secondary, Toggle) by text size; Rows size to their text.
    public const int ButtonSmall = 24;  // TextSmall buttons (none today)
    public const int ButtonBody = 28;   // docked panels, popovers (Here panel, hints, getpos)
    public const int ButtonLarge = 32;  // dialogs (menus, settings)
    public static int ButtonHeight(int textPx) => textPx <= TextSmall ? ButtonSmall : textPx <= TextBody ? ButtonBody : ButtonLarge;

    // The dark wash over the 3D view behind a modal surface (developer's choice, 2026-12-09).
    public const float DimPopover = 0.45f; // hints
    public const float DimDialog = 0.55f;  // menus, text prompt
    public const int OverViewOutline = 4;  // the outline of text standing on the 3D view (Vitals, the Hub's names)
    public static readonly Color OverViewOutlineColor = new(0, 0, 0, 0.9f);
    public const float FadedAlpha = 0.4f;  // a row or ring answer that can't be (or isn't likely) the answer now: Items view prompt mode, a prompt's ring; the log's lines from before the last Snapshot

    /// <summary>
    /// Where a full-screen surface goes in a window of `vp`: `Edge` in from the window's safe area (a phone's camera
    /// cutout and home indicator, <see cref="WindowFit.Insets"/>), so on a desktop simply `Edge` in.
    /// </summary>
    public static Rect2 ScreenRect(Vector2 vp)
    {
        var i = WindowFit.Insets();
        var pos = new Vector2(i.Left + Edge, i.Top + Edge);
        return new Rect2(pos, vp - pos - new Vector2(i.Right + Edge, i.Bottom + Edge));
    }

    /// <summary>How far over the window's bottom the HUD's bottom pieces stand: `Edge` over a phone's home indicator.</summary>
    public static float BottomEdge => WindowFit.Insets().Bottom + Edge;

    /// <summary>The screen's rect is shorter than this (a phone in landscape): the Hub views go compact.</summary>
    public const float CompactHeight = 480;
    /// <summary>The top-left row's scale on a Compact screen (Hub, ★, LevelInfo): smaller on a phone, still a thumb's
    /// size (developer's choice 2026-12-13).</summary>
    public const float TopRowCompactScale = 0.75f;

    /// <summary>
    /// Whether a window of `vp` is short, as a phone in landscape: the Items, Spells and Character views drop or fold
    /// what doesn't fit (titles, columns, Str..Cha) and scroll the rest.
    /// </summary>
    public static bool Compact(Vector2 vp) => ScreenRect(vp).Size.Y < CompactHeight;

    /// <summary>A modal surface's dim: a full-rect wash of `alpha` that takes the clicks (`stop`) or lets them through.</summary>
    public static ColorRect Dim(float alpha, bool stop = true)
    {
        var r = new ColorRect
        {
            Color = new Color(0, 0, 0, alpha),
            MouseFilter = stop ? Control.MouseFilterEnum.Stop : Control.MouseFilterEnum.Ignore,
        };
        r.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
        return r;
    }

    private static Shader? _blurShader;
    private static Shader BlurShader => _blurShader ??= GD.Load<Shader>("res://Shaders/hud_blur.gdshader");

    /// <summary>
    /// The Hub's, its views' and a prompt's ring's backdrop: the world and HUD behind, blurred (hud_blur.gdshader), full
    /// rect, the clicks let through. Its material's `amount` 0..1 fades it (the Hub opens so).
    /// </summary>
    public static ColorRect Blur()
    {
        var mat = new ShaderMaterial { Shader = BlurShader };
        mat.SetShaderParameter(BlurAmountParameter, 1f); // at full until faded
        var r = new ColorRect { Material = mat, MouseFilter = Control.MouseFilterEnum.Ignore };
        r.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
        return r;
    }

    /// <summary>How long the Hub's, the Main menu's and a prompt's ring's backdrop takes to blur in.</summary>
    public const float BlurInTime = 0.22f;

    private const string BlurAmountParameter = "amount"; // hud_blur.gdshader: 0 the clear view, 1 full

    /// <summary>Blurs a <see cref="Blur"/> backdrop from `from` to `to` (full unless given), over <see cref="BlurInTime"/> in tween `t`.</summary>
    public static void FadeBlur(ColorRect blur, Tween t, float from, float to = 1f)
    {
        var mat = (ShaderMaterial)blur.Material;
        t.TweenMethod(Callable.From<float>(a => mat.SetShaderParameter(BlurAmountParameter, a)), from, to, BlurInTime);
    }

    /// <summary>A <see cref="Blur"/> backdrop's blur now, 0 (the clear view) to 1.</summary>
    public static float BlurAmount(ColorRect blur) => (float)((ShaderMaterial)blur.Material).GetShaderParameter(BlurAmountParameter);

    /// <summary>Sets a <see cref="Blur"/> backdrop's blur at once.</summary>
    public static void SetBlur(ColorRect blur, float amount) => ((ShaderMaterial)blur.Material).SetShaderParameter(BlurAmountParameter, amount);

    /// <summary>The one divider: a 1 px bronze line, across (`vertical` false) or down a row.</summary>
    public static ColorRect Divider(bool vertical = false)
    {
        return new ColorRect
        {
            Color = new Color(BronzeDark, 0.9f), // developer's choice, 2026-12-09
            CustomMinimumSize = vertical ? new Vector2(1, 0) : new Vector2(0, 1),
            SizeFlagsHorizontal = vertical ? Control.SizeFlags.ShrinkCenter : Control.SizeFlags.Fill,
            SizeFlagsVertical = vertical ? Control.SizeFlags.Fill : Control.SizeFlags.ShrinkCenter,
            MouseFilter = Control.MouseFilterEnum.Ignore,
        };
    }

    /// <summary>A text field (the # prompt): a dark well in a bronze frame, `ButtonLarge` tall; focus is the gold cursor edge.</summary>
    public static void ApplyFieldFrame(LineEdit f)
    {
        StyleBoxFlat Box(Color border, int width)
        {
            var sb = new StyleBoxFlat { BgColor = FieldWell, BorderColor = border };
            sb.SetBorderWidthAll(width);
            sb.SetCornerRadiusAll(2);
            sb.ContentMarginLeft = sb.ContentMarginRight = SpaceM;
            sb.ContentMarginTop = sb.ContentMarginBottom = SpaceS;
            return sb;
        }
        f.AddThemeStyleboxOverride("normal", Box(BronzeMid, 1));
        f.AddThemeStyleboxOverride("focus", Box(CursorGold, 2));
        f.AddThemeColorOverride("caret_color", GoldAccent);
        f.CustomMinimumSize = new Vector2(f.CustomMinimumSize.X, ButtonLarge);
    }

    /// <summary>A modal dialog's frame: menus, settings, text prompt, message history.</summary>
    public static ShaderMaterial ApplyDialogFrame(Control target) => ApplyLargeFrame(target, ObsidianDeep);

    /// <summary>How much of a Hub view's fill covers the blurred world behind it (0 clear, 1 solid).</summary>
    public const float ViewFillAlpha = 0.6f;

    /// <summary>A Hub view's frame (Items, Spells, Character, Map): the dialog's, its fill see-through to the blurred world.</summary>
    public static ShaderMaterial ApplyViewFrame(Control target) => ApplyLargeFrame(target, new Color(ObsidianDeep, ViewFillAlpha));

    /// <summary>The dialogs' and Hub views' shared frame: a heavier line and rounder corners than a popover's.</summary>
    private static ShaderMaterial ApplyLargeFrame(Control target, Color fill) =>
        ApplyPanelShader(target, fill, borderPx: 2.5f, cornerRadius: 4.0f, cornerAccent: 1.0f, margin: DialogPad);

    /// <summary>The keys'/pad's gold glow frame round `item`, drawn on `on` (whose origin is the screen's).</summary>
    public static void DrawGlow(CanvasItem on, Rect2 item)
    {
        for (int i = 4; i >= 1; i--)
            on.DrawRect(item.Grow(2 + i * 2), new Color(CursorGold, 0.10f), false, 3);
        on.DrawRect(item.Grow(2), CursorGold, false, 3);
        on.DrawRect(item, new Color(CursorGold, 0.12f));
    }

    /// <summary>A popover's frame: tips, context lists; `PanelPad` inside when it has buttons (Favourites, hints).</summary>
    public static ShaderMaterial ApplyPopoverFrame(Control target, bool hasButtons = false) =>
        ApplyPanelShader(target, ObsidianDeep, borderPx: 2.0f, cornerRadius: 3.0f, cornerAccent: 0.7f,
            margin: hasButtons ? PanelPad : PopoverPad);

    /// <summary>A docked panel's frame: LevelInfo, Here panel. `margin` 0 for hand-placed content.</summary>
    public static ShaderMaterial ApplyDockedFrame(Control target, int margin = PanelPad) =>
        ApplyPanelShader(target, ObsidianBg, borderPx: 2.0f, cornerRadius: 3.0f, cornerAccent: 0.85f, margin: margin);

    private static Shader? _panelShader;
    private static Shader? _barShader;
    private static Shader? _slotShader;
    private static Shader? _compassShader;
    private static ImageTexture? _whiteTex;
    private static readonly Dictionary<string, Texture2D?> IconCache = new();

    public static Shader PanelShader => _panelShader ??= GD.Load<Shader>("res://Shaders/hud_panel.gdshader");
    public static Shader BarShader => _barShader ??= GD.Load<Shader>("res://Shaders/hud_bar.gdshader");
    private static Shader? _glassBarShader;
    public static Shader GlassBarShader => _glassBarShader ??= GD.Load<Shader>("res://Shaders/hud_glass_bar.gdshader");

    /// <summary>The glass tube's margin round the bar, on every side: its rect is the bar grown by this.</summary>
    public const float GlassBarMargin = 4.0f;
    public static Shader SlotShader => _slotShader ??= GD.Load<Shader>("res://Shaders/hud_slot.gdshader");
    private static Shader CompassShader => _compassShader ??= GD.Load<Shader>("res://Shaders/hud_compass.gdshader");

    /// <summary>The Hub's compass rose (hud_compass.gdshader) in the HUD's bronze, gold and obsidian; the Hub and the Hub button set the rest.</summary>
    public static ShaderMaterial MakeCompassMaterial()
    {
        var mat = new ShaderMaterial { Shader = CompassShader };
        mat.SetShaderParameter("bronze_bright", BronzeBright);
        mat.SetShaderParameter("bronze_mid", BronzeMid);
        mat.SetShaderParameter("bronze_dark", BronzeDark);
        mat.SetShaderParameter("gold", GoldAccent);
        mat.SetShaderParameter("hover_gold", HoverGold);
        mat.SetShaderParameter("obsidian", ObsidianDeep);
        return mat;
    }

    /// <summary>1x1 white texture so StyleBoxTexture always supplies exact [0,1] UVs to shaders.</summary>
    public static ImageTexture WhiteTex
    {
        get
        {
            if (_whiteTex != null)
                return _whiteTex;
            var img = Image.CreateEmpty(2, 2, false, Image.Format.Rgba8);
            img.Fill(Colors.White);
            _whiteTex = ImageTexture.CreateFromImage(img);
            return _whiteTex;
        }
    }

    /// <summary>StyleBoxTexture with exact [0,1] UVs and configurable content margins.</summary>
    public static StyleBoxTexture TexturedBox(int margin = 8) => TexturedBox(margin, margin, margin, margin);

    public static StyleBoxTexture TexturedBox(int left, int top, int right, int bottom) => new()
    {
        Texture = WhiteTex,
        ContentMarginLeft = left,
        ContentMarginTop = top,
        ContentMarginRight = right,
        ContentMarginBottom = bottom,
    };

    /// <summary>
    /// Applies the forged bronze panel shader to a Panel or PanelContainer, wiring a UV-clean
    /// StyleBoxTexture and keeping size_px synced on resize.
    /// </summary>
    public static ShaderMaterial ApplyPanelShader(
        Control target,
        Color? bgColor = null,
        float borderPx = 2.0f,
        float cornerRadius = 3.0f,
        float cornerAccent = 0.85f,
        int margin = 8,
        Color? frameMid = null,
        Color? frameBright = null)
    {
        var mat = new ShaderMaterial { Shader = PanelShader };
        mat.SetShaderParameter("bg_color", bgColor ?? ObsidianBg);
        mat.SetShaderParameter("border_px", borderPx);
        mat.SetShaderParameter("corner_radius", cornerRadius);
        mat.SetShaderParameter("corner_accent", cornerAccent);
        SetPanelFrame(mat, frameMid, frameBright);
        mat.SetShaderParameter("frame_dark", BronzeDark);

        if (target is Panel || target is PanelContainer)
            target.AddThemeStyleboxOverride("panel", TexturedBox(margin));
        target.Material = mat;
        BindSize(target, mat, new Vector2(200, 60));
        return mat;
    }

    /// <summary>A panel shader's frame colours (ApplyPanelShader's material); null is the bronze default.</summary>
    public static void SetPanelFrame(ShaderMaterial mat, Color? mid = null, Color? bright = null)
    {
        mat.SetShaderParameter("frame_mid", mid ?? BronzeMid);
        mat.SetShaderParameter("frame_bright", bright ?? BronzeBright);
    }

    /// <summary>Creates a ShaderMaterial for the XP bar (hud_bar.gdshader): a plain animated fill, `fill_ratio` full.</summary>
    public static ShaderMaterial MakeBarMaterial(Vector2 size, Color fillTop, Color fillBottom, Color trough)
    {
        var mat = new ShaderMaterial { Shader = BarShader };
        mat.SetShaderParameter("size_px", size);
        mat.SetShaderParameter("fill_ratio", 1.0f);
        mat.SetShaderParameter("fill_top", fillTop);
        mat.SetShaderParameter("fill_bottom", fillBottom);
        mat.SetShaderParameter("trough_color", trough);
        return mat;
    }

    /// <summary>
    /// The HP and Pw bars: a pill-shaped glass tube holding the liquid, the view behind showing through its
    /// empty part, bent and blurred (developer's choice 2026-12-10, "G2"). Draw it on a rect GlassBarMargin
    /// larger than `size` on every side.
    /// </summary>
    public static ShaderMaterial MakeGlassBarMaterial(Vector2 size, Color fillTop, Color fillBottom, Color trough, bool mirrorX = false)
    {
        var mat = new ShaderMaterial { Shader = GlassBarShader };
        mat.SetShaderParameter("size_px", size);
        mat.SetShaderParameter("margin_px", GlassBarMargin);
        mat.SetShaderParameter("fill_ratio", 1.0f);
        mat.SetShaderParameter("lag_ratio", 1.0f);
        mat.SetShaderParameter("mirror_x", mirrorX ? 1.0f : 0.0f);
        mat.SetShaderParameter("fill_top", fillTop);
        mat.SetShaderParameter("fill_bottom", fillBottom);
        mat.SetShaderParameter("trough_color", trough);
        mat.SetShaderParameter("wall_px", 2.5f);
        mat.SetShaderParameter("refract", 0.85f);
        mat.SetShaderParameter("blur", 1.5f);
        mat.SetShaderParameter("cylinder", 0.6f);
        mat.SetShaderParameter("spec_strength", 1.0f);
        mat.SetShaderParameter("rim_strength", 0.6f);
        mat.SetShaderParameter("pulse_strength", 0.0f);
        mat.SetShaderParameter("heal_flash", 0.0f);
        return mat;
    }

    /// <summary>Applies the forged interactive slot/tile shader to a Panel.</summary>
    public static ShaderMaterial ApplySlotShader(
        Control target,
        Color borderColor,
        bool filled = true,
        float borderPx = SlotBorder,
        float cornerRadius = SlotRadius)
    {
        var mat = new ShaderMaterial { Shader = SlotShader };
        mat.SetShaderParameter("border_color", borderColor);
        mat.SetShaderParameter("hover_gold", HoverGold);
        mat.SetShaderParameter("filled", filled ? 1.0f : 0.0f);
        mat.SetShaderParameter("border_px", borderPx);
        mat.SetShaderParameter("corner_radius", cornerRadius);
        mat.SetShaderParameter("hover_t", 0.0f);
        mat.SetShaderParameter("press_t", 0.0f);
        mat.SetShaderParameter("active_t", 0.0f);

        if (target is Panel || target is PanelContainer)
            target.AddThemeStyleboxOverride("panel", TexturedBox(0));
        target.Material = mat;
        BindSize(target, mat, target.CustomMinimumSize.X > 1 ? target.CustomMinimumSize : new Vector2(52, 52));
        return mat;
    }

    /// <summary>
    /// Keeps `mat`'s `size_px` at `target`'s size: `fallback` until it is laid out, then each real size
    /// (a 0 or 1 px size in between is skipped).
    /// </summary>
    private static void BindSize(Control target, ShaderMaterial mat, Vector2 fallback)
    {
        static bool Real(Vector2 v) => v.X > 1 && v.Y > 1;
        mat.SetShaderParameter("size_px", Real(target.Size) ? target.Size : fallback);
        target.Resized += () =>
        {
            if (Real(target.Size))
                mat.SetShaderParameter("size_px", target.Size);
        };
    }

    /// <summary>
    /// Adds smooth hover sheen and tactile press punch to an interactive HUD Control
    /// backed by hud_slot.gdshader.
    /// </summary>
    public static void AttachSlotJuice(Control target, ShaderMaterial mat)
    {
        void Hover(float to, double seconds)
        {
            if (!GodotObject.IsInstanceValid(target) || !target.IsInsideTree())
                return;
            var tw = target.CreateTween();
            tw.SetTrans(Tween.TransitionType.Quad).SetEase(Tween.EaseType.Out);
            tw.TweenMethod(Callable.From<float>(v => mat.SetShaderParameter("hover_t", v)),
                (float)mat.GetShaderParameter("hover_t"), to, seconds);
        }
        target.MouseEntered += () => Hover(1.0f, 0.12);
        target.MouseExited += () => Hover(0.0f, 0.16);
    }

    /// <summary>
    /// Fires a crisp scale punch + shader press flash when a slot or tile is activated (click, tap, key or pad);
    /// `mat` defaults to the target's own slot shader.
    /// </summary>
    public static void PunchSlot(Control target, ShaderMaterial? mat = null)
    {
        if (!GodotObject.IsInstanceValid(target) || !target.IsInsideTree())
            return;
        mat ??= target.Material as ShaderMaterial;
        target.PivotOffset = target.Size * 0.5f;
        var tw = target.CreateTween();
        tw.SetParallel(true);
        tw.TweenProperty(target, "scale", new Vector2(0.93f, 0.93f), 0.045)
            .SetTrans(Tween.TransitionType.Quad).SetEase(Tween.EaseType.Out);
        if (mat != null)
            mat.SetShaderParameter("press_t", 1.0f);
        tw.Chain().SetParallel(true);
        tw.TweenProperty(target, "scale", Vector2.One, 0.14)
            .SetTrans(Tween.TransitionType.Back).SetEase(Tween.EaseType.Out);
        if (mat != null)
        {
            tw.TweenMethod(Callable.From<float>(v => mat.SetShaderParameter("press_t", v)),
                1.0f, 0.0f, 0.16).SetTrans(Tween.TransitionType.Quad).SetEase(Tween.EaseType.Out);
        }
    }

    /// <summary>A left click on `backdrop` (beside the panel it holds) calls `back`.</summary>
    public static void OnClickBeside(Control backdrop, System.Action back) =>
        backdrop.GuiInput += e =>
        {
            if (e is InputEventMouseButton { Pressed: true, ButtonIndex: MouseButton.Left })
                back();
        };

    /// <summary>
    /// A line or tile in a ScrollContainer: a click or tap acts on release, unless the pointer moved more than
    /// `Main.TapSlop` since the press (a drag that scrolled the list). The press goes on to the scroll (`Pass`).
    /// </summary>
    public static void TapOnRelease(Control c, System.Action tap)
    {
        c.MouseFilter = Control.MouseFilterEnum.Pass;
        Vector2? at = null;
        c.GuiInput += e =>
        {
            if (e is not InputEventMouseButton { ButtonIndex: MouseButton.Left } mb)
                return;
            if (mb.Pressed)
            {
                at = mb.GlobalPosition;
                return;
            }
            bool tapped = at is { } p && p.DistanceTo(mb.GlobalPosition) <= Main.TapSlop;
            at = null;
            if (!tapped)
                return;
            c.AcceptEvent();
            tap();
        };
    }

    public const int ScrollLineStep = 40;     // px an arrow key scrolls a text
    public const double ScrollPageStep = 0.9; // of a page PgUp/PgDn scroll a text: a line of the last page stays

    /// <summary>↑↓ and PgUp/PgDn scroll a text (the message history, Settings' Credits); false for any other key.</summary>
    public static bool ScrollKey(ScrollContainer scroll, Key key)
    {
        int page = (int)(scroll.GetVScrollBar().Page * ScrollPageStep);
        switch (key)
        {
            case Key.Up: scroll.ScrollVertical -= ScrollLineStep; return true;
            case Key.Down: scroll.ScrollVertical += ScrollLineStep; return true;
            case Key.Pageup: scroll.ScrollVertical -= page; return true;
            case Key.Pagedown: scroll.ScrollVertical += page; return true;
        }
        return false;
    }

    /// <summary>Scrolls `scroll` to `row()` once this frame's layout is done; nothing if the row is gone by then.</summary>
    public static void ScrollToLater(ScrollContainer scroll, System.Func<Control?> row) =>
        Callable.From(() =>
        {
            if (row() is { } r && GodotObject.IsInstanceValid(r))
                scroll.EnsureControlVisible(r);
        }).CallDeferred();

    private static string IconPath(string name) => $"res://Assets/Icons/{name}.svg";

    /// <summary>Loads a crisp SVG icon from res://Assets/Icons/{name}.svg, cached.</summary>
    public static Texture2D? LoadIcon(string name)
    {
        if (IconCache.TryGetValue(name, out var cached))
            return cached;
        string path = IconPath(name);
        Texture2D? tex = ResourceLoader.Exists(path) ? GD.Load<Texture2D>(path) : null;
        IconCache[name] = tex;
        return tex;
    }

    /// <summary>Creates a tinted TextureRect for an SVG icon, or null if the icon doesn't exist.</summary>
    public static TextureRect? MakeIconRect(string name, Vector2 size, Color tint)
    {
        var tex = LoadIcon(name);
        if (tex == null)
            return null;
        return new TextureRect
        {
            Texture = tex,
            ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize, // before Size: a Size set first clamps to the SVG's 24 px
            CustomMinimumSize = size,
            Size = size,
            StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered,
            Modulate = tint,
            MouseFilter = Control.MouseFilterEnum.Ignore,
        };
    }

    /// <summary>
    /// Frees every child of `n`, taking each out first: a layout run before the frees land must not
    /// measure the old rows.
    /// </summary>
    public static void Clear(Node n)
    {
        foreach (var c in n.GetChildren())
        {
            n.RemoveChild(c);
            c.QueueFree();
        }
    }
}
