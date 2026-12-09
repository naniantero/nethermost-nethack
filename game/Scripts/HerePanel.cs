using System;
using System.Collections.Generic;
using Godot;
using NetHack3D.Core;

namespace NetHack3D;

/// <summary>
/// The Here panel, bottom-left: what lies on the Hero's own Tile (its feature and objects, as ':'
/// would show them) over its quick actions (HereActions) and "Other…" for the Command ring. A button
/// names its key, or its pad button (Ⓧ the first action, Ⓐ Other…) while a pad is connected.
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
    private bool _pad;

    /// <summary>An action button: its entry's keys go to the Core.</summary>
    public event Action<CommandEntry>? Chosen;

    /// <summary>"Other…": the Command ring on the Hero.</summary>
    public event Action? Other;

    public HerePanel()
    {
        MouseFilter = MouseFilterEnum.Stop;
        HudTheme.ApplyPanelShader(this, HudTheme.ObsidianDeep, borderPx: 2.0f, cornerRadius: 3.0f, cornerAccent: 0.7f, margin: 12);
        CustomMinimumSize = new Vector2(MinWidth, 0);
        var v = new VBoxContainer();
        v.AddThemeConstantOverride("separation", 4);
        _rows.AddThemeConstantOverride("separation", 2);
        v.AddChild(_title);
        v.AddChild(_rows);
        v.AddChild(_more);
        var sep = new HSeparator();
        sep.AddThemeConstantOverride("separation", 8);
        v.AddChild(sep);
        _buttons.AddThemeConstantOverride("separation", 8);
        v.AddChild(_buttons);
        AddChild(v);
        Hide();
    }

    public override void _Ready()
    {
        _pad = Input.GetConnectedJoypads().Count > 0;
        Input.Singleton.JoyConnectionChanged += (_, _) =>
        {
            _pad = Input.GetConnectedJoypads().Count > 0;
            Buttons();
        };
    }

    /// <summary>The quick actions on show, the first being Ⓧ's.</summary>
    public IReadOnlyList<CommandEntry> Actions => Visible ? _actions : Array.Empty<CommandEntry>();

    /// <summary>The buttons' words, for tests: "Pick up ,", "Ⓐ Other…".</summary>
    public List<string> ButtonTexts()
    {
        var list = new List<string>();
        foreach (var c in _buttons.GetChildren())
            list.Add(((Button)c).Text);
        return list;
    }

    public void Apply(Snapshot s)
    {
        if (!HereActions.Worth(s))
        {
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
        Buttons();
        Show();
        Callable.From(Place).CallDeferred();
    }

    private static HBoxContainer Row(InventoryItem it)
    {
        var h = new HBoxContainer { MouseFilter = MouseFilterEnum.Ignore };
        h.AddThemeConstantOverride("separation", HudTheme.SpaceM);
        var g = HudText.Make(TextRole.ItemName, color: NetHackPalette.At(it.GlyphColor));
        g.AddThemeFontSizeOverride("font_size", HudTheme.GlyphRow);
        g.Text = it.GlyphCh != "" ? it.GlyphCh : it.ItemClass;
        g.CustomMinimumSize = new Vector2(14, 0);
        g.HorizontalAlignment = HorizontalAlignment.Center;
        var name = HudText.Make(TextRole.ItemName);
        name.Text = it.Name;
        h.AddChild(g);
        h.AddChild(name);
        return h;
    }

    private void Buttons()
    {
        foreach (var c in _buttons.GetChildren())
        {
            _buttons.RemoveChild(c);
            c.QueueFree();
        }
        // Secondary first, the Primary (the default action) at the end of the row.
        AddButton(_pad ? "Ⓐ Other…" : "Other…", ButtonKind.Secondary, () => Other?.Invoke());
        for (int n = 1; n <= _actions.Count; n++)
        {
            int i = n % _actions.Count; // 1, 2, … then 0
            var e = _actions[i];
            string text = _pad
                ? (i == 0 ? "Ⓧ " + e.Label : e.Label)
                : e.Label + "   " + HereActions.KeyLabel(e.Keys ?? Array.Empty<int>());
            AddButton(text, i == 0 ? ButtonKind.Primary : ButtonKind.Secondary, () => Chosen?.Invoke(e));
        }
    }

    /// <summary>An action button; the default action (Ⓧ on a pad) is the Primary.</summary>
    private void AddButton(string text, ButtonKind kind, Action pressed)
    {
        var b = HudButton.Make(kind, text, HudTheme.TextBody);
        b.FocusMode = FocusModeEnum.None;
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

    /// <summary>Bottom-left on the hotbar's bottom line, reaching to SetRight's edge or sized to its words.</summary>
    private void Place()
    {
        Vector2 size = GetCombinedMinimumSize();
        if (_right > 0)
            size.X = Mathf.Max(size.X, _right - HudTheme.Edge);
        Size = size;
        var view = GetViewportRect().Size;
        Position = new Vector2(HudTheme.Edge, view.Y - Size.Y - Hotbar.BELOW);
    }
}
