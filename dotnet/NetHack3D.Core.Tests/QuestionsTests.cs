using NetHack3D.Core;
using Xunit;

namespace NetHack3D.Core.Tests;

public class QuestionsTests
{
    private const int HereRows = 4;

    private static readonly InventoryItem[] Pack =
    {
        Fixtures.Item("a", name: "a +1 spear (weapon in right hand)"),
        Fixtures.Item("b", name: "a +0 dagger (alternate weapon; not wielded)"),
    };

    private static readonly SpellEntry[] Book = { new("a", "force bolt", 1, "attack", 5, 0, "100%") };

    private static readonly MenuData Wield = new(MenuHow.One, "What do you want to wield?", new[]
    {
        Fixtures.Head("Weapons"),
        Fixtures.Obj("a", "a +1 spear (weapon in right hand)"),
        Fixtures.Obj("b", "a +0 dagger (alternate weapon; not wielded)"),
        Fixtures.Pick("-", "your bare hands"),
    });

    private static readonly MenuData Cast = new(MenuHow.One, "Choose which spell to cast", new[]
    {
        Fixtures.Head("    Name                 Level Category     Fail Retention"),
        Fixtures.Pick("a", "force bolt             1   attack         0%      100%"),
    });

    private static readonly MenuData Options = new(MenuHow.One, "Set what options?", new[]
    {
        Fixtures.Pick("a", "autopickup"),
        Fixtures.Pick("b", "color"),
        Fixtures.Pick("c", "time"),
    });

    private static QuestionRoute Route(Snapshot s, PendingReplies? replies = null) =>
        Questions.Route(s, replies ?? new PendingReplies(), HereRows, Pack, Book);

    [Fact]
    public void A_reply_we_owe_goes_first_even_to_an_item_question()
    {
        var replies = new PendingReplies();
        replies.Expect(new CommandEntry("Wield", Pick: "b"));
        var r = Route(new Snapshot { Menu = Wield }, replies);
        Assert.Equal(QuestionKind.Reply, r.Kind);
        Assert.Equal(new[] { 2 }, r.Reply!.Values);
    }

    [Fact]
    public void A_Menu_of_the_pack_is_asked_in_the_Items_view()
    {
        var r = Route(new Snapshot { Menu = Wield });
        Assert.Equal(QuestionKind.Item, r.Kind);
        Assert.Equal("What do you want to wield?", r.Item!.Title);
    }

    [Fact]
    public void The_Cores_cast_Menu_is_asked_in_the_Spells_view()
    {
        var r = Route(new Snapshot { Menu = Cast });
        Assert.Equal(QuestionKind.Spell, r.Kind);
        Assert.Equal("Choose which spell to cast", r.Spell!.Title);
    }

    [Fact]
    public void Any_other_Menu_or_none_is_the_Menu_with_the_prompts_answers()
    {
        var menu = Route(new Snapshot { Menu = Options });
        Assert.Equal(QuestionKind.Menu, menu.Kind);
        Assert.Null(menu.Prompt);

        var yn = Route(new Snapshot { Prompt = "Really pray?", Choices = "yn" });
        Assert.Equal(QuestionKind.Menu, yn.Kind);
        Assert.NotNull(yn.Prompt);

        Assert.Equal(new QuestionRoute(QuestionKind.Menu), Route(new Snapshot()));
    }
}
