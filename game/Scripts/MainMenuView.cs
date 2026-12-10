using System;
using Godot;

namespace NetHack3D;

/// <summary>
/// The Main menu (the Hub's Main menu, pad Select): its choices one under another over the
/// blurred world, like the Hub's names: frameless, parchment at rest, gold with the Hub's mark when lit.
/// Resume, New game, Settings, Save and quit. ↑↓ (arrows, D-pad, stick) or the pointer move the highlight; Enter,
/// Space, A or a click picks; Esc, B, Start or a click beside the choices goes back to the game.
/// New game asks first, in the list's place: "Abandon this game?" over No (lit) and Yes; Esc, B or a click
/// beside goes back to the list on New game. Opening it sends nothing to the Core.
/// </summary>
public partial class MainMenuView : CanvasLayer
{
    public enum Choice { Resume, NewGame, Settings, Quit }

    private static readonly (Choice Choice, string Name)[] Choices =
    {
        (Choice.Resume, "Resume"),
        (Choice.NewGame, "New game"),
        (Choice.Settings, "Settings"),
        (Choice.Quit, "Save and quit"),
    };

    // New game's question: No first and lit, so Enter twice doesn't throw a game away.
    private static readonly string[] Answers = { "No", "Yes" };
    private const int AnswerYes = 1;

    // A choice's room: wide enough for "Save and quit" at TextTitle with the mark's hairline reaching past it,
    // tall enough for the line and the mark's glow and pip under it (the Hub's names are 88 with their icon).
    private static readonly Vector2 ChoiceSize = new(280, 56);
    private const float OpenTime = 0.22f;

    /// <summary>Settings picked: Main closes the menu and opens Settings.</summary>
    public event Action? SettingsPicked;
    /// <summary>Save and quit picked: Main saves the game and closes the app.</summary>
    public event Action? Quit;
    /// <summary>New game picked and Yes answered: Main abandons this game (no save) and starts a new one.</summary>
    public event Action? NewGame;
    /// <summary>The menu closed back to the game (not on to Settings).</summary>
    public event Action? Closed;

    private readonly Control _root;
    private readonly ShaderMaterial _blur;
    private readonly VBoxContainer _list;
    private readonly Button[] _buttons = new Button[Choices.Length];
    private readonly VBoxContainer _ask;
    private readonly Button[] _answers = new Button[Answers.Length];
    private readonly RichTextLabel _hint;
    private bool _asking;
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
                Back(); // a click beside the choices goes back to the game (or from the question to the list)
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
            _list.AddChild(_buttons[i] = MakeButton(Choices[i].Name, i));

        _ask = new VBoxContainer { MouseFilter = Control.MouseFilterEnum.Stop, Visible = false };
        _ask.AddThemeConstantOverride("separation", HudTheme.SpaceS);
        col.AddChild(_ask);
        var question = HudText.Make(TextRole.Title, "Abandon this game?");
        question.HorizontalAlignment = HorizontalAlignment.Center;
        question.AddThemeConstantOverride("outline_size", HudTheme.OverViewOutline);
        question.AddThemeColorOverride("font_outline_color", HudTheme.OverViewOutlineColor);
        question.CustomMinimumSize = new Vector2(0, ChoiceSize.Y);
        _ask.AddChild(question);
        for (int i = 0; i < Answers.Length; i++)
            _ask.AddChild(_answers[i] = MakeButton(Answers[i], i));
        col.MoveChild(_ask, _list.GetIndex() + 1);

        _hint = HudText.KeyHint();
        col.AddChild(_hint);
    }

    private Button MakeButton(string name, int at)
    {
        var b = HudButton.Bare(name, null, 0);
        b.Name = name;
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
        return b;
    }

    public override void _EnterTree() => HudButton.PadKeysChanged += ShowHint;

    public override void _ExitTree() => HudButton.PadKeysChanged -= ShowHint;

    public bool IsOpen() => Visible;

    /// <summary>The highlighted choice (New game while its question is up).</summary>
    public Choice Highlighted() => _asking ? Choice.NewGame : Choices[_hi].Choice;

    public Button ChoiceButton(Choice c) => _buttons[Array.FindIndex(Choices, x => x.Choice == c)];

    /// <summary>New game's question ("Abandon this game?") is up in the list's place.</summary>
    public bool Asking() => _asking;

    /// <summary>While asking: Yes is lit (else No).</summary>
    public bool YesLit() => _asking && _hi == AnswerYes;

    public Button AnswerButton(bool yes) => _answers[yes ? AnswerYes : 0];

    private Button[] Current => _asking ? _answers : _buttons;

    /// <summary>
    /// Opens on Resume, the world blurring in; `on` lights another choice (back from Settings, on Settings),
    /// and `fade` false shows the blur at once (it was already there).
    /// </summary>
    public void Open(Choice on = Choice.Resume, bool fade = true)
    {
        Visible = true;
        _stick = Vector2I.Zero;
        ShowList();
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
        ShowList();
        Closed?.Invoke();
    }

    /// <summary>Esc, B, a click beside: from the question back to the list (on New game), else back to the game.</summary>
    public void Back()
    {
        if (!_asking)
        {
            Close();
            return;
        }
        ShowList();
        Highlight(Array.FindIndex(Choices, x => x.Choice == Choice.NewGame), force: true);
    }

    /// <summary>Hides it on the way to Settings (or a new game): Closed isn't sent.</summary>
    public void HideForSettings()
    {
        Visible = false;
        ShowList();
    }

    private void ShowList()
    {
        _asking = false;
        _list.Visible = true;
        _ask.Visible = false;
        ShowHint();
    }

    private void Ask()
    {
        _asking = true;
        _list.Visible = false;
        _ask.Visible = true;
        _stick = Vector2I.Zero;
        Highlight(0, force: true); // No
        ShowHint();
    }

    /// <summary>A or Enter: picks the highlighted choice.</summary>
    public void Confirm() => Pick(_hi);

    /// <summary>The next (+1) or previous (-1) choice; it doesn't wrap.</summary>
    public void Step(int d) => Highlight(Mathf.Clamp(_hi + d, 0, Current.Length - 1));

    /// <summary>The stick, every frame: one step per push.</summary>
    public void Stick(Vector2 v)
    {
        int d = Mathf.Abs(v.Y) > Mathf.Abs(v.X) ? Mathf.Sign(v.Y) : 0;
        var now = new Vector2I(0, d);
        if (now != _stick && d != 0)
            Step(d);
        _stick = now;
    }

    /// <summary>A key while open; always taken. ↑↓ (and Tab) move, Enter/Space pick, Esc goes back.</summary>
    public void Key(InputEventKey k)
    {
        switch (k.Keycode)
        {
            case Godot.Key.Up: Step(-1); break;
            case Godot.Key.Down: Step(1); break;
            case Godot.Key.Tab: Step(k.ShiftPressed ? -1 : 1); break;
            case Godot.Key.Enter or Godot.Key.KpEnter or Godot.Key.Space: Confirm(); break;
            case Godot.Key.Escape: Back(); break;
        }
    }

    /// <summary>A pad button while open; always taken. A picks, B goes back, Start or Select (which opened it) closes, the D-pad moves.</summary>
    public void PadButton(JoyButton b)
    {
        switch (b)
        {
            case JoyButton.A: Confirm(); break;
            case JoyButton.B: Back(); break;
            case JoyButton.Start or JoyButton.Back: Close(); break;
            case JoyButton.DpadUp: Step(-1); break;
            case JoyButton.DpadDown: Step(1); break;
        }
    }

    private void Pick(int i)
    {
        _hi = i;
        if (_asking)
        {
            if (i == AnswerYes)
                NewGame?.Invoke();
            else
                Back();
            return;
        }
        switch (Choices[i].Choice)
        {
            case Choice.Resume: Close(); break;
            case Choice.NewGame: Ask(); break;
            case Choice.Settings: SettingsPicked?.Invoke(); break;
            case Choice.Quit: Quit?.Invoke(); break;
        }
    }

    private void Highlight(int i, bool force = false)
    {
        if (i == _hi && !force)
            return;
        _hi = i;
        var bs = Current;
        for (int k = 0; k < bs.Length; k++)
        {
            HudButton.SetBareLit(bs[k], k == i);
            HudButton.ShowMark(bs[k], k == i, centred: true);
        }
    }

    private void ShowHint()
    {
        string back = _asking ? "back" : "back to the game";
        HudText.SetKeyHint(_hint, HudButton.PadKeys()
            ? "{Stick} or {D-pad}: choose  ·  {Ⓐ} pick  ·  {Ⓑ} " + back
            : "{Arrows}: choose  ·  {Enter}, {click} or {tap}: pick  ·  {Esc} " + back);
    }
}
