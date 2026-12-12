using NetHack3D.Core;
using Xunit;

namespace NetHack3D.Core.Tests;

public class RecentAnswersTests
{
    [Fact]
    public void Answers_are_kept_per_question_newest_first_without_repeats()
    {
        var r = new RecentAnswers();
        r.Remember("What do you want to write in the dust here?", "Elbereth");
        r.Remember("For what do you wish?", "wand of digging");
        r.Remember("What do you want to write in the dust here?", "x");
        r.Remember("What do you want to write in the dust here?", "Elbereth");
        Assert.Equal(new[] { "Elbereth", "x" }, r.For("What do you want to write in the dust here?"));
        Assert.Equal(new[] { "wand of digging" }, r.For("For what do you wish?"));
        Assert.Empty(r.For("What do you want to name this level?"));
    }

    [Fact]
    public void Only_the_last_few_and_no_blank_ones()
    {
        var r = new RecentAnswers();
        for (int i = 0; i < RecentAnswers.Kept + 2; i++)
            r.Remember("q", $"a{i}");
        r.Remember("q", "  ");
        Assert.Equal(RecentAnswers.Kept, r.For("q").Count);
        Assert.Equal($"a{RecentAnswers.Kept + 1}", r.For("q")[0]);
    }

    [Fact]
    public void A_new_game_forgets_them()
    {
        var r = new RecentAnswers();
        r.Remember("q", "a");
        r.Clear();
        Assert.Empty(r.For("q"));
    }
}
