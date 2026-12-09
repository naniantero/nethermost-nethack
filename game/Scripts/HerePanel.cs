using System;
using System.Collections.Generic;
using Godot;
using NetHack3D.Core;

namespace NetHack3D;

/// <summary>
/// The Here panel, bottom-left: what lies on the Hero's own Tile (its feature and objects, as ':'
/// would show them) over its quick actions (HereActions) and "Other…". The buttons share the row's
/// width, the Primary (the default action) first, Other… last. Other… swaps the things for the Tile's
/// commands, as Rows under the title, and the buttons for Back. A button names its key, or its pad
/// button (Ⓧ the first action, Ⓐ Other…, Ⓑ Back) while a pad is connected.
/// Hidden when the Tile holds nothing worth it. Without room beside the Hotbar (SetStrip) it is a strip as
/// wide as the Hotbar, over the HP/Pw bars (which hide meanwhile, Main.ShowVitals): the title and the buttons on one line, one thing's name in
/// that line too, several things (or the Other… commands) under it.
/// </summary>
public partial class HerePanel : PanelContainer
{
    public const int Rows = 4;
    public const float MinWidth = 320;
    private float _right = -1;
    private bool _strip;
    private float _stripLeft, _stripRight;
    private const float OtherColumn = 160; // the strip lays the Other… Rows out in columns at least this wide

    private readonly Label _title = HudText.Make(TextRole.Subtitle);
    private readonly Label _inline = HudText.Make(TextRole.ItemName); // the strip's one thing, after the title
    private readonly HBoxContainer _header = new(); // the title; in the strip also the thing and the buttons
    private readonly Control _divider = HudTheme.Divider();
    private readonly VBoxContainer _rows = new();
    private readonly Label _more = HudText.Make(TextRole.Hint);
    private readonly HBoxContainer _buttons = new();
    private IReadOnlyList<CommandEntry> _actions = Array.Empty<CommandEntry>();
    private readonly GridContainer _other = new() { Columns = 1 }; // the Tile's commands, while Other… is open; in columns in the strip
    private readonly MarginContainer _otherPad = new();
    private readonly List<Godot.Collections.Dictionary> _otherEntries = new();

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
        CustomMinimumSize = new Vector2(MinWidth, Hotbar.HEIGHT); // at least as tall as the Hotbar beside it: the tops line up
        var v = new VBoxContainer();
        v.AddThemeConstantOverride("separation", HudTheme.HeadingGap);
        _rows.AddThemeConstantOverride("separation", HudTheme.RowGap);
        Clip(_title);
        Clip(_inline);
        _inline.Hide();
        _header.AddThemeConstantOverride("separation", HudTheme.SpaceM);
        _header.AddChild(_title);
        _header.AddChild(_inline);
        var what = new VBoxContainer { SizeFlagsVertical = SizeFlags.ExpandFill }; // grows, so the buttons keep to the bottom
        what.AddThemeConstantOverride("separation", HudTheme.HeadingGap);
        what.AddChild(_header);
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
        if (pad && _other.GetChildCount() > 0)
            _other.GetChild<Button>(0).GrabFocus();
    }

    public bool OtherOpen() => _otherPad.Visible;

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
    }

    private bool _hasRows, _hasMore;
    private string _one = ""; // the one thing's name, when the Tile holds one thing and no feature
    private string _titleText = "";

    /// <summary>The things on the Tile show unless Other… is open; in the strip one thing goes in the title's line.</summary>
    private void Things()
    {
        bool inline = _strip && _one != "" && !OtherOpen();
        _title.Text = inline ? "Here:" : _titleText;
        _title.SizeFlagsHorizontal = inline ? SizeFlags.ShrinkBegin : SizeFlags.ExpandFill;
        _title.ClipText = !inline; // "Here:" keeps its width; the thing's name gets the "…"
        _title.TextOverrunBehavior = inline ? TextServer.OverrunBehavior.NoTrimming : TextServer.OverrunBehavior.TrimEllipsis;
        _inline.Text = _one;
        _inline.Visible = inline;
        _rows.Visible = _hasRows && !OtherOpen() && !inline; // an empty list would still take its gap
        _more.Visible = _hasMore && !OtherOpen();
    }

    public override void _EnterTree() => HudButton.PadKeysChanged += Buttons;

    public override void _ExitTree() => HudButton.PadKeysChanged -= Buttons;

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
            Hide();
            _actions = Array.Empty<CommandEntry>();
            return;
        }
        _actions = HereActions.For(s);
        int total = Math.Max(s.HereTotal, s.Here.Count);
        string things = total == 0 ? "" : total == 1 ? "1 thing" : $"{total} things";
        _titleText = s.HereFeature != ""
            ? char.ToUpperInvariant(s.HereFeature[0]) + s.HereFeature[1..] + (things != "" ? " · " + things : "")
            : "Here: " + things;
        _one = s.HereFeature == "" && total == 1 && s.Here.Count == 1 ? Name(s.Here[0]) : "";
        foreach (var c in _rows.GetChildren())
            c.QueueFree();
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

    private static string Name(InventoryItem it) => InventoryColumn.Capitalise(MenuOverlay.NoArticle(it.Name));

    /// <summary>A long name ends in "…" instead of widening the panel over the Hotbar.</summary>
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
            return;
        }
        // The Primary (the default action) first, Other… last.
        for (int i = 0; i < _actions.Count; i++)
        {
            var e = _actions[i];
            string key = HudButton.PadKeys() ? (i == 0 ? "Ⓧ" : "") : HereActions.KeyLabel(e.Keys ?? Array.Empty<int>());
            AddButton(e.Label, key, i == 0 ? ButtonKind.Primary : ButtonKind.Secondary, () => Chosen?.Invoke(e));
        }
        AddButton("Other…", HudButton.PadKeys() ? "Ⓐ" : "", ButtonKind.Secondary, () => Other?.Invoke());
    }

    /// <summary>An action button; the default action (Ⓧ on a pad) is the Primary.</summary>
    private void AddButton(string text, string key, ButtonKind kind, Action pressed)
    {
        var b = HudButton.Make(kind, text, HudTheme.TextBody);
        HudButton.SetKey(b, key);
        b.FocusMode = FocusModeEnum.None;
        b.SizeFlagsHorizontal = _strip ? SizeFlags.ShrinkEnd : SizeFlags.ExpandFill; // docked, the buttons share the row's whole width
        b.Pressed += pressed;
        _buttons.AddChild(b);
    }

    /// <summary>Docked beside the Hotbar (Main.LayoutBottom): the panel's right edge.</summary>
    public void SetRight(float x)
    {
        _right = x;
        _other.Columns = 1;
        SetStripMode(false);
    }

    /// <summary>
    /// No room beside the Hotbar (Main.LayoutBottom): a strip from the Hotbar's left edge to `right`, its right
    /// edge or PanelGap short of the open pack. The Other… Rows go in as many columns as fit, so it stays low.
    /// </summary>
    public void SetStrip(float hotbarLeft, float right)
    {
        _stripLeft = hotbarLeft;
        _stripRight = right;
        _other.Columns = Math.Max(1, (int)((right - hotbarLeft - 2 * HudTheme.PanelPad) / OtherColumn));
        SetStripMode(true);
    }

    public bool IsStrip() => _strip;

    private void SetStripMode(bool strip)
    {
        if (strip != _strip)
        {
            _strip = strip;
            _buttons.GetParent().RemoveChild(_buttons);
            if (strip)
                _header.AddChild(_buttons);
            else
                _divider.GetParent().AddChild(_buttons);
            _divider.Visible = !strip;
            CustomMinimumSize = new Vector2(strip ? 0 : MinWidth, strip ? 0 : Hotbar.HEIGHT);
            Things();
            Buttons();
        }
        if (Visible)
            Callable.From(Place).CallDeferred();
    }

    /// <summary>
    /// Docked: bottom-left on the hotbar's bottom line, reaching to SetRight's edge. Strip: from the Hotbar's left
    /// edge to SetStrip's right, PanelGap above the Hotbar, over the HP/Pw bars and Lvl diamond, growing upward.
    /// </summary>
    private void Place()
    {
        Vector2 size = GetCombinedMinimumSize();
        var view = GetViewportRect().Size;
        if (_strip)
        {
            Size = new Vector2(_stripRight - _stripLeft, size.Y);
            Position = new Vector2(_stripLeft, view.Y - Size.Y - Hotbar.BELOW - Hotbar.HEIGHT - HudTheme.PanelGap); // over the vitals
            return;
        }
        Size = new Vector2(Mathf.Max(size.X, _right - HudTheme.Edge), size.Y);
        Position = new Vector2(HudTheme.Edge, view.Y - Size.Y - Hotbar.BELOW);
    }
}
