using System;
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
    private readonly RichTextLabel _legend;
    private readonly HFlowContainer _key; // the grounds' swatches and the markers' signs
    private Label _inSight = null!; // the key's "Floor in sight", "In sight" on a Compact screen
    private readonly System.Collections.Generic.List<Label> _keyWords = new(); // each key item's words, after its swatch or sign

    /// <summary>Where the views' tab row starts on screen (Main sets it): a Compact title in that row stops short of it.</summary>
    public Func<float> TabsStart { get; set; } = () => float.MaxValue;
    private const string InSightWords = "Floor in sight", InSightShort = "In sight";
    private readonly VBoxContainer _col; // the title (not on a Compact screen), the map, the divider, the key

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
        _col = new VBoxContainer { MouseFilter = Control.MouseFilterEnum.Ignore };
        _col.AddThemeConstantOverride("separation", HudTheme.SectionGap);
        _panel.AddChild(_col);
        _title = HudText.Make(TextRole.Title);
        _title.TextOverrunBehavior = TextServer.OverrunBehavior.TrimEllipsis; // clipped on a Compact screen (PlaceTitle)
        _col.AddChild(_title);
        View = new MinimapView();
        _col.AddChild(View);
        _col.AddChild(HudTheme.Divider());
        _key = BuildKey();
        _col.AddChild(_key);
        _legend = HudText.KeyHint();
        _root.AddChild(_legend);
        ShowLegend();
    }

    /// <summary>
    /// The map's key: a swatch for each ground's colour, drawn with the map's own (<see cref="MinimapView.CellColor"/>), seen
    /// now against remembered, then the markers' signs (agent-tester issue 50: no state by colour alone). It wraps on a
    /// narrow screen.
    /// </summary>
    private HFlowContainer BuildKey()
    {
        var flow = new HFlowContainer { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill, MouseFilter = Control.MouseFilterEnum.Ignore };
        flow.AddThemeConstantOverride("v_separation", KeyRowGap);
        foreach (var (cell, inSight, words) in new[]
                 {
                     (MinimapCell.Floor, true, InSightWords), (MinimapCell.Floor, false, "Remembered"),
                     (MinimapCell.Wall, true, "Wall"), (MinimapCell.Corridor, true, "Corridor"), (MinimapCell.Door, true, "Door"),
                 })
        {
            var item = new HBoxContainer { MouseFilter = Control.MouseFilterEnum.Ignore };
            item.AddChild(new ColorRect
            {
                Color = MinimapView.CellColor(cell, inSight), CustomMinimumSize = HudTheme.IconBadgeSize,
                SizeFlagsVertical = Control.SizeFlags.ShrinkCenter, MouseFilter = Control.MouseFilterEnum.Ignore,
            });
            var label = HudText.Make(TextRole.Body, words);
            if (cell == MinimapCell.Floor && inSight)
                _inSight = label;
            _keyWords.Add(label);
            item.AddChild(label);
            flow.AddChild(item);
        }
        foreach (var (kind, words) in new[]
                 {
                     (MinimapMarkerKind.Hero, "You"), (MinimapMarkerKind.StairsDown, "Stairs"), (MinimapMarkerKind.Altar, "Altar"),
                     (MinimapMarkerKind.Fountain, "Fountain"), (MinimapMarkerKind.Boulder, "Boulder"), (MinimapMarkerKind.Trap, "Trap"),
                     (MinimapMarkerKind.Monster, "Monster"),
                 })
        {
            string sign = kind == MinimapMarkerKind.StairsDown ? "> <" : MinimapView.MarkerSign(kind); // both stairs on one key
            var item = new HBoxContainer { MouseFilter = Control.MouseFilterEnum.Ignore };
            item.AddChild(HudText.Glyph(sign, HudTheme.GlyphRow, MinimapView.MarkerColor(kind)));
            var label = HudText.Make(TextRole.Body, words);
            _keyWords.Add(label);
            item.AddChild(label);
            flow.AddChild(item);
        }
        return flow;
    }

    // The key's gaps: between items, and from a swatch or sign to its words; closer on a Compact screen, so the key is
    // one row (agent-tester issue 97).
    private const int KeyGapWide = HudTheme.SpaceL, KeyGapCompact = HudTheme.SpaceM;
    private const int WordGapWide = HudTheme.SpaceS, WordGapCompact = HudTheme.SpaceXs;
    private int KeyGap => _compact ? KeyGapCompact : KeyGapWide;
    private bool _compact;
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

    /// <summary>The Level's title on screen, for tests.</summary>
    public Rect2 TitleRect() => _title.GetGlobalRect();

    /// <summary>Whether the key's items all sit on one row, for tests.</summary>
    public bool KeyOneRow()
    {
        var items = _key.GetChildren().OfType<Control>().ToList();
        float shortest = items.Min(i => i.Size.Y);
        return items.All(c => c.Position.Y < shortest); // a second row starts below the shortest item
    }

    /// <summary>The panel's rect on screen (for tests).</summary>
    public Rect2 PanelRect() => _panel.GetGlobalRect();

    private Snapshot? _snap;
    private Control? _tip;
    private string _tipText = "";
    private double _rest;

    /// <summary>The pad cursor's Tile tip as it reads once at rest (shown or not yet), or "" (the testers' text, issue 93).</summary>
    public string CursorTip() => PadCursor is TilePos t ? TileTipText(_snap, t, Doors) : "";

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
        string level = StatusLine.Level(s); // the Level as the status line names it: "Dlvl 6", "Home 1"
        if (_title.Text != level)
        {
            _title.Text = level;
            if (Visible)
                Layout(); // a Compact title's width follows its words
        }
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
        var vp = _root.GetViewportRect().Size;
        var r = ViewTabs.ViewRect(vp, _legend);
        _panel.Position = r.Position;
        _panel.CustomMinimumSize = r.Size;
        _panel.Size = r.Size;
        // A short screen (a landscape phone) gives the map its height (agent-tester issue 97): the title goes up into the
        // tabs' row, at its left end, and the key closes up to one row.
        bool compact = _compact = HudTheme.Compact(vp);
        _key.AddThemeConstantOverride("h_separation", KeyGap);
        _inSight.Text = compact ? InSightShort : InSightWords;
        foreach (var words in _keyWords)
        {
            words.GetParent<HBoxContainer>().AddThemeConstantOverride("separation", compact ? WordGapCompact : WordGapWide);
            HudText.Apply(words, compact ? TextRole.SlotLabel : TextRole.Body);
        }
        PlaceTitle(compact, r);
        // Room for the map: the frame's padding, the title, the divider and the map key take the rest.
        float pad = 2 * HudTheme.DialogPad;
        float foot = KeyHeight(r.Size.X - pad);
        float title = compact ? 0 : _title.GetCombinedMinimumSize().Y + HudTheme.SectionGap;
        float chrome = title + foot + 2 * HudTheme.SectionGap + 1;
        _room = new Vector2(Mathf.Max(r.Size.X - pad, MinMapWidth), Mathf.Max(r.Size.Y - pad - chrome, MinMapHeight));
        View.SizeFlagsHorizontal = Control.SizeFlags.ShrinkCenter;
        View.SizeFlagsVertical = Control.SizeFlags.ExpandFill | Control.SizeFlags.ShrinkCenter;
        Refit();
    }

    /// <summary>The title heads the panel, or on a Compact screen sits in the tabs' row, level with the panel's inside.</summary>
    private void PlaceTitle(bool compact, Rect2 panel)
    {
        Node home = compact ? _root : _col;
        if (_title.GetParent() != home)
        {
            _title.Reparent(home, false);
            if (!compact)
                _col.MoveChild(_title, 0);
        }
        _title.ClipText = compact; // a long Level name ("Fort Ludios") ends in "…" short of the tabs
        if (!compact)
            return;
        float x = panel.Position.X + HudTheme.DialogPad;
        float words = HudButton.DisplayFont.GetStringSize(_title.Text, HorizontalAlignment.Left, -1, HudText.Size(TextRole.Title)).X;
        float width = Mathf.Max(0, Mathf.Min(Mathf.Ceil(words), TabsStart() - HudTheme.SpaceM - x));
        float h = _title.GetCombinedMinimumSize().Y;
        var row = ViewTabs.RowRect(_root.GetViewportRect().Size);
        _title.Position = new Vector2(x, row.GetCenter().Y - h / 2);
        _title.Size = new Vector2(width, h);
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
