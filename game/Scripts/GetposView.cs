using System;
using Godot;
using NetHack3D.Core;

namespace NetHack3D;

/// <summary>
/// The cursor while the Core waits in getpos: a bronze frame on the tile in the 3D view and an
/// info line at the bottom centre with what is there, a confirm button and Cancel. Main moves
/// the cursor (mouse, stick, the full map) and sends the click or ESC the buttons ask for.
/// </summary>
public partial class GetposView : CanvasLayer
{
    private readonly TileFrame _frame;
    private readonly PanelContainer _box;
    private readonly Label _info;

    public GetposCursor? Cursor { get; private set; }
    public Button ConfirmButton { get; }
    public Button CancelButton { get; }

    /// <summary>What the info line says about a tile.</summary>
    public Func<TilePos, string> Describe { get; set; } = _ => "";

    /// <summary>The info line's box on screen, for tests.</summary>
    public Rect2 BoxRect() => _box.GetGlobalRect();

    /// <summary>The top of what shows at the bottom centre (the vitals over the Here panel): the box sits PanelGap above it.</summary>
    public Func<float> BottomTop { get; set; } = () => 0;

    /// <summary>The cursor moved (Main mirrors it on the minimap).</summary>
    public event Action<TilePos?>? Moved;
    public event Action<TilePos>? Confirmed;
    public event Action? Cancelled;

    public GetposView()
    {
        Layer = 7; // over the full-screen map: they work together
        Visible = false;
        _frame = new TileFrame();
        AddChild(_frame);

        _box = new PanelContainer();
        HudTheme.ApplyDockedFrame(_box);
        AddChild(_box);
        var row = new HBoxContainer();
        row.AddThemeConstantOverride("separation", HudTheme.SpaceXl);
        _box.AddChild(row);
        _info = HudText.Make(TextRole.Body);
        _info.VerticalAlignment = VerticalAlignment.Center;
        row.AddChild(_info);
        ConfirmButton = new Button { FocusMode = Control.FocusModeEnum.None };
        HudButton.Style(ConfirmButton, ButtonKind.Primary, HudTheme.TextBody);
        CancelButton = new Button { Text = "✖ Cancel", FocusMode = Control.FocusModeEnum.None };
        HudButton.Style(CancelButton, ButtonKind.Secondary, HudTheme.TextBody);
        row.AddChild(ConfirmButton); // the Primary first, then the Secondary
        row.AddChild(CancelButton);
        ConfirmButton.Pressed += Confirm;
        CancelButton.Pressed += () => Cancelled?.Invoke();
    }

    public bool IsOpen() => Visible;

    public override void _EnterTree() => HudButton.PadKeysChanged += Keys;

    public override void _ExitTree() => HudButton.PadKeysChanged -= Keys;

    /// <summary>Confirm is . (Ⓐ on a pad), Cancel Esc (Ⓑ).</summary>
    private void Keys()
    {
        if (ConfirmButton == null || CancelButton == null)
            return;
        bool pad = HudButton.PadKeys();
        HudButton.SetKey(ConfirmButton, pad ? "Ⓐ" : ".");
        HudButton.SetKey(CancelButton, pad ? "Ⓑ" : "Esc");
    }

    /// <summary>The frame on the 3D tile; hidden while the full-screen map shows the cursor.</summary>
    public bool FrameShown
    {
        get => _frame.Visible;
        set => _frame.Visible = value;
    }

    public string InfoText() => _info.Text;

    /// <summary>Open on the Core's cursor; the confirm button says what picking does.</summary>
    public void Open(Camera3D cam, TilePos at, string confirmLabel)
    {
        Cursor = new GetposCursor(at);
        _frame.Cam = cam;
        ConfirmButton.Text = "✔ " + confirmLabel;
        Keys();
        Visible = true;
        Changed();
    }

    /// <summary>A new Snapshot in getpos: follow the Core's cursor if it moved.</summary>
    public void Sync(TilePos published)
    {
        Cursor?.Sync(published);
        Changed();
    }

    public void Close()
    {
        Visible = false;
        Cursor = null;
        Moved?.Invoke(null);
    }

    public void Point(TilePos t)
    {
        if (Cursor == null || Cursor.At == t)
            return;
        Cursor.Point(t);
        Changed();
    }

    public void Step(int dx, int dy)
    {
        Cursor?.Step(dx, dy);
        Changed();
    }

    public void Confirm()
    {
        if (Cursor != null)
            Confirmed?.Invoke(Cursor.At);
    }

    private void Changed()
    {
        if (Cursor == null)
            return;
        string text = Describe(Cursor.At);
        _info.Text = text.Length == 0 ? "Unexplored" : char.ToUpperInvariant(text[0]) + text[1..];
        _frame.At = Cursor.At;
        _frame.QueueRedraw();
        _box.ResetSize();
        var vp = _frame.GetViewportRect().Size;
        var size = _box.GetCombinedMinimumSize();
        _box.Position = new Vector2((vp.X - size.X) / 2, BottomTop() - HudTheme.PanelGap - size.Y);
        Moved?.Invoke(Cursor.At);
    }

    /// <summary>The bronze frame on the cursor's tile, drawn over the 3D view.</summary>
    private partial class TileFrame : Control
    {
        public Camera3D? Cam;
        public TilePos At;

        public TileFrame()
        {
            MouseFilter = MouseFilterEnum.Ignore;
            SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        }

        public override void _Process(double delta)
        {
            if (Visible)
                QueueRedraw(); // the camera follows the Hero
        }

        public override void _Draw()
        {
            if (Cam == null)
                return;
            Vector2 P(float dx, float dz) => Cam.UnprojectPosition(new Vector3(At.X + dx, 0.02f, At.Y + dz));
            var pts = new[] { P(-0.5f, -0.5f), P(0.5f, -0.5f), P(0.5f, 0.5f), P(-0.5f, 0.5f) };
            DrawColoredPolygon(pts, new Color(1f, 0.82f, 0.4f, 0.18f));
            DrawPolyline(new[] { pts[0], pts[1], pts[2], pts[3], pts[0] }, MinimapView.CursorColor, 3);
        }
    }
}
