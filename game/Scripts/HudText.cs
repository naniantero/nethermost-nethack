using Godot;

namespace NetHack3D;

/// <summary>What a piece of HUD text is. Each role has one size and colour; see docs/design-system.md, "Text roles".</summary>
public enum TextRole
{
    /// <summary>A dialog's or Hub view's title, the Main menu's question.</summary>
    Title,
    /// <summary>A popover's or docked panel's title (tips, the Here panel).</summary>
    Subtitle,
    /// <summary>A section heading in a panel or dialog ("Weapons", "Coins").</summary>
    Heading,
    /// <summary>Running text and info rows.</summary>
    Body,
    /// <summary>A line of a dialog list or a setting's name (MenuOverlay text menus, Settings, Character sheet values).</summary>
    Row,
    /// <summary>A footer hint: which keys do what.</summary>
    Hint,
    /// <summary>An item's name on an item tile (an item Menu, such as pick-up).</summary>
    ItemName,
    /// <summary>An item's name under its icon in a slot (the Character sheet).</summary>
    SlotLabel,
    /// <summary>Small, quiet text: a LevelInfo tile's name, a BUC word, the Spells view's column headers, an ability's name.</summary>
    Caption,
    /// <summary>A single big number or an on-screen key: Title's size and colour, in the body serif (Cinzel's 1 reads as I).</summary>
    Figure,
}

/// <summary>
/// The HUD's text. Inside a panel text has no outline: the panel is its background.
/// Only text drawn straight over the 3D view (message log, bars) is outlined; that is <see cref="Vitals.TextLabel"/>.
/// </summary>
public static class HudText
{
    private static readonly StringName FontName = "font", FontSize = "font_size", LineSpacing = "line_spacing";

    /// <summary>
    /// A Label's height wrapped at `width` (-1: one row), from its font: its rows and the spacing between them. A wrapping
    /// Label not yet laid out at its width measures itself too tall.
    /// </summary>
    public static float WrappedHeight(Label l, float width)
    {
        var font = l.GetThemeFont(FontName);
        int size = l.GetThemeFontSize(FontSize);
        float text = font.GetMultilineStringSize(l.Text, HorizontalAlignment.Left, width, size).Y;
        int rows = Mathf.Max(1, Mathf.RoundToInt(text / font.GetHeight(size)));
        return text + (rows - 1) * l.GetThemeConstant(LineSpacing);
    }

    public static int Size(TextRole role) => role switch
    {
        TextRole.Title or TextRole.Figure => HudTheme.TextTitle,
        TextRole.Subtitle => HudTheme.TextLarge,
        TextRole.Heading => HudTheme.TextBody,
        TextRole.Body => HudTheme.TextBody,
        TextRole.Row => HudTheme.TextLarge,
        TextRole.Hint => HudTheme.TextBody,
        TextRole.ItemName => HudTheme.TextBody,
        TextRole.SlotLabel => HudTheme.TextSmall,
        TextRole.Caption => HudTheme.TextSmall,
        _ => HudTheme.TextBody,
    };

    public static Color Color(TextRole role) => role switch
    {
        TextRole.Title or TextRole.Subtitle or TextRole.Figure => HudTheme.GoldAccent,
        TextRole.Heading => HudTheme.BronzeBright,
        TextRole.Hint => HudTheme.MutedSepia,
        TextRole.Caption => HudTheme.MutedSepia,
        _ => HudTheme.ParchmentText,
    };

    /// <summary>Outlines a label's or button's text like all text standing on the 3D view (Vitals, the Hub's names).</summary>
    public static void Outline(Control c)
    {
        c.AddThemeConstantOverride("outline_size", HudTheme.OverViewOutline);
        c.AddThemeColorOverride("font_outline_color", HudTheme.OverViewOutlineColor);
    }

    /// <summary>A new label in `role`'s look; `color` overrides the role's colour (state: picked, BUC, school).</summary>
    public static Label Make(TextRole role, string text = "", Color? color = null)
    {
        var l = new Label { Text = text, MouseFilter = Control.MouseFilterEnum.Ignore };
        Apply(l, role, color);
        return l;
    }

    /// <summary>A glyph (a NetHack character standing in for a thing) inside a panel, at a HudTheme.Glyph* size.</summary>
    public static Label Glyph(string text, int px, Color color)
    {
        var l = Make(TextRole.ItemName, text, color);
        l.AddThemeFontSizeOverride("font_size", px);
        return l;
    }

    /// <summary>
    /// A footer hint whose keys stand out: `Hint`'s look, each {key} in gold ("{Enter}: verbs  ·
    /// {Esc}: back"), centred (left beside a footer's buttons). Set its text with <see cref="SetKeyHint"/>.
    /// </summary>
    public static RichTextLabel KeyHint(bool centre = true)
    {
        var l = new RichTextLabel
        {
            BbcodeEnabled = true,
            FitContent = true,
            ScrollActive = false,
            AutowrapMode = TextServer.AutowrapMode.Off, // one line, as wide as it reads: the surface fits it
            HorizontalAlignment = centre ? HorizontalAlignment.Center : HorizontalAlignment.Left,
            VerticalAlignment = VerticalAlignment.Center,
            MouseFilter = Control.MouseFilterEnum.Ignore,
        };
        l.AddThemeFontOverride("normal_font", HudButton.SerifFont);
        l.AddThemeFontSizeOverride("normal_font_size", Size(TextRole.Hint));
        l.AddThemeColorOverride("default_color", Color(TextRole.Hint));
        return l;
    }

    /// <summary>How far a centred surface's key hint (the title, the Main menu, the Hub) stands over the screen's foot at the reference height: always at the foot (developer's choice 2026-12-13).</summary>
    public const float FootHintGap = 36f;

    /// <summary>FootHintGap in a window `height` tall: scaled down with a window shorter than the reference (not under half), over the safe area's foot.</summary>
    public static float FootHintRoom(float height) =>
        Mathf.Round(FootHintGap * Mathf.Clamp(height / WindowFit.Reference.Y, 0.5f, 1f)) + WindowFit.Insets().Bottom;

    /// <summary>Pins `hint` across the bottom of its full-screen parent (`height` tall), FootHintRoom up, growing upward as tall as it reads.</summary>
    public static void PinToFoot(Control hint, float height)
    {
        hint.SetAnchorsPreset(Control.LayoutPreset.BottomWide);
        hint.GrowVertical = Control.GrowDirection.Begin;
        float foot = FootHintRoom(height);
        hint.OffsetLeft = 0;
        hint.OffsetRight = 0;
        hint.OffsetTop = -foot;
        hint.OffsetBottom = -foot;
    }

    /// <summary>A key hint's parts, with the hints' separator between them.</summary>
    public static string JoinHints(params string[] parts) => string.Join("  ·  ", parts);

    /// <summary>Sets a KeyHint's text: each {key} in gold, the rest as written (no other BBCode). Hidden where keys aren't shown (<see cref="HudButton.KeysShown"/> off).</summary>
    public static void SetKeyHint(RichTextLabel l, string text)
    {
        string gold = HudTheme.GoldAccent.ToHtml(false);
        var sb = new System.Text.StringBuilder();
        foreach (char c in text)
            sb.Append(c switch
            {
                '{' => $"[color=#{gold}]",
                '}' => "[/color]",
                '[' => "[lb]",
                ']' => "[rb]",
                _ => c.ToString(),
            });
        l.Text = sb.ToString();
        l.Visible = HudButton.KeysShown; // keys' help is no help on a touch screen
    }

    /// <summary>
    /// A footer hint whose keys are keycaps (inline, as on a button) between Hint words: set it with
    /// <see cref="SetKeycapHint"/>. For a short hint beside a dialog's buttons; a long one stays a KeyHint.
    /// </summary>
    public static HBoxContainer KeycapHint()
    {
        var box = new HBoxContainer { MouseFilter = Control.MouseFilterEnum.Ignore };
        box.AddThemeConstantOverride("separation", HudTheme.SpaceS);
        return box;
    }

    /// <summary>Sets a KeycapHint's text: each {key} a keycap, the rest Hint words (runs of spaces a wider gap).</summary>
    public static void SetKeycapHint(HBoxContainer box, string text)
    {
        HudTheme.Clear(box);
        int i = 0;
        while (i < text.Length)
        {
            if (text[i] == '{')
            {
                int end = text.IndexOf('}', i);
                var cap = HudButton.Keycap(text[(i + 1)..end], HudTheme.BronzeMid, 1, inline: true);
                cap.SizeFlagsVertical = Control.SizeFlags.ShrinkCenter;
                box.AddChild(cap);
                i = end + 1;
                continue;
            }
            int next = text.IndexOf('{', i);
            string words = next < 0 ? text[i..] : text[i..next];
            i = next < 0 ? text.Length : next;
            if (words.Trim() == "")
            {
                if (words.Length > 1) // a gap between two keys' hints
                    box.AddChild(HintGap());
                continue;
            }
            var l = Make(TextRole.Hint, words.Trim());
            l.SizeFlagsVertical = Control.SizeFlags.ShrinkCenter;
            box.AddChild(l);
            if (words.Length > words.TrimEnd().Length + 1) // "all   {-}": the gap after the words
                box.AddChild(HintGap());
        }
    }

    private static Control HintGap() =>
        new() { CustomMinimumSize = new Vector2(HudTheme.SpaceL - HudTheme.SpaceS, 0), MouseFilter = Control.MouseFilterEnum.Ignore };

    /// <summary>Gives an existing label `role`'s look.</summary>
    public static void Apply(Label l, TextRole role, Color? color = null)
    {
        l.AddThemeFontOverride("font", role is TextRole.Title or TextRole.Subtitle or TextRole.Heading ? HudButton.DisplayFont : HudButton.SerifFont);
        l.AddThemeFontSizeOverride("font_size", Size(role));
        l.AddThemeColorOverride("font_color", color ?? Color(role));
        l.AddThemeConstantOverride("outline_size", 0);
        l.AddThemeConstantOverride("shadow_outline_size", 0);
        l.AddThemeColorOverride("font_shadow_color", Colors.Transparent);
    }
}
