using System.Text;

namespace NetHack3D.Core.Testers;

/// <summary>What a screen item shows beyond its text.</summary>
[Flags]
public enum ItemState
{
    None = 0,
    Disabled = 1,
    Selected = 2,
    Focused = 4,
    /// <summary>A button drawn as an icon; its text is its tip.</summary>
    Icon = 8,
    /// <summary>Drawn faded: on offer, but not what the game expects (a row the Core didn't offer).</summary>
    Dimmed = 16,
}

/// <summary>One thing on screen: interactive when it has an <see cref="Id"/>; <see cref="Key"/> is a keycap shown beside it.</summary>
public sealed record ScreenItem(int? Id, string Text, ItemState State = ItemState.None, string? Key = null);

/// <summary>A part of the HUD (the message log, a menu…), titled when it asks something.</summary>
public sealed record ScreenSection(string Name, string? Title, IReadOnlyList<ScreenItem> Items);

/// <summary>The agent testers' text view of the HUD: one line per section, the 3D view's summary last.</summary>
public static class ScreenText
{
    /// <summary>
    /// <c>[name]</c> or <c>[name "Title"]</c> then its items two spaces apart (<c>#7 "Attack"</c>, <c>"text"</c>,
    /// <c>#4 icon "Search"</c>, with <c> (disabled)</c>, <c> (selected)</c>, <c> (focused)</c>, <c> [key s]</c>);
    /// empty sections left out; then <c>[view] </c> and the view entries joined with " · ".
    /// </summary>
    public static string Format(IEnumerable<ScreenSection> sections, IReadOnlyList<string> view)
    {
        var lines = new List<string>();
        foreach (var s in sections)
        {
            if (s.Items.Count == 0) continue;
            var head = s.Title == null ? $"[{s.Name}]" : $"[{s.Name} \"{OneLine(s.Title)}\"]";
            lines.Add(head + " " + string.Join("  ", s.Items.Select(Item)));
        }
        if (view.Count > 0) lines.Add("[view] " + string.Join(" · ", view));
        return string.Join("\n", lines);
    }

    private static string Item(ScreenItem it)
    {
        var b = new StringBuilder();
        if (it.Id is int id) b.Append('#').Append(id).Append(' ');
        if (it.State.HasFlag(ItemState.Icon)) b.Append("icon ");
        b.Append('"').Append(OneLine(it.Text)).Append('"');
        if (it.State.HasFlag(ItemState.Disabled)) b.Append(" (disabled)");
        if (it.State.HasFlag(ItemState.Dimmed)) b.Append(" (dimmed)");
        if (it.State.HasFlag(ItemState.Selected)) b.Append(" (selected)");
        if (it.State.HasFlag(ItemState.Focused)) b.Append(" (focused)");
        if (!string.IsNullOrEmpty(it.Key)) b.Append(" [key ").Append(it.Key).Append(']');
        return b.ToString();
    }

    private static string OneLine(string s) =>
        string.Join(' ', s.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));
}
