using NetHack3D.Core;

namespace NetHack3D.Core.Tests;

/// <summary>Builders the Core tests share: a whole-map Snapshot, pack items, menu lines, spells, and the keys and labels tests compare, and the repository's top folder.</summary>
internal static class Fixtures
{
    /// <summary>The repository's top folder (the one holding NetHack3D.sln), for tests that read the project's data files.</summary>
    public static string RepoRoot()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir != null && !File.Exists(Path.Combine(dir.FullName, "NetHack3D.sln"))) dir = dir.Parent;
        return dir?.FullName ?? throw new InvalidOperationException("NetHack3D.sln not found above " + AppContext.BaseDirectory);
    }

    /// <summary>
    /// A Snapshot whose every tile is <paramref name="fill"/> with <paramref name="flags"/>, no monster (-1) and glyph
    /// <paramref name="glyphFill"/> (-1: none; NewcomerHintsTests names glyph 0 "floor of a room"). Every map array is full size.
    /// </summary>
    public static Snapshot Map(
        TerrainKind fill = TerrainKind.Floor,
        TilePos hero = default,
        int glyphFill = -1,
        byte flags = 0,
        int depth = 0,
        int dnum = 0,
        int hp = 0,
        int hpMax = 0,
        IReadOnlyDictionary<string, string>? status = null,
        IReadOnlyList<string>? messages = null,
        IReadOnlyList<InventoryItem>? invent = null,
        IReadOnlyList<SpellEntry>? spells = null,
        IReadOnlyList<InventoryItem>? here = null)
    {
        int n = MapConstants.TileCount;
        var terrain = new byte[n];
        Array.Fill(terrain, (byte)fill);
        var flagArr = new byte[n];
        Array.Fill(flagArr, flags);
        var monsters = new int[n];
        Array.Fill(monsters, -1);
        var glyphs = new int[n];
        Array.Fill(glyphs, glyphFill);
        return new Snapshot
        {
            Terrain = terrain,
            Flags = flagArr,
            GClass = new byte[n],
            Color = new byte[n],
            Chars = new int[n],
            Monsters = monsters,
            Glyphs = glyphs,
            Hero = hero,
            Depth = depth,
            Dnum = dnum,
            Hp = hp,
            HpMax = hpMax,
            Status = status ?? new Dictionary<string, string>(),
            Messages = messages ?? Array.Empty<string>(),
            Invent = invent ?? Array.Empty<InventoryItem>(),
            Spells = spells ?? Array.Empty<SpellEntry>(),
            Here = here ?? Array.Empty<InventoryItem>(),
            HereTotal = here?.Count ?? 0,
        };
    }

    /// <summary>A pack item; its glyph character is its class.</summary>
    public static InventoryItem Item(
        string letter,
        string cls = ")",
        string name = "a thing",
        string slot = "",
        Buc buc = Buc.Unknown,
        int glyph = 0,
        long qty = 1) =>
        new(letter, cls, glyph, cls, 7, qty, buc, slot, name);

    /// <summary>A level-1 attack spell at 5 Pw, 0% fail.</summary>
    public static SpellEntry Spell(string letter, string name) => new(letter, name, 1, "attack", 5, 0, "");

    /// <summary>A menu line that is not a choice: a heading, or text.</summary>
    public static MenuLine Head(string text) => new("", text, false, false, "", 0, false);

    /// <summary>A choice that is an object (its glyph shown).</summary>
    public static MenuLine Obj(string letter, string text) => new(letter, text, true, false, ")", 0, true);

    /// <summary>A choice that is not an object ("your bare hands", "(list everything)", a spell).</summary>
    public static MenuLine Pick(string letter, string text) => new(letter, text, true, false, "", 0, false);

    /// <summary>A command's keys as a string, one char per key code; "&lt;none&gt;" for a command without keys.</summary>
    public static string Keys(CommandEntry e) => e.Keys is null ? "<none>" : new string(e.Keys.Select(k => (char)k).ToArray());

    /// <summary>The labels of commands, in order.</summary>
    public static string[] Labels(IEnumerable<CommandEntry> entries) => entries.Select(e => e.Label).ToArray();
}
