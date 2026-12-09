using System.Collections.Generic;
using Godot;
using NetHack3D.Core;

namespace NetHack3D;

/// <summary>
/// The Hub (pad Start, Tab, the Hub button): a compass over the dimmed world, ← Items, → Spells,
/// ↑ Character, ↓ Map, each a large framed choice with its icon and name. A direction (stick, D-pad,
/// arrows) only moves the highlight; A or Enter opens the highlighted view, a click or tap opens
/// one at once. Esc, B or Tab closes. Opening it sends nothing to the Core.
/// </summary>
public partial class HubView : CanvasLayer
{
    public static readonly Vector2 ChoiceSize = new(200, 112);

    private static readonly System.Collections.Generic.Dictionary<HubTab, (string Icon, string Arrow)> Looks = new()
    {
        [HubTab.Items] = ("cmd_inventory", "←"),
        [HubTab.Spells] = ("cmd_cast", "→"),
        [HubTab.Character] = ("cmd_attributes", "↑"),
        [HubTab.Map] = ("cmd_overview", "↓"),
    };

    /// <summary>A view picked: Main opens it and closes the Hub.</summary>
    public event System.Action<HubTab>? Picked;

    /// <summary>Whether a view can be opened yet (Spells waits for its step).</summary>
    public System.Func<HubTab, bool> Available { get; set; } = _ => true;

    private readonly Control _root;
    private readonly System.Collections.Generic.Dictionary<HubTab, Button> _choices = new();
    private readonly Label _hint;
    private HubTab _hi = HubTab.Items;

    public HubView()
    {
        Layer = 6; // with the views, under getpos, text input and history
        Visible = false;
        _root = new Control { MouseFilter = Control.MouseFilterEnum.Stop };
        _root.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
        AddChild(_root);
        _root.AddChild(HudTheme.Dim(HudTheme.DimFull, stop: false));
        _root.GuiInput += e =>
        {
            if (e is InputEventMouseButton { Pressed: true, ButtonIndex: MouseButton.Left })
                Close(); // a click beside the compass goes back to the game
        };

        var centre = new CenterContainer { MouseFilter = Control.MouseFilterEnum.Ignore };
        centre.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
        _root.AddChild(centre);
        var col = new VBoxContainer { MouseFilter = Control.MouseFilterEnum.Ignore };
        col.AddThemeConstantOverride("separation", HudTheme.SpaceXxl);
        centre.AddChild(col);
        var grid = new GridContainer { Columns = 3, MouseFilter = Control.MouseFilterEnum.Ignore };
        grid.AddThemeConstantOverride("h_separation", HudTheme.SpaceXxl);
        grid.AddThemeConstantOverride("v_separation", HudTheme.SpaceXxl);
        col.AddChild(grid);

        grid.AddChild(Spacer());
        grid.AddChild(Choice(HubTab.Character));
        grid.AddChild(Spacer());
        grid.AddChild(Choice(HubTab.Items));
        var title = HudText.Make(TextRole.Title, "Hub");
        title.HorizontalAlignment = HorizontalAlignment.Center;
        title.VerticalAlignment = VerticalAlignment.Center;
        title.CustomMinimumSize = ChoiceSize;
        grid.AddChild(title);
        grid.AddChild(Choice(HubTab.Spells));
        grid.AddChild(Spacer());
        grid.AddChild(Choice(HubTab.Map));
        grid.AddChild(Spacer());

        _hint = HudText.Make(TextRole.Hint);
        _hint.HorizontalAlignment = HorizontalAlignment.Center;
        col.AddChild(_hint);
    }

    public override void _EnterTree() => HudButton.PadKeysChanged += ShowHint;

    public override void _ExitTree() => HudButton.PadKeysChanged -= ShowHint;

    private static Control Spacer() => new() { CustomMinimumSize = ChoiceSize, MouseFilter = Control.MouseFilterEnum.Ignore };

    private Button Choice(HubTab t)
    {
        var (icon, arrow) = Looks[t];
        var b = HudButton.Make(ButtonKind.Secondary, $"{arrow}  {ViewTabs.Names[t]}", HudTheme.TextLarge);
        b.Icon = HudTheme.LoadIcon(icon);
        b.IconAlignment = HorizontalAlignment.Center;
        b.VerticalIconAlignment = VerticalAlignment.Top;
        b.AddThemeConstantOverride("icon_max_width", 40);
        foreach (var state in new[] { "icon_normal_color", "icon_hover_color", "icon_pressed_color", "icon_focus_color" })
            b.AddThemeColorOverride(state, HudTheme.GoldAccent);
        b.AddThemeColorOverride("icon_disabled_color", new Color(HudTheme.MutedSepia, 0.5f));
        b.FocusMode = Control.FocusModeEnum.None; // the stick and arrows move the highlight
        b.Pressed += () => Pick(t);
        b.Name = ViewTabs.Names[t];
        _choices[t] = b;
        KeepSize(b);
        return b;
    }

    /// <summary>Style() gives a framed button its text's height: a choice keeps its own size.</summary>
    private static void KeepSize(Button b) => b.CustomMinimumSize = ChoiceSize;

    public bool IsOpen() => Visible;

    public HubTab Highlighted() => _hi;

    public Button ChoiceButton(HubTab t) => _choices[t];

    public void Open()
    {
        foreach (var (t, b) in _choices)
        {
            b.Disabled = !Available(t);
            b.Text = $"{Looks[t].Arrow}  {ViewTabs.Names[t]}" + (Available(t) ? "" : "\n(soon)");
        }
        if (!Available(_hi))
            _hi = HubTab.Items;
        Visible = true;
        Highlight(_hi);
        ShowHint();
    }

    public void Close() => Visible = false;

    /// <summary>A stick, D-pad or arrow direction: highlights the view that way (screen y down).</summary>
    public void Point(float x, float y)
    {
        if (HubNav.At(x, y) is HubTab t && Available(t))
            Highlight(t);
    }

    /// <summary>A or Enter: opens the highlighted view.</summary>
    public void Confirm() => Pick(_hi);

    private void Pick(HubTab t)
    {
        if (!Available(t))
            return;
        _hi = t;
        Picked?.Invoke(t);
    }

    private void Highlight(HubTab t)
    {
        _hi = t;
        foreach (var (k, b) in _choices)
        {
            HudButton.SetCursor(b, k == t);
            KeepSize(b);
        }
    }

    /// <summary>A key while the Hub is open: arrows highlight, Enter opens, Esc or Tab closes.</summary>
    public void Key(InputEventKey k)
    {
        switch (k.Keycode)
        {
            case Godot.Key.Left: Point(-1, 0); break;
            case Godot.Key.Right: Point(1, 0); break;
            case Godot.Key.Up: Point(0, -1); break;
            case Godot.Key.Down: Point(0, 1); break;
            case Godot.Key.Enter or Godot.Key.KpEnter or Godot.Key.Space: Confirm(); break;
            case Godot.Key.Escape or Godot.Key.Tab: Close(); break;
        }
    }

    /// <summary>A pad button while the Hub is open: A opens, B or Start closes; the D-pad highlights.</summary>
    public void PadButton(JoyButton b)
    {
        switch (b)
        {
            case JoyButton.A: Confirm(); break;
            case JoyButton.B or JoyButton.Start: Close(); break;
            case JoyButton.DpadLeft: Point(-1, 0); break;
            case JoyButton.DpadRight: Point(1, 0); break;
            case JoyButton.DpadUp: Point(0, -1); break;
            case JoyButton.DpadDown: Point(0, 1); break;
        }
    }

    private void ShowHint() => _hint.Text = HudButton.PadKeys()
        ? "Stick or D-pad: choose  ·  Ⓐ open  ·  Ⓑ back to the game"
        : "Arrows: choose  ·  Enter or click: open  ·  Esc or Tab: back to the game";
}
