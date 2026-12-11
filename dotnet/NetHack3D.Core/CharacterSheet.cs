using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;

namespace NetHack3D.Core;

/// <summary>One paper doll slot: the Bridge's slot id, its name, and the item worn there, if any.</summary>
public sealed record DollSlot(string Id, string Name, InventoryItem? Item);

/// <summary>A line of the Ctrl-X attributes text: a section heading ("Background:") or a body line.</summary>
public sealed record AttributeLine(string Text, bool IsHeading);

/// <summary>
/// The Character sheet's contents, built from a Snapshot and the Core's Ctrl-X attributes text:
/// the paper doll, the stats and the attributes lines.
/// </summary>
public sealed class CharacterSheet
{
    /// <summary>The Bridge's slot ids (nhbridge.c worn_slot) in the sheet's order, with their names.</summary>
    public static readonly IReadOnlyList<(string Id, string Name)> SlotOrder = new[]
    {
        (SlotId.Weapon, "Weapon"), (SlotId.Offhand, "Off-hand"), (SlotId.AltWeapon, "Alt weapon"), (SlotId.Quiver, "Quiver"),
        (SlotId.Helmet, "Helmet"), (SlotId.Cloak, "Cloak"), (SlotId.Body, "Body armour"), (SlotId.Shirt, "Shirt"),
        (SlotId.Gloves, "Gloves"), (SlotId.Boots, "Boots"), (SlotId.Amulet, "Amulet"), (SlotId.RingLeft, "Left ring"),
        (SlotId.RingRight, "Right ring"), (SlotId.Eyewear, "Eyewear"),
    };

    private static readonly (string Key, string Label)[] AbilityKeys =
        { ("str", "Str"), ("dx", "Dex"), ("co", "Con"), ("in", "Int"), ("wi", "Wis"), ("ch", "Cha") };

    public IReadOnlyList<DollSlot> Slots { get; private init; } = Array.Empty<DollSlot>();

    /// <summary>Str..Cha with their values as the Core shows them ("18/50").</summary>
    public IReadOnlyList<(string Label, string Value)> Abilities { get; private init; } = Array.Empty<(string, string)>();

    /// <summary>The Hero's name and rank title ("Hero the Stripling").</summary>
    public string Title { get; private init; } = "";

    public string Ac { get; private init; } = "";
    public string Level { get; private init; } = "";

    /// <summary>Experience points (needs the showexp option).</summary>
    public string Experience { get; private init; } = "";

    public string Alignment { get; private init; } = "";
    public string Hunger { get; private init; } = "";
    public IReadOnlyList<string> Conditions { get; private init; } = Array.Empty<string>();

    /// <summary>The Ctrl-X text without its "...'s attributes:" title (the sheet has its own).</summary>
    public IReadOnlyList<AttributeLine> Attributes { get; private init; } = Array.Empty<AttributeLine>();

    /// <summary>Whether <paramref name="other"/> shows exactly this: every slot, stat and line equal (the open sheet skips
    /// a rebuild for a Snapshot that changes none of them). A new shown property goes here too.</summary>
    public bool SameAs(CharacterSheet other) =>
        Slots.SequenceEqual(other.Slots)
        && Abilities.SequenceEqual(other.Abilities)
        && (Title, Ac, Level, Experience, Alignment, Hunger) == (other.Title, other.Ac, other.Level, other.Experience, other.Alignment, other.Hunger)
        && Conditions.SequenceEqual(other.Conditions)
        && Attributes.SequenceEqual(other.Attributes);

    public static CharacterSheet Build(Snapshot s, IReadOnlyList<string> attributeLines)
    {
        string Field(string key) => StatusLine.Field(s, key);
        string hunger = Field("hunger");
        string experience = Field("exp").TrimStart('/');
        return new CharacterSheet
        {
            Slots = SlotOrder
                .Select(o => new DollSlot(o.Id, o.Name, s.Invent.FirstOrDefault(i => i.Slot == o.Id)))
                .ToList(),
            Abilities = AbilityKeys.Select(a => (a.Label, Field(a.Key))).ToList(),
            Title = Field("title"),
            Ac = Field("ac"),
            Level = Field("xp"),
            Experience = experience,
            Alignment = Field("align"),
            Hunger = hunger == "" ? "Not hungry" : hunger,
            Conditions = s.Conditions,
            Attributes = DropEmptyHeadings(attributeLines
                .Where(l => l.Trim() != "" && !l.EndsWith("attributes:"))
                .Select(l => new AttributeLine(l.Trim(), !l.StartsWith(' ')))
                .Where(l => l.IsHeading || !ShownAsStat(l.Text, s.Conditions, experience != ""))
                .ToList()),
        };
    }

    /// <summary>
    /// insight.c's lines that only repeat a stat the sheet shows: a plain Str..Cha value, a plain AC, the
    /// hunger state, a condition of the status line, the experience points (when the sheet has them). One
    /// that says more ("(current; base:14)", "the best possible", "permanently blind", "20 more needed") stays.
    /// </summary>
    private static readonly Regex StatLine = new(
        @"^(Your (strength|dexterity|constitution|intelligence|wisdom|charisma) is [^ (]+"
        + @"|Your armor class is -?\d+"
        + @"|You (are|aren't) (satiated|not hungry|hungry|weak from severe hunger|faint(ing|ed) due to starvation)( <\d+>)?)\.$");

    /// <summary>A condition's Status line, as insight.c writes it when nothing more is known.</summary>
    private static readonly Dictionary<string, string> ConditionLine = new()
    {
        ["Stun"] = "You are stunned.", ["Conf"] = "You are confused.", ["Hallu"] = "You are hallucinating.",
        ["Blind"] = "You are temporarily blind.", ["Deaf"] = "You are deaf.", ["Lev"] = "You are levitating.",
        ["Fly"] = "You are flying.",
    };

    private static readonly Regex ExperienceLine = new(@"^You have \d+ experience points?\.$");

    private static bool ShownAsStat(string line, IReadOnlyList<string> conditions, bool experienceShown) =>
        StatLine.IsMatch(line)
        || (experienceShown && ExperienceLine.IsMatch(line))
        || conditions.Any(c => ConditionLine.TryGetValue(c, out var l) && l == line);

    /// <summary>Drops a heading left with no lines under it.</summary>
    private static List<AttributeLine> DropEmptyHeadings(List<AttributeLine> lines) =>
        lines.Where((l, i) => !l.IsHeading || (i + 1 < lines.Count && !lines[i + 1].IsHeading)).ToList();

    /// <summary>
    /// Whether a Menu is the Core's Ctrl-X window: plain text (nothing to pick) whose first line
    /// is "&lt;name&gt;'s attributes:".
    /// </summary>
    public static bool IsAttributesText(MenuData m) =>
        m.Items.Count > 0
        && m.Items.All(i => !i.Selectable)
        && m.Items[0].Text.TrimEnd().EndsWith("attributes:", StringComparison.Ordinal);
}
