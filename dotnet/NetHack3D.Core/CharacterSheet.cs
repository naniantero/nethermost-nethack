using System;
using System.Collections.Generic;
using System.Linq;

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
        ("weapon", "Weapon"), ("offhand", "Off-hand"), ("alt_weapon", "Alt weapon"), ("quiver", "Quiver"),
        ("helmet", "Helmet"), ("cloak", "Cloak"), ("body", "Body armour"), ("shirt", "Shirt"),
        ("gloves", "Gloves"), ("boots", "Boots"), ("amulet", "Amulet"), ("ring_left", "Left ring"),
        ("ring_right", "Right ring"), ("eyewear", "Eyewear"),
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

    public static CharacterSheet Build(Snapshot s, IReadOnlyList<string> attributeLines)
    {
        string Field(string key) => s.Status.TryGetValue(key, out var v) ? Value(v) : "";
        string hunger = Field("hunger");
        return new CharacterSheet
        {
            Slots = SlotOrder
                .Select(o => new DollSlot(o.Id, o.Name, s.Invent.FirstOrDefault(i => i.Slot == o.Id)))
                .ToList(),
            Abilities = AbilityKeys.Select(a => (a.Label, Field(a.Key))).ToList(),
            Title = Field("title"),
            Ac = Field("ac"),
            Level = Field("xp"),
            Experience = Field("exp").TrimStart('/'),
            Alignment = Field("align"),
            Hunger = hunger == "" ? "Not hungry" : hunger,
            Conditions = s.Conditions,
            Attributes = attributeLines
                .Where(l => l.Trim() != "" && !l.EndsWith("attributes:"))
                .Select(l => new AttributeLine(l.Trim(), !l.StartsWith(' ')))
                .ToList(),
        };
    }

    /// <summary>
    /// Whether a Menu is the Core's Ctrl-X window: plain text (nothing to pick) whose first line
    /// is "&lt;name&gt;'s attributes:".
    /// </summary>
    public static bool IsAttributesText(MenuData m) =>
        m.Items.Count > 0
        && m.Items.All(i => !i.Selectable)
        && m.Items[0].Text.TrimEnd().EndsWith("attributes:", StringComparison.Ordinal);

    /// <summary>A status field without its "St:" style prefix.</summary>
    private static string Value(string field)
    {
        int colon = field.IndexOf(':');
        return (colon >= 0 ? field[(colon + 1)..] : field).Trim();
    }
}
