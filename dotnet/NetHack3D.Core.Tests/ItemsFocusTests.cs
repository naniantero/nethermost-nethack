using NetHack3D.Core;
using Xunit;

namespace NetHack3D.Core.Tests;

public class ItemsFocusTests
{
    // A pack in 4 class tabs (All open), 5 rows, the selected item with 3 verbs; the tabs in a column left of the rows.
    private static readonly ItemsShape Desk = new(Classes: 4, Class: 0, Rows: 5, Verbs: 3, Asking: false, TabsInRow: false);
    private static readonly ItemsShape Phone = Desk with { TabsInRow = true };
    private static readonly ItemsShape Asking = Desk with { Verbs = 0, Asking = true };

    private static ItemsFocus On(ItemsColumn c, int row = 0, int verb = 0) => new(c, row, verb);

    [Fact]
    public void The_keys_start_on_the_first_row()
    {
        Assert.Equal(On(ItemsColumn.Rows), ItemsFocus.Start);
    }

    [Fact]
    public void Up_and_down_walk_the_rows_and_stop_at_the_ends()
    {
        Assert.Equal(new ItemsStep(On(ItemsColumn.Rows, 1), ItemsAction.SelectRow), ItemsFocus.Start.Move(0, 1, Desk));
        Assert.Equal(new ItemsStep(On(ItemsColumn.Rows, 4), ItemsAction.SelectRow), On(ItemsColumn.Rows, 2).Move(0, 10, Desk));
        Assert.Equal(new ItemsStep(On(ItemsColumn.Rows, 0), ItemsAction.SelectRow), On(ItemsColumn.Rows, 2).Move(0, -10, Desk));
        Assert.Equal(new ItemsStep(On(ItemsColumn.Rows, 0), ItemsAction.SelectRow), ItemsFocus.Start.Move(0, 1, Desk with { Rows = 0 }));
    }

    [Fact]
    public void Left_from_the_rows_goes_to_the_class_tabs_unless_there_is_only_one_or_a_question()
    {
        Assert.Equal(new ItemsStep(On(ItemsColumn.Classes, 2), ItemsAction.None), On(ItemsColumn.Rows, 2).Move(-1, 0, Desk));
        Assert.Equal(new ItemsStep(On(ItemsColumn.Rows, 2), ItemsAction.None), On(ItemsColumn.Rows, 2).Move(-1, 0, Desk with { Classes = 1 }));
        Assert.Equal(new ItemsStep(On(ItemsColumn.Rows, 2), ItemsAction.None), On(ItemsColumn.Rows, 2).Move(-1, 0, Asking));
    }

    [Fact]
    public void Down_and_up_on_the_tabs_open_the_next_or_previous_class_without_wrapping()
    {
        var tabs = On(ItemsColumn.Classes);
        Assert.Equal(new ItemsStep(tabs, ItemsAction.SelectClass, 1), tabs.Move(0, 1, Desk));
        Assert.Equal(new ItemsStep(tabs, ItemsAction.SelectClass, 0), tabs.Move(0, -1, Desk with { Class = 1 }));
        Assert.Equal(new ItemsStep(tabs, ItemsAction.None), tabs.Move(0, -1, Desk));
        Assert.Equal(new ItemsStep(tabs, ItemsAction.None), tabs.Move(0, 1, Desk with { Class = 3 }));
        Assert.Equal(new ItemsStep(tabs, ItemsAction.None), tabs.Move(-1, 0, Desk)); // ← on the tabs: nowhere to go
    }

    [Fact]
    public void Right_on_the_tabs_goes_back_to_the_rows()
    {
        Assert.Equal(new ItemsStep(On(ItemsColumn.Rows, 2), ItemsAction.None), On(ItemsColumn.Classes, 2).Move(1, 0, Desk));
    }

    [Fact]
    public void On_a_phone_the_tabs_are_a_row_over_the_rows_up_from_the_first_row_enters_right_steps_down_leaves()
    {
        Assert.Equal(new ItemsStep(On(ItemsColumn.Classes), ItemsAction.None), ItemsFocus.Start.Move(0, -1, Phone));
        Assert.Equal(new ItemsStep(On(ItemsColumn.Rows, 1), ItemsAction.SelectRow), On(ItemsColumn.Rows, 2).Move(0, -1, Phone));
        Assert.Equal(new ItemsStep(On(ItemsColumn.Rows, 2), ItemsAction.None), On(ItemsColumn.Rows, 2).Move(-1, 0, Phone)); // ← has nowhere to go
        Assert.Equal(new ItemsStep(On(ItemsColumn.Rows, 2), ItemsAction.None), On(ItemsColumn.Rows, 2).Move(-1, 1, Phone)); // nor ← with ↓
        Assert.Equal(new ItemsStep(On(ItemsColumn.Classes), ItemsAction.None), On(ItemsColumn.Classes).Move(0, -1, Phone)); // ↑ on the tabs: nowhere
        Assert.Equal(new ItemsStep(On(ItemsColumn.Rows), ItemsAction.SelectRow), ItemsFocus.Start.Move(0, -1, Phone with { Asking = true })); // a question: no tabs
        Assert.Equal(new ItemsStep(On(ItemsColumn.Classes), ItemsAction.SelectClass, 1), On(ItemsColumn.Classes).Move(1, 0, Phone));
        Assert.Equal(new ItemsStep(On(ItemsColumn.Rows), ItemsAction.None), On(ItemsColumn.Classes).Move(0, 1, Phone));
    }

    [Fact]
    public void Right_from_the_rows_goes_to_the_verbs_left_comes_back_up_and_down_walk_them()
    {
        Assert.Equal(new ItemsStep(On(ItemsColumn.Verbs, 2, 0), ItemsAction.None), On(ItemsColumn.Rows, 2).Move(1, 0, Desk));
        Assert.Equal(new ItemsStep(On(ItemsColumn.Rows, 2, 0), ItemsAction.None), On(ItemsColumn.Rows, 2).Move(1, 0, Desk with { Verbs = 0 }));
        Assert.Equal(new ItemsStep(On(ItemsColumn.Rows, 2, 0), ItemsAction.None), On(ItemsColumn.Rows, 2).Move(1, 0, Desk with { Asking = true }));
        Assert.Equal(new ItemsStep(On(ItemsColumn.Rows, 2, 1), ItemsAction.None), On(ItemsColumn.Verbs, 2, 1).Move(-1, 0, Desk));
        Assert.Equal(new ItemsStep(On(ItemsColumn.Verbs, 2, 2), ItemsAction.MoveVerb), On(ItemsColumn.Verbs, 2, 1).Move(0, 5, Desk));
        Assert.Equal(new ItemsStep(On(ItemsColumn.Verbs, 2, 0), ItemsAction.MoveVerb), On(ItemsColumn.Verbs, 2, 1).Move(0, -5, Desk));
        Assert.Equal(new ItemsStep(On(ItemsColumn.Verbs, 2, 2), ItemsAction.MoveVerb), On(ItemsColumn.Verbs, 2, 2).Move(0, 1, Desk)); // at the end: shown again
        Assert.Equal(new ItemsStep(On(ItemsColumn.Verbs, 2, 1), ItemsAction.None), On(ItemsColumn.Verbs, 2, 1).Move(1, 0, Desk)); // → on the verbs: nowhere
        // On a phone ↑ on the verbs of the first row walks the verbs, not into the tabs over the rows.
        Assert.Equal(new ItemsStep(On(ItemsColumn.Verbs, 0, 0), ItemsAction.MoveVerb), On(ItemsColumn.Verbs, 0, 1).Move(0, -1, Phone));
        Assert.Equal(new ItemsStep(On(ItemsColumn.Rows, 2, 1), ItemsAction.None), On(ItemsColumn.Verbs, 2, 1).Move(-1, 0, Phone)); // ← back to the rows on a phone too
    }

    [Fact]
    public void A_diagonal_on_the_rows_goes_right_before_down_and_no_direction_does_nothing()
    {
        Assert.Equal(new ItemsStep(On(ItemsColumn.Verbs, 2, 0), ItemsAction.None), On(ItemsColumn.Rows, 2).Move(1, 1, Desk));
        Assert.Equal(new ItemsStep(On(ItemsColumn.Rows, 2), ItemsAction.None), On(ItemsColumn.Rows, 2).Move(0, 0, Desk));
    }

    [Fact]
    public void Enter_on_a_row_goes_to_its_verbs_on_a_verb_picks_it_on_the_tabs_goes_back_to_the_rows()
    {
        Assert.Equal(new ItemsStep(On(ItemsColumn.Verbs, 2, 0), ItemsAction.None), On(ItemsColumn.Rows, 2).Accept(Desk));
        Assert.Equal(new ItemsStep(On(ItemsColumn.Rows, 2), ItemsAction.None), On(ItemsColumn.Rows, 2).Accept(Desk with { Verbs = 0 }));
        Assert.Equal(new ItemsStep(On(ItemsColumn.Verbs, 2, 1), ItemsAction.PickVerb), On(ItemsColumn.Verbs, 2, 1).Accept(Desk));
        Assert.Equal(new ItemsStep(On(ItemsColumn.Rows, 2), ItemsAction.None), On(ItemsColumn.Classes, 2).Accept(Desk));
    }

    [Fact]
    public void Enter_on_a_question_answers_with_the_row()
    {
        Assert.Equal(new ItemsStep(On(ItemsColumn.Rows, 3), ItemsAction.Answer), On(ItemsColumn.Rows, 3).Accept(Asking));
    }

    [Fact]
    public void Esc_leaves_the_tabs_or_the_verbs_first_then_cancels_the_question_or_closes()
    {
        Assert.Equal(new ItemsStep(On(ItemsColumn.Rows, 2), ItemsAction.None), On(ItemsColumn.Classes, 2).Back(Desk));
        Assert.Equal(new ItemsStep(On(ItemsColumn.Rows, 2, 1), ItemsAction.None), On(ItemsColumn.Verbs, 2, 1).Back(Desk));
        Assert.Equal(new ItemsStep(On(ItemsColumn.Rows, 2), ItemsAction.Cancel), On(ItemsColumn.Rows, 2).Back(Asking));
        Assert.Equal(new ItemsStep(On(ItemsColumn.Rows, 2), ItemsAction.Close), On(ItemsColumn.Rows, 2).Back(Desk));
    }

    [Fact]
    public void Off_the_verbs_puts_the_keys_back_on_the_rows_and_leaves_the_other_columns()
    {
        Assert.Equal(On(ItemsColumn.Rows, 2, 1), On(ItemsColumn.Verbs, 2, 1).OffVerbs());
        Assert.Equal(On(ItemsColumn.Classes, 2), On(ItemsColumn.Classes, 2).OffVerbs());
        Assert.Equal(On(ItemsColumn.Rows, 2), On(ItemsColumn.Rows, 2).OffVerbs());
    }

    [Fact]
    public void The_keys_leave_verbs_that_are_gone_and_the_row_stays_within_the_rows()
    {
        Assert.Equal(On(ItemsColumn.Rows, 2, 3), On(ItemsColumn.Verbs, 2, 3).FitVerbs(3));
        Assert.Equal(On(ItemsColumn.Verbs, 2, 2), On(ItemsColumn.Verbs, 2, 2).FitVerbs(3));
        Assert.Equal(On(ItemsColumn.Rows, 2, 3), On(ItemsColumn.Rows, 2, 3).FitVerbs(0));
        Assert.Equal(4, On(ItemsColumn.Rows, 7).RowIn(5));
        Assert.Equal(0, On(ItemsColumn.Rows, 7).RowIn(0));
        Assert.Equal(2, On(ItemsColumn.Rows, 2).RowIn(5));
    }
}
