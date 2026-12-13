using System;
using System.Collections.Generic;
using Godot;
using NetHack3D.Core;

namespace NetHack3D;

/// <summary>
/// The Here panel, at the bottom centre under the vitals: what lies on the Hero's own Tile (its feature and objects, as ':'
/// would show them) over its quick actions (HereActions) and "Other…". The buttons share the row's
/// width, the Primary (the default action) first, Other… last. Other… swaps the things for the Tile's
/// commands, as Rows under the title, and the buttons for Back. A button names its key, or its pad
/// button (Ⓧ the first action, Ⓐ Other…, Ⓑ Back) while a pad is connected.
/// Tab on the map gives it the keys (KeysStart): the keys' cursor walks its buttons (and Other…'s Rows),
/// Enter/Space press; Esc or any other key takes it away (.scratch/keyboard-cursor/spec.md).
/// Hidden when the Tile holds nothing worth it. As wide as the vitals, at every screen width; it grows
/// upward from PanelGap over the vitals (which keep to the screen's bottom line).
/// On a phone or tablet (Folds) it folds to its title row on every new Tile, as wide as its words, so it doesn't
/// cover the map: a tap opens it, a tap on the open panel's title row or anywhere outside it folds it again, and it stays as it is while
/// the Hero stays on the Tile. On a desktop it folds so on stairs alone (agent-tester issue 99: a veteran met it on
/// every staircase), and a click opens it. While a pad is connected it opens on every new Tile, so Ⓧ's button shows, and Ⓑ on the
/// map folds it until the next Tile (PadFold; agent-tester issue 29: on the Oracle's statues it covered the map).
/// </summary>
public partial class HerePanel : PanelContainer
{
    public const int Rows = 4;
    public const float Width = Vitals.WIDTH;
    /// <summary>The panel's bottom, pixels above the screen's bottom: PanelGap over the vitals.</summary>
    public static float FromBottom => HudTheme.BottomEdge + Vitals.HEIGHT + HudTheme.PanelGap;
    private const float OtherColumn = 160; // the Other… Rows go in columns at least this wide, so the panel stays low

    private readonly Label _title = HudText.Make(TextRole.Subtitle);
    private readonly VBoxContainer _rows = new();
    private readonly Label _more = HudText.Make(TextRole.Hint);
    private readonly HBoxContainer _buttons = new();
    private IReadOnlyList<CommandEntry> _actions = Array.Empty<CommandEntry>();
    private readonly GridContainer _other = new() { Columns = Math.Max(1, (int)((Width - 2 * HudTheme.PanelPad) / OtherColumn)) }; // the Tile's commands, while Other… is open
    private readonly MarginContainer _otherPad = new();
    private readonly List<CommandEntry> _otherEntries = new();
    private readonly KeyCursor _cursor = new(0);
    private bool _keys; // Tab gave the panel the keys
    // The title row: the title, then (Folds, or folded on stairs on a desktop) a chevron, down to fold, up to open; the whole row is the tap target.
    private readonly HBoxContainer _head = new() { MouseFilter = MouseFilterEnum.Pass };
    private readonly TextureRect _chevron = HudTheme.MakeIconRect("ui_chevron_down", new Vector2(HudTheme.IconCommand, HudTheme.IconCommand), HudTheme.BronzeBright)!;
    private readonly ColorRect _divider = HudTheme.Divider();
    private bool _folds = WindowFit.Mobile; // developer's choice 2026-12-11
    private bool _folded;
    private bool _pressing; // a press began on the title row: its release toggles the fold
    private (int Dnum, int Depth, TilePos Hero)? _tile; // the last Snapshot's Tile: a new one folds the panel

    /// <summary>Whether the panel folds to its title row on every new Tile: on a phone or tablet. Tests set it.</summary>
    public bool Folds
    {
        get => _folds;
        internal set
        {
            _folds = value;
            if (!value)
                SetFolded(false);
            Fit();
        }
    }

    /// <summary>Folded to its title row (Folds, stairs on a desktop, or Ⓑ on a pad). For tests.</summary>
    public bool Folded => _folded;

    /// <summary>Whether the action buttons show (not while folded). For tests.</summary>
    public bool ButtonsShown() => _buttons.IsVisibleInTree();

    /// <summary>Whether the title row's chevron shows. For tests.</summary>
    public bool ChevronShown() => _chevron.IsVisibleInTree();

    /// <summary>The pointer's shape over the folded panel or its title row. For tests.</summary>
    public CursorShape HeadCursor() => _head.MouseDefaultCursorShape;

    /// <summary>The title row, the tap that folds or opens the panel. For tests.</summary>
    public Rect2 HeadRect() => _head.GetGlobalRect();

    /// <summary>For tests: the title's words.</summary>
    public string TitleText() => _title.Text;

    /// <summary>For tests: the things' rows' words, then the "+N more" line's if it shows.</summary>
    public List<string> RowTexts()
    {
        var list = new List<string>();
        foreach (var c in _rows.GetChildren())
            if (c is Label l)
                list.Add(l.Text);
        if (_hasMore)
            list.Add(_more.Text.Trim());
        return list;
    }

    /// <summary>An action button: its entry's keys go to the Core.</summary>
    public event Action<CommandEntry>? Chosen;

    /// <summary>"Other…" pressed: Main answers with OpenOther.</summary>
    public event Action? Other;

    /// <summary>A Row of the Other… commands: its entry's keys go to the Core.</summary>
    public event Action<CommandEntry>? OtherChosen;

    public HerePanel()
    {
        MouseFilter = MouseFilterEnum.Stop;
        HudTheme.ApplyDockedFrame(this);
        CustomMinimumSize = new Vector2(Width, HudTheme.BottomRow); // at least the bottom row's height
        var v = new VBoxContainer();
        v.AddThemeConstantOverride("separation", HudTheme.HeadingGap);
        _rows.AddThemeConstantOverride("separation", HudTheme.RowGap);
        Clip(_title);
        _title.VerticalAlignment = VerticalAlignment.Center;
        _chevron.SizeFlagsVertical = SizeFlags.ShrinkCenter;
        _head.CustomMinimumSize = new Vector2(0, HudTheme.IconButton); // a finger's target
        _head.AddThemeConstantOverride("separation", HudTheme.SpaceM);
        _head.AddChild(_title);
        _head.AddChild(_chevron);
        var what = new VBoxContainer { SizeFlagsVertical = SizeFlags.ExpandFill }; // grows, so the buttons keep to the bottom
        what.AddThemeConstantOverride("separation", HudTheme.HeadingGap);
        what.AddChild(_head);
        what.AddChild(_rows);
        what.AddChild(_more);
        // The Rows' words line up with the title: their own inset goes into the panel's padding.
        _other.AddThemeConstantOverride("v_separation", HudTheme.RowGap);
        _other.AddThemeConstantOverride("h_separation", HudTheme.SpaceM);
        _otherPad.AddThemeConstantOverride("margin_left", -HudButton.RowInset);
        _otherPad.AddThemeConstantOverride("margin_right", -HudButton.RowInset);
        _otherPad.AddChild(_other);
        _otherPad.Hide();
        what.AddChild(_otherPad);
        v.AddChild(what);
        v.AddChild(_divider);
        _buttons.AddThemeConstantOverride("separation", HudTheme.SpaceM);
        v.AddChild(_buttons);
        AddChild(v);
        Hide();
    }

    /// <summary>Swaps the things for the Tile's commands under the title, the buttons for Back; the pad gets the first Row.</summary>
    public void OpenOther(IEnumerable<CommandEntry> entries, bool pad)
    {
        if (!Visible)
            return;
        SetFolded(false);
        _otherEntries.Clear();
        _otherEntries.AddRange(entries);
        HudTheme.Clear(_other);
        for (int i = 0; i < _otherEntries.Count; i++)
        {
            int idx = i;
            var b = HudButton.Make(ButtonKind.Row, _otherEntries[i].Label, HudTheme.TextBody);
            b.Alignment = HorizontalAlignment.Left;
            b.SizeFlagsHorizontal = SizeFlags.ExpandFill;
            b.Pressed += () => PickOther(idx);
            HudButton.SetKey(b, OtherKey(i));
            _other.AddChild(b);
        }
        _otherPad.Show();
        Things();
        Buttons();
        Callable.From(Place).CallDeferred();
        OtherToggled?.Invoke();
        if (pad && _other.GetChildCount() > 0)
            _other.GetChild<Button>(0).GrabFocus();
        else if (_keys)
            _cursor.Show(); // on the first Row
    }

    public bool OtherOpen() => _otherPad.Visible;

    /// <summary>Other… opened or closed (Main.LayoutBottom: the hint banner gives way to it).</summary>
    public event System.Action? OtherToggled;

    /// <summary>The Other… Rows' words, in order.</summary>
    public Godot.Collections.Array OtherLabels()
    {
        var a = new Godot.Collections.Array();
        if (OtherOpen())
            foreach (var e in _otherEntries)
                a.Add(e.Label);
        return a;
    }

    /// <summary>Picks Row i of the Other… commands: the panel goes back and the entry goes out.</summary>
    public void PickOther(int i)
    {
        if (!OtherOpen() || i < 0 || i >= _otherEntries.Count)
            return;
        var e = _otherEntries[i];
        KeysStop();
        CloseOther();
        OtherChosen?.Invoke(e);
    }

    /// <summary>Pad A while Other… is open: presses whatever Button has the GUI focus (Ⓐ has no ui_accept; not checked to be one of the panel's lines); false when none has it.</summary>
    public bool PressFocused()
    {
        if (GetViewport().GuiGetFocusOwner() is not Button line)
            return false;
        line.EmitSignal(BaseButton.SignalName.Pressed);
        return true;
    }

    /// <summary>Back: the things and the buttons again.</summary>
    public void CloseOther()
    {
        if (!OtherOpen())
            return;
        _otherPad.Hide();
        _otherEntries.Clear();
        Things();
        Buttons();
        Callable.From(Place).CallDeferred();
        OtherToggled?.Invoke();
        if (_keys)
            _cursor.Show();
    }

    /// <summary>Whether the panel has the keys (Tab on the map gave them).</summary>
    public bool KeysOn() => _keys && Visible;

    /// <summary>Tab on the map: the keys' cursor on the Primary (or the first of Other…'s Rows).</summary>
    public void KeysStart()
    {
        if (!Visible)
            return;
        SetFolded(false);
        _keys = true;
        Cursor();
        _cursor.Show();
    }

    /// <summary>The keys go back to the game: no cursor.</summary>
    public void KeysStop()
    {
        if (!_keys)
            return;
        _keys = false;
        _cursor.Hide();
    }

    /// <summary>A key while the panel has them: Tab, Shift-Tab, the arrows, Enter, Space; false for any other.</summary>
    public bool Key(InputEventKey k) => _keys && _cursor.Key(k);

    /// <summary>The words on the button under the keys' cursor, or "" without one.</summary>
    public string CursorText() => KeysOn() ? _cursor.At?.Text ?? "" : "";

    /// <summary>The keys' cursor walks what shows: Other…'s Rows then Back, or the actions then Other….</summary>
    private void Cursor()
    {
        var list = new List<Button>();
        if (OtherOpen())
            foreach (var c in _other.GetChildren())
                list.Add((Button)c);
        foreach (var c in _buttons.GetChildren())
            list.Add((Button)c);
        _cursor.Replace(0, list.ToArray());
    }

    private bool _hasRows, _hasMore;

    /// <summary>The things on the Tile show unless Other… is open or the panel is folded.</summary>
    private void Things()
    {
        _rows.Visible = _hasRows && !OtherOpen() && !_folded; // an empty list would still take its gap
        _more.Visible = _hasMore && !OtherOpen() && !_folded;
    }

    /// <summary>Pad Ⓑ on the map: folds the open panel to its title row until the next Tile; false when there was none to fold.</summary>
    public bool PadFold()
    {
        if (!Visible || _folded)
            return false;
        SetFolded(true);
        return true;
    }

    /// <summary>A new game: the next Tile is a new one, the panel open until then.</summary>
    public void Reset()
    {
        _tile = null;
        SetFolded(false);
    }

    private void SetFolded(bool folded)
    {
        if (_folded == folded)
            return;
        _folded = folded;
        if (folded)
        {
            KeysStop();
            CloseOther();
        }
        _chevron.Texture = HudTheme.LoadIcon(folded ? "ui_chevron_up" : "ui_chevron_down");
        Things();
        Fit();
        Callable.From(Place).CallDeferred();
    }

    /// <summary>Folded: the title row alone, as wide as its words (at most the panel's width). Open: the whole panel.</summary>
    private void Fit()
    {
        _divider.Visible = !_folded;
        _buttons.Visible = !_folded;
        _chevron.Visible = _folds || _folded;
        _head.MouseDefaultCursorShape = _folds || _folded ? CursorShape.PointingHand : CursorShape.Arrow;
        MouseDefaultCursorShape = _folded ? CursorShape.PointingHand : CursorShape.Arrow; // the whole folded panel is the target
        CustomMinimumSize = _folded ? Vector2.Zero : new Vector2(Width, HudTheme.BottomRow);
        _title.CustomMinimumSize = new Vector2(_folded ? TitleWidth() : 0, 0); // a clipped label asks for no width of its own
    }

    /// <summary>The title's words' width, at most what the panel's width leaves beside the chevron.</summary>
    private float TitleWidth()
    {
        float words = HudButton.DisplayFont.GetStringSize(_title.Text, HorizontalAlignment.Left, -1, HudText.Size(TextRole.Subtitle)).X;
        return Mathf.Min(Mathf.Ceil(words), Width - 2 * HudTheme.PanelPad - HudTheme.IconCommand - HudTheme.SpaceM);
    }

    /// <summary>Folds: a press and release on the title row (anywhere on the folded panel) folds or opens it; folded on a desktop, it
    /// opens it. The chevron lights while pressed.</summary>
    public override void _GuiInput(InputEvent e)
    {
        if (!(_folds || _folded) || e is not InputEventMouseButton { ButtonIndex: MouseButton.Left } mb)
            return;
        var target = _folded ? new Rect2(Vector2.Zero, Size) : new Rect2(_head.GlobalPosition - GlobalPosition, _head.Size);
        bool on = target.HasPoint(mb.Position);
        if (mb.Pressed)
        {
            _pressing = on;
            if (!on)
                return;
            _chevron.Modulate = HudTheme.HoverGold;
            AcceptEvent();
            return;
        }
        if (!_pressing)
            return;
        _pressing = false;
        _chevron.Modulate = HudTheme.BronzeBright;
        if (on)
            SetFolded(!_folded);
        AcceptEvent();
    }

    /// <summary>Folds: a press outside the open panel that no menu, ring or card takes (the map's) folds it, and goes on to
    /// the game: it reaches here before Main's own (agent-tester issue 46: a phone has no Esc, and the open panel stands
    /// over the Hero).</summary>
    public override void _UnhandledInput(InputEvent e)
    {
        if (_folds && !_folded && IsVisibleInTree() && e is InputEventMouseButton { ButtonIndex: MouseButton.Left, Pressed: true } mb
            && !GetGlobalRect().HasPoint(mb.Position))
            SetFolded(true);
    }

    /// <summary>Other… row `i`'s key: Search's Ⓨ while the pad is used, as on the ring; else none.</summary>
    private string OtherKey(int i) =>
        HudButton.PadKeys() && PadInput.FaceButtonOf(_otherEntries[i]) is string cap ? cap : "";

    /// <summary>A pad came or went: with one the panel stays open, so Ⓧ's button shows; Other…'s Ⓨ follows.</summary>
    private void PadChanged()
    {
        if (HudButton.PadKeys())
            SetFolded(false);
        Buttons();
        for (int i = 0; i < _other.GetChildCount() && i < _otherEntries.Count; i++)
            if (_other.GetChild(i) is Button b)
                HudButton.SetKey(b, OtherKey(i));
    }

    public override void _EnterTree()
    {
        HudButton.PadKeysChanged += PadChanged;
        HudButton.PointerUsed += KeysStop;
        GetViewport().SizeChanged += Place;
    }

    public override void _ExitTree()
    {
        HudButton.PadKeysChanged -= PadChanged;
        HudButton.PointerUsed -= KeysStop;
        GetViewport().SizeChanged -= Place;
    }

    /// <summary>The quick actions on show, the first being Ⓧ's.</summary>
    public IReadOnlyList<CommandEntry> Actions => Visible ? _actions : Array.Empty<CommandEntry>();

    /// <summary>The buttons' words and keycaps, for tests: "Pick up [,]", "Other… [Ⓐ]".</summary>
    public List<string> ButtonTexts()
    {
        var list = new List<string>();
        foreach (var c in _buttons.GetChildren())
            list.Add(HudButton.KeyOf((Button)c) is var k && k != "" ? $"{((Button)c).Text} [{k}]" : ((Button)c).Text);
        return list;
    }

    public void Apply(Snapshot s)
    {
        _otherPad.Hide(); // a new Snapshot: the commands may have changed
        _otherEntries.Clear();
        var tile = (s.Dnum, s.Depth, s.Hero);
        if (_tile != tile)
            SetFolded((_folds || HereActions.OnStairs(s)) && !HudButton.PadKeys()); // stairs: for the keys too (agent-tester issue 99)
        _tile = tile;
        if (!HereActions.Worth(s))
        {
            KeysStop();
            Hide();
            _actions = Array.Empty<CommandEntry>();
            return;
        }
        _actions = HereActions.For(s);
        _title.Text = HereActions.Title(s);
        HudTheme.Clear(_rows); // out now, so the deferred Place doesn't measure them
        var (shown, more) = HereActions.Rows(s, Rows);
        for (int i = 0; i < shown; i++)
            _rows.AddChild(Row(s.Here[i]));
        _more.Text = more > 0 ? $"   +{more} more" : "";
        _hasMore = more > 0;
        _hasRows = shown > 0;
        Things();
        Buttons();
        Fit();
        Show();
        Callable.From(Place).CallDeferred();
    }

    /// <summary>A thing's row: its name (HereActions.ThingName), no map symbol.</summary>
    private static Label Row(InventoryItem it)
    {
        var name = HudText.Make(TextRole.ItemName);
        name.Text = HereActions.ThingName(it);
        Clip(name);
        return name;
    }

    /// <summary>A long name ends in "…" instead of widening the panel over the bottom centre.</summary>
    private static void Clip(Label l)
    {
        l.ClipText = true;
        l.TextOverrunBehavior = TextServer.OverrunBehavior.TrimEllipsis;
        l.SizeFlagsHorizontal = SizeFlags.ExpandFill;
    }

    private void Buttons()
    {
        HudTheme.Clear(_buttons);
        if (OtherOpen())
        {
            AddButton("Back", HudButton.BackKey(), ButtonKind.Secondary, CloseOther);
            if (_keys)
                Cursor();
            return;
        }
        // The Primary (the default action) first, Other… last.
        for (int i = 0; i < _actions.Count; i++)
        {
            var e = _actions[i];
            string key = HudButton.PadKeys() ? (i == 0 ? "Ⓧ" : "") : KeyCodes.Label(e.Keys ?? Array.Empty<int>());
            AddButton(e.Label, key, i == 0 ? ButtonKind.Primary : ButtonKind.Secondary, () =>
            {
                KeysStop(); // the action goes to the game, and so do the keys
                Chosen?.Invoke(e);
            });
        }
        AddButton("Other…", HudButton.PadKeys() ? "Ⓐ" : "", ButtonKind.Secondary, () => Other?.Invoke());
        if (_keys)
            Cursor();
    }

    /// <summary>An action button; the default action (Ⓧ on a pad) is the Primary.</summary>
    private void AddButton(string text, string key, ButtonKind kind, Action pressed)
    {
        var b = HudButton.Make(kind, text, HudTheme.TextBody);
        HudButton.SetKey(b, key);
        b.FocusMode = FocusModeEnum.None;
        b.SizeFlagsHorizontal = SizeFlags.ExpandFill; // the buttons share the row's whole width
        b.Pressed += pressed;
        _buttons.AddChild(b);
    }

    /// <summary>Centred over the vitals, growing upward; Main.LayoutBottom follows its Resized.</summary>
    private void Place()
    {
        var view = GetViewportRect().Size;
        var min = GetCombinedMinimumSize();
        Size = new Vector2(_folded ? min.X : Width, min.Y);
        Position = new Vector2((view.X - Size.X) / 2.0f, view.Y - Size.Y - FromBottom);
    }
}
