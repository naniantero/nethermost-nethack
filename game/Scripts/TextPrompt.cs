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
/// keyboard (Core: PadKeyboard), shown at its first pad input.
/// </summary>
[GlobalClass]
public partial class TextPrompt : CanvasLayer
{
    public const int MAX_SHOWN = 8;
    private const float PanelWidth = 600;

    /// <summary>The typed answer: a line of text, or a `#` command's name.</summary>
    public event Action<string>? Submitted;
    public event Action? Cancelled;

    private TextInputRequest? _request;
    private Label _title = null!;
    private Label _hash = null!;
    private LineEdit _field = null!;
    private VBoxContainer _list = null!;
    private Label _more = null!;
    private RichTextLabel _hint = null!;
    private IReadOnlyList<ExtCommand> _matches = Array.Empty<ExtCommand>();
    private int _hot;
    private PadKeyboard _kb = new();
    private VBoxContainer _keys = null!;
    private readonly TriggerPulls _triggers = new();
    private Vector2I _stick;

    public override void _Ready()
    {
        Layer = HudLayers.TextInput;
        var dim = HudTheme.Dim(HudTheme.DimDialog);
        AddChild(dim);

        var center = new CenterContainer { MouseFilter = Control.MouseFilterEnum.Ignore };
        center.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
        AddChild(center);
        var panel = new PanelContainer { CustomMinimumSize = new Vector2(PanelWidth, 0) };
        HudTheme.ApplyDialogFrame(panel);
        center.AddChild(panel);

        var v = new VBoxContainer();
        v.AddThemeConstantOverride("separation", HudTheme.SectionGap);
        panel.AddChild(v);
        _title = HudText.Make(TextRole.Title);
        _title.AutowrapMode = TextServer.AutowrapMode.WordSmart;
        v.AddChild(_title);

        var row = new HBoxContainer();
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

        _list = new VBoxContainer();
        _list.AddThemeConstantOverride("separation", 0);
        v.AddChild(_list);
        _more = HudText.Make(TextRole.Hint);
        v.AddChild(_more);
        _hint = HudText.KeyHint();
        v.AddChild(_hint);
        Visible = false;
    }

    public bool IsOpen() => Visible;
    public string PromptText() => IsOpen() ? _title.Text : "";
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
        bool ext = request.Kind == "ext_cmd";
        _title.Text = ext ? "Extended command" : request.Prompt;
        _hash.Visible = ext;
        HudText.SetKeyHint(_hint, ext ? "{Enter} run  ·  {Tab} complete  ·  {Esc} cancel" : "{Enter} ok  ·  {Esc} cancel");
        _field.Text = "";
        _kb = new PadKeyboard();
        _keys.Visible = false;
        _triggers.Reset();
        _stick = Vector2I.Zero;
        Visible = true;
        Refilter();
        _field.GrabFocus();
    }

    public void Close()
    {
        Visible = false;
        _keys.Visible = false;
        _request = null;
        _field.ReleaseFocus();
    }

    public override void _Input(InputEvent e)
    {
        if (!IsOpen() || e is not InputEventKey k || !k.Pressed)
            return;
        bool ext = _request?.Kind == "ext_cmd";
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

    /// <summary>Show the on-screen keyboard (the gamepad's first input in the prompt).</summary>
    public void ShowKeyboard()
    {
        if (!IsOpen() || _keys.Visible)
            return;
        _keys.Visible = true;
        HudText.SetKeyHint(_hint, _request?.Kind == "ext_cmd"
            ? "{Ⓐ} type  ·  {Ⓧ} delete  ·  {LB/RB} pick command  ·  {RT} complete  ·  {Start} run  ·  {Ⓑ} cancel"
            : "{Ⓐ} type  ·  {Ⓧ} delete  ·  {Ⓨ} space  ·  {LT} shift  ·  {Start} ok  ·  {Ⓑ} cancel");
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
        if (_request?.Kind != "ext_cmd")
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
                    PadMove(axis == JoyAxis.LeftX ? dir : 0, axis == JoyAxis.LeftY ? dir : 0);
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
            var h = new HBoxContainer { Alignment = BoxContainer.AlignmentMode.Center };
            h.AddThemeConstantOverride("separation", HudTheme.SpaceS);
            for (int i = 0; i < rows[r].Count; i++)
                h.AddChild(KeyCap(rows[r][i], bottom ? WideKeyWidth : KeyWidth, bottom, _kb.Hot == (r, i)));
            _keys.AddChild(h);
        }
    }

    // The on-screen keyboard's keys (the bottom row's are wider: space, ⌫, OK); the hot one (where the keys or pad are) is its own cursor look (ticket 52, decision 4).
    private const int KeyWidth = 50;
    private const int WideKeyWidth = 105;
    private const float KeyHeight = 40;
    private static readonly Color KeyFill = new(0.07f, 0.058f, 0.045f, 0.98f);
    private static readonly Color HotKeyFill = new(0.20f, 0.15f, 0.07f, 1f);
    private static readonly Color HotKeyGlow = new(1f, 0.8f, 0.35f, 0.55f);
    private static readonly StyleBoxFlat KeyBox = MakeKeyBox(false);
    private static readonly StyleBoxFlat HotKeyBox = MakeKeyBox(true);

    private static StyleBoxFlat MakeKeyBox(bool hot)
    {
        var b = new StyleBoxFlat
        {
            BgColor = hot ? HotKeyFill : KeyFill,
            BorderColor = hot ? HudTheme.GoldAccent : HudTheme.BronzeDark,
        };
        b.SetBorderWidthAll(hot ? 2 : 1);
        b.SetCornerRadiusAll(3);
        b.SetContentMarginAll(HudTheme.SpaceXs);
        if (hot)
        {
            b.ShadowColor = HotKeyGlow;
            b.ShadowSize = 6;
        }
        return b;
    }

    private Control KeyCap(string label, int width, bool special, bool hot)
    {
        var p = new PanelContainer { CustomMinimumSize = new Vector2(width, KeyHeight), MouseFilter = Control.MouseFilterEnum.Ignore };
        p.AddThemeStyleboxOverride("panel", hot ? HotKeyBox : KeyBox);
        var l = HudText.Make(TextRole.Figure, color: hot ? HudTheme.GoldAccent
            : label == "OK" ? HudTheme.GoldAccent
            : special ? HudTheme.MutedSepia : HudTheme.ParchmentText);
        l.Text = label == "OK" && _request?.Kind == "ext_cmd" ? "Run" : label == "⇧" ? "⇧ Aa" : label;
        l.HorizontalAlignment = HorizontalAlignment.Center;
        l.VerticalAlignment = VerticalAlignment.Center;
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
        if (_request?.Kind == "ext_cmd")
        {
            if (_matches.Count == 0)
                return; // nothing to run: keep typing or Esc
            answer = _matches[_hot].Name;
        }
        Close();
        Submitted?.Invoke(answer);
    }

    private void Refilter()
    {
        _hot = 0;
        _matches = _request?.Kind == "ext_cmd"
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
        _list.Visible = n > 0;
        int rest = _matches.Count - n;
        _more.Text = rest > 0 ? $"+{rest} more: keep typing" : "";
        _more.Visible = rest > 0;
    }
}
