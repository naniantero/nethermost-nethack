using Godot;
using NetHack3D.Bridge;
using NetHack3D.Core;

namespace NetHack3D;

/// <summary>
/// The full-screen map (Ctrl-M, or the Hub's ↓ view): the Level's overview (there is no minimap on the HUD, ADR 0008),
/// framed on what is explored (<see cref="MapFrame"/>), over the blurred world under the views' tabs, with a legend.
/// A click travels there (or picks it in getpos).
/// </summary>
public partial class MapScreen : CanvasLayer
{
    private readonly Control _root;
    private readonly Label _title;
    private readonly PanelContainer _panel;
    private readonly RichTextLabel _legend; // the keys, right of the map's key
    private readonly HFlowContainer _key; // the grounds' swatches and the markers' signs

    public MinimapView View { get; }

    /// <summary>The pad's cursor on the map, or null until the pad points.</summary>
    public TilePos? PadCursor { get; private set; }

    public MapScreen()
    {
        Layer = HudLayers.View;
        Visible = false;
        _root = new Control { MouseFilter = Control.MouseFilterEnum.Stop };
        _root.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
        AddChild(_root);
        _root.AddChild(HudTheme.Blur());

        _panel = new PanelContainer { MouseFilter = Control.MouseFilterEnum.Ignore };
        HudTheme.ApplyViewFrame(_panel);
        _root.AddChild(_panel);
        var col = new VBoxContainer { MouseFilter = Control.MouseFilterEnum.Ignore };
        col.AddThemeConstantOverride("separation", HudTheme.SectionGap);
        _panel.AddChild(col);
        _title = HudText.Make(TextRole.Title);
        col.AddChild(_title);
        View = new MinimapView();
        col.AddChild(View);
        col.AddChild(HudTheme.Divider());
        var foot = new HBoxContainer { MouseFilter = Control.MouseFilterEnum.Ignore };
        foot.AddThemeConstantOverride("separation", FootGap);
        col.AddChild(foot);
        _key = BuildKey();
        foot.AddChild(_key);
        _legend = HudText.KeyHint();
        _legend.SizeFlagsHorizontal = Control.SizeFlags.ShrinkEnd; // as wide as it reads: the key takes the rest
        _legend.HorizontalAlignment = HorizontalAlignment.Right;
        foot.AddChild(_legend);
        ShowLegend();
    }

    /// <summary>
    /// The map's key: a swatch for each ground's colour, drawn with the map's own (<see cref="MinimapView.CellColor"/>), seen
    /// now against remembered, then the markers' signs (agent-tester issue 50: no state by colour alone). It wraps on a
    /// narrow screen.
    /// </summary>
    private static HFlowContainer BuildKey()
    {
        var flow = new HFlowContainer { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill, MouseFilter = Control.MouseFilterEnum.Ignore };
        flow.AddThemeConstantOverride("h_separation", KeyGap);
        flow.AddThemeConstantOverride("v_separation", KeyRowGap);
        foreach (var (cell, inSight, words) in new[]
                 {
                     (MinimapCell.Floor, true, "Floor in sight"), (MinimapCell.Floor, false, "Remembered"),
                     (MinimapCell.Wall, true, "Wall"), (MinimapCell.Corridor, true, "Corridor"), (MinimapCell.Door, true, "Door"),
                 })
        {
            var item = new HBoxContainer { MouseFilter = Control.MouseFilterEnum.Ignore };
            item.AddThemeConstantOverride("separation", HudTheme.SpaceS);
            item.AddChild(new ColorRect
            {
                Color = MinimapView.CellColor(cell, inSight), CustomMinimumSize = HudTheme.IconBadgeSize,
                SizeFlagsVertical = Control.SizeFlags.ShrinkCenter, MouseFilter = Control.MouseFilterEnum.Ignore,
            });
            item.AddChild(HudText.Make(TextRole.Body, words));
            flow.AddChild(item);
        }
        foreach (var (kind, sign, words) in new[]
                 {
                     (MinimapMarkerKind.Hero, "●", "You"), (MinimapMarkerKind.StairsDown, "> <", "Stairs"),
                     (MinimapMarkerKind.Altar, "_", "Altar"), (MinimapMarkerKind.Fountain, "{", "Fountain"),
                     (MinimapMarkerKind.Monster, "●", "Monster"),
                 })
        {
            var item = new HBoxContainer { MouseFilter = Control.MouseFilterEnum.Ignore };
            item.AddThemeConstantOverride("separation", HudTheme.SpaceS);
            item.AddChild(HudText.Make(TextRole.Body, sign, MinimapView.MarkerColor(kind)));
            item.AddChild(HudText.Make(TextRole.Body, words));
            flow.AddChild(item);
        }
        return flow;
    }

    private const int KeyGap = HudTheme.SpaceL;
    private const int FootGap = HudTheme.SpaceXl; // between the key and the keys' hint
    private const int KeyRowGap = HudTheme.SpaceXs;

    /// <summary>The key's height wrapped at <paramref name="width"/>: its items in rows, as the flow lays them out.</summary>
    private float KeyHeight(float width)
    {
        float x = 0, row = 0, h = 0;
        foreach (var c in _key.GetChildren().OfType<Control>())
        {
            var m = c.GetCombinedMinimumSize();
            if (x > 0 && x + KeyGap + m.X > width)
            {
                h += row + KeyRowGap;
                x = row = 0;
            }
            x += (x > 0 ? KeyGap : 0) + m.X;
            row = Mathf.Max(row, m.Y);
        }
        return h + row;
    }

    public override void _EnterTree()
    {
        HudButton.PadKeysChanged += ShowLegend;
        GetViewport().SizeChanged += Relayout;
    }

    public override void _ExitTree()
    {
        HudButton.PadKeysChanged -= ShowLegend;
        GetViewport().SizeChanged -= Relayout;
    }

    private void ShowLegend() => HudText.SetKeyHint(_legend, HudButton.PadKeys()
        ? HudText.JoinHints("{Stick}: move the cursor", "{LT/RT}: stairs, doors, creatures", "{Ⓐ}: travel there", ViewTabs.HintTail(true))
        : HudText.JoinHints("{Click} or {Arrows} and {Enter}: travel there", ViewTabs.HintTail(false, "Ctrl-M")));

    public bool IsOpen() => Visible;

    /// <summary>The legend's words; for tests.</summary>
    public string LegendText() => _legend.GetParsedText();

    /// <summary>The map's and its key's rects on screen (for tests).</summary>
    public (Rect2 Map, Rect2 Key) MapAndKeyRects() => (View.GetGlobalRect(), _key.GetGlobalRect());

    /// <summary>The panel's rect on screen (for tests).</summary>
    public Rect2 PanelRect() => _panel.GetGlobalRect();

    private Snapshot? _snap;
    private Control? _tip;
    private string _tipText = "";
    private double _rest;

    /// <summary>The text of the pad cursor's tile tip on show, or "".</summary>
    public string ShownTip() => _tip != null ? _tipText : "";

    /// <summary>Opens the map; the pad opens it with its cursor at `padAt`. `whole` shows the whole Level, not what is explored (getpos).</summary>
    public void Open(Snapshot s, TilePos? padAt = null, bool whole = false)
    {
        _whole = whole;
        Apply(s);
        Visible = true;
        if (padAt is TilePos t)
            Point(t);
        Layout();
    }

    public void Close()
    {
        Visible = false;
        HideTip();
        if (PadCursor == null)
            return;
        PadCursor = null;
        View.Cursor = null;
        View.CursorGlow = false;
        View.QueueRedraw();
    }

    /// <summary>A stick held this long on the map steps <see cref="FastStep"/> Tiles a step (agent-tester issue 81).</summary>
    public const double FastAfterSeconds = 0.5;

    public const int FastStep = 3;

    /// <summary>LT (-1) or RT (1): the cursor jumps to the previous or next stairs, door, feature or creature, nearest the
    /// Hero first (<see cref="MapJumps"/>), as the keys' getpos jumps (agent-tester issue 81).</summary>
    public void Jump(int dir)
    {
        if (_snap == null)
            return;
        if (MapJumps.Next(MapJumps.Points(_snap), PadCursor ?? _snap.Hero, dir) is TilePos t)
            Point(t);
    }

    /// <summary>The D-pad or stick: the first press puts the cursor on `start`, later ones move it.</summary>
    public void Step(int dx, int dy, TilePos start)
    {
        var at = PadCursor ?? start;
        if (PadCursor != null)
            at = new TilePos(at.X + dx, at.Y + dy);
        Point(View.Frame.Clamp(at)); // the frame holds every explored Tile: past it is nothing to travel to
    }

    /// <summary>The pad's A: a click on the cursor's tile (Main closes the map and travels). On the Hero's own Tile, where
    /// the cursor opens, nothing: the map stays open for a push of the stick (agent-tester issue 30).</summary>
    public bool Travel()
    {
        if (PadCursor is not TilePos t || t == _snap?.Hero)
            return false;
        View.Click(t);
        return true;
    }

    private void Point(TilePos t)
    {
        if (PadCursor != t)
        {
            HideTip();
            _rest = TipDelay;
        }
        PadCursor = t;
        View.Cursor = t;
        View.CursorGlow = true;
        View.QueueRedraw();
    }

    public void Apply(Snapshot s)
    {
        _snap = s;
        View.Apply(MinimapModel.Build(s));
        Refit();
        _title.Text = StatusLine.Level(s); // the Level as the status line names it: "Dlvl 6", "Home 1"
        if (_tip != null && PadCursor is TilePos t && TileTipText(s, t, Doors) != _tipText)
        {
            HideTip(); // the tile changed under a resting cursor: show it anew
            _rest = 0;
        }
    }

    /// <summary>How long the pad cursor rests on a tile before its tip shows.</summary>
    public const double TipDelay = 0.5;
    private const float TipPastGlow = 4; // the tip clears the pad cursor's glow by this much
    private const float MinMapWidth = 60; // the map's least size, on the smallest window
    private const float MinMapHeight = 40;
    private const float MaxCell = 40; // a Tile's most size: a first room shows large, still with room round it
    private Vector2 _room = new(MinMapWidth, MinMapHeight); // the map's room in the panel (Layout)
    private bool _whole; // the whole Level, for getpos

    /// <summary>Doors the Hero found locked: their tips say so.</summary>
    public LockedDoors? Doors { get; set; }

    /// <summary>A map tile's name and hint line, as the map's Tile Tip says them ("" on a plain tile).</summary>
    private static string TileTipText(Snapshot? s, TilePos tp, LockedDoors? doors = null) =>
        s == null ? "" : TileCommands.TipText(s, tp, NetHackBridgeClient.GlyphName, doors);

    /// <summary>A cursor at rest for TipDelay shows its tile's tip.</summary>
    public override void _Process(double delta)
    {
        if (!Visible || PadCursor is not TilePos t || _tip != null)
            return;
        _rest -= delta;
        if (_rest > 0)
            return;
        _rest = double.MaxValue; // once per rest
        string text = TileTipText(_snap, t, Doors);
        if (text == "" || HudTip.Panel(text) is not Control tip)
            return;
        tip.MouseFilter = Control.MouseFilterEnum.Ignore;
        _tip = tip;
        _tipText = text;
        _root.AddChild(tip);
        PlaceTip(t);
    }

    private void HideTip()
    {
        _tip?.QueueFree();
        _tip = null;
        _tipText = "";
    }

    /// <summary>Above or below the tile, toward the middle of the screen.</summary>
    private void PlaceTip(TilePos t)
    {
        if (_tip == null)
            return;
        var c = View.PointOf(t);
        float half = View.Frame.Cell / 2 + TipPastGlow;
        HudTip.Place(_tip, new Rect2(c, Vector2.Zero).Grow(half), _root.GetViewportRect().Size);
    }

    private void Relayout()
    {
        if (Visible)
            Layout();
    }

    /// <summary>A Hub view: the whole screen under the views' title bar, the map as large as fits in it.</summary>
    private void Layout()
    {
        var r = ViewTabs.ViewRect(_root.GetViewportRect().Size);
        _panel.Position = r.Position;
        _panel.CustomMinimumSize = r.Size;
        _panel.Size = r.Size;
        // Room for the map: the frame's padding, the title, the divider and the legend take the rest.
        float pad = 2 * HudTheme.DialogPad;
        var legend = _legend.GetCombinedMinimumSize();
        float hint = _legend.Visible ? legend.X + FootGap : 0; // hidden on touch
        float foot = Mathf.Max(legend.Y, KeyHeight(r.Size.X - pad - hint));
        float chrome = _title.GetCombinedMinimumSize().Y + foot + 3 * HudTheme.SectionGap + 1;
        _room = new Vector2(Mathf.Max(r.Size.X - pad, MinMapWidth), Mathf.Max(r.Size.Y - pad - chrome, MinMapHeight));
        View.SizeFlagsHorizontal = Control.SizeFlags.ShrinkCenter;
        View.SizeFlagsVertical = Control.SizeFlags.ExpandFill | Control.SizeFlags.ShrinkCenter;
        Refit();
    }

    /// <summary>The frame for what is explored now, in the room Layout left; the view as large as the frame.</summary>
    private void Refit()
    {
        if (View.Model is not { } m)
            return;
        View.Frame = _whole ? MapFrame.Whole(_room.X, _room.Y) : MapFrame.Fit(m, _room.X, _room.Y, MaxCell);
        var (w, h) = View.Frame.Size;
        View.CustomMinimumSize = new Vector2(w, h);
        View.QueueRedraw();
    }
}
