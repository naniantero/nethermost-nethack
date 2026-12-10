using System.Collections.Generic;
using Godot;
using NetHack3D.Core;

namespace NetHack3D;

/// <summary>
/// The Context list: an item's short name over the ItemVerbs that fit its class, opened beside
/// the tile or slot it belongs to. A pick closes it and goes out through `chosen` as keys.
/// The inventory column and the Character sheet each hold one.
/// </summary>
public partial class ContextList : PanelContainer
{
    [Signal]
    public delegate void chosenEventHandler(Godot.Collections.Dictionary entry);

    private readonly VBoxContainer _box;
    private readonly List<Godot.Collections.Dictionary> _verbs = new();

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

    /// <summary>Opens the item's verbs beside `at` (a global rect): on its left, or its right when `right`; it ends above `bottom`.</summary>
    public void Open(InventoryItem item, Rect2 at, bool right = false, float bottom = float.PositiveInfinity)
    {
        _verbs.Clear();
        foreach (var entry in ItemVerbs.ForItem(item))
            _verbs.Add(ItemText.ToEntryDict(entry));

        foreach (Node c in _box.GetChildren())
        {
            _box.RemoveChild(c); // out now, so the size below is the new list's
            c.QueueFree();
        }

        var head = HudText.Make(TextRole.Heading);
        head.Text = ItemText.ShortName(item.Name);
        _box.AddChild(head);
        var rows = new VBoxContainer();
        rows.AddThemeConstantOverride("separation", HudTheme.RowGap);
        _box.AddChild(rows);

        for (int i = 0; i < _verbs.Count; i++)
        {
            int idx = i;
            var b = new Button
            {
                Text = _verbs[i]["label"].AsString(),
                Alignment = HorizontalAlignment.Left,
            };
            HudButton.Style(b, ButtonKind.Row, HudTheme.TextBody);
            b.Pressed += () => Pick(idx);
            rows.AddChild(b);
        }

        ResetSize();
        Vector2 sz = GetCombinedMinimumSize();
        Vector2 view = GetViewportRect().Size;
        float x = right ? at.End.X + HudTheme.TipGap : at.Position.X - sz.X - HudTheme.TipGap;
        GlobalPosition = new Vector2(
            Mathf.Clamp(x, HudTheme.Edge, Mathf.Max(HudTheme.Edge, view.X - sz.X - HudTheme.Edge)),
            Mathf.Clamp(at.Position.Y, HudTheme.Edge, Mathf.Max(HudTheme.Edge, Mathf.Min(view.Y - HudTheme.Edge, bottom) - sz.Y)));
        Show();
    }

    /// <summary>The open list's verbs, in order.</summary>
    public Godot.Collections.Array Labels()
    {
        var result = new Godot.Collections.Array();
        if (!IsOpen())
            return result;
        foreach (var v in _verbs)
            result.Add(v["label"]);
        return result;
    }

    /// <summary>Picks verb i: closes the list and sends its keys out.</summary>
    public void Pick(int i)
    {
        if (!IsOpen() || i < 0 || i >= _verbs.Count)
            return;
        Godot.Collections.Dictionary e = _verbs[i];
        Close();
        EmitSignal(SignalName.chosen, e);
    }

    public void Close()
    {
        _verbs.Clear();
        Hide();
    }
}
