using System;
using Godot;

namespace NetHack3D;

/// <summary>
/// Settings, a choice in the Main menu: a panel over the blurred world. Rows: Newcomer hints On/Off and
/// Show seen hints again; then Back (to the Main menu). While open it has the keys and the pad: Tab, the
/// arrows and the D-pad walk the buttons (the keys' cursor, starting on Newcomer hints), Enter/Space/A press,
/// Esc/B/Start go back.
/// </summary>
public partial class SettingsView : CanvasLayer
{
    private const float Width = 420;

    private readonly ColorRect _backdrop = HudTheme.Blur();
    private readonly PanelContainer _panel = new() { MouseFilter = Control.MouseFilterEnum.Stop };
    private readonly Button _hints = new() { CustomMinimumSize = new Vector2(96, 0) };
    private readonly Button _forget = new() { Text = "Reset", CustomMinimumSize = new Vector2(96, 0) };
    private readonly Button _back = new() { Text = "Back", SizeFlagsHorizontal = Control.SizeFlags.ExpandFill };
    private readonly Label _seen = HudText.Make(TextRole.Hint);
    private readonly KeyCursor _cursor;

    /// <summary>"Newcomer hints" pressed: Main flips them and calls ShowHints.</summary>
    public event Action? ToggleHints;
    /// <summary>"Show seen hints again" pressed.</summary>
    public event Action? ForgetHints;
    /// <summary>Back: Main opens the Main menu again.</summary>
    public event Action? Closed;

    public SettingsView()
    {
        Layer = 6; // where the Main menu was, with the Hub and its views
        _backdrop.MouseFilter = Control.MouseFilterEnum.Stop; // the world behind takes no clicks
        _backdrop.GuiInput += e =>
        {
            if (e is InputEventMouseButton { Pressed: true, ButtonIndex: MouseButton.Left })
                Close(); // a click beside the panel goes back, as beside the Main menu
        };
        AddChild(_backdrop);
        HudTheme.ApplyDialogFrame(_panel);
        _panel.CustomMinimumSize = new Vector2(Width, 0);
        var v = new VBoxContainer();
        v.AddThemeConstantOverride("separation", HudTheme.SectionGap);
        var title = HudText.Make(TextRole.Title);
        title.Text = "Settings";
        v.AddChild(title);
        v.AddChild(Row("Newcomer hints", _hints, ButtonKind.Toggle));
        v.AddChild(Row("Show seen hints again", _forget, ButtonKind.Secondary));
        v.AddChild(_seen);
        v.AddChild(HudTheme.Divider());
        HudButton.Style(_back, ButtonKind.Secondary); // Back is Secondary everywhere (Favourites, Here panel)
        _back.FocusMode = Control.FocusModeEnum.None;
        v.AddChild(_back);
        _panel.AddChild(v);
        AddChild(_panel);
        _cursor = new KeyCursor(0, _hints, _forget, _back); // the cursor starts on what Settings is for
        _hints.Pressed += () => ToggleHints?.Invoke();
        _forget.Pressed += () => ForgetHints?.Invoke();
        _back.Pressed += Close;
        Visible = false;
    }

    public bool IsOpen() => Visible;

    public override void _EnterTree()
    {
        HudButton.PadKeysChanged += Keys;
        _cursor.Attach();
        Keys();
    }

    public override void _ExitTree()
    {
        HudButton.PadKeysChanged -= Keys;
        _cursor.Detach();
    }

    private void Keys() => HudButton.SetKey(_back, HudButton.PadKeys() ? "Ⓑ" : "Esc");

    public void Open()
    {
        if (Visible)
            return;
        Visible = true;
        _cursor.Open();
        CallDeferred(MethodName.Place);
    }

    public void Close()
    {
        if (!Visible)
            return;
        Visible = false;
        Closed?.Invoke();
    }

    /// <summary>Shows the hints' state: On/Off and how many were seen.</summary>
    public void ShowHints(bool on, int seen, int total)
    {
        HudButton.SetToggle(_hints, on, on ? "On" : "Off");
        if (Visible)
            _cursor.Frame();
        _seen.Text = $"{seen} of {total} hints seen";
    }

    public string HintsText() => _hints.Text;
    public void PressHints() => _hints.EmitSignal(BaseButton.SignalName.Pressed);
    public void PressForget() => _forget.EmitSignal(BaseButton.SignalName.Pressed);

    /// <summary>The words on the button under the keys' cursor.</summary>
    public string CursorText() => _cursor.At?.Text ?? "";

    /// <summary>A key while open; always taken.</summary>
    public void HandleKey(InputEventKey k)
    {
        if (k.Keycode == Key.Escape)
            Close();
        else
            _cursor.Key(k);
    }

    /// <summary>A pad button while open; always taken.</summary>
    public void PadButton(JoyButton b)
    {
        switch (b)
        {
            case JoyButton.B or JoyButton.Start: Close(); break;
            case JoyButton.DpadUp or JoyButton.DpadLeft: _cursor.Step(-1); break;
            case JoyButton.DpadDown or JoyButton.DpadRight: _cursor.Step(1); break;
            case JoyButton.A: _cursor.Press(); break;
        }
    }

    private void Place()
    {
        var view = _panel.GetViewport().GetVisibleRect().Size;
        var size = _panel.GetCombinedMinimumSize();
        _panel.Size = size;
        _panel.Position = (view - size) / 2;
    }

    private static Control Row(string label, Button b, ButtonKind kind)
    {
        var h = new HBoxContainer();
        h.AddThemeConstantOverride("separation", HudTheme.SpaceXl);
        var l = HudText.Make(TextRole.Row);
        l.Text = label;
        l.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
        h.AddChild(l);
        HudButton.Style(b, kind);
        b.FocusMode = Control.FocusModeEnum.None;
        h.AddChild(b);
        return h;
    }
}
