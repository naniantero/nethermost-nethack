using Godot;
using NetHack3D.Bridge;
using NetHack3D.Core;

namespace NetHack3D;

/// <summary>
/// The full-screen map (Ctrl-M, or the Hub's ↓ view): the minimap's drawing, large, over the blurred
/// world under the views' tabs, with a legend. A click travels there (or picks it in getpos).
/// </summary>
public partial class MapScreen : CanvasLayer
{
    private readonly Control _root;
    private readonly Label _title;
    private readonly PanelContainer _panel;
    private readonly RichTextLabel _legend; // the keys, right of the legend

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
        foot.AddThemeConstantOverride("separation", HudTheme.SpaceXl);
        col.AddChild(foot);
        foot.AddChild(HudText.Make(TextRole.Body, "●  You     > <  Stairs     _  Altar     {  Fountain     ●  Monster"));
        _legend = HudText.KeyHint();
        _legend.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
        _legend.HorizontalAlignment = HorizontalAlignment.Right;
        foot.AddChild(_legend);
        ShowLegend();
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
        ? HudText.JoinHints("{Ⓐ}: travel there", ViewTabs.HintTail(true))
        : HudText.JoinHints("{Click} or {Arrows} and {Enter}: travel there", ViewTabs.HintTail(false, "Ctrl-M")));

    public bool IsOpen() => Visible;

    /// <summary>The panel's rect on screen (for tests).</summary>
    public Rect2 PanelRect() => _panel.GetGlobalRect();

    private Snapshot? _snap;
    private Control? _tip;
    private string _tipText = "";
    private double _rest;

    /// <summary>The text of the pad cursor's tile tip on show, or "".</summary>
    public string ShownTip() => _tip != null ? _tipText : "";

    /// <summary>Opens the map; the pad opens it with its cursor at `padAt`.</summary>
    public void Open(Snapshot s, TilePos? padAt = null)
    {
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

    /// <summary>The D-pad or stick: the first press puts the cursor on `start`, later ones move it.</summary>
    public void Step(int dx, int dy, TilePos start)
    {
        var at = PadCursor ?? start;
        if (PadCursor != null)
            at = new TilePos(
                Mathf.Clamp(at.X + dx, 0, MapConstants.Cols - 1),
                Mathf.Clamp(at.Y + dy, 0, MapConstants.Rows - 1));
        Point(at);
    }

    /// <summary>The pad's A: a click on the cursor's tile (Main closes the map and travels).</summary>
    public bool Travel()
    {
        if (PadCursor is not TilePos t)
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
        _title.Text = "Dlvl " + s.Depth;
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

    /// <summary>Doors the Hero found locked: their tips say so.</summary>
    public LockedDoors? Doors { get; set; }

    /// <summary>A map tile's name and hint line, as the map's Tile Tip says them ("" on a plain tile).</summary>
    public static string TileTipText(Snapshot? s, TilePos tp, LockedDoors? doors = null)
    {
        if (s == null || TileCommands.IsPlain(s, tp, NetHackBridgeClient.GlyphName))
            return "";
        string text = TileCommands.Describe(s, tp, NetHackBridgeClient.GlyphName, doors);
        var hint = TileCommands.Hint(s, tp, doors);
        if (hint.Count > 0)
            text += "\n" + string.Join(" · ", hint);
        return text;
    }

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
        float half = View.Size.Y / MapConstants.Rows / 2 + TipPastGlow;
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
        float chrome = _title.GetCombinedMinimumSize().Y + _legend.GetCombinedMinimumSize().Y + 3 * HudTheme.SectionGap + 1;
        float w = Mathf.Max(r.Size.X - pad, MinMapWidth);
        float h = w * MapConstants.Rows / MapConstants.Cols;
        float room = Mathf.Max(r.Size.Y - pad - chrome, MinMapHeight);
        if (h > room)
        {
            h = room;
            w = h * MapConstants.Cols / MapConstants.Rows;
        }
        View.CustomMinimumSize = new Vector2(w, h);
        View.SizeFlagsHorizontal = Control.SizeFlags.ShrinkCenter;
        View.SizeFlagsVertical = Control.SizeFlags.ExpandFill | Control.SizeFlags.ShrinkCenter;
    }
}
