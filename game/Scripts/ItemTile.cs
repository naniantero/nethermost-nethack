using Godot;

namespace NetHack3D;

/// <summary>
/// The one item tile: a well on the left (the glyph, or the gold slot icon of a worn item), the name
/// on up to two lines, the item letter in a keycap top-right and the count bottom-right. The pack and
/// the pick-up menu both draw items with it; only their width differs. The caller makes the frame
/// (HudTheme.ApplySlotShader) and handles input.
/// </summary>
public static class ItemTile
{
    public const float Height = 44;
    private const float Pad = HudTheme.TilePad - 2; // the well sits just inside the ~2 px frame
    private const float Well = 24;
    public const float CornerCol = HudButton.KeycapHeight; // the keycap and count column at the right
    private const float IconSize = 16;

    /// <summary>
    /// Fills `t` (a Panel of `size`, children placed by position) and returns the name label.
    /// `frame`/`frameWidth` are the tile frame's line, which the letter's keycap shares.
    /// `wellIcon` (an icon name) replaces the glyph in the well: a worn item shows where it is worn.
    /// </summary>
    public static Label Fill(Control t, Vector2 size, string glyphCh, Color glyphColor, string name, string letter, int quantity,
        Color frame, float frameWidth, string? wellIcon = null)
    {
        var well = new ColorRect
        {
            Color = new Color(HudTheme.ObsidianDeep, 0.72f),
            Position = new Vector2(Pad, Pad),
            Size = new Vector2(Well, size.Y - 2 * Pad),
            MouseFilter = Control.MouseFilterEnum.Ignore,
        };
        t.AddChild(well);

        var icon = wellIcon != null ? HudTheme.MakeIconRect(wellIcon, new Vector2(IconSize, IconSize), HudTheme.GoldAccent) : null;
        if (icon != null)
        {
            icon.Position = well.Position + (well.Size - icon.Size) * 0.5f;
            t.AddChild(icon);
        }
        else
        {
            var g = HudText.Glyph(glyphCh, HudTheme.GlyphTile, glyphColor);
            g.HorizontalAlignment = HorizontalAlignment.Center;
            g.VerticalAlignment = VerticalAlignment.Center;
            g.ClipText = true; // before Size
            g.Position = well.Position;
            g.Size = well.Size;
            t.AddChild(g);
        }

        float nameX = Pad + Well + HudTheme.TilePad;
        float nameRight = size.X - HudTheme.TilePad - CornerCol;
        float nameW = nameRight - nameX - HudTheme.SpaceS;
        var nm = HudText.Make(TextRole.ItemName, name);
        if (!FitsOneLine(name, nameW))
            nm.AddThemeFontSizeOverride("font_size", HudTheme.TextSmall);
        nm.AutowrapMode = TextServer.AutowrapMode.WordSmart;
        nm.MaxLinesVisible = 2;
        nm.TextOverrunBehavior = TextServer.OverrunBehavior.TrimEllipsis;
        nm.AddThemeConstantOverride("line_spacing", -2);
        nm.VerticalAlignment = VerticalAlignment.Center;
        nm.ClipText = true; // before Size
        nm.Position = new Vector2(nameX, 0);
        nm.Size = new Vector2(nameW, size.Y);
        t.AddChild(nm);

        HudButton.PlaceKeycap(t, HudButton.Keycap(letter, frame, frameWidth));
        if (quantity > 1)
            Corner(t, $"×{quantity}", TextRole.Count, Control.LayoutPreset.BottomRight);
        return nm;
    }

    /// <summary>
    /// A name on one line at ItemName (14) when it fits; otherwise it goes two lines at TextSmall (12),
    /// so a wrapped name keeps air above and below inside the tile.
    /// </summary>
    private static bool FitsOneLine(string name, float width) =>
        HudButton.SerifFont.GetStringSize(name, HorizontalAlignment.Left, -1, HudTheme.TextBody).X <= width;

    /// <summary>A Caption in a tile corner, TilePad - 1 in from the frame; `inset` moves it further in.</summary>
    public static void Corner(Control t, string text, TextRole role, Control.LayoutPreset preset, int inset = 0, Color? color = null)
    {
        var l = HudText.Make(role, text, color);
        t.AddChild(l);
        l.SetAnchorsAndOffsetsPreset(preset);
        l.GrowHorizontal = Control.GrowDirection.Begin;
        l.OffsetRight = -(HudTheme.TilePad - 1) - inset;
        if (preset == Control.LayoutPreset.BottomRight)
        {
            l.GrowVertical = Control.GrowDirection.Begin;
            l.OffsetBottom = -1;
        }
        else
        {
            l.OffsetTop = 1;
        }
    }
}
