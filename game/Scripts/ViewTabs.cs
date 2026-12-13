using System.Collections.Generic;
using Godot;
using NetHack3D.Core;

namespace NetHack3D;

/// <summary>
/// The Hub views' title bar, across the top while a view (Items, Character, Spells, Map) is open: the
/// four views as tabs in compass order, the open one selected. A click or tap on a tab moves to that
/// view; LB/RB and Tab/Shift-Tab do the same through Main. Close, at the right, goes back to the game.
/// Hidden while the Core asks in the Items or Spells view, and during getpos.
/// </summary>
public partial class ViewTabs : CanvasLayer
{
    /// <summary>Fit the card between the tabs and the screen's key hint. Core questions hide the tabs.</summary>
    public static Rect2 ViewRect(Vector2 vp, Control? hint = null, bool asking = false)
    {
        var s = HudTheme.ScreenRect(vp);
        float top = asking ? s.Position.Y : RowRect(vp).End.Y + HudTheme.SpaceM;
        float bottom = s.End.Y;
        if (hint is { Visible: true })
        {
            HudText.PinToFoot(hint, vp.Y);
            bottom = vp.Y - HudText.FootHintRoom(vp.Y) - hint.GetCombinedMinimumSize().Y - HudTheme.SpaceM;
        }
        return new Rect2(s.Position.X, top, s.Size.X, bottom - top);
    }

    /// <summary>
    /// The end of every Hub view's key hint: the next view, and back to the game; `closeKey` is the view's
    /// own key that also closes it (the Map's Ctrl-M), named before Esc.
    /// </summary>
    public static string HintTail(bool pad, string? closeKey = null) => pad
        ? HudText.JoinHints("{LB/RB}: view", "{Ⓑ} back to the game")
        : HudText.JoinHints("{Tab}: next view", (closeKey != null ? $"{{{closeKey}}} / " : "") + "{Esc}: back to the game");

    /// <summary>
    /// Sizes a Hub view's panel to `r`'s height and only as wide as its columns need, centred in `r`:
    /// `flex` (the view's list) is given `want` px, as far as `r` leaves room (developer's choice
    /// 2026-12-10: the views narrow, wider when their text needs it).
    /// </summary>
    public static void FitPanel(Control panel, Rect2 r, Control? flex = null, float want = 0)
    {
        panel.CustomMinimumSize = Vector2.Zero; // or the last size is measured as what the columns need
        if (flex != null)
        {
            // What flex's neighbours already need (a header over a list) isn't added again: measure with it.
            flex.CustomMinimumSize = new Vector2(want, 0);
            float over = panel.GetCombinedMinimumSize().X - r.Size.X;
            if (over > 0)
                flex.CustomMinimumSize = new Vector2(Mathf.Max(0, want - over), 0);
        }
        var size = new Vector2(Mathf.Min(r.Size.X, panel.GetCombinedMinimumSize().X), r.Size.Y);
        panel.CustomMinimumSize = size;
        panel.Size = size;
        panel.Position = new Vector2(r.Position.X + (r.Size.X - size.X) / 2, r.Position.Y);
    }

    /// <summary>Each Hub view's name, as its tab and the Hub show it.</summary>
    public static readonly IReadOnlyDictionary<HubTab, string> Names = new Dictionary<HubTab, string>
    {
        [HubTab.Items] = "Items",
        [HubTab.Character] = "Character",
        [HubTab.Spells] = "Spells",
        [HubTab.Map] = "Map",
    };

    public event System.Action<HubTab>? Picked;

    /// <summary>The bar's Close: back to the game (a touch screen has no Esc or Ⓑ).</summary>
    public event System.Action? Closed;

    private readonly HBoxContainer _row;
    private readonly System.Collections.Generic.Dictionary<HubTab, Button> _tabs = new();
    private readonly PanelContainer _prev;
    private readonly PanelContainer _next;
    private readonly Button _close;
    private HubTab? _shown;

    public ViewTabs()
    {
        Layer = HudLayers.View; // with the views, added after them: drawn over their blurred backdrop
        Visible = false;
        _row = new HBoxContainer { MouseFilter = Control.MouseFilterEnum.Ignore, Alignment = BoxContainer.AlignmentMode.Center };
        _row.AddThemeConstantOverride("separation", HudTheme.SpaceS);
        AddChild(_row);
        _prev = HudButton.Keycap("⇧Tab", HudTheme.BronzeMid, 1, inline: true);
        _prev.SizeFlagsVertical = Control.SizeFlags.ShrinkCenter;
        _row.AddChild(_prev);
        _row.AddChild(new Control { CustomMinimumSize = new Vector2(HudTheme.SpaceS, 0) });
        foreach (var t in System.Enum.GetValues<HubTab>())
        {
            var tab = t;
            var b = HudButton.Make(ButtonKind.Row, Names[t]);
            HudButton.TabFace(b);
            b.FocusMode = Control.FocusModeEnum.None; // LB/RB and Tab reach them
            b.Pressed += () => Picked?.Invoke(tab);
            _row.AddChild(b);
            _tabs[t] = b;
        }
        _row.AddChild(new Control { CustomMinimumSize = new Vector2(HudTheme.SpaceS, 0) });
        _next = HudButton.Keycap("Tab", HudTheme.BronzeMid, 1, inline: true);
        _next.SizeFlagsVertical = Control.SizeFlags.ShrinkCenter;
        _row.AddChild(_next);

        _close = HudButton.Make(ButtonKind.Secondary, "Close", HudTheme.TextLarge);
        _close.Name = "Close";
        _close.FocusMode = Control.FocusModeEnum.None; // Esc and Ⓑ close too
        _close.Pressed += () => Closed?.Invoke();
        _close.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.TopRight);
        _close.GrowHorizontal = Control.GrowDirection.Begin;
        AddChild(_close);
    }

    public Button CloseButton => _close;

    /// <summary>The tabs' row: across the top of the screen's rect, <see cref="HudTheme.ButtonLarge"/> tall.</summary>
    public static Rect2 RowRect(Vector2 vp)
    {
        var s = HudTheme.ScreenRect(vp);
        return new Rect2(s.Position, new Vector2(s.Size.X, HudTheme.ButtonLarge));
    }

    /// <summary>Where the row of tabs starts on screen, its keycap included (the Map's Compact title stops short of it):
    /// from the row's geometry, its tabs centred, so it holds as the window resizes, before the row sorts.</summary>
    public float RowStart()
    {
        var row = RowRect(GetViewport().GetVisibleRect().Size);
        return row.GetCenter().X - _row.GetCombinedMinimumSize().X / 2;
    }

    /// <summary>Where the row of tabs ends on screen, its keycap included (for tests).</summary>
    public float RowEnd()
    {
        float end = 0;
        foreach (var c in _row.GetChildren())
            if (c is Control k && k.IsVisibleInTree())
                end = Mathf.Max(end, k.GetGlobalRect().End.X);
        return end;
    }

    public override void _EnterTree()
    {
        HudButton.PadKeysChanged += ShowKeys;
        GetViewport().SizeChanged += Place;
        ShowKeys();
        Place();
    }

    public override void _ExitTree()
    {
        HudButton.PadKeysChanged -= ShowKeys;
        GetViewport().SizeChanged -= Place;
    }

    /// <summary>The tabs across the top of the screen's rect, Close at its right end.</summary>
    private void Place()
    {
        var vp = GetViewport().GetVisibleRect().Size;
        var row = RowRect(vp);
        _row.Position = row.Position;
        _row.Size = row.Size;
        _close.OffsetRight = row.End.X - vp.X; // right-anchored: grows left with its keycap
        _close.OffsetTop = row.Position.Y;
    }

    /// <summary>The open view, selected; null hides the bar (no view, or the Core asks, or getpos). Not CanvasLayer.Show().</summary>
    public void Show(HubTab? tab)
    {
        _shown = tab;
        Visible = tab != null;
        foreach (var (t, b) in _tabs)
            HudButton.SetSelected(b, t == tab, centred: true);
    }

    private void ShowKeys()
    {
        bool pad = HudButton.PadKeys();
        HudButton.SetKeycapKey(_prev, pad ? HudButton.PadPrevKey : "⇧Tab");
        HudButton.SetKeycapKey(_next, pad ? HudButton.PadNextKey : "Tab");
        HudButton.SetKey(_close, HudButton.BackKey());
    }

    /// <summary>The tab of a view (for tests and input).</summary>
    public Button Tab(HubTab t) => _tabs[t];

    /// <summary>The selected tab, or null while the bar is hidden (for tests).</summary>
    public HubTab? Selected() => _shown;
}
