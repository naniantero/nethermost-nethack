using System.Collections.Generic;
using System.Linq;
using Godot;
using NetHack3D.Core;

namespace NetHack3D;

/// <summary>
/// The Spells view (Hub →): the known spells as rows (letter keycap, school star, name, level, school,
/// failure %), the selected spell's numbers and its one Primary, Cast, on the right. Cast sends `Z` and
/// picks the spell in the Core's Menu; Main closes the view first. Typing a letter selects its row;
/// Enter / A casts the selected spell.
///
/// Prompt mode (Ask): the Core's own `Z` Menu. The title is its question; a pick or a typed letter
/// answers at once; Esc / B cancels. No info pane, no view tabs.
///
/// Star (pad Y, `*`, the info pane's Star button): every learned spell starts in Favourites; this takes
/// it out (it stays out) or puts it back.
/// </summary>
public partial class SpellsView : CanvasLayer
{
    private const float LevelWidth = 56;
    private const float SchoolWidth = 120;
    private const string SchoolColumn = "School";
    private const float FailWidth = 56;

    /// <summary>Cast picked (normal mode): Main closes the view and sends it.</summary>
    public event System.Action<CommandEntry>? CastChosen;

    /// <summary>A spell picked (prompt mode): the Core's Menu line to answer with.</summary>
    public event System.Action<int>? Answered;

    /// <summary>Esc / B / Cancel in prompt mode.</summary>
    public event System.Action? AskCancelled;

    /// <summary>The Favourites stars; Main sets it per game.</summary>
    public Favourites? Stars { get; set; }

    private readonly Control _root;
    private readonly PanelContainer _panel;
    private readonly Label _title;
    private readonly HBoxContainer _header;
    private readonly ScrollContainer _scroll;
    private readonly VBoxContainer _list;
    private readonly VBoxContainer _infoPane;
    private readonly ScrollContainer _infoScroll;
    private readonly ColorRect _infoDivider;
    private readonly Label _infoName;
    private readonly Label _infoSchool;
    private readonly Label _infoPw;
    private readonly Label _infoFail;
    private readonly Label _infoRetention;
    private readonly Button _cast;
    private readonly Button _star;
    private readonly Label _empty;
    private readonly RichTextLabel _hint;
    private readonly Button _cancel;

    private IReadOnlyList<SpellEntry> _spells = System.Array.Empty<SpellEntry>();
    private readonly List<SpellEntry> _lines = new();
    private readonly List<Button> _rows = new();
    private int _cursor;
    private int _pw = int.MaxValue; // the Hero's Pw: a spell that costs more says so
    private SpellQuestion? _ask;
    private bool _schoolShown = true;

    public SpellsView()
    {
        Layer = HudLayers.View;
        Visible = false;
        _root = new Control { MouseFilter = Control.MouseFilterEnum.Stop };
        _root.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
        AddChild(_root);
        _root.AddChild(HudTheme.Blur());

        _panel = new PanelContainer();
        HudTheme.ApplyViewFrame(_panel);
        _root.AddChild(_panel);
        var col = new VBoxContainer();
        col.AddThemeConstantOverride("separation", HudTheme.SectionGap);
        _panel.AddChild(col);
        _title = HudText.Make(TextRole.Title);
        _title.AutowrapMode = TextServer.AutowrapMode.WordSmart;
        col.AddChild(_title);

        var body = new HBoxContainer { SizeFlagsVertical = Control.SizeFlags.ExpandFill };
        body.AddThemeConstantOverride("separation", HudTheme.SpaceXl);
        col.AddChild(body);

        var middle = new VBoxContainer { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill };
        middle.AddThemeConstantOverride("separation", HudTheme.SpaceS);
        body.AddChild(middle);
        _header = new HBoxContainer { MouseFilter = Control.MouseFilterEnum.Ignore };
        _header.AddThemeConstantOverride("separation", HudTheme.SpaceM);
        middle.AddChild(_header);
        BuildHeader();
        _scroll = new ScrollContainer
        {
            SizeFlagsVertical = Control.SizeFlags.ExpandFill,
            HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled,
        };
        middle.AddChild(_scroll);
        // The scrollbar takes the rows' width while it shows: the header gives up as much, keeping over its columns.
        var bar = _scroll.GetVScrollBar();
        void Room() => _headerEnd.CustomMinimumSize = new Vector2(HudButton.RowInset - HudTheme.SpaceM + (bar.Visible ? bar.Size.X : 0), 0);
        bar.VisibilityChanged += Room;
        bar.Resized += Room;
        _list = new VBoxContainer { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill };
        _list.AddThemeConstantOverride("separation", HudTheme.RowGap);
        _scroll.AddChild(_list);
        _empty = HudText.Make(TextRole.Body, "No spells known. Read a spellbook to learn one.");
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
        _infoSchool = HudText.Make(TextRole.Body);
        _infoPane.AddChild(_infoSchool);
        _infoPw = HudText.Make(TextRole.Body);
        _infoPane.AddChild(_infoPw);
        _infoFail = HudText.Make(TextRole.Body);
        _infoPane.AddChild(_infoFail);
        _infoRetention = HudText.Make(TextRole.Body);
        _infoPane.AddChild(_infoRetention);
        _star = ListRow.StarButton(ToggleStar);
        _infoPane.AddChild(_star);
        _infoPane.AddChild(new Control { CustomMinimumSize = new Vector2(0, HudTheme.SectionGap - HudTheme.SpaceS) });
        _infoPane.AddChild(HudTheme.Divider());
        _cast = HudButton.Make(ButtonKind.Primary, "Cast", HudTheme.TextLarge);
        _cast.Name = "Cast";
        _cast.FocusMode = Control.FocusModeEnum.None;
        _cast.MouseFilter = Control.MouseFilterEnum.Pass; // a touch drag still scrolls the pane
        _cast.Pressed += Cast;
        _infoPane.AddChild(_cast);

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

    /// <summary>The spell list, from a Snapshot that carries it; the open view follows when it changed.</summary>
    public void Apply(IReadOnlyList<SpellEntry> spells)
    {
        bool rebuild = Visible && !spells.SequenceEqual(_spells); // records: equal by value
        _spells = spells;
        if (rebuild)
            Build(keep: true);
    }

    /// <summary>The Hero's Pw now; a spell costing more shows its Pw line in red.</summary>
    public void SetPw(int pw)
    {
        if (pw == _pw)
            return;
        _pw = pw;
        if (Visible)
            ShowInfo();
    }

    /// <summary>Opens on the first spell (or the one selected last).</summary>
    public void Open()
    {
        _ask = null;
        Visible = true;
        Build(keep: true);
    }

    /// <summary>The Core's `Z` Menu: opens in prompt mode.</summary>
    public void Ask(SpellQuestion q, IReadOnlyList<SpellEntry> spells)
    {
        _spells = spells;
        _ask = q;
        _cursor = 0;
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

    public void Close() => Visible = false;

    // ── state, for Main and tests ────────────────────────────────────────────

    /// <summary>The panel's rect on screen (for tests).</summary>
    public Rect2 PanelRect() => _panel.GetGlobalRect();

    /// <summary>Whether the School column shows (a short window drops it; for tests).</summary>
    public bool SchoolShown() => _schoolShown;

    /// <summary>The rows' letters, top to bottom.</summary>
    public string[] RowLetters() => _lines.Select(l => l.Letter).ToArray();

    public string SelectedLetter() => _cursor < _lines.Count ? _lines[_cursor].Letter : "";

    public string Title() => _title.Text;

    /// <summary>The line shown in place of the rows when the Hero knows no spells; "" while there are rows, for tests.</summary>
    public string EmptyLine() => _empty.Visible ? _empty.Text : "";

    public Button CastButton => _cast;

    public Button StarButton => _star;

    /// <summary>The FAIL header's and a row's fail figure's screen rects, for tests: the header keeps over its column.</summary>
    public (Rect2 Header, Rect2 Row) FailColumns(string letter) =>
        (_header.FindChild("FAIL", true, false) is Control h ? h.GetGlobalRect() : new Rect2(),
         Row(letter)?.FindChild("Fail", true, false) is Control r ? r.GetGlobalRect() : new Rect2());

    /// <summary>Whether a row shows its star.</summary>
    public bool RowStarred(string letter) => Row(letter)?.FindChild("Star", true, false) is CanvasItem s && s.Modulate.A > 0;

    public Button? Row(string letter)
    {
        int i = _lines.FindIndex(l => l.Letter == letter);
        return i >= 0 ? _rows[i] : null;
    }

    // ── input ────────────────────────────────────────────────────────────────

    /// <summary>Selects a letter's row; true if a spell has it.</summary>
    public bool SelectLetter(string letter)
    {
        int i = _lines.FindIndex(l => l.Letter == letter);
        if (i < 0)
            return false;
        Select(i);
        return true;
    }

    /// <summary>A click or tap on a row: answers in prompt mode; otherwise selects it.</summary>
    public void Activate(int i)
    {
        if (i < 0 || i >= _lines.Count)
            return;
        if (_ask == null)
        {
            Select(i);
            return;
        }
        if (_ask.IndexOf(_lines[i].Letter) is not int line)
            return;
        Answered?.Invoke(line);
    }

    /// <summary>Cast the selected spell: `Z`, then its letter in the Core's Menu.</summary>
    public void Cast()
    {
        if (_ask != null || _cursor >= _lines.Count)
            return;
        CastChosen?.Invoke(SpellsList.Cast(_lines[_cursor]));
    }

    /// <summary>Pad Y, `*`, the Star button: the selected spell out of Favourites, or back in.</summary>
    public void ToggleStar()
    {
        if (_ask != null || Stars == null || _cursor >= _lines.Count)
            return;
        Stars.Toggle(_lines[_cursor]);
        Build(keep: true);
    }

    /// <summary>The D-pad, stick or arrows: up and down the rows.</summary>
    public void Move(int dy)
    {
        if (dy != 0 && _lines.Count > 0)
            Select(Mathf.Clamp(_cursor + dy, 0, _lines.Count - 1));
    }

    /// <summary>Enter / A: casts the selected spell (prompt mode: answers with it).</summary>
    public void Accept()
    {
        if (_ask != null)
            Activate(_cursor);
        else
            Cast();
    }

    /// <summary>Esc / B: cancels the question, or closes the view.</summary>
    public void Back()
    {
        if (_ask != null)
            AskCancelled?.Invoke();
        else
            Close();
    }

    /// <summary>A key while the view is open (Tab, Shift-Tab are Main's: they change views).</summary>
    public void Key(InputEventKey k)
    {
        switch (k.Keycode)
        {
            case Godot.Key.Up: Move(-1); return;
            case Godot.Key.Down: Move(1); return;
            case Godot.Key.Pageup: Move(-ListRow.PageRows); return;
            case Godot.Key.Pagedown: Move(ListRow.PageRows); return;
            case Godot.Key.Enter or Godot.Key.KpEnter: Accept(); return;
            case Godot.Key.Escape: Back(); return;
        }
        if (k.Unicode == '*')
        {
            ToggleStar();
            return;
        }
        if (!KeyCodes.Printable((int)k.Unicode))
            return;
        string letter = ((char)k.Unicode).ToString();
        if (_ask == null)
            SelectLetter(letter);
        else if (_lines.FindIndex(l => l.Letter == letter) is int i and >= 0)
            Activate(i); // typed, as in NetHack: answers at once
    }

    /// <summary>A pad button while the view is open (LB/RB are Main's; the D-pad comes through Move, with repeat).</summary>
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

    private void BuildHeader()
    {
        // Lined up over the rows' columns: keycap and star, name, then the numbers.
        _header.AddChild(new Control { CustomMinimumSize = new Vector2(HudButton.RowInset + (HudButton.KeysShown ? ListRow.CapColumn + HudTheme.SpaceM : 0) /* a hidden cap column takes its row gap too */ + ListRow.GlyphColumn, 0) });
        _header.AddChild(Column("SPELL", 0, HorizontalAlignment.Left, expand: true)); // Caption: capitals
        _header.AddChild(Column("LEVEL", LevelWidth, HorizontalAlignment.Center));
        var schoolHead = Column("SCHOOL", SchoolWidth, HorizontalAlignment.Left);
        schoolHead.Name = SchoolColumn;
        _header.AddChild(schoolHead);
        var failHead = Column("FAIL", FailWidth, HorizontalAlignment.Right);
        failHead.Name = "FAIL";
        _header.AddChild(failHead);
        _header.AddChild(new Control { CustomMinimumSize = new Vector2(HudTheme.IconBadge, 0) }); // the rows' star column
        _headerEnd.CustomMinimumSize = new Vector2(HudButton.RowInset - HudTheme.SpaceM, 0);
        _header.AddChild(_headerEnd);
    }

    /// <summary>The header's end: the rows' inset, and the list's scrollbar's width while it shows.</summary>
    private readonly Control _headerEnd = new() { MouseFilter = Control.MouseFilterEnum.Ignore };

    private static Label Column(string text, float width, HorizontalAlignment align, bool expand = false, TextRole role = TextRole.Caption)
    {
        var l = HudText.Make(role, text);
        l.ClipText = true; // before its size (design system, Layout)
        l.TextOverrunBehavior = TextServer.OverrunBehavior.TrimEllipsis;
        l.CustomMinimumSize = new Vector2(width, 0);
        l.HorizontalAlignment = align;
        l.VerticalAlignment = VerticalAlignment.Center;
        if (expand)
            l.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
        return l;
    }

    private void Build(bool keep)
    {
        string keepLetter = keep ? SelectedLetter() : "";
        _lines.Clear();
        _lines.AddRange(_ask == null ? _spells : _spells.Where(s => _ask.IndexOf(s.Letter) != null));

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
        _header.Visible = !empty;

        _title.Text = _ask?.Title is { Length: > 0 } t ? t : "Spells"; // the Core's words as they are, as in Items
        _cancel.Visible = _ask != null;
        _infoScroll.Visible = _ask == null && !empty; // hidden, not see-through: no Cast to click
        _infoDivider.Visible = _infoScroll.Visible;

        int at = keepLetter != "" ? _lines.FindIndex(l => l.Letter == keepLetter) : -1;
        Select(at >= 0 ? at : Mathf.Clamp(_cursor, 0, Mathf.Max(0, _lines.Count - 1)));
        ShowKeys();
        if (Visible)
            Layout();
    }

    private Button MakeRow(SpellEntry sp, int i)
    {
        var (b, h) = ListRow.Make(sp.Letter, ListRow.RowHeight, HudTheme.TextLarge);
        b.MouseFilter = Control.MouseFilterEnum.Pass; // a touch drag still scrolls the list
        b.Pressed += () => Activate(i);

        var star = HudText.Glyph("✦", HudTheme.GlyphRow, HudTheme.SchoolColor(sp.School));
        star.CustomMinimumSize = new Vector2(ListRow.GlyphColumn, 0);
        star.HorizontalAlignment = HorizontalAlignment.Center;
        star.VerticalAlignment = VerticalAlignment.Center;
        h.AddChild(star);

        h.AddChild(ListRow.Name(TextRole.Row, SpellsList.RowName(sp)));
        h.AddChild(Column(sp.Level.ToString(), LevelWidth, HorizontalAlignment.Center, role: TextRole.Row));
        var school = Column(ItemsList.Capitalise(sp.School), SchoolWidth, HorizontalAlignment.Left, role: TextRole.Row);
        school.Name = SchoolColumn;
        h.AddChild(school);
        var fail = Column($"{sp.Fail}%", FailWidth, HorizontalAlignment.Right, role: TextRole.Row);
        fail.Name = "Fail";
        fail.AddThemeColorOverride("font_color", HudTheme.FailColor(sp.Fail));
        h.AddChild(fail);
        h.AddChild(ListRow.StarMark(_ask == null && Stars?.IsStarred(sp) == true));
        return b;
    }

    /// <summary>
    /// The selected row has the selected mark, and the keys' cursor too unless a click or a touch came
    /// last (as the Items view's rows); prompt mode: the cursor only.
    /// </summary>
    private void ShowRows()
    {
        bool keysHere = !HudButton.PointerLast();
        ListRow.Show(_rows, _cursor, _ask != null, keysHere);
    }

    private void Select(int i)
    {
        _cursor = i;
        ShowRows();
        ListRow.ScrollTo(_scroll, _rows, i);
        ShowInfo();
    }

    private void ShowInfo()
    {
        var sp = _cursor < _lines.Count ? _lines[_cursor] : null;
        if (sp == null || _ask != null)
            return;
        _infoName.Text = SpellsList.RowName(sp);
        _infoSchool.Text = $"Level {sp.Level} {sp.School} spell"; // plain: the star carries the school's colour
        bool short_ = sp.Pw > _pw;
        _infoPw.Text = short_ ? $"Costs {sp.Pw} Pw (you have {_pw})" : $"Costs {sp.Pw} Pw";
        _infoPw.AddThemeColorOverride("font_color", short_ ? HudTheme.DangerRed : HudTheme.ParchmentText);
        _infoFail.Text = $"Fails {sp.Fail}% of the time";
        _infoFail.AddThemeColorOverride("font_color", HudTheme.FailColor(sp.Fail));
        _infoRetention.Text = sp.Retention is { Length: > 0 } r ? $"Remembered: {r}" : "";
        _infoRetention.Visible = _infoRetention.Text != "";
        ListRow.ShowStar(_star, Stars?.IsStarred(sp) == true);
    }

    private void ShowKeys()
    {
        bool pad = HudButton.PadKeys();
        HudButton.SetKey(_cancel, HudButton.BackKey());
        HudButton.SetKey(_cast, HudButton.ConfirmKey());
        if (_ask == null && _cursor < _lines.Count)
            ListRow.ShowStar(_star, Stars?.IsStarred(_lines[_cursor]) == true);
        if (_ask != null)
            HudText.SetKeyHint(_hint, pad ? "{Ⓐ} casts  ·  {Ⓑ} cancels" : "A {letter} or {Enter} casts  ·  {Esc} cancels");
        else if (_lines.Count == 0)
            HudText.SetKeyHint(_hint, ViewTabs.HintTail(pad));
        else
            HudText.SetKeyHint(_hint, pad
                ? HudText.JoinHints("{Ⓐ} casts", "{Ⓨ} star", ViewTabs.HintTail(pad))
                : HudText.JoinHints("Type a {letter} or {↑↓} to select", "{Enter} casts", "{*}: star", ViewTabs.HintTail(pad)));
    }

    private void Layout()
    {
        var vp = _root.GetViewportRect().Size;
        bool compact = HudTheme.Compact(vp);
        _title.Visible = !compact || _ask != null; // the tabs over the view name it
        ListRow.FitInfo(_infoPane, _infoName, compact);
        ShowSchool(!compact);
        var r = _ask != null ? ViewTabs.AskRect(vp) : ViewTabs.ViewRect(vp);
        ViewTabs.FitPanel(_panel, r, _scroll, _lines.Count > 0 ? ListWidth() : 0); // wider when the names need it
    }

    /// <summary>The width the rows need to show their longest name whole, at least ListRow.MinListWidth.</summary>
    private float ListWidth()
    {
        return ListRow.Width(_lines.Select(SpellsList.RowName),
            ListRow.CapColumn, ListRow.GlyphColumn, LevelWidth, _schoolShown ? SchoolWidth : 0, FailWidth, HudTheme.IconBadge);
    }

    /// <summary>
    /// The School column in the header and the rows; a short window drops it, so the names show whole (the star's
    /// colour and the info pane name the school).
    /// </summary>
    private void ShowSchool(bool on)
    {
        _schoolShown = on;
        _header.GetNode<Control>(SchoolColumn).Visible = on;
        foreach (var row in _rows)
            if (row.FindChild(SchoolColumn, true, false) is Control c)
                c.Visible = on;
    }
}
