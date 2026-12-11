using Godot;

namespace NetHack3D;

/// <summary>
/// A row of the Items, Spells and Favourites lists: a Row button whose box holds the letter's keycap column, then
/// the view's own columns; the sizes they share, and the star the rows and info panes show.
/// </summary>
public static class ListRow
{
    /// <summary>The info pane's width, beside the rows (Items, Spells).</summary>
    public const float InfoWidth = 320;
    /// <summary>The info pane's width in a short window (<see cref="HudTheme.Compact"/>).</summary>
    public const float InfoWidthCompact = 240;
    /// <summary>An Items or Spells row's height.</summary>
    public const float RowHeight = HudTheme.ButtonLarge;
    private const float CapAir = 6; // beside a row's keycap
    /// <summary>A row's letter keycap column, centred; none when keys are hidden.</summary>
    public static float CapColumn => HudButton.KeysShown ? HudButton.KeycapHeight + CapAir : 0;
    /// <summary>A row's item icon column: the icon and a little air.</summary>
    public const float IconColumn = HudTheme.IconCommand + HudTheme.SpaceS;
    /// <summary>A row's glyph or school star column (Spells, Favourites).</summary>
    public const float GlyphColumn = HudTheme.GlyphRow + HudTheme.SpaceS;
    /// <summary>Rows PgUp/PgDn move in the Items and Spells views.</summary>
    public const int PageRows = 8;
    /// <summary>The rows' column when the names are short.</summary>
    public const float MinListWidth = 400;

    /// <summary>
    /// A row `height` tall in text size `px`, its box inset like every row's, and in it the keycap column with
    /// `key`'s cap ("" leaves the column empty). The cursor is the view's own, not Godot focus.
    /// </summary>
    public static (Button Row, HBoxContainer Box) Make(string key, float height, int px)
    {
        var b = HudButton.Make(ButtonKind.Row, "", px);
        b.CustomMinimumSize = new Vector2(0, height);
        b.FocusMode = Control.FocusModeEnum.None;
        var h = new HBoxContainer { MouseFilter = Control.MouseFilterEnum.Ignore };
        h.AddThemeConstantOverride("separation", HudTheme.SpaceM);
        h.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
        h.OffsetLeft = HudButton.RowInset;
        h.OffsetRight = -HudButton.RowInset;
        b.AddChild(h);

        var capBox = new CenterContainer { CustomMinimumSize = new Vector2(CapColumn, 0), MouseFilter = Control.MouseFilterEnum.Ignore, Visible = HudButton.KeysShown };
        if (key != "")
        {
            var cap = HudButton.Keycap(key, HudTheme.BronzeMid, 1, inline: true);
            cap.SizeFlagsVertical = Control.SizeFlags.ShrinkCenter;
            capBox.AddChild(cap);
        }
        h.AddChild(capBox);
        return (b, h);
    }

    /// <summary>
    /// An info pane in a scroll of its own, so a short window still reaches its last verb; its scrollbar takes width
    /// once the pane is laid out, so `relayout` fits the view's panel again then.
    /// </summary>
    public static ScrollContainer InfoScroll(Control pane, System.Action relayout)
    {
        var s = new ScrollContainer { HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled };
        s.AddChild(pane);
        s.GetVScrollBar().VisibilityChanged += () => Callable.From(relayout).CallDeferred();
        return s;
    }

    /// <summary>An info pane, and its name that wraps, as wide as the window allows (<see cref="HudTheme.Compact"/>).</summary>
    public static void FitInfo(Control pane, Control name, bool compact)
    {
        float w = compact ? InfoWidthCompact : InfoWidth;
        pane.CustomMinimumSize = new Vector2(w, 0);
        name.CustomMinimumSize = new Vector2(w, 0);
    }

    /// <summary>A row's name: takes the room the other columns leave, cut with an ellipsis when it doesn't fit.</summary>
    public static Label Name(TextRole role, string text)
    {
        var name = HudText.Make(role, text);
        name.Name = "Name";
        name.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
        name.VerticalAlignment = VerticalAlignment.Center;
        name.ClipText = true;
        name.TextOverrunBehavior = TextServer.OverrunBehavior.TrimEllipsis;
        return name;
    }

    /// <summary>
    /// The list's width for its longest name whole (at the rows' text size) beside the fixed `columns`, a gap after each,
    /// inside the rows' inset; at least <see cref="MinListWidth"/>.
    /// </summary>
    public static float Width(IEnumerable<string> names, params float[] columns)
    {
        int px = HudText.Size(TextRole.Row);
        float name = 0;
        foreach (string n in names)
            name = Mathf.Max(name, HudButton.SerifFont.GetStringSize(n, HorizontalAlignment.Left, -1, px).X);
        float cols = name;
        foreach (float c in columns)
            cols += c;
        cols += columns.Length * HudTheme.SpaceM;
        return Mathf.Max(MinListWidth, 2 * HudButton.RowInset + cols + HudTheme.SpaceM + 1); // + room for the scroll bar
    }

    /// <summary>
    /// The rows' looks for the cursor on row `cursor`: the selected mark, and the keys' cursor too while `keysHere`;
    /// in `prompt` mode (the Core asks) the cursor only, the keys' place rather than "picked". The cursor's name in HoverGold.
    /// </summary>
    public static void Show(IReadOnlyList<Button> rows, int cursor, bool prompt, bool keysHere)
    {
        for (int r = 0; r < rows.Count; r++)
        {
            bool on = r == cursor;
            if (prompt)
                HudButton.SetCursor(rows[r], on);
            else
            {
                HudButton.SetSelected(rows[r], on);
                if (on && keysHere)
                    HudButton.SetCursor(rows[r], true);
            }
            if (rows[r].FindChild("Name", true, false) is Label n)
                n.AddThemeColorOverride("font_color", on ? HudTheme.HoverGold : HudTheme.ParchmentText);
        }
    }

    /// <summary>Scrolls row `i` into view once the frame's layout is done (the list may be rebuilt by then: row `i` of it).</summary>
    public static void ScrollTo(ScrollContainer scroll, IReadOnlyList<Button> rows, int i)
    {
        if (i < rows.Count)
            HudTheme.ScrollToLater(scroll, () => i < rows.Count ? rows[i] : null);
    }

    /// <summary>The info pane's Star button: Star, or Unstar when the row is in Favourites.</summary>
    public static Button StarButton(Action toggle)
    {
        var b = HudButton.Make(ButtonKind.Secondary, "Star", HudTheme.TextLarge);
        b.Name = "Star";
        b.SizeFlagsHorizontal = Control.SizeFlags.ShrinkBegin;
        b.MouseFilter = Control.MouseFilterEnum.Pass; // a touch drag still scrolls the info pane
        b.FocusMode = Control.FocusModeEnum.None;
        b.Pressed += toggle;
        return b;
    }

    /// <summary>The Star button for a row that is (or isn't) in Favourites, with its keycap.</summary>
    public static void ShowStar(Button b, bool starred)
    {
        b.Text = starred ? "Unstar" : "Star";
        HudButton.SetKey(b, HudButton.StarKey());
    }

    /// <summary>A row's star column: the gold star when it is in Favourites, empty room otherwise.</summary>
    public static Control StarMark(bool starred)
    {
        var box = new CenterContainer { Name = "Star", CustomMinimumSize = new Vector2(HudTheme.IconBadge, 0), MouseFilter = Control.MouseFilterEnum.Ignore };
        if (HudTheme.MakeIconRect("badge_star", HudTheme.IconBadgeSize, HudTheme.GoldAccent) is { } icon)
            box.AddChild(icon);
        box.Modulate = starred ? Colors.White : Colors.Transparent; // keeps its room: the columns stay lined up
        return box;
    }
}
