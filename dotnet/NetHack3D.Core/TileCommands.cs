namespace NetHack3D.Core;

public sealed record CommandEntry(
    string Label,
    int[]? Keys = null,
    TilePos? Travel = null,
    int[]? Then = null,
    IReadOnlyList<CommandEntry>? More = null,
    string? Pick = null,
    InventoryItem? Item = null,
    SpellEntry? Spell = null,
    bool Pinned = false,
    bool Faded = false);

/// <summary>
/// What the Hero can do at a Tile, as Command ring entries.
/// Only existing NetHack Commands: the ring is a shortcut to keys, never a new rule.
/// </summary>
public static class TileCommands
{
    public const int Esc = 27;

    private static readonly Dictionary<TilePos, string> Dirs = new()
    {
        [new TilePos(-1, -1)] = "y",
        [new TilePos(0, -1)] = "k",
        [new TilePos(1, -1)] = "u",
        [new TilePos(-1, 0)] = "h",
        [new TilePos(1, 0)] = "l",
        [new TilePos(-1, 1)] = "b",
        [new TilePos(0, 1)] = "j",
        [new TilePos(1, 1)] = "n",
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

    /// <summary>The first ring for `tile`, from the Snapshot `s`.</summary>
    public static List<CommandEntry> ForTile(Snapshot s, TilePos tile)
    {
        var hero = s.Hero;
        int i = tile.Index;
        var terrain = (TerrainKind)s.Terrain[i];
        var list = new List<CommandEntry>();

        if (tile == hero)
        {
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
            if (Math.Abs(d.X) <= 1 && Math.Abs(d.Y) <= 1)
            {
                string dir = Dirs[d];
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

    /// <summary>The Tip's hint: the first two Commands of the Tile's ring, not Travel or More…</summary>
    public static List<string> Hint(Snapshot s, TilePos tile)
    {
        var list = new List<string>(2);
        foreach (var e in ForTile(s, tile))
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
    public static string Describe(Snapshot s, TilePos tile, Func<int, string> glyphName)
    {
        if (tile == s.Hero)
            return "You";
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
