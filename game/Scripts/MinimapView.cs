using System;
using Godot;
using NetHack3D.Core;

namespace NetHack3D;

/// <summary>
/// Draws a MinimapModel in its <see cref="Frame"/> (the part of the Level shown, at its cell size): explored tiles
/// only, the ones out of the Hero's sight dimmer, markers for the Hero, stairs, altars, fountains,
/// boulders, traps and seen monsters.
/// Clicking a tile, or pointing at it, is reported; Main decides what it means. Only the full map (MapScreen) draws
/// it now; the name stays from the HUD minimap it was first (removed 2026-12-12, ADR 0008).
/// </summary>
public partial class MinimapView : Control
{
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
    private const float RememberedDarken = 0.35f; // a cell out of the Hero's sight
    private static readonly Color FeatureShade = new(0, 0, 0, 0.6f); // under a feature's glyph on the large map

    /// <summary>An explored cell's colour, darker out of the Hero's sight (remembered); the Map's key draws the same.</summary>
    public static Color CellColor(MinimapCell cell, bool inSight)
    {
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
        return inSight ? c : c.Darkened(RememberedDarken);
    }

    /// <summary>A marker's colour on the map; the Map's key draws its sign in it.</summary>
    public static Color MarkerColor(MinimapMarkerKind kind) => kind switch
    {
        MinimapMarkerKind.Hero => Hero,
        MinimapMarkerKind.Monster => Monster,
        MinimapMarkerKind.StairsDown or MinimapMarkerKind.StairsUp => Stairs,
        MinimapMarkerKind.Fountain => Fountain,
        MinimapMarkerKind.Boulder => HudTheme.MapBoulder,
        MinimapMarkerKind.Trap => HudTheme.MapTrap,
        _ => Altar,
    };

    /// <summary>A marker's sign on the large map and in the Map's key (the Hero and monsters are dots).</summary>
    public static string MarkerSign(MinimapMarkerKind kind) => kind switch
    {
        MinimapMarkerKind.StairsDown => ">",
        MinimapMarkerKind.StairsUp => "<",
        MinimapMarkerKind.Fountain => "{",
        MinimapMarkerKind.Boulder => "0",
        MinimapMarkerKind.Trap => "^",
        MinimapMarkerKind.Hero or MinimapMarkerKind.Monster => "●",
        _ => "_",
    };

    public MinimapModel? Model { get; private set; }

    /// <summary>The Tiles shown and their cell size; the owner sets it with the view's size (MapScreen.Refit).</summary>
    public MapFrame Frame { get; set; } = new(0, 0, MapConstants.Cols, MapConstants.Rows, 1f);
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

    private TilePos? TileAtLocal(Vector2 local) => Frame.TileAt(local.X, local.Y);

    /// <summary>The tile's centre in screen (canvas) coordinates.</summary>
    public Vector2 PointOf(TilePos t)
    {
        var (x, y) = Frame.CentreOf(t);
        return GlobalPosition + new Vector2(x, y);
    }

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
        var f = Frame;
        float px = f.Cell; // a square cell
        Vector2 Corner(int x, int y)
        {
            var (cx, cy) = f.CornerOf(new TilePos(x, y));
            return new Vector2(cx, cy);
        }
        for (int y = f.Y; y < f.Y + f.Rows; y++)
        {
            for (int x = f.X; x < f.X + f.Cols; x++)
            {
                var cell = Model.CellAt(x, y);
                if (cell == MinimapCell.Unexplored)
                    continue;
                DrawRect(new Rect2(Corner(x, y), new Vector2(px + 0.2f, px + 0.2f)), CellColor(cell, Model.InSight(x, y)));
            }
        }
        bool large = px >= 8; // the full-screen map: markers fit in their tile
        float m = large ? px * 0.9f : Math.Max(px * 1.6f, 5f);
        var font = HudButton.SerifFont;
        foreach (var mk in Model.Markers)
        {
            if (!f.Contains(mk.At))
                continue;
            var ctr = Corner(mk.At.X, mk.At.Y) + new Vector2(px, px) / 2;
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
                    var col = MarkerColor(mk.Kind);
                    var ch = MarkerSign(mk.Kind);
                    var box = new Rect2(ctr - new Vector2(m, m) / 2, new Vector2(m, m));
                    if (large)
                    {
                        DrawRect(box, FeatureShade);
                        int size = (int)(m * 0.9f); // the sign centred in its box, its line's ascent and descent balanced
                        float baseline = ctr.Y + (font.GetAscent(size) - font.GetDescent(size)) / 2;
                        DrawString(font, new Vector2(box.Position.X, baseline), ch, HorizontalAlignment.Center, m, size, col);
                    }
                    else
                    {
                        DrawRect(box, Colors.Black);
                        DrawRect(box.Grow(-1), col);
                    }
                    break;
            }
        }
        if (Cursor is TilePos cg && CursorGlow && f.Contains(cg))
            HudTheme.DrawGlow(this, new Rect2(Corner(cg.X, cg.Y), new Vector2(px, px)));
        else if (Cursor is TilePos cur && f.Contains(cur))
            DrawRect(new Rect2(Corner(cur.X, cur.Y) - new Vector2(2, 2), new Vector2(px + 4, px + 4)), HudTheme.CursorGold, false, 2);
    }
}
