using System;
using Godot;
using NetHack3D.Core;

namespace NetHack3D;

/// <summary>
/// The Newcomer hint on screen (look 1a): a callout beside the Tile the hint is about, its
/// arrow on that Tile, or a banner at the top centre when it is about nothing on the map. It names
/// the pad's buttons or the keys, after the device last used. "Got it" closes it; "No more hints"
/// turns the hints off and opens the Off note, a small modal saying Settings turns them back on.
/// </summary>
public partial class HintView : CanvasLayer
{
    private const float Width = 440;
    private const float BannerWidth = 560;
    private const float NoteWidth = 380;
    private const float BannerTop = 70;
    private const float Gap = 60;

    private readonly PanelContainer _panel = new() { MouseFilter = Control.MouseFilterEnum.Stop };
    private readonly Label _title = Vitals.TextLabel(HudTheme.TextLarge, HudTheme.GoldAccent);
    private readonly Label _body = Vitals.TextLabel(HudTheme.TextBody, HudTheme.ParchmentText);
    private readonly ColorRect _dim = new() { Color = new Color(0, 0, 0, 0.45f), MouseFilter = Control.MouseFilterEnum.Stop };
    private readonly Button _gotIt = new();
    private readonly Button _noMore = new();
    private readonly Polygon2D _arrow = new() { Color = HudTheme.BronzeBright };
    private NewcomerHint? _card;
    private bool _note; // the Off note is up
    private bool _pad;

    /// <summary>The screen point of a Tile, or null when it is off screen.</summary>
    public Func<TilePos, Vector2?> ScreenOf { get; set; } = _ => null;

    public event Action? GotIt;
    public event Action? NoMore;

    public HintView()
    {
        Layer = 1; // over the HUD, under the MenuOverlay
        HudTheme.ApplyPanelShader(_panel, HudTheme.ObsidianDeep, borderPx: 2.0f, cornerRadius: 3.0f, cornerAccent: 0.7f, margin: HudTheme.PanelPad);
        var v = new VBoxContainer();
        v.AddThemeConstantOverride("separation", HudTheme.SpaceM);
        _body.AutowrapMode = TextServer.AutowrapMode.WordSmart;
        v.AddChild(_title);
        v.AddChild(_body);
        var buttons = new HBoxContainer { Alignment = BoxContainer.AlignmentMode.End };
        buttons.AddThemeConstantOverride("separation", HudTheme.SpaceXl);
        // Secondary first, the Primary at the end of the row.
        HudButton.Style(_noMore, ButtonKind.Secondary, HudTheme.TextBody);
        HudButton.Style(_gotIt, ButtonKind.Primary, HudTheme.TextBody);
        foreach (var b in new[] { _noMore, _gotIt })
        {
            b.FocusMode = Control.FocusModeEnum.None;
            buttons.AddChild(b);
        }
        v.AddChild(buttons);
        _panel.AddChild(v);
        _dim.SetAnchorsPreset(Control.LayoutPreset.FullRect);
        AddChild(_dim);
        AddChild(_arrow);
        AddChild(_panel);
        _gotIt.Pressed += PressGotIt;
        _noMore.Pressed += PressNoMore;
        Close();
    }

    public bool IsOpen() => _card != null || _note;

    /// <summary>True while the Off note ("Hints are off") is up.</summary>
    public bool NoteOpen() => _note;

    /// <summary>The id of the card on show, or "".</summary>
    public string ShownId() => _card?.Id ?? "";

    /// <summary>The card on show, or null.</summary>
    public NewcomerHint? Shown() => _card;

    public Rect2 CardRect() => _panel.Visible ? _panel.GetGlobalRect() : new Rect2();

    public void Show(NewcomerHint card)
    {
        _card = card;
        _title.Text = card.Title;
        Words();
        _panel.Show();
        Place();
    }

    public void PressGotIt()
    {
        if (_note)
        {
            Close();
            return;
        }
        Close();
        GotIt?.Invoke();
    }

    public void PressNoMore()
    {
        if (_note)
            return;
        Close();
        NoMore?.Invoke();
        _note = true;
        _title.Text = "Hints are off";
        Words();
        _noMore.Hide();
        _dim.Show();
        _panel.Show();
        Place();
    }

    /// <summary>Takes the card away without Got it (what it was about is gone).</summary>
    public void Close()
    {
        _card = null;
        _note = false;
        _panel.Hide();
        _arrow.Hide();
        _dim.Hide();
        _noMore.Show();
    }

    private void Words()
    {
        if (_note)
        {
            _body.Text = _pad ? "Turn them back on in Settings (Start)." : "Turn them back on in Settings (Esc).";
            _gotIt.Text = _pad ? "Ⓐ OK" : "OK";
            return;
        }
        if (_card == null)
            return;
        _body.Text = _pad ? _card.PadText : _card.KeysText;
        _gotIt.Text = _pad ? "Ⓐ Got it" : "Got it";
        _noMore.Text = _pad ? "Ⓧ No more hints" : "No more hints";
    }

    /// <summary>Notes the device last used; the card's words follow it. Never takes the event.</summary>
    public override void _Input(InputEvent e)
    {
        // The Off note is modal: Enter, Space or Esc closes it and goes no further.
        if (_note && e is InputEventKey { Pressed: true } k
            && k.Keycode is Key.Enter or Key.KpEnter or Key.Space or Key.Escape)
        {
            Close();
            GetViewport().SetInputAsHandled();
            return;
        }
        bool pad = e is InputEventJoypadButton || (e is InputEventJoypadMotion m && Mathf.Abs(m.AxisValue) > 0.5f);
        bool other = e is InputEventKey || e is InputEventMouseButton;
        if ((pad || other) && pad != _pad)
        {
            _pad = pad;
            Words();
        }
    }

    public override void _Process(double delta)
    {
        if (_card != null || _note)
            Place();
    }

    private void Place()
    {
        var view = _panel.GetViewport().GetVisibleRect().Size;
        Vector2? at = _card?.Target is TilePos t ? ScreenOf(t) : null;
        float w = _note ? NoteWidth : at == null ? BannerWidth : Width;
        _panel.CustomMinimumSize = new Vector2(w, 0);
        _panel.Size = new Vector2(w, 0);
        var size = _panel.GetCombinedMinimumSize();
        if (_note)
        {
            _arrow.Hide();
            _panel.Position = (view - size) / 2;
            return;
        }
        if (at is not Vector2 p)
        {
            _arrow.Hide();
            _panel.Position = new Vector2((view.X - size.X) / 2, BannerTop);
            return;
        }
        // Beside the Tile, away from the middle of the screen (where the Hero is), a little below it.
        bool right = p.X >= view.X / 2;
        float x = right ? p.X + Gap : p.X - Gap - size.X;
        float y = p.Y + Gap / 2;
        x = Mathf.Clamp(x, 8, Mathf.Max(8, view.X - size.X - 8));
        y = Mathf.Clamp(y, 8, Mathf.Max(8, view.Y - size.Y - 8));
        _panel.Position = new Vector2(x, y);
        float ex = right ? x + 20 : x + size.X - 20;
        _arrow.Polygon = new[] { new Vector2(ex - 10, y + 2), new Vector2(ex + 10, y + 2), p + (new Vector2(ex, y) - p).Normalized() * 14 };
        _arrow.Show();
    }
}
