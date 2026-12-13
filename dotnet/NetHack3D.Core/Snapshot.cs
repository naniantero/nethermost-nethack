namespace NetHack3D.Core;

public readonly record struct LightSource(int X, int Y, int Radius);

/// <summary>A blow, miss or death the Core reported this turn: on Tile (X, Y), from (FromX, FromY); Mon the monster, or -1.</summary>
public readonly record struct CombatEvent(string Kind, int X, int Y, int FromX, int FromY, int Mon)
{
    // The Kinds, as the Bridge names them (EVENT_KINDS in gdext/src/nethack_bridge.cpp).
    public const string Hit = "hit";
    public const string Miss = "miss";
    public const string Kill = "kill";
    public const string HeroHit = "hero_hit";
    public const string HeroMiss = "hero_miss";
    public const string HeroDie = "hero_die";

    /// <summary>
    /// The monster's Tile in a blow that both sides live through: where a hit or miss landed, or where a blow at the
    /// hero came from. Null for a kill or the hero's death.
    /// </summary>
    public TilePos? MonsterTile => Kind switch
    {
        Hit or Miss => new TilePos(X, Y),
        HeroHit or HeroMiss => new TilePos(FromX, FromY),
        _ => null,
    };
}

public readonly record struct MonsterVanish(int FromX, int FromY, int X, int Y, int Mon);

public readonly record struct StatusFieldInfo(int Color, int Percent, int Change);

/// <summary>The Bridge's slot ids (nhbridge.c worn_slot): where an item is worn or wielded, as <see cref="InventoryItem.Slot"/>.</summary>
public static class SlotId
{
    public const string Weapon = "weapon";
    public const string Offhand = "offhand";
    public const string AltWeapon = "alt_weapon";
    public const string Quiver = "quiver";
    public const string Helmet = "helmet";
    public const string Cloak = "cloak";
    public const string Body = "body";
    public const string Shirt = "shirt";
    public const string Gloves = "gloves";
    public const string Boots = "boots";
    public const string Amulet = "amulet";
    public const string RingLeft = "ring_left";
    public const string RingRight = "ring_right";
    public const string Eyewear = "eyewear";
}

/// <summary>What the Hero knows of an item's blessing: unknown until seen.</summary>
public enum Buc { Unknown, Blessed, Uncursed, Cursed }

public sealed record InventoryItem(
    string Letter,
    string ItemClass,
    int Glyph,
    string GlyphCh,
    int GlyphColor,
    long Quantity,
    Buc Buc,
    string Slot,
    string Name);

public sealed record SpellEntry(
    string Letter,
    string Name,
    int Level,
    string School,
    int Pw,
    int Fail,
    string Retention)
{
    /// <summary>The Hero has the Pw to cast it.</summary>
    public bool Affordable(int pw) => Pw <= pw;
}

public sealed record MenuLine(
    string Letter,
    string Text,
    bool Selectable,
    bool Selected,
    string GlyphCh,
    int GlyphColor,
    bool IsObject);

/// <summary>How many lines a Menu takes (NHB_PICK_* in bridge/nhbridge.h): none (a text window), one (answers at once), any.</summary>
public enum MenuHow
{
    None = 0,
    One = 1,
    Any = 2,
}

public sealed record MenuData(MenuHow How, string Prompt, IReadOnlyList<MenuLine> Items);

/// <summary>
/// A text question the Core waits on: "getlin" (its Prompt asks for a line of
/// text) or "ext_cmd" (a `#` command name; Commands lists what can be typed).
/// </summary>
public sealed record TextInputRequest(string Kind, string Prompt, IReadOnlyList<ExtCommand> Commands)
{
    // The Kinds, as the Bridge names them (gdext/src/nethack_bridge.cpp, "input" kind).
    /// <summary>A line of text, the Kind not IsExtCommand (for tests).</summary>
    public const string GetLine = "getlin";
    private const string ExtCommandKind = "ext_cmd";

    /// <summary>It asks for a `#` command name, not a line of text.</summary>
    public bool IsExtCommand => Kind == ExtCommandKind;
}

public sealed class Snapshot
{
    public bool Step { get; init; }
    public byte[] Terrain { get; init; } = Array.Empty<byte>();
    public byte[] Flags { get; init; } = Array.Empty<byte>();
    public byte[] GClass { get; init; } = Array.Empty<byte>();
    public byte[] Color { get; init; } = Array.Empty<byte>();
    public int[] Chars { get; init; } = Array.Empty<int>();
    public int[] Monsters { get; init; } = Array.Empty<int>();
    public int[] Glyphs { get; init; } = Array.Empty<int>();
    public IReadOnlyList<LightSource> Lights { get; init; } = Array.Empty<LightSource>();
    public TilePos Hero { get; init; }
    public int Depth { get; init; }
    public int Dnum { get; init; }
    public string QuestRole { get; init; } = string.Empty;
    public int Hp { get; init; }
    public int HpMax { get; init; }
    public IReadOnlyList<CombatEvent> Events { get; init; } = Array.Empty<CombatEvent>();

    /// <summary>The Hero died in this Snapshot's turn (its <see cref="CombatEvent.HeroDie"/>; not a death life saving undid).</summary>
    public bool HeroDied => Events.Any(e => e.Kind == CombatEvent.HeroDie);
    public IReadOnlyList<MonsterVanish> Vanishes { get; init; } = Array.Empty<MonsterVanish>();
    public IReadOnlyDictionary<string, string> Status { get; init; } = new Dictionary<string, string>();
    public IReadOnlyDictionary<string, StatusFieldInfo> StatusInfo { get; init; } = new Dictionary<string, StatusFieldInfo>();
    public IReadOnlyList<string> Conditions { get; init; } = Array.Empty<string>();
    public IReadOnlyList<InventoryItem> Invent { get; init; } = Array.Empty<InventoryItem>();
    /// <summary>Objects on the Hero's Tile as ':' would show them (at most 8): seen, or felt while Blind; none while Blind out of reach of the floor.</summary>
    public IReadOnlyList<InventoryItem> Here { get; init; } = Array.Empty<InventoryItem>();
    /// <summary>How many objects lie there, past the 8 in Here too.</summary>
    public int HereTotal { get; init; }
    /// <summary>The dungeon feature on the Hero's Tile ("staircase down", "fountain"), or "".</summary>
    public string HereFeature { get; init; } = string.Empty;
    public IReadOnlyList<SpellEntry> Spells { get; init; } = Array.Empty<SpellEntry>();
    public IReadOnlyList<string> Messages { get; init; } = Array.Empty<string>();
    public string Prompt { get; init; } = string.Empty;
    public string Choices { get; init; } = string.Empty;
    public MenuData? Menu { get; init; }
    public TextInputRequest? TextInput { get; init; }
    /// <summary>The Core waits in getpos with its cursor here; null otherwise.</summary>
    public TilePos? Getpos { get; init; }
}
