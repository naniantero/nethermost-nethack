using System;
using Godot;
using NetHack3D.Core;

namespace NetHack3D;

/// <summary>
/// The Main menu (the Hub's Main menu, pad Select): its choices one under another over the
/// blurred world, like the Hub's names: frameless, parchment at rest, gold with the Hub's mark when lit.
/// Resume, New game, Settings, Save and quit. ↑↓ (arrows, D-pad, stick) or the pointer move the highlight; Enter,
/// Space, A or a click picks; Esc, B, Start or a click beside the choices goes back to the game.
/// New game asks first, in the list's place: "Abandon this game?" over No (lit) and Yes; Esc, B or a click
/// beside goes back to the list on New game. Opening it sends nothing to the Core.
/// <para>
/// The title screen is this menu in its title mode (<see cref="OpenTitle"/>, start screen A, developer's pick
/// 2026-12-12): the logo above the choices, a darker vignette, the key hint at the foot, and no way back (Esc, B
/// and a click beside do nothing). With a save: Continue, New game, Settings, Quit; a fresh game has no New game
/// and starts on Start. Leaving it by Continue, Start, Yes to New game or Quit ends the title mode.
/// </para>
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

    // The title's labels, in place of Resume's and Save and quit's.
    private const string ContinueName = "Continue", StartName = "Start", TitleQuitName = "Quit";

    // The title's layout at the reference window (1280×800), scaled down with a shorter one (not below MinTitleScale).
    private const float TitleTop = 150f;     // the screen's top to the logo's letters (their em box)
    private const float TitleListGap = 76f;  // the logo's hairlines to the first choice
    private const float TitleHintFoot = 36f; // the key hint above the screen's foot
    private const float MinTitleScale = 0.5f;
    // Sideways (a short screen): the choices narrower (the title's longest is "New game"), the logo and they apart.
    private static readonly Vector2 SideChoiceSize = new(200, 56);
    private const int SideGap = HudTheme.SpaceXxl * 2;
    private const int SideMargin = HudTheme.SpaceXxl; // in from the safe area: the logo's swashes reach past its box
    private static readonly Vector2 VignetteCentre = new(0.5f, 0.42f); // a little above the middle, as the artboard
    private const float VignetteReach = 0.78f; // centre to rim, of the screen's height: past the bottom corners
    private const float VignetteCentreAlpha = 0.15f;
    private const float VignetteMidAt = 0.55f;
    private static readonly Color VignetteMid = HudTheme.ObsidianDeep with { A = 0.55f };
    private static readonly Color VignetteEdge = HudTheme.ObsidianDeep.Darkened(0.45f) with { A = 0.92f };

    // A choice's room: wide enough for "Save and quit" at TextTitle with the mark's hairline reaching past it,
    // tall enough for the line and the mark's glow and pip under it (the Hub's names are 88 with their icon).
    private static readonly Vector2 ChoiceSize = new(280, 56);
    private const float OpenTime = HudTheme.BlurInTime;

    /// <summary>Settings picked: Main closes the menu and opens Settings.</summary>
    public event Action? SettingsPicked;
    /// <summary>Save and quit (the title's Quit) picked: Main saves the game and closes the app.</summary>
    public event Action? Quit;
    /// <summary>New game picked and Yes answered: Main abandons this game (no save) and starts a new one.</summary>
    public event Action? NewGame;
    /// <summary>The menu closed back to the game (not on to Settings).</summary>
    public event Action? Closed;

    private readonly Control _root;
    private readonly ColorRect _blur;
    private readonly TextureRect _vignette;
    private readonly VBoxContainer _page;
    private readonly Control _top;
    private readonly TitleLogo _logo;
    private readonly Control _logoGap;
    private readonly BoxContainer _stage;
    private readonly Control _rest;
    private bool _side;
    private readonly VBoxContainer _col;
    private readonly Control _foot;
    private readonly VBoxContainer _list;
    private readonly Button[] _buttons = new Button[Choices.Length];
    private readonly VBoxContainer _ask;
    private readonly Button[] _answers = new Button[Answers.Length];
    private readonly RichTextLabel _hint;
    private bool _asking;
    private bool _title;
    private bool _saved;
    private int _hi;
    private Vector2I _stick; // the stick's direction last frame: it steps once per push
    private Tween? _openTween;

    public MainMenuView()
    {
        Layer = HudLayers.View;
        Visible = false;
        _root = new Control { MouseFilter = Control.MouseFilterEnum.Stop };
        _root.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
        AddChild(_root);
        _blur = HudTheme.Blur();
        _root.AddChild(_blur);
        _vignette = new TextureRect
        {
            Texture = new GradientTexture2D
            {
                Fill = GradientTexture2D.FillEnum.Radial,
                FillFrom = VignetteCentre,
                FillTo = VignetteCentre + new Vector2(0, VignetteReach), // an ellipse as the screen is wide
                Gradient = new Gradient
                {
                    Offsets = new[] { 0f, VignetteMidAt, 1f },
                    Colors = new[] { VignetteMid with { A = VignetteCentreAlpha }, VignetteMid, VignetteEdge },
                },
            },
            ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
            StretchMode = TextureRect.StretchModeEnum.Scale,
            MouseFilter = Control.MouseFilterEnum.Ignore,
            Visible = false,
        };
        _vignette.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
        _root.AddChild(_vignette);
        HudTheme.OnClickBeside(_root, Back); // a click beside the choices goes back to the game (or from the question to the list)
        _root.Resized += LayoutTitle;

        // A page down the screen: centred as the menu (equal room above and below), under the logo as the title. On a
        // short screen (a phone in landscape) the title's stage turns sideways: the logo on the left, the choices right.
        var page = _page = new VBoxContainer { MouseFilter = Control.MouseFilterEnum.Ignore };
        page.AddThemeConstantOverride("separation", 0);
        page.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
        _root.AddChild(page);
        _top = new Control { MouseFilter = Control.MouseFilterEnum.Ignore, SizeFlagsVertical = Control.SizeFlags.ExpandFill };
        page.AddChild(_top);
        _stage = new BoxContainer { Vertical = true, MouseFilter = Control.MouseFilterEnum.Ignore };
        page.AddChild(_stage);
        _logo = new TitleLogo { Visible = false, SizeFlagsHorizontal = Control.SizeFlags.ShrinkCenter };
        _stage.AddChild(_logo);
        _logoGap = new Control { MouseFilter = Control.MouseFilterEnum.Ignore, Visible = false };
        _stage.AddChild(_logoGap);
        var col = new VBoxContainer { MouseFilter = Control.MouseFilterEnum.Ignore, SizeFlagsHorizontal = Control.SizeFlags.ShrinkCenter };
        col.AddThemeConstantOverride("separation", HudTheme.SpaceXl);
        _stage.AddChild(_col = col);
        _rest = new Control { MouseFilter = Control.MouseFilterEnum.Ignore, SizeFlagsVertical = Control.SizeFlags.ExpandFill };
        page.AddChild(_rest);
        _foot = new Control { MouseFilter = Control.MouseFilterEnum.Ignore, Visible = false };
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
        HudText.Outline(question);
        question.CustomMinimumSize = new Vector2(0, ChoiceSize.Y);
        _ask.AddChild(question);
        for (int i = 0; i < Answers.Length; i++)
            _ask.AddChild(_answers[i] = MakeButton(Answers[i], i));

        _hint = HudText.KeyHint();
        col.AddChild(_hint);
        page.AddChild(_foot);
    }

    private Button MakeButton(string name, int at)
    {
        var b = HudButton.Bare(name, null, 0);
        b.Name = name;
        b.FocusMode = Control.FocusModeEnum.None; // the arrows and the stick move the highlight
        b.CustomMinimumSize = ChoiceSize;
        b.Alignment = HorizontalAlignment.Center;
        HudButton.OnPoint(b, () => Highlight(at), () => Pick(at));
        return b;
    }

    public override void _EnterTree() => HudButton.PadKeysChanged += ShowHint;

    public override void _ExitTree() => HudButton.PadKeysChanged -= ShowHint;

    public bool IsOpen() => Visible;

    /// <summary>It is the title screen (open, or hidden behind Settings opened from it), for tests.</summary>
    public bool IsTitle() => _title;

    /// <summary>The highlighted choice (New game while its question is up).</summary>
    public Choice Highlighted() => _asking ? Choice.NewGame : Choices[_hi].Choice;

    public Button ChoiceButton(Choice c) => _buttons[IndexOf(c)];

    /// <summary>The choices on show, top to bottom, for tests.</summary>
    /// <summary>The logo's rect on screen, for tests.</summary>
    public Rect2 LogoRect() => _logo.GetGlobalRect();

    public string[] ShownNames() => Array.ConvertAll(Array.FindAll(_buttons, b => b.Visible), b => b.Text);

    private static int IndexOf(Choice c) => Array.FindIndex(Choices, x => x.Choice == c);

    private static string NameOf(Choice c) => Choices[IndexOf(c)].Name;

    /// <summary>New game's question ("Abandon this game?") is up in the list's place.</summary>
    public bool Asking() => _asking;

    /// <summary>While asking: Yes is lit (else No).</summary>
    public bool YesLit() => _asking && _hi == AnswerYes;

    private Button[] Current => _asking ? _answers : _buttons;

    /// <summary>
    /// Opens the title screen, on Continue (`saved`: the Core restored a save) or Start (a fresh game, without New game),
    /// the world blurring in behind the logo.
    /// </summary>
    public void OpenTitle(bool saved)
    {
        _title = true;
        _saved = saved;
        ShowMode();
        Open();
    }

    /// <summary>Back to the menu's own labels and layout: the title is gone for this run.</summary>
    private void LeaveTitle()
    {
        if (!_title)
            return;
        _title = false;
        ShowMode();
    }

    private void ShowMode()
    {
        _buttons[IndexOf(Choice.Resume)].Text = !_title ? NameOf(Choice.Resume) : _saved ? ContinueName : StartName;
        _buttons[IndexOf(Choice.Quit)].Text = _title ? TitleQuitName : NameOf(Choice.Quit);
        _buttons[IndexOf(Choice.NewGame)].Visible = !_title || _saved;
        _logo.Visible = _title;
        _logoGap.Visible = _title;
        _vignette.Visible = _title;
        _foot.Visible = _title;
        _top.SizeFlagsVertical = _title ? Control.SizeFlags.Fill : Control.SizeFlags.ExpandFill;
        // The key hint: under the choices in the menu, at the screen's foot on the title.
        _hint.Reparent(_title ? _page : _col);
        if (_title)
            _page.MoveChild(_hint, _foot.GetIndex());
        if (!_title)
            SetSide(false);
        ShowHint(); // lays the title out too, the hint's room known
    }

    /// <summary>The title's stage sideways (`side`: the logo left, the choices right) or down the screen.</summary>
    private void SetSide(bool side)
    {
        _side = side;
        _stage.Vertical = !side;
        _stage.AddThemeConstantOverride("separation", side ? SideGap : 0);
        _stage.SizeFlagsVertical = side ? Control.SizeFlags.ExpandFill : Control.SizeFlags.Fill;
        _rest.Visible = !side;
        _logoGap.Visible = _title && !side;
        // Sideways each takes its half and stands centred in it; down the screen each is centred across it.
        var across = side ? Control.SizeFlags.Expand | Control.SizeFlags.ShrinkCenter : Control.SizeFlags.ShrinkCenter;
        var down = side ? Control.SizeFlags.ShrinkCenter : Control.SizeFlags.Fill;
        foreach (var c in new Control[] { _logo, _col })
        {
            c.SizeFlagsHorizontal = across;
            c.SizeFlagsVertical = down;
        }
        foreach (var b in _buttons)
            b.CustomMinimumSize = side ? SideChoiceSize : ChoiceSize;
        var i = WindowFit.Insets();
        _page.OffsetLeft = side ? i.Left + SideMargin : 0;
        _page.OffsetRight = side ? -(i.Right + SideMargin) : 0;
    }

    /// <summary>
    /// The title's room above the logo, under its hairlines and below the hint, and the logo's size, for the screen's
    /// height. Where the page doesn't fit (a short phone, the hint shown for a pad), the room above goes first, then
    /// the gaps shrink together; the hint stays clear of the safe area's foot.
    /// </summary>
    private void LayoutTitle()
    {
        if (!_title)
            return;
        float h = _root.Size.Y;
        float k = Mathf.Clamp(h / WindowFit.Reference.Y, MinTitleScale, 1f);
        SetSide(HudTheme.Compact(_root.Size));
        if (_side)
        {
            LayoutSide(h, k);
            return;
        }
        _logo.SetLogoSize(Mathf.RoundToInt(TitleLogo.FullSize * k));
        float gap = TitleListGap * k, foot = TitleHintFoot * k, inset = WindowFit.Insets().Bottom;
        float fixedPart = _logo.GetCombinedMinimumSize().Y + _col.GetCombinedMinimumSize().Y + (_hint.Visible ? _hint.GetCombinedMinimumSize().Y : 0) + inset;
        float spare = Mathf.Max(0, h - fixedPart);
        float shrink = Mathf.Min(1f, spare / (gap + foot));
        _logoGap.CustomMinimumSize = new Vector2(0, Mathf.Round(gap * shrink));
        _foot.CustomMinimumSize = new Vector2(0, Mathf.Round(foot * shrink + inset));
        // The logo's em box TitleTop from the top, as the artboard; less where the page doesn't fit.
        float left = spare - _logoGap.CustomMinimumSize.Y - (_foot.CustomMinimumSize.Y - inset);
        _top.CustomMinimumSize = new Vector2(0, Mathf.Clamp(TitleTop * k - _logo.LineAbove(), 0, Mathf.Max(0, left / 2)));
    }

    /// <summary>
    /// The sideways title: the logo as big as the room beside the choices lets it be (not over FullSize), the stage
    /// filling the height between the top and the hint.
    /// </summary>
    private void LayoutSide(float h, float k)
    {
        var i = WindowFit.Insets();
        float room = _root.Size.X - i.Left - i.Right - 2 * SideMargin - SideChoiceSize.X - SideGap;
        _logo.SetLogoSize(TitleLogo.FullSize);
        float wide = _logo.GetCombinedMinimumSize().X;
        _logo.SetLogoSize(Mathf.Clamp(Mathf.FloorToInt(TitleLogo.FullSize * room / wide), 1, TitleLogo.FullSize));
        _logoGap.CustomMinimumSize = Vector2.Zero;
        _top.CustomMinimumSize = new Vector2(0, i.Top);
        _foot.CustomMinimumSize = new Vector2(0, Mathf.Round(TitleHintFoot * k + i.Bottom));
    }

    /// <summary>
    /// Opens on Resume, the world blurring in; `on` lights another choice (back from Settings, on Settings),
    /// and `fade` false shows the blur at once (it was already there).
    /// </summary>
    public void Open(Choice on = Choice.Resume, bool fade = true)
    {
        Visible = true;
        _stick = Vector2I.Zero;
        ShowList();
        Highlight(IndexOf(on), force: true);
        ShowHint();
        _openTween?.Kill();
        _openTween = CreateTween().SetParallel().SetEase(Tween.EaseType.Out).SetTrans(Tween.TransitionType.Cubic);
        HudTheme.FadeBlur(_blur, _openTween, fade ? 0f : 1f);
        foreach (var c in new CanvasItem[] { _list, _logo, _vignette, _hint })
        {
            c.Modulate = new Color(1, 1, 1, fade ? 0 : 1);
            if (fade)
                _openTween.TweenProperty(c, "modulate:a", 1f, OpenTime);
        }
    }

    /// <summary>Back to the game.</summary>
    public void Close()
    {
        if (!Visible)
            return;
        Visible = false;
        ShowList();
        LeaveTitle();
        Closed?.Invoke();
    }

    /// <summary>Esc, B, a click beside: from the question back to the list (on New game), else back to the game (not from the title).</summary>
    public void Back()
    {
        if (!_asking)
        {
            if (!_title)
                Close();
            return;
        }
        ShowList();
        Highlight(IndexOf(Choice.NewGame), force: true);
    }

    /// <summary>Hides it without sending Closed: on the way to Settings, a new game, or Save and quit.</summary>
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

    /// <summary>The next (+1) or previous (-1) choice on show; it doesn't wrap.</summary>
    public void Step(int d)
    {
        var bs = Current;
        for (int i = _hi + d; i >= 0 && i < bs.Length; i += d)
            if (bs[i].Visible)
            {
                Highlight(i);
                return;
            }
    }

    /// <summary>The stick, every frame: one step per push.</summary>
    public void Stick(Vector2 v)
    {
        int d = PadDirection.Step4(v.X, v.Y, tieToY: false).Dy;
        var now = new Vector2I(0, d);
        if (now != _stick && d != 0)
            Step(d);
        _stick = now;
    }

    /// <summary>A key while open; always taken. ↑↓ (and Tab) move, Enter/Space pick, Esc goes back (not from the title).</summary>
    public void Key(InputEventKey k)
    {
        switch (k.Keycode)
        {
            case Godot.Key.Up: Step(-1); break;
            case Godot.Key.Down: Step(1); break;
            case Godot.Key.Tab: Step(k.ShiftPressed ? -1 : 1); break;
            case var key when PadInput.IsAccept(key): Confirm(); break;
            case Godot.Key.Escape: Back(); break;
        }
    }

    /// <summary>
    /// A pad button while open; always taken. A picks, B goes back, Start or Select (which opened it) closes, the D-pad
    /// moves. On the title Start continues the game (or starts it) and Select does nothing.
    /// </summary>
    public void PadButton(JoyButton b)
    {
        switch (b)
        {
            case JoyButton.A: Confirm(); break;
            case JoyButton.B: Back(); break;
            case JoyButton.Start when !_asking || !_title: Close(); break;
            case JoyButton.Back when !_title: Close(); break;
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
            {
                LeaveTitle();
                NewGame?.Invoke();
            }
            else
                Back();
            return;
        }
        switch (Choices[i].Choice)
        {
            case Choice.Resume: Close(); break;
            case Choice.NewGame: Ask(); break;
            case Choice.Settings: SettingsPicked?.Invoke(); break;
            case Choice.Quit:
                LeaveTitle();
                Quit?.Invoke();
                break;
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
        bool pad = HudButton.PadKeys();
        string hint = pad ? "{Stick} or {D-pad}: choose  ·  {Ⓐ} pick" : "{Arrows}: choose  ·  {Enter}, {click} or {tap}: pick";
        if (_asking || !_title) // the title has no way back
            hint += pad ? "  ·  {Ⓑ} " + back : "  ·  {Esc} " + back;
        HudText.SetKeyHint(_hint, hint);
        LayoutTitle();
    }
}
