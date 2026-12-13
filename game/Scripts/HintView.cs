using System;
using Godot;
using NetHack3D.Core;

namespace NetHack3D;

/// <summary>
/// The Newcomer hint on screen (look 1a): a callout beside the Tile the hint is about, its
/// arrow on that Tile, or a banner in the bottom centre's stack (Main.LayoutBottom: over the Here panel, under
/// the vitals) when it is about nothing on the map. It names
/// the pad's buttons, the keys, or touch (tap, touch and hold), as NewcomerHint.TextFor picks. "Got it" (Ⓐ, or Space) closes it; a card's
/// Action (the low-HP card's Pray, issue 82) is a Secondary that runs it and closes the card (Ⓧ on a pad, which "No more hints"
/// gives up on that card); "No more hints" turns the hints off and opens the Off note, a small modal saying Settings turns them back on.
/// </summary>
public partial class HintView : CanvasLayer
{
    private const float Width = 440;
    private const float BannerWidth = HerePanel.Width; // in the Here panel's column
    private const float NoteWidth = 380;
    private const float Gap = 60;
    private const float ArrowInset = 20; // the arrow's foot, in from the card's near corner
    private const float ArrowHalf = 10; // half the arrow's foot
    private const float ArrowDrop = 2; // the foot below the card's top edge, under its frame
    private const float ArrowReach = 14; // the arrow's tip stops this short of the Tile, on the line to its foot

    private readonly PanelContainer _panel = new() { MouseFilter = Control.MouseFilterEnum.Stop };
    private readonly Label _title = HudText.Make(TextRole.Subtitle);
    private readonly Label _body = HudText.Make(TextRole.Body);
    private readonly ColorRect _dim = HudTheme.Dim(HudTheme.DimPopover);
    private readonly Button _gotIt = HudButton.Make(ButtonKind.Primary, "", HudTheme.TextBody);
    private readonly Button _action = HudButton.Make(ButtonKind.Secondary, "", HudTheme.TextBody);
    private readonly Button _noMore = HudButton.Make(ButtonKind.Secondary, "", HudTheme.TextBody);
    private readonly Polygon2D _arrow = new() { Color = HudTheme.BronzeBright };
    private NewcomerHint? _card;
    private bool _note; // the Off note is up
    private static bool Pad => HudButton.PadKeys();

    /// <summary>The screen point of a Tile, or null when it is off screen.</summary>
    public Func<TilePos, Vector2?> ScreenOf { get; set; } = _ => null;

    /// <summary>The banner's bottom, pixels above the screen's bottom (Main.LayoutBottom).</summary>
    public float BannerFromBottom { get; set; } = HudTheme.BottomEdge;

    /// <summary>The banner gives way (hides, takes no room) while this holds: Main sets it while the Here panel's
    /// Other… is open, which reaches up to the Hero on a small screen. A hint on a Tile still shows.</summary>
    public bool BannerYields { get; set; }

    /// <summary>The banner came, went or changed height: Main.LayoutBottom restacks the bottom centre.</summary>
    public event Action? BannerChanged;

    /// <summary>The banner's height while it shows, else 0.</summary>
    public float BannerHeight() => _bannerH;

    private float _bannerH;

    private void SetBannerHeight(float h)
    {
        if (Mathf.IsEqualApprox(h, _bannerH))
            return;
        _bannerH = h;
        BannerChanged?.Invoke();
    }

    public event Action? GotIt;
    public event Action? NoMore;

    /// <summary>The card's Action was pressed (the card has closed): Main runs it.</summary>
    public event Action<CommandEntry>? ActionPicked;

    public HintView()
    {
        Layer = HudLayers.Hint;
        HudTheme.ApplyPopoverFrame(_panel, hasButtons: true);
        var v = new VBoxContainer();
        v.AddThemeConstantOverride("separation", HudTheme.SpaceM);
        _body.AutowrapMode = TextServer.AutowrapMode.WordSmart;
        v.AddChild(_title);
        v.AddChild(_body);
        var buttons = new HBoxContainer { Alignment = BoxContainer.AlignmentMode.End };
        buttons.AddThemeConstantOverride("separation", HudTheme.SpaceXl);
        // The Primary first, then the Secondaries.
        foreach (var b in new[] { _gotIt, _action, _noMore })
        {
            b.FocusMode = Control.FocusModeEnum.None;
            buttons.AddChild(b);
        }
        v.AddChild(buttons);
        _panel.AddChild(v);
        AddChild(_dim);
        AddChild(_arrow);
        AddChild(_panel);
        _gotIt.Pressed += PressGotIt;
        _action.Pressed += OnAction;
        _noMore.Pressed += PressNoMore;
        Close();
    }

    public bool IsOpen() => _card != null || _note;

    /// <summary>True while the Off note ("Hints are off") is up.</summary>
    public bool NoteOpen() => _note;

    /// <summary>A pad button while the Off note is up: closes it; true when the button did only that (Ⓐ, Ⓑ).</summary>
    public bool NotePad(JoyButton b)
    {
        if (!_note)
            return false;
        Close();
        return b is JoyButton.A or JoyButton.B;
    }

    /// <summary>The id of the card on show, or "".</summary>
    public string ShownId() => _card?.Id ?? "";

    /// <summary>The card on show, or null.</summary>
    public NewcomerHint? Shown() => _card;

    /// <summary>Got it's key as its keycap shows it ("" for none); for tests.</summary>
    public string GotItKey() => HudButton.KeyOf(_gotIt);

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

    /// <summary>The card's Action may run now (Main: while the Core asks nothing, so it never answers a question).</summary>
    public Func<bool> ActionAllowed { get; set; } = () => true;

    /// <summary>The card's Action, when it shows one: closes the card (seen, as Got it) and runs it; while
    /// <see cref="ActionAllowed"/> fails it does nothing and the card stays. False when the card has no Action.</summary>
    public bool PressAction()
    {
        if (_note || _card?.Action is not CommandEntry entry)
            return false;
        if (!ActionAllowed())
            return true;
        Close();
        ActionPicked?.Invoke(entry);
        return true;
    }

    private void OnAction() => PressAction();

    /// <summary>The pad's Ⓧ on a card: its Action when it has one, else No more hints.</summary>
    public void PressX()
    {
        if (!PressAction())
            PressNoMore();
    }

    /// <summary>The label of the card's Action on show, or "" (hidden or none); for tests.</summary>
    public string ActionShown() => _action.Visible ? _action.Text : "";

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
        _action.Hide();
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
        SetBannerHeight(0);
        _arrow.Hide();
        _dim.Hide();
        _noMore.Show();
    }

    public override void _EnterTree() => HudButton.PadKeysChanged += Words;

    public override void _ExitTree() => HudButton.PadKeysChanged -= Words;

    private void Words()
    {
        if (_note)
        {
            _body.Text = NewcomerHints.OffNote(Pad, HudButton.KeysShown);
            _gotIt.Text = "OK";
            HudButton.SetKey(_gotIt, HudButton.ConfirmKey());
            return;
        }
        if (_card == null)
            return;
        _body.Text = _card.TextFor(Pad, HudButton.KeysShown);
        _gotIt.Text = "Got it";
        _noMore.Text = "No more hints";
        bool action = _card.Action != null;
        _action.Visible = action;
        _action.Text = _card.Action?.Label ?? "";
        HudButton.SetKey(_gotIt, Pad ? "Ⓐ" : "Space"); // Main: Space while the Core asks nothing
        HudButton.SetKey(_action, Pad ? "Ⓧ" : "");
        HudButton.SetKey(_noMore, Pad && !action ? "Ⓧ" : "");
    }

    /// <summary>
    /// The Off note closes on any input, as a key or a pad button: Enter, Space, Esc, Ⓐ and Ⓑ only close it, any other
    /// goes on to the game (a modifier key alone does nothing). Keys here; the pad's buttons through <see cref="NotePad"/>.
    /// </summary>
    public override void _Input(InputEvent e)
    {
        if (_note && e is InputEventKey { Pressed: true } k && k.Keycode is not (Key.Shift or Key.Ctrl or Key.Alt or Key.Meta))
        {
            Close();
            if (PadInput.IsAccept(k.Keycode) || k.Keycode == Key.Escape)
                GetViewport().SetInputAsHandled();
            return;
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
        bool banner = !_note && at == null;
        _panel.Visible = !(banner && BannerYields);
        SetBannerHeight(banner && !BannerYields ? size.Y : 0);
        if (_note)
        {
            _arrow.Hide();
            _panel.Position = (view - size) / 2;
            return;
        }
        if (at is not Vector2 p)
        {
            _arrow.Hide();
            _panel.Position = new Vector2((view.X - size.X) / 2, view.Y - BannerFromBottom - size.Y);
            return;
        }
        // Beside the Tile, away from the middle of the screen (where the Hero is), a little below it.
        bool right = p.X >= view.X / 2;
        float x = right ? p.X + Gap : p.X - Gap - size.X;
        float y = p.Y + Gap / 2;
        (x, y) = HudTip.KeepInSafeArea(new Vector2(x, y), size, view);
        _panel.Position = new Vector2(x, y);
        float ex = right ? x + ArrowInset : x + size.X - ArrowInset;
        _arrow.Polygon = new[] { new Vector2(ex - ArrowHalf, y + ArrowDrop), new Vector2(ex + ArrowHalf, y + ArrowDrop), p + (new Vector2(ex, y) - p).Normalized() * ArrowReach };
        _arrow.Show();
    }
}
