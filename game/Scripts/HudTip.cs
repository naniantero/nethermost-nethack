using Godot;

namespace NetHack3D;

/// <summary>
/// The one look of a hover tip: a popover frame, the first line a gold `Subtitle`, the rest `Body`.
/// Godot's own tooltip (grey box, sans font) never shows: every control with a `TooltipText` is one
/// of the Tip* classes below (or overrides `_MakeCustomTooltip` with `HudTip.Panel`).
/// </summary>
public static class HudTip
{
    public static Control Panel(string text)
    {
        var p = new PanelContainer { MouseFilter = Control.MouseFilterEnum.Ignore };
        HudTheme.ApplyPopoverFrame(p);
        var v = new VBoxContainer { MouseFilter = Control.MouseFilterEnum.Ignore };
        v.AddThemeConstantOverride("separation", HudTheme.RowGap);
        p.AddChild(v);
        string[] lines = text.Split('\n');
        for (int i = 0; i < lines.Length; i++)
        {
            var l = HudText.Make(i == 0 ? TextRole.Subtitle : TextRole.Body);
            l.Text = lines[i];
            v.AddChild(l);
        }
        return p;
    }

    /// <summary>
    /// Puts `tip` (in a full-screen canvas) `TipGap` from `thing`, toward the middle of the screen: above or
    /// below, centred. Kept on screen, out of a phone's camera cutout and home indicator (a pad's tip on the Map view).
    /// </summary>
    public static void Place(Control tip, Rect2 thing, Vector2 view)
    {
        var size = tip.GetCombinedMinimumSize();
        float x = thing.GetCenter().X - size.X / 2;
        float y = thing.GetCenter().Y > view.Y / 2 ? thing.Position.Y - size.Y - HudTheme.TipGap : thing.End.Y + HudTheme.TipGap;
        var at = new Vector2(x, y);
        tip.Size = size;
        tip.Position = KeepOutOfInsets(at, size, view);
    }

    /// <summary>`at` moved as little as it takes for `size` to fit in `room` (the top left wins).</summary>
    public static Vector2 KeepOnScreen(Vector2 at, Vector2 size, Rect2 room) => new(
        Mathf.Clamp(at.X, room.Position.X, Mathf.Max(room.Position.X, room.End.X - size.X)),
        Mathf.Clamp(at.Y, room.Position.Y, Mathf.Max(room.Position.Y, room.End.Y - size.Y)));

    /// <summary>`at` kept in the window minus its insets (<see cref="WindowFit.Insets"/>; the whole window on a desktop), for `size` in a window of `view`.</summary>
    public static Vector2 KeepOutOfInsets(Vector2 at, Vector2 size, Vector2 view) => KeepOnScreen(at, size, HudTheme.ScreenRect(view).Grow(HudTheme.Edge));

    /// <summary>`at` kept in the window's safe area, `Edge` in (<see cref="HudTheme.ScreenRect"/>), for `size` in a window of `view`.</summary>
    public static Vector2 KeepInSafeArea(Vector2 at, Vector2 size, Vector2 view) => KeepOnScreen(at, size, HudTheme.ScreenRect(view));
}

/// <summary>
/// The mouse's hover tip. Godot's own tooltip places itself by the pointer and covers the thing it
/// describes (and the HP numbers); this one rests `Delay`, then sits over or under the
/// hovered control like a pad tip (`HudTip.Place`). Godot's tooltips are off in project.godot
/// (a delay no one waits out), so a control's `TooltipText` and `_MakeCustomTooltip` are only read here.
/// </summary>
public partial class HoverTip : CanvasLayer
{
    public const double Delay = 0.5;

    private readonly Control _canvas = new();
    private Control? _over;
    private string _text = "";
    private Control? _tip;
    private double _rest;

    public HoverTip()
    {
        Layer = HudLayers.Tip;
        _canvas.SetAnchorsPreset(Control.LayoutPreset.FullRect);
        _canvas.MouseFilter = Control.MouseFilterEnum.Ignore;
        AddChild(_canvas);
    }

    /// <summary>The text of the tip on show, or "".</summary>
    public string Shown() => _tip != null ? _text : "";
    public Rect2 ShownRect() => _tip != null ? new Rect2(_tip.Position, _tip.Size) : new Rect2();

    /// <summary>True while a popover is open that a tip would land on (the Here panel's Other… list, Favourites).</summary>
    public System.Func<bool> Blocked { get; set; } = () => false;

    // Armed by a real mouse motion, like Godot's tooltip: a click, a key, a pad button or a touch
    // disarms it, so a tip never comes back over the list that click opened, nor after a tap.
    private bool _armed;

    public override void _Input(InputEvent e)
    {
        if (e is InputEventMouseMotion m)
        {
            if (m.Device != InputEvent.DeviceIdEmulation && m.ButtonMask == 0)
                _armed = true;
            return;
        }
        if (e is InputEventMouseButton or InputEventKey or InputEventScreenTouch or InputEventJoypadButton
            || (e is InputEventJoypadMotion j && Mathf.Abs(j.AxisValue) >= PadInput.TriggerHeldAt))
        {
            _armed = false;
            Close();
        }
    }

    public override void _Process(double delta)
    {
        var (over, text) = Hovered();
        if (!_armed || Blocked())
            (over, text) = (null, "");
        if (over != _over || text != _text || Input.GetMouseButtonMask() != 0)
        {
            Close();
            _over = over;
            _text = text;
            _rest = Delay;
            return;
        }
        if (_over == null || _text == "")
            return;
        if (_tip == null)
        {
            _rest -= delta;
            if (_rest <= 0)
                Open();
        }
        else
            PlaceTip();
    }

    /// <summary>The hovered control that has a tip (walking up through controls that pass the mouse on).</summary>
    private (Control?, string) Hovered()
    {
        var c = GetViewport().GuiGetHoveredControl();
        while (c != null)
        {
            string t = c.GetTooltip(c.GetLocalMousePosition());
            if (t != "")
                return (c, t);
            if (c.MouseFilter != Control.MouseFilterEnum.Pass)
                break;
            c = c.GetParent() as Control;
        }
        return (null, "");
    }

    private void Open()
    {
        _rest = double.MaxValue;
        if (_over!._MakeCustomTooltip(_text) is not Control tip)
            tip = HudTip.Panel(_text);
        tip.MouseFilter = Control.MouseFilterEnum.Ignore;
        _tip = tip;
        _canvas.AddChild(tip);
        PlaceTip();
    }

    public void Close()
    {
        _tip?.QueueFree();
        _tip = null;
    }

    private void PlaceTip()
    {
        if (_tip == null || _over == null || !IsInstanceValid(_over) || !_over.IsVisibleInTree())
        {
            Close();
            return;
        }
        HudTip.Place(_tip, _over.GetGlobalRect(), _canvas.GetViewportRect().Size);
    }
}

/// <summary>A Button whose tooltip is a HUD tip.</summary>
public partial class TipButton : Button
{
    public override GodotObject _MakeCustomTooltip(string forText) => HudTip.Panel(forText);
}

/// <summary>A Panel whose tooltip is a HUD tip.</summary>
public partial class TipPanel : Panel
{
    public override GodotObject _MakeCustomTooltip(string forText) => HudTip.Panel(forText);
}

/// <summary>A PanelContainer whose tooltip is a HUD tip.</summary>
public partial class TipPanelContainer : PanelContainer
{
    public override GodotObject _MakeCustomTooltip(string forText) => HudTip.Panel(forText);
}

/// <summary>A MarginContainer whose tooltip is a HUD tip.</summary>
public partial class TipMargin : MarginContainer
{
    public override GodotObject _MakeCustomTooltip(string forText) => HudTip.Panel(forText);
}
