using System;
using Godot;

namespace NetHack3D;

/// <summary>
/// The Main menu (the Hub's Main menu, pad Select, the ≡ button): its choices one under another over the
/// blurred world, like the Hub's names: frameless, parchment at rest, gold with the Hub's mark when lit.
/// Resume, Settings, Save and quit. ↑↓ (arrows, D-pad, stick) or the pointer move the highlight; Enter,
/// Space, A or a click picks; Esc, B, Start or a click beside the choices goes back to the game.
/// Opening it sends nothing to the Core.
/// </summary>
public partial class MainMenuView : CanvasLayer
{
    public enum Choice { Resume, Settings, Quit }

    private static readonly (Choice Choice, string Name)[] Choices =
    {
        (Choice.Resume, "Resume"),
        (Choice.Settings, "Settings"),
        (Choice.Quit, "Save and quit"),
    };

    // A choice's room: wide enough for "Save and quit" at TextTitle with the mark's hairline reaching past it,
    // tall enough for the line and the mark's glow and pip under it (the Hub's names are 88 with their icon).
    private static readonly Vector2 ChoiceSize = new(280, 56);
    private const float OpenTime = 0.22f;

    /// <summary>Settings picked: Main closes the menu and opens Settings.</summary>
    public event Action? SettingsPicked;
    /// <summary>Save and quit picked: Main saves the game and closes the app.</summary>
    public event Action? Quit;
    /// <summary>The menu closed back to the game (not on to Settings).</summary>
    public event Action? Closed;

    private readonly Control _root;
    private readonly ShaderMaterial _blur;
    private readonly VBoxContainer _list;
    private readonly Button[] _buttons = new Button[Choices.Length];
    private readonly RichTextLabel _hint;
    private int _hi;
    private Vector2I _stick; // the stick's direction last frame: it steps once per push
    private Tween? _openTween;

    public MainMenuView()
    {
        Layer = 6; // with the Hub and its views, under getpos, text input and history
        Visible = false;
        _root = new Control { MouseFilter = Control.MouseFilterEnum.Stop };
        _root.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
        AddChild(_root);
        var backdrop = HudTheme.Blur();
        _blur = (ShaderMaterial)backdrop.Material;
        _root.AddChild(backdrop);
        _root.GuiInput += e =>
        {
            if (e is InputEventMouseButton { Pressed: true, ButtonIndex: MouseButton.Left })
                Close(); // a click beside the choices goes back to the game
        };

        var centre = new CenterContainer { MouseFilter = Control.MouseFilterEnum.Ignore };
        centre.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
        _root.AddChild(centre);
        var col = new VBoxContainer { MouseFilter = Control.MouseFilterEnum.Ignore };
        col.AddThemeConstantOverride("separation", HudTheme.SpaceXl);
        centre.AddChild(col);
        _list = new VBoxContainer { MouseFilter = Control.MouseFilterEnum.Stop }; // a press between choices doesn't close
        _list.AddThemeConstantOverride("separation", HudTheme.SpaceS);
        col.AddChild(_list);
        for (int i = 0; i < Choices.Length; i++)
        {
            int at = i;
            var b = HudButton.Bare(Choices[i].Name, null, 0);
            b.Name = Choices[i].Name;
            b.FocusMode = Control.FocusModeEnum.None; // the arrows and the stick move the highlight
            b.CustomMinimumSize = ChoiceSize;
            b.Alignment = HorizontalAlignment.Center;
            b.Pressed += () => Pick(at);
            b.MouseEntered += () => Highlight(at);
            b.GuiInput += e =>
            {
                if (e is InputEventMouseMotion)
                    Highlight(at); // after the keys moved away, the pointer still shows what a click picks
            };
            _buttons[i] = b;
            _list.AddChild(b);
        }
        _hint = HudText.KeyHint();
        col.AddChild(_hint);
    }

    public override void _EnterTree() => HudButton.PadKeysChanged += ShowHint;

    public override void _ExitTree() => HudButton.PadKeysChanged -= ShowHint;

    public bool IsOpen() => Visible;

    /// <summary>The highlighted choice.</summary>
    public Choice Highlighted() => Choices[_hi].Choice;

    public Button ChoiceButton(Choice c) => _buttons[Array.FindIndex(Choices, x => x.Choice == c)];

    /// <summary>
    /// Opens on Resume, the world blurring in; `on` lights another choice (back from Settings, on Settings),
    /// and `fade` false shows the blur at once (it was already there).
    /// </summary>
    public void Open(Choice on = Choice.Resume, bool fade = true)
    {
        Visible = true;
        _stick = Vector2I.Zero;
        Highlight(Array.FindIndex(Choices, x => x.Choice == on), force: true);
        ShowHint();
        _openTween?.Kill();
        _openTween = CreateTween().SetParallel().SetEase(Tween.EaseType.Out).SetTrans(Tween.TransitionType.Cubic);
        _openTween.TweenMethod(Callable.From<float>(a => _blur.SetShaderParameter("amount", a)), fade ? 0f : 1f, 1f, OpenTime);
        _list.Modulate = new Color(1, 1, 1, fade ? 0 : 1);
        if (fade)
            _openTween.TweenProperty(_list, "modulate:a", 1f, OpenTime);
    }

    /// <summary>Back to the game.</summary>
    public void Close()
    {
        if (!Visible)
            return;
        Visible = false;
        Closed?.Invoke();
    }

    /// <summary>Hides it on the way to Settings: Closed isn't sent.</summary>
    public void HideForSettings() => Visible = false;

    /// <summary>A or Enter: picks the highlighted choice.</summary>
    public void Confirm() => Pick(_hi);

    /// <summary>The next (+1) or previous (-1) choice; it doesn't wrap.</summary>
    public void Step(int d) => Highlight(Mathf.Clamp(_hi + d, 0, Choices.Length - 1));

    /// <summary>The stick, every frame: one step per push.</summary>
    public void Stick(Vector2 v)
    {
        int d = Mathf.Abs(v.Y) > Mathf.Abs(v.X) ? Mathf.Sign(v.Y) : 0;
        var now = new Vector2I(0, d);
        if (now != _stick && d != 0)
            Step(d);
        _stick = now;
    }

    /// <summary>A key while open; always taken. ↑↓ (and Tab) move, Enter/Space pick, Esc closes.</summary>
    public void Key(InputEventKey k)
    {
        switch (k.Keycode)
        {
            case Godot.Key.Up: Step(-1); break;
            case Godot.Key.Down: Step(1); break;
            case Godot.Key.Tab: Step(k.ShiftPressed ? -1 : 1); break;
            case Godot.Key.Enter or Godot.Key.KpEnter or Godot.Key.Space: Confirm(); break;
            case Godot.Key.Escape: Close(); break;
        }
    }

    /// <summary>A pad button while open; always taken. A picks, B, Start or Select (which opened it) closes, the D-pad moves.</summary>
    public void PadButton(JoyButton b)
    {
        switch (b)
        {
            case JoyButton.A: Confirm(); break;
            case JoyButton.B or JoyButton.Start or JoyButton.Back: Close(); break;
            case JoyButton.DpadUp: Step(-1); break;
            case JoyButton.DpadDown: Step(1); break;
        }
    }

    private void Pick(int i)
    {
        _hi = i;
        switch (Choices[i].Choice)
        {
            case Choice.Resume: Close(); break;
            case Choice.Settings: SettingsPicked?.Invoke(); break;
            case Choice.Quit: Quit?.Invoke(); break;
        }
    }

    private void Highlight(int i, bool force = false)
    {
        if (i == _hi && !force)
            return;
        _hi = i;
        for (int k = 0; k < _buttons.Length; k++)
        {
            HudButton.SetBareLit(_buttons[k], k == i);
            HudButton.ShowMark(_buttons[k], k == i, centred: true);
        }
    }

    private void ShowHint() => HudText.SetKeyHint(_hint, HudButton.PadKeys()
        ? "{Stick} or {D-pad}: choose  ·  {Ⓐ} pick  ·  {Ⓑ} back to the game"
        : "{Arrows}: choose  ·  {Enter}, {click} or {tap}: pick  ·  {Esc} back to the game");
}
