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
/// </summary>
public partial class HerePanel : PanelContainer
{
    public const int Rows = 4;
    public const float Width = Vitals.WIDTH;
    /// <summary>The panel's bottom, pixels above the screen's bottom: PanelGap over the vitals.</summary>
    public const float FromBottom = HudTheme.Edge + Vitals.HEIGHT + HudTheme.PanelGap;
    private const float OtherColumn = 160; // the Other… Rows go in columns at least this wide, so the panel stays low

    private readonly Label _title = HudText.Make(TextRole.Subtitle);
    private readonly VBoxContainer _rows = new();
    private readonly Label _more = HudText.Make(TextRole.Hint);
    private readonly HBoxContainer _buttons = new();
    private IReadOnlyList<CommandEntry> _actions = Array.Empty<CommandEntry>();
    private readonly GridContainer _other = new() { Columns = Math.Max(1, (int)((Width - 2 * HudTheme.PanelPad) / OtherColumn)) }; // the Tile's commands, while Other… is open
    private readonly MarginContainer _otherPad = new();
    private readonly List<Godot.Collections.Dictionary> _otherEntries = new();
    private readonly KeyCursor _cursor = new(0);
    private bool _keys; // Tab gave the panel the keys

    /// <summary>An action button: its entry's keys go to the Core.</summary>
    public event Action<CommandEntry>? Chosen;

    /// <summary>"Other…" pressed: Main answers with OpenOther.</summary>
    public event Action? Other;

    /// <summary>A Row of the Other… commands: its entry's keys go to the Core.</summary>
    public event Action<Godot.Collections.Dictionary>? OtherChosen;

    public HerePanel()
    {
        MouseFilter = MouseFilterEnum.Stop;
        HudTheme.ApplyDockedFrame(this);
        CustomMinimumSize = new Vector2(Width, HudTheme.BottomRow); // at least the bottom row's height
        var v = new VBoxContainer();
        v.AddThemeConstantOverride("separation", HudTheme.HeadingGap);
        _rows.AddThemeConstantOverride("separation", HudTheme.RowGap);
        Clip(_title);
        var what = new VBoxContainer { SizeFlagsVertical = SizeFlags.ExpandFill }; // grows, so the buttons keep to the bottom
        what.AddThemeConstantOverride("separation", HudTheme.HeadingGap);
        what.AddChild(_title);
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
        v.AddChild(HudTheme.Divider());
        _buttons.AddThemeConstantOverride("separation", HudTheme.SpaceM);
        v.AddChild(_buttons);
        AddChild(v);
        Hide();
    }

    /// <summary>Swaps the things for the Tile's commands under the title, the buttons for Back; the pad gets the first Row.</summary>
    public void OpenOther(IEnumerable<Godot.Collections.Dictionary> entries, bool pad)
    {
        if (!Visible)
            return;
        _otherEntries.Clear();
        _otherEntries.AddRange(entries);
        foreach (var c in _other.GetChildren())
        {
            _other.RemoveChild(c);
            c.QueueFree();
        }
        for (int i = 0; i < _otherEntries.Count; i++)
        {
            int idx = i;
            var b = new Button { Text = _otherEntries[i]["label"].AsString(), Alignment = HorizontalAlignment.Left };
            HudButton.Style(b, ButtonKind.Row, HudTheme.TextBody);
            b.SizeFlagsHorizontal = SizeFlags.ExpandFill;
            b.Pressed += () => PickOther(idx);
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
                a.Add(e["label"]);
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

    /// <summary>The things on the Tile show unless Other… is open.</summary>
    private void Things()
    {
        _rows.Visible = _hasRows && !OtherOpen(); // an empty list would still take its gap
        _more.Visible = _hasMore && !OtherOpen();
    }

    public override void _EnterTree()
    {
        HudButton.PadKeysChanged += Buttons;
        HudButton.PointerUsed += KeysStop;
        GetViewport().SizeChanged += Place;
    }

    public override void _ExitTree()
    {
        HudButton.PadKeysChanged -= Buttons;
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
        if (!HereActions.Worth(s))
        {
            KeysStop();
            Hide();
            _actions = Array.Empty<CommandEntry>();
            return;
        }
        _actions = HereActions.For(s);
        int total = Math.Max(s.HereTotal, s.Here.Count);
        string things = total == 0 ? "" : total == 1 ? "1 thing" : $"{total} things";
        _title.Text = s.HereFeature != ""
            ? char.ToUpperInvariant(s.HereFeature[0]) + s.HereFeature[1..] + (things != "" ? " · " + things : "")
            : "Here: " + things;
        foreach (var c in _rows.GetChildren())
        {
            _rows.RemoveChild(c); // out now, so the deferred Place doesn't measure them
            c.QueueFree();
        }
        int shown = Math.Min(s.Here.Count, total > Rows ? Rows - 1 : Rows);
        for (int i = 0; i < shown; i++)
            _rows.AddChild(Row(s.Here[i]));
        _more.Text = total > shown ? $"   +{total - shown} more" : "";
        _hasMore = total > shown;
        _hasRows = shown > 0;
        Things();
        Buttons();
        Show();
        Callable.From(Place).CallDeferred();
    }

    /// <summary>A thing's name, as in the pick-up menu ("2 uncursed daggers" -> "2 Uncursed daggers"); no map symbol.</summary>
    private static Label Row(InventoryItem it)
    {
        var name = HudText.Make(TextRole.ItemName);
        name.MouseFilter = MouseFilterEnum.Ignore;
        name.Text = Name(it);
        Clip(name);
        return name;
    }

    private static string Name(InventoryItem it) => ItemText.Capitalise(MenuOverlay.NoArticle(it.Name));

    /// <summary>A long name ends in "…" instead of widening the panel over the bottom centre.</summary>
    private static void Clip(Label l)
    {
        l.ClipText = true;
        l.TextOverrunBehavior = TextServer.OverrunBehavior.TrimEllipsis;
        l.SizeFlagsHorizontal = SizeFlags.ExpandFill;
    }

    private void Buttons()
    {
        foreach (var c in _buttons.GetChildren())
        {
            _buttons.RemoveChild(c);
            c.QueueFree();
        }
        if (OtherOpen())
        {
            AddButton("Back", HudButton.PadKeys() ? "Ⓑ" : "Esc", ButtonKind.Secondary, CloseOther);
            if (_keys)
                Cursor();
            return;
        }
        // The Primary (the default action) first, Other… last.
        for (int i = 0; i < _actions.Count; i++)
        {
            var e = _actions[i];
            string key = HudButton.PadKeys() ? (i == 0 ? "Ⓧ" : "") : HereActions.KeyLabel(e.Keys ?? Array.Empty<int>());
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
        Size = new Vector2(Width, GetCombinedMinimumSize().Y);
        Position = new Vector2((view.X - Width) / 2.0f, view.Y - Size.Y - FromBottom);
    }
}
