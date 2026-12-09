using System;
using Godot;
using NetHack3D.Core;

namespace NetHack3D;

/// <summary>
/// The Newcomer hint on screen (look 1a): a callout beside the Tile the hint is about, its
/// arrow on that Tile, or a banner at the top centre when it is about nothing on the map. It names
/// the pad's buttons or the keys, after the device last used. "Got it" closes it; "No more hints"
/// turns the hints off until Settings turns them back on.
/// </summary>
public partial class HintView : CanvasLayer
{
    private const float Width = 440;
    private const float BannerWidth = 560;
    private const float BannerTop = 70;
    private const float Gap = 60;

    private readonly PanelContainer _panel = new() { MouseFilter = Control.MouseFilterEnum.Stop };
    private readonly Label _title = Vitals.TextLabel(17, HudTheme.GoldAccent);
    private readonly Label _body = Vitals.TextLabel(14, HudTheme.ParchmentText);
    private readonly Label _back = Vitals.TextLabel(12, HudTheme.MutedSepia);
    private readonly Button _gotIt = new();
    private readonly Button _noMore = new();
    private readonly Polygon2D _arrow = new() { Color = HudTheme.BronzeBright };
    private NewcomerHint? _card;
    private bool _pad;

    /// <summary>The screen point of a Tile, or null when it is off screen.</summary>
    public Func<TilePos, Vector2?> ScreenOf { get; set; } = _ => null;

    public event Action? GotIt;
    public event Action? NoMore;

    public HintView()
    {
        Layer = 1; // over the HUD, under the MenuOverlay
        HudTheme.ApplyPanelShader(_panel, HudTheme.ObsidianDeep, borderPx: 2.0f, cornerRadius: 3.0f, cornerAccent: 0.7f, margin: 14);
        var v = new VBoxContainer();
        v.AddThemeConstantOverride("separation", 6);
        _body.AutowrapMode = TextServer.AutowrapMode.WordSmart;
        v.AddChild(_title);
        v.AddChild(_body);
        var buttons = new HBoxContainer { Alignment = BoxContainer.AlignmentMode.End };
        buttons.AddThemeConstantOverride("separation", 18);
        foreach (var b in new[] { _gotIt, _noMore })
        {
            InventoryColumn.StyleButton(b, 14);
            b.FocusMode = Control.FocusModeEnum.None;
            buttons.AddChild(b);
        }
        v.AddChild(buttons);
        _back.HorizontalAlignment = HorizontalAlignment.Right;
        v.AddChild(_back);
        _panel.AddChild(v);
        AddChild(_arrow);
        AddChild(_panel);
        _gotIt.Pressed += PressGotIt;
        _noMore.Pressed += PressNoMore;
        Close();
    }

    public bool IsOpen() => _card != null;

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
        Close();
        GotIt?.Invoke();
    }

    public void PressNoMore()
    {
        Close();
        NoMore?.Invoke();
    }

    /// <summary>Takes the card away without Got it (what it was about is gone).</summary>
    public void Close()
    {
        _card = null;
        _panel.Hide();
        _arrow.Hide();
    }

    private void Words()
    {
        if (_card == null)
            return;
        _body.Text = _pad ? _card.PadText : _card.KeysText;
        _gotIt.Text = _pad ? "Ⓐ Got it" : "Got it";
        _noMore.Text = _pad ? "Ⓧ No more hints" : "No more hints";
        _back.Text = _pad ? "Turn them back on in Settings (Start)" : "Turn them back on in Settings (Esc)";
    }

    /// <summary>Notes the device last used; the card's words follow it. Never takes the event.</summary>
    public override void _Input(InputEvent e)
    {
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
        if (_card != null)
            Place();
    }

    private void Place()
    {
        var view = _panel.GetViewport().GetVisibleRect().Size;
        Vector2? at = _card?.Target is TilePos t ? ScreenOf(t) : null;
        float w = at == null ? BannerWidth : Width;
        _panel.CustomMinimumSize = new Vector2(w, 0);
        _panel.Size = new Vector2(w, 0);
        var size = _panel.GetCombinedMinimumSize();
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
