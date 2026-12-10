using System.Collections.Generic;
using Godot;
using NetHack3D.Core;

namespace NetHack3D;

/// <summary>
/// The Hub (pad Start, Tab, the Hub button): a compass rose over the blurred world, Items west, Spells
/// east, Character north, Map south, each an icon over its name at the rose's point, no frame. A
/// direction (stick, D-pad, arrows) or the pointer over a point or name only moves the highlight: the
/// point lights and reaches out, a glow wakes behind the name. A or Enter opens the highlighted view; a
/// click or tap on a point or name opens it at once; a click elsewhere, Esc, B or Tab closes. Opening it
/// sends nothing to the Core.
/// </summary>
public partial class HubView : CanvasLayer
{
    /// <summary>The cardinal point's tip from the rose's centre, at a window 800 px tall or more.</summary>
    public const float RoseRadius = 170;
    /// <summary>A name's room: icon over text.</summary>
    public static readonly Vector2 ChoiceSize = new(140, 88); // a 40 px icon, SpaceS, a TextTitle line (measured 86)
    private const float NameGap = HudTheme.SpaceL; // a point's tip to its name
    private const int IconSize = 40;
    private const float MinRadius = 60;
    private const float GlowRoom = 48; // the stage reaches past the names for the glow behind them; not in the layout's height
    private const float OpenTime = 0.22f;
    private const float LightTime = 0.14f;

    private static readonly System.Collections.Generic.Dictionary<HubTab, (string Icon, int Point)> Looks = new()
    {
        [HubTab.Character] = ("cmd_attributes", 0),
        [HubTab.Spells] = ("cmd_cast", 1),
        [HubTab.Map] = ("cmd_overview", 2),
        [HubTab.Items] = ("cmd_inventory", 3),
    };

    private static readonly Shader BlurShader = GD.Load<Shader>("res://Shaders/hud_blur.gdshader");
    private static readonly Shader RoseShader = GD.Load<Shader>("res://Shaders/hud_compass.gdshader");

    /// <summary>A view picked: Main opens it and closes the Hub.</summary>
    public event System.Action<HubTab>? Picked;

    private readonly Control _root;
    private readonly ShaderMaterial _blur;
    private readonly Control _holder;
    private readonly Control _stage;
    private readonly ShaderMaterial _rose;
    private readonly ColorRect _roseRect;
    private readonly System.Collections.Generic.Dictionary<HubTab, Button> _choices = new();
    private readonly Label _hint;
    private HubTab _hi = HubTab.Items;
    private float _r = RoseRadius;
    private HubTab? _pressedOn;
    private Vector4 _lit;
    private Tween? _openTween;
    private Tween? _litTween;

    public HubView()
    {
        Layer = 6; // with the views, under getpos, text input and history
        Visible = false;
        _root = new Control { MouseFilter = Control.MouseFilterEnum.Stop };
        _root.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
        AddChild(_root);
        _blur = new ShaderMaterial { Shader = BlurShader };
        var backdrop = new ColorRect { Material = _blur, MouseFilter = Control.MouseFilterEnum.Ignore };
        backdrop.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
        _root.AddChild(backdrop);
        _root.GuiInput += e =>
        {
            if (e is InputEventMouseButton { Pressed: true, ButtonIndex: MouseButton.Left })
                Close(); // a click beside the compass goes back to the game
        };

        var centre = new CenterContainer { MouseFilter = Control.MouseFilterEnum.Ignore };
        centre.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
        _root.AddChild(centre);
        var col = new VBoxContainer { MouseFilter = Control.MouseFilterEnum.Ignore };
        col.AddThemeConstantOverride("separation", HudTheme.SpaceXl);
        centre.AddChild(col);

        // The stage turns and scales as the Hub opens: a container would reset that, so it sits in a holder.
        _holder = new Control { MouseFilter = Control.MouseFilterEnum.Ignore };
        col.AddChild(_holder);
        _stage = new Control { MouseFilter = Control.MouseFilterEnum.Pass };
        _holder.AddChild(_stage);
        _rose = new ShaderMaterial { Shader = RoseShader };
        _rose.SetShaderParameter("bronze_bright", HudTheme.BronzeBright);
        _rose.SetShaderParameter("bronze_mid", HudTheme.BronzeMid);
        _rose.SetShaderParameter("bronze_dark", HudTheme.BronzeDark);
        _rose.SetShaderParameter("gold", HudTheme.GoldAccent);
        _rose.SetShaderParameter("hover_gold", HudTheme.HoverGold);
        _rose.SetShaderParameter("obsidian", HudTheme.ObsidianDeep);
        var rose = new ColorRect { Material = _rose, MouseFilter = Control.MouseFilterEnum.Stop };
        rose.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
        _roseRect = rose;
        rose.GuiInput += RoseInput;
        _stage.AddChild(rose);
        foreach (var t in Looks.Keys)
            _stage.AddChild(Choice(t));

        _hint = HudText.Make(TextRole.Hint);
        _hint.HorizontalAlignment = HorizontalAlignment.Center;
        col.AddChild(_hint);
        _root.Resized += Layout;
        Layout();
    }

    public override void _EnterTree() => HudButton.PadKeysChanged += ShowHint;

    public override void _ExitTree() => HudButton.PadKeysChanged -= ShowHint;

    /// <summary>The rose's size: RoseRadius, or what is left in a short window once the names, the hint and the edges have their room.</summary>
    private float Radius()
    {
        float hint = _hint.GetCombinedMinimumSize().Y;
        float left = _root.Size.Y - 2 * HudTheme.Edge - HudTheme.SpaceXl - hint - 2 * (NameGap + ChoiceSize.Y);
        return Mathf.Clamp(left / 2, MinRadius, RoseRadius);
    }

    /// <summary>Sizes the stage round the rose and sets each name beyond its point.</summary>
    private void Layout()
    {
        float r = _r = Radius();
        var reach = new Vector2(r + NameGap + ChoiceSize.X, r + NameGap + ChoiceSize.Y);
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
            Vector2 at = dir * (r + NameGap) + dir * (k % 2 == 0 ? ChoiceSize.Y : ChoiceSize.X) / 2;
            labs[k] = at;
            b.Position = half + at - ChoiceSize / 2;
            b.Size = ChoiceSize;
        }
        _rose.SetShaderParameter("size", half * 2);
        _rose.SetShaderParameter("rose_r", r);
        _rose.SetShaderParameter("lab_n", labs[0]);
        _rose.SetShaderParameter("lab_e", labs[1]);
        _rose.SetShaderParameter("lab_s", labs[2]);
        _rose.SetShaderParameter("lab_w", labs[3]);
    }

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
        HubTab? t = len < 0.12f * _r || len > 1.1f * _r ? null : HubNav.At(v.X, v.Y);
        _roseRect.MouseDefaultCursorShape =
            t == null ? Control.CursorShape.Arrow : Control.CursorShape.PointingHand;
        switch (e)
        {
            case InputEventMouseMotion when t is HubTab over:
                Point(over);
                break;
            case InputEventMouseButton { ButtonIndex: MouseButton.Left, Pressed: true }:
                _pressedOn = t;
                if (len > 1.1f * _r)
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
        var b = HudButton.Bare(ViewTabs.Names[t], HudTheme.LoadIcon(Looks[t].Icon, IconSize), IconSize);
        b.FocusMode = Control.FocusModeEnum.None; // the stick and arrows move the highlight
        b.Name = ViewTabs.Names[t];
        b.Pressed += () => Pick(t);
        b.MouseEntered += () => Point(t);
        b.GuiInput += e =>
        {
            if (e is InputEventMouseMotion)
                Point(t); // after the keys moved away, the pointer still shows what a click opens
        };
        _choices[t] = b;
        return b;
    }

    public bool IsOpen() => Visible;

    public HubTab Highlighted() => _hi;

    public Button ChoiceButton(HubTab t) => _choices[t];

    public void Open()
    {
        Visible = true;
        Layout();
        _lit = Vector4.Zero;
        Highlight(_hi);
        ShowHint();
        // The world blurs in, the rose turns into place.
        _openTween?.Kill();
        _openTween = CreateTween().SetParallel().SetEase(Tween.EaseType.Out).SetTrans(Tween.TransitionType.Cubic);
        _openTween.TweenMethod(Callable.From<float>(a => _blur.SetShaderParameter("amount", a)), 0f, 1f, OpenTime);
        _openTween.TweenMethod(Callable.From<float>(a => _rose.SetShaderParameter("spin", a)), -0.5f, 0f, OpenTime * 1.6f)
            .SetTrans(Tween.TransitionType.Back);
        _stage.Modulate = new Color(1, 1, 1, 0);
        _stage.Scale = new Vector2(0.94f, 0.94f);
        _openTween.TweenProperty(_stage, "modulate:a", 1f, OpenTime);
        _openTween.TweenProperty(_stage, "scale", Vector2.One, OpenTime * 1.6f).SetTrans(Tween.TransitionType.Back);
    }

    public void Close() => Visible = false;

    /// <summary>A stick, D-pad or arrow direction: highlights the view that way (screen y down).</summary>
    public void Point(float x, float y)
    {
        if (HubNav.At(x, y) is HubTab t)
            Highlight(t);
    }

    /// <summary>A or Enter: opens the highlighted view.</summary>
    public void Confirm() => Pick(_hi);

    private void Pick(HubTab t)
    {
        _hi = t;
        Picked?.Invoke(t);
    }

    private void Highlight(HubTab t)
    {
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

    /// <summary>A key while the Hub is open: arrows highlight, Enter opens, Esc or Tab closes.</summary>
    public void Key(InputEventKey k)
    {
        switch (k.Keycode)
        {
            case Godot.Key.Left: Point(-1, 0); break;
            case Godot.Key.Right: Point(1, 0); break;
            case Godot.Key.Up: Point(0, -1); break;
            case Godot.Key.Down: Point(0, 1); break;
            case Godot.Key.Enter or Godot.Key.KpEnter or Godot.Key.Space: Confirm(); break;
            case Godot.Key.Escape or Godot.Key.Tab: Close(); break;
        }
    }

    /// <summary>A pad button while the Hub is open: A opens, B or Start closes; the D-pad highlights.</summary>
    public void PadButton(JoyButton b)
    {
        switch (b)
        {
            case JoyButton.A: Confirm(); break;
            case JoyButton.B or JoyButton.Start: Close(); break;
            case JoyButton.DpadLeft: Point(-1, 0); break;
            case JoyButton.DpadRight: Point(1, 0); break;
            case JoyButton.DpadUp: Point(0, -1); break;
            case JoyButton.DpadDown: Point(0, 1); break;
        }
    }

    private void ShowHint() => _hint.Text = HudButton.PadKeys()
        ? "Stick or D-pad: choose  ·  Ⓐ open  ·  Ⓑ back to the game"
        : "Arrows: choose  ·  Enter, click or tap: open  ·  Esc or Tab: back to the game";
}
