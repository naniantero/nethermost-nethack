using System.Collections.Generic;
using Godot;
using NetHack3D.Core;

namespace NetHack3D;

/// <summary>
/// The Hub (Esc on the map, pad Start, the Hub button): a compass rose over the blurred world, Items west, Spells
/// east, Character north, Map south, each an icon over its name at the rose's point, no frame; a Main menu
/// button at bottom right, reached by ↓ from Map. A direction (stick, D-pad, arrows) or the pointer over a
/// point or name only moves the highlight: the point lights and reaches out, a glow wakes behind the name.
/// A or Enter opens the highlighted view; a click or tap on a point or name opens it at once; a click
/// elsewhere, Esc or B closes. Opening it sends nothing to the Core.
/// </summary>
public partial class HubView : CanvasLayer
{
    /// <summary>The cardinal point's tip from the rose's centre, at a window 800 px tall or more.</summary>
    public const float RoseRadius = 170;
    /// <summary>A name's width; its height is the icon over its text line, measured (<see cref="ChoiceSize"/>).</summary>
    private const float ChoiceWidth = 140;
    /// <summary>
    /// The icon's gap to its name: negative, since the serif's line leads a cap by most of its height and the
    /// icon's glyph sits inside its square; this leaves about SpaceS between what shows (developer's choice 2026-12-11).
    /// </summary>
    public const int NameLift = -HudTheme.SpaceM;
    private const float NameGap = HudTheme.SpaceL; // a point's tip to its name
    private const float MinRadius = 60;
    private const float HubDead = 0.12f; // of the radius: a pointer this near the centre picks nothing
    private const float HubReach = 1.1f; // of the radius: a pointer past this is beside the rose (a press goes back)
    private const float SpinFrom = -0.5f; // the rose's turn as it opens, to 0
    private const float SettleTimes = 1.6f; // the turn and the stage's scale take this many OpenTimes
    private const float StageFrom = 0.94f; // the stage scales up from this
    private const float GlowRoom = 48; // the stage reaches past the names for the glow behind them; not in the layout's height
    private const float OpenTime = HudTheme.BlurInTime;
    private const float LightTime = 0.14f;

    private static readonly System.Collections.Generic.Dictionary<HubTab, (string Icon, int Point)> Looks = new()
    {
        [HubTab.Character] = ("hub_character", 0),
        [HubTab.Spells] = ("hub_spells", 1),
        [HubTab.Map] = ("hub_map", 2),
        [HubTab.Items] = ("hub_items", 3),
    };

    /// <summary>A view picked: Main opens it and closes the Hub.</summary>
    public event System.Action<HubTab>? Picked;

    private readonly Control _root;
    private readonly ColorRect _blur;
    private readonly Control _holder;
    private readonly Control _stage;
    private readonly ShaderMaterial _rose;
    private readonly ColorRect _roseRect;
    private readonly System.Collections.Generic.Dictionary<HubTab, Button> _choices = new();
    private readonly RichTextLabel _hint;
    private const HubTab OpensOn = HubTab.Items; // every time, not the last pick (agent-tester issue 98, developer's choice 2026-12-13)
    private HubTab _hi = OpensOn;
    private float _r = RoseRadius;
    private HubTab? _pressedOn;
    private Vector4 _lit;
    private Tween? _openTween;
    private Tween? _litTween;

    /// <summary>Main menu was picked in the Hub: Main closes it and opens the Main menu.</summary>
    public event System.Action? MenuPicked;

    private readonly Button _menu = HudButton.Bare("Main menu", null, 0, HudTheme.TextLarge);
    private bool _onMenu; // the highlight is on Main menu, at bottom right, not on a view
    private Vector2I _stick; // the stick's direction last frame: it steps once per push
    private bool _moved; // a direction moved the highlight since the Hub opened: ↓ on Map goes on to Main menu only then

    public HubView()
    {
        Layer = HudLayers.View;
        Visible = false;
        _root = new Control { MouseFilter = Control.MouseFilterEnum.Stop };
        _root.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
        AddChild(_root);
        _blur = HudTheme.Blur();
        _root.AddChild(_blur);
        HudTheme.OnClickBeside(_root, Close); // a click beside the compass goes back to the game

        var centre = new CenterContainer { MouseFilter = Control.MouseFilterEnum.Ignore };
        centre.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
        _root.AddChild(centre);
        // The stage turns and scales as the Hub opens: a container would reset that, so it sits in a holder.
        _holder = new Control { MouseFilter = Control.MouseFilterEnum.Ignore };
        centre.AddChild(_holder);
        _stage = new Control { MouseFilter = Control.MouseFilterEnum.Pass };
        _holder.AddChild(_stage);
        _rose = HudTheme.MakeCompassMaterial();
        _roseRect = new ColorRect { Material = _rose, MouseFilter = Control.MouseFilterEnum.Stop };
        _roseRect.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
        _roseRect.GuiInput += RoseInput;
        _stage.AddChild(_roseRect);
        foreach (var t in Looks.Keys)
            _stage.AddChild(Choice(t));

        _menu.Icon = HudTheme.LoadIcon("cmd_menu");
        _menu.AddThemeConstantOverride("icon_max_width", HudTheme.IconCommand);
        _menu.AddThemeConstantOverride("h_separation", HudTheme.SpaceS);
        _menu.CustomMinimumSize = new Vector2(0, 44);
        _menu.FocusMode = Control.FocusModeEnum.None;
        _menu.Pressed += () => MenuPicked?.Invoke();
        _menu.MouseEntered += () => LightMenu(true);
        _root.AddChild(_menu);
        _hint = HudText.KeyHint();
        _root.AddChild(_hint); // at the screen's foot, as the Main menu's
        _root.Resized += Layout;
        Layout();
    }

    public override void _EnterTree() => HudButton.PadKeysChanged += ShowHint;

    public override void _ExitTree() => HudButton.PadKeysChanged -= ShowHint;

    // Align the button with the hint. Stack them when a centred hint would touch the button.
    private float LayoutFooter()
    {
        float h = _root.Size.Y;
        HudText.PinToFoot(_hint, h);
        Vector2 size = _menu.GetCombinedMinimumSize();
        float x = _root.Size.X - WindowFit.Insets().Right - HudTheme.Edge - size.X;
        float bottom = HudTheme.BottomEdge;
        float edge = bottom;
        if (_hint.Visible)
        {
            Vector2 hint = _hint.GetCombinedMinimumSize();
            float foot = HudText.FootHintRoom(h);
            if ((_root.Size.X + hint.X) / 2 + HudTheme.SpaceL > x)
                bottom = foot + hint.Y + HudTheme.SpaceS;
            else
                bottom = Mathf.Max(bottom, foot + (hint.Y - size.Y) / 2);
            edge = foot + hint.Y + HudTheme.SpaceXl;
        }
        _menu.Size = size;
        _menu.Position = new Vector2(x, h - bottom - size.Y);
        if (x < (_root.Size.X + ChoiceWidth) / 2 + HudTheme.SpaceL)
            edge = Mathf.Max(edge, bottom + size.Y + HudTheme.SpaceL);
        return Mathf.Max(edge, WindowFit.Insets().Top + HudTheme.Edge);
    }

    /// <summary>Sizes the stage round the rose and sets each name beyond its point.</summary>
    private void Layout()
    {
        float edge = LayoutFooter();
        Vector2 choice = ChoiceSize();
        float r = _r = Mathf.Clamp(_root.Size.Y / 2 - edge - NameGap - choice.Y, MinRadius, RoseRadius);
        var reach = new Vector2(r + NameGap + choice.X, r + NameGap + choice.Y);
        var half = reach + new Vector2(GlowRoom, GlowRoom);
        _holder.CustomMinimumSize = reach * 2;
        _stage.Position = -new Vector2(GlowRoom, GlowRoom);
        _stage.Size = half * 2;
        _stage.PivotOffset = half;
        var labs = new Vector2[4];
        foreach (var (t, b) in _choices)
        {
            int k = Looks[t].Point;
            Vector2 dir = PointDir(k);
            // N and S names stand clear of the tip by their height; E and W by their width.
            Vector2 at = dir * (r + NameGap) + dir * (k % 2 == 0 ? choice.Y : choice.X) / 2;
            labs[k] = at;
            b.Position = half + at - choice / 2;
            b.Size = choice;
        }
        _rose.SetShaderParameter("size", half * 2);
        _rose.SetShaderParameter("rose_r", r);
        _rose.SetShaderParameter("lab_n", labs[0]);
        _rose.SetShaderParameter("lab_e", labs[1]);
        _rose.SetShaderParameter("lab_s", labs[2]);
        _rose.SetShaderParameter("lab_w", labs[3]);
        _rose.SetShaderParameter("rule_dy", choice.Y / 2 + HudTheme.SpaceS); // the lit name's rule SpaceS under its line
    }

    /// <summary>A name's room: ChoiceWidth by the icon over its text line.</summary>
    private Vector2 ChoiceSize() => new(ChoiceWidth, _choices[HubTab.Character].GetCombinedMinimumSize().Y);

    private static Vector2 PointDir(int k) => k switch { 0 => Vector2.Up, 1 => Vector2.Right, 2 => Vector2.Down, _ => Vector2.Left };

    /// <summary>
    /// The pointer on the rose: over a point highlights it, and a click opens it on release, like the
    /// names; the hub in the middle is dead; a press out past the points goes back to the game.
    /// </summary>
    private void RoseInput(InputEvent e)
    {
        if (e is not InputEventMouse m)
            return;
        Vector2 v = m.Position - _stage.Size / 2;
        float len = v.Length();
        HubTab? t = len < HubDead * _r || len > HubReach * _r ? null : HubNav.At(v.X, v.Y);
        _roseRect.MouseDefaultCursorShape =
            t == null ? Control.CursorShape.Arrow : Control.CursorShape.PointingHand;
        switch (e)
        {
            case InputEventMouseMotion when t is HubTab over:
                Point(over);
                break;
            case InputEventMouseButton { ButtonIndex: MouseButton.Left, Pressed: true }:
                _pressedOn = t;
                if (len > HubReach * _r)
                    Close();
                break;
            case InputEventMouseButton { ButtonIndex: MouseButton.Left, Pressed: false }:
                if (t is HubTab up && _pressedOn == up)
                    Pick(up);
                _pressedOn = null;
                break;
        }
    }

    /// <summary>The pointer over a view: highlights it, unless it already is.</summary>
    private void Point(HubTab t)
    {
        if (t != _hi)
            Highlight(t);
    }

    private Button Choice(HubTab t)
    {
        var b = HudButton.Bare(ViewTabs.Names[t], HudTheme.LoadIcon(Looks[t].Icon), HudTheme.IconHub, iconGap: NameLift);
        b.FocusMode = Control.FocusModeEnum.None; // the stick and arrows move the highlight
        b.Name = ViewTabs.Names[t];
        HudButton.OnPoint(b, () => Point(t), () => Pick(t));
        _choices[t] = b;
        return b;
    }

    public bool IsOpen() => Visible;

    public HubTab Highlighted() => _hi;

    /// <summary>Whether the highlight is on Main menu, at bottom right.</summary>
    public bool MenuLit() => _onMenu;

    public Button ChoiceButton(HubTab t) => _choices[t];

    /// <summary>Where on the rose `b` stands ("north", "east", "south", "west"), or null when it isn't one of its choices: for the testers' text screen.</summary>
    public string? PlaceOf(Button b)
    {
        foreach (var (t, choice) in _choices)
            if (choice == b)
                return Looks[t].Point switch { 0 => "north", 1 => "east", 2 => "south", _ => "west" };
        return null;
    }

    /// <summary>For tests: the Main menu button at bottom right.</summary>
    public Button MenuButton() => _menu;

    public void Open()
    {
        Visible = true;
        ShowHint();
        _lit = Vector4.Zero;
        _stick = Vector2I.Zero;
        _moved = false;
        Highlight(OpensOn);
        // The world blurs in, the rose turns into place.
        _openTween?.Kill();
        _openTween = CreateTween().SetParallel().SetEase(Tween.EaseType.Out).SetTrans(Tween.TransitionType.Cubic);
        HudTheme.FadeBlur(_blur, _openTween, 0f);
        _openTween.TweenMethod(Callable.From<float>(a => _rose.SetShaderParameter("spin", a)), SpinFrom, 0f, OpenTime * SettleTimes)
            .SetTrans(Tween.TransitionType.Back);
        _stage.Modulate = new Color(1, 1, 1, 0);
        _stage.Scale = new Vector2(StageFrom, StageFrom);
        _openTween.TweenProperty(_stage, "modulate:a", 1f, OpenTime);
        _openTween.TweenProperty(_stage, "scale", Vector2.One, OpenTime * SettleTimes).SetTrans(Tween.TransitionType.Back);
    }

    public void Close() => Visible = false;

    /// <summary>
    /// A D-pad or arrow direction: highlights the view that way (screen y down); ↓ from Map goes on to
    /// Main menu at bottom right (once a direction lit Map, so ↓ alone is always Map, even after the pointer lit it), ↑
    /// from it back to Map.
    /// </summary>
    public void Point(float x, float y)
    {
        if (HubNav.At(x, y) is not HubTab t)
            return;
        if (t == HubTab.Map && (_onMenu || (_hi == HubTab.Map && _moved)))
            LightMenu(true);
        else if (_onMenu && t == HubTab.Character)
            Highlight(HubTab.Map);
        else
            Highlight(t);
        _moved = true; // so ↓ ↓ is Main menu; a Map the pointer lit takes ↓ as Map
    }

    /// <summary>The stick, every frame: one step per push, so a held stick on Map doesn't run on to Main menu.</summary>
    public void Stick(Vector2 v)
    {
        var (dx, dy) = PadDirection.Step4(v.X, v.Y);
        var d = new Vector2I(dx, dy);
        if (d != _stick && d != Vector2I.Zero)
            Point(d.X, d.Y);
        _stick = d;
    }

    /// <summary>A or Enter: opens the highlighted view, or the Main menu.</summary>
    public void Confirm()
    {
        if (_onMenu)
            MenuPicked?.Invoke();
        else
            Pick(_hi);
    }

    /// <summary>The highlight on Main menu and off the views, or back off it.</summary>
    private void LightMenu(bool on)
    {
        if (on == _onMenu)
            return;
        _onMenu = on;
        HudButton.SetBareLit(_menu, on);
        if (!on)
            return;
        foreach (var b in _choices.Values)
            HudButton.SetBareLit(b, false);
        _litTween?.Kill();
        _litTween = CreateTween().SetEase(Tween.EaseType.Out).SetTrans(Tween.TransitionType.Quad);
        _litTween.TweenMethod(Callable.From<Vector4>(SetLit), _lit, Vector4.Zero, LightTime);
    }

    private void Pick(HubTab t) => Picked?.Invoke(t);

    private void Highlight(HubTab t)
    {
        LightMenu(false);
        _hi = t;
        foreach (var (k, b) in _choices)
            HudButton.SetBareLit(b, k == t);
        int p = Looks[t].Point;
        var to = new Vector4(p == 0 ? 1 : 0, p == 1 ? 1 : 0, p == 2 ? 1 : 0, p == 3 ? 1 : 0);
        _litTween?.Kill();
        _litTween = CreateTween().SetEase(Tween.EaseType.Out).SetTrans(Tween.TransitionType.Quad);
        _litTween.TweenMethod(Callable.From<Vector4>(SetLit), _lit, to, LightTime);
    }

    private void SetLit(Vector4 v)
    {
        _lit = v;
        _rose.SetShaderParameter("lit", v);
    }

    /// <summary>A key while the Hub is open: arrows highlight, Enter/Space open, Esc closes.</summary>
    public void Key(InputEventKey k)
    {
        switch (k.Keycode)
        {
            case Godot.Key.Left or Godot.Key.Right or Godot.Key.Up or Godot.Key.Down:
                var d = PadInput.Dir(k.Keycode);
                Point(d.X, d.Y);
                break;
            case var key when PadInput.IsAccept(key): Confirm(); break;
            case Godot.Key.Escape: Close(); break;
        }
    }

    /// <summary>A pad button while the Hub is open: A opens, B or Start closes; the D-pad highlights.</summary>
    public void PadButton(JoyButton b)
    {
        switch (b)
        {
            case JoyButton.A: Confirm(); break;
            case JoyButton.B or JoyButton.Start: Close(); break;
            case JoyButton.DpadLeft or JoyButton.DpadRight or JoyButton.DpadUp or JoyButton.DpadDown:
                var d = PadInput.Dir(b);
                Point(d.X, d.Y);
                break;
        }
    }

    private void ShowHint()
    {
        HudText.SetKeyHint(_hint, HudButton.PadKeys()
            ? "{Stick} or {D-pad}: choose  ·  {Ⓐ} open  ·  {Ⓑ} back to the game"
            : "{Arrows}: choose  ·  {Enter}, {click} or {tap}: open  ·  {Esc} back to the game");
        Layout(); // the rose's room follows the hint's
    }
}
