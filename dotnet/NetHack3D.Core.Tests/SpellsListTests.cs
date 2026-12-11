using NetHack3D.Core;
using Xunit;

namespace NetHack3D.Core.Tests;

public class SpellsListTests
{
    private static readonly SpellEntry[] Book =
    {
        new("a", "force bolt", 1, "attack", 5, 0, "100%"),
        new("b", "sleep", 3, "enchantment", 15, 42, "76%-100%"),
        new("c", "haste self", 3, "escape", 15, 50, "60%"),
    };

    [Fact]
    public void Without_a_question_every_spell_is_a_row()
    {
        Assert.Equal(Book, SpellsList.Rows(Book, null));
    }

    [Fact]
    public void In_prompt_mode_only_the_spells_the_Cores_Menu_offers_are_rows()
    {
        var menu = new MenuData(MenuHow.One, "Choose which spell to cast", new[]
        {
            Fixtures.Pick("a", "force bolt             1   attack         0%      100%"),
            Fixtures.Pick("c", "haste self             3   escape        50%       60%"),
        });
        var ask = SpellQuestion.From(menu, Book);
        Assert.Equal(new[] { "a", "c" }, SpellsList.Rows(Book, ask).Select(s => s.Letter));
    }

    [Theory]
    [InlineData(0, FailRisk.Sure)]
    [InlineData(10, FailRisk.Sure)]
    [InlineData(11, FailRisk.Chancy)]
    [InlineData(49, FailRisk.Chancy)]
    [InlineData(50, FailRisk.Likely)]
    [InlineData(100, FailRisk.Likely)]
    public void A_fail_percent_up_to_10_is_sure_under_50_chancy_and_from_50_likely(int fail, FailRisk risk)
    {
        Assert.Equal(risk, SpellsList.RiskOf(fail));
    }

    [Fact]
    public void A_spell_is_affordable_when_its_Pw_is_at_most_the_Heros()
    {
        Assert.True(Book[1].Affordable(15));
        Assert.True(Book[1].Affordable(16));
        Assert.False(Book[1].Affordable(14));
    }
}
