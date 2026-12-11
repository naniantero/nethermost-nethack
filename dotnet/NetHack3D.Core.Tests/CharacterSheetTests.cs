using System.Collections.Generic;
using System.Linq;
using NetHack3D.Core;
using Xunit;

namespace NetHack3D.Core.Tests;

public class CharacterSheetTests
{
    private static Snapshot Snap(IReadOnlyList<InventoryItem>? invent = null) => new()
    {
        Invent = invent ?? new List<InventoryItem>(),
    };

    [Fact]
    public void The_paper_doll_has_every_slot_in_a_fixed_order_and_fills_worn_ones()
    {
        var spear = Fixtures.Item("a", name: "a +1 spear (weapon in hand)", slot: "weapon");
        var shield = Fixtures.Item("c", name: "an uncursed +3 small shield (being worn)", slot: "offhand");
        var food = Fixtures.Item("d", name: "an uncursed food ration");
        var sheet = CharacterSheet.Build(Snap(new[] { spear, food, shield }), new List<string>());

        Assert.Equal(
            new[] { "weapon", "offhand", "alt_weapon", "quiver", "helmet", "cloak", "body", "shirt",
                    "gloves", "boots", "amulet", "ring_left", "ring_right", "eyewear" },
            sheet.Slots.Select(s => s.Id));
        Assert.Same(spear, sheet.Slots[0].Item);
        Assert.Same(shield, sheet.Slots[1].Item);
        Assert.All(sheet.Slots.Skip(2), s => Assert.Null(s.Item));
        Assert.Equal("Off-hand", sheet.Slots[1].Name);
        Assert.Equal("Eyewear", sheet.Slots[13].Name);
    }

    [Fact]
    public void Stats_come_from_the_status_fields_without_their_prefixes()
    {
        // As the Core sends them with showexp (a real Valkyrie start, St raised to show 18/xx).
        var s = new Snapshot
        {
            Status = new Dictionary<string, string>
            {
                ["str"] = "St:18/50", ["dx"] = "Dx:13", ["co"] = "Co:17", ["in"] = "In:8",
                ["wi"] = "Wi:11", ["ch"] = "Ch:9", ["align"] = "Neutral", ["ac"] = "AC:-2",
                ["xp"] = "Xp:3", ["exp"] = "/42", ["hunger"] = "Hungry", ["title"] = "Hero the Stripling  ",
            },
            Conditions = new[] { "Blind", "Conf" },
        };
        var sheet = CharacterSheet.Build(s, new List<string>());

        Assert.Equal(
            new[] { ("Str", "18/50"), ("Dex", "13"), ("Con", "17"), ("Int", "8"), ("Wis", "11"), ("Cha", "9") },
            sheet.Abilities);
        Assert.Equal("Hero the Stripling", sheet.Title);
        Assert.Equal("-2", sheet.Ac);
        Assert.Equal("3", sheet.Level);
        Assert.Equal("42", sheet.Experience);
        Assert.Equal("Neutral", sheet.Alignment);
        Assert.Equal("Hungry", sheet.Hunger);
        Assert.Equal(new[] { "Blind", "Conf" }, sheet.Conditions);
    }

    [Fact]
    public void Attributes_text_keeps_headings_and_body_lines_but_not_its_title_or_blank_lines()
    {
        var lines = new List<string>
        {
            "Hero the Valkyrie's attributes:", "", "Background:",
            " You are a Stripling, a level 1 human Valkyrie.", " You are left-handed.", "",
            "Status:", " You are unencumbered.",
        };
        var sheet = CharacterSheet.Build(new Snapshot(), lines);

        Assert.Equal(
            new[]
            {
                new AttributeLine("Background:", true),
                new AttributeLine("You are a Stripling, a level 1 human Valkyrie.", false),
                new AttributeLine("You are left-handed.", false),
                new AttributeLine("Status:", true),
                new AttributeLine("You are unencumbered.", false),
            },
            sheet.Attributes);
    }

    [Fact]
    public void Attributes_text_drops_lines_the_sheet_already_shows_as_stats()
    {
        // As insight.c writes them: plain Str..Cha, AC, hunger and status-line conditions are on the
        // sheet already; a characteristic with base/peak/limit, the best possible AC and the rest say more.
        var lines = new List<string>
        {
            "Hero the Valkyrie's attributes:", "", "Background:",
            " You are a Stripling, a level 1 human Valkyrie.", " You have 0 experience points.", "",
            "Basics:", " You have all 16 hit points.", " Your armor class is 6.", "",
            "Characteristics:", " Your strength is 18/50.", " Your dexterity is 13.", " Your constitution is 17.",
            " Your intelligence is 8.", " Your wisdom is 11.", " Your charisma is 9.", "",
            "Status:", " You aren't hungry.", " You are stunned.", " You are confused.", " You are unencumbered.",
        };
        var s = new Snapshot
        {
            Status = new Dictionary<string, string> { ["exp"] = "/0" },
            Conditions = new[] { "Stun", "Conf" },
        };

        Assert.Equal(
            new[]
            {
                "Background:", "You are a Stripling, a level 1 human Valkyrie.",
                "Basics:", "You have all 16 hit points.",
                "Status:", "You are unencumbered.",
            },
            CharacterSheet.Build(s, lines).Attributes.Select(a => a.Text));

        // Without showexp the sheet has no XP, so the line stays; one with the points to the next level says more.
        var more = new List<string>
        {
            "Background:", " You have 1 experience point.", " You have 20 experience points, 20 more needed to attain level 3.", "",
            "Basics:", " Your armor class is -39, the best possible.", "",
            "Characteristics:", " Your strength is 16 (current; base:14).", " Your dexterity is 13.", "",
            "Status:", " You are weak from severe hunger.", " You are stunned.",
        };
        Assert.Equal(
            new[]
            {
                "Background:", "You have 1 experience point.", "You have 20 experience points, 20 more needed to attain level 3.",
                "Basics:", "Your armor class is -39, the best possible.",
                "Characteristics:", "Your strength is 16 (current; base:14).",
                "Status:", "You are stunned.",
            },
            CharacterSheet.Build(new Snapshot(), more).Attributes.Select(a => a.Text));
    }

    [Fact]
    public void A_blank_hunger_field_reads_not_hungry()
    {
        var s = new Snapshot { Status = new Dictionary<string, string> { ["hunger"] = "  " } };
        Assert.Equal("Not hungry", CharacterSheet.Build(s, new List<string>()).Hunger);
    }

    [Fact]
    public void The_Ctrl_X_window_is_a_text_window_whose_first_line_names_the_attributes()
    {
        var ctrlX = new MenuData(MenuHow.None, "", new[] { Fixtures.Head("Hero the Valkyrie's attributes:"), Fixtures.Head(""), Fixtures.Head("Background:") });
        var other = new MenuData(MenuHow.None, "", new[] { Fixtures.Head("Things that are here:"), Fixtures.Head("a dagger") });
        var pick = new MenuData(MenuHow.One, "", new[] { Fixtures.Head("Hero the Valkyrie's attributes:"), Fixtures.Pick("", "a - sword") });

        Assert.True(CharacterSheet.IsAttributesText(ctrlX));
        Assert.False(CharacterSheet.IsAttributesText(other));
        Assert.False(CharacterSheet.IsAttributesText(pick));
        Assert.False(CharacterSheet.IsAttributesText(new MenuData(MenuHow.None, "", new MenuLine[0])));
    }

    [Fact]
    public void Two_sheets_from_the_same_state_are_the_same_and_a_changed_field_or_item_is_not()
    {
        var spear = Fixtures.Item("a", name: "a +1 spear (weapon in hand)", slot: "weapon");
        Snapshot With(string ac, params InventoryItem[] invent) => WithStr(ac, "16", invent);
        Snapshot WithStr(string ac, string str, params InventoryItem[] invent) => new()
        {
            Status = new Dictionary<string, string> { ["ac"] = "AC:" + ac, ["str"] = "St:" + str },
            Invent = invent,
            Conditions = new[] { "Blind" },
        };
        var lines = new List<string> { "Background:", " You are a warrior." };
        var sheet = CharacterSheet.Build(With("6", spear), lines);

        Assert.True(sheet.SameAs(CharacterSheet.Build(With("6", spear with { }), lines)));
        Assert.False(sheet.SameAs(CharacterSheet.Build(With("5", spear), lines)));
        Assert.False(sheet.SameAs(CharacterSheet.Build(WithStr("6", "17", spear), lines)));
        Assert.False(sheet.SameAs(CharacterSheet.Build(With("6", spear with { Name = "a +2 spear (weapon in hand)" }), lines)));
        Assert.False(sheet.SameAs(CharacterSheet.Build(With("6", spear), new List<string> { "Background:", " You are a priest." })));
        Assert.False(sheet.SameAs(CharacterSheet.Build(new Snapshot { Status = With("6").Status, Invent = new[] { spear } }, lines)));
    }
}
