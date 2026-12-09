using System;
using Godot;

namespace NetHack3D;

/// <summary>
/// The Settings menu: a panel in the middle of a dimmed screen. Rows: Newcomer hints On/Off and
/// Show seen hints again; then Resume. While open it has the keys and the pad: up/down move between
/// rows (gold frame), Enter/A presses, Esc/B/Start close.
/// </summary>
public partial class SettingsView : CanvasLayer
{
    private const float Width = 420;

    private readonly ColorRect _dim = new() { Color = new Color(0, 0, 0, 0.45f), MouseFilter = Control.MouseFilterEnum.Stop };
    private readonly PanelContainer _panel = new() { MouseFilter = Control.MouseFilterEnum.Stop };
    private readonly Button _hints = new() { CustomMinimumSize = new Vector2(96, 34) };
    private readonly Button _forget = new() { Text = "Reset", CustomMinimumSize = new Vector2(96, 34) };
    private readonly Button _resume = new() { Text = "Resume  (Esc · Ⓑ)" };
    private readonly Label _seen = Vitals.TextLabel(HudTheme.TextSmall, HudTheme.MutedSepia);
    private readonly Button[] _rows;
    private int _row;

    /// <summary>"Newcomer hints" pressed: Main flips them and calls ShowHints.</summary>
    public event Action? ToggleHints;
    /// <summary>"Show seen hints again" pressed.</summary>
    public event Action? ForgetHints;
    public event Action? Closed;

    public SettingsView()
    {
        Layer = 2; // over the hints and the HUD
        _dim.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
        AddChild(_dim);
        HudTheme.ApplyPanelShader(_panel, HudTheme.ObsidianDeep, borderPx: 2.0f, cornerRadius: 3.0f, cornerAccent: 0.7f, margin: HudTheme.DialogPad);
        _panel.CustomMinimumSize = new Vector2(Width, 0);
        var v = new VBoxContainer();
        v.AddThemeConstantOverride("separation", HudTheme.SectionGap);
        var title = Vitals.TextLabel(HudTheme.TextTitle, HudTheme.GoldAccent);
        title.Text = "Settings";
        v.AddChild(title);
        v.AddChild(Row("Newcomer hints", _hints));
        v.AddChild(Row("Show seen hints again", _forget));
        v.AddChild(_seen);
        v.AddChild(new HSeparator());
        InventoryColumn.StyleButton(_resume, HudTheme.TextLarge);
        _resume.FocusMode = Control.FocusModeEnum.None;
        v.AddChild(_resume);
        _panel.AddChild(v);
        AddChild(_panel);
        _rows = new[] { _hints, _forget, _resume };
        _hints.Pressed += () => ToggleHints?.Invoke();
        _forget.Pressed += () => ForgetHints?.Invoke();
        _resume.Pressed += Close;
        Visible = false;
    }

    public bool IsOpen() => Visible;

    public void Open()
    {
        if (Visible)
            return;
        _row = 0;
        Visible = true;
        Frame();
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
        _hints.Text = on ? "On" : "Off";
        _seen.Text = $"{seen} of {total} hints seen";
    }

    public string HintsText() => _hints.Text;
    public void PressHints() => _hints.EmitSignal(BaseButton.SignalName.Pressed);
    public void PressForget() => _forget.EmitSignal(BaseButton.SignalName.Pressed);

    /// <summary>A key while open; always taken.</summary>
    public void HandleKey(InputEventKey k)
    {
        switch (k.Keycode)
        {
            case Key.Escape: Close(); break;
            case Key.Up: Move(-1); break;
            case Key.Down: Move(1); break;
            case Key.Enter or Key.KpEnter or Key.Space: Press(); break;
        }
    }

    /// <summary>A pad button while open; always taken.</summary>
    public void PadButton(JoyButton b)
    {
        switch (b)
        {
            case JoyButton.B or JoyButton.Start: Close(); break;
            case JoyButton.DpadUp: Move(-1); break;
            case JoyButton.DpadDown: Move(1); break;
            case JoyButton.A: Press(); break;
        }
    }

    private void Press() => _rows[_row].EmitSignal(BaseButton.SignalName.Pressed);

    private void Move(int d)
    {
        _row = Mathf.PosMod(_row + d, _rows.Length);
        Frame();
    }

    /// <summary>The gold frame on the row the keys/pad are on.</summary>
    private void Frame()
    {
        for (int i = 0; i < _rows.Length; i++)
        {
            if (i == _row)
            {
                var fb = Vitals.FrameBox(new Color(0.18f, 0.14f, 0.09f, 0.95f), 2);
                fb.BorderColor = HudTheme.GoldAccent;
                _rows[i].AddThemeStyleboxOverride("normal", fb);
            }
            else
                _rows[i].RemoveThemeStyleboxOverride("normal");
        }
    }

    private void Place()
    {
        var view = _panel.GetViewport().GetVisibleRect().Size;
        var size = _panel.GetCombinedMinimumSize();
        _panel.Size = size;
        _panel.Position = (view - size) / 2;
    }

    private static Control Row(string label, Button b)
    {
        var h = new HBoxContainer();
        h.AddThemeConstantOverride("separation", HudTheme.SpaceXl);
        var l = Vitals.TextLabel(HudTheme.TextLarge, HudTheme.ParchmentText);
        l.Text = label;
        l.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
        h.AddChild(l);
        InventoryColumn.StyleButton(b, HudTheme.TextLarge);
        b.FocusMode = Control.FocusModeEnum.None;
        h.AddChild(b);
        return h;
    }
}
