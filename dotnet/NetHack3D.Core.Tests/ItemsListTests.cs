using NetHack3D.Core;
using Xunit;

namespace NetHack3D.Core.Tests;

public class ItemsListTests
{
    private static readonly InventoryItem[] Pack =
    {
        Fixtures.Item("$", "$", "13 gold pieces", qty: 13),
        Fixtures.Item("a", ")", "a +1 long sword (weapon in hand)", slot: "weapon", buc: Buc.Uncursed),
        Fixtures.Item("b", ")", "3 uncursed daggers", buc: Buc.Uncursed, qty: 3),
        Fixtures.Item("c", "[", "an uncursed +0 ring mail (being worn)", slot: "body", buc: Buc.Uncursed),
        Fixtures.Item("d", "!", "a smoky potion"),
        Fixtures.Item("e", "%", "2 food rations", qty: 2),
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
        var menu = new MenuData(MenuHow.One, "What do you want to wield?", new[]
        {
            Fixtures.Obj("a", "a +1 long sword (weapon in hand)"),
            Fixtures.Obj("b", "3 uncursed daggers"),
            Fixtures.Pick("-", "your bare hands"),
            Fixtures.Pick("*", "(list everything)"),
        });
        var ask = ItemQuestion.From(menu, Pack)!;

        var rows = ItemsList.Rows(Pack, ItemClassTab.All, ask);

        Assert.Equal(new[] { "a", "b", "$", "c", "e", "d" }, Letters(rows));
        Assert.Equal(new[] { true, true, false, false, false, false }, rows.Select(r => r.Lit).ToArray());
    }

    [Fact]
    public void A_row_name_keeps_the_count_drops_the_article_BUC_and_worn_note_and_starts_with_a_capital()
    {
        // BUC has its own column: the name doesn't say it again.
        Assert.Equal("3 Daggers", ItemsList.RowName(Pack[2]));
        Assert.Equal("+1 Long sword", ItemsList.RowName(Pack[1]));
        Assert.Equal("+0 Ring mail", ItemsList.RowName(Pack[3]));
        Assert.Equal("+2 Elven mithril-coat", ItemsList.RowName(Fixtures.Item("f", "[", "a cursed +2 elven mithril-coat", buc: Buc.Cursed)));
        // Only the word the BUC column shows goes.
        Assert.Equal("Blessed scroll of remove curse", ItemsList.RowName(Fixtures.Item("g", "?", "a blessed scroll of remove curse")));
        Assert.Equal("2 Potions of holy water", ItemsList.RowName(Fixtures.Item("h", "!", "2 potions of holy water", buc: Buc.Blessed)));
    }

    [Fact]
    public void What_an_item_is_worn_as_comes_from_the_Cores_note()
    {
        Assert.Equal("Weapon in hand", ItemsList.WornAs(Pack[1]));
        Assert.Equal("Being worn", ItemsList.WornAs(Pack[3]));
        Assert.Equal("", ItemsList.WornAs(Pack[2]));
    }

    [Fact]
    public void A_rows_slot_word_says_in_words_what_the_gold_icon_says()
    {
        // Issue 79: never state by colour alone (PRODUCT.md); the row's name drops the Core's note.
        Assert.Equal("Wielded", ItemsList.SlotWord(Pack[1]));
        Assert.Equal("Worn", ItemsList.SlotWord(Pack[3]));
        Assert.Equal("", ItemsList.SlotWord(Pack[2]));
        Assert.Equal("Quivered", ItemsList.SlotWord(Fixtures.Item("f", ")", "12 arrows (in quiver)", slot: SlotId.Quiver)));
        Assert.Equal("Alternate", ItemsList.SlotWord(Fixtures.Item("g", ")", "a bow (alternate weapon; not wielded)", slot: SlotId.AltWeapon)));
        Assert.Equal("Worn", ItemsList.SlotWord(Fixtures.Item("h", "=", "a ruby ring (on left hand)", slot: SlotId.RingLeft)));
    }

    [Fact]
    public void A_short_name_drops_the_article_or_count_the_BUC_word_and_the_worn_note()
    {
        // The caption of a slot, a context list or a favourite: what the thing is, nothing else.
        Assert.Equal("+1 Long sword", ItemsList.ShortName("a blessed +1 long sword (weapon in hand)"));
        Assert.Equal("Daggers", ItemsList.ShortName("3 uncursed daggers"));
        Assert.Equal("+0 Ring mail", ItemsList.ShortName("an uncursed +0 ring mail (being worn)"));
        Assert.Equal("Amulet of Yendor", ItemsList.ShortName("the Amulet of Yendor"));
        Assert.Equal("Scroll of fire", ItemsList.ShortName("a cursed scroll of fire"));
        Assert.Equal("Gold pieces", ItemsList.ShortName("42 gold pieces"));
    }

    [Fact]
    public void No_article_keeps_the_count_BUC_and_worn_note()
    {
        Assert.Equal("+1 long sword (weapon in hand)", ItemsList.NoArticle("a +1 long sword (weapon in hand)"));
        Assert.Equal("apple", ItemsList.NoArticle("an apple"));
        Assert.Equal("Amulet of Yendor", ItemsList.NoArticle("the Amulet of Yendor"));
        Assert.Equal("3 uncursed daggers", ItemsList.NoArticle("3 uncursed daggers"));
        Assert.Equal("another", ItemsList.NoArticle("another"));
    }

    private static string[] Letters(IReadOnlyList<ItemRow> rows) => rows.Select(r => r.Item.Letter).ToArray();

    [Theory]
    [InlineData("blessed", Buc.Blessed)]
    [InlineData("uncursed", Buc.Uncursed)]
    [InlineData("cursed", Buc.Cursed)]
    [InlineData("", Buc.Unknown)]
    public void The_Bridges_BUC_word_reads_as_a_Buc_and_back(string word, Buc buc)
    {
        Assert.Equal(buc, ItemsList.ParseBuc(word));
        Assert.Equal(word, ItemsList.BucWord(buc));
    }

    [Fact]
    public void Only_the_dollar_class_is_gold()
    {
        Assert.True(ItemsList.IsGold("$"));
        Assert.False(ItemsList.IsGold("*"));
        Assert.False(ItemsList.IsGold(""));
    }
}
