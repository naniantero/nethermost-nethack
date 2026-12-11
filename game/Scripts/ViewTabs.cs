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
    /// <summary>Where a full-screen view's frame goes: under the tabs, `Edge` from the other sides.</summary>
    public static Rect2 ViewRect(Vector2 vp)
    {
        float top = HudTheme.Edge + HudTheme.ButtonLarge + HudTheme.SpaceM;
        return new Rect2(HudTheme.Edge, top, vp.X - 2 * HudTheme.Edge, vp.Y - top - HudTheme.Edge);
    }

    /// <summary>A view's frame while the Core asks in it: no tabs, so up to `Edge` from the top.</summary>
    public static Rect2 AskRect(Vector2 vp)
    {
        var r = ViewRect(vp);
        return new Rect2(r.Position.X, HudTheme.Edge, r.Size.X, r.End.Y - HudTheme.Edge);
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
        _row.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.TopWide);
        _row.OffsetTop = HudTheme.Edge;
        _row.OffsetBottom = HudTheme.Edge + HudTheme.ButtonLarge;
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
        _close.OffsetRight = -HudTheme.Edge;
        _close.OffsetTop = HudTheme.Edge;
        AddChild(_close);
    }

    public Button CloseButton => _close;

    public override void _EnterTree()
    {
        HudButton.PadKeysChanged += ShowKeys;
        ShowKeys();
    }

    public override void _ExitTree() => HudButton.PadKeysChanged -= ShowKeys;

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
        HudButton.SetKeycapKey(_prev, pad ? "LB" : "⇧Tab");
        HudButton.SetKeycapKey(_next, pad ? "RB" : "Tab");
        HudButton.SetKey(_close, HudButton.BackKey());
    }

    /// <summary>The tab of a view (for tests and input).</summary>
    public Button Tab(HubTab t) => _tabs[t];

    /// <summary>The selected tab, or null while the bar is hidden (for tests).</summary>
    public HubTab? Selected() => _shown;
}
