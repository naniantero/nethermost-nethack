using Godot;

namespace NetHack3D;

/// <summary>
/// The one item tile: a well on the left (a gold icon, or the glyph where none fits), the name
/// on up to two lines (a stack's count leading it), the item letter in a keycap at the right, centred. An item Menu
/// (pick-up and the like) draws its items with it. The caller makes the frame
/// (HudTheme.ApplySlotShader) and handles input.
/// </summary>
public static class ItemTile
{
    public const float Height = 44;
    private const float Pad = HudTheme.TilePad - 2; // the well sits just inside the ~2 px frame
    private const float Well = 24;
    private const int NameLineSpacing = -2; // a two-line name's lines drawn close
    private static readonly Color WellFill = new(HudTheme.ObsidianDeep, 0.72f); // the icon's well, darker than the tile
    /// <summary>The letter keycap's node name.</summary>
    private const string KeycapName = "Keycap";

    private static float CornerCol => HudButton.KeysShown ? HudButton.KeycapHeight : 0; // the keycap and count column at the right

    /// <summary>
    /// Fills `t` (a Panel of `size`, children placed by position) and returns the name label.
    /// `frame`/`frameWidth` are the tile frame's line, which the letter's keycap shares.
    /// `wellIcon` (an icon name) replaces the glyph in the well: the item's class icon (ItemText.ClassIcon).
    /// </summary>
    public static Label Fill(Control t, Vector2 size, string glyphCh, Color glyphColor, string name, string letter,
        Color frame, float frameWidth, string? wellIcon = null)
    {
        var well = new ColorRect
        {
            Color = WellFill,
            Position = new Vector2(Pad, Pad),
            Size = new Vector2(Well, size.Y - 2 * Pad),
            MouseFilter = Control.MouseFilterEnum.Ignore,
        };
        t.AddChild(well);

        var mark = ItemText.Mark(wellIcon ?? "", HudTheme.IconTile, HudTheme.GoldAccent, glyphCh, glyphColor, HudTheme.GlyphTile);
        mark.MouseFilter = Control.MouseFilterEnum.Ignore;
        if (mark is Label g) // Other's glyph: the well's whole box, centred in it
        {
            g.HorizontalAlignment = HorizontalAlignment.Center;
            g.VerticalAlignment = VerticalAlignment.Center;
            g.ClipText = true; // before Size
            g.Position = well.Position;
            g.Size = well.Size;
        }
        else
            mark.Position = well.Position + (well.Size - mark.Size) * 0.5f;
        t.AddChild(mark);

        float nameX = Pad + Well + HudTheme.TilePad;
        float nameRight = size.X - HudTheme.TilePad - CornerCol;
        float nameW = nameRight - nameX - HudTheme.SpaceS;
        var nm = HudText.Make(TextRole.ItemName, name);
        if (!FitsOneLine(name, nameW))
            nm.AddThemeFontSizeOverride("font_size", HudTheme.TextSmall);
        nm.AutowrapMode = TextServer.AutowrapMode.WordSmart;
        nm.MaxLinesVisible = 2;
        nm.TextOverrunBehavior = TextServer.OverrunBehavior.TrimEllipsis;
        nm.AddThemeConstantOverride("line_spacing", NameLineSpacing);
        nm.VerticalAlignment = VerticalAlignment.Center;
        nm.ClipText = true; // before Size
        nm.Position = new Vector2(nameX, 0);
        nm.Size = new Vector2(nameW, size.Y);
        t.AddChild(nm);

        if (HudButton.KeysShown)
        {
            var cap = HudButton.Keycap(letter, frame, frameWidth);
            cap.Name = KeycapName;
            HudButton.PlaceKeycap(t, cap);
        }
        return nm;
    }

    /// <summary>
    /// A name on one line at ItemName (14) when it fits; otherwise it goes two lines at TextSmall (12),
    /// so a wrapped name keeps air above and below inside the tile.
    /// </summary>
    private static bool FitsOneLine(string name, float width) =>
        HudButton.SerifFont.GetStringSize(name, HorizontalAlignment.Left, -1, HudText.Size(TextRole.ItemName)).X <= width;
}
