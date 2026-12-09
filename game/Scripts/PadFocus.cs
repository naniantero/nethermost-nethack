using System.Linq;
using Godot;
using NetHack3D.Bridge;
using NetHack3D.Core;

namespace NetHack3D;

/// <summary>
/// The gamepad's focus on the HUD (HudFocus) and its look: a gold glow frame on the focused
/// slot, item or minimap tile, and the whole focused area faintly lit. LB/RB step through the
/// areas, the D-pad moves inside one, A acts on what is focused, Y edits a hotbar slot, B goes
/// back (closing an open list first). On the map nothing is drawn and the pad works as before.
/// Hotbar Chords work from any area: a held trigger badges its slots, a face button uses one and
/// the D-pad left/right turns the page.
/// </summary>
public partial class PadFocus : CanvasLayer
{
    private static readonly Color Gold = MinimapView.CursorColor;

    private readonly HudFocus _focus = new();
    private readonly Control _canvas = new();
    private Main _main = null!;
    private ulong _dpadNext;

    public HudFocus Model => _focus;
    public HudArea Area => _focus.Area;

    public PadFocus()
    {
        Layer = 1; // with the HUD, added after it: drawn over it
        _canvas.SetAnchorsPreset(Control.LayoutPreset.FullRect);
        _canvas.MouseFilter = Control.MouseFilterEnum.Ignore;
        _canvas.Draw += DrawFrame;
        AddChild(_canvas);
    }

    public void Attach(Main main) => _main = main;

    /// <summary>How far a trigger goes down before it counts as held.</summary>
    public const float TriggerHeldAt = 0.5f;
    private bool _lt;
    private bool _rt;

    public bool TriggerHeld() => _lt || _rt;

    /// <summary>A trigger moved: track LT/RT and badge the slots they reach.</summary>
    public void Trigger(InputEventJoypadMotion m)
    {
        if (m.Axis is not (JoyAxis.TriggerLeft or JoyAxis.TriggerRight))
            return;
        bool held = m.AxisValue >= TriggerHeldAt;
        if (m.Axis == JoyAxis.TriggerLeft)
            _lt = held;
        else
            _rt = held;
        _main.Hotbar.ShowBadges(HotbarChord.Badges(_lt, _rt));
    }

    /// <summary>A pad button while a trigger is held; true when it was a Hotbar Chord.</summary>
    public bool Chord(JoyButton b)
    {
        if (!TriggerHeld())
            return false;
        FaceButton? face = b switch
        {
            JoyButton.A => FaceButton.A,
            JoyButton.B => FaceButton.B,
            JoyButton.X => FaceButton.X,
            JoyButton.Y => FaceButton.Y,
            _ => null,
        };
        if (face is FaceButton f && HotbarChord.Slot(_lt, _rt, f) is int slot)
            _main.Hotbar.Press(slot);
        else if (b is JoyButton.DpadLeft or JoyButton.DpadRight)
            _main.Hotbar.Turn(b == JoyButton.DpadRight ? 1 : -1);
        else
            return false;
        Changed();
        return true;
    }

    /// <summary>How long the focus rests on one thing before its tip shows.</summary>
    public const double TipDelay = 0.5;

    private Control? _tip;
    private string _tipText = "";
    private string _restKey = "";
    private double _rest;

    /// <summary>The text of the focused thing's tip on show, or "".</summary>
    public string ShownTip() => _tip != null ? _tipText : "";
    public Rect2 ShownTipRect() => _tip != null ? new Rect2(_tip.Position, _tip.Size) : new Rect2();

    public bool FrameShown() => _focus.Area != HudArea.Map && ItemRect().HasArea();

    /// <summary>The focused slot, item or minimap tile on screen (empty on the map).</summary>
    public Rect2 ItemRect()
    {
        switch (_focus.Area)
        {
            case HudArea.Hotbar:
                return _main.Hotbar.SlotNode(_focus.Slot).GetGlobalRect();
            case HudArea.Inventory:
                return _main.Inventory.Tile(Letter()) is Control t ? t.GetGlobalRect() : new Rect2();
            case HudArea.Minimap when _main.Minimap.IsCollapsed():
                return _main.Minimap.MapButton.GetGlobalRect();
            case HudArea.Minimap:
                var v = _main.Minimap.View;
                var p = v.GetGlobalRect().Position + v.PointOf(_focus.Cursor);
                float px = v.Size.X / MapConstants.Cols, py = v.Size.Y / MapConstants.Rows;
                return new Rect2(p - new Vector2(px, py) / 2, new Vector2(px, py));
            default:
                return new Rect2();
        }
    }

    private Rect2 AreaRect() => _focus.Area switch
    {
        HudArea.Hotbar => _main.Hotbar.GetGlobalRect(),
        HudArea.Inventory => _main.Inventory.GetGlobalRect(),
        HudArea.Minimap => _main.Minimap.FocusRect(),
        _ => new Rect2(),
    };

    public HudLayout Layout()
    {
        var groups = _main.Inventory.Groups();
        var sizes = new int[groups.Count];
        for (int i = 0; i < groups.Count; i++)
            sizes[i] = groups[i].AsGodotArray()[1].AsGodotArray().Count;
        return new HudLayout(
            HotbarSlots.Slots,
            Hotbar.TABS.Length,
            sizes,
            !_main.Inventory.IsCollapsed(),
            _main.CurrentSnapshot?.Hero ?? new TilePos(0, 0),
            HotbarTab: System.Array.IndexOf(Hotbar.TABS, _main.Hotbar.Tab()),
            HotbarPages: _main.Hotbar.PageCount(),
            HotbarPage: _main.Hotbar.Page(),
            MinimapCollapsed: _main.Minimap.IsCollapsed());
    }

    /// <summary>The letter of the focused Inventory tile, in the column's order.</summary>
    private string Letter()
    {
        int n = 0;
        foreach (var g in _main.Inventory.Groups())
            foreach (var l in g.AsGodotArray()[1].AsGodotArray())
                if (n++ == _focus.Tile)
                    return l.AsString();
        return "";
    }

    /// <summary>A pad button with no Menu, sheet or getpos open; true when the focus took it.</summary>
    public bool HandleButton(JoyButton b)
    {
        var layout = Layout();
        _focus.Fit(layout);
        if (b is JoyButton.LeftShoulder or JoyButton.RightShoulder)
        {
            CloseLists();
            _focus.Cycle(b == JoyButton.RightShoulder ? 1 : -1, layout);
            Changed();
            return true;
        }
        if (_focus.Area == HudArea.Map)
            return false;
        if (b is JoyButton.DpadUp or JoyButton.DpadDown or JoyButton.DpadLeft or JoyButton.DpadRight)
            return true; // moved in Poll, with repeat
        switch (b)
        {
            case JoyButton.B:
                if (_main.Inventory.VerbsOpen() || _main.Hotbar.EditOpen())
                    CloseLists();
                else
                    _focus.Focus(HudArea.Map, layout);
                break;
            case JoyButton.A when _main.Inventory.VerbsOpen() || _main.Hotbar.EditOpen():
                // The list's focused line; ui_accept has no pad button by default.
                if (_canvas.GetViewport().GuiGetFocusOwner() is Button line)
                    line.EmitSignal(BaseButton.SignalName.Pressed);
                break;
            case JoyButton.A:
                Act();
                break;
            case JoyButton.Y:
                if (_focus.Area == HudArea.Hotbar)
                {
                    _main.Hotbar.OpenEdit(_focus.Slot);
                    FocusFirstButton(_main.Hotbar);
                }
                break;
        }
        Changed();
        return true;
    }

    private void Act()
    {
        switch (_focus.Area)
        {
            case HudArea.Hotbar:
                _main.Hotbar.Press(_focus.Slot);
                break;
            case HudArea.Inventory:
                bool asking = _main.Inventory.Asking();
                _main.Inventory.Activate(Letter());
                if (!asking)
                    FocusFirstButton(_main.Inventory);
                break;
            case HudArea.Minimap when _main.Minimap.IsCollapsed():
                _main.OpenMapFromPad();
                break;
            case HudArea.Minimap:
                _main.Minimap.View.Click(_focus.Cursor);
                break;
        }
    }

    /// <summary>An open verbs or edit list takes the D-pad and A as GUI focus moves.</summary>
    private static void FocusFirstButton(Node root)
    {
        foreach (var b in root.FindChildren("*", nameof(Button), true, false).OfType<Button>())
        {
            if (b.IsVisibleInTree() && !b.IsQueuedForDeletion() && b.FocusMode != Control.FocusModeEnum.None)
            {
                b.GrabFocus();
                return;
            }
        }
    }

    private void CloseLists()
    {
        _main.Inventory.CloseVerbs();
        _main.Hotbar.CloseEdit();
    }

    /// <summary>The D-pad inside a focused area, repeating while held. True when it took the D-pad.</summary>
    public bool Poll()
    {
        if (_focus.Area == HudArea.Map)
            return false;
        if (_main.Inventory.VerbsOpen() || _main.Hotbar.EditOpen())
            return true; // the list's buttons have the D-pad
        if (TriggerHeld())
        {
            _dpadNext = 0;
            return true; // a Hotbar Chord's D-pad turns the page
        }
        var d = PadInput.Dpad();
        if (d == Vector2.Zero)
        {
            _dpadNext = 0;
            return true;
        }
        ulong now = Time.GetTicksMsec();
        if (_dpadNext != 0 && now < _dpadNext)
            return true;
        int tab = _focus.Tab;
        var layout = Layout();
        _focus.Fit(layout);
        _focus.Move((int)d.X, (int)d.Y, layout);
        if (_focus.Area == HudArea.Hotbar && _focus.Tab != tab)
            _main.Hotbar.SetTab(Hotbar.TABS[_focus.Tab]);
        else if (_focus.Area == HudArea.Hotbar && _focus.Page != _main.Hotbar.Page())
            _main.Hotbar.Turn(_focus.Page - _main.Hotbar.Page());
        Changed();
        _dpadNext = now + (ulong)(PadInput.RepeatSeconds * 1000.0 * (_dpadNext == 0 ? 2.0 : 1.0));
        return true;
    }

    /// <summary>The HUD changed (a Snapshot, the column toggled): keep the focus on something shown.</summary>
    public void Refit()
    {
        if (_main == null)
            return;
        _focus.Fit(Layout());
        Changed();
    }

    private void Changed()
    {
        var mini = _main.Minimap.View;
        if (_focus.Area == HudArea.Minimap && !_main.Minimap.IsCollapsed())
            mini.Cursor = _focus.Cursor;
        else if (!_main.Getpos.IsOpen())
            mini.Cursor = null;
        mini.QueueRedraw();
        _canvas.QueueRedraw();
        string key = $"{_focus.Area}:{_focus.Tab}:{_focus.Slot}:{_focus.Tile}:{_focus.Cursor}";
        if (key != _restKey)
        {
            _restKey = key;
            _rest = TipDelay;
            HideTip();
        }
        else if (_tip != null && TipContent().Text != _tipText)
        {
            HideTip(); // the thing changed under a resting focus (a Snapshot): show it anew
            _rest = 0;
        }
    }

    public override void _Process(double delta)
    {
        if (_focus.Area == HudArea.Map)
            return;
        _canvas.QueueRedraw(); // tiles move when the column rebuilds
        if (_main.Inventory.VerbsOpen() || _main.Hotbar.EditOpen())
        {
            HideTip();
            _rest = TipDelay;
            return;
        }
        if (_tip != null)
        {
            PlaceTip();
            return;
        }
        _rest -= delta;
        if (_rest <= 0)
            ShowTip();
    }

    /// <summary>The focused thing's tip: its text and its panel, built by the HUD's own tooltips.</summary>
    private (string Text, System.Func<Control?> Build) TipContent()
    {
        switch (_focus.Area)
        {
            case HudArea.Hotbar:
                var slot = _main.Hotbar.SlotNode(_focus.Slot);
                return (slot.TooltipText, () => slot._MakeCustomTooltip(slot.TooltipText) as Control);
            case HudArea.Inventory:
                if (_main.Inventory.Tile(Letter()) is not Control tile)
                    return ("", () => null);
                return (tile.TooltipText, () => tile._MakeCustomTooltip(tile.TooltipText) as Control);
            case HudArea.Minimap when _main.Minimap.IsCollapsed():
                return ("Map (A)", () => TextPanel("Map (A)"));
            case HudArea.Minimap:
                string text = TileTipText(_main.CurrentSnapshot, _focus.Cursor);
                return (text, () => TextPanel(text));
            default:
                return ("", () => null);
        }
    }

    /// <summary>A map tile's name and hint line, as the map's Tile Tip says them ("" on a plain tile).</summary>
    public static string TileTipText(Snapshot? s, TilePos tp)
    {
        if (s == null || TileCommands.IsPlain(s, tp, NetHackBridgeClient.GlyphName))
            return "";
        string text = TileCommands.Describe(s, tp, NetHackBridgeClient.GlyphName);
        var hint = TileCommands.Hint(s, tp);
        if (hint.Count > 0)
            text += "\n" + string.Join(" · ", hint);
        return text;
    }

    /// <summary>Plain lines in the hotbar's tip look (title line first).</summary>
    public static Control? TextPanel(string text)
    {
        var maker = new HotbarSlotTile();
        var panel = maker._MakeCustomTooltip(text) as Control;
        maker.Free();
        return panel;
    }

    private void ShowTip()
    {
        var (text, build) = TipContent();
        _rest = double.MaxValue; // once per rest
        if (text == "" || build() is not Control tip)
            return;
        tip.MouseFilter = Control.MouseFilterEnum.Ignore;
        _tip = tip;
        _tipText = text;
        _canvas.AddChild(tip);
        PlaceTip();
    }

    private void HideTip()
    {
        _tip?.QueueFree();
        _tip = null;
        _tipText = "";
    }

    /// <summary>Beside the focused thing, toward the middle of the screen: above or below on the
    /// hotbar and minimap, left or right in the inventory column.</summary>
    private void PlaceTip()
    {
        if (_tip == null)
            return;
        var r = ItemRect();
        var size = _tip.GetCombinedMinimumSize();
        var view = _canvas.GetViewportRect().Size;
        Vector2 at;
        if (_focus.Area == HudArea.Inventory)
        {
            float x = r.GetCenter().X > view.X / 2 ? r.Position.X - size.X - HudTheme.TipGap : r.End.X + HudTheme.TipGap;
            at = new Vector2(x, r.Position.Y);
        }
        else
        {
            float top = r.Position.Y;
            float x = r.GetCenter().X - size.X / 2;
            // The vitals sit right above the hotbar: a hotbar tip goes above them, not over the HP bar.
            var vitals = _main.Vitals.GetGlobalRect();
            if (_focus.Area == HudArea.Hotbar && x < vitals.End.X && x + size.X > vitals.Position.X)
                top = Mathf.Min(top, vitals.Position.Y);
            float y = r.GetCenter().Y > view.Y / 2 ? top - size.Y - HudTheme.TipGap : r.End.Y + HudTheme.TipGap;
            at = new Vector2(x, y);
        }
        _tip.Size = size;
        _tip.Position = new Vector2(
            Mathf.Clamp(at.X, 0, Mathf.Max(0, view.X - size.X)),
            Mathf.Clamp(at.Y, 0, Mathf.Max(0, view.Y - size.Y)));
    }

    /// <summary>Look B: the area faintly lit, a soft glow round the focused thing.</summary>
    private void DrawFrame()
    {
        if (!FrameShown())
            return;
        _canvas.DrawRect(AreaRect().Grow(3), new Color(Gold, 0.35f), false, 1.5f);
        DrawGlow(_canvas, ItemRect());
    }

    /// <summary>The focused thing's gold glow frame, drawn on `on` (whose origin is the screen's).</summary>
    public static void DrawGlow(CanvasItem on, Rect2 item)
    {
        for (int i = 4; i >= 1; i--)
            on.DrawRect(item.Grow(2 + i * 2), new Color(Gold, 0.10f), false, 3);
        on.DrawRect(item.Grow(2), Gold, false, 3);
        on.DrawRect(item, new Color(Gold, 0.12f));
    }
}
