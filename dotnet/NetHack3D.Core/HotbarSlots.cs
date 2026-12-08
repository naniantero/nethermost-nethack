namespace NetHack3D.Core;

/// <summary>
/// What the hotbar's slots hold, per tab: Common is the player's list of Commands,
/// Items fills itself from usable items in the pack, Spells from the spell list.
/// </summary>
public static class HotbarSlots
{
    public const int Slots = 12;

    public static readonly IReadOnlyList<string> DefaultCommon = new[]
    {
        "Search", "Pray", "Kick", "Force", "Loot", "Enhance", "Look here", "Pick up", "Rest", "Travel",
    };

    /// <summary>Usable item classes: food, scrolls, spellbooks, potions, rings, amulets, wands, tools.</summary>
    public const string Usable = "%?+!=\"/(";

    public static List<CommandEntry> Catalogue()
    {
        var list = new List<CommandEntry>
        {
            TileCommands.KeysEntry("Search", "s"),
            TileCommands.KeysEntry("Pray", TileCommands.Meta('p')),
            TileCommands.KeysEntry("Kick", TileCommands.Ctrl('d')),
            TileCommands.KeysEntry("Force", TileCommands.Meta('f')),
            TileCommands.KeysEntry("Loot", TileCommands.Meta('l')),
            TileCommands.KeysEntry("Enhance", TileCommands.Meta('e')),
            TileCommands.KeysEntry("Look here", ":"),
            TileCommands.KeysEntry("Pick up", ","),
            TileCommands.KeysEntry("Rest", "20s"),
            TileCommands.KeysEntry("Travel", "_"),
        };

        var seen = new HashSet<string>(StringComparer.Ordinal);
        foreach (var e in list)
            seen.Add(e.Label);

        foreach (var group in TileCommands.More())
        {
            if (group.More is null) continue;
            foreach (var e in group.More)
            {
                if (seen.Add(e.Label))
                    list.Add(e);
            }
        }
        return list;
    }

    /// <summary>
    /// The 12 slots of `tab` ("common", "items", "spells") on `page`, from the Snapshot `s`.
    /// Empty slots are null.
    /// </summary>
    public static CommandEntry?[] Build(
        Snapshot s,
        string tab,
        IReadOnlyList<string> common,
        IReadOnlyDictionary<int, string> pins,
        int page)
    {
        var all = Layout(s, tab, common, pins);
        var pageSlots = new CommandEntry?[Slots];
        for (int i = 0; i < Slots; i++)
        {
            int n = page * Slots + i;
            pageSlots[i] = n < all.Count ? all[n] : null;
        }
        return pageSlots;
    }

    public static int Pages(
        Snapshot s,
        string tab,
        IReadOnlyList<string> common,
        IReadOnlyDictionary<int, string> pins)
    {
        int count = Layout(s, tab, common, pins).Count;
        return Math.Max(1, (count + Slots - 1) / Slots);
    }

    private static List<CommandEntry?> Layout(
        Snapshot s,
        string tab,
        IReadOnlyList<string> common,
        IReadOnlyDictionary<int, string> pins)
    {
        if (tab == "common")
        {
            var cat = Catalogue();
            var result = new List<CommandEntry?>(common.Count);
            foreach (string label in common)
            {
                CommandEntry? found = null;
                foreach (var c in cat)
                {
                    if (c.Label == label)
                        found = c;
                }
                result.Add(found);
            }
            return result;
        }

        var byLetter = new Dictionary<string, CommandEntry>(StringComparer.Ordinal);
        var auto = new Queue<string>();
        var pinnedValues = new HashSet<string>(pins.Values, StringComparer.Ordinal);

        if (tab == "items")
        {
            foreach (var it in s.Invent)
                byLetter[it.Letter] = ItemSlot(it);
            foreach (char cls in MapConstants.InventoryOrder)
            {
                if (!Usable.Contains(cls))
                    continue;
                string clsStr = cls.ToString();
                foreach (var it in s.Invent)
                {
                    if (it.ItemClass == clsStr && !pinnedValues.Contains(it.Letter))
                        auto.Enqueue(it.Letter);
                }
            }
        }
        else
        {
            foreach (var sp in s.Spells)
            {
                byLetter[sp.Letter] = SpellSlot(sp);
                if (!pinnedValues.Contains(sp.Letter))
                    auto.Enqueue(sp.Letter);
            }
        }

        int lastPin = -1;
        foreach (int k in pins.Keys)
        {
            if (k > lastPin)
                lastPin = k;
        }

        var outList = new List<CommandEntry?>();
        int n = 0;
        while (auto.Count > 0 || n <= lastPin)
        {
            if (pins.TryGetValue(n, out var letter))
            {
                var entry = byLetter.TryGetValue(letter, out var found)
                    ? found with { Pinned = true }
                    : new CommandEntry(letter, Keys: Array.Empty<int>(), Pinned: true, Faded: true);
                outList.Add(entry);
            }
            else if (auto.Count > 0)
            {
                outList.Add(byLetter[auto.Dequeue()]);
            }
            else
            {
                outList.Add(null);
            }
            n++;
        }

        return outList;
    }

    private static CommandEntry ItemSlot(InventoryItem it) =>
        ItemVerbs.ForItem(it)[0] with { Item = it };

    private static CommandEntry SpellSlot(SpellEntry sp) =>
        TileCommands.KeysEntry(sp.Name, "Z") with { Pick = sp.Letter, Spell = sp };
}
