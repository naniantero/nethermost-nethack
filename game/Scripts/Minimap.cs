using System;
using Godot;
using NetHack3D.Core;

namespace NetHack3D;

/// <summary>
/// Draws a MinimapModel: the whole 80×21 level, explored tiles only, the ones out of the
/// Hero's sight dimmer, markers for the Hero, stairs, altars, fountains and seen monsters.
/// Clicking a tile, or pointing at it, is reported; Main decides what it means.
/// </summary>
public partial class MinimapView : Control
{
    public static readonly Color Floor = new(0.42f, 0.36f, 0.27f);
    public static readonly Color Corridor = new(0.32f, 0.28f, 0.22f);
    public static readonly Color Door = new(0.75f, 0.5f, 0.25f);
    public static readonly Color Water = new(0.25f, 0.4f, 0.7f);
    public static readonly Color Lava = new(0.85f, 0.3f, 0.1f);
    public static readonly Color Tree = new(0.2f, 0.45f, 0.2f);
    public static readonly Color Stairs = new(0.95f, 0.85f, 0.4f);
    public static readonly Color Fountain = new(0.4f, 0.7f, 1f);
    public static readonly Color Altar = new(0.9f, 0.9f, 0.95f);
    public static readonly Color Monster = new(0.85f, 0.25f, 0.2f);
    public static readonly Color Hero = new(1f, 0.95f, 0.75f);
    public static readonly Color CursorColor = HudTheme.CursorGold;

    public MinimapModel? Model { get; private set; }
    public TilePos? Cursor { get; set; }
    /// <summary>Draw the cursor as the pad's gold glow (the full map's pad cursor), not a thin frame.</summary>
    public bool CursorGlow { get; set; }

    public event Action<TilePos>? TileClicked;
    public event Action<TilePos>? TileHovered;

    public MinimapView()
    {
        MouseFilter = MouseFilterEnum.Stop;
        MouseDefaultCursorShape = CursorShape.PointingHand;
    }

    public void Apply(MinimapModel model)
    {
        Model = model;
        QueueRedraw();
    }

    public TilePos? TileAtLocal(Vector2 local) => MinimapModel.TileAt(local.X, local.Y, Size.X, Size.Y);

    /// <summary>The tile's centre in screen (canvas) coordinates.</summary>
    public Vector2 PointOf(TilePos t) =>
        GlobalPosition + new Vector2((t.X + 0.5f) * Size.X / MapConstants.Cols, (t.Y + 0.5f) * Size.Y / MapConstants.Rows);

    public void Hover(TilePos t) => TileHovered?.Invoke(t);
    public void Click(TilePos t) => TileClicked?.Invoke(t);

    public override void _GuiInput(InputEvent e)
    {
        if (e is InputEventMouseMotion mm && TileAtLocal(mm.Position) is TilePos h)
            Hover(h);
        else if (e is InputEventMouseButton { Pressed: true, ButtonIndex: MouseButton.Left } mb
                 && TileAtLocal(mb.Position) is TilePos c)
        {
            Click(c);
            AcceptEvent();
        }
    }

    public override void _Draw()
    {
        if (Model == null)
            return;
        float px = Size.X / MapConstants.Cols, py = Size.Y / MapConstants.Rows;
        for (int y = 0; y < MapConstants.Rows; y++)
        {
            for (int x = 0; x < MapConstants.Cols; x++)
            {
                var cell = Model.CellAt(x, y);
                if (cell == MinimapCell.Unexplored)
                    continue;
                var c = cell switch
                {
                    MinimapCell.Wall => Vitals.FRAME,
                    MinimapCell.Corridor => Corridor,
                    MinimapCell.Door => Door,
                    MinimapCell.Water => Water,
                    MinimapCell.Lava => Lava,
                    MinimapCell.Tree => Tree,
                    _ => Floor,
                };
                if (!Model.InSight(x, y))
                    c = c.Darkened(0.35f);
                DrawRect(new Rect2(x * px, y * py, px + 0.2f, py + 0.2f), c);
            }
        }
        bool large = px >= 8; // the full-screen map: markers fit in their tile
        float m = large ? px * 0.9f : Math.Max(px * 1.6f, 5f);
        var font = ThemeDB.FallbackFont;
        foreach (var mk in Model.Markers)
        {
            var ctr = new Vector2((mk.At.X + 0.5f) * px, (mk.At.Y + 0.5f) * py);
            switch (mk.Kind)
            {
                case MinimapMarkerKind.Hero:
                    float r = large ? px * 0.45f : Math.Max(px * 0.85f, 3.5f);
                    DrawCircle(ctr, r + 1.5f, Colors.Black);
                    DrawCircle(ctr, r, Hero);
                    break;
                case MinimapMarkerKind.Monster:
                    DrawCircle(ctr, large ? px * 0.35f : Math.Max(px * 0.6f, 2.2f), Monster);
                    break;
                case MinimapMarkerKind.Feature:
                    break;
                default:
                    var (col, ch) = mk.Kind switch
                    {
                        MinimapMarkerKind.StairsDown => (Stairs, ">"),
                        MinimapMarkerKind.StairsUp => (Stairs, "<"),
                        MinimapMarkerKind.Fountain => (Fountain, "{"),
                        _ => (Altar, "_"),
                    };
                    var box = new Rect2(ctr - new Vector2(m, m) / 2, new Vector2(m, m));
                    if (large)
                    {
                        DrawRect(box, new Color(0, 0, 0, 0.6f));
                        DrawString(font, ctr + new Vector2(-m * 0.3f, m * 0.35f), ch, HorizontalAlignment.Left, -1, (int)(m * 0.9f), col);
                    }
                    else
                    {
                        DrawRect(box, Colors.Black);
                        DrawRect(box.Grow(-1), col);
                    }
                    break;
            }
        }
        if (Cursor is TilePos cg && CursorGlow)
            PadFocus.DrawGlow(this, new Rect2(cg.X * px, cg.Y * py, px, py));
        else if (Cursor is TilePos cur)
            DrawRect(new Rect2(cur.X * px - 2, cur.Y * py - 2, px + 4, py + 4), CursorColor, false, 2);
    }
}

/// <summary>
/// The HUD's top-right stack, at the inventory column's width: the Menu button, the whole level
/// in its own frame (MapPanel), and LevelInfo's Depth/Turn/Gold/Armor tiles in a panel under it.
/// On a narrow screen the map frame hides and a map button beside Menu opens the full map.
/// The inventory column starts GAP_BELOW under the stack.
/// </summary>
public partial class Minimap : VBoxContainer
{
    public const float MAP_W = InventoryColumn.WIDTH - 2 * HudTheme.PanelPad;
    public const float MAP_H = MAP_W * MapConstants.Rows / MapConstants.Cols;
    public const float GAP_BELOW = HudTheme.PanelGap;
    public static readonly Vector2 BUTTON = new(40, 40);

    public MinimapView View { get; }
    /// <summary>The map's frame; hidden on a narrow screen.</summary>
    public PanelContainer MapPanel { get; }
    /// <summary>The row over the map: the map button (narrow screens) and Menu, at the right.</summary>
    public HBoxContainer TopRow { get; }
    /// <summary>Shown instead of the map on a narrow screen; pressing it opens the full map.</summary>
    public Button MapButton { get; }
    /// <summary>"≡ Menu (Esc)" at the top right: opens the game menu (Settings).</summary>
    public Button MenuButton { get; }
    public MinimapModel? Model => View.Model;

    private bool _collapsed;

    public Minimap()
    {
        MouseFilter = MouseFilterEnum.Ignore;
        CustomMinimumSize = new Vector2(InventoryColumn.WIDTH, 0);
        AddThemeConstantOverride("separation", HudTheme.SpaceM);

        TopRow = new HBoxContainer { MouseFilter = MouseFilterEnum.Ignore, Alignment = BoxContainer.AlignmentMode.End };
        TopRow.AddThemeConstantOverride("separation", HudTheme.SpaceM);
        AddChild(TopRow);
        MapButton = HudButton.Icon("cmd_overview", "Map (Ctrl-M)", BUTTON);
        MapButton.Visible = false;
        TopRow.AddChild(MapButton);
        MenuButton = MakeMenuButton();
        TopRow.AddChild(MenuButton);

        MapPanel = new PanelContainer { MouseFilter = MouseFilterEnum.Ignore };
        HudTheme.ApplyPanelShader(MapPanel, HudTheme.ObsidianBg, borderPx: 2.0f, cornerRadius: 3.0f, cornerAccent: 0.85f, margin: HudTheme.PanelPad);
        AddChild(MapPanel);
        View = new MinimapView { CustomMinimumSize = new Vector2(MAP_W, MAP_H), TooltipText = "Click to travel · Ctrl-M: full map" };
        MapPanel.AddChild(View);

        SetAnchorsAndOffsetsPreset(LayoutPreset.TopRight);
        GrowHorizontal = GrowDirection.Begin;
        OffsetRight = -HudTheme.Edge;
        OffsetTop = HudTheme.Edge;
    }

    public override void _Ready()
    {
        GetViewport().SizeChanged += Fit;
        Fit();
    }

    /// <summary>Puts LevelInfo's tile panel under the map.</summary>
    public void AddInfo(Control info) => AddChild(info);

    public bool IsCollapsed() => _collapsed;

    /// <summary>Where the pad's Minimap area is: the map frame, or the map button when collapsed.</summary>
    public Rect2 FocusRect() => _collapsed ? MapButton.GetGlobalRect() : MapPanel.GetGlobalRect();

    /// <summary>A screen narrower than InventoryColumn.NARROW shows the map button instead of the map.</summary>
    private void Fit()
    {
        _collapsed = GetViewportRect().Size.X < InventoryColumn.NARROW;
        MapPanel.Visible = !_collapsed;
        MapButton.Visible = _collapsed;
        ResetSize();
        OffsetLeft = -InventoryColumn.WIDTH - HudTheme.Edge; // reset_size keeps the left edge; keep the right one
        OffsetRight = -HudTheme.Edge;
    }

    public void Apply(Snapshot s) => View.Apply(MinimapModel.Build(s));

    /// <summary>
    /// "≡ Menu [Esc]": a raised button (filled, bright bronze frame, drop shadow) with the key in
    /// its own keycap, so the game menu reads as a button at a glance.
    /// </summary>
    private static Button MakeMenuButton()
    {
        const int keyW = 30;
        var b = new Button
        {
            Text = "Menu",
            Icon = HudTheme.LoadIcon("cmd_menu"),
            TooltipText = "Game menu: settings, hints",
            FocusMode = FocusModeEnum.None,
            SizeFlagsVertical = SizeFlags.ShrinkCenter,
            CustomMinimumSize = new Vector2(0, 34),
            MouseDefaultCursorShape = CursorShape.PointingHand,
        };
        b.AddThemeFontOverride("font", HudButton.SerifFont);
        b.AddThemeFontSizeOverride("font_size", HudTheme.TextBody);
        b.AddThemeConstantOverride("icon_max_width", 15);
        b.AddThemeConstantOverride("h_separation", HudTheme.SpaceM);
        foreach (var state in new[] { "icon_normal_color", "icon_hover_color", "icon_pressed_color", "icon_focus_color" })
            b.AddThemeColorOverride(state, HudTheme.GoldAccent);
        b.AddThemeColorOverride("font_color", HudTheme.ParchmentText);
        b.AddThemeColorOverride("font_hover_color", HudTheme.HoverGold);
        b.AddThemeColorOverride("font_pressed_color", HudTheme.HoverGold);
        b.AddThemeColorOverride("font_hover_pressed_color", HudTheme.HoverGold);

        StyleBoxFlat Raised(Color fill, Color border, int shadowY)
        {
            var sb = new StyleBoxFlat { BgColor = fill, BorderColor = border, ShadowColor = new Color(0, 0, 0, 0.6f), ShadowSize = 4, ShadowOffset = new Vector2(0, shadowY) };
            sb.SetBorderWidthAll(1);
            sb.BorderWidthBottom = 2;
            sb.SetCornerRadiusAll(3);
            sb.ContentMarginLeft = 10;
            sb.ContentMarginRight = 10 + keyW + HudTheme.SpaceM;
            sb.ContentMarginTop = sb.ContentMarginBottom = HudTheme.SpaceS;
            return sb;
        }
        var normal = Raised(new Color(0.19f, 0.145f, 0.085f, 0.97f), new Color(HudTheme.BronzeBright, 0.85f), 2);
        var hover = Raised(new Color(0.27f, 0.205f, 0.11f, 0.98f), HudTheme.BronzeBright, 2);
        var pressed = Raised(new Color(0.13f, 0.10f, 0.06f, 0.98f), HudTheme.BronzeBright, 0);
        b.AddThemeStyleboxOverride("normal", normal);
        b.AddThemeStyleboxOverride("hover", hover);
        b.AddThemeStyleboxOverride("pressed", pressed);
        b.AddThemeStyleboxOverride("hover_pressed", pressed);
        b.AddThemeStyleboxOverride("focus", new StyleBoxEmpty());

        // The top-edge highlight that makes it look raised.
        var shine = new ColorRect { Color = new Color(HudTheme.BronzeBright, 0.35f), MouseFilter = MouseFilterEnum.Ignore };
        shine.SetAnchorsPreset(LayoutPreset.TopWide);
        shine.OffsetLeft = 3; shine.OffsetRight = -3; shine.OffsetTop = 1; shine.OffsetBottom = 2;
        b.AddChild(shine);

        var cap = new PanelContainer { MouseFilter = MouseFilterEnum.Ignore };
        var capBox = new StyleBoxFlat { BgColor = new Color(0.07f, 0.055f, 0.035f, 1f), BorderColor = new Color(0.35f, 0.29f, 0.17f) };
        capBox.SetBorderWidthAll(1);
        capBox.SetCornerRadiusAll(2);
        cap.AddThemeStyleboxOverride("panel", capBox);
        var key = new Label { Text = "Esc", HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center };
        key.AddThemeFontOverride("font", HudButton.SerifFont);
        key.AddThemeFontSizeOverride("font_size", HudTheme.TextCaption - 1);
        key.AddThemeColorOverride("font_color", HudTheme.MutedSepia);
        cap.AddChild(key);
        cap.SetAnchorsPreset(LayoutPreset.CenterRight);
        cap.OffsetLeft = -10 - keyW; cap.OffsetRight = -10; cap.OffsetTop = -9; cap.OffsetBottom = 9;
        b.AddChild(cap);
        return b;
    }


    public void SetHoverForTest(TilePos t) => View.Hover(t);
    public void ClickForTest(TilePos t) => View.Click(t);
}
