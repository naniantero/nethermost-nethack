using System;
using Godot;
using NetHack3D.Core;

namespace NetHack3D;

/// <summary>
/// Every message of this game in a column down the left edge (Ctrl-P / Cmd-P):
/// newest at the bottom, a colour marker per line by type, tabs that show one
/// type. Scroll with the wheel, Up/Down or PgUp/PgDn; Left/Right change tab;
/// Esc, Ctrl-P or Cmd-P close it.
/// </summary>
[GlobalClass]
public partial class MessageHistoryWindow : CanvasLayer
{
    private const float WIDTH = 520;
    private const int LineStep = 40; // px an arrow key scrolls
    private const double PageStep = 0.9; // of a page PgUp/PgDn scrolls: a line of the last page stays

    private static readonly (string Label, MessageKind? Kind)[] Tabs =
    {
        ("All", null), ("Combat", MessageKind.Combat), ("Items", MessageKind.Item), ("System", MessageKind.System),
    };

    private MessageHistory _history = new();
    private PanelContainer _panel = null!;
    private ScrollContainer _scroll = null!;
    private VBoxContainer _list = null!;
    private readonly Button[] _tabButtons = new Button[Tabs.Length];
    private int _tab;
    private Button _close = null!;

    public static Color KindColor(MessageKind k) => k switch
    {
        MessageKind.Combat => HudTheme.HistoryCombat,
        MessageKind.Item => HudTheme.HistoryItem,
        _ => HudTheme.ParchmentText,
    };

    public override void _Ready()
    {
        Layer = HudLayers.History;
        _panel = new PanelContainer();
        _panel.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.LeftWide);
        // Opaque: the window lies over the top-left HUD (Hub button, ★, stats), which showed through 0.95 (developer's choice 2026-12-10).
        HudTheme.ApplyDialogFrame(_panel).SetShaderParameter("bg_color", new Color(HudTheme.ObsidianDeep, 1.0f));
        AddChild(_panel);

        var v = new VBoxContainer();
        v.AddThemeConstantOverride("separation", HudTheme.SectionGap);
        _panel.AddChild(v);
        var tabs = new HBoxContainer();
        tabs.AddThemeConstantOverride("separation", HudTheme.SpaceS);
        for (int i = 0; i < Tabs.Length; i++)
        {
            var b = HudButton.Make(ButtonKind.Row, Tabs[i].Label);
            b.FocusMode = Control.FocusModeEnum.None;
            HudButton.TabFace(b);
            int n = i;
            b.Pressed += () => SetTab(n);
            tabs.AddChild(b);
            _tabButtons[i] = b;
        }
        tabs.AddChild(new Control { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill });
        _close = HudButton.Make(ButtonKind.Secondary, "Close", HudTheme.TextLarge);
        _close.FocusMode = Control.FocusModeEnum.None; // Esc, Ctrl-P and Ⓑ close too
        _close.Pressed += Close; // a touch screen has no Esc
        tabs.AddChild(_close);
        v.AddChild(tabs);
        v.AddChild(HudTheme.Divider());

        _scroll = new ScrollContainer
        {
            SizeFlagsVertical = Control.SizeFlags.ExpandFill,
            HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled,
        };
        v.AddChild(_scroll);
        _list = new VBoxContainer { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill };
        _list.AddThemeConstantOverride("separation", HudTheme.SpaceS);
        _scroll.AddChild(_list);
        Visible = false;
    }

    public override void _EnterTree() => GetViewport().SizeChanged += Place;

    public override void _ExitTree() => GetViewport().SizeChanged -= Place;

    /// <summary>Down the window's left edge, clear of a phone's camera cutout and home indicator, at most `WIDTH` wide.</summary>
    private void Place()
    {
        var i = WindowFit.Insets();
        float room = GetViewport().GetVisibleRect().Size.X - i.Left - i.Right;
        _panel.OffsetLeft = i.Left;
        _panel.OffsetTop = i.Top;
        _panel.OffsetBottom = -i.Bottom;
        _panel.OffsetRight = i.Left + Mathf.Min(WIDTH, room);
    }

    public bool IsOpen() => Visible;

    /// <summary>The Close at the end of the tab row (for tests).</summary>
    public Button CloseButton => _close;

    /// <summary>The panel's rect on screen (for tests).</summary>
    public Rect2 PanelRect() => _panel.GetGlobalRect();

    /// <summary>Opened or closed: the fading log hides while the window is open.</summary>
    public event Action<bool>? Toggled;

    public void Open(MessageHistory history)
    {
        _history = history;
        HudButton.SetKey(_close, HudButton.BackKey());
        Place();
        Visible = true;
        Rebuild();
        Toggled?.Invoke(true);
    }

    public void Close()
    {
        if (!Visible)
            return;
        Visible = false;
        Toggled?.Invoke(false);
    }

    public void Toggle(MessageHistory history)
    {
        if (IsOpen())
            Close();
        else
            Open(history);
    }

    /// <summary>The texts shown now, oldest first.</summary>
    public string[] Texts()
    {
        var result = new List<string>();
        foreach (Node row in _list.GetChildren())
        {
            if (row.GetChildCount() > 1 && row.GetChild(1) is Label l)
                result.Add(l.Text);
        }
        return result.ToArray();
    }

    public void SetTab(int i)
    {
        _tab = Mathf.PosMod(i, Tabs.Length);
        Rebuild();
    }

    /// <summary>A key while the window is open. True if it closes the window or moves in it.</summary>
    public bool HandleKey(InputEventKey e)
    {
        var bar = _scroll.GetVScrollBar();
        switch (e.Keycode)
        {
            case Key.Escape: Close(); return true;
            case Key.Left: SetTab(_tab - 1); return true;
            case Key.Right: SetTab(_tab + 1); return true;
            case Key.Up: _scroll.ScrollVertical -= LineStep; return true;
            case Key.Down: _scroll.ScrollVertical += LineStep; return true;
            case Key.Pageup: _scroll.ScrollVertical -= (int)(bar.Page * PageStep); return true;
            case Key.Pagedown: _scroll.ScrollVertical += (int)(bar.Page * PageStep); return true;
        }
        return false;
    }

    private void Rebuild()
    {
        HudTheme.Clear(_list);
        for (int i = 0; i < _tabButtons.Length; i++)
        {
            var b = _tabButtons[i];
            HudButton.SetSelected(b, i == _tab, centred: true);
        }
        _list.AddChild(new Control { SizeFlagsVertical = Control.SizeFlags.ExpandFill });
        foreach (var line in _history.Lines(Tabs[_tab].Kind))
        {
            var row = new HBoxContainer();
            row.AddThemeConstantOverride("separation", HudTheme.SpaceM);
            var c = KindColor(line.Kind);
            var dot = HudText.Make(TextRole.Caption, color: c);
            dot.Text = "◆";
            dot.SizeFlagsVertical = Control.SizeFlags.ShrinkCenter;
            row.AddChild(dot);
            var l = HudText.Make(TextRole.Row, color: c);
            l.Text = line.Text;
            l.AutowrapMode = TextServer.AutowrapMode.WordSmart;
            l.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
            row.AddChild(l);
            _list.AddChild(row);
        }
        Callable.From(ScrollToEnd).CallDeferred();
    }

    private async void ScrollToEnd()
    {
        await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame); // let the rows get their size
        if (!IsInstanceValid(this) || !Visible)
            return; // closed or freed meanwhile
        // The spacer row fills a list at least as tall as the view: a short history sits at the bottom.
        _list.CustomMinimumSize = new Vector2(0, _scroll.Size.Y);
        await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
        if (!IsInstanceValid(this) || !Visible)
            return;
        _scroll.ScrollVertical = (int)_scroll.GetVScrollBar().MaxValue;
    }
}
