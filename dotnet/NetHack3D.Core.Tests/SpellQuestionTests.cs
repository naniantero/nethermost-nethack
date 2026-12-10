using NetHack3D.Core;
using Xunit;

namespace NetHack3D.Core.Tests;

public class SpellQuestionTests
{
    private static readonly SpellEntry[] Book =
    {
        new("a", "force bolt", 1, "attack", 5, 0, "100%"),
        new("b", "sleep", 3, "enchantment", 15, 42, "76%-100%"),
    };

    private static MenuLine Head(string text) => new("", text, false, false, "", 0, false);
    private static MenuLine Line(string letter, string text) => new(letter, text, true, false, "", 0, false);

    private static MenuData CastMenu() => new(1, "Choose which spell to cast", new[]
    {
        Head("    Name                 Level Category     Fail Retention"),
        Line("a", "force bolt             1   attack         0%      100%"),
        Line("b", "sleep                  3   enchantment   42%  76%-100%"),
    });

    [Fact]
    public void The_Cores_cast_Menu_becomes_a_question_whose_letters_answer_with_their_line()
    {
        var q = SpellQuestion.From(CastMenu(), Book);
        Assert.NotNull(q);
        Assert.Equal("Choose which spell to cast", q!.Title);
        Assert.Equal(1, q.IndexOf("a"));
        Assert.Equal(2, q.IndexOf("b"));
        Assert.Null(q.IndexOf("c"));
    }

    [Fact]
    public void The_spell_view_Menu_with_its_sort_line_stays_a_dialog()
    {
        var menu = new MenuData(1, "Currently known spells", new[]
        {
            Head("    Name                 Level Category     Fail Retention"),
            Line("a", "force bolt             1   attack         0%      100%"),
            Line("b", "sleep                  3   enchantment   42%  76%-100%"),
            Line("+", "[sort spells]"),
        });
        Assert.Null(SpellQuestion.From(menu, Book));
    }

    [Fact]
    public void A_pick_none_Menu_or_one_whose_lines_are_not_the_spells_stays_a_dialog()
    {
        Assert.Null(SpellQuestion.From(CastMenu() with { How = 0 }, Book));
        var other = new MenuData(1, "Choose which spell to cast", new[] { Line("a", "a crossbow bolt") });
        Assert.Null(SpellQuestion.From(other, Book));
        Assert.Null(SpellQuestion.From(CastMenu(), System.Array.Empty<SpellEntry>()));
    }

    [Fact]
    public void Cast_sends_Z_and_picks_the_spell_in_the_Cores_Menu()
    {
        var cast = SpellsList.Cast(Book[1]);
        Assert.Equal("Cast", cast.Label);
        Assert.Equal(new[] { (int)'Z' }, cast.Keys);
        Assert.Equal("b", cast.Pick);
    }

    [Fact]
    public void A_spell_name_starts_with_a_capital()
    {
        Assert.Equal("Force bolt", SpellsList.RowName(Book[0]));
    }
}
