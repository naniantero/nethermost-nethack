namespace NetHack3D.Core;

/// <summary>
/// The Here panel's quick actions: what the Hero would most likely do with what lies on their own
/// Tile (Snapshot.Here, Snapshot.HereFeature). At most two, each an existing NetHack Command's keys;
/// everything else stays behind the Command ring.
/// </summary>
public static class HereActions
{
    private const int Max = 2;

    /// <summary>Up to two actions, the most likely first: stairs, then Pick up, Loot, then the feature's verbs.</summary>
    public static IReadOnlyList<CommandEntry> For(Snapshot s)
    {
        var list = new List<CommandEntry>();
        string f = s.HereFeature;
        // stairs_description(): "staircase down to level 3", "branch ladder up to …", "staircase up out of the dungeon".
        if (f.Contains("staircase down", StringComparison.Ordinal) || f.Contains("ladder down", StringComparison.Ordinal))
            list.Add(TileCommands.KeysEntry("Go down", ">"));
        else if (f.Contains("staircase up", StringComparison.Ordinal) || f.Contains("ladder up", StringComparison.Ordinal))
            list.Add(TileCommands.KeysEntry("Go up", "<"));
        if (s.Here.Count > 0)
            list.Add(TileCommands.KeysEntry("Pick up", ","));
        if (s.Here.Any(IsContainer))
            list.Add(TileCommands.KeysEntry("Loot", TileCommands.Meta('l')));
        if (f == "fountain")
        {
            list.Add(TileCommands.KeysEntry("Quaff", "q"));
            list.Add(TileCommands.KeysEntry("Dip", TileCommands.Meta('d')));
        }
        else if (f == "sink")
            list.Add(TileCommands.KeysEntry("Quaff", "q"));
        else if (f.Contains("altar", StringComparison.Ordinal))
        {
            list.Add(TileCommands.KeysEntry("Drop items", "D"));
            list.Add(TileCommands.KeysEntry("Offer", TileCommands.Meta('o')));
        }
        else if (f.Contains("throne", StringComparison.Ordinal))
            list.Add(TileCommands.KeysEntry("Sit", TileCommands.Meta('s')));
        return list.Count > Max ? list.GetRange(0, Max) : list;
    }

    /// <summary>True when the Tile holds something to show: objects, or a feature with an action.</summary>
    public static bool Worth(Snapshot s) => s.HereTotal > 0 || s.Here.Count > 0 || For(s).Count > 0;

    /// <summary>
    /// The Here panel's title: "2 things here", one thing by its name ("Dagger"), or the feature first
    /// ("Fountain · Dagger", "Fountain · 2 things").
    /// </summary>
    public static string Title(Snapshot s)
    {
        int total = Total(s);
        string? one = OneByName(s);
        string things = one ?? (total == 0 ? "" : total == 1 ? "1 thing" : $"{total} things");
        if (s.HereFeature == "")
            return one ?? (things == "" ? "" : things + " here");
        return ItemsList.Capitalise(s.HereFeature) + (things != "" ? " · " + things : "");
    }

    /// <summary>How many things are here: the Core's count, or the named ones if it gave more names.</summary>
    public static int Total(Snapshot s) => Math.Max(s.HereTotal, s.Here.Count);

    /// <summary>The one thing here by its name ("Dagger"), when it is the only one and named: the title says it.</summary>
    public static string? OneByName(Snapshot s) => Total(s) == 1 && s.Here.Count == 1 ? ThingName(s.Here[0]) : null;

    /// <summary>A thing's name in the Here panel, as in the pick-up menu ("2 uncursed daggers" -> "2 Uncursed
    /// daggers"); unlike <see cref="ItemsList.RowName"/> the BUC word stays.</summary>
    public static string ThingName(InventoryItem it) => ItemsList.Capitalise(ItemsList.NoArticle(it.Name));

    /// <summary>The panel's rows, at most `rows`: how many things it lists and how many "+N more" counts.
    /// One thing named in the title has no row; past `rows` things, the last row gives way to the count.</summary>
    public static (int Shown, int More) Rows(Snapshot s, int rows)
    {
        if (OneByName(s) != null)
            return (0, 0);
        int total = Total(s);
        int shown = Math.Min(s.Here.Count, total > rows ? rows - 1 : rows);
        return (shown, total - shown);
    }

    /// <summary>
    /// Whether a Menu is the Core's look_here text window ("Things that are here:") and the Here panel,
    /// with <paramref name="rows"/> rows, already lists every one of those things; then the window
    /// only repeats the panel and can be answered at once.
    /// </summary>
    public static bool PanelListsWindow(MenuData m, Snapshot s, int rows) =>
        m.Items.Count > 0
        && m.Items.All(i => !i.Selectable)
        && m.Items.Any(i => i.Text.TrimEnd() is "Things that are here:" or "Things that you feel here:")
        && s.Here.Count > 0
        && Total(s) <= rows;

    /// <summary>A key sequence as NetHack's own help writes it: ",", "M-l", "^D".</summary>
    public static string KeyLabel(IReadOnlyList<int> keys) =>
        string.Concat(keys.Select(k => k >= 0x80 ? "M-" + (char)(k & 0x7F)
            : k < 32 ? "^" + (char)(k + 64)
            : ((char)k).ToString()));

    private static bool IsContainer(InventoryItem it) =>
        it.ItemClass == "(" && (it.Name.Contains("box", StringComparison.Ordinal)
            || it.Name.Contains("chest", StringComparison.Ordinal)
            || it.Name.Contains("bag", StringComparison.Ordinal)
            || it.Name.Contains("sack", StringComparison.Ordinal));
}
