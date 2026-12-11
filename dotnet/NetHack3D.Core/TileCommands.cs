namespace NetHack3D.Core;

/// <summary>A key for the Core's question whose prompt contains `Ask`; any other question ends the answers.</summary>
public sealed record Answer(string Ask, int Key);

/// <param name="Answers">After `Pick`, replies to the Core's next questions, each only to its own (Unlock: direction, "Unlock it?").</param>
public sealed record CommandEntry(
    string Label,
    int[]? Keys = null,
    TilePos? Travel = null,
    int[]? Then = null,
    IReadOnlyList<CommandEntry>? More = null,
    string? Pick = null,
    IReadOnlyList<Answer>? Answers = null);

/// <summary>
/// What the Hero can do at a Tile, as Command ring entries.
/// Only existing NetHack Commands: the ring is a shortcut to keys, never a new rule.
/// </summary>
public static class TileCommands
{
    public const int Esc = 27;

    /// <summary>NetHack's eight move keys, clockwise from north: the step (up is -1), the key, the compass label.</summary>
    public static readonly IReadOnlyList<(TilePos Step, char Key, string Label)> MoveKeys = new (TilePos, char, string)[]
    {
        (new(0, -1), 'k', "N"), (new(1, -1), 'u', "NE"), (new(1, 0), 'l', "E"), (new(1, 1), 'n', "SE"),
        (new(0, 1), 'j', "S"), (new(-1, 1), 'b', "SW"), (new(-1, 0), 'h', "W"), (new(-1, -1), 'y', "NW"),
    };

    private static readonly HashSet<string> PlainNames = new(StringComparer.Ordinal)
    {
        "",
        "stone",
        "wall",
        "floor of a room",
        "dark part of a room",
        "corridor",
        "lit corridor",
    };

    /// <summary>The Tile offset a move key (hjklyubn, or a run's capital) aims at; null for any other key.</summary>
    public static TilePos? Step(int key)
    {
        char k = char.ToLowerInvariant((char)key);
        foreach (var m in MoveKeys)
        {
            if (m.Key == k)
                return m.Step;
        }
        return null;
    }

    /// <summary>The move key for a step to a neighbouring Tile.</summary>
    private static string DirKey(TilePos d)
    {
        foreach (var m in MoveKeys)
        {
            if (m.Step == d)
                return m.Key.ToString();
        }
        throw new ArgumentOutOfRangeException(nameof(d), d, "not a step to a neighbouring Tile");
    }

    /// <summary>Ctrl-&lt;letter&gt;.</summary>
    public static int Ctrl(char c) => c - 96;

    /// <summary>Meta-&lt;letter&gt;: NetHack's default keys for #pray, #chat and friends.</summary>
    public static int Meta(char c) => c | 0x80;

    public static CommandEntry KeysEntry(string label, string keys)
    {
        var arr = new int[keys.Length];
        for (int i = 0; i < keys.Length; i++)
            arr[i] = keys[i];
        return new CommandEntry(label, Keys: arr);
    }

    public static CommandEntry KeysEntry(string label, params int[] keys) =>
        new(label, Keys: keys);

    public static CommandEntry KeysEntry(string label, int firstKey, string suffix)
    {
        var arr = new int[1 + suffix.Length];
        arr[0] = firstKey;
        for (int i = 0; i < suffix.Length; i++)
            arr[1 + i] = suffix[i];
        return new CommandEntry(label, Keys: arr);
    }

    /// <summary>The first ring for `tile`, from the Snapshot `s`; on the Hero's own Tile Enhance comes
    /// first while `canEnhance` (SkillAdvance.Ready).</summary>
    public static List<CommandEntry> ForTile(Snapshot s, TilePos tile, LockedDoors? locked = null, bool canEnhance = false)
    {
        var hero = s.Hero;
        int i = tile.Index;
        var terrain = (TerrainKind)s.Terrain[i];
        var list = new List<CommandEntry>();

        if (tile == hero)
        {
            if (canEnhance)
                list.Add(KeysEntry("Enhance", Meta('e')));
            if (terrain == TerrainKind.StairsDown)
                list.Add(KeysEntry("Go down", ">"));
            else if (terrain == TerrainKind.StairsUp)
                list.Add(KeysEntry("Go up", "<"));
            list.Add(KeysEntry("Pick up", ","));
            list.Add(KeysEntry("Search", "s"));
            list.Add(KeysEntry("Look here", ":"));
            list.Add(KeysEntry("Inventory", "i"));
            list.Add(KeysEntry("Pray", Meta('p')));
        }
        else
        {
            var d = tile - hero;
            var g = (GlyphClass)s.GClass[i];
            bool monster = s.Monsters[i] >= 0 || g == GlyphClass.Monster;
            if (Math.Abs(d.X) <= 1 && Math.Abs(d.Y) <= 1 && !monster && locked?.IsLocked(s, tile) == true)
            {
                LockedDoorRing(s, DirKey(d), list);
            }
            else if (Math.Abs(d.X) <= 1 && Math.Abs(d.Y) <= 1)
            {
                string dir = DirKey(d);
                if (monster)
                {
                    list.Add(KeysEntry("Attack", "F" + dir));
                    list.Add(KeysEntry("Chat", Meta('c'), dir));
                }
                if (terrain == TerrainKind.DoorClosed)
                    list.Add(KeysEntry("Open", "o" + dir));
                else if (terrain == TerrainKind.DoorOpen)
                    list.Add(KeysEntry("Close", "c" + dir));
                if (!monster && terrain != TerrainKind.DoorClosed)
                    list.Add(KeysEntry("Step", dir));
                if (g == GlyphClass.Object)
                    list.Add(KeysEntry("Step, pick up", dir + ","));
                list.Add(KeysEntry("Kick", Ctrl('d'), dir));
            }
            else
            {
                list.Add(new CommandEntry("Travel", Travel: tile));
                if (g == GlyphClass.Object)
                    list.Add(new CommandEntry("Go and pick up", Travel: tile, Then: new[] { (int)',' }));
            }
        }

        list.Add(new CommandEntry("More…", More: More()));
        return list;
    }

    /// <summary>A locked door next to the Hero: Kick, Unlock (with a tool), Check for traps, Cast (with spells).</summary>
    private static void LockedDoorRing(Snapshot s, string dir, List<CommandEntry> list)
    {
        list.Add(KeysEntry("Kick", Ctrl('d'), dir));
        if (UnlockingTool(s.Invent) is { } tool)
            list.Add(KeysEntry("Unlock", "a") with { Pick = tool.Letter, Answers = new[] { new Answer("direction", dir[0]), new Answer("Unlock it?", 'y') } });
        list.Add(KeysEntry("Check for traps", Meta('u'), dir));
        if (s.Spells.Count > 0)
            list.Add(KeysEntry("Cast", "Z"));
    }

    /// <summary>NetHack's own order (lock.c autokey): skeleton key ("key" unidentified), lock pick, credit card.</summary>
    private static InventoryItem? UnlockingTool(IReadOnlyList<InventoryItem> pack)
    {
        static bool Named(InventoryItem it, string what) =>
            it.ItemClass == "(" && System.Text.RegularExpressions.Regex.IsMatch(it.Name, $@"\b{what}s?\b");
        return pack.FirstOrDefault(it => Named(it, "key"))
            ?? pack.FirstOrDefault(it => Named(it, "lock pick"))
            ?? pack.FirstOrDefault(it => Named(it, "credit card"));
    }

    /// <summary>The Tip's hint: the first two Commands of the Tile's ring, not Travel or More…</summary>
    public static List<string> Hint(Snapshot s, TilePos tile, LockedDoors? locked = null, bool canEnhance = false)
    {
        var list = new List<string>(2);
        foreach (var e in ForTile(s, tile, locked, canEnhance))
        {
            if (list.Count < 2 && e.Label is not ("Travel" or "More…"))
                list.Add(e.Label);
        }
        return list;
    }

    /// <summary>The "More…" ring: every other Command by kind.</summary>
    public static IReadOnlyList<CommandEntry> More() => new CommandEntry[]
    {
        new("Items", More: new[]
        {
            KeysEntry("Eat", "e"),
            KeysEntry("Quaff", "q"),
            KeysEntry("Read", "r"),
            KeysEntry("Apply", "a"),
            KeysEntry("Wield", "w"),
            KeysEntry("Throw", "t"),
            KeysEntry("Drop", "d"),
            KeysEntry("Drop many", "D"),
        }),
        new("Wear", More: new[]
        {
            KeysEntry("Wear", "W"),
            KeysEntry("Take off", "T"),
            KeysEntry("Put on", "P"),
            KeysEntry("Remove", "R"),
            KeysEntry("Quiver", "Q"),
            KeysEntry("Swap weapons", "x"),
        }),
        new("Actions", More: new[]
        {
            KeysEntry("Fire", "f"),
            KeysEntry("Cast", "Z"),
            KeysEntry("Kick", Ctrl('d')),
            KeysEntry("Chat", Meta('c')),
            KeysEntry("Loot", Meta('l')),
            KeysEntry("Offer", Meta('o')),
            KeysEntry("Sit", Meta('s')),
            KeysEntry("Enhance", Meta('e')),
        }),
        new("Info", More: new[]
        {
            KeysEntry("Look here", ":"),
            KeysEntry("Discoveries", "\\"),
            KeysEntry("Messages", Ctrl('p')),
            KeysEntry("Attributes", Ctrl('x')),
            KeysEntry("Overview", Ctrl('o')),
            KeysEntry("Help", "?"),
        }),
    };

    /// <summary>
    /// The name of what the Tile holds, from its Glyph, for the middle of the ring.
    /// Empty for an unexplored Tile.
    /// </summary>
    public static string Describe(Snapshot s, TilePos tile, Func<int, string> glyphName, LockedDoors? locked = null)
    {
        if (tile == s.Hero)
            return "You";
        if (locked?.IsLocked(s, tile) == true)
            return "locked door";
        int i = tile.Index;
        if ((GlyphClass)s.GClass[i] == GlyphClass.Unexplored)
            return string.Empty;
        return glyphName(s.Glyphs[i]);
    }

    /// <summary>
    /// True if the Tile is unexplored, bare stone, wall, floor or corridor: nothing worth a name.
    /// Never the Hero's Tile.
    /// </summary>
    public static bool IsPlain(Snapshot s, TilePos tile, Func<int, string> glyphName)
    {
        if (tile == s.Hero)
            return false;
        int i = tile.Index;
        var g = (GlyphClass)s.GClass[i];
        if (g == GlyphClass.Unexplored)
            return true;
        return g == GlyphClass.Terrain && PlainNames.Contains(glyphName(s.Glyphs[i]));
    }
}
