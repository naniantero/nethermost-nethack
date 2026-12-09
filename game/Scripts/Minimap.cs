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
    public static readonly Color CursorColor = new(1f, 0.82f, 0.4f);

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
/// The minimap in the HUD's top-right corner: the whole level at the inventory column's width,
/// with Dlvl, turn, gold and AC (LevelInfo) in a row under it. On a narrow screen the map
/// shrinks to a map button at the row's left; the button opens the full map. The inventory
/// column starts GAP_BELOW under the frame.
/// </summary>
public partial class Minimap : PanelContainer
{
    public const float MAP_W = InventoryColumn.WIDTH - 2 * HudTheme.PanelPad;
    public const float MAP_H = MAP_W * MapConstants.Rows / MapConstants.Cols;
    public const float GAP_BELOW = HudTheme.PanelGap;
    public static readonly Vector2 BUTTON = new(40, 40);

    public MinimapView View { get; }
    public VBoxContainer Column { get; }
    /// <summary>The row under the map: the map button (narrow screens), LevelInfo and ⚙.</summary>
    public HBoxContainer InfoRow { get; }
    /// <summary>Shown instead of the map on a narrow screen; pressing it opens the full map.</summary>
    public Button MapButton { get; }
    /// <summary>⚙ at the row's right end: opens Settings.</summary>
    public Button SettingsButton { get; }
    public MinimapModel? Model => View.Model;

    private bool _collapsed;

    public Minimap()
    {
        MouseFilter = MouseFilterEnum.Ignore;
        HudTheme.ApplyPanelShader(this, HudTheme.ObsidianBg, borderPx: 2.0f, cornerRadius: 3.0f, cornerAccent: 0.85f, margin: HudTheme.PanelPad);
        CustomMinimumSize = new Vector2(InventoryColumn.WIDTH, 0);
        Column = new VBoxContainer { MouseFilter = MouseFilterEnum.Ignore };
        Column.AddThemeConstantOverride("separation", HudTheme.SpaceM);
        AddChild(Column);
        View = new MinimapView { CustomMinimumSize = new Vector2(MAP_W, MAP_H), TooltipText = "Click to travel · Ctrl-M: full map" };
        Column.AddChild(View);
        InfoRow = new HBoxContainer { MouseFilter = MouseFilterEnum.Ignore };
        InfoRow.AddThemeConstantOverride("separation", HudTheme.SpaceL);
        Column.AddChild(InfoRow);
        MapButton = MakeIconButton("cmd_overview", "Map (Ctrl-M)");
        MapButton.Visible = false;
        InfoRow.AddChild(MapButton);
        SettingsButton = MakeIconButton("cmd_settings", "Settings (Esc)");
        InfoRow.AddChild(new Control { SizeFlagsHorizontal = SizeFlags.ExpandFill, MouseFilter = MouseFilterEnum.Ignore });
        InfoRow.AddChild(SettingsButton);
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

    /// <summary>Puts LevelInfo in the row beside the map button.</summary>
    public void AddInfo(Control info)
    {
        info.SizeFlagsVertical = SizeFlags.ShrinkCenter;
        InfoRow.AddChild(info);
        InfoRow.MoveChild(info, MapButton.GetIndex() + 1);
    }

    public bool IsCollapsed() => _collapsed;

    /// <summary>A screen narrower than InventoryColumn.NARROW shows the map button instead of the map.</summary>
    private void Fit()
    {
        _collapsed = GetViewportRect().Size.X < InventoryColumn.NARROW;
        View.Visible = !_collapsed;
        MapButton.Visible = _collapsed;
        ResetSize();
        OffsetLeft = -InventoryColumn.WIDTH - HudTheme.Edge; // reset_size keeps the left edge; keep the right one
        OffsetRight = -HudTheme.Edge;
    }

    public void Apply(Snapshot s) => View.Apply(MinimapModel.Build(s));

    /// <summary>A HUD icon button: the slot frame (as on the Hotbar) under a gold icon, with its hover sheen.</summary>
    /// <summary>A gold SVG icon in a slot frame (the map and settings buttons, the collapsed pack).</summary>
    internal static Button MakeIconButton(string icon, string tip)
    {
        var b = new Button
        {
            CustomMinimumSize = BUTTON,
            TooltipText = tip,
            Icon = HudTheme.LoadIcon(icon),
            ExpandIcon = true,
            IconAlignment = HorizontalAlignment.Center,
            VerticalIconAlignment = VerticalAlignment.Center,
            FocusMode = FocusModeEnum.None,
            SizeFlagsVertical = SizeFlags.ShrinkCenter,
            MouseDefaultCursorShape = CursorShape.PointingHand,
        };
        b.AddThemeConstantOverride("icon_max_width", 22);
        foreach (var state in new[] { "icon_normal_color", "icon_hover_color", "icon_pressed_color", "icon_focus_color" })
            b.AddThemeColorOverride(state, HudTheme.GoldAccent);
        var empty = new StyleBoxEmpty();
        foreach (var state in new[] { "normal", "hover", "pressed", "focus" })
            b.AddThemeStyleboxOverride(state, empty);
        var frame = new Panel { ShowBehindParent = true, MouseFilter = MouseFilterEnum.Ignore };
        frame.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        b.AddChild(frame);
        var mat = HudTheme.ApplySlotShader(frame, HudTheme.BronzeMid, filled: true, borderPx: 1.5f, cornerRadius: 2.5f);
        HudTheme.AttachSlotJuice(b, mat);
        b.Pressed += () => HudTheme.PunchSlot(b, mat);
        return b;
    }

    public void SetHoverForTest(TilePos t) => View.Hover(t);
    public void ClickForTest(TilePos t) => View.Click(t);
}
