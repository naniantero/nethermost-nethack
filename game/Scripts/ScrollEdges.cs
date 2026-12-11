using Godot;

namespace NetHack3D;

/// <summary>
/// Holds a ScrollContainer that slides sideways and shows that it has more past a clipped end (developer's choice
/// 2026-12-11): there a chevron (as the Here panel's, pointing out) whose tap slides the row most of a width,
/// the row wholly clear under it and fading in beyond (a mask, so the tabs fade into whatever is behind).
/// </summary>
public partial class ScrollEdges : MarginContainer
{
    private const float FadeWidth = HudTheme.SpaceXxl + HudTheme.SpaceXl; // the stretch a clipped end fades over
    private const float Clear = HudTheme.ButtonLarge; // wholly clear at a cut end: the chevron's tap strip, a touch target wide
    private const double Slack = 1; // px of the row past an end that don't count as more
    private const float Page = 0.7f; // a chevron's tap slides the row this much of its width
    private const float SlideTime = 0.2f;

    private readonly ScrollContainer _scroll;
    private readonly FadeMask _mask;
    private readonly EndTap _left;
    private readonly EndTap _right;
    private Tween? _slide;
    private float _slideTo; // where the running slide ends: a second tap goes on from there
    private bool _on;
    private System.Func<Control?>? _shown; // the tab RevealLater keeps in view through relayouts

    public ScrollEdges(ScrollContainer scroll)
    {
        _scroll = scroll;
        _mask = new FadeMask();
        AddChild(_mask);
        _mask.AddChild(scroll);
        var overlay = new Control { MouseFilter = MouseFilterEnum.Ignore };
        AddChild(overlay);
        _left = Chevron(overlay, -1);
        _right = Chevron(overlay, +1);
        var bar = scroll.GetHScrollBar();
        bar.ValueChanged += _ => Refresh();
        bar.Changed += () =>
        {
            Reveal();
            Refresh();
        };
        scroll.ScrollStarted += () => // a drag: the row is the user's now
        {
            _shown = null;
            _slide?.Kill();
        };
        Resized += Refresh;
    }

    /// <summary>On: the row slides sideways (a drag, the keys or a chevron) and its ends show; off: it scrolls up and down, no ends.</summary>
    public bool On
    {
        get => _on;
        set
        {
            _on = value;
            _scroll.HorizontalScrollMode = value ? ScrollContainer.ScrollMode.ShowNever : ScrollContainer.ScrollMode.Disabled;
            _scroll.VerticalScrollMode = value ? ScrollContainer.ScrollMode.Disabled : ScrollContainer.ScrollMode.Auto;
            Refresh();
        }
    }

    /// <summary>The chevron's tap strip at the left or right end (for tests).</summary>
    public Control EndChevron(int side) => side < 0 ? _left : _right;

    /// <summary>Where the faded stretch at the left end stops, in global x (for tests).</summary>
    public float FadeLeftEnd() => _scroll.GlobalPosition.X + Clear + FadeWidth;

    /// <summary>Whether there is more past the left and right ends now (also for tests).</summary>
    public (bool Left, bool Right) More()
    {
        var bar = _scroll.GetHScrollBar();
        bool over = _on && bar.MaxValue - bar.Page > Slack;
        return (over && bar.Value > Slack, over && bar.Value < bar.MaxValue - bar.Page - Slack);
    }

    private float MaxScroll()
    {
        var bar = _scroll.GetHScrollBar();
        return (float)(bar.MaxValue - bar.Page);
    }

    /// <summary>
    /// Scrolls c into view after layout, and again while a relayout moves it (until a drag or a chevron scrolls);
    /// on, clear of a faded end that still has more past it (else as <see cref="HudTheme.ScrollToLater"/>).
    /// </summary>
    public void RevealLater(System.Func<Control?> c)
    {
        _shown = c;
        _slide?.Kill(); // an opened tab wins over a slide still easing out
        Callable.From(Reveal).CallDeferred();
    }

    private void Reveal()
    {
        if (_shown?.Invoke() is not { } r || !IsInstanceValid(r))
            return;
        if (!_on)
        {
            _scroll.EnsureControlVisible(r);
            return;
        }
        float edge = Clear + FadeWidth, w = _scroll.Size.X, s = _scroll.ScrollHorizontal, max = MaxScroll();
        float x0 = r.GlobalPosition.X - _scroll.GlobalPosition.X + s, x1 = x0 + r.Size.X;
        if (x0 < edge)
            s = 0; // the first tab or near it: the whole start, no fade left
        else if (x1 > max + w - edge)
            s = max; // the last tab or near it: the whole end
        else if (x0 - s < edge)
            s = x0 - edge;
        else if (x1 - s > w - edge)
            s = x1 - (w - edge);
        _scroll.ScrollHorizontal = Mathf.CeilToInt(Mathf.Clamp(s, 0, max));
    }

    private EndTap Chevron(Control overlay, int side)
    {
        var c = new EndTap(side < 0 ? "ui_chevron_left" : "ui_chevron_right") { Visible = false };
        c.Tapped += () => Slide(side);
        overlay.AddChild(c);
        return c;
    }

    private void Slide(int side)
    {
        _shown = null;
        float from = _slide?.IsRunning() == true ? _slideTo : _scroll.ScrollHorizontal;
        _slideTo = Mathf.Clamp(from + side * _scroll.Size.X * Page, 0, MaxScroll());
        _slide?.Kill();
        _slide = CreateTween();
        _slide.TweenProperty(_scroll, new NodePath(ScrollContainer.PropertyName.ScrollHorizontal), (int)_slideTo, SlideTime)
            .SetTrans(Tween.TransitionType.Cubic).SetEase(Tween.EaseType.Out);
    }

    private void Refresh()
    {
        var (left, right) = More();
        _mask.Set(left, right);
        _left.Visible = left;
        _right.Visible = right;
        var size = new Vector2(Clear, Mathf.Max(Size.Y, HudTheme.ButtonLarge)); // the row's height, a touch target at least
        float y = (Size.Y - size.Y) / 2;
        _left.Size = _right.Size = size;
        _left.Position = new Vector2(0, y);
        _right.Position = new Vector2(Size.X - Clear, y);
    }

    /// <summary>
    /// A cut end's tap strip: the clear stretch there, the chevron in its middle. It takes the taps over the hidden
    /// tabs under it; a press and release on it slides the row (off it, nothing); lit on hover and while pressed.
    /// </summary>
    private sealed partial class EndTap : Control
    {
        private readonly TextureRect _icon;
        private bool _pressing;

        public event System.Action? Tapped;

        public EndTap(string icon)
        {
            MouseFilter = MouseFilterEnum.Stop;
            MouseDefaultCursorShape = CursorShape.PointingHand;
            var size = new Vector2(HudTheme.IconCommand, HudTheme.IconCommand);
            _icon = HudTheme.MakeIconRect(icon, size, HudTheme.BronzeBright)!;
            _icon.MouseFilter = MouseFilterEnum.Ignore;
            _icon.SetAnchorsPreset(LayoutPreset.Center);
            _icon.Position = -size / 2;
            AddChild(_icon);
            MouseEntered += () => Light(true);
            MouseExited += () => Light(_pressing);
        }

        private void Light(bool on) => _icon.Modulate = on ? HudTheme.HoverGold : HudTheme.BronzeBright;

        public override void _GuiInput(InputEvent e)
        {
            if (e is not InputEventMouseButton { ButtonIndex: MouseButton.Left } b)
                return;
            bool on = new Rect2(Vector2.Zero, Size).HasPoint(b.Position);
            AcceptEvent();
            if (b.Pressed)
            {
                _pressing = on;
                Light(on);
                return;
            }
            bool tap = _pressing && on;
            _pressing = false;
            Light(on && GetGlobalRect().HasPoint(GetGlobalMousePosition()));
            if (tap)
                Tapped?.Invoke();
        }
    }

    /// <summary>The mask its children show through: opaque, wholly clear at a clipped end, fading in beyond.</summary>
    private sealed partial class FadeMask : MarginContainer
    {
        private bool _left, _right;
        private readonly Vector2[] _quad = new Vector2[4];
        private readonly Color[] _shade = new Color[4];

        public void Set(bool left, bool right)
        {
            if (left == _left && right == _right)
                return;
            _left = left;
            _right = right;
            ClipChildren = left || right ? ClipChildrenMode.Only : ClipChildrenMode.Disabled; // no extra pass uncut
            QueueRedraw();
        }

        public override void _Draw()
        {
            if (!_left && !_right)
                return;
            float w = Size.X, h = Size.Y, f = Mathf.Clamp(w / 2 - Clear, 0, FadeWidth);
            float a = _left ? Clear + f : 0, b = _right ? w - Clear - f : w;
            DrawRect(new Rect2(a, 0, b - a, h), Colors.White);
            if (_left)
                Ramp(Clear, a, Colors.Transparent, Colors.White, h);
            if (_right)
                Ramp(b, w - Clear, Colors.White, Colors.Transparent, h);
        }

        private void Ramp(float x0, float x1, Color c0, Color c1, float h)
        {
            (_quad[0], _quad[1], _quad[2], _quad[3]) = (new Vector2(x0, 0), new Vector2(x1, 0), new Vector2(x1, h), new Vector2(x0, h));
            (_shade[0], _shade[1], _shade[2], _shade[3]) = (c0, c1, c1, c0);
            DrawPolygon(_quad, _shade);
        }
    }
}
