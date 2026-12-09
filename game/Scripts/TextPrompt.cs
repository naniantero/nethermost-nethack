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
    private static readonly Color Gold = new(1.0f, 0.88f, 0.55f);
    private static readonly Color Dim = new(0.6f, 0.55f, 0.45f);

    /// <summary>The typed answer: a line of text, or a `#` command's name.</summary>
    public event Action<string>? Submitted;
    public event Action? Cancelled;

    private TextInputRequest? _request;
    private Label _title = null!;
    private Label _hash = null!;
    private LineEdit _field = null!;
    private VBoxContainer _list = null!;
    private Label _more = null!;
    private Label _hint = null!;
    private IReadOnlyList<ExtCommand> _matches = Array.Empty<ExtCommand>();
    private int _hot;
    private PadKeyboard _kb = new();
    private VBoxContainer _keys = null!;
    private Font _font = null!;
    private bool _ltHeld, _rtHeld;
    private Vector2I _stick;

    public override void _Ready()
    {
        Layer = 21; // over the HUD and the history window
        var dim = new ColorRect { Color = new Color(0, 0, 0, 0.35f), MouseFilter = Control.MouseFilterEnum.Stop };
        dim.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
        AddChild(dim);

        var center = new CenterContainer { MouseFilter = Control.MouseFilterEnum.Ignore };
        center.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
        AddChild(center);
        var panel = new PanelContainer { CustomMinimumSize = new Vector2(600, 0) };
        HudTheme.ApplyPanelShader(panel, HudTheme.ObsidianDeep, borderPx: 2.5f, cornerRadius: 4.0f, cornerAccent: 1.0f, margin: HudTheme.DialogPad);
        center.AddChild(panel);

        var v = new VBoxContainer();
        v.AddThemeConstantOverride("separation", HudTheme.SectionGap);
        panel.AddChild(v);
        _title = Vitals.TextLabel(HudTheme.TextTitle, HudTheme.GoldAccent);
        _title.AutowrapMode = TextServer.AutowrapMode.WordSmart;
        v.AddChild(_title);

        var row = new HBoxContainer();
        row.AddThemeConstantOverride("separation", HudTheme.SpaceM);
        _hash = Vitals.TextLabel(HudTheme.TextTitle, HudTheme.GoldAccent);
        _hash.Text = "#";
        row.AddChild(_hash);
        _field = new LineEdit { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill, MaxLength = 255 };
        var font = _title.GetThemeFont("font");
        _field.AddThemeFontOverride("font", font);
        _field.AddThemeFontSizeOverride("font_size", HudTheme.TextLarge);
        _field.AddThemeColorOverride("font_color", HudTheme.ParchmentText);
        _field.AddThemeColorOverride("caret_color", HudTheme.GoldAccent);
        var boxNormal = Vitals.FrameBox(new Color(0.03f, 0.024f, 0.018f, 0.96f), 1);
        boxNormal.BorderColor = HudTheme.BronzeMid;
        boxNormal.SetContentMarginAll(7);
        boxNormal.ContentMarginLeft = 10;
        var boxFocus = Vitals.FrameBox(new Color(0.04f, 0.032f, 0.022f, 0.98f), 2);
        boxFocus.BorderColor = HudTheme.BronzeBright;
        boxFocus.SetContentMarginAll(6);
        boxFocus.ContentMarginLeft = 10;
        _field.AddThemeStyleboxOverride("normal", boxNormal);
        _field.AddThemeStyleboxOverride("focus", boxFocus);
        _field.TextChanged += _ => Refilter();
        _field.TextSubmitted += _ => Submit();
        row.AddChild(_field);
        v.AddChild(row);

        _font = font;
        _keys = new VBoxContainer { Visible = false };
        _keys.AddThemeConstantOverride("separation", HudTheme.SpaceS);
        v.AddChild(_keys);

        _list = new VBoxContainer();
        _list.AddThemeConstantOverride("separation", 0);
        v.AddChild(_list);
        _more = Vitals.TextLabel(HudTheme.TextBody, HudTheme.MutedSepia);
        v.AddChild(_more);
        _hint = Vitals.TextLabel(HudTheme.TextBody, HudTheme.MutedSepia);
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
        _hint.Text = ext ? "Enter  run   ·   Tab  complete   ·   Esc  cancel" : "Enter  ok   ·   Esc  cancel";
        _field.Text = "";
        _kb = new PadKeyboard();
        _keys.Visible = false;
        _ltHeld = _rtHeld = false;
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
                Close();
                Cancelled?.Invoke();
                break;
            case Key.Tab when ext:
                _field.Text = ExtCommandMatcher.Complete(_request!.Commands, _field.Text);
                _field.CaretColumn = _field.Text.Length;
                Refilter();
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
        _hint.Text = _request?.Kind == "ext_cmd"
            ? "Ⓐ type  ·  Ⓧ delete  ·  LB/RB  pick command  ·  RT  complete  ·  Start  run  ·  Ⓑ cancel"
            : "Ⓐ type  ·  Ⓧ delete  ·  Ⓨ space  ·  LT  shift  ·  Start  ok  ·  Ⓑ cancel";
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

    /// <summary>Tab for the pad (RT): complete the `#` field.</summary>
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
        const float at = 0.5f;
        bool act = KeyboardShown();
        switch (axis)
        {
            case JoyAxis.TriggerLeft:
                if (act && value >= at && !_ltHeld)
                    Pad(PadAction.Shift);
                _ltHeld = value >= at;
                break;
            case JoyAxis.TriggerRight:
                if (act && value >= at && !_rtHeld)
                    Complete();
                _rtHeld = value >= at;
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
        foreach (Node c in _keys.GetChildren())
        {
            _keys.RemoveChild(c);
            c.QueueFree();
        }
        var rows = _kb.Rows;
        for (int r = 0; r < rows.Count; r++)
        {
            bool bottom = r == rows.Count - 1;
            var h = new HBoxContainer { Alignment = BoxContainer.AlignmentMode.Center };
            h.AddThemeConstantOverride("separation", HudTheme.SpaceS);
            for (int i = 0; i < rows[r].Count; i++)
                h.AddChild(KeyCap(rows[r][i], bottom ? 105 : 50, bottom, _kb.Hot == (r, i)));
            _keys.AddChild(h);
        }
    }

    private static readonly StyleBoxFlat KeyBox = MakeKeyBox(false);
    private static readonly StyleBoxFlat HotKeyBox = MakeKeyBox(true);

    private static StyleBoxFlat MakeKeyBox(bool hot)
    {
        var b = new StyleBoxFlat
        {
            BgColor = hot ? new Color(0.20f, 0.15f, 0.07f, 1f) : new Color(0.07f, 0.058f, 0.045f, 0.98f),
            BorderColor = hot ? HudTheme.GoldAccent : HudTheme.BronzeDark,
        };
        b.SetBorderWidthAll(hot ? 2 : 1);
        b.SetCornerRadiusAll(3);
        b.SetContentMarginAll(2);
        if (hot)
        {
            b.ShadowColor = new Color(1f, 0.8f, 0.35f, 0.55f);
            b.ShadowSize = 6;
        }
        return b;
    }

    private Control KeyCap(string label, int width, bool special, bool hot)
    {
        var p = new PanelContainer { CustomMinimumSize = new Vector2(width, 40), MouseFilter = Control.MouseFilterEnum.Ignore };
        p.AddThemeStyleboxOverride("panel", hot ? HotKeyBox : KeyBox);
        var l = Vitals.TextLabel(19, hot ? HudTheme.GoldAccent
            : label == "OK" ? HudTheme.GoldAccent
            : special ? HudTheme.MutedSepia : HudTheme.ParchmentText);
        l.AddThemeFontOverride("font", _font);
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
        foreach (Node c in _list.GetChildren())
        {
            _list.RemoveChild(c);
            c.QueueFree();
        }
        int n = Math.Min(_matches.Count, MAX_SHOWN);
        for (int i = 0; i < n; i++)
        {
            var cmd = _matches[i];
            var b = new Button
            {
                Text = $"{cmd.Name}   —  {cmd.Description}",
                Alignment = HorizontalAlignment.Left,
                FocusMode = Control.FocusModeEnum.None,
                ClipText = true,
            };
            InventoryColumn.StyleButton(b, HudTheme.TextLarge);
            if (i == _hot)
            {
                b.AddThemeStyleboxOverride("normal", b.GetThemeStylebox("hover"));
                b.AddThemeColorOverride("font_color", new Color(1.0f, 0.85f, 0.4f));
            }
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
