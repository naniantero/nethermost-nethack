using System;
using System.Collections.Generic;
using Godot;
using NetHack3D.Core;

namespace NetHack3D;

/// <summary>
/// The Here panel, bottom-left: what lies on the Hero's own Tile (its feature and objects, as ':'
/// would show them) over its quick actions (HereActions) and "Other…" for the Tile's other commands,
/// a Context list just above the panel. The buttons share the row's width, the Primary (the default
/// action) first, Other… last. A button names its key, or its pad button (Ⓧ the first action,
/// Ⓐ Other…) while a pad is connected.
/// Hidden when the Tile holds nothing worth it.
/// </summary>
public partial class HerePanel : PanelContainer
{
    public const int Rows = 4;
    public const float MinWidth = 320;
    private float _right = -1;

    private readonly Label _title = HudText.Make(TextRole.Subtitle);
    private readonly VBoxContainer _rows = new();
    private readonly Label _more = HudText.Make(TextRole.Hint);
    private readonly HBoxContainer _buttons = new();
    private IReadOnlyList<CommandEntry> _actions = Array.Empty<CommandEntry>();
    private readonly ContextList _other = new() { TopLevel = true };

    /// <summary>An action button: its entry's keys go to the Core.</summary>
    public event Action<CommandEntry>? Chosen;

    /// <summary>"Other…" pressed: Main answers with OpenOther.</summary>
    public event Action? Other;

    /// <summary>A line of the Other… list: its entry's keys go to the Core.</summary>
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
        var what = new VBoxContainer { SizeFlagsVertical = SizeFlags.ExpandFill }; // grows, so the buttons keep to the bottom
        what.AddThemeConstantOverride("separation", HudTheme.HeadingGap);
        what.AddChild(_title);
        what.AddChild(_rows);
        what.AddChild(_more);
        v.AddChild(what);
        v.AddChild(HudTheme.Divider());
        _buttons.AddThemeConstantOverride("separation", HudTheme.SpaceM);
        v.AddChild(_buttons);
        AddChild(v);
        _other.chosen += e => OtherChosen?.Invoke(e);
        AddChild(_other);
        Hide();
    }

    /// <summary>Opens the Tile's other commands under `title`, just above the panel; the pad gets its first line.</summary>
    public void OpenOther(string title, IEnumerable<Godot.Collections.Dictionary> entries, bool pad)
    {
        if (!Visible)
            return;
        _other.OpenAbove(title, entries, GetGlobalRect());
        if (pad)
            Callable.From(_other.FocusFirst).CallDeferred(); // its lines are built this frame
    }

    public bool OtherOpen() => _other.IsOpen();

    /// <summary>The Other… list's lines, in order.</summary>
    public Godot.Collections.Array OtherLabels() => _other.Labels();

    public Rect2 OtherRect() => _other.GetGlobalRect();

    /// <summary>Picks line i of the Other… list: it closes and the entry goes out.</summary>
    public void PickOther(int i) => _other.Pick(i);

    public void CloseOther() => _other.Close();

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
        if (!HereActions.Worth(s))
        {
            CloseOther();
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
            c.QueueFree();
        int shown = Math.Min(s.Here.Count, total > Rows ? Rows - 1 : Rows);
        for (int i = 0; i < shown; i++)
            _rows.AddChild(Row(s.Here[i]));
        _more.Text = total > shown ? $"   +{total - shown} more" : "";
        _more.Visible = total > shown;
        _rows.Visible = shown > 0; // an empty list would still take its gap
        Buttons();
        Show();
        Callable.From(Place).CallDeferred();
    }

    private static HBoxContainer Row(InventoryItem it)
    {
        var h = new HBoxContainer { MouseFilter = MouseFilterEnum.Ignore };
        h.AddThemeConstantOverride("separation", HudTheme.SpaceM);
        var g = HudText.Glyph(it.GlyphCh != "" ? it.GlyphCh : it.ItemClass, HudTheme.GlyphRow, NetHackPalette.At(it.GlyphColor));
        g.CustomMinimumSize = new Vector2(HudTheme.GlyphRow, 0);
        g.HorizontalAlignment = HorizontalAlignment.Center;
        var name = HudText.Make(TextRole.ItemName);
        name.Text = it.Name;
        Clip(name);
        h.AddChild(g);
        h.AddChild(name);
        return h;
    }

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
        // The Primary (the default action) first, Other… last.
        for (int i = 0; i < _actions.Count; i++)
        {
            var e = _actions[i];
            string key = HudButton.PadKeys() ? (i == 0 ? "Ⓧ" : "") : HereActions.KeyLabel(e.Keys ?? Array.Empty<int>());
            AddButton(e.Label, key, i == 0 ? ButtonKind.Primary : ButtonKind.Secondary, () => Chosen?.Invoke(e));
        }
        AddButton("Other…", HudButton.PadKeys() ? "Ⓐ" : "", ButtonKind.Secondary, () =>
        {
            if (OtherOpen())
                CloseOther();
            else
                Other?.Invoke();
        });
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

    /// <summary>Where the panel's right edge goes (Main.LayoutBottom), or below 0 to size it to its words.</summary>
    public void SetRight(float x)
    {
        _right = x;
        if (Visible)
            Place();
    }

    /// <summary>
    /// Bottom-left on the hotbar's bottom line, reaching to SetRight's edge; without room beside the Hotbar
    /// (SetRight below 0), sized to its words and PanelGap above the HP/Pw bars.
    /// </summary>
    private void Place()
    {
        Vector2 size = GetCombinedMinimumSize();
        if (_right > 0)
            size.X = Mathf.Max(size.X, _right - HudTheme.Edge);
        Size = size;
        var view = GetViewportRect().Size;
        float below = _right > 0 ? Hotbar.BELOW : Vitals.TOP + HudTheme.PanelGap;
        Position = new Vector2(HudTheme.Edge, view.Y - Size.Y - below);
    }
}
