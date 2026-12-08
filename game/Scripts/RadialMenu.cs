using System.Collections.Generic;
using Godot;
using Godot.Collections;
using NetHack3D.Core;

namespace NetHack3D;

/// <summary>
/// The Command ring: entries in a circle round a point, picked by direction.
/// Two ways to use it, both from the same press (right button, a long
/// press on a touch screen, or RB on a gamepad, aimed with a stick):
///   hold, drag towards an entry, release: picks it (release in the middle,
///   or without moving, keeps the ring open);
///   open, then click or tap an entry; the middle or outside, or Esc, closes.
/// Resting on a "more" entry while holding opens its ring; picking it does
/// too. Esc in a sub-ring goes back one ring. A ring may have a `center`
/// entry, picked in the middle instead of closing. Any other key closes the
/// ring and goes on to the game: the keyboard always works.
/// Entries are TileCommands' or PromptAnswers'.
/// </summary>
[GlobalClass]
public partial class RadialMenu : CanvasLayer
{
    [Signal]
    public delegate void chosenEventHandler(Dictionary entry);

    [Signal]
    public delegate void cancelledEventHandler();

    public const float INNER = 46.0f;
    public const float OUTER = 150.0f;
    public const float GAP = 0.03f; // radians between segments
    public const float DWELL = 0.35f; // seconds resting on "more" while holding opens it
    public const float STILL = 12.0f; // a release this near the press counts as not moved
    public static readonly Color FILL = new(0.04f, 0.04f, 0.06f, 0.82f);
    public static readonly Color HOVER = new(0.35f, 0.28f, 0.1f, 0.92f);
    public static readonly Color TEXT = new(0.92f, 0.92f, 0.88f);
    public static readonly Color PICKED = new(1.0f, 0.85f, 0.4f);
    public static readonly Color TITLE = new(0.6f, 0.75f, 1.0f);

    public Vector2 _center { get; private set; } = Vector2.Zero;

    private Control _canvas = null!;
    private Godot.Collections.Array _entries = new();
    private readonly Stack<(Godot.Collections.Array Entries, string Title)> _stack = new();
    private string _title = "";
    private int _hover = -1;
    private bool _held; // the right button is still down since the ring opened
    private float _dwell;
    private Vector2 _pressedAt = Vector2.Zero; // near the screen edge the ring opens away from it
    private Dictionary _centerEntry = new();

    public override void _Ready()
    {
        Layer = 3; // over the MenuOverlay
        _canvas = new Control { MouseFilter = Control.MouseFilterEnum.Stop };
        _canvas.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
        _canvas.Draw += Paint;
        AddChild(_canvas);
        _canvas.Hide();
        SetProcess(false);
    }

    public bool IsOpen() => _canvas.Visible;
    public bool is_open() => IsOpen();

    /// <summary>Open at a screen point; `held` when the button or finger is down now.</summary>
    public void Open(Vector2 at, Godot.Collections.Array entries, string title = "", bool held = true, Dictionary? center = null)
    {
        Vector2 size = _canvas.GetViewportRect().Size;
        _center = new Vector2(
            Mathf.Clamp(at.X, OUTER, Mathf.Max(OUTER, size.X - OUTER)),
            Mathf.Clamp(at.Y, OUTER, Mathf.Max(OUTER, size.Y - OUTER)));
        _stack.Clear();
        ShowRing(entries, title);
        _held = held;
        _pressedAt = at;
        _centerEntry = center ?? new Dictionary();
        _canvas.Show();
        SetProcess(_held);
    }

    public void open(Vector2 at, Godot.Collections.Array entries, string title, bool held, Dictionary center) =>
        Open(at, entries, title, held, center);

    public void Close()
    {
        _canvas.Hide();
        _stack.Clear();
        _held = false;
        SetProcess(false);
    }

    public void close() => Close();

    /// <summary>The labels of the ring now shown, in order from the top, clockwise.</summary>
    public Godot.Collections.Array Labels()
    {
        var result = new Godot.Collections.Array();
        for (int i = 0; i < _entries.Count; i++)
            result.Add(_entries[i].AsGodotDictionary()["label"].AsString());
        return result;
    }

    public Godot.Collections.Array labels() => Labels();

    public string Hovered() => _hover >= 0 ? _entries[_hover].AsGodotDictionary()["label"].AsString() : "";
    public string hovered() => Hovered();

    private void ShowRing(Godot.Collections.Array entries, string title)
    {
        _entries = entries;
        _title = title;
        _hover = -1;
        _dwell = 0.0f;
        _canvas.QueueRedraw();
    }

    /// <summary>Screen point in the middle of entry `k`: tests and gamepads aim there.</summary>
    public Vector2 EntryPoint(int k) =>
        _center + Vector2.FromAngle(AngleOf(k)) * ((INNER + OUTER) / 2.0f);

    public Vector2 entry_point(int k) => EntryPoint(k);

    private float AngleOf(int k) => -Mathf.Pi / 2.0f + Mathf.Tau * k / _entries.Count;

    private int IndexAt(Vector2 p)
    {
        Vector2 v = p - _center;
        if (v.Length() < INNER || _entries.Count == 0)
            return -1;
        float step = Mathf.Tau / _entries.Count;
        return MapConstants.PosMod(Mathf.RoundToInt((v.Angle() + Mathf.Pi / 2.0f) / step), _entries.Count);
    }

    public override void _Input(InputEvent e)
    {
        if (!IsOpen())
            return;

        if (e is InputEventKey key)
        {
            if (!key.Pressed)
                return;
            if (key.Keycode != Key.Escape)
            {
                Close(); // not handled: the key goes on to the game
                return;
            }
            GetViewport().SetInputAsHandled();
            if (_stack.Count == 0)
                Dismiss();
            else
                Back();
            return;
        }

        GetViewport().SetInputAsHandled();
        if (e is InputEventJoypadMotion || e is InputEventJoypadButton)
        {
            HandlePad(e);
            return;
        }
        if (e.Device == InputEvent.DeviceIdEmulation)
            return; // a mouse event made from a touch: the touch itself counts

        if (e is InputEventMouseMotion mm)
        {
            Aim(mm.Position);
        }
        else if (e is InputEventScreenDrag sd)
        {
            Aim(sd.Position);
        }
        else if (((e is InputEventMouseButton mbRel && mbRel.ButtonIndex == MouseButton.Right && !mbRel.Pressed)
                  || (e is InputEventScreenTouch stRel && !stRel.Pressed)) && _held)
        {
            Vector2 pos = e is InputEventMouseButton mb ? mb.Position : ((InputEventScreenTouch)e).Position;
            _held = false;
            SetProcess(false);
            _hover = pos.DistanceTo(_pressedAt) < STILL ? -1 : IndexAt(pos);
            _canvas.QueueRedraw();
            if (_hover >= 0)
                Pick(_hover);
        }
        else if (((e is InputEventMouseButton mbPr && mbPr.Pressed)
                  || (e is InputEventScreenTouch stPr && stPr.Pressed)) && !_held)
        {
            bool left = e is InputEventScreenTouch || (e is InputEventMouseButton mb && mb.ButtonIndex == MouseButton.Left);
            Vector2 pos = e is InputEventMouseButton mb2 ? mb2.Position : ((InputEventScreenTouch)e).Position;
            int k = IndexAt(pos);
            bool middle = (pos - _center).Length() < INNER;
            if (left && k >= 0)
            {
                Pick(k);
            }
            else if (left && middle && _centerEntry.Count > 0 && _stack.Count == 0)
            {
                Close();
                EmitSignal(SignalName.chosen, _centerEntry);
            }
            else if (left && middle && _stack.Count > 0)
            {
                Back();
            }
            else
            {
                Dismiss();
            }
        }
    }

    /// <summary>
    /// Gamepad: a stick or the d-pad aims (the entry stays aimed when it is let
    /// go), A picks (or the middle entry), B goes back or closes, letting go of
    /// RB while held picks like releasing the right button.
    /// </summary>
    private void HandlePad(InputEvent e)
    {
        if (e is InputEventJoypadButton jb)
        {
            if (jb.ButtonIndex == JoyButton.RightShoulder && !jb.Pressed && _held)
            {
                _held = false;
                SetProcess(false);
                if (_hover >= 0)
                    Pick(_hover);
                return;
            }
            if (jb.Pressed && jb.ButtonIndex == JoyButton.A)
            {
                if (_hover >= 0)
                {
                    Pick(_hover);
                }
                else if (_centerEntry.Count > 0 && _stack.Count == 0)
                {
                    Close();
                    EmitSignal(SignalName.chosen, _centerEntry);
                }
                return;
            }
            if (jb.Pressed && jb.ButtonIndex == JoyButton.B)
            {
                if (_stack.Count == 0)
                    Dismiss();
                else
                    Back();
                return;
            }
        }

        Vector2 v = PadInput.Stick(false);
        if (v == Vector2.Zero)
            v = PadInput.Move();
        if (v != Vector2.Zero)
            Aim(_center + v.Normalized() * ((INNER + OUTER) / 2.0f));
    }

    private void Aim(Vector2 p)
    {
        int h = IndexAt(p);
        if (h != _hover)
        {
            _hover = h;
            _dwell = 0.0f;
            _canvas.QueueRedraw();
        }
    }

    private void Dismiss()
    {
        Close();
        EmitSignal(SignalName.cancelled);
    }

    public override void _Process(double delta)
    {
        if (!IsOpen() || !_held || _hover < 0)
            return;
        var entry = _entries[_hover].AsGodotDictionary();
        if (!entry.ContainsKey("more"))
            return;
        _dwell += (float)delta;
        if (_dwell >= DWELL)
            Pick(_hover);
    }

    private void Pick(int k)
    {
        var entry = _entries[k].AsGodotDictionary();
        if (entry.TryGetValue("more", out var moreVar))
        {
            _stack.Push((_entries, _title));
            string label = entry["label"].AsString();
            if (label.EndsWith("…"))
                label = label[..^1];
            ShowRing(moreVar.AsGodotArray(), label);
            return;
        }
        Close();
        EmitSignal(SignalName.chosen, entry);
    }

    private void Back()
    {
        var (entries, title) = _stack.Pop();
        ShowRing(entries, title);
    }

    private void Paint()
    {
        Font font = ThemeDB.FallbackFont;
        int n = _entries.Count;
        if (n == 0)
            return;
        float step = Mathf.Tau / n;
        int segs = Mathf.Max(4, (int)(step / 0.12f));
        var pts = new Vector2[(segs + 1) * 2];

        for (int k = 0; k < n; k++)
        {
            float a0 = AngleOf(k) - step / 2.0f + GAP;
            float a1 = AngleOf(k) + step / 2.0f - GAP;
            for (int j = 0; j <= segs; j++)
                pts[j] = _center + Vector2.FromAngle(Mathf.Lerp(a0, a1, (float)j / segs)) * OUTER;
            for (int j = 0; j <= segs; j++)
                pts[segs + 1 + j] = _center + Vector2.FromAngle(Mathf.Lerp(a0, a1, (float)(segs - j) / segs)) * INNER;

            _canvas.DrawColoredPolygon(pts, k == _hover ? HOVER : FILL);
            string label = _entries[k].AsGodotDictionary()["label"].AsString();
            Vector2 at = EntryPoint(k);
            const float w = 112.0f;
            _canvas.DrawString(font, at + new Vector2(-w / 2.0f, 6.0f), label,
                HorizontalAlignment.Center, w, 15, k == _hover ? PICKED : TEXT);
        }

        _canvas.DrawCircle(_center, INNER - 4.0f, FILL);
        string mid = _stack.Count == 0 ? _title : "‹ " + _title;
        _canvas.DrawString(font, _center + new Vector2(-INNER, 5.0f), mid,
            HorizontalAlignment.Center, INNER * 2.0f, 13, TITLE);
    }
}
