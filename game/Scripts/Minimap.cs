using System;
using Godot;
using NetHack3D.Core;

namespace NetHack3D;

/// <summary>
/// Draws a MinimapModel: the whole 80×21 level, explored tiles only, the ones out of the
/// Hero's sight dimmer, markers for the Hero, stairs, altars, fountains and seen monsters.
/// On the full map (Interactive) clicking a tile, or pointing at it, is reported; Main decides what it means.
/// </summary>
public partial class MinimapView : Control
{
    public override GodotObject _MakeCustomTooltip(string forText) => HudTip.Panel(forText);

    private static readonly Color Floor = new(0.42f, 0.36f, 0.27f);
    private static readonly Color Corridor = new(0.32f, 0.28f, 0.22f);
    private static readonly Color Door = new(0.75f, 0.5f, 0.25f);
    private static readonly Color Water = new(0.25f, 0.4f, 0.7f);
    private static readonly Color Lava = new(0.85f, 0.3f, 0.1f);
    private static readonly Color Tree = new(0.2f, 0.45f, 0.2f);
    private static readonly Color Stairs = new(0.95f, 0.85f, 0.4f);
    private static readonly Color Fountain = new(0.4f, 0.7f, 1f);
    private static readonly Color Altar = new(0.9f, 0.9f, 0.95f);
    private static readonly Color Monster = new(0.85f, 0.25f, 0.2f);
    private static readonly Color Hero = new(1f, 0.95f, 0.75f);
    private static readonly Color FeatureShade = new(0, 0, 0, 0.6f); // under a feature's glyph on the large map

    public MinimapModel? Model { get; private set; }
    public TilePos? Cursor { get; set; }
    /// <summary>Draw the cursor as the pad's gold glow (the full map's pad cursor), not a thin frame.</summary>
    public bool CursorGlow { get; set; }

    public event Action<TilePos>? TileClicked;
    public event Action<TilePos>? TileHovered;

    /// <summary>Report clicks and pointing (the full map). Off, a view only: it still takes the mouse, so a
    /// click on it never reaches the 3D view under it, and shows its tip.</summary>
    public bool Interactive
    {
        get => _interactive;
        set
        {
            _interactive = value;
            MouseDefaultCursorShape = value ? CursorShape.PointingHand : CursorShape.Arrow;
        }
    }

    private bool _interactive = true;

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

    private TilePos? TileAtLocal(Vector2 local) => MinimapModel.TileAt(local.X, local.Y, Size.X, Size.Y);

    /// <summary>The tile's centre in screen (canvas) coordinates.</summary>
    public Vector2 PointOf(TilePos t) =>
        GlobalPosition + new Vector2((t.X + 0.5f) * Size.X / MapConstants.Cols, (t.Y + 0.5f) * Size.Y / MapConstants.Rows);

    public void Hover(TilePos t) => TileHovered?.Invoke(t);
    public void Click(TilePos t) => TileClicked?.Invoke(t);

    public override void _GuiInput(InputEvent e)
    {
        if (!Interactive)
        {
            if (e is InputEventMouseButton)
                AcceptEvent();
            return;
        }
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
                    MinimapCell.Wall => HudTheme.BronzeMid,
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
        var font = HudButton.SerifFont;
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
                        DrawRect(box, FeatureShade);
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
            HudTheme.DrawGlow(this, new Rect2(cg.X * px, cg.Y * py, px, py));
        else if (Cursor is TilePos cur)
            DrawRect(new Rect2(cur.X * px - 2, cur.Y * py - 2, px + 4, py + 4), HudTheme.CursorGold, false, 2);
    }
}

/// <summary>
/// The HUD's bottom-left corner: the whole level in its own frame, a view only (the full map, Ctrl-M or the
/// Hub, is where the map is used). Hidden on a screen too narrow for it beside the vitals' status icons (FITS).
/// </summary>
public partial class Minimap : PanelContainer
{
    public const float WIDTH = 342.0f; // two 156 px columns, TileGap between, PanelPad each side (the width of the removed pack column, ADR 0008)
    /// <summary>The least screen width that shows the map: it fits PanelGap left of the vitals' status icons' room.</summary>
    public const float FITS = 2 * (HudTheme.Edge + WIDTH + HudTheme.PanelGap + Vitals.LeftReach);
    public const float MAP_W = WIDTH - 2 * HudTheme.PanelPad;
    public const float MAP_H = MAP_W * MapConstants.Rows / MapConstants.Cols;

    public MinimapView View { get; }
    public MinimapModel? Model => View.Model;

    public Minimap()
    {
        MouseFilter = MouseFilterEnum.Ignore;
        HudTheme.ApplyDockedFrame(this);
        View = new MinimapView { Interactive = false, CustomMinimumSize = new Vector2(MAP_W, MAP_H), TooltipText = "Minimap\nCtrl-M: full map" };
        AddChild(View);
        SetAnchorsAndOffsetsPreset(LayoutPreset.BottomLeft);
        GrowVertical = GrowDirection.Begin;
    }

    public override void _EnterTree() => GetViewport().SizeChanged += Fit;

    public override void _Ready() => Fit(); // after the children are in, for their size

    public override void _ExitTree() => GetViewport().SizeChanged -= Fit;

    /// <summary>
    /// Shown only where the screen leaves FITS beside the safe area's left inset; Edge in from the safe area's
    /// bottom-left corner (a phone's camera cutout and home indicator).
    /// </summary>
    private void Fit()
    {
        var vp = GetViewportRect().Size;
        var s = HudTheme.ScreenRect(vp);
        Visible = vp.X - 2 * WindowFit.Insets().Left >= FITS; // the vitals are centred on the window
        ResetSize();
        OffsetLeft = s.Position.X;
        OffsetRight = s.Position.X + Size.X;
        OffsetBottom = -HudTheme.BottomEdge;
        OffsetTop = -HudTheme.BottomEdge - Size.Y;
    }

    public void Apply(Snapshot s) => View.Apply(MinimapModel.Build(s));
}
