using System.Collections.Generic;
using Godot;
using NetHack3D.Core;

namespace NetHack3D;

/// <summary>
/// The Context list: an item's short name over the ItemVerbs that fit its class, opened beside
/// the Paper doll slot it belongs to. A pick closes it and goes out through `chosen` as keys.
/// The Character sheet holds one.
/// </summary>
public partial class ContextList : PanelContainer
{
    [Signal]
    public delegate void chosenEventHandler(Godot.Collections.Dictionary entry);

    private readonly VBoxContainer _box;
    private readonly List<VerbLine> _verbs = new();
    private readonly List<Button> _buttons = new(); // the verbs' lines, in order

    /// <summary>An item verb as a list shows it: the Core's entry, and the keycap its first key gives ("" when none).</summary>
    public sealed record VerbLine(CommandEntry Entry, string Key)
    {
        public string Label => Entry.Label;
    }

    /// <summary>The item's verbs (ItemVerbs) as the Context list, the Items view and Favourites list them.</summary>
    public static List<VerbLine> Entries(InventoryItem item) =>
        ItemVerbs.ForItem(item).Select(e => new VerbLine(e, e.Keys is { Length: > 0 } keys && KeyCodes.Printable(keys[0]) ? ((char)keys[0]).ToString() : "")).ToList();

    public ContextList()
    {
        MouseFilter = MouseFilterEnum.Stop;
        HudTheme.ApplyPopoverFrame(this);
        Hide();
        _box = new VBoxContainer();
        _box.AddThemeConstantOverride("separation", HudTheme.HeadingGap); // the heading over its rows
        AddChild(_box);
    }

    public bool IsOpen() => Visible;

    /// <summary>Opens the item's verbs on the right of `at` (a global rect).</summary>
    public void Open(InventoryItem item, Rect2 at)
    {
        _verbs.Clear();
        _verbs.AddRange(Entries(item));

        HudTheme.Clear(_box); // out now, so the size below is the new list's
        _buttons.Clear();

        var head = HudText.Make(TextRole.Heading);
        head.Text = ItemsList.ShortName(item.Name);
        _box.AddChild(head);
        var rows = new VBoxContainer();
        rows.AddThemeConstantOverride("separation", HudTheme.RowGap);
        _box.AddChild(rows);

        for (int i = 0; i < _verbs.Count; i++)
        {
            int idx = i;
            var b = new Button
            {
                Text = _verbs[i].Label,
                Alignment = HorizontalAlignment.Left,
            };
            HudButton.Style(b, ButtonKind.Row, HudTheme.TextBody);
            b.Pressed += () => Pick(idx);
            rows.AddChild(b);
            _buttons.Add(b);
        }

        ResetSize();
        Vector2 sz = GetCombinedMinimumSize();
        Vector2 view = GetViewportRect().Size;
        float x = at.End.X + HudTheme.TipGap;
        GlobalPosition = HudTip.KeepOnScreen(new Vector2(x, at.Position.Y), sz, view, HudTheme.Edge);
        Show();
    }

    /// <summary>Gives the open list's first line the keys' focus.</summary>
    public void FocusFirst()
    {
        if (IsOpen() && _buttons.Count > 0)
            _buttons[0].GrabFocus();
    }

    /// <summary>Presses the line with the keys' focus (ui_accept has no pad button by default).</summary>
    public void PressFocused()
    {
        if (IsOpen() && GetViewport().GuiGetFocusOwner() is Button b && _buttons.Contains(b))
            b.EmitSignal(BaseButton.SignalName.Pressed);
    }

    /// <summary>The open list's verbs, in order.</summary>
    public Godot.Collections.Array Labels()
    {
        var result = new Godot.Collections.Array();
        if (!IsOpen())
            return result;
        foreach (var v in _verbs)
            result.Add(v.Label);
        return result;
    }

    /// <summary>Picks verb i: closes the list and sends its keys out.</summary>
    public void Pick(int i)
    {
        if (!IsOpen() || i < 0 || i >= _verbs.Count)
            return;
        var e = ItemText.ToEntryDict(_verbs[i].Entry);
        Close();
        EmitSignal(SignalName.chosen, e);
    }

    public void Close()
    {
        _verbs.Clear();
        Hide();
    }
}
