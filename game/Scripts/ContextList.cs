using System.Collections.Generic;
using Godot;
using NetHack3D.Core;

namespace NetHack3D;

/// <summary>
/// The Context list: an item's short name over the ItemVerbs that fit its class, opened beside
/// the tile or slot it belongs to; or the Here panel's Other… commands, above the panel. A pick
/// closes it and goes out through `chosen` as keys. The inventory column, the Character sheet and
/// the Here panel each hold one.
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
        _box.AddThemeConstantOverride("separation", 0);
        AddChild(_box);
    }

    public bool IsOpen() => Visible;

    /// <summary>Opens the item's verbs beside `at` (a global rect): on its left, or its right when `right`; it ends above `bottom`.</summary>
    public void Open(InventoryItem item, Rect2 at, bool right = false, float bottom = float.PositiveInfinity)
    {
        var verbs = new List<Godot.Collections.Dictionary>();
        foreach (var entry in ItemVerbs.ForItem(item))
            verbs.Add(InventoryColumn.ToEntryDict(entry));
        Vector2 sz = Fill(InventoryColumn.ShortName(item.Name), verbs);
        Vector2 view = GetViewportRect().Size;
        float x = right ? at.End.X + HudTheme.TipGap : at.Position.X - sz.X - HudTheme.TipGap;
        GlobalPosition = new Vector2(
            Mathf.Clamp(x, 8.0f, Mathf.Max(8.0f, view.X - sz.X - 8.0f)),
            Mathf.Clamp(at.Position.Y, 8.0f, Mathf.Max(8.0f, Mathf.Min(view.Y - 8.0f, bottom) - sz.Y)));
        Show();
    }

    /// <summary>Opens `entries` under `title` just above `over` (a global rect), on its left edge.</summary>
    public void OpenAbove(string title, IEnumerable<Godot.Collections.Dictionary> entries, Rect2 over)
    {
        Vector2 sz = Fill(title, entries);
        GlobalPosition = new Vector2(over.Position.X, Mathf.Max(8.0f, over.Position.Y - HudTheme.PanelGap - sz.Y));
        Show();
    }

    /// <summary>The first line, for the pad to take the focus.</summary>
    public void FocusFirst()
    {
        foreach (Node c in _box.GetChildren())
            if (c is Button b && !b.IsQueuedForDeletion())
            {
                b.GrabFocus();
                return;
            }
    }

    private Vector2 Fill(string title, IEnumerable<Godot.Collections.Dictionary> entries)
    {
        _verbs.Clear();
        _verbs.AddRange(entries);
        foreach (Node c in _box.GetChildren())
            c.QueueFree();

        var head = HudText.Make(TextRole.Heading);
        head.Text = title;
        _box.AddChild(head);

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
            _box.AddChild(b);
        }

        ResetSize();
        return GetCombinedMinimumSize();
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
