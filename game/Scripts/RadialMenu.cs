using System.Collections.Generic;
using System.Linq;
using Godot;
using NetHack3D.Core;

namespace NetHack3D;

/// <summary>What a Command ring holds.</summary>
public enum RingPurpose
{
    /// <summary>A Tile's Commands: 1…9 pick them.</summary>
    Commands,

    /// <summary>The Core's prompt's answers: they keep their own keys (y, n, a direction), and a cancel answers Esc.</summary>
    Prompt,
}

/// <summary>
/// The Command ring: entries in a circle round a point, picked by direction.
/// Two ways to use it, both from the same press (right button or a long
/// press on a touch screen); a gamepad aims it with a stick:
///   hold, drag towards an entry, release: picks it (release in the middle,
///   or without moving, keeps the ring open);
///   open, then click or tap an entry; the middle or outside, or Esc, closes.
/// Resting on a More… entry while holding opens its ring; picking it does
/// too. Esc in a sub-ring goes back one ring. A ring may have a `center`
/// entry, picked in the middle instead of closing. Any other key closes the
/// ring and goes on to the game: the keyboard always works. 1…9 (the top row, not the keypad's
/// moves) pick the entries in order, each shown with its number (a Commands ring the player opened; a prompt's answers
/// keep their own keys, and on a ring the game opened a digit is the game's count).
/// Entries are TileCommands' or PromptAnswers'.
/// </summary>
[GlobalClass]
public partial class RadialMenu : CanvasLayer
{
    [Signal]
    public delegate void cancelledEventHandler();

    private const float INNER = 46.0f;
    private const float SplitInner = 66.0f; // a direction ring's middle, wide enough for Up, Self and Down in three bands
    private const float BandHalf = 20.0f; // Self's band reaches this far up and down from the centre; Up and Down beyond
    private const float BandLabelLift = 2.0f; // Up's and Down's words sit this much over their band's middle, by eye
    private const float OUTER = 150.0f;
    private const float MidRadius = (INNER + OUTER) / 2.0f; // where the labels sit and pads aim
    private const float GAP = 0.03f; // radians between segments
    private const float DWELL = 0.35f; // seconds resting on a More… entry while holding opens it
    private const float STILL = 12.0f; // a release this near the press counts as not moved
    private const float LabelWidth = 104.0f; // a segment's label room: the keycap and the words
    private const float LabelIconSize = 18.0f; // a segment's icon over its words
    private const float LabelIconRise = 17.0f; // the icon's top above the label point
    private const float BaselineDrop = 5.0f; // the words' baseline below a point (a segment's, or the centre's title)
    private const float BaselineUnderIcon = 15.0f; // the same, when an icon sits above the words
    private const float HoverPush = 3.0f; // a hovered segment's label moves out by this much
    private const float CentrePad = 8.0f; // the centre title keeps this far inside the middle's edge, each side
    private const float PopFromScale = 0.86f; // the ring grows from this as it opens
    private static Shader? _ringShader;

    private const float RING_PAD = 24.0f;
    private const float RING_R = OUTER + RING_PAD;

    /// <summary>SVG icon name per Command (res://Assets/Icons/{name}.svg).</summary>
    private static readonly Dictionary<string, string> CommandIcons = new()
    {
        ["Search"] = "cmd_search", ["Pray"] = "cmd_pray", ["Kick"] = "cmd_kick",
        ["Force"] = "cmd_force", ["Loot"] = "cmd_loot", ["Enhance"] = "cmd_enhance",
        ["Look here"] = "cmd_look", ["Pick up"] = "cmd_pickup", ["Rest"] = "cmd_rest",
        ["Travel"] = "cmd_travel", ["Cast"] = "cmd_cast", ["Fire"] = "cmd_fire",
        ["Chat"] = "cmd_chat", ["Offer"] = "cmd_offer", ["Sit"] = "cmd_sit",
        ["Eat"] = "cmd_eat", ["Quaff"] = "cmd_quaff", ["Read"] = "cmd_read",
        ["Apply"] = "cmd_apply", ["Wield"] = "cmd_wield", ["Throw"] = "cmd_throw",
        ["Drop"] = "cmd_drop", ["Drop many"] = "cmd_drop", ["Wear"] = "cmd_wear",
        ["Take off"] = "cmd_takeoff", ["Put on"] = "cmd_ring", ["Remove"] = "cmd_ring",
        ["Quiver"] = "cmd_fire", ["Swap weapons"] = "cmd_swap",
        ["Discoveries"] = "cmd_discoveries", ["Messages"] = "cmd_messages",
        ["Attributes"] = "cmd_attributes", ["Overview"] = "cmd_overview", ["Help"] = "cmd_help",
        ["Engrave"] = "cmd_engrave", ["# Command"] = "cmd_hash",
    };

    private static readonly Dictionary<string, string> ExtraIcons = new()
    {
        ["More…"] = "cmd_overview",
        ["Go and pick up"] = "cmd_pickup",
        ["Open"] = "cmd_loot",
        ["Close"] = "cmd_loot",
        [TileCommands.OpenDoor] = "cmd_loot", // the Hero's own ring: "Open door W" (TileCommands.WithoutSide)
        [TileCommands.CloseDoor] = "cmd_loot",
        ["Attack"] = "cmd_wield",
        ["Climb up"] = "cmd_pickup",
        ["Climb down"] = "cmd_drop",
        ["Unlock"] = "cmd_apply",
        ["Check for traps"] = "cmd_search",
    };

    private Vector2 _center = Vector2.Zero;

    private Control _canvas = null!;
    private Control _ringRoot = null!;
    private ShaderMaterial _ringMat = null!;
    private Control _labelsLayer = null!;
    private Tween? _popTween;
    private IReadOnlyList<CommandEntry> _entries = System.Array.Empty<CommandEntry>();
    private readonly Stack<(IReadOnlyList<CommandEntry> Entries, string Title)> _stack = new();
    private string _title = "";
    private int _hover = -1;
    private bool _held; // the right button is still down since the ring opened
    private float _dwell;
    private Vector2 _pressedAt = Vector2.Zero; // near the screen edge the ring opens away from it
    private CommandEntry? _centerEntry;
    private CommandEntry? _up; // a direction ring's Up and Down, in the middle over and under Self
    private CommandEntry? _down;
    private float _inner = INNER; // the middle's radius: wider while Up and Down share it
    private int _band = -1; // the middle's band the pointer is over: 0 Up, 1 Self, 2 Down
    private ColorRect _blur = null!;
    private Tween? _blurTween;
    private bool _stickFree = true; // false while a stick held since a game-opened ring is still out (the walk into a door)
    private bool _byGame; // the game opened it (a locked door), not the player: digits stay the game's (a count)
    private int _holdSearch = -1; // Search under a touch still down: a tap searches once, a hold searches on
    private ulong _holdSince;

    public override void _Ready()
    {
        Layer = HudLayers.Ring;
        _canvas = new Control { MouseFilter = Control.MouseFilterEnum.Stop };
        _canvas.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
        AddChild(_canvas);

        _blur = HudTheme.Blur(); // behind a prompt's ring: the question and its answers alone stay sharp
        _canvas.AddChild(_blur);

        _ringRoot = new Control
        {
            Size = new Vector2(RING_R * 2.0f, RING_R * 2.0f),
            PivotOffset = new Vector2(RING_R, RING_R),
            MouseFilter = Control.MouseFilterEnum.Ignore,
        };
        _canvas.AddChild(_ringRoot);

        _ringMat = new ShaderMaterial { Shader = _ringShader ??= GD.Load<Shader>("res://Shaders/hud_radial.gdshader") };
        _ringMat.SetShaderParameter("bronze_bright", HudTheme.BronzeBright); // the palette's, not the shader's own near copies
        _ringMat.SetShaderParameter("bronze_mid", HudTheme.BronzeMid);
        _ringMat.SetShaderParameter("bronze_dark", HudTheme.BronzeDark);
        _ringMat.SetShaderParameter("gold_accent", HudTheme.GoldAccent);
        _ringMat.SetShaderParameter("radius_px", RING_R);
        _ringMat.SetShaderParameter("inner_r", INNER);
        _ringMat.SetShaderParameter("outer_r", OUTER);
        _ringMat.SetShaderParameter("gap_rad", GAP);

        var ringBg = new ColorRect
        {
            Size = new Vector2(RING_R * 2.0f, RING_R * 2.0f),
            Material = _ringMat,
            MouseFilter = Control.MouseFilterEnum.Ignore,
        };
        _ringRoot.AddChild(ringBg);

        _labelsLayer = new Control
        {
            Size = new Vector2(RING_R * 2.0f, RING_R * 2.0f),
            MouseFilter = Control.MouseFilterEnum.Ignore,
        };
        _labelsLayer.Draw += Paint;
        _ringRoot.AddChild(_labelsLayer);

        _canvas.Hide();
        SetProcess(false);
    }

    public override void _EnterTree() => HudButton.PadKeysChanged += RedrawLabels;

    public override void _ExitTree() => HudButton.PadKeysChanged -= RedrawLabels;

    private void RedrawLabels() => _labelsLayer.QueueRedraw();

    public bool IsOpen() => _canvas.Visible;

    /// <summary>What the last ring opened holds; it stays after the ring closes (a cancel reads it).</summary>
    public RingPurpose Purpose { get; private set; }

    /// <summary>A prompt's ring is open: the Core waits on its question.</summary>
    public bool AsksPrompt() => IsOpen() && Purpose == RingPurpose.Prompt;

    /// <summary>The world and the HUD behind the open ring are blurred (a prompt's ring). For tests.</summary>
    public bool Blurs() => IsOpen() && _blur.Visible;

    /// <summary>The ring's disc on screen, at its full size (the pop-in scales up to it).</summary>
    public Rect2 RingRect() => new(_center - new Vector2(OUTER, OUTER), new Vector2(2 * OUTER, 2 * OUTER));

    /// <summary>Opened by the game itself (a locked door), not by the player.</summary>
    public bool ByGame => _byGame;

    /// <summary>Open at a screen point; `held` when the button or finger is down now.</summary>
    /// <param name="purpose">A Tile's Commands (1…9 pick them) or a prompt's answers (they keep their own keys).</param>
    /// <param name="up">A direction ring's Up: the middle's top band (LB on the pad); `down` its bottom (RB).</param>
    /// <param name="byGame">The game opened it, not the player: a top-row digit closes it and goes on as a count.</param>
    /// <param name="aim">The label of the entry aimed as it opens (the first entry when none has it), or null for none.</param>
    public void Open(Vector2 at, IReadOnlyList<CommandEntry> entries, string title = "", bool held = true, CommandEntry? center = null,
        RingPurpose purpose = RingPurpose.Commands, CommandEntry? up = null, CommandEntry? down = null, bool byGame = false,
        string? aim = null)
    {
        Purpose = purpose;
        _byGame = byGame;
        _holdSearch = -1;
        _up = up;
        _down = down;
        _inner = Split ? SplitInner : INNER;
        _ringMat.SetShaderParameter("inner_r", _inner);
        _ringMat.SetShaderParameter("split_half", Split ? BandHalf : 0.0f);
        Vector2 size = _canvas.GetViewportRect().Size;
        var disc = new Vector2(OUTER, OUTER);
        _center = HudTip.KeepInSafeArea(at - disc, 2 * disc, size) + disc; // clear of a phone's camera cutout
        _ringRoot.Position = _center - new Vector2(RING_R, RING_R);
        _stack.Clear();
        _held = held;
        _pressedAt = at;
        _centerEntry = center;
        _stickFree = held || (PadInput.Stick(false) == Vector2.Zero && PadInput.Stick(true) == Vector2.Zero);
        bool blurred = _canvas.Visible && _blur.Visible; // the Core asks again: the blur stays
        _canvas.Show();
        _blur.Visible = purpose == RingPurpose.Prompt; // a Tile's Commands keep the view (developer's choice 2026-12-11)
        if (_blur.Visible && !blurred && IsInsideTree())
        {
            _blurTween?.Kill();
            _blurTween = CreateTween().SetEase(Tween.EaseType.Out).SetTrans(Tween.TransitionType.Cubic); // as the Hub's
            HudTheme.FadeBlur(_blur, _blurTween, 0f);
        }
        ShowRing(entries, title);
        if (aim != null && entries.Count > 0) // aimed from the start: Ⓐ picks it at once (the locked door's last pick, agent-tester issue 83)
            AimIndex(Mathf.Max(0, Enumerable.Range(0, entries.Count).FirstOrDefault(k => entries[k].Label == aim, -1)));
        SetProcess(_held);
    }

    /// <summary>An entry picked (not a More… one: that opens its ring).</summary>
    public event System.Action<CommandEntry>? Chosen;

    /// <summary>The ring closed (picked, cancelled, or closed by another key or view).</summary>
    public event System.Action? Closed;

    public void Close()
    {
        bool was = _canvas.Visible;
        _canvas.Hide();
        _stack.Clear();
        _held = false;
        _holdSearch = -1;
        SetProcess(false);
        if (was)
            Closed?.Invoke();
    }

    /// <summary>The labels of the ring now shown, in order from the top, clockwise.</summary>
    public Godot.Collections.Array Labels()
    {
        var result = new Godot.Collections.Array();
        for (int i = 0; i < _entries.Count; i++)
            result.Add(LabelOf(i));
        return result;
    }

    /// <summary>One entry as drawn: its words, keycap, whether it is aimed or dimmed, and its middle on screen.</summary>
    public readonly record struct DrawnEntry(string Label, string? Key, bool Aimed, bool Offered, Vector2 Point);

    /// <summary>
    /// Counts every ring shown (a More… ring too): an entry's place holds only while its ring's count does. For the
    /// agent testers.
    /// </summary>
    public static int Shown { get; private set; }

    /// <summary>
    /// The ring as drawn, for the agent testers' text view: its centre text and each entry (the wedges, then a direction
    /// ring's Up, Self and Down in the middle).
    /// </summary>
    public (string Centre, IReadOnlyList<DrawnEntry> Entries) Drawn()
    {
        var list = Enumerable.Range(0, _entries.Count)
            .Select(k => new DrawnEntry(LabelOf(k), CapOf(k), k == _hover, _entries[k].Offered, EntryPoint(k))).ToList();
        foreach (var (entry, band) in MiddleExtras())
            list.Add(new DrawnEntry(entry.Label, CapOf(entry), _band == band, entry.Offered, _center + new Vector2(0, BandOffset(band))));
        if (_stack.Count == 0 && _centerEntry is { } self)
            list.Add(new DrawnEntry(self.Label, null, _band == 1, self.Offered, _center));
        return (CentreText(), list);
    }

    /// <summary>How far below the centre a middle band's words sit (Up's above: negative).</summary>
    private float BandOffset(int band) => (band - 1) * (BandHalf + (_inner - BandHalf) * 0.5f);

    /// <summary>A direction ring's middle is split in three bands: Up, Self, Down.</summary>
    private bool Split => _up != null || _down != null;

    /// <summary>An entry's alpha: dimmed when its prompt left it out.</summary>
    private static float AlphaOf(CommandEntry e) => e.Offered ? 1.0f : HudTheme.FadedAlpha;

    /// <summary>Up and Down, with their bands, while the root ring has them.</summary>
    private IEnumerable<(CommandEntry Entry, int Band)> MiddleExtras()
    {
        if (_stack.Count > 0)
            yield break;
        if (_up != null)
            yield return (_up, 0);
        if (_down != null)
            yield return (_down, 2);
    }

    /// <summary>The words in the middle: the ring's title, with a back mark in a More… ring.</summary>
    private string CentreText() => _stack.Count == 0 ? _title : "‹ " + _title;

    private void ShowRing(IReadOnlyList<CommandEntry> entries, string title)
    {
        Shown++;
        _entries = entries;
        _title = title;
        _hover = -1;
        _band = -1;
        _dwell = 0.0f;
        SyncShader();
        _labelsLayer.QueueRedraw();
        PlayPop();
    }

    private void SyncShader()
    {
        _ringMat.SetShaderParameter("count", _entries.Count);
        _ringMat.SetShaderParameter("hover_idx", _hover);
        _ringMat.SetShaderParameter("dwell_ratio", Mathf.Clamp(_dwell / DWELL, 0.0f, 1.0f));
        bool centerActive = _stack.Count > 0 || _centerEntry != null;
        _ringMat.SetShaderParameter("center_active", centerActive ? 1.0f : 0.0f);
        _ringMat.SetShaderParameter("center_band", _band);
    }

    private void PlayPop()
    {
        _popTween?.Kill();
        if (!IsInsideTree())
            return;
        _ringRoot.Scale = new Vector2(PopFromScale, PopFromScale);
        _ringRoot.Modulate = new Color(1, 1, 1, 0.0f);
        _popTween = CreateTween().SetParallel(true);
        _popTween.TweenProperty(_ringRoot, "scale", Vector2.One, 0.14)
            .SetTrans(Tween.TransitionType.Back).SetEase(Tween.EaseType.Out);
        _popTween.TweenProperty(_ringRoot, "modulate:a", 1.0f, 0.10)
            .SetTrans(Tween.TransitionType.Quad).SetEase(Tween.EaseType.Out);
    }

    /// <summary>Screen point in the middle of entry `k`: tests and gamepads aim there.</summary>
    public Vector2 EntryPoint(int k) =>
        _center + Vector2.FromAngle(AngleOf(k)) * MidRadius;

    private float AngleOf(int k) => -Mathf.Pi / 2.0f + Mathf.Tau * k / _entries.Count;

    private int IndexAt(Vector2 p)
    {
        Vector2 v = p - _center;
        if (v.Length() < _inner || _entries.Count == 0)
            return -1;
        float step = Mathf.Tau / _entries.Count;
        return Mathf.PosMod(Mathf.RoundToInt((v.Angle() + Mathf.Pi / 2.0f) / step), _entries.Count);
    }

    public override void _Input(InputEvent e)
    {
        if (!IsOpen())
            return;

        if (e is InputEventKey key)
        {
            if (!key.Pressed)
                return;
            if (key.Echo)
            {
                GetViewport().SetInputAsHandled(); // a move key held into a locked door: let go first, as the stick
                return;
            }
            var code = key.PhysicalKeycode != Key.None ? key.PhysicalKeycode : key.Keycode; // AZERTY's top row too
            int n = (int)(code - Key.Key0); // the top row only: the keypad's digits are moves
            if (Purpose == RingPurpose.Commands && !_byGame && n is >= 1 and <= 9 && !key.ShiftPressed && !key.CtrlPressed && !key.AltPressed && !key.MetaPressed)
            {
                GetViewport().SetInputAsHandled();
                if (n <= _entries.Count)
                    Pick(n - 1);
                return;
            }
            if (key.Keycode != Key.Escape)
            {
                Close(); // not handled: the key goes on to the game
                return;
            }
            GetViewport().SetInputAsHandled();
            BackOrDismiss();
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

        if (e is InputEventScreenTouch { Pressed: false } && _holdSearch >= 0)
        {
            int k = _holdSearch; // let go before the hold: one search
            _holdSearch = -1;
            Pick(k);
        }
        else if (e is InputEventMouseMotion mm)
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
            _hover = pos.DistanceTo(_pressedAt) < STILL ? -1 : IndexAt(pos);
            SyncShader();
            _labelsLayer.QueueRedraw();
            ReleasePick();
        }
        else if (((e is InputEventMouseButton mbPr && mbPr.Pressed)
                  || (e is InputEventScreenTouch stPr && stPr.Pressed)) && !_held)
        {
            bool left = e is InputEventScreenTouch || (e is InputEventMouseButton mb && mb.ButtonIndex == MouseButton.Left);
            Vector2 pos = e is InputEventMouseButton mb2 ? mb2.Position : ((InputEventScreenTouch)e).Position;
            int k = IndexAt(pos);
            bool middle = (pos - _center).Length() < _inner;
            if (e is InputEventScreenTouch && k >= 0 && IsSearch(_entries[k]))
            {
                _holdSearch = k; // picked on release, or searches on once held (issue 45: touch had no long search)
                _holdSince = Time.GetTicksMsec();
                SetProcess(true);
            }
            else if (left && k >= 0)
            {
                Pick(k);
            }
            else if (left && middle && _stack.Count == 0 && BandEntry(BandAt(pos)) is { } extra)
            {
                PickCenter(extra);
            }
            else if (left && middle && _centerEntry is { } center && _stack.Count == 0)
            {
                PickCenter(center);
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
    /// Gamepad: a stick tilted far aims (the entry stays aimed as it falls back and is let go); the D-pad aims its way,
    /// and on a Command ring with an entry aimed Left and Right step to the previous and next entry (six entries leave
    /// some between the D-pad's four ways). A direction ring's D-pad keeps its compass. A picks (or the middle entry),
    /// B goes back or closes, Ⓨ picks the entry whose keycap shows it (Search).
    /// </summary>
    /// <summary>The entry a face button runs by itself (<see cref="PadInput.FaceButtonOf"/>: Search's Ⓨ), or null.</summary>
    private int? FaceButtonEntry()
    {
        for (int k = 0; k < _entries.Count; k++)
            if (PadInput.FaceButtonOf(_entries[k]) != null)
                return k;
        return null;
    }

    private void HandlePad(InputEvent e)
    {
        if (e is InputEventJoypadButton jb)
        {
            if (!jb.Pressed)
                return;
            switch (jb.ButtonIndex)
            {
                case JoyButton.A when _hover >= 0:
                    Pick(_hover);
                    break;
                case JoyButton.A when _centerEntry is { } center && _stack.Count == 0:
                    PickCenter(center);
                    break;
                case JoyButton.B:
                    BackOrDismiss();
                    break;
                case JoyButton.LeftShoulder when _stack.Count == 0 && _up is { } up:
                    PickCenter(up);
                    break;
                case JoyButton.RightShoulder when _stack.Count == 0 && _down is { } down:
                    PickCenter(down);
                    break;
                case JoyButton.Y when Purpose == RingPurpose.Commands && FaceButtonEntry() is int y:
                    Pick(y); // the entry whose cap shows Ⓨ: one search, as the entry does (the map's Ⓨ holds on)
                    break;
                case JoyButton.DpadLeft or JoyButton.DpadRight when Purpose == RingPurpose.Commands && _hover >= 0:
                    AimIndex(Mathf.PosMod(_hover + PadInput.Dir(jb.ButtonIndex).X, _entries.Count));
                    break;
                case JoyButton.DpadUp or JoyButton.DpadDown or JoyButton.DpadLeft or JoyButton.DpadRight:
                    Aim(_center + (Vector2)PadInput.Dir(jb.ButtonIndex) * MidRadius);
                    break;
            }
            return;
        }

        Vector2 v = PadInput.Stick(false);
        if (v == Vector2.Zero)
            v = PadInput.Stick(true);
        if (!_stickFree)
        {
            _stickFree = v == Vector2.Zero; // let go once before it aims
            return;
        }
        if (PadDirection.Aims(v.X, v.Y))
            Aim(_center + v.Normalized() * MidRadius);
    }

    private void Aim(Vector2 p)
    {
        AimIndex(IndexAt(p));
        int band = (p - _center).Length() < _inner && _stack.Count == 0 && Split ? BandAt(p) : -1;
        if (band != _band)
        {
            _band = band;
            SyncShader();
            _labelsLayer.QueueRedraw();
        }
    }

    /// <summary>The middle's band at a point: 0 over Self's (Up), 1 Self's, 2 under it (Down).</summary>
    private int BandAt(Vector2 p)
    {
        float dy = p.Y - _center.Y;
        return dy < -BandHalf ? 0 : dy > BandHalf ? 2 : 1;
    }

    /// <summary>Up or Down for its band, when the ring has it; null for Self's band.</summary>
    private CommandEntry? BandEntry(int band) => band switch { 0 => _up, 2 => _down, _ => null };

    private void AimIndex(int h)
    {
        if (h != _hover)
        {
            _hover = h;
            _dwell = 0.0f;
            SyncShader();
            _labelsLayer.QueueRedraw();
        }
    }

    /// <summary>The held ring let go (right button or touch): the aimed entry, if any, is picked.</summary>
    private void ReleasePick()
    {
        _held = false;
        SetProcess(false);
        if (_hover >= 0)
            Pick(_hover);
    }

    /// <summary>A middle entry (Self, Up or Down in a direction ring) picked.</summary>
    private void PickCenter(CommandEntry center)
    {
        Close();
        Chosen?.Invoke(center);
    }

    /// <summary>Esc or B: the ring this one opened from, or none.</summary>
    private void BackOrDismiss()
    {
        if (_stack.Count == 0)
            Dismiss();
        else
            Back();
    }

    private string LabelOf(int k) => _entries[k].Label;

    private void Dismiss()
    {
        Close();
        EmitSignal(SignalName.cancelled);
    }

    /// <summary>Search on a Tile's ring: a touch held on it searches on (<see cref="PadDirection.HeldSearchCount"/> turns), as a held Ⓨ.</summary>
    private bool IsSearch(CommandEntry e) => Purpose == RingPurpose.Commands && e.Keys is [var key] && key == 's';

    public override void _Process(double delta)
    {
        if (IsOpen() && _holdSearch >= 0 && Time.GetTicksMsec() - _holdSince >= PadDirection.SearchHoldSeconds * 1000)
        {
            var many = _entries[_holdSearch] with { Keys = (PadDirection.HeldSearchCount + "s").Select(c => (int)c).ToArray() };
            Close();
            Chosen?.Invoke(many);
            return;
        }
        if (!IsOpen() || !_held || _hover < 0)
            return;
        if (_entries[_hover].More == null)
            return;
        _dwell += (float)delta;
        SyncShader();
        if (_dwell >= DWELL)
            Pick(_hover);
    }

    private void Pick(int k)
    {
        var entry = _entries[k];
        if (entry.More is { } more)
        {
            _stack.Push((_entries, _title));
            string label = entry.Label;
            if (label.EndsWith("…"))
                label = label[..^1];
            ShowRing(more, label);
            return;
        }
        Close();
        Chosen?.Invoke(entry);
    }

    private void Back()
    {
        var (entries, title) = _stack.Pop();
        ShowRing(entries, title);
    }

    private static Texture2D? IconFor(string label)
    {
        label = TileCommands.WithoutSide(label);
        if (CommandIcons.TryGetValue(label, out var k))
            return HudTheme.LoadIcon(k);
        if (ExtraIcons.TryGetValue(label, out var ek))
            return HudTheme.LoadIcon(ek);
        return null;
    }

    private void Paint()
    {
        int n = _entries.Count;
        if (n == 0)
            return;

        Vector2 midPt = new(RING_R, RING_R);

        for (int k = 0; k < n; k++)
        {
            bool hov = k == _hover;
            string label = LabelOf(k);
            Vector2 dir = Vector2.FromAngle(AngleOf(k));
            Vector2 at = midPt + dir * (MidRadius + (hov ? HoverPush : 0.0f));
            float alpha = AlphaOf(_entries[k]);

            var icon = IconFor(label);
            if (icon != null)
            {
                var iconRect = new Rect2(at.X - LabelIconSize * 0.5f, at.Y - LabelIconRise, LabelIconSize, LabelIconSize);
                _labelsLayer.DrawTextureRect(icon, iconRect, false, (hov ? HudTheme.GoldAccent : HudTheme.BronzeBright) with { A = alpha });
            }
            string? cap = CapOf(k);
            PaintLabel(at, icon != null ? BaselineUnderIcon : BaselineDrop, label, cap, hov, alpha, LabelWidth);
            if (!HudButton.KeysShown && cap == null && IsSearch(_entries[k])) // touch: no keycap, so the hold is named under the words
            {
                string hold = "hold: " + PadDirection.HeldSearchCount;
                var pos = new Vector2(at.X - LabelWidth * 0.5f, at.Y + BaselineUnderIcon + HudTheme.TextSmall);
                _labelsLayer.DrawStringOutline(HudButton.SerifFont, pos, hold, HorizontalAlignment.Center, LabelWidth, HudTheme.TextSmall,
                    HudTheme.OverViewOutline, HudTheme.OverViewOutlineColor);
                _labelsLayer.DrawString(HudButton.SerifFont, pos, hold, HorizontalAlignment.Center, LabelWidth, HudTheme.TextSmall,
                    HudTheme.MutedSepia);
            }
        }

        // A direction ring's middle: Up over Self, Down under it, each in its band.
        float cw = (_inner - CentrePad) * 2.0f; // the middle's words' room
        foreach (var (entry, band) in MiddleExtras())
        {
            var at = midPt + new Vector2(0, BandOffset(band) - BandLabelLift);
            PaintLabel(at, BaselineDrop, entry.Label, CapOf(entry), _band == band, AlphaOf(entry), cw);
        }

        string mid = CentreText();
        if (!string.IsNullOrEmpty(mid))
        {
            Vector2 cPos = new(midPt.X - cw * 0.5f, midPt.Y + BaselineDrop);
            Color cCol = _stack.Count > 0 || (_band == 1 && Split) ? HudTheme.GoldAccent : HudTheme.BronzeBright;
            if (_stack.Count == 0 && _centerEntry is { Offered: false })
                cCol.A = HudTheme.FadedAlpha;
            var (cText, cSize) = Fit(mid, cw);
            _labelsLayer.DrawStringOutline(HudButton.SerifFont, cPos, cText, HorizontalAlignment.Center, cw, cSize, HudTheme.OverViewOutline, HudTheme.OverViewOutlineColor with { A = HudTheme.OverViewOutlineColor.A * cCol.A });
            _labelsLayer.DrawString(HudButton.SerifFont, cPos, cText, HorizontalAlignment.Center, cw, cSize, cCol);
        }
    }

    /// <summary>A label at `at`: its keycap and words centred as one, the words fit to `width`; dimmed by `alpha`.</summary>
    private void PaintLabel(Vector2 at, float baselineDrop, string label, string? cap, bool hov, float alpha, float width)
    {
        Color fg = (hov ? HudTheme.GoldAccent : HudTheme.ParchmentText) with { A = alpha };
        float capRoom = cap == null ? 0 : HudButton.KeycapWidth(cap) + HudTheme.SpaceS;
        var (shown, fontSize) = Fit(label, width - capRoom);
        float textW = HudButton.SerifFont.GetStringSize(shown, HorizontalAlignment.Left, -1, fontSize).X;
        float left = at.X - (capRoom + textW) * 0.5f; // the cap and the words centred as one label
        Vector2 textPos = new(left + capRoom, at.Y + baselineDrop);
        _labelsLayer.DrawStringOutline(HudButton.SerifFont, textPos, shown, HorizontalAlignment.Left, -1, fontSize, HudTheme.OverViewOutline,
            HudTheme.OverViewOutlineColor with { A = HudTheme.OverViewOutlineColor.A * alpha });
        _labelsLayer.DrawString(HudButton.SerifFont, textPos, shown, HorizontalAlignment.Left, -1, fontSize, fg);
        if (cap != null)
        {
            float top = HudButton.CapsMid(textPos.Y, fontSize) - HudButton.KeycapHeight * 0.5f;
            HudButton.DrawKeycap(_labelsLayer, new Vector2(left, top), cap, (hov ? HudTheme.GoldAccent : HudTheme.BronzeMid) with { A = alpha });
        }
    }

    /// <summary>
    /// The key in entry `k`'s keycap: its number (1…9) on a Command ring the player opened; on a prompt's ring the answer's
    /// own key (y, n, a direction). While the pad was used last (its buttons type neither) only a Command ring's entry
    /// that a face button sends by itself on the map has one: that button (Search's Ⓨ), to teach the shortcut, on a
    /// phone too, where it is the only cap (no numbers or answer keys there).
    /// </summary>
    private string? CapOf(int k)
    {
        if (HudButton.PadKeys())
            return Purpose == RingPurpose.Commands ? PadInput.FaceButtonOf(_entries[k]) : null;
        if (!HudButton.KeysShown)
            return null;
        if (Purpose == RingPurpose.Commands)
            return k < 9 && !_byGame ? (k + 1).ToString() : null;
        return _entries[k].Keys is { Length: 1 } keys ? KeyCodes.Cap(keys[0]) : null;
    }

    /// <summary>Up's or Down's keycap: its key (&lt;, &gt;), or LB / RB while the pad was used last.</summary>
    private string? CapOf(CommandEntry extra)
    {
        if (HudButton.PadKeys())
            return extra == _up ? HudButton.PadPrevKey : HudButton.PadNextKey;
        if (!HudButton.KeysShown)
            return null;
        return extra.Keys is { Length: 1 } keys ? KeyCodes.Cap(keys[0]) : null;
    }

    /// <summary>`text` at TextBody if it fits `width`, else TextSmall, else TextSmall cut short with "…".</summary>
    private static (string Text, int Px) Fit(string text, float width)
    {
        var font = HudButton.SerifFont;
        float Width(string t, int px) => font.GetStringSize(t, HorizontalAlignment.Left, -1, px).X;
        if (Width(text, HudTheme.TextBody) <= width)
            return (text, HudTheme.TextBody);
        string t = text;
        while (t.Length > 1 && Width(t + (t == text ? "" : "…"), HudTheme.TextSmall) > width)
            t = t[..^1].TrimEnd();
        return (t == text ? text : t + "…", HudTheme.TextSmall);
    }
}
