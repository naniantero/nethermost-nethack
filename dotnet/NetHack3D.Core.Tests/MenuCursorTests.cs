using NetHack3D.Core;
using Xunit;

namespace NetHack3D.Core.Tests;

public class MenuCursorTests
{
    // 0 heading, 1 a, 2 b, 3 heading, 4 c
    private static readonly MenuLine[] Lines =
    {
        Fixtures.Head("Weapons"), Fixtures.Pick("a", "a dagger"), Fixtures.Pick("b", "a spear"),
        Fixtures.Head("Armor"), Fixtures.Pick("c", "a cloak"),
    };

    [Fact]
    public void A_list_steps_over_the_pickable_lines_wrapping_and_from_nowhere_starts_at_an_end()
    {
        Assert.Equal(2, MenuCursor.ListStep(Lines, 1, 1));
        Assert.Equal(4, MenuCursor.ListStep(Lines, 2, 1)); // over the heading
        Assert.Equal(1, MenuCursor.ListStep(Lines, 4, 1)); // round again
        Assert.Equal(4, MenuCursor.ListStep(Lines, 1, -1));
        Assert.Equal(1, MenuCursor.ListStep(Lines, -1, 1));
        Assert.Equal(4, MenuCursor.ListStep(Lines, -1, -1));
        Assert.Null(MenuCursor.ListStep(Lines, 1, 0));
        var plain = new[] { Fixtures.Pick("a", "x"), Fixtures.Head("-"), Fixtures.Pick("b", "y") };
        Assert.Equal(2, MenuCursor.ListStep(plain, -1, -1)); // from nowhere ↑ is the last, not the first
    }

    [Fact]
    public void A_list_with_nothing_pickable_keeps_no_cursor()
    {
        var text = new[] { Fixtures.Head("Hello"), Fixtures.Head("World") };
        Assert.Null(MenuCursor.ListStep(text, -1, 1));
        Assert.Null(MenuCursor.ListStep(System.Array.Empty<MenuLine>(), -1, 1));
    }

    // Two groups in 3 columns: lines 1..5 (two rows, the last short) and 7..8.
    private static readonly int[][] Groups = { new[] { 1, 2, 3, 4, 5 }, new[] { 7, 8 } };

    [Fact]
    public void A_grid_cursor_from_nowhere_or_off_the_tiles_goes_to_the_first_tile()
    {
        Assert.Equal(1, MenuCursor.GridStep(Groups, -1, 0, 1, 3));
        Assert.Equal(1, MenuCursor.GridStep(Groups, 6, 1, 0, 3));
        Assert.Null(MenuCursor.GridStep(System.Array.Empty<int[]>(), -1, 0, 1, 3));
    }

    [Fact]
    public void Sideways_follows_reading_order_across_groups_and_stops_at_the_ends()
    {
        Assert.Equal(2, MenuCursor.GridStep(Groups, 1, 1, 0, 3));
        Assert.Equal(7, MenuCursor.GridStep(Groups, 5, 1, 0, 3));
        Assert.Equal(5, MenuCursor.GridStep(Groups, 7, -1, 0, 3));
        Assert.Null(MenuCursor.GridStep(Groups, 1, -1, 0, 3));
        Assert.Null(MenuCursor.GridStep(Groups, 8, 1, 0, 3));
    }

    [Fact]
    public void Down_keeps_the_column_takes_the_short_last_row_s_end_then_enters_the_next_group()
    {
        Assert.Equal(4, MenuCursor.GridStep(Groups, 1, 0, 1, 3));
        Assert.Equal(5, MenuCursor.GridStep(Groups, 3, 0, 1, 3)); // below col 3 the short row ends at 5
        Assert.Equal(7, MenuCursor.GridStep(Groups, 4, 0, 1, 3)); // next group, same column
        Assert.Equal(8, MenuCursor.GridStep(Groups, 5, 0, 1, 3)); // its column 1
        Assert.Null(MenuCursor.GridStep(Groups, 7, 0, 1, 3)); // the last group's last row
    }

    [Fact]
    public void Up_keeps_the_column_then_enters_the_previous_groups_last_row()
    {
        Assert.Equal(1, MenuCursor.GridStep(Groups, 4, 0, -1, 3));
        Assert.Equal(4, MenuCursor.GridStep(Groups, 7, 0, -1, 3)); // last row of group 0, column 0
        Assert.Equal(5, MenuCursor.GridStep(Groups, 8, 0, -1, 3));
        Assert.Null(MenuCursor.GridStep(Groups, 2, 0, -1, 3));
        var tall = new[] { new[] { 1, 2, 3, 4 }, new[] { 6, 7, 8 } };
        Assert.Equal(4, MenuCursor.GridStep(tall, 8, 0, -1, 3)); // column 2 is past the short row: its last tile
        Assert.Null(MenuCursor.GridStep(Groups, 1, 0, 0, 3));
    }

    [Fact]
    public void Tab_walks_the_pickable_lines_then_the_footer_round_again()
    {
        var onA = MenuStop.OnLine(1);
        Assert.Equal(MenuStop.OnLine(2), MenuCursor.Tab(Lines, true, 2, onA, 1));
        Assert.Equal(MenuStop.OnFooter(0), MenuCursor.Tab(Lines, true, 2, MenuStop.OnLine(4), 1));
        Assert.Equal(MenuStop.OnFooter(1), MenuCursor.Tab(Lines, true, 2, MenuStop.OnFooter(0), 1));
        Assert.Equal(onA, MenuCursor.Tab(Lines, true, 2, MenuStop.OnFooter(1), 1));
        Assert.Equal(MenuStop.OnFooter(1), MenuCursor.Tab(Lines, true, 2, onA, -1));
    }

    [Fact]
    public void Tab_from_nowhere_starts_at_an_end_and_a_menu_that_only_shows_tabs_its_footer()
    {
        Assert.Equal(MenuStop.OnLine(1), MenuCursor.Tab(Lines, true, 1, null, 1));
        Assert.Equal(MenuStop.OnFooter(0), MenuCursor.Tab(Lines, true, 1, null, -1));
        Assert.Equal(MenuStop.OnFooter(0), MenuCursor.Tab(Lines, false, 1, null, 1));
        Assert.Null(MenuCursor.Tab(Lines, false, 0, null, 1));
        Assert.Equal(MenuStop.OnFooter(0), MenuCursor.Tab(Lines, false, 1, MenuStop.OnLine(1), 1)); // a cursor on a line that is no stop
    }

    [Fact]
    public void The_hint_names_the_letters_range_or_the_pads_A_or_a_tap()
    {
        Assert.Equal("Click or press {a}–{c} to pick", MenuCursor.Hint(MenuHow.One, Lines, pad: false, keysShown: true));
        Assert.Equal("Click or press {a}–{c} to select   {.} all   {-} none", MenuCursor.Hint(MenuHow.Any, Lines, pad: false, keysShown: true));
        Assert.Equal("{Ⓐ} selects", MenuCursor.Hint(MenuHow.Any, Lines, pad: true, keysShown: true));
        Assert.Equal("Tap to pick", MenuCursor.Hint(MenuHow.One, Lines, pad: false, keysShown: false));
        Assert.Equal("{Ⓐ} selects", MenuCursor.Hint(MenuHow.Any, Lines, pad: true, keysShown: false)); // a pad on a phone: its button
        Assert.Equal("", MenuCursor.Hint(MenuHow.None, Lines, pad: false, keysShown: true));
    }

    [Fact]
    public void One_letter_is_one_keycap_and_none_says_click()
    {
        Assert.Equal("Click or press {a} to pick", MenuCursor.Hint(MenuHow.One, new[] { Fixtures.Pick("a", "x") }, false, true));
        var noLetter = new[] { Fixtures.Pick("", "x") };
        Assert.Equal("Click to pick", MenuCursor.Hint(MenuHow.One, noLetter, false, true));
        Assert.Equal("Click to select   {.} all   {-} none", MenuCursor.Hint(MenuHow.Any, noLetter, false, true));
    }
}
