using Godot;
using NetHack3D.Core;

namespace NetHack3D;

/// <summary>What a button is for. Each kind has one look; see docs/design-system.md, "Buttons".</summary>
public enum ButtonKind
{
    /// <summary>The main action of a dialog or popover: filled bronze. At most one per surface.</summary>
    Primary,
    /// <summary>Any other action: a bronze outline.</summary>
    Secondary,
    /// <summary>A line in a list, menu or tab row: flat. The surrounding list shows it can be clicked.</summary>
    Row,
    /// <summary>An On/Off setting: a framed pill, filled when on.</summary>
    Toggle,
}

/// <summary>
/// The HUD's buttons. Every clickable text in the HUD is one of the <see cref="ButtonKind"/>s;
/// an icon command is <see cref="Icon"/>. Slots and tiles (the doll) are their own kind,
/// built with HudTheme.ApplySlotShader.
/// </summary>
public static class HudButton
{
    private const string KindMeta = "hud_button_kind";
    private const string ToggleMeta = "hud_toggle_on";
    private const string KeycapName = "Keycap";
    private const string BareIconName = "BareIcon";
    private const string KeycapInsetMeta = "keycap_inset";

    /// <summary>Every state a button has a box for.</summary>
    private static readonly string[] BoxStates = { "normal", "hover", "pressed", "hover_pressed", "disabled", "focus" };

    private static readonly long Wght = TextServerManager.GetPrimaryInterface().NameToTag("wght");
    private static readonly long Lnum = TextServerManager.GetPrimaryInterface().NameToTag("lnum");
    private static readonly FontFile Alegreya = GD.Load<FontFile>("res://Assets/Fonts/Alegreya-Variable.ttf");

    /// <summary>
    /// Every role but titles and headings: Alegreya at weight 450, a pen-drawn book serif, bundled
    /// (SIL OFL, Assets/Fonts/Alegreya-OFL.txt), with lining figures (its default old-style 0 reads
    /// as o, "18/01" bobs); glyphs it lacks come from the system serif (developer's choice
    /// 2026-12-10, replacing Palatino).
    /// </summary>
    public static readonly FontVariation SerifFont = new()
    {
        BaseFont = Alegreya,
        VariationOpentype = new Godot.Collections.Dictionary { [Wght] = 450 },
        OpentypeFeatures = new Godot.Collections.Dictionary { [Lnum] = 1 },
        Fallbacks = new Godot.Collections.Array<Font> { new SystemFont { FontNames = new[] { "Palatino", "Georgia", "DejaVu Serif", "serif" } } },
    };

    /// <summary>
    /// Titles and headings (TextRole Title, Subtitle, Heading): Cinzel Bold (weight 700), Roman capitals, bundled
    /// (SIL OFL, Assets/Fonts/Cinzel-OFL.txt) without its digits, whose 1 reads as I ("+1 Spear",
    /// "Dlvl 1"): they and anything else it lacks come from the body serif at weight 700, to sit
    /// beside it (developer's choice 2026-12-10).
    /// </summary>
    public static readonly FontVariation DisplayFont = new()
    {
        BaseFont = GD.Load<FontFile>("res://Assets/Fonts/Cinzel-NoDigits.ttf"),
        VariationOpentype = new Godot.Collections.Dictionary { [Wght] = 700 },
        Fallbacks = new Godot.Collections.Array<Font>
        {
            new FontVariation { BaseFont = Alegreya, VariationOpentype = new Godot.Collections.Dictionary { [Wght] = 700 }, OpentypeFeatures = new Godot.Collections.Dictionary { [Lnum] = 1 }, Fallbacks = SerifFont.Fallbacks },
        },
    };

    // Fills
    private static readonly Color PrimaryFill = new(0.40f, 0.30f, 0.13f, 0.92f);
    private static readonly Color PrimaryFillHover = new(0.52f, 0.39f, 0.17f, 0.96f);
    private static readonly Color PrimaryFillPressed = new(0.30f, 0.22f, 0.10f, 0.96f);
    private static readonly Color OutlineFill = new(0.12f, 0.09f, 0.06f, 0.55f);
    private static readonly Color HoverFill = new(0.35f, 0.28f, 0.10f, 0.70f);
    private static readonly Color RowHoverFill = new(HoverFill, 0.30f); // alpha 0.30: faint, so a hovered Row never reads as a picked one
    private static readonly Color SelectedFill = new(0.32f, 0.24f, 0.11f, 0.78f);

    /// <summary>A new button of `kind`.</summary>
    public static Button Make(ButtonKind kind, string text, int px = HudTheme.TextLarge)
    {
        var b = new Button { Text = text };
        Style(b, kind, px);
        return b;
    }

    /// <summary>Gives an existing button the look of `kind`, at type size `px` (a HudTheme.Text* token).</summary>
    public static void Style(Button b, ButtonKind kind, int px = HudTheme.TextLarge)
    {
        // Key hints and cursor changes reapply Style to the same button.
        if (!b.HasMeta(KindMeta) && kind != ButtonKind.Row)
            b.Draw += () => DrawBevel(b);
        b.SetMeta(KindMeta, (int)kind);
        b.MouseDefaultCursorShape = Control.CursorShape.PointingHand;
        if (!b.HasThemeFontOverride("font")) // a face set after Make (the views' tabs: DisplayFont) stays through restyles
            b.AddThemeFontOverride("font", SerifFont);
        b.AddThemeFontSizeOverride("font_size", px);
        b.AddThemeStyleboxOverride("focus", CursorFrame(kind));
        b.AddThemeColorOverride("font_focus_color", HudTheme.CursorGold);
        b.AddThemeColorOverride("font_disabled_color", new Color(HudTheme.MutedSepia, 0.6f));
        switch (kind)
        {
            case ButtonKind.Primary:
                Boxes(b, Box(kind, PrimaryFill, HudTheme.BronzeBright), Box(kind, PrimaryFillHover, HudTheme.GoldAccent),
                    Box(kind, PrimaryFillPressed, HudTheme.GoldAccent));
                Fonts(b, HudTheme.GoldAccent, HudTheme.HoverGold);
                break;
            case ButtonKind.Secondary:
                Boxes(b, Box(kind, OutlineFill, HudTheme.BronzeMid), Box(kind, HoverFill, HudTheme.BronzeBright),
                    Box(kind, PrimaryFillPressed, HudTheme.BronzeBright));
                Fonts(b, HudTheme.ParchmentText, HudTheme.HoverGold);
                break;
            case ButtonKind.Row:
                Boxes(b, Box(kind, Colors.Transparent, null), Box(kind, RowHoverFill, null), Box(kind, SelectedFill, null));
                Fonts(b, HudTheme.ParchmentText, HudTheme.ParchmentText); // gold text on a Row means selected or picked
                break;
            case ButtonKind.Toggle:
                SetToggle(b, b.ButtonPressed, b.Text);
                break;
        }
        // A framed button's height comes from its text size, so buttons of one surface line up; a Row sizes to its text.
        if (kind != ButtonKind.Row)
            b.CustomMinimumSize = new Vector2(b.CustomMinimumSize.X, HudTheme.ButtonHeight(px));
        b.SetMeta(CursorMeta, false); // the kind's own look: neither selected nor under the cursor
        ShowMark(b, false);
        KeyRoom(b);
    }

    /// <summary>A Toggle's state: filled with gold text when on, an outline with muted text when off.</summary>
    public static void SetToggle(Button b, bool on, string? text = null)
    {
        if (text != null)
            b.Text = text;
        b.SetMeta(ToggleMeta, on);
        if (on)
        {
            Boxes(b, Box(ButtonKind.Toggle, PrimaryFill, HudTheme.BronzeBright),
                Box(ButtonKind.Toggle, PrimaryFillHover, HudTheme.GoldAccent),
                Box(ButtonKind.Toggle, PrimaryFillPressed, HudTheme.GoldAccent));
            Fonts(b, HudTheme.GoldAccent, HudTheme.HoverGold);
        }
        else
        {
            Boxes(b, Box(ButtonKind.Toggle, OutlineFill, HudTheme.BronzeDark),
                Box(ButtonKind.Toggle, HoverFill, HudTheme.BronzeMid),
                Box(ButtonKind.Toggle, PrimaryFillPressed, HudTheme.BronzeMid));
            Fonts(b, HudTheme.MutedSepia, HudTheme.HoverGold);
        }
        KeyRoom(b);
    }

    /// <summary>
    /// A tab (a Row in a tab row or column: the views' tabs, the Items view's classes, message
    /// history): the Heading role's face and size, Cinzel capitals at TextBody (developer's choice
    /// 2026-12-10). Style and SetSelected keep it.
    /// </summary>
    public static void TabFace(Button b)
    {
        b.AddThemeFontOverride("font", DisplayFont);
        b.AddThemeFontSizeOverride("font_size", HudTheme.TextBody);
    }

    private static Shader? _markShader;
    private static Shader MarkShader => _markShader ??= GD.Load<Shader>("res://Shaders/hud_tab.gdshader");
    private const string MarkName = "SelectedMark";
    private const string CursorMeta = "hud_cursor";
    private const string BareLitMeta = "hud_bare_lit";
    private const string KeepLineMeta = "hud_mark_keep_line";

    /// <summary>
    /// A Row that is the current one of its group (the open tab, the selected list row): gold text over
    /// the Hub's mark (<see cref="ShowMark"/>), no box, kept under hover and the cursor. `centred`: a
    /// tab in a row of tabs (the views' title bar, message history); otherwise a column or a list,
    /// the mark from the left (developer's choice 2026-12-10).
    /// </summary>
    public static void SetSelected(Button b, bool selected, bool centred = false)
    {
        var keep = b.GetThemeStylebox("normal") as StyleBoxFlat; // a Row with its own padding keeps it
        if (selected)
        {
            var sb = Box(ButtonKind.Row, Colors.Transparent, null);
            foreach (string k in new[] { "normal", "hover", "pressed", "hover_pressed" })
                b.AddThemeStyleboxOverride(k, sb);
            foreach (string k in new[] { "font_color", "font_hover_color", "font_pressed_color", "font_hover_pressed_color" })
                b.AddThemeColorOverride(k, HudTheme.HoverGold);
            b.SetMeta(CursorMeta, false); // its boxes replace a cursor frame
            ShowMark(b, true, centred);
        }
        else
        {
            Style(b, KindOf(b), b.GetThemeFontSize("font_size")); // hides the mark
        }
        if (keep != null)
            CopyMargins(b, keep);
        KeyRoom(b);
    }

    /// <summary>
    /// The selected mark, the Hub's highlight (hud_tab.gdshader): a soft gold glow, a hairline that
    /// fades out and a ◆ pip on it; centred under a tab in a row, from the left edge in a column or list.
    /// Drawn behind the button, so its text and a cursor frame stay on top. Under the cursor frame
    /// only the glow stays (the frame says where the keys are); `keepLine` (a picked menu line, where
    /// the pick and the cursor are two things) keeps the line and pip, raised inside the frame. Off hides it.
    /// </summary>
    public static void ShowMark(Button b, bool on, bool centred = false, bool keepLine = false)
    {
        b.SetMeta(KeepLineMeta, keepLine);
        var mark = b.GetNodeOrNull<ColorRect>(MarkName);
        if (!on)
        {
            if (mark != null)
                mark.Visible = false;
            return;
        }
        if (mark == null)
        {
            var mat = new ShaderMaterial { Shader = MarkShader };
            mat.SetShaderParameter("glow_color", HudTheme.GoldAccent);
            mat.SetShaderParameter("line_color", HudTheme.GoldAccent);
            mat.SetShaderParameter("pip_color", HudTheme.HoverGold);
            mark = new ColorRect
            {
                Name = MarkName,
                Material = mat,
                MouseFilter = Control.MouseFilterEnum.Ignore,
                ShowBehindParent = true,
            };
            mark.SetAnchorsPreset(Control.LayoutPreset.FullRect);
            mark.Resized += () => mat.SetShaderParameter("size_px", mark.Size);
            b.AddChild(mark, false, Node.InternalMode.Front);
        }
        ((ShaderMaterial)mark.Material).SetShaderParameter("centred", centred ? 1.0f : 0.0f);
        ((ShaderMaterial)mark.Material).SetShaderParameter("size_px", mark.Size);
        mark.Visible = true;
        LiftMark(b);
    }

    /// <summary>Under the cursor frame the mark's line and pip give way to it, or with keepLine rise inside it.</summary>
    private static void LiftMark(Button b)
    {
        if (b.GetNodeOrNull<ColorRect>(MarkName) is not { Material: ShaderMaterial mat })
            return;
        bool cursor = HasCursor(b);
        bool keep = b.HasMeta(KeepLineMeta) && b.GetMeta(KeepLineMeta).AsBool();
        mat.SetShaderParameter("line_inset", cursor ? 6.5f : 3.5f);
        mat.SetShaderParameter("line_on", !cursor || keep ? 1.0f : 0.0f);
    }

    /// <summary>Whether the Bare choice `b` is lit (SetBareLit: the Hub's or Main menu's highlighted choice): for the testers' text screen.</summary>
    public static bool BareLit(Button b) => b.HasMeta(BareLitMeta) && b.GetMeta(BareLitMeta).AsBool();

    /// <summary>Whether `b` has the keys' cursor frame (SetCursor).</summary>
    public static bool HasCursor(Button b) => b.HasMeta(CursorMeta) && b.GetMeta(CursorMeta).AsBool();

    /// <summary>Whether `b`'s selected mark shows its line and pip (for tests).</summary>
    public static bool MarkLineShown(Button b) =>
        Marked(b) && b.GetNode<ColorRect>(MarkName).Material is ShaderMaterial m && m.GetShaderParameter("line_on").AsSingle() > 0.5f;

    /// <summary>Whether `b` shows the selected mark (for tests).</summary>
    public static bool Marked(Button b) => b.GetNodeOrNull<ColorRect>(MarkName) is { Visible: true };

    private static void CopyMargins(Button b, StyleBoxFlat from) => EachBox(b, sb =>
    {
        sb.ContentMarginLeft = from.ContentMarginLeft;
        sb.ContentMarginRight = from.ContentMarginRight;
        sb.ContentMarginTop = from.ContentMarginTop;
        sb.ContentMarginBottom = from.ContentMarginBottom;
    });

    /// <summary>Gives `b` a changed copy of each of its flat boxes (the theme's own are shared, so never changed in place).</summary>
    private static void EachBox(Button b, System.Action<StyleBoxFlat> change)
    {
        foreach (string k in BoxStates)
        {
            if (b.GetThemeStylebox(k) is StyleBoxFlat src)
            {
                var sb = (StyleBoxFlat)src.Duplicate();
                change(sb);
                b.AddThemeStyleboxOverride(k, sb);
            }
        }
    }

    /// <summary>
    /// The keys' or the pad's place on a button (it isn't Godot focus): the gold cursor frame,
    /// the same look as focus, kept under hover. Off gives the button its kind's look back.
    /// </summary>
    public static void SetCursor(Button b, bool on)
    {
        b.SetMeta(CursorMeta, on);
        LiftMark(b);
        if (on)
        {
            b.AddThemeStyleboxOverride("normal", CursorFrame(KindOf(b)));
            b.AddThemeStyleboxOverride("hover", CursorFrame(KindOf(b)));
            b.AddThemeColorOverride("font_color", HudTheme.CursorGold);
            b.AddThemeColorOverride("font_hover_color", HudTheme.CursorGold);
            KeyRoom(b, cursor: true);
        }
        else
        {
            if (KindOf(b) == ButtonKind.Toggle)
                SetToggle(b, b.HasMeta(ToggleMeta) && b.GetMeta(ToggleMeta).AsBool());
            else
                Style(b, KindOf(b), b.GetThemeFontSize("font_size"));
        }
    }

    /// <summary>The keyboard/pad cursor and focus frame: a gold edge over a faint gold fill, padded like `kind`.</summary>
    private static StyleBoxFlat CursorFrame(ButtonKind kind)
    {
        var sb = Box(kind, new Color(HudTheme.CursorGold, 0.12f), HudTheme.CursorGold);
        sb.SetBorderWidthAll(2);
        return sb;
    }

    /// <summary>
    /// A choice the keys don't focus (they move a highlight of the view's own): the pointer over it, or moving on it
    /// after the keys moved the highlight away, calls `point`; a click calls `pick`.
    /// </summary>
    public static void OnPoint(Button b, Action point, Action pick)
    {
        b.Pressed += pick;
        b.MouseEntered += point;
        b.GuiInput += e =>
        {
            if (e is InputEventMouseMotion)
                point(); // the pointer still shows what a click picks
        };
    }

    /// <summary>
    /// A frameless choice standing on the view: an icon over its name, outlined like Vitals' text; its
    /// place says it can be clicked (the Hub's four views). `iconGap` is the room between the icon's square
    /// and the name's line (the line leads the name's caps, so a negative gap draws them closer). `SetBareLit` colours it.
    /// </summary>
    public static Button Bare(string text, Texture2D? icon, int iconPx, int px = HudTheme.TextTitle, int iconGap = HudTheme.SpaceS)
    {
        var b = new Button
        {
            Text = text,
            MouseDefaultCursorShape = Control.CursorShape.PointingHand,
        };
        // The icon is a child over a top margin, not the Button's own icon, whose gap to the text can't shrink.
        var room = new StyleBoxEmpty { ContentMarginTop = icon == null ? 0 : iconPx + iconGap };
        foreach (var box in BoxStates)
            b.AddThemeStyleboxOverride(box, room);
        if (icon != null)
        {
            var finish = new ShaderMaterial { Shader = GD.Load<Shader>("res://Shaders/hud_logo.gdshader") };
            finish.SetShaderParameter("icon", true);
            var pic = new TextureRect
            {
                Name = BareIconName,
                TextureFilter = CanvasItem.TextureFilterEnum.LinearWithMipmaps,
                Material = finish,
                Texture = icon,
                ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
                StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered,
                MouseFilter = Control.MouseFilterEnum.Ignore,
                AnchorLeft = 0.5f,
                AnchorRight = 0.5f,
                OffsetLeft = -iconPx / 2f,
                OffsetRight = iconPx / 2f,
                OffsetBottom = iconPx,
            };
            b.AddChild(pic);
        }
        b.AddThemeFontOverride("font", SerifFont);
        b.AddThemeFontSizeOverride("font_size", px);
        HudText.Outline(b);
        SetBareLit(b, false);
        return b;
    }

    /// <summary>A Bare choice's colours: `HoverGold` when lit (highlighted), parchment name and bronze icon at rest.</summary>
    public static void SetBareLit(Button b, bool lit)
    {
        b.SetMeta(BareLitMeta, lit);
        Color text = lit ? HudTheme.HoverGold : HudTheme.ParchmentText;
        foreach (var s in new[] { "font_color", "font_hover_color", "font_pressed_color", "font_focus_color", "font_hover_pressed_color" })
            b.AddThemeColorOverride(s, text);
        if (b.GetNodeOrNull<TextureRect>(BareIconName) is { } pic)
            ((ShaderMaterial)pic.Material).SetShaderParameter("gold", lit ? HudTheme.HoverGold : HudTheme.BronzeBright);
    }

    /// <summary>A gold SVG icon in a slot frame, with hover sheen and press punch (the ★ Favourites button; the Hub button through Compass); no icon when `icon` is null.</summary>
    public static Button Icon(string? icon, string tip, Vector2 size)
    {
        var b = new TipButton
        {
            CustomMinimumSize = size,
            TooltipText = tip,
            Icon = icon == null ? null : HudTheme.LoadIcon(icon),
            ExpandIcon = true,
            IconAlignment = HorizontalAlignment.Center,
            VerticalIconAlignment = VerticalAlignment.Center,
            FocusMode = Control.FocusModeEnum.None,
            SizeFlagsVertical = Control.SizeFlags.ShrinkCenter,
            MouseDefaultCursorShape = Control.CursorShape.PointingHand,
        };
        b.AddThemeConstantOverride("icon_max_width", HudTheme.IconCommand);
        foreach (var state in new[] { "icon_normal_color", "icon_hover_color", "icon_pressed_color", "icon_focus_color" })
            b.AddThemeColorOverride(state, HudTheme.GoldAccent);
        var empty = new StyleBoxEmpty();
        foreach (var state in new[] { "normal", "hover", "pressed", "focus" })
            b.AddThemeStyleboxOverride(state, empty);
        var frame = new Panel { ShowBehindParent = true, MouseFilter = Control.MouseFilterEnum.Ignore };
        frame.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
        b.AddChild(frame);
        var mat = HudTheme.ApplySlotShader(frame, HudTheme.BronzeMid, filled: true, borderPx: HudTheme.SlotBorder, cornerRadius: HudTheme.SlotRadius);
        HudTheme.AttachSlotJuice(b, mat);
        b.Pressed += () => HudTheme.PunchSlot(b, mat);
        return b;
    }

    /// <summary>
    /// The Hub button: an <see cref="Icon"/> button whose icon is the Hub's own compass rose (hud_compass.gdshader,
    /// no pool, no names), its points a cardinal tip <see cref="CompassFill"/> of the half side from the centre.
    /// The points rest half lit (the Hub's dim rest is mud at this size); hovered, they light as the Hub's highlighted one does.
    /// </summary>
    public static Button Compass(string tip, Vector2 size)
    {
        var b = Icon(null, tip, size);
        var mat = HudTheme.MakeCompassMaterial();
        mat.SetShaderParameter("pool", 0f);
        var far = new Vector2(1e5f, 1e5f); // the names' glow and rule stay off the button
        foreach (var lab in new[] { "lab_n", "lab_e", "lab_s", "lab_w" })
            mat.SetShaderParameter(lab, far);
        var rose = new ColorRect { Name = "Compass", Material = mat, MouseFilter = Control.MouseFilterEnum.Ignore };
        rose.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
        void Fit()
        {
            mat.SetShaderParameter("size", rose.Size);
            mat.SetShaderParameter("rose_r", Mathf.Min(rose.Size.X, rose.Size.Y) * 0.5f * CompassFill);
        }
        rose.Resized += Fit;
        b.AddChild(rose);
        Tween? glow = null;
        void Light(float to)
        {
            glow?.Kill();
            glow = b.CreateTween();
            glow.TweenMethod(Callable.From<float>(v => mat.SetShaderParameter("lit", new Vector4(v, v, v, v))),
                mat.GetShaderParameter("lit").AsVector4().X, to, 0.14f);
        }
        mat.SetShaderParameter("lit", Vector4.One * CompassRest);
        b.MouseEntered += () => Light(1f);
        b.MouseExited += () => Light(CompassRest);
        return b;
    }

    /// <summary>The Hub button's rose: a cardinal tip's reach as a share of half the button's side.</summary>
    public const float CompassFill = 0.78f;
    /// <summary>The Hub button's points at rest: how far toward the Hub's highlight.</summary>
    public const float CompassRest = 0.55f;

    public const float KeycapHeight = 20;

    /// <summary>
    /// Whether the HUD shows keys (keycaps, key hints, their room): not on a phone or tablet, where nobody has the
    /// keys (developer's choice 2026-12-10); there only a pad's buttons get keycaps, while the pad is used
    /// (<see cref="CapShown"/>, 2026-12-13), and no hint lines. Read when a view is built, so it is set only before any
    /// view exists (tests), or by a test that then reopens the view it reads (the Hub's hint).
    /// </summary>
    public static bool KeysShown { get; internal set; } = !WindowFit.Mobile;

    /// <summary>
    /// Whether a keycap of `key` shows: every one where <see cref="KeysShown"/>; on a phone or tablet only a pad
    /// button's (<see cref="IsPadButton"/>) while the pad was used last, so a tap takes them away and an item's or
    /// verb's letter never shows (developer's choice 2026-12-13).
    /// </summary>
    public static bool CapShown(string key) => KeysShown || (_padKeys && IsPadButton(key));

    /// <summary>Whether keycap `key` names a pad button (Ⓐ Ⓑ Ⓧ Ⓨ, LB / RB, Start: those a keycap shows), not a key.</summary>
    private static bool IsPadButton(string key) =>
        key is "Ⓐ" or "Ⓑ" or "Ⓧ" or "Ⓨ" or PadPrevKey or PadNextKey or "Start";

    /// <summary>For tests: whether text button `b` shows a keycap.</summary>
    public static bool HasCap(Button b) => b.GetNodeOrNull<PanelContainer>(KeycapName) != null;

    private static readonly Color KeycapFill = new(0.07f, 0.055f, 0.035f, 0.96f);

    /// <summary>
    /// The key in a keycap: JetBrains Mono Bold (weight 700), bundled (SIL OFL, Assets/Fonts/JetBrains
    /// Mono-OFL.txt), a code face whose punctuation is drawn big and clear at small sizes; glyphs it lacks
    /// (⇧) come from the body serif (developer's choice 2026-12-10, replacing Alegreya at 10).
    /// </summary>
    public static readonly FontVariation KeyFont = new()
    {
        BaseFont = GD.Load<FontFile>("res://Assets/Fonts/JetBrainsMono-Variable.ttf"),
        VariationOpentype = new Godot.Collections.Dictionary { [Wght] = 700 },
        Fallbacks = new Godot.Collections.Array<Font> { SerifFont },
    };

    /// <summary>A lone punctuation key is drawn bigger, so it reads at a glance: , and . (tiny dots) most, the rest (; : - * ? / #) a little.</summary>
    private const int DotBoost = 6, PunctBoost = 3;

    /// <summary>
    /// A key the player presses for this thing (item letter, F-key, Esc), in a ring: a circle KeycapHeight
    /// across, a longer key (Esc, Tab, LB, Start) a pill as tall; the key in <see cref="KeyFont"/> at TextKey
    /// (13). A pad button's circled letter (Ⓐ) shows as its plain letter, the ring being its circle. On a slot or
    /// tile: at its right edge, `TilePad - 1` in, centred up and down, its line in the frame's `line` colour and `width` (add it
    /// with <see cref="PlaceKeycap"/>). `inline`: for a text button (<see cref="SetKey"/>), a 1 px line.
    /// </summary>
    public static PanelContainer Keycap(string key, Color line, float width, bool inline = false)
    {
        int w = inline ? 1 : Mathf.Max(1, Mathf.RoundToInt(width));
        var cap = new PanelContainer { MouseFilter = Control.MouseFilterEnum.Ignore };
        cap.AddThemeStyleboxOverride("panel", RingBox(line, w));
        SetKeycapKey(cap, key); // its size, and whether it shows
        cap.Draw += () => DrawKey(cap, new Rect2(Vector2.Zero, cap.Size), cap.GetMeta(CapKeyMeta).AsString());
        cap.SetMeta(KeycapInsetMeta, HudTheme.TilePad - 1);
        return cap;
    }

    private const string CapKeyMeta = "keycap_key";

    /// <summary>The key a <see cref="Keycap"/> shows (a list row's item letter), or "" for any other node.</summary>
    public static string KeycapKeyOf(Node n) => n.HasMeta(CapKeyMeta) ? n.GetMeta(CapKeyMeta).AsString() : "";

    /// <summary>Changes the key a <see cref="Keycap"/> shows (LB for ⇧Tab when the pad is in use); its width, and whether it shows, follow.</summary>
    public static void SetKeycapKey(PanelContainer cap, string key)
    {
        cap.SetMeta(CapKeyMeta, key);
        cap.CustomMinimumSize = new Vector2(KeycapWidth(key), KeycapHeight);
        cap.Visible = CapShown(key);
        cap.QueueRedraw();
    }

    private static StyleBoxFlat RingBox(Color line, int width)
    {
        var box = new StyleBoxFlat { BgColor = KeycapFill, BorderColor = line, AntiAliasing = true };
        box.SetBorderWidthAll(width);
        box.SetCornerRadiusAll(Mathf.RoundToInt(KeycapHeight * 0.5f));
        box.CornerDetail = 12;
        return box;
    }

    /// <summary>What a keycap shows for `key`: a pad button's circled letter (Ⓐ) as its plain letter.</summary>
    private static string KeyText(string key) => key switch
    {
        "Ⓐ" => "A",
        "Ⓑ" => "B",
        "Ⓧ" => "X",
        "Ⓨ" => "Y",
        _ => key,
    };

    private static bool IsPunct(string t) => t.Length == 1 && !char.IsLetterOrDigit(t[0]);

    private static int KeySize(string t) => HudTheme.TextKey + (t is "," or "." ? DotBoost : IsPunct(t) ? PunctBoost : 0);

    /// <summary>A keycap's width for `key`: the ring's height for one character, else the key and 6 px each side.</summary>
    public static float KeycapWidth(string key)
    {
        string t = KeyText(key);
        float words = KeyFont.GetStringSize(t, HorizontalAlignment.Left, -1, KeySize(t)).X;
        return Mathf.Max(KeycapHeight, Mathf.Ceil(words) + 12);
    }

    private static readonly System.Collections.Generic.Dictionary<(string, int), (float Top, float Bottom)> Inks = new();

    /// <summary>
    /// The ink of `t` at `px`: its top and bottom against the baseline (up is negative), from the
    /// rendered glyphs, so a comma is centred by what it draws, not by the line it sits on.
    /// </summary>
    private static (float Top, float Bottom) Ink(string t, int px)
    {
        if (Inks.TryGetValue((t, px), out var ink))
            return ink;
        var ts = TextServerManager.GetPrimaryInterface();
        var line = new TextLine();
        line.AddString(t, KeyFont, px);
        float top = float.MaxValue, bottom = float.MinValue;
        foreach (var g in ts.ShapedTextGetGlyphs(line.GetRid()))
        {
            var fr = g["font_rid"].AsRid();
            long idx = g["index"].AsInt64();
            var at = new Vector2I(g["font_size"].AsInt32(), 0);
            Vector2 off = ts.FontGetGlyphOffset(fr, at, idx);
            Vector2 size = ts.FontGetGlyphSize(fr, at, idx);
            if (size.Y <= 0)
                continue;
            top = Mathf.Min(top, off.Y);
            bottom = Mathf.Max(bottom, off.Y + size.Y);
        }
        ink = top == float.MaxValue ? (-px * 0.73f, 0) : (top, bottom);
        Inks[(t, px)] = ink;
        return ink;
    }

    /// <summary>
    /// Draws `key` centred in `rect`: letters, digits and words with their capitals centred (so a, g and A share
    /// a line), a lone punctuation key bigger and centred by its own ink.
    /// </summary>
    private static void DrawKey(CanvasItem on, Rect2 rect, string key)
    {
        string t = KeyText(key);
        int px = KeySize(t);
        var (top, bottom) = IsPunct(t) ? Ink(t, px) : Ink("H", px);
        float baseline = Mathf.Round(rect.Position.Y + rect.Size.Y * 0.5f - (top + bottom) * 0.5f);
        on.DrawString(KeyFont, new Vector2(rect.Position.X, baseline), t, HorizontalAlignment.Center, rect.Size.X, px, HudTheme.ParchmentText);
    }

    /// <summary>The middle of the capitals of text drawn at `baseline` in size `px`: keycaps line up there.</summary>
    public static float CapsMid(float baseline, int px) => baseline - px * CapHeight * 0.5f;

    private static readonly System.Collections.Generic.Dictionary<Color, StyleBoxFlat> DrawnCaps = new();

    /// <summary>
    /// An inline keycap drawn on a canvas (the Command ring's numbers), as <see cref="Keycap"/> with `inline`
    /// draws it in a Control: the ring, a 1 px `line`, the key in <see cref="KeyFont"/>.
    /// </summary>
    public static void DrawKeycap(CanvasItem on, Vector2 topLeft, string key, Color line)
    {
        if (!DrawnCaps.TryGetValue(line, out var box))
            DrawnCaps[line] = box = RingBox(line, 1);
        var rect = new Rect2(topLeft, new Vector2(KeycapWidth(key), KeycapHeight));
        on.DrawStyleBox(box, rect);
        DrawKey(on, rect, key);
    }

    private const string KeyMeta = "hud_key";
    private const string KeyRoomMeta = "hud_key_room";

    private static bool _padKeys;

    /// <summary>Whether keycaps and hints name pad buttons (Ⓐ Ⓑ Ⓧ, Start) rather than keys: the pad was used last.</summary>
    public static bool PadKeys() => _padKeys;

    /// <summary>The keycap of Back/Cancel for the device last used: Ⓑ or Esc.</summary>
    public static string BackKey() => _padKeys ? "Ⓑ" : "Esc";

    /// <summary>The keycap of Confirm for the device last used: Ⓐ or Enter.</summary>
    public static string ConfirmKey() => _padKeys ? "Ⓐ" : "Enter";

    /// <summary>The pad's shoulder buttons' keycaps: previous (a tab, Up in a direction ring) and next (Down).</summary>
    public const string PadPrevKey = "LB";
    public const string PadNextKey = "RB";

    /// <summary>The keycap of Star for the device last used: Ⓨ or *.</summary>
    public static string StarKey() => _padKeys ? "Ⓨ" : "*";

    /// <summary>The character a key types when it can stand on a keycap (a list's letter, a verb's key); else null.</summary>
    public static string? Typed(InputEventKey k) => KeyCodes.Cap((int)k.Unicode);

    /// <summary>The device the player last used changed: surfaces set their keys again.</summary>
    public static event System.Action? PadKeysChanged;

    private static bool _pointerLast;

    /// <summary>Whether the mouse or a touch was used last (not keys or the pad): the keys' cursor hides until Tab.</summary>
    public static bool PointerLast() => _pointerLast;

    /// <summary>The player went from keys or pad to mouse or touch: open surfaces hide their keys' cursor.</summary>
    public static event System.Action? PointerUsed;

    /// <summary>Notes the device behind an input (Main._Input sees them all); never takes the event.</summary>
    public static void NoteDevice(InputEvent e)
    {
        bool pad = e is InputEventJoypadButton || (e is InputEventJoypadMotion m && Mathf.Abs(m.AxisValue) > PadInput.TriggerHeldAt);
        bool other = e is InputEventKey || e is InputEventMouseButton;
        if ((pad || other) && pad != _padKeys)
        {
            _padKeys = pad;
            PadKeysChanged?.Invoke();
        }
        bool pointer = (e is InputEventMouseButton mb && mb.Pressed && mb.Device != InputEvent.DeviceIdEmulation)
            || (e is InputEventScreenTouch t && t.Pressed);
        if (pointer && !_pointerLast)
        {
            _pointerLast = true;
            PointerUsed?.Invoke();
        }
        else if ((pad || (e is InputEventKey k && k.Pressed)) && _pointerLast)
            _pointerLast = false;
    }

    /// <summary>
    /// A text button's own key, in a keycap box of its own (the label keeps only its words); "" takes it away.
    /// Every button shows it before its words (developer's choice 2026-12-10, the ring keycap), lined up
    /// with the words' capitals. The padding grows so words and cap never overlap.
    /// </summary>
    public static void SetKey(Button b, string key)
    {
        if (KeyOf(b) == key)
            return;
        if (b.GetNodeOrNull<PanelContainer>(KeycapName) is PanelContainer old)
        {
            b.RemoveChild(old);
            old.QueueFree();
        }
        if (key == "")
        {
            b.RemoveMeta(KeyMeta);
            b.RemoveMeta(KeyRoomMeta);
            Style(b, KindOf(b), b.GetThemeFontSize("font_size")); // the kind's own padding back
            return;
        }
        b.SetMeta(KeyMeta, key);
        if (!CapShown(key)) // the key still works from a keyboard; only its cap and room go
        {
            if (b.HasMeta(KeyRoomMeta)) // a pad cap's room, on a phone after a tap
            {
                b.RemoveMeta(KeyRoomMeta);
                Style(b, KindOf(b), b.GetThemeFontSize("font_size"));
            }
            return;
        }
        var cap = Keycap(key, HudTheme.BronzeMid, 1, inline: true);
        cap.Name = KeycapName;
        b.AddChild(cap);
        if (!b.HasMeta(CapHookMeta))
        {
            b.SetMeta(CapHookMeta, true);
            b.Draw += () => PlaceTextKeycap(b); // after every text, size or style change
        }
        b.SetMeta(KeyRoomMeta, KeyRoomFor(key));
        KeyRoom(b);
    }

    /// <summary>The room a keycap of `key` takes before the words: its width and SpaceS of air; none when its cap is hidden.</summary>
    public static float KeyRoomFor(string key) =>
        CapShown(key) ? KeycapWidth(key) + HudTheme.SpaceS : 0;

    private const string IndentMeta = "hud_indent";

    /// <summary>
    /// A Row without a key whose words line up with keyed Rows beside it (a NetHack menu line past the letters):
    /// `room` more left padding, kept through restyles.
    /// </summary>
    public static void SetIndent(Button b, float room)
    {
        b.SetMeta(IndentMeta, room);
        KeyRoom(b);
    }

    private const string CapHookMeta = "hud_cap_hook";

    /// <summary>Where a text button's keycap goes: before its words (a Row's at SpaceM), centred on the capitals.</summary>
    private static void PlaceTextKeycap(Button b)
    {
        if (b.GetNodeOrNull<PanelContainer>(KeycapName) is not PanelContainer cap)
            return;
        Font font = b.GetThemeFont("font");
        int px = b.GetThemeFontSize("font_size");
        StyleBox sb = b.GetThemeStylebox("normal");
        Vector2 size = cap.GetCombinedMinimumSize();
        float top = sb.GetMargin(Side.Top), bottom = sb.GetMargin(Side.Bottom);
        float asc = font.GetAscent(px), desc = font.GetDescent(px);
        float baseline = top + (b.Size.Y - top - bottom - (asc + desc)) * 0.5f + asc;
        float capsMid = CapsMid(baseline, px);
        float x;
        if (KindOf(b) == ButtonKind.Row)
        {
            x = HudTheme.SpaceM;
        }
        else
        {
            float left = sb.GetMargin(Side.Left), right = sb.GetMargin(Side.Right);
            float words = font.GetStringSize(b.Text, HorizontalAlignment.Left, -1, px).X;
            float inner = b.Size.X - left - right;
            float start = b.Alignment switch
            {
                HorizontalAlignment.Left => left,
                HorizontalAlignment.Right => left + inner - words,
                _ => left + (inner - words) * 0.5f,
            };
            x = Mathf.Max(start - HudTheme.SpaceS - size.X, HudTheme.SpaceS);
        }
        cap.Position = new Vector2(Mathf.Round(x), Mathf.Round(capsMid - size.Y * 0.5f));
        cap.Size = size;
    }

    /// <summary>The serif face's capital height as a share of its size: the keycap lines up with the capitals.</summary>
    private const float CapHeight = 0.66f;

    /// <summary>The keycap's line: the button's frame colour, or the cursor's gold.</summary>
    private static void TintCap(Button b, bool cursor)
    {
        if (b.GetNodeOrNull<PanelContainer>(KeycapName) is not PanelContainer cap
            || cap.GetThemeStylebox("panel") is not StyleBoxFlat box)
            return;
        box.BorderColor = cursor ? HudTheme.CursorGold : KindOf(b) == ButtonKind.Primary ? HudTheme.BronzeBright : HudTheme.BronzeMid;
    }

    /// <summary>The key a button shows in its keycap, or "".</summary>
    public static string KeyOf(Button b) => b.HasMeta(KeyMeta) ? b.GetMeta(KeyMeta).AsString() : "";

    /// <summary>
    /// Padding that clears the keycap, after any restyle (restyles rebuild the boxes): a Row's left grows;
    /// a framed button's left grows by the cap, so cap and words sit centred together.
    /// </summary>
    private static void KeyRoom(Button b, bool cursor = false)
    {
        bool row = KindOf(b) == ButtonKind.Row;
        float room;
        if (b.HasMeta(KeyRoomMeta))
            room = b.GetMeta(KeyRoomMeta).AsSingle();
        else if (row && b.HasMeta(IndentMeta))
            room = b.GetMeta(IndentMeta).AsSingle();
        else
            return;
        TintCap(b, cursor);
        EachBox(b, sb => sb.ContentMarginLeft = row ? HudTheme.SpaceM + room : sb.ContentMarginRight + room);
        b.QueueRedraw();
    }

    /// <summary>Puts a keycap made by <see cref="Keycap"/> at `parent`'s right edge, centred up and down, just inside its frame line.</summary>
    public static void PlaceKeycap(Control parent, PanelContainer cap)
    {
        int inset = cap.GetMeta(KeycapInsetMeta).AsInt32();
        parent.AddChild(cap);
        // Anchored to the middle of the right edge, grown left and both ways up and down to its own
        // size: right whether or not the parent has been laid out yet.
        cap.AnchorLeft = cap.AnchorRight = 1;
        cap.AnchorTop = cap.AnchorBottom = 0.5f;
        cap.GrowHorizontal = Control.GrowDirection.Begin;
        cap.GrowVertical = Control.GrowDirection.Both;
        cap.OffsetLeft = cap.OffsetRight = -inset;
        cap.OffsetTop = cap.OffsetBottom = 0;
    }

    public static ButtonKind KindOf(Button b) =>
        b.HasMeta(KindMeta) ? (ButtonKind)b.GetMeta(KindMeta).AsInt32() : ButtonKind.Row;

    private static void DrawBevel(Button b)
    {
        float w = b.Size.X, h = b.Size.Y;
        var kind = KindOf(b);
        if (b.Disabled || kind == ButtonKind.Row || w < 24 || h < 12)
            return;

        bool pressed = b.GetDrawMode() is BaseButton.DrawMode.Pressed or BaseButton.DrawMode.HoverPressed;
        float inset = kind == ButtonKind.Toggle ? 10 : 3;
        Color shine = new(HudTheme.GoldAccent, b.IsHovered() ? 0.72f : 0.48f);
        Color shade = new(Colors.Black, 0.74f);
        Color top = pressed ? shade : shine, bottom = pressed ? shine : shade;

        // Fade the reflection before it reaches the lettering or the keycap.
        void Facet(float edge, float depth, Color tint)
        {
            Color clear = new(tint, 0);
            b.DrawPolygon(new Vector2[] { new(inset, edge), new(w - inset, edge),
                new(w - inset, edge + depth), new(inset, edge + depth) },
                new[] { tint, tint, clear, clear });
        }
        Facet(1, h * 0.32f, new Color(top, top.A * 0.42f));
        Facet(h - 1, -h * 0.28f, new Color(bottom, bottom.A * 0.55f));
        b.DrawRect(new Rect2(inset, 1, w - 2 * inset, 1), top);
        b.DrawRect(new Rect2(inset, h - 3, w - 2 * inset, 2), bottom);
        if (kind == ButtonKind.Toggle)
            return;

        b.DrawRect(new Rect2(1, 3, 1, h - 6), new Color(top, top.A * 0.6f));
        b.DrawRect(new Rect2(w - 2, 3, 1, h - 6), bottom);
        // Small brass studs in the side padding.
        void Stud(float x)
        {
            Vector2 p = new(x, h / 2);
            b.DrawCircle(p + Vector2.Down, 2.5f, shade, antialiased: true);
            b.DrawCircle(p, 2, HudTheme.BronzeMid, antialiased: true);
            b.DrawCircle(p - Vector2.One * 0.6f, 1, HudTheme.GoldAccent, antialiased: true);
        }
        Stud(8);
        Stud(w - 8);
    }

    private static void Boxes(Button b, StyleBoxFlat normal, StyleBoxFlat hover, StyleBoxFlat pressed)
    {
        b.AddThemeStyleboxOverride("normal", normal);
        b.AddThemeStyleboxOverride("hover", hover);
        b.AddThemeStyleboxOverride("pressed", pressed);
        b.AddThemeStyleboxOverride("hover_pressed", pressed);
        var disabled = (StyleBoxFlat)normal.Duplicate();
        if (disabled.BorderWidthTop > 0)
            disabled.BorderColor = HudTheme.BronzeDark;
        disabled.BgColor = new Color(disabled.BgColor, disabled.BgColor.A * 0.5f);
        b.AddThemeStyleboxOverride("disabled", disabled);
    }

    private static void Fonts(Button b, Color normal, Color hover)
    {
        b.AddThemeColorOverride("font_color", normal);
        b.AddThemeColorOverride("font_hover_color", hover);
        b.AddThemeColorOverride("font_pressed_color", hover);
        b.AddThemeColorOverride("font_hover_pressed_color", hover);
    }

    /// <summary>A Row's frame to its words: a list's heading lines up with them by it.</summary>
    public const int RowInset = HudTheme.SpaceM;

    /// <summary>A box padded for `kind`; framed (1 px, rounded) when `border` is given.</summary>
    private static StyleBoxFlat Box(ButtonKind kind, Color fill, Color? border)
    {
        var sb = new StyleBoxFlat { BgColor = fill };
        if (border is Color c)
        {
            sb.BorderColor = c;
            sb.SetBorderWidthAll(1);
        }
        sb.SetCornerRadiusAll(kind switch { ButtonKind.Toggle => 10, ButtonKind.Row => 0, _ => 2 }); // Rows square: the cursor frame and the selected mark run edge to edge
        if (kind == ButtonKind.Row)
        {
            sb.ContentMarginLeft = RowInset;
            sb.ContentMarginRight = HudTheme.SpaceL;
        }
        else
        {
            sb.ContentMarginLeft = sb.ContentMarginRight = HudTheme.SpaceL;
        }
        sb.ContentMarginTop = sb.ContentMarginBottom = HudTheme.SpaceS;
        return sb;
    }
}
