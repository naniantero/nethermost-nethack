using Godot;

namespace NetHack3D;

/// <summary>
/// The one item tile: a glyph well on the left, the name on up to two lines, the item letter
/// top-right and the count bottom-right. The pack and the pick-up menu both draw items with it;
/// only their width differs. The caller makes the frame (HudTheme.ApplySlotShader) and handles input.
/// </summary>
public static class ItemTile
{
    public const float Height = 44; // two ItemName lines + TilePad
    private const float Pad = HudTheme.TilePad - 2; // the glyph well sits just inside the ~2 px frame
    private const float Well = 24;
    public const float CornerCol = 10; // the letter and count column at the right

    /// <summary>
    /// Fills `t` (a Panel of `size`, children placed by position) and returns the name label.
    /// `reserve` keeps room at the right of the name (the worn badge).
    /// </summary>
    public static Label Fill(Control t, Vector2 size, string glyphCh, Color glyphColor, string name, string letter, int quantity, float reserve = 0)
    {
        var well = new ColorRect
        {
            Color = new Color(HudTheme.ObsidianDeep, 0.72f),
            Position = new Vector2(Pad, Pad),
            Size = new Vector2(Well, size.Y - 2 * Pad),
            MouseFilter = Control.MouseFilterEnum.Ignore,
        };
        t.AddChild(well);

        var g = HudText.Make(TextRole.ItemName, glyphCh, glyphColor);
        g.AddThemeFontSizeOverride("font_size", HudTheme.GlyphTile);
        g.HorizontalAlignment = HorizontalAlignment.Center;
        g.VerticalAlignment = VerticalAlignment.Center;
        g.ClipText = true; // before Size
        g.Position = well.Position;
        g.Size = well.Size;
        t.AddChild(g);

        float nameX = Pad + Well + HudTheme.TilePad;
        float nameRight = size.X - HudTheme.TilePad - CornerCol - reserve;
        var nm = HudText.Make(TextRole.ItemName, name);
        nm.AutowrapMode = TextServer.AutowrapMode.WordSmart;
        nm.MaxLinesVisible = 2;
        nm.TextOverrunBehavior = TextServer.OverrunBehavior.TrimEllipsis;
        nm.AddThemeConstantOverride("line_spacing", -2);
        nm.VerticalAlignment = VerticalAlignment.Center;
        nm.ClipText = true; // before Size
        nm.Position = new Vector2(nameX, 0);
        nm.Size = new Vector2(nameRight - nameX - HudTheme.SpaceS, size.Y);
        t.AddChild(nm);

        Corner(t, letter, TextRole.Caption, Control.LayoutPreset.TopRight);
        if (quantity > 1)
            Corner(t, $"×{quantity}", TextRole.Count, Control.LayoutPreset.BottomRight);
        return nm;
    }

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
