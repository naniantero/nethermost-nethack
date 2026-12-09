using Godot;
using NetHack3D.Core;

namespace NetHack3D;

/// <summary>
/// The full-screen map (Ctrl-M or the pad's Back button, like BG3's M): the minimap's drawing,
/// large, over a dimmed view, with a legend. A click travels there (or picks it in getpos).
/// </summary>
public partial class MapScreen : CanvasLayer
{
    private readonly Control _root;
    private readonly Label _title;
    private readonly PanelContainer _panel;

    public MinimapView View { get; }

    /// <summary>The pad's cursor on the map, or null until the pad points.</summary>
    public TilePos? PadCursor { get; private set; }

    public MapScreen()
    {
        Layer = 6;
        Visible = false;
        _root = new Control { MouseFilter = Control.MouseFilterEnum.Stop };
        _root.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
        AddChild(_root);
        var dim = new ColorRect { Color = new Color(0, 0, 0, 0.72f), MouseFilter = Control.MouseFilterEnum.Ignore };
        dim.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
        _root.AddChild(dim);

        _panel = new PanelContainer { MouseFilter = Control.MouseFilterEnum.Ignore };
        HudTheme.ApplyPanelShader(_panel, HudTheme.ObsidianDeep, borderPx: 2.5f, cornerRadius: 4.0f, cornerAccent: 1.0f, margin: HudTheme.DialogPad);
        _root.AddChild(_panel);
        var col = new VBoxContainer { MouseFilter = Control.MouseFilterEnum.Ignore };
        col.AddThemeConstantOverride("separation", HudTheme.SectionGap);
        _panel.AddChild(col);
        _title = Vitals.TextLabel(HudTheme.TextTitle, HudTheme.GoldAccent);
        col.AddChild(_title);
        View = new MinimapView();
        col.AddChild(View);
        col.AddChild(new ColorRect
        {
            Color = new Color(HudTheme.BronzeMid, 0.45f),
            CustomMinimumSize = new Vector2(0, 1),
            MouseFilter = Control.MouseFilterEnum.Ignore,
        });
        var legend = Vitals.TextLabel(HudTheme.TextBody, HudTheme.ParchmentText);
        legend.Text = "●  You     > <  Stairs     _  Altar     {  Fountain     ●  Monster"
            + "          Click or A: travel there  ·  Ctrl-M / Esc / B closes";
        col.AddChild(legend);
    }

    public bool IsOpen() => Visible;

    private const float TipGap = 12;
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
            _rest = PadFocus.TipDelay;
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
        if (_tip != null && PadCursor is TilePos t && PadFocus.TileTipText(s, t) != _tipText)
        {
            HideTip(); // the tile changed under a resting cursor: show it anew
            _rest = 0;
        }
    }

    /// <summary>Like the minimap's pad focus: a cursor at rest for TipDelay shows its tile's tip.</summary>
    public override void _Process(double delta)
    {
        if (!Visible || PadCursor is not TilePos t || _tip != null)
            return;
        _rest -= delta;
        if (_rest > 0)
            return;
        _rest = double.MaxValue; // once per rest
        string text = PadFocus.TileTipText(_snap, t);
        if (text == "" || PadFocus.TextPanel(text) is not Control tip)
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
        float half = View.Size.Y / MapConstants.Rows / 2 + 4; // past the glow
        var size = _tip.GetCombinedMinimumSize();
        var view = _root.GetViewportRect().Size;
        float y = c.Y > view.Y / 2 ? c.Y - half - size.Y - TipGap : c.Y + half + TipGap;
        _tip.Size = size;
        _tip.Position = new Vector2(
            Mathf.Clamp(c.X - size.X / 2, 0, Mathf.Max(0, view.X - size.X)),
            Mathf.Clamp(y, 0, Mathf.Max(0, view.Y - size.Y)));
    }

    public override void _Notification(int what)
    {
        if (what == NotificationWMSizeChanged && Visible)
            Layout();
    }

    private void Layout()
    {
        var vp = _root.GetViewportRect().Size;
        float w = Mathf.Min(vp.X - 80, 1440);
        float h = w * MapConstants.Rows / MapConstants.Cols;
        if (h > vp.Y - 260)
        {
            h = Mathf.Max(vp.Y - 260, 60);
            w = h * MapConstants.Cols / MapConstants.Rows;
        }
        View.CustomMinimumSize = new Vector2(w, h);
        _panel.ResetSize();
        _panel.Position = ((vp - _panel.GetCombinedMinimumSize()) / 2).Floor() - new Vector2(0, 40);
    }
}
