using System.Collections.Generic;
using System.Linq;
using NetHack3D.Core;
using Xunit;

namespace NetHack3D.Core.Tests;

public class CharacterSheetTests
{
    private static InventoryItem Item(string letter, string slot, string name) =>
        new(letter, ")", 0, ")", 7, 1, "", slot, name);

    private static Snapshot Snap(IReadOnlyList<InventoryItem>? invent = null) => new()
    {
        Invent = invent ?? new List<InventoryItem>(),
    };

    [Fact]
    public void The_paper_doll_has_every_slot_in_a_fixed_order_and_fills_worn_ones()
    {
        var spear = Item("a", "weapon", "a +1 spear (weapon in hand)");
        var shield = Item("c", "offhand", "an uncursed +3 small shield (being worn)");
        var food = Item("d", "", "an uncursed food ration");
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
            "Status:", " You aren't hungry.",
        };
        var sheet = CharacterSheet.Build(new Snapshot(), lines);

        Assert.Equal(
            new[]
            {
                new AttributeLine("Background:", true),
                new AttributeLine("You are a Stripling, a level 1 human Valkyrie.", false),
                new AttributeLine("You are left-handed.", false),
                new AttributeLine("Status:", true),
                new AttributeLine("You aren't hungry.", false),
            },
            sheet.Attributes);
    }

    [Fact]
    public void A_blank_hunger_field_reads_not_hungry()
    {
        var s = new Snapshot { Status = new Dictionary<string, string> { ["hunger"] = "  " } };
        Assert.Equal("Not hungry", CharacterSheet.Build(s, new List<string>()).Hunger);
    }

    private static MenuLine Line(string text, bool selectable = false) =>
        new("", text, selectable, false, "", 7, false);

    [Fact]
    public void The_Ctrl_X_window_is_a_text_window_whose_first_line_names_the_attributes()
    {
        var ctrlX = new MenuData(0, "", new[] { Line("Hero the Valkyrie's attributes:"), Line(""), Line("Background:") });
        var other = new MenuData(0, "", new[] { Line("Things that are here:"), Line("a dagger") });
        var pick = new MenuData(1, "", new[] { Line("Hero the Valkyrie's attributes:"), Line("a - sword", true) });

        Assert.True(CharacterSheet.IsAttributesText(ctrlX));
        Assert.False(CharacterSheet.IsAttributesText(other));
        Assert.False(CharacterSheet.IsAttributesText(pick));
        Assert.False(CharacterSheet.IsAttributesText(new MenuData(0, "", new MenuLine[0])));
    }
}
