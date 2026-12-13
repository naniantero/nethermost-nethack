using System;
using Godot;
using NetHack3D.Core;

namespace NetHack3D;

/// <summary>
/// The Core's text questions in a centred bronze box over a dimmed view:
/// getlin gets a text field under its question, get_ext_cmd a `#` field with
/// the matching commands listed under it. Enter answers (for `#`, the
/// highlighted command), Tab completes, Up/Down move the highlight, Esc
/// cancels. A click on a listed command runs it. The gamepad gets an on-screen
/// keyboard (Core: PadKeyboard), shown at its first pad input, with the
/// question's last answers as a row over its keys; not on a phone or tablet,
/// which always types with its own keyboard (the pad's Start and Ⓑ still answer
/// and cancel; developer's choice 2026-12-13).
/// </summary>
[GlobalClass]
public partial class TextPrompt : CanvasLayer
{
    public const int MAX_SHOWN = 8;
    private const float PanelWidth = 600;
    private const float MinListHeight = HudTheme.ButtonLarge; // on the shortest screen, about one command still shows

    /// <summary>The typed answer: a line of text, or a `#` command's name.</summary>
    public event Action<string>? Submitted;
    public event Action? Cancelled;

    private TextInputRequest? _request;
    private Label _title = null!;
    private Label _hash = null!;
    private LineEdit _field = null!;
    private HBoxContainer _row = null!;
    private HBoxContainer _footer = null!;
    private HBoxContainer _answers = null!; // Run / OK and Cancel: in the footer, or beside the field over a phone's keyboard
    private CenterContainer _center = null!;
    private PanelContainer _panel = null!;
    private ScrollContainer _scroll = null!;
    private VBoxContainer _list = null!;
    private Label _more = null!;
    private RichTextLabel _hint = null!;
    private Button _ok = null!;
    private Button _cancel = null!;
    private IReadOnlyList<ExtCommand> _matches = Array.Empty<ExtCommand>();
    private int _hot;
    private PadKeyboard _kb = new();
    private readonly RecentAnswers _recent = new(); // getlin answers this game, offered again on the pad's keyboard
    private VBoxContainer _keys = null!;
    private readonly TriggerPulls _triggers = new();
    private Vector2I _stick;
    private double _stickRepeat; // seconds to the held stick's next step; 0 while it steps nothing (agent-tester issue 43)
    private float _keyboard; // the phone's on-screen keyboard's height the panel was placed for
    private bool KeyboardUp => _keyboard > 0;

    public override void _Ready()
    {
        Layer = HudLayers.TextInput;
        var dim = HudTheme.Dim(HudTheme.DimDialog);
        AddChild(dim);

        var center = _center = new CenterContainer { MouseFilter = Control.MouseFilterEnum.Ignore };
        center.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect); // anchored: it shrinks back round a shorter panel
        AddChild(center);
        var panel = _panel = new PanelContainer();
        HudTheme.ApplyDialogFrame(panel);
        center.AddChild(panel);

        var v = new VBoxContainer();
        v.AddThemeConstantOverride("separation", HudTheme.SectionGap);
        panel.AddChild(v);
        _title = HudText.Make(TextRole.Title);
        _title.AutowrapMode = TextServer.AutowrapMode.WordSmart;
        v.AddChild(_title);

        var row = _row = new HBoxContainer();
        row.AddThemeConstantOverride("separation", HudTheme.SpaceM);
        _hash = HudText.Make(TextRole.Figure);
        _hash.Text = "#";
        row.AddChild(_hash);
        _field = new LineEdit { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill, MaxLength = 255 };
        _field.AddThemeFontOverride("font", HudButton.SerifFont);
        _field.AddThemeFontSizeOverride("font_size", HudText.Size(TextRole.Row));
        _field.AddThemeColorOverride("font_color", HudText.Color(TextRole.Row));
        HudTheme.ApplyFieldFrame(_field);
        _field.TextChanged += _ => Refilter();
        _field.TextSubmitted += _ => Submit();
        row.AddChild(_field);
        v.AddChild(row);

        _keys = new VBoxContainer { Visible = false };
        _keys.AddThemeConstantOverride("separation", HudTheme.SpaceS);
        v.AddChild(_keys);

        // The `#` list scrolls when the screen is short (a phone); the count and the hint stay under it (hidden over a phone's keyboard).
        _scroll = new ScrollContainer { HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled };
        v.AddChild(_scroll);
        _list = new VBoxContainer { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill };
        _list.AddThemeConstantOverride("separation", 0);
        _scroll.AddChild(_list);
        _more = HudText.Make(TextRole.Hint);
        v.AddChild(_more);
        // The hint and the answers' buttons (a touch screen has no Enter or Esc) under the list, as a Core menu's footer.
        var footer = _footer = new HBoxContainer();
        footer.AddThemeConstantOverride("separation", HudTheme.SpaceXl);
        v.AddChild(footer);
        _hint = HudText.KeyHint(centre: false);
        _hint.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
        _hint.SizeFlagsVertical = Control.SizeFlags.ShrinkCenter;
        footer.AddChild(_hint);
        _answers = new HBoxContainer();
        _answers.AddThemeConstantOverride("separation", HudTheme.SpaceXl);
        footer.AddChild(_answers);
        _ok = HudButton.Make(ButtonKind.Primary, "OK");
        _ok.Pressed += Submit;
        _cancel = HudButton.Make(ButtonKind.Secondary, "Cancel");
        _cancel.Pressed += Cancel;
        foreach (var b in new[] { _ok, _cancel }) // the Primary first, then the Secondary
        {
            b.FocusMode = Control.FocusModeEnum.None; // the field keeps the keys
            _answers.AddChild(b);
        }
        Visible = false;
        SetProcess(false);
    }

    public bool IsOpen() => Visible;

    /// <summary>The panel's rect on screen (for tests).</summary>
    public Rect2 PanelRect() => _panel.GetGlobalRect();

    /// <summary>The `#` list's rect on screen, as much of it as shows (for tests).</summary>
    public Rect2 ListRect() => _scroll.GetGlobalRect();

    /// <summary>The text field's rect on screen (for tests).</summary>
    public Rect2 FieldRect() => _field.GetGlobalRect();

    /// <summary>The footer's Cancel (for tests).</summary>
    public Button CancelButton => _cancel;

    /// <summary>Whether the `#` list's "+N more" line shows (for tests).</summary>
    public bool MoreShown() => _more.IsVisibleInTree();
    public string PromptText() => IsOpen() ? _title.Text : "";

    /// <summary>Whether the title (the getlin's question, or "Extended command") shows (for tests).</summary>
    public bool TitleShown() => _title.IsVisibleInTree();
    public string FieldText() => _field.Text;
    public bool KeyboardShown() => IsOpen() && _keys.Visible;
    public string HotKey() => _kb.HotLabel;
    public string HotMatch() => _hot < _matches.Count ? _matches[_hot].Name : "";

    /// <summary>The names in the `#` list now, highlighted one first in order shown.</summary>
    public string[] Matches()
    {
        var names = new string[Math.Min(_matches.Count, MAX_SHOWN)];
        for (int i = 0; i < names.Length; i++)
            names[i] = _matches[i].Name;
        return names;
    }

    public void Open(TextInputRequest request)
    {
        if (IsOpen() && _request == request)
            return;
        _request = request;
        bool ext = request.IsExtCommand;
        _title.Text = ext ? "Extended command" : request.Prompt;
        _hash.Visible = ext;
        HudText.SetKeyHint(_hint, ext ? "{Tab} complete" : "");
        _ok.Text = ext ? "Run" : "OK";
        Keys();
        _field.Text = "";
        _field.VirtualKeyboardEnabled = true;
        _kb = new PadKeyboard(ext ? Array.Empty<string>() : _recent.For(request.Prompt));
        _keys.Visible = false;
        _triggers.Reset();
        _stick = Vector2I.Zero;
        _stickRepeat = 0;
        Place();
        Visible = true;
        SetProcess(true);
        Refilter(); // and fits the list
        _field.GrabFocus();
    }

    /// <summary>A new game: the last game's answers are not offered.</summary>
    public void Reset()
    {
        Close();
        _recent.Clear();
    }

    public void Close()
    {
        Visible = false;
        SetProcess(false);
        _keys.Visible = false;
        _request = null;
        _field.ReleaseFocus();
    }

    public override void _Input(InputEvent e)
    {
        if (!IsOpen() || e is not InputEventKey k || !k.Pressed)
            return;
        bool ext = _request?.IsExtCommand == true;
        switch (k.Keycode)
        {
            case Key.Escape:
                Cancel();
                break;
            case Key.Tab when ext:
                Complete();
                break;
            case Key.Up when ext:
                MoveHot(-1);
                break;
            case Key.Down when ext:
                MoveHot(1);
                break;
            default:
                return;
        }
        GetViewport().SetInputAsHandled();
    }

    /// <summary>OK's and Cancel's keycaps for the device in use (Enter / Esc, Start / Ⓑ), but for the pad keyboard's own.</summary>
    private void Keys()
    {
        if (_keys.Visible)
            return;
        HudButton.SetKey(_ok, HudButton.PadKeys() ? "Start" : "Enter");
        HudButton.SetKey(_cancel, HudButton.BackKey());
    }

    /// <summary>Show the on-screen keyboard (the gamepad's first input in the prompt); never on a phone or tablet.</summary>
    public void ShowKeyboard()
    {
        if (!IsOpen() || _keys.Visible || WindowFit.Mobile)
            return;
        _keys.Visible = true;
        _field.VirtualKeyboardEnabled = false; // the pad types with its own (a TV's system keyboard stays down)
        HudText.SetKeyHint(_hint, _request?.IsExtCommand == true
            ? "{Ⓐ} type  ·  {Ⓧ} delete  ·  {LB/RB} pick command  ·  {RT} complete"
            : _kb.HasRecent
                ? "{Ⓐ} type, or use an earlier answer  ·  {Ⓧ} delete  ·  {Ⓨ} space  ·  {LT} shift"
                : "{Ⓐ} type  ·  {Ⓧ} delete  ·  {Ⓨ} space  ·  {LT} shift");
        HudButton.SetKey(_ok, "Start");
        HudButton.SetKey(_cancel, "Ⓑ");
        Callable.From(FitList).CallDeferred(); // the keyboard's rows take the list's room
        ShowKeys();
    }

    /// <summary>Move the keyboard's highlight (D-pad, left stick).</summary>
    public void PadMove(int dx, int dy)
    {
        _kb.Move(dx, dy);
        ShowKeys();
    }

    /// <summary>A keyboard action from the pad: type, delete, space, shift, page or answer.</summary>
    public void Pad(PadAction action)
    {
        if (!IsOpen())
            return;
        var edit = _kb.Handle(action, _field.Text);
        if (edit.Text != _field.Text)
        {
            _field.Text = edit.Text;
            _field.CaretColumn = edit.Text.Length;
            Refilter();
        }
        ShowKeys();
        if (edit.Submit)
            Submit();
    }

    /// <summary>Esc, or B on the pad: the prompt closes and the Core's question is cancelled.</summary>
    public void Cancel()
    {
        Close();
        Cancelled?.Invoke();
    }

    /// <summary>Tab, or RT on the pad: complete the `#` field.</summary>
    public void Complete()
    {
        if (_request?.IsExtCommand != true)
            return;
        _field.Text = ExtCommandMatcher.Complete(_request.Commands, _field.Text);
        _field.CaretColumn = _field.Text.Length;
        Refilter();
    }

    /// <summary>Triggers and the left stick: LT shifts, RT completes, the stick steps the keyboard.
    /// Before the keyboard shows they only track what is held, so the first move just shows it.</summary>
    public void PadAxis(JoyAxis axis, float value)
    {
        const float at = PadInput.TriggerHeldAt;
        bool act = KeyboardShown();
        switch (axis)
        {
            case JoyAxis.TriggerLeft or JoyAxis.TriggerRight:
                int pull = _triggers.Pulled(axis, value);
                if (act && pull < 0)
                    Pad(PadAction.Shift);
                else if (act && pull > 0)
                    Complete();
                break;
            case JoyAxis.LeftX or JoyAxis.LeftY:
                int dir = value >= at ? 1 : value <= -at ? -1 : 0;
                var was = _stick;
                if (axis == JoyAxis.LeftX)
                    _stick.X = dir;
                else
                    _stick.Y = dir;
                if (act && dir != 0 && _stick != was)
                {
                    PadMove(axis == JoyAxis.LeftX ? dir : 0, axis == JoyAxis.LeftY ? dir : 0);
                    _stickRepeat = 2 * PadInput.RepeatSeconds; // as Main's walk: the first repeat waits twice as long
                }
                else if (_stick == Vector2I.Zero)
                    _stickRepeat = 0;
                break;
        }
    }

    private void ShowKeys()
    {
        if (!_keys.Visible)
            return;
        HudTheme.Clear(_keys);
        var rows = _kb.Rows;
        for (int r = 0; r < rows.Count; r++)
        {
            bool bottom = r == rows.Count - 1;
            bool recent = r == 0 && _kb.HasRecent;
            var h = new HBoxContainer { Alignment = BoxContainer.AlignmentMode.Center };
            h.AddThemeConstantOverride("separation", HudTheme.SpaceS);
            for (int i = 0; i < rows[r].Count; i++)
            {
                bool hot = _kb.Hot == (r, i);
                h.AddChild(recent ? KeyCap(rows[r][i], RecentKeyWidth, false, hot, TextRole.Row) : KeyCap(rows[r][i], bottom ? WideKeyWidth : KeyWidth, bottom, hot));
            }
            _keys.AddChild(h);
        }
    }

    // The on-screen keyboard's keys (the bottom row's are wider: space, ⌫, OK); the hot one (where the keys or pad are) in the cursor frame's look (ticket 52, 4a).
    private const int KeyWidth = 50;
    private const int WideKeyWidth = 105;
    private const float KeyHeight = 40;
    private const int RecentKeyWidth = 170; // a recent answer's key: a longer one is cut with an ellipsis
    private static readonly Color KeyFill = new(0.07f, 0.058f, 0.045f, 0.98f);
    private static readonly Color HotKeyFill = KeyFill.Lerp(HudTheme.CursorGold, 0.12f); // the cursor frame's faint gold over the key
    private static readonly StyleBoxFlat KeyBox = MakeKeyBox(false);
    private static readonly StyleBoxFlat HotKeyBox = MakeKeyBox(true);

    private static StyleBoxFlat MakeKeyBox(bool hot)
    {
        var b = new StyleBoxFlat
        {
            BgColor = hot ? HotKeyFill : KeyFill,
            BorderColor = hot ? HudTheme.CursorGold : HudTheme.BronzeDark,
        };
        b.SetBorderWidthAll(hot ? 2 : 1);
        b.SetCornerRadiusAll(3);
        b.SetContentMarginAll(HudTheme.SpaceXs);
        return b;
    }

    /// <summary>A key: its label in <paramref name="role"/>'s size (a recent answer's in Row's, trimmed to the key's width).</summary>
    private Control KeyCap(string label, int width, bool special, bool hot, TextRole role = TextRole.Figure)
    {
        var p = new PanelContainer { CustomMinimumSize = new Vector2(width, KeyHeight), MouseFilter = Control.MouseFilterEnum.Ignore };
        p.AddThemeStyleboxOverride("panel", hot ? HotKeyBox : KeyBox);
        bool answer = role != TextRole.Figure;
        var l = HudText.Make(role, color: hot ? HudTheme.GoldAccent
            : label == "OK" && !answer ? HudTheme.GoldAccent
            : special ? HudTheme.MutedSepia : HudTheme.ParchmentText);
        l.Text = answer ? label : label == "OK" && _request?.IsExtCommand == true ? "Run" : label == "⇧" ? "⇧ Aa" : label;
        l.HorizontalAlignment = HorizontalAlignment.Center;
        l.VerticalAlignment = VerticalAlignment.Center;
        if (answer) // clipped, it asks no width of its own: the key stays RecentKeyWidth
        {
            l.ClipText = true;
            l.TextOverrunBehavior = TextServer.OverrunBehavior.TrimEllipsis;
        }
        p.AddChild(l);
        return p;
    }

    /// <summary>Move the `#` list's highlight (gamepad d-pad, Up/Down).</summary>
    public void MoveHot(int by)
    {
        int n = Math.Min(_matches.Count, MAX_SHOWN);
        if (n == 0)
            return;
        _hot = Mathf.PosMod(_hot + by, n);
        ShowList();
    }

    /// <summary>Answer with what is typed (for `#`, the highlighted command).</summary>
    public void Submit()
    {
        if (!IsOpen())
            return;
        string answer = _field.Text;
        if (_request?.IsExtCommand == true)
        {
            if (_matches.Count == 0)
                return; // nothing to run: keep typing or Esc
            answer = _matches[_hot].Name;
        }
        else if (_request != null)
            _recent.Remember(_request.Prompt, answer);
        Close();
        Submitted?.Invoke(answer);
    }

    private void Refilter()
    {
        _hot = 0;
        _scroll.ScrollVertical = 0; // a new list starts at its top
        _matches = _request?.IsExtCommand == true
            ? ExtCommandMatcher.Match(_request.Commands, _field.Text)
            : Array.Empty<ExtCommand>();
        ShowList();
    }

    private void ShowList()
    {
        HudTheme.Clear(_list);
        int n = Math.Min(_matches.Count, MAX_SHOWN);
        for (int i = 0; i < n; i++)
        {
            var cmd = _matches[i];
            var b = HudButton.Make(ButtonKind.Row, $"{cmd.Name}   —  {cmd.Description}");
            b.Alignment = HorizontalAlignment.Left;
            b.MouseFilter = Control.MouseFilterEnum.Pass; // a touch drag still scrolls the list
            b.FocusMode = Control.FocusModeEnum.None;
            b.ClipText = true;
            if (i == _hot)
                HudButton.SetCursor(b, true);
            int at = i;
            b.Pressed += () =>
            {
                _hot = at;
                Submit();
            };
            _list.AddChild(b);
        }
        _scroll.Visible = n > 0;
        int rest = _matches.Count - n;
        _more.Text = rest > 0 ? $"+{rest} more: keep typing" : "";
        ShowMore();
        Callable.From(FitList).CallDeferred(); // the new rows' sizes are known once the containers have sorted
    }

    /// <summary>While open: a phone's keyboard rising or falling (no signal tells) places the panel over it again; a held stick steps the keys.</summary>
    public override void _Process(double delta)
    {
        if (!Mathf.IsEqualApprox(WindowFit.KeyboardHeight(), _keyboard))
            Place();
        if (_stickRepeat > 0 && _stick != Vector2I.Zero && KeyboardShown() && (_stickRepeat -= delta) <= 0)
        {
            PadMove(_stick.X, _stick.Y); // a held stick steps on; the D-pad stays one key a press
            _stickRepeat += PadInput.RepeatSeconds;
        }
    }

    public override void _EnterTree()
    {
        GetViewport().SizeChanged += Place;
        HudButton.PadKeysChanged += Keys;
    }

    public override void _ExitTree()
    {
        GetViewport().SizeChanged -= Place;
        HudButton.PadKeysChanged -= Keys;
    }

    /// <summary>The "+N more" line under the `#` list while there are more, and no phone's keyboard takes its room.</summary>
    private void ShowMore() => _more.Visible = _more.Text != "" && !KeyboardUp;

    /// <summary>The screen's rect (clear of a phone's camera cutout), its bottom `Edge` over a phone's on-screen keyboard while it is up.</summary>
    private Rect2 Room()
    {
        var vp = GetViewport().GetVisibleRect().Size;
        var r = HudTheme.ScreenRect(vp);
        float bottom = Mathf.Min(r.End.Y, vp.Y - _keyboard - HudTheme.Edge);
        return new Rect2(r.Position, new Vector2(r.Size.X, Mathf.Max(0, bottom - r.Position.Y)));
    }

    /// <summary>The panel centred in <see cref="Room"/>, at most `PanelWidth` wide.</summary>
    private void Place()
    {
        FitKeyboard();
        var r = Room();
        var vp = GetViewport().GetVisibleRect().Size;
        _center.OffsetLeft = r.Position.X;
        _center.OffsetTop = r.Position.Y;
        _center.OffsetRight = r.End.X - vp.X;
        _center.OffsetBottom = r.End.Y - vp.Y;
        _panel.CustomMinimumSize = new Vector2(Mathf.Min(PanelWidth, r.Size.X), 0);
        if (Visible)
            Callable.From(FitList).CallDeferred();
    }

    /// <summary>
    /// Reads the phone's on-screen keyboard's height. Over it the room is short: Run and Cancel go beside the field,
    /// the footer and the count of the rest hide, and so does the `#` title (the `#` says it; a getlin's is its question).
    /// </summary>
    private void FitKeyboard()
    {
        float was = _keyboard;
        _keyboard = WindowFit.KeyboardHeight();
        if (OS.IsDebugBuild() && WindowFit.Mobile && !Mathf.IsEqualApprox(was, _keyboard))
            GD.Print($"text prompt: on-screen keyboard {_keyboard:0} pt at {Time.GetTicksMsec()} ms");
        var host = KeyboardUp ? _row : _footer;
        if (_answers.GetParent() != host)
            _answers.Reparent(host, keepGlobalTransform: false);
        _footer.Visible = !KeyboardUp;
        _title.Visible = !(KeyboardUp && _request?.IsExtCommand == true);
        ShowMore();
    }

    /// <summary>The list as tall as its rows, or what <see cref="Room"/> leaves; the highlighted row in view.</summary>
    private void FitList()
    {
        float room = Room().Size.Y;
        _scroll.CustomMinimumSize = Vector2.Zero;
        float title = _title.Visible // its wrapped height for the one-line one a Label asks
            ? HudText.WrappedHeight(_title, _panel.CustomMinimumSize.X - 2 * HudTheme.DialogPad) - _title.GetCombinedMinimumSize().Y
            : 0;
        float chrome = _panel.GetCombinedMinimumSize().Y - _scroll.GetCombinedMinimumSize().Y + title;
        float content = _list.GetCombinedMinimumSize().Y;
        _scroll.CustomMinimumSize = new Vector2(0, Mathf.Min(content, Mathf.Max(room - chrome, MinListHeight)));
        if (_scroll.Size.Y > 0 && _hot < _list.GetChildCount() && _list.GetChild(_hot) is Control hot) // unsized, it would scroll the row away
            _scroll.EnsureControlVisible(hot);
    }
}
