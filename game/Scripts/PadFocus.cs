using System.Linq;
using Godot;
using NetHack3D.Core;

namespace NetHack3D;

/// <summary>
/// The gamepad's focus on the HUD (HudFocus) and its look: a gold glow frame on the focused
/// slot, item or minimap tile, and the whole focused area faintly lit. LB/RB step through the
/// areas, the D-pad moves inside one, A acts on what is focused, Y edits a hotbar slot, B goes
/// back (closing an open list first). On the map nothing is drawn and the pad works as before.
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
        HudArea.Minimap => _main.Minimap.GetGlobalRect(),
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
            HotbarTab: System.Array.IndexOf(Hotbar.TABS, _main.Hotbar.Tab()));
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
                _main.Inventory.OpenVerbs(Letter());
                FocusFirstButton(_main.Inventory);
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
            if (b.IsVisibleInTree() && !b.IsQueuedForDeletion())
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
        if (_focus.Area == HudArea.Minimap)
            mini.Cursor = _focus.Cursor;
        else if (!_main.Getpos.IsOpen())
            mini.Cursor = null;
        mini.QueueRedraw();
        _canvas.QueueRedraw();
    }

    public override void _Process(double delta)
    {
        if (_focus.Area != HudArea.Map)
            _canvas.QueueRedraw(); // tiles move when the column rebuilds
    }

    /// <summary>Look B: the area faintly lit, a soft glow round the focused thing.</summary>
    private void DrawFrame()
    {
        if (!FrameShown())
            return;
        _canvas.DrawRect(AreaRect().Grow(3), new Color(Gold, 0.35f), false, 1.5f);
        var item = ItemRect();
        for (int i = 4; i >= 1; i--)
            _canvas.DrawRect(item.Grow(2 + i * 2), new Color(Gold, 0.10f), false, 3);
        _canvas.DrawRect(item.Grow(2), Gold, false, 3);
        _canvas.DrawRect(item, new Color(Gold, 0.12f));
    }
}
