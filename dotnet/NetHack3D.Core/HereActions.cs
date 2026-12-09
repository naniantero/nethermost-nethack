namespace NetHack3D.Core;

/// <summary>
/// The Here panel's quick actions: what the Hero would most likely do with what lies on their own
/// Tile (Snapshot.Here, Snapshot.HereFeature). At most two, each an existing NetHack Command's keys;
/// everything else stays behind the Command ring.
/// </summary>
public static class HereActions
{
    public const int Max = 2;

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
