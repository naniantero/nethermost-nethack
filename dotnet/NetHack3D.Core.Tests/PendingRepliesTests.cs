using NetHack3D.Core;
using Xunit;

namespace NetHack3D.Core.Tests;

public class PendingRepliesTests
{
    private const int HereRows = 4;
    private static readonly TilePos Hero = new(10, 5);

    private static Snapshot Snap(string prompt = "", MenuData? menu = null, TilePos? hero = null,
        TextInputRequest? text = null, TilePos? getpos = null, IReadOnlyList<InventoryItem>? here = null) => new()
    {
        Prompt = prompt, Menu = menu, Hero = hero ?? Hero, TextInput = text, Getpos = getpos,
        Here = here ?? Array.Empty<InventoryItem>(),
    };

    private static MenuData Menu(params MenuLine[] lines) => new(MenuHow.One, "", lines);

    private static readonly MenuData Attributes = new(MenuHow.None, "", new[] { Fixtures.Head("Background and attributes:"), Fixtures.Head("You are a fighter.") });

    private static CommandEntry Unlock => new("Unlock", Keys: new[] { 4 },
        Answers: new[] { new Answer("direction", 'h'), new Answer("Unlock it?", 'y') });

    private static int[]? Keys(Reply? r) => r is { Kind: ReplyKind.Keys } ? r.Values : null;
    private static int[]? Picks(Reply? r) => r is { Kind: ReplyKind.Menu } ? r.Values : null;

    [Fact]
    public void A_ring_entrys_answers_reply_to_its_questions_in_turn()
    {
        var p = new PendingReplies();
        p.Expect(Unlock);
        Assert.Equal(new[] { (int)'h' }, Keys(p.Next(Snap("In what direction?"), HereRows)));
        Assert.Equal(new[] { (int)'y' }, Keys(p.Next(Snap("Unlock it?"), HereRows)));
        Assert.Null(p.Next(Snap("Unlock it?"), HereRows));
    }

    [Fact]
    public void Another_question_ends_the_answers_and_the_player_answers()
    {
        var p = new PendingReplies();
        p.Expect(Unlock);
        Assert.Null(p.Next(Snap("Lock it?"), HereRows));
        Assert.Null(p.Next(Snap("In what direction?"), HereRows));
    }

    [Fact]
    public void No_question_a_text_line_or_getpos_ends_the_answers_a_Menu_lets_them_wait()
    {
        foreach (var ending in new[] { Snap(), Snap("direction", text: new TextInputRequest(TextInputRequest.GetLine, "x", Array.Empty<ExtCommand>())), Snap("direction", getpos: Hero) })
        {
            var p = new PendingReplies();
            p.Expect(Unlock);
            Assert.Null(p.Next(ending, HereRows));
            Assert.Null(p.Next(Snap("In what direction?"), HereRows));
        }
        var waits = new PendingReplies();
        waits.Expect(Unlock);
        Assert.Null(waits.Next(Snap("In what direction?", Menu(Fixtures.Pick("a", "x"))), HereRows));
        Assert.Equal(new[] { (int)'h' }, Keys(waits.Next(Snap("In what direction?"), HereRows)));
    }

    [Fact]
    public void An_item_verbs_letter_picks_its_line_once()
    {
        var p = new PendingReplies();
        p.Expect(new CommandEntry("Wield", Keys: new[] { (int)'w' }, Pick: "c"));
        var menu = Menu(Fixtures.Head("Weapons"), Fixtures.Obj("a", "a dagger"), Fixtures.Obj("c", "a club"));
        Assert.Equal(new[] { 2 }, Picks(p.Next(Snap(menu: menu), HereRows)));
        Assert.Null(p.Next(Snap(menu: menu), HereRows));
    }

    [Fact]
    public void A_left_out_item_goes_through_list_everything_then_is_picked_from_the_full_list()
    {
        var p = new PendingReplies();
        p.Expect(new CommandEntry("Throw", Keys: new[] { (int)'t' }, Pick: "c"));
        var some = Menu(Fixtures.Obj("a", "a dagger"), Fixtures.Pick("*", "(list everything)"));
        var all = Menu(Fixtures.Obj("a", "a dagger"), Fixtures.Obj("c", "a potion"), Fixtures.Pick("?", "(list everything)"));
        Assert.Equal(new[] { 1 }, Picks(p.Next(Snap(menu: some), HereRows)));
        Assert.Equal(new[] { 1 }, Picks(p.Next(Snap(menu: all), HereRows)));
        Assert.Null(p.Next(Snap(menu: all), HereRows));

        var again = new PendingReplies(); // the Items view's own answer through "*"
        again.PickAgain("c");
        Assert.Equal(new[] { 1 }, Picks(again.Next(Snap(menu: all), HereRows)));
    }

    [Fact]
    public void The_pick_is_spent_on_the_next_Snapshot_even_without_its_line_and_an_entry_without_one_clears_it()
    {
        var p = new PendingReplies();
        var with = Menu(Fixtures.Obj("c", "a club"));
        p.Expect(new CommandEntry("Wield", Pick: "c"));
        Assert.Null(p.Next(Snap(), HereRows));
        Assert.Null(p.Next(Snap(menu: with), HereRows));

        p.Expect(new CommandEntry("Wield", Pick: "c"));
        p.Expect(new CommandEntry("Search", Keys: new[] { (int)'s' }));
        Assert.Null(p.Next(Snap(menu: with), HereRows));
    }

    [Fact]
    public void An_entry_without_answers_clears_the_last_ones()
    {
        var p = new PendingReplies();
        p.Expect(Unlock);
        p.Expect(new CommandEntry("Search", Keys: new[] { (int)'s' }));
        Assert.Null(p.Next(Snap("In what direction?"), HereRows));
    }

    [Fact]
    public void Answers_go_before_an_item_pick_which_waits_for_the_next_Snapshot()
    {
        var p = new PendingReplies();
        p.Expect(new CommandEntry("Apply", Pick: "c", Answers: new[] { new Answer("direction", 'h') }));
        Assert.Equal(new[] { (int)'h' }, Keys(p.Next(Snap("In what direction?"), HereRows)));
        Assert.Equal(new[] { 0 }, Picks(p.Next(Snap(menu: Menu(Fixtures.Obj("c", "x"))), HereRows)));
    }

    [Fact]
    public void Each_owed_reply_waits_while_an_earlier_one_answers()
    {
        var to = new TilePos(20, 7);
        var p = new PendingReplies();
        p.Travel(to, new[] { (int)',' });
        p.Expect(new CommandEntry("Wield", Pick: "c"));
        Assert.Equal(new[] { 0 }, Picks(p.Next(Snap(menu: Menu(Fixtures.Obj("c", "a club")), hero: to), HereRows)));
        Assert.Equal(new[] { (int)',' }, Keys(p.Next(Snap(hero: to), HereRows)));

        p.Sent(Snap(), KeyCodes.CtrlX);
        p.Travel(to, new[] { (int)',' });
        Assert.Equal(new[] { (int)',' }, Keys(p.Next(Snap(hero: to), HereRows)));
        Assert.Equal(ReplyKind.Sheet, p.Next(Snap(menu: Attributes), HereRows)?.Kind);
    }

    [Fact]
    public void After_travel_the_keys_go_when_the_Hero_arrives_with_no_question_else_they_are_dropped()
    {
        var to = new TilePos(20, 7);
        var p = new PendingReplies();
        p.Travel(to, new[] { (int)',' });
        Assert.Equal(new[] { (int)',' }, Keys(p.Next(Snap(hero: to), HereRows)));
        Assert.Null(p.Next(Snap(hero: to), HereRows));

        foreach (var stopped in new[] { Snap(hero: Hero), Snap("Really attack?", hero: to), Snap(menu: Menu(Fixtures.Pick("a", "x")), hero: to) })
        {
            p.Travel(to, new[] { (int)',' });
            Assert.Null(p.Next(stopped, HereRows));
            Assert.Null(p.Next(Snap(hero: to), HereRows));
        }

        // As Main always did: a travel without keys leaves the last travel's keys waiting.
        p.Travel(to, new[] { (int)',' });
        p.Travel(new TilePos(3, 3), null);
        Assert.Equal(new[] { (int)',' }, Keys(p.Next(Snap(hero: to), HereRows)));
    }

    [Fact]
    public void Our_Ctrl_X_opens_its_attributes_window_as_the_Character_sheet_once()
    {
        var p = new PendingReplies();
        p.Sent(Snap(), KeyCodes.CtrlX);
        Assert.Equal(ReplyKind.Sheet, p.Next(Snap(menu: Attributes), HereRows)?.Kind);
        Assert.Null(p.Next(Snap(menu: Attributes), HereRows));
        p.Sent(Snap(), 'i');
        Assert.Null(p.Next(Snap(menu: Attributes), HereRows));
        p.Sent(Snap(), KeyCodes.CtrlX);
        Assert.Null(p.Next(Snap(menu: Menu(Fixtures.Pick("a", "x"))), HereRows)); // another window
        Assert.Null(p.Next(Snap(menu: Attributes), HereRows));
        p.Sent(Snap(), KeyCodes.CtrlX);
        Assert.Null(p.Next(Snap(), HereRows)); // spent on a Snapshot without it
        Assert.Null(p.Next(Snap(menu: Attributes), HereRows));
    }

    [Fact]
    public void The_things_here_window_is_answered_when_the_Here_panel_lists_them_all()
    {
        var here = Menu(Fixtures.Head("Things that are here:"), Fixtures.Head("a dagger"));
        var one = new[] { Fixtures.Item("a", name: "a dagger") };
        var p = new PendingReplies();
        Assert.Equal(Array.Empty<int>(), Picks(p.Next(Snap(menu: here, here: one), HereRows)));
        var five = Enumerable.Range(0, 5).Select(i => Fixtures.Item("a")).ToArray();
        Assert.Null(p.Next(Snap(menu: here, here: five), HereRows));
    }

    [Fact]
    public void A_move_key_aims_at_the_Tile_it_steps_to_when_no_window_waits()
    {
        var p = new PendingReplies();
        p.Sent(Snap(), 'h');
        Assert.Equal(new TilePos(9, 5), p.Aimed);
        p.Sent(Snap("In what direction?"), 'l');
        Assert.Equal(new TilePos(11, 5), p.Aimed);
        p.Sent(Snap("Really attack?"), 'k'); // another question: the aim stays
        Assert.Equal(new TilePos(11, 5), p.Aimed);
        p.Sent(Snap(menu: Menu(Fixtures.Pick("a", "x"))), 'k');
        Assert.Equal(new TilePos(11, 5), p.Aimed);
        p.Sent(Snap(), 's');
        Assert.Null(p.Aimed);
        p.Clicked(Snap(), new TilePos(3, 3));
        Assert.Equal(new TilePos(3, 3), p.Aimed);
        p.Sent(null, 'h'); // no Snapshot yet: the aim stays
        Assert.Equal(new TilePos(3, 3), p.Aimed);
        p.Travel(new TilePos(4, 4), null);
        Assert.Equal(new TilePos(4, 4), p.Aimed);
    }

    [Fact]
    public void A_click_beside_the_Hero_answers_the_direction_its_Core_command_asks()
    {
        // cmd.c domouseaction: a click on a closed door beside the Hero queues doopen, which asks a direction.
        var p = new PendingReplies();
        p.Clicked(Snap(), Hero + new TilePos(1, 0));
        Assert.Equal(new[] { (int)'l' }, Keys(p.Next(Snap("In what direction?"), HereRows)));
        Assert.Null(p.Next(Snap("In what direction?"), HereRows));

        p.Clicked(Snap(), Hero + new TilePos(-1, 1));
        Assert.Null(p.Next(Snap(), HereRows)); // a plain step: nothing asked, the answer goes
        Assert.Null(p.Next(Snap("In what direction?"), HereRows));

        p.Clicked(Snap(), Hero + new TilePos(3, 0)); // a travel: no direction owed
        Assert.Null(p.Next(Snap("In what direction?"), HereRows));

        p.Clicked(Snap(getpos: Hero), Hero + new TilePos(0, 1)); // getpos picks the Tile: no direction owed
        Assert.Null(p.Next(Snap("In what direction?"), HereRows));
    }

    [Fact]
    public void Travel_asked_after_the_travel_key_only()
    {
        var p = new PendingReplies();
        Assert.False(p.TravelAsked);
        p.Sent(Snap(), '_');
        Assert.True(p.TravelAsked);
        p.Sent(Snap(), '.');
        Assert.False(p.TravelAsked);
    }

    [Fact]
    public void Clear_forgets_everything_pending()
    {
        var p = new PendingReplies();
        p.Expect(Unlock);
        p.Travel(new TilePos(20, 7), new[] { (int)',' });
        p.Sent(Snap(), KeyCodes.CtrlX);
        p.Clear();
        Assert.Null(p.Next(Snap(hero: new TilePos(20, 7)), HereRows));
        Assert.Null(p.Next(Snap("In what direction?"), HereRows));
        Assert.Null(p.Next(Snap(menu: Attributes), HereRows));
        Assert.Null(p.Aimed);
        p.Sent(Snap(), '_');
        p.Clear();
        Assert.False(p.TravelAsked);
    }
}
