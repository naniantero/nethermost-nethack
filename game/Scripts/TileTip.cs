using Godot;

namespace NetHack3D;

/// <summary>
/// The name of the Tile under a resting mouse, in a small panel by the
/// pointer. It shows DELAY seconds after the pointer settles on a Tile; a
/// different Tile or a different name hides it and starts the wait again.
/// </summary>
[GlobalClass]
public partial class TileTip : CanvasLayer
{
    public const float DELAY = 0.3f;
    public static readonly Vector2 OFFSET = new(16, 16); // right of and below the pointer

    private static readonly Color PanelFill = new(0.04f, 0.04f, 0.06f, 0.82f);
    private static readonly Color TextColor = new(0.92f, 0.92f, 0.88f);

    public PanelContainer _panel { get; private set; } = null!;
    private Label _label = null!;
    private Vector2 _at = Vector2.Zero;
    private Variant _tile;
    private string _text = "";
    private float _wait;

    public override void _Ready()
    {
        Layer = 1; // over the MessageLog (added before it), under the MenuOverlay
        _panel = new PanelContainer { MouseFilter = Control.MouseFilterEnum.Ignore };
        var style = new StyleBoxFlat { BgColor = PanelFill };
        style.SetCornerRadiusAll(4);
        style.SetContentMarginAll(6);
        _panel.AddThemeStyleboxOverride("panel", style);
        _label = new Label { MouseFilter = Control.MouseFilterEnum.Ignore };
        _label.AddThemeColorOverride("font_color", TextColor);
        _panel.AddChild(_label);
        AddChild(_panel);
        _panel.Hide();
        SetProcess(false);
    }

    /// <summary>
    /// The pointer rests at `at` over `tile` (null: over nothing) whose name is
    /// `text` (""; nothing to say). The same tile and text keep the running wait.
    /// </summary>
    public void Hover(Vector2 at, Variant tile, string text)
    {
        _at = at;
        if (tile.VariantType == Variant.Type.Nil || string.IsNullOrEmpty(text))
        {
            HideTip();
            return;
        }
        if (SameTile(tile, _tile) && text == _text)
        {
            if (_panel.Visible)
                Place();
            return;
        }
        HideTip();
        _tile = tile;
        _text = text;
        _wait = DELAY;
        SetProcess(true);
    }

    public void hover(Vector2 at, Variant tile, string text) => Hover(at, tile, text);

    public void HideTip()
    {
        _tile = default;
        _text = "";
        _panel.Hide();
        SetProcess(false);
    }

    public void hide_tip() => HideTip();

    /// <summary>
    /// The text on show now, or "".
    /// </summary>
    public string Shown() => _panel.Visible ? _label.Text : "";
    public string shown() => Shown();

    public override void _Process(double delta)
    {
        _wait -= (float)delta;
        if (_wait <= 0.0f)
        {
            SetProcess(false);
            _label.Text = _text;
            _panel.ResetSize();
            _panel.Show();
            Place();
        }
    }

    private void Place()
    {
        Vector2 size = _panel.GetCombinedMinimumSize();
        Vector2 view = _panel.GetViewport().GetVisibleRect().Size;
        _panel.Size = size;
        _panel.Position = new Vector2(
            Mathf.Clamp(_at.X + OFFSET.X, 0.0f, Mathf.Max(0.0f, view.X - size.X)),
            Mathf.Clamp(_at.Y + OFFSET.Y, 0.0f, Mathf.Max(0.0f, view.Y - size.Y)));
    }

    private static bool SameTile(Variant a, Variant b)
    {
        if (a.VariantType != b.VariantType)
            return false;
        if (a.VariantType == Variant.Type.Vector2I)
            return a.AsVector2I() == b.AsVector2I();
        return a.Equals(b);
    }
}
