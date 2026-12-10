using NetHack3D.Core;
using Xunit;

namespace NetHack3D.Core.Tests;

public class ItemsListTests
{
    private static InventoryItem Item(string letter, string cls, string name, string buc = "", string slot = "", long qty = 1) =>
        new(letter, cls, 0, cls, 0, qty, buc, slot, name);

    private static readonly InventoryItem[] Pack =
    {
        Item("$", "$", "13 gold pieces", qty: 13),
        Item("a", ")", "a +1 long sword (weapon in hand)", "uncursed", "weapon"),
        Item("b", ")", "3 uncursed daggers", "uncursed", qty: 3),
        Item("c", "[", "an uncursed +0 ring mail (being worn)", "uncursed", "body"),
        Item("d", "!", "a smoky potion"),
        Item("e", "%", "2 food rations", qty: 2),
    };

    [Fact]
    public void The_class_tabs_are_All_then_only_the_classes_the_Hero_carries_in_tab_order()
    {
        Assert.Equal(
            new[] { ItemClassTab.All, ItemClassTab.Weapons, ItemClassTab.Armour, ItemClassTab.Food, ItemClassTab.Potions, ItemClassTab.Other },
            ItemsList.Classes(Pack));
    }

    [Fact]
    public void An_empty_pack_has_only_All()
    {
        Assert.Equal(new[] { ItemClassTab.All }, ItemsList.Classes(System.Array.Empty<InventoryItem>()));
    }

    [Fact]
    public void All_lists_the_pack_in_NetHacks_pack_order_and_a_class_only_its_own()
    {
        Assert.Equal(new[] { "$", "a", "b", "c", "e", "d" }, Letters(ItemsList.Rows(Pack, ItemClassTab.All)));
        Assert.Equal(new[] { "a", "b" }, Letters(ItemsList.Rows(Pack, ItemClassTab.Weapons)));
        Assert.Equal(new[] { "$" }, Letters(ItemsList.Rows(Pack, ItemClassTab.Other)));
    }

    [Fact]
    public void Without_a_question_every_row_is_lit()
    {
        Assert.All(ItemsList.Rows(Pack, ItemClassTab.All), r => Assert.True(r.Lit));
    }

    [Fact]
    public void In_prompt_mode_the_offered_items_are_lit_and_listed_first_the_rest_dimmed_after()
    {
        var menu = new MenuData(1, "What do you want to wield?", new[]
        {
            new MenuLine("a", "a +1 long sword (weapon in hand)", true, false, ")", 0, true),
            new MenuLine("b", "3 uncursed daggers", true, false, ")", 0, true),
            new MenuLine("-", "your bare hands", true, false, "", 0, false),
            new MenuLine("*", "(list everything)", true, false, "", 0, false),
        });
        var ask = ItemQuestion.From(menu, Pack)!;

        var rows = ItemsList.Rows(Pack, ItemClassTab.All, ask);

        Assert.Equal(new[] { "a", "b", "$", "c", "e", "d" }, Letters(rows));
        Assert.Equal(new[] { true, true, false, false, false, false }, rows.Select(r => r.Lit).ToArray());
    }

    [Fact]
    public void A_letter_finds_its_row_and_an_unknown_letter_none()
    {
        var rows = ItemsList.Rows(Pack, ItemClassTab.All);
        Assert.Equal(4, ItemsList.RowOf(rows, "e"));
        Assert.Null(ItemsList.RowOf(rows, "z"));
    }

    [Fact]
    public void A_row_name_keeps_the_count_drops_the_article_BUC_and_worn_note_and_starts_with_a_capital()
    {
        // BUC has its own column: the name doesn't say it again.
        Assert.Equal("3 Daggers", ItemsList.RowName(Pack[2]));
        Assert.Equal("+1 Long sword", ItemsList.RowName(Pack[1]));
        Assert.Equal("+0 Ring mail", ItemsList.RowName(Pack[3]));
        Assert.Equal("+2 Elven mithril-coat", ItemsList.RowName(Item("f", "[", "a cursed +2 elven mithril-coat", "cursed")));
        // Only the word the BUC column shows goes.
        Assert.Equal("Blessed scroll of remove curse", ItemsList.RowName(Item("g", "?", "a blessed scroll of remove curse")));
        Assert.Equal("2 Potions of holy water", ItemsList.RowName(Item("h", "!", "2 potions of holy water", "blessed")));
    }

    [Fact]
    public void What_an_item_is_worn_as_comes_from_the_Cores_note()
    {
        Assert.Equal("Weapon in hand", ItemsList.WornAs(Pack[1]));
        Assert.Equal("Being worn", ItemsList.WornAs(Pack[3]));
        Assert.Equal("", ItemsList.WornAs(Pack[2]));
    }

    private static string[] Letters(IReadOnlyList<ItemRow> rows) => rows.Select(r => r.Item.Letter).ToArray();
}
