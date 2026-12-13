using System.Collections.Generic;
using System.Linq;
using Godot;
using NetHack3D.Core;

namespace NetHack3D;

/// <summary>
/// The Items view (Hub ←), SkyUI's layout: item classes as a column of tabs on the left, the items as
/// rows in the middle (letter keycap, class icon, name, BUC, star), the selected row's info and its
/// verbs (the Context list's ItemVerbs) on the right. A verb sends the Core's key and answers its
/// question with the item's letter; Main closes the view first. Typing a letter selects its row.
///
/// Prompt mode (Ask): the Core asks for one pack item. The title is its question, the offered items
/// are lit and listed first, the rest dimmed but pickable; extra answers (bare hands…) are rows at
/// the top. A pick or a typed letter answers at once; Esc / B cancels. No verbs pane.
///
/// Star (pad Y, `*`, the info pane's Star button) adds the selected item to Favourites or takes it out.
/// </summary>
public partial class ItemsView : CanvasLayer
{
    private const float ClassWidth = 168;
    private const float BucWidth = 64;  // the BUC column, wide enough for UNCURSED at TextSmall
    private const float SlotWidth = 72; // the slot word's column (WIELDED, WORN, ALTERNATE) before it, on worn rows only

    /// <summary>A verb picked (normal mode): Main closes the view and sends it.</summary>
    public event System.Action<CommandEntry>? VerbChosen;

    /// <summary>An answer picked (prompt mode): the letter and how to answer the Core's Menu with it.</summary>
    public event System.Action<string, ItemMenuPick>? Answered;

    /// <summary>Esc / B / Cancel in prompt mode.</summary>
    public event System.Action? AskCancelled;

    /// <summary>The Favourites stars; Main sets it per game.</summary>
    public Favourites? Stars { get; set; }

    /// <summary>One line of the middle list: an extra answer (prompt mode) or a pack item.</summary>
    private sealed record Line(string Letter, InventoryItem? Item, ItemQuestionExtra? Extra, bool Lit);

    private readonly Control _root;
    private readonly PanelContainer _panel;
    private readonly Label _title;
    private readonly VBoxContainer _col;
    private readonly HBoxContainer _body;
    private readonly ScrollContainer _classScroll;
    private readonly ScrollEdges _classEdges; // on a phone, shows the row of tabs has more past an end
    private readonly BoxContainer _classes;
    private readonly ScrollContainer _infoScroll;
    private readonly ColorRect _classDivider;
    private readonly ScrollContainer _scroll;
    private readonly VBoxContainer _list;
    private readonly VBoxContainer _infoPane;
    private readonly ColorRect _infoDivider;
    private readonly Label _infoName;
    private readonly Label _infoBuc;
    private readonly Label _infoWorn;
    private readonly VBoxContainer _verbBox;
    private readonly Button _star;
    private readonly Label _empty;
    private readonly RichTextLabel _hint;
    private readonly Button _cancel;

    private IReadOnlyList<InventoryItem> _pack = System.Array.Empty<InventoryItem>();
    private IReadOnlyList<ItemClassTab> _classTabs = new[] { ItemClassTab.All };
    private ItemClassTab _class = ItemClassTab.All;
    private readonly List<Line> _lines = new();
    private readonly List<Button> _rows = new();
    private readonly List<(ContextList.VerbLine Line, Button Button)> _verbs = new(); // the selected item's verbs
    private ItemsFocus _focus = ItemsFocus.Start; // where the keys/pad are: class tabs, rows or verbs
    private ItemQuestion? _ask;

    public ItemsView()
    {
        Layer = HudLayers.View;
        Visible = false;
        _root = new Control { MouseFilter = Control.MouseFilterEnum.Stop };
        _root.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
        AddChild(_root);
        _root.AddChild(HudTheme.Blur()); // the world blurred, as behind the Hub: Hub → a view doesn't jump

        _panel = new PanelContainer();
        HudTheme.ApplyViewFrame(_panel);
        _root.AddChild(_panel);
        var col = _col = new VBoxContainer();
        col.AddThemeConstantOverride("separation", HudTheme.SectionGap);
        _panel.AddChild(col);
        _title = HudText.Make(TextRole.Title);
        _title.AutowrapMode = TextServer.AutowrapMode.WordSmart;
        col.AddChild(_title);

        var body = _body = new HBoxContainer { SizeFlagsVertical = Control.SizeFlags.ExpandFill };
        body.AddThemeConstantOverride("separation", HudTheme.SpaceXl);
        col.AddChild(body);

        _classes = new BoxContainer { Vertical = true, CustomMinimumSize = new Vector2(ClassWidth, 0) };
        _classes.AddThemeConstantOverride("separation", HudTheme.RowGap);
        _classScroll = new ScrollContainer { HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled };
        _classScroll.AddChild(_classes);
        _classEdges = new ScrollEdges(_classScroll);
        body.AddChild(_classEdges);
        _classDivider = HudTheme.Divider(vertical: true);
        body.AddChild(_classDivider);

        var middle = new VBoxContainer { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill }; // as wide as Layout gives
        body.AddChild(middle);
        _scroll = new ScrollContainer
        {
            SizeFlagsVertical = Control.SizeFlags.ExpandFill,
            HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled,
        };
        middle.AddChild(_scroll);
        _list = new VBoxContainer { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill };
        _list.AddThemeConstantOverride("separation", HudTheme.RowGap);
        _scroll.AddChild(_list);
        _empty = HudText.Make(TextRole.Body, "Nothing here.");
        _empty.Visible = false;
        middle.AddChild(_empty);
        _cancel = HudButton.Make(ButtonKind.Secondary, "Cancel", HudTheme.TextLarge);
        _cancel.SizeFlagsHorizontal = Control.SizeFlags.ShrinkBegin;
        _cancel.FocusMode = Control.FocusModeEnum.None;
        _cancel.Pressed += () => AskCancelled?.Invoke();
        middle.AddChild(_cancel);

        _infoDivider = HudTheme.Divider(vertical: true);
        body.AddChild(_infoDivider);
        _infoPane = new VBoxContainer { CustomMinimumSize = new Vector2(ListRow.InfoWidth, 0) };
        _infoPane.AddThemeConstantOverride("separation", HudTheme.SpaceS);
        _infoScroll = ListRow.InfoScroll(_infoPane, Relayout);
        body.AddChild(_infoScroll);
        _infoName = HudText.Make(TextRole.Subtitle);
        _infoName.AutowrapMode = TextServer.AutowrapMode.WordSmart;
        _infoName.CustomMinimumSize = new Vector2(ListRow.InfoWidth, 0);
        _infoPane.AddChild(_infoName);
        _infoBuc = HudText.Make(TextRole.Body);
        _infoPane.AddChild(_infoBuc);
        _infoWorn = HudText.Make(TextRole.Body);
        _infoPane.AddChild(_infoWorn);
        _star = ListRow.StarButton(ToggleStar);
        _infoPane.AddChild(_star);
        _infoPane.AddChild(new Control { CustomMinimumSize = new Vector2(0, HudTheme.SectionGap - HudTheme.SpaceS) });
        _infoPane.AddChild(HudTheme.Divider());
        _verbBox = new VBoxContainer();
        _verbBox.AddThemeConstantOverride("separation", HudTheme.RowGap);
        _infoPane.AddChild(_verbBox);

        _hint = HudText.KeyHint();
        col.AddChild(_hint);
    }

    public override void _EnterTree()
    {
        HudButton.PadKeysChanged += ShowKeys;
        HudButton.PointerUsed += ShowRows;
        GetViewport().SizeChanged += Relayout;
    }

    public override void _ExitTree()
    {
        HudButton.PadKeysChanged -= ShowKeys;
        HudButton.PointerUsed -= ShowRows;
        GetViewport().SizeChanged -= Relayout;
    }

    private void Relayout()
    {
        if (Visible)
            Layout();
    }

    public bool IsOpen() => Visible;

    public bool Asking() => Visible && _ask != null;

    /// <summary>The pack, from a Snapshot that carries it; the open view follows when it changed.</summary>
    public void Apply(IReadOnlyList<InventoryItem> pack)
    {
        bool rebuild = Visible && !pack.SequenceEqual(_pack); // records: equal by value
        _pack = pack;
        if (rebuild)
            Build(keep: true);
    }

    /// <summary>Opens on the All tab (or the one last used), its first row selected.</summary>
    public void Open()
    {
        _ask = null;
        _focus = ItemsFocus.Start;
        Visible = true;
        Build(keep: false);
    }

    /// <summary>The Core asks for one pack item: opens in prompt mode on All, the offered items first.</summary>
    public void Ask(ItemQuestion q, IReadOnlyList<InventoryItem> pack)
    {
        _pack = pack;
        _ask = q;
        _class = ItemClassTab.All;
        _focus = ItemsFocus.Start;
        Visible = true;
        Build(keep: false);
    }

    /// <summary>The question is over (answered, cancelled or gone): the prompt-mode view closes.</summary>
    public void EndAsk()
    {
        if (_ask == null)
            return;
        _ask = null;
        Close();
    }

    public void Close()
    {
        Visible = false;
        _focus = _focus with { Column = ItemsColumn.Rows };
    }

    // ── state, for Main and tests ────────────────────────────────────────────

    /// <summary>The panel's rect on screen (for tests).</summary>
    public Rect2 PanelRect() => _panel.GetGlobalRect();

    /// <summary>The key hint's rect on screen (for tests).</summary>
    public Rect2 HintRect() => _hint.GetGlobalRect();

    public ItemClassTab Class() => _class;
    public IReadOnlyList<ItemClassTab> Classes() => _classTabs;

    /// <summary>The middle list's letters, top to bottom (extras first in prompt mode).</summary>
    public string[] RowLetters() => _lines.Select(l => l.Letter).ToArray();

    /// <summary>Whether a row is lit (dimmed: the Core didn't offer it).</summary>
    public bool RowLit(string letter) => _lines.FirstOrDefault(l => l.Letter == letter)?.Lit ?? false;

    public string SelectedLetter() => _focus.Row < _lines.Count ? _lines[_focus.Row].Letter : "";

    public string Title() => _title.Text;

    /// <summary>The selected item's verbs, in order ([] in prompt mode).</summary>
    public string[] VerbLabels() => _verbs.Select(v => v.Line.Label).ToArray();

    public bool VerbsFocused() => _focus.Column == ItemsColumn.Verbs;

    /// <summary>Whether the keys/pad are on the class tabs.</summary>
    public bool ClassesFocused() => _focus.Column == ItemsColumn.Classes;

    public Button StarButton() => _star;

    /// <summary>Whether a row shows its star.</summary>
    public bool RowStarred(string letter) => Row(letter)?.FindChild("Star", true, false) is CanvasItem s && s.Modulate.A > 0;

    public Button? Row(string letter)
    {
        int i = _lines.FindIndex(l => l.Letter == letter);
        return i >= 0 ? _rows[i] : null;
    }

    // ── input ────────────────────────────────────────────────────────────────

    /// <summary>Selects a letter's row (switching to All when the tab hides it); true if the pack has it.</summary>
    public bool SelectLetter(string letter)
    {
        int i = RowOf(letter);
        if (i < 0)
            return false;
        _focus = _focus.OffVerbs();
        Select(i);
        return true;
    }

    /// <summary>Picks a row: answers in prompt mode; otherwise selects it (its verbs show on the right).</summary>
    public void Activate(int i)
    {
        if (i < 0 || i >= _lines.Count)
            return;
        if (_ask == null)
        {
            Select(i);
            return;
        }
        var line = _lines[i];
        ItemMenuPick? pick = line.Extra is { } x ? _ask.Answer(x) : _ask.Answer(line.Letter);
        if (pick == null)
            return;
        Answered?.Invoke(line.Letter, pick);
    }

    public void ActivateLetter(string letter)
    {
        int i = RowOf(letter);
        if (i >= 0)
            Activate(i);
    }

    /// <summary>A letter's row, switching to All when the tab hides it; -1 when the pack hasn't it.</summary>
    private int RowOf(string letter)
    {
        int i = _lines.FindIndex(l => l.Letter == letter);
        if (i < 0 && _class != ItemClassTab.All && _pack.Any(p => p.Letter == letter))
        {
            _class = ItemClassTab.All;
            Build(keep: false);
            i = _lines.FindIndex(l => l.Letter == letter);
        }
        return i;
    }

    /// <summary>Picks verb i of the selected item: its keys go out through VerbChosen.</summary>
    public void PickVerb(int i)
    {
        if (i < 0 || i >= _verbs.Count)
            return;
        VerbChosen?.Invoke(_verbs[i].Line.Entry);
    }

    /// <summary>Pad Y, `*`, the Star button: the selected item into Favourites, or out.</summary>
    public void ToggleStar()
    {
        if (_ask != null || Stars == null || SelectedItem is not { } it)
            return;
        Stars.Toggle(it);
        Build(keep: true);
    }

    /// <summary>Where the shown class is among the tabs (the first when it has none).</summary>
    private int ClassIndex() => Mathf.Max(0, _classTabs.ToList().IndexOf(_class));

    /// <summary>The item on the cursor's row; null on an extra (bare hands) or with no rows.</summary>
    private InventoryItem? SelectedItem => _focus.Row < _lines.Count ? _lines[_focus.Row].Item : null;

    /// <summary>LT/RT, `[` / `]`: the previous or next class tab, wrapping.</summary>
    public void StepClass(int step)
    {
        int at = ClassIndex();
        SetClass(_classTabs[Mathf.PosMod(at + System.Math.Sign(step), _classTabs.Count)]);
    }

    public void SetClass(ItemClassTab t)
    {
        if (!_classTabs.Contains(t))
            return;
        _class = t;
        _focus = _focus.OffVerbs() with { Row = 0 };
        Build(keep: false);
    }

    /// <summary>
    /// The D-pad, stick or arrows over three columns: the class tabs ← the rows → the verbs. Up/down walk the
    /// rows or verbs; on the tabs they open the class above or below at once (no wrap).
    /// </summary>
    public void Move(int dx, int dy) => Take(_focus.Move(dx, dy, Shape()));

    /// <summary>What the focus moves over now (on a phone the tabs are a row over the rows; developer's choice 2026-12-11).</summary>
    private ItemsShape Shape() =>
        new(_classTabs.Count, ClassIndex(), _lines.Count, _verbs.Count, _ask != null, TabsInRow: !_classes.Vertical);

    /// <summary>A key's step: the focus moves and shows, then the view does the step's action.</summary>
    private void Take(ItemsStep step)
    {
        var was = _focus;
        _focus = step.Focus;
        bool tabsWere = was.Column == ItemsColumn.Classes, tabsAre = _focus.Column == ItemsColumn.Classes;
        if (tabsWere != tabsAre)
            ShowClassTabs();
        else if (was.Column != _focus.Column)
        {
            ShowRows();
            ShowVerbCursor();
            ShowKeys();
        }
        switch (step.Action)
        {
            case ItemsAction.MoveVerb: ShowVerbCursor(); break;
            case ItemsAction.SelectClass: SetClass(_classTabs[step.Class]); break;
            case ItemsAction.SelectRow: Select(_focus.Row); break;
            case ItemsAction.PickVerb: PickVerb(_focus.Verb); break;
            case ItemsAction.Answer: Activate(_focus.Row); break;
            case ItemsAction.Cancel: AskCancelled?.Invoke(); break;
            case ItemsAction.Close: Close(); break;
        }
    }

    /// <summary>The open tab selected (the Hub's mark); the keys' cursor over it while they're on the tabs.</summary>
    private void ShowClassTabs()
    {
        for (int i = 0; i < _classes.GetChildCount() && i < _classTabs.Count; i++)
        {
            var b = _classes.GetChild<Button>(i);
            bool open = _classTabs[i] == _class;
            HudButton.SetCursor(b, false);
            HudButton.SetSelected(b, open, centred: !_classes.Vertical);
            if (_focus.Column == ItemsColumn.Classes && open)
                HudButton.SetCursor(b, true);
            if (open)
                _classEdges.RevealLater(() => b);
        }
        ShowRows();
    }

    /// <summary>The ends of the class tabs' row: what's past them, their chevrons (for tests).</summary>
    public ScrollEdges ClassEnds() => _classEdges;

    /// <summary>The tab of a class (for tests).</summary>
    public Button ClassTab(ItemClassTab c) => _classes.GetChild<Button>(_classTabs.ToList().IndexOf(c));

    /// <summary>Enter / A: on a row, into its verbs (prompt mode: answers); on a verb, picks it; on the tabs, back to the rows.</summary>
    public void Accept() => Take(_focus.Accept(Shape()));

    /// <summary>Esc / B: out of the verbs first; then cancels the question, or closes the view.</summary>
    public void Back() => Take(_focus.Back(Shape()));

    /// <summary>A key while the view is open (Tab, Shift-Tab are Main's: they change views).</summary>
    public void Key(InputEventKey k)
    {
        switch (k.Keycode)
        {
            case Godot.Key.Up or Godot.Key.Down or Godot.Key.Left or Godot.Key.Right:
                var d = PadInput.Dir(k.Keycode);
                Move(d.X, d.Y);
                return;
            case Godot.Key.Pageup: Move(0, -ListRow.PageRows); return;
            case Godot.Key.Pagedown: Move(0, ListRow.PageRows); return;
            case Godot.Key.Enter or Godot.Key.KpEnter: Accept(); return;
            case Godot.Key.Escape: Back(); return;
        }
        if (k.Unicode is '[' or ']')
        {
            StepClass(k.Unicode == '[' ? -1 : 1);
            return;
        }
        if (k.Unicode == '*')
        {
            ToggleStar();
            return;
        }
        if (HudButton.Typed(k) is not { } letter)
            return;
        if (_ask == null && _verbs.FindIndex(v => v.Line.Key == letter) is int v and >= 0)
        {
            PickVerb(v); // a verb's keycap runs it on the selected item, rows or verbs; it wins over the item letter
            return;
        }
        if (_ask != null)
            ActivateLetter(letter); // typed, as in NetHack: answers at once
        else
            SelectLetter(letter);
    }

    /// <summary>A pad button while the view is open (LB/RB are Main's: they change views; the D-pad comes through Move, with repeat).</summary>
    public void PadButton(JoyButton b)
    {
        switch (b)
        {
            case JoyButton.A: Accept(); break;
            case JoyButton.B: Back(); break;
            case JoyButton.Y: ToggleStar(); break;
        }
    }

    // ── building ─────────────────────────────────────────────────────────────

    private void Build(bool keep)
    {
        string keepLetter = keep ? SelectedLetter() : "";
        _classTabs = ItemsList.Classes(_pack);
        if (!_classTabs.Contains(_class))
            _class = ItemClassTab.All;

        HudTheme.Clear(_classes);
        foreach (var t in _classTabs)
        {
            var tab = t;
            var b = HudButton.Make(ButtonKind.Row, ClassName(t));
            HudButton.TabFace(b);
            b.Alignment = HorizontalAlignment.Left;
            b.MouseFilter = Control.MouseFilterEnum.Pass; // a touch drag still scrolls the tabs
            b.FocusMode = Control.FocusModeEnum.None; // ← (then ↑↓), LT/RT and [ ] reach them
            b.Pressed += () => SetClass(tab);
            _classes.AddChild(b);
        }
        ShowClassTabs();

        _lines.Clear();
        if (_ask != null)
            foreach (var x in _ask.Extras)
                _lines.Add(new Line(x.Letter, null, x, true));
        foreach (var r in ItemsList.Rows(_pack, _class, _ask))
            _lines.Add(new Line(r.Item.Letter, r.Item, null, r.Lit));

        HudTheme.Clear(_list);
        _rows.Clear();
        for (int i = 0; i < _lines.Count; i++)
        {
            var row = MakeRow(_lines[i], i);
            _list.AddChild(row);
            _rows.Add(row);
        }
        bool empty = _lines.Count == 0;
        _empty.Visible = empty;
        _scroll.Visible = !empty; // the empty line sits where the rows start, not down by the footer

        _title.Text = _ask?.Title ?? (_class == ItemClassTab.All ? "Items" : ClassName(_class));
        _cancel.Visible = _ask != null;
        _infoScroll.Visible = _ask == null && !empty;
        _infoDivider.Visible = _infoScroll.Visible;

        int at = keepLetter != "" ? _lines.FindIndex(l => l.Letter == keepLetter) : -1;
        if (at < 0 && !keep && _ask != null)
            at = _lines.FindIndex(l => l.Item != null && l.Lit); // not on an extra: Enter at once mustn't answer "bare hands"
        Select(at >= 0 ? at : _focus.RowIn(_lines.Count));
        ShowKeys();
        Layout();
    }

    private static string ClassName(ItemClassTab t) => t.ToString();

    private Button MakeRow(Line line, int i)
    {
        var (b, h) = ListRow.Make(line.Letter, ListRow.RowHeight, HudTheme.TextLarge);
        b.MouseFilter = Control.MouseFilterEnum.Pass; // a touch drag still scrolls the list
        b.Pressed += () => Activate(i);

        var it = line.Item;
        h.AddChild(RowIcon(it));
        h.AddChild(ListRow.Name(TextRole.Row, it != null ? ItemsList.RowName(it) : line.Extra!.Label));

        if (it != null)
        {
            // Worn or wielded in words, not only the icon's gold (agent-tester issue 79); the BUC column keeps its room
            // on such a row so the words line up.
            string slot = ItemsList.SlotWord(it).ToUpperInvariant();
            string mark = BucMark(it.Buc);
            if (slot.Length > 0)
                h.AddChild(Caption(slot, HudTheme.GoldAccent, SlotWidth));
            if (mark.Length > 0 || slot.Length > 0)
                h.AddChild(Caption(mark, ItemText.BucTextColor(it.Buc), BucWidth));
            h.AddChild(ListRow.StarMark(Stars?.IsStarred(it) == true)); // unstarred, it keeps its room: the columns line up
        }
        if (!line.Lit)
        {
            b.Modulate = new Color(1, 1, 1, HudTheme.FadedAlpha);
            if (_ask != null && line.Item != null && _ask.Answer(line.Letter) == null)
                b.MouseDefaultCursorShape = Control.CursorShape.Arrow; // no "list everything": it can't be the answer
        }
        return b;
    }

    /// <summary>A row's right-aligned word column (slot, BUC) in its colour.</summary>
    private static Label Caption(string text, Color color, float width)
    {
        var l = HudText.Make(TextRole.Caption, text, color);
        l.CustomMinimumSize = new Vector2(width, 0);
        l.HorizontalAlignment = HorizontalAlignment.Right;
        l.VerticalAlignment = VerticalAlignment.Center;
        return l;
    }

    /// <summary>
    /// A row's class icon (ItemText.RowIcon), gold while worn or wielded and quiet in the pack; the
    /// glyph where its class has none (Other), nothing on an extra answer.
    /// </summary>
    private static Control RowIcon(InventoryItem? it)
    {
        var box = new CenterContainer { Name = "Glyph", CustomMinimumSize = new Vector2(ListRow.IconColumn, 0), MouseFilter = Control.MouseFilterEnum.Ignore };
        if (it == null)
            return box;
        box.AddChild(ItemText.Mark(it, HudTheme.IconCommand, ItemText.RowTint(it), HudTheme.GlyphRow));
        return box;
    }

    /// <summary>The width the rows need to show their longest name whole, at least ListRow.MinListWidth.</summary>
    private float ListWidth()
    {
        bool worn = _lines.Any(l => l.Item is { Slot.Length: > 0 });
        return ListRow.Width(_lines.Select(l => l.Item != null ? ItemsList.RowName(l.Item) : l.Extra!.Label),
            ListRow.CapColumn, ListRow.IconColumn, worn ? SlotWidth + HudTheme.SpaceM + BucWidth : BucWidth, HudTheme.IconBadge);
    }

    /// <summary>BUC as a quiet word in its colour; unknown shows nothing.</summary>
    private static string BucMark(Buc buc) => ItemsList.BucWord(buc).ToUpperInvariant();

    private void Select(int i)
    {
        _focus = _focus with { Row = i };
        ShowRows();
        ListRow.ScrollTo(_scroll, _rows, i);
        ShowInfo();
    }

    /// <summary>
    /// The selected row has the selected mark, and the keys' cursor too while the keys are on the rows
    /// (not on the class tabs or the verbs, and not after a click or a touch); prompt mode: the cursor only.
    /// </summary>
    private void ShowRows()
    {
        bool keysHere = _focus.Column == ItemsColumn.Rows && !HudButton.PointerLast();
        ListRow.Show(_rows, _focus.Row, _ask != null, keysHere);
    }

    private void ShowInfo()
    {
        HudTheme.Clear(_verbBox);
        _verbs.Clear();
        var it = SelectedItem;
        _infoPane.Modulate = it == null ? Colors.Transparent : Colors.White;
        if (it == null || _ask != null)
            return;
        _infoName.Text = ItemsList.RowName(it); // what it's worn as goes on its own line
        _infoBuc.Text = it.Buc == Buc.Unknown ? "BUC unknown" : ItemsList.Capitalise(ItemsList.BucWord(it.Buc));
        _infoBuc.AddThemeColorOverride("font_color", ItemText.BucTextColor(it.Buc));
        string worn = ItemsList.WornAs(it);
        _infoWorn.Text = worn;
        _infoWorn.Visible = worn != "";
        ListRow.ShowStar(_star, Stars?.IsStarred(it) == true);
        foreach (var verb in ContextList.Entries(it))
        {
            int idx = _verbs.Count;
            var b = HudButton.Make(ButtonKind.Row, verb.Label, HudTheme.TextLarge);
            b.Alignment = HorizontalAlignment.Left;
            b.MouseFilter = Control.MouseFilterEnum.Pass; // a touch drag still scrolls the pane
            b.FocusMode = Control.FocusModeEnum.None;
            if (verb.Key != "")
                HudButton.SetKey(b, verb.Key);
            b.Pressed += () => PickVerb(idx);
            _verbBox.AddChild(b);
            _verbs.Add((verb, b));
        }
        _focus = _focus.FitVerbs(_verbs.Count);
        ShowVerbCursor();
    }

    /// <summary>The verb the keys are on, -1 while they're on the rows or the tabs.</summary>
    private int VerbAt => _focus.Column == ItemsColumn.Verbs ? _focus.Verb : -1;

    private void ShowVerbCursor()
    {
        for (int i = 0; i < _verbs.Count; i++)
            HudButton.SetCursor(_verbs[i].Button, i == VerbAt);
        HudTheme.ScrollToLater(_infoScroll, () => VerbAt >= 0 && VerbAt < _verbs.Count ? _verbs[VerbAt].Button : null);
    }

    private void ShowKeys()
    {
        bool pad = HudButton.PadKeys();
        HudButton.SetKey(_cancel, HudButton.BackKey());
        if (_ask == null && SelectedItem is { } starIt)
            ListRow.ShowStar(_star, Stars?.IsStarred(starIt) == true);
        string hint;
        if (_ask != null)
            hint = pad
                ? "{Ⓐ} answers  ·  {LT/RT}: class  ·  {Ⓑ} cancels"
                : "A {letter} or {Enter} answers  ·  {[ ]}: class  ·  {Esc} cancels";
        else if (_focus.Column == ItemsColumn.Verbs)
            hint = pad ? "{Ⓐ} does it  ·  {Ⓑ} back to the items" : "{Enter} does it  ·  {←} or {Esc}: back to the items";
        else
            hint = pad
                ? HudText.JoinHints("{Ⓐ} verbs", "{Ⓨ} star", "{LT/RT}: class", ViewTabs.HintTail(pad))
                : HudText.JoinHints("Type a {letter} or {↑↓} to select", "{Enter}: verbs", "{*}: star", _classes.Vertical ? "{←} or {[ ]}: class" : "{↑} or {[ ]}: class", ViewTabs.HintTail(pad));
        HudText.SetKeyHint(_hint, hint);
    }

    private void Layout()
    {
        var vp = _root.GetViewportRect().Size;
        bool compact = HudTheme.Compact(vp);
        _title.Visible = !compact || _ask != null; // the tabs over the view name it
        ListRow.FitInfo(_infoPane, _infoName, compact);
        PlaceClasses(above: compact); // on a phone a row over the rows, so the names show whole (developer's choice 2026-12-11)
        var r = _ask != null ? ViewTabs.AskRect(vp) : ViewTabs.ViewRect(vp);
        ViewTabs.FitPanel(_panel, r, _scroll, ListWidth()); // wider when the names need it
    }

    /// <summary>The class tabs in a column left of the rows, or in a row over them.</summary>
    private void PlaceClasses(bool above)
    {
        if (_classes.Vertical == !above)
            return;
        _classes.Vertical = !above;
        _classes.CustomMinimumSize = above ? Vector2.Zero : new Vector2(ClassWidth, 0);
        _classDivider.Visible = !above;
        _classEdges.On = above; // a drag, the keys or a chevron slide the row
        _classEdges.GetParent().RemoveChild(_classEdges);
        if (above)
        {
            _col.AddChild(_classEdges);
            _col.MoveChild(_classEdges, _body.GetIndex());
        }
        else
        {
            _body.AddChild(_classEdges);
            _body.MoveChild(_classEdges, 0);
        }
        ShowClassTabs();
    }
}
