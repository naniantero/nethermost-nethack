namespace NetHack3D.Core;

/// <summary>The Items view's three columns the keys and pad move over: class tabs ← rows → verbs.</summary>
public enum ItemsColumn
{
    Classes, // the class tabs (All, Weapons, …)
    Rows, // the pack's rows
    Verbs, // the selected item's verbs
}

/// <summary>What a key does besides moving the focus: the view carries it out.</summary>
public enum ItemsAction
{
    /// <summary>Nothing beyond the focus change.</summary>
    None,
    /// <summary>Open the class tab at ItemsStep.Class (the rows start again at the first).</summary>
    SelectClass,
    /// <summary>Select the row the focus is on.</summary>
    SelectRow,
    /// <summary>↑↓ on the verbs: show the verb cursor again (and the pane scrolled to it), even at an end.</summary>
    MoveVerb,
    /// <summary>Run the verb the focus is on.</summary>
    PickVerb,
    /// <summary>Answer the Core's question with the row the focus is on.</summary>
    Answer,
    /// <summary>Cancel the Core's question.</summary>
    Cancel,
    /// <summary>Close the view.</summary>
    Close,
}

/// <summary>
/// What the focus moves over: how many class tabs and which is open, how many rows, how many verbs the selected
/// item has, whether the Core asks (prompt mode: no tabs, no verbs), and whether the tabs are a row over the rows
/// (a phone) rather than a column left of them.
/// </summary>
public readonly record struct ItemsShape(int Classes, int Class, int Rows, int Verbs, bool Asking, bool TabsInRow);

/// <summary>A key's result: the focus after it, and what the view does.</summary>
public readonly record struct ItemsStep(ItemsFocus Focus, ItemsAction Action, int Class = -1);

/// <summary>
/// Where the Items view's keys and pad are: a column, the selected row, and the verb (meaningful on the verbs).
/// The D-pad, stick or arrows, Enter/A and Esc/B as pure steps; the view renders the focus.
/// </summary>
public readonly record struct ItemsFocus(ItemsColumn Column, int Row, int Verb)
{
    /// <summary>On the first row.</summary>
    public static readonly ItemsFocus Start = new(ItemsColumn.Rows, 0, 0);

    /// <summary>Off the verbs (a letter picked a row, another class opened): back on the rows; the tabs stay.</summary>
    public ItemsFocus OffVerbs() => Column == ItemsColumn.Verbs ? this with { Column = ItemsColumn.Rows } : this;

    /// <summary>The selected item now has `verbs` verbs: the keys leave the verbs if theirs is gone.</summary>
    public ItemsFocus FitVerbs(int verbs) => Verb >= verbs ? OffVerbs() : this;

    /// <summary>The row the focus is on, kept within `rows` rows (the first when there are none).</summary>
    public int RowIn(int rows) => Within(Row, rows);

    private static int Within(int row, int rows) => Math.Clamp(row, 0, Math.Max(0, rows - 1));

    /// <summary>
    /// A direction. The tabs in a column (←: in, ↑↓: class, →: out) or, on a phone, in a row over the rows (↑ from
    /// the first row: in, ←→: class, ↓: out; developer's choice 2026-12-11). ↑↓ on a class tab open the class
    /// above or below at once (no wrap).
    /// </summary>
    public ItemsStep Move(int dx, int dy, ItemsShape s)
    {
        bool row = s.TabsInRow;
        if (Column == ItemsColumn.Classes)
        {
            if (row ? dy > 0 : dx > 0)
                return new(this with { Column = ItemsColumn.Rows }, ItemsAction.None);
            int along = row ? dx : dy;
            int to = Math.Clamp(s.Class + Math.Sign(along), 0, Math.Max(0, s.Classes - 1));
            return along != 0 && to != s.Class ? new(this, ItemsAction.SelectClass, to) : new(this, ItemsAction.None);
        }
        bool onVerbs = Column == ItemsColumn.Verbs;
        bool intoTabs = row ? dy < 0 && Row == 0 : dx < 0;
        if (intoTabs && !onVerbs && !s.Asking && s.Classes > 1)
            return new(this with { Column = ItemsColumn.Classes }, ItemsAction.None);
        if (row && dx < 0 && !onVerbs)
            return new(this, ItemsAction.None); // the tabs are over the rows: ← has nowhere to go
        if (dx > 0 && !onVerbs && !s.Asking && s.Verbs > 0)
            return new(this with { Column = ItemsColumn.Verbs, Verb = 0 }, ItemsAction.None);
        if (dx < 0 && onVerbs)
            return new(this with { Column = ItemsColumn.Rows }, ItemsAction.None);
        if (dy != 0 && onVerbs)
            return new(this with { Verb = Math.Clamp(Verb + dy, 0, Math.Max(0, s.Verbs - 1)) }, ItemsAction.MoveVerb);
        if (dy != 0)
            return new(this with { Row = Within(Row + dy, s.Rows) }, ItemsAction.SelectRow);
        return new(this, ItemsAction.None);
    }

    /// <summary>Enter / A: on a row, into its verbs (a question: answers); on a verb, runs it; on the tabs, back to the rows.</summary>
    public ItemsStep Accept(ItemsShape s)
    {
        if (Column == ItemsColumn.Classes)
            return new(this with { Column = ItemsColumn.Rows }, ItemsAction.None);
        if (s.Asking)
            return new(this, ItemsAction.Answer);
        if (Column == ItemsColumn.Verbs)
            return new(this, ItemsAction.PickVerb);
        if (s.Verbs > 0)
            return new(this with { Column = ItemsColumn.Verbs, Verb = 0 }, ItemsAction.None);
        return new(this, ItemsAction.None);
    }

    /// <summary>Esc / B: out of the tabs or the verbs first; then cancels the question, or closes the view.</summary>
    public ItemsStep Back(ItemsShape s)
    {
        if (Column != ItemsColumn.Rows)
            return new(this with { Column = ItemsColumn.Rows }, ItemsAction.None);
        return new(this, s.Asking ? ItemsAction.Cancel : ItemsAction.Close);
    }
}
