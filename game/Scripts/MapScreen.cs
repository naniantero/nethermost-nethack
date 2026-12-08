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
        _panel.AddThemeStyleboxOverride("panel", Vitals.FrameBox(new Color(0.06f, 0.05f, 0.04f, 0.9f)));
        _root.AddChild(_panel);
        var col = new VBoxContainer { MouseFilter = Control.MouseFilterEnum.Ignore };
        col.AddThemeConstantOverride("separation", 10);
        _panel.AddChild(col);
        _title = Vitals.TextLabel(17, Vitals.FRAME);
        col.AddChild(_title);
        View = new MinimapView();
        col.AddChild(View);
        var legend = Vitals.TextLabel(15, Vitals.TEXT);
        legend.Text = "●  You     > <  Stairs     _  Altar     {  Fountain     ●  Monster"
            + "          Click a spot to travel there  ·  Ctrl-M / Esc closes";
        col.AddChild(legend);
    }

    public bool IsOpen() => Visible;

    public void Open(Snapshot s)
    {
        Apply(s);
        Visible = true;
        Layout();
    }

    public void Close() => Visible = false;

    public void Apply(Snapshot s)
    {
        View.Apply(MinimapModel.Build(s));
        _title.Text = "Dlvl " + s.Depth;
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
