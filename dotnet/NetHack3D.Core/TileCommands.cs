namespace NetHack3D.Core;

/// <summary>A key for the Core's question whose prompt contains `Ask`; any other question ends the answers.</summary>
public sealed record Answer(string Ask, int Key);

/// <param name="Answers">After `Pick`, replies to the Core's next questions, each only to its own (Unlock: direction, "Unlock it?").</param>
/// <param name="Offered">False for a prompt's answer its own list leaves out ("[hb>]"): shown dimmed, still picked.</param>
public sealed record CommandEntry(
    string Label,
    int[]? Keys = null,
    TilePos? Travel = null,
    int[]? Then = null,
    IReadOnlyList<CommandEntry>? More = null,
    string? Pick = null,
    IReadOnlyList<Answer>? Answers = null,
    bool Offered = true)
{
    /// <summary>The keycap a list shows for it: its first key when that can stand on a keycap, else "".</summary>
    public string KeyCap => Keys is { Length: > 0 } k ? KeyCodes.Cap(k[0]) ?? "" : "";
}

/// <summary>
/// What the Hero can do at a Tile, as Command ring entries.
/// Only existing NetHack Commands: the ring is a shortcut to keys, never a new rule.
/// </summary>
public static class TileCommands
{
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

    /// <summary>The move key for a step to a neighbouring Tile; null for any other offset.</summary>
    public static char? KeyOf(TilePos step)
    {
        foreach (var m in MoveKeys)
        {
            if (m.Step == step)
                return m.Key;
        }
        return null;
    }

    /// <summary>The move key for a step to a neighbouring Tile.</summary>
    private static string DirKey(TilePos d) =>
        KeyOf(d)?.ToString() ?? throw new ArgumentOutOfRangeException(nameof(d), d, "not a step to a neighbouring Tile");

    public static CommandEntry KeysEntry(string label, string keys)
    {
        var arr = new int[keys.Length];
        for (int i = 0; i < keys.Length; i++)
            arr[i] = keys[i];
        return new CommandEntry(label, Keys: arr);
    }

    public static CommandEntry KeysEntry(string label, params int[] keys) =>
        new(label, Keys: keys);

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
                list.Add(Commands.Enhance);
            if (terrain == TerrainKind.StairsDown)
                list.Add(Commands.GoDown);
            else if (terrain == TerrainKind.StairsUp)
                list.Add(Commands.GoUp);
            // Things underfoot: Pick up before the doors, so the pad's Ⓐ Ⓐ isn't a door (agent-tester issue 94).
            bool things = HereActions.Total(s) > 0;
            if (things)
                list.Add(Commands.PickUp);
            DoorsBeside(s, TerrainKind.DoorClosed, OpenDoor, "o", list);
            DoorsBeside(s, TerrainKind.DoorOpen, CloseDoor, "c", list);
            if (DigDown(s) is { } digDown)
                list.Add(digDown);
            if (!things)
                list.Add(Commands.PickUp);
            list.Add(Commands.Search);
            list.Add(KeysEntry("Look here", ":"));
            list.Add(KeysEntry("Inventory", "i")); // Pray is in More… (issue 51)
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
                if (!monster && terrain is TerrainKind.Wall or TerrainKind.Stone && DiggingTool(s.Invent) is { } digger)
                    list.Add(Dig("Dig", digger, dir[0]));
                if (monster)
                {
                    list.Add(KeysEntry("Attack", "F" + dir));
                    list.Add(Commands.Toward(KeysEntry("Chat", KeyCodes.Meta('c')), dir));
                }
                if (terrain == TerrainKind.DoorClosed)
                    list.Add(KeysEntry("Open", "o" + dir));
                else if (terrain == TerrainKind.DoorOpen)
                    list.Add(KeysEntry("Close", "c" + dir));
                if (!monster && terrain != TerrainKind.DoorClosed)
                    list.Add(KeysEntry("Step", dir));
                if (g == GlyphClass.Object)
                    list.Add(KeysEntry("Step, pick up", dir + ","));
                list.Add(Commands.Toward(Commands.Kick, dir));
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

    /// <summary>
    /// `label` (`key`) when a door of `kind` is beside the Hero, so the pad's Ⓐ ring reaches it (issue 42); with one
    /// such door its direction is answered and its side named ("Open door W", agent-tester issue 94), with more the
    /// Core's direction ring asks which.
    /// </summary>
    private static void DoorsBeside(Snapshot s, TerrainKind kind, string label, string key, List<CommandEntry> list)
    {
        var doors = MoveKeys.Where(m => (s.Hero + m.Step) is { InBounds: true } t && (TerrainKind)s.Terrain[t.Index] == kind)
            .ToList();
        if (doors.Count == 0)
            return;
        list.Add(doors.Count == 1
            ? KeysEntry($"{label} {doors[0].Label}", key) with { Answers = new[] { new Answer(CoreText.DirectionAsk, doors[0].Key) } }
            : KeysEntry(label, key));
    }

    /// <summary>The Hero's own ring's door entries, named by side after this ("Open door W").</summary>
    public const string OpenDoor = "Open door", CloseDoor = "Close door";

    /// <summary>A door entry's label without its side ("Open door W" → <see cref="OpenDoor"/>), for its icon; others as
    /// they are. Allocates nothing (the ring looks icons up as it draws).</summary>
    public static string WithoutSide(string label) =>
        label.StartsWith(OpenDoor + " ", StringComparison.Ordinal) ? OpenDoor
        : label.StartsWith(CloseDoor + " ", StringComparison.Ordinal) ? CloseDoor
        : label;

    /// <summary>A locked door next to the Hero: Kick, Unlock (with a tool), Check for traps, Cast (with spells).</summary>
    private static void LockedDoorRing(Snapshot s, string dir, List<CommandEntry> list)
    {
        list.Add(Commands.Toward(Commands.Kick, dir));
        if (UnlockingTool(s.Invent) is { } tool)
            list.Add(KeysEntry("Unlock", "a") with { Pick = tool.Letter, Answers = new[] { new Answer(CoreText.DirectionAsk, dir[0]), new Answer("Unlock it?", 'y') } });
        list.Add(Commands.Toward(KeysEntry("Check for traps", KeyCodes.Meta('u')), dir));
        if (s.Spells.Count > 0)
            list.Add(Commands.Cast);
    }

    /// <summary>"Dig down" with the pack's digging tool, or null without one: the Hero's ring, and the Here panel's first
    /// action while the Hero is down in a pit (agent-tester issue 44).</summary>
    public static CommandEntry? DigDown(Snapshot s) => DiggingTool(s.Invent) is { } digger ? Dig("Dig down", digger, '>') : null;

    /// <summary>Apply the digging tool, its direction answered (dig.c use_pick_axe asks "In what direction do you want to dig?").</summary>
    private static CommandEntry Dig(string label, InventoryItem tool, char dir) =>
        KeysEntry(label, "a") with { Pick = tool.Letter, Answers = new[] { new Answer(CoreText.DirectionAsk, dir) } };

    /// <summary>A pick-axe or a dwarvish mattock ("broad pick" until known): the tools apply digs with.</summary>
    private static InventoryItem? DiggingTool(IReadOnlyList<InventoryItem> pack) =>
        pack.FirstOrDefault(it => it.ItemClass is "(" or ")"
            && System.Text.RegularExpressions.Regex.IsMatch(it.Name, @"\b(pick-axe|dwarvish mattock|broad pick)s?\b"));

    /// <summary>NetHack's own order (lock.c autokey): skeleton key ("key" unidentified), lock pick, credit card.</summary>
    private static InventoryItem? UnlockingTool(IReadOnlyList<InventoryItem> pack)
    {
        static bool Named(InventoryItem it, string what) =>
            it.ItemClass == "(" && System.Text.RegularExpressions.Regex.IsMatch(it.Name, $@"\b{what}s?\b");
        return pack.FirstOrDefault(it => Named(it, "key"))
            ?? pack.FirstOrDefault(it => Named(it, "lock pick"))
            ?? pack.FirstOrDefault(it => Named(it, "credit card"));
    }

    /// <summary>
    /// A Tile's Tip: its name and, on the next line after <paramref name="hintPrefix"/>, its <see cref="Hint"/>
    /// joined by " · " (no line when there is none); "" on a plain Tile. One wording for the mouse's Tip and the
    /// map's pad Tip; the mouse adds its own prefix.
    /// </summary>
    public static string TipText(Snapshot s, TilePos tile, Func<int, string> glyphName, LockedDoors? locked = null,
        bool canEnhance = false, string hintPrefix = "")
    {
        if (IsPlain(s, tile, glyphName))
            return "";
        string text = Describe(s, tile, glyphName, locked);
        var hint = Hint(s, tile, locked, canEnhance);
        if (hint.Count > 0)
            text += "\n" + hintPrefix + string.Join(" · ", hint);
        return text;
    }

    /// <summary>The Tip's hint: the first two Commands of the Tile's ring, not Travel or More… (public for tests: <see cref="TipText"/> is the way in).</summary>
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

    /// <summary>The "More…" ring: every other Command by kind, and the `#` list for the rest.</summary>
    public static IReadOnlyList<CommandEntry> More() => new CommandEntry[]
    {
        new("Items", More: new[]
        {
            KeysEntry("Eat", "e"),
            Commands.Quaff,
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
            Commands.Fire,
            Commands.Cast,
            Commands.Kick,
            KeysEntry("Chat", KeyCodes.Meta('c')),
            Commands.Loot,
            Commands.Offer,
            Commands.Sit,
            KeysEntry("Engrave", "E"),
        }),
        new("Info", More: new[]
        {
            KeysEntry("Look here", ":"),
            KeysEntry("Discoveries", "\\"),
            KeysEntry("Messages", KeyCodes.Ctrl('p')),
            KeysEntry("Attributes", KeyCodes.Ctrl('x')),
            KeysEntry("Overview", KeyCodes.Ctrl('o')),
            Commands.Enhance,
            KeysEntry("Help", "?"),
        }),
        Commands.Pray, // out of the Hero's ring: not one step from the everyday entries (issue 51)
        KeysEntry("# Command", "#"), // the `#` list: with no keyboard, the way to every other Command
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
    /// Never the Hero's Tile. (Public for tests: <see cref="TipText"/> is the way in.)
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
