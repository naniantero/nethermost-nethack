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
    private const float InfoWidth = ItemsView.InfoWidth;
    private const float RowHeight = ItemsView.RowHeight;
    private const float LevelWidth = 56;
    private const float SchoolWidth = 120;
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

    public SpellsView()
    {
        Layer = 6; // with the full-screen views, under getpos, text input and history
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
        _infoPane = new VBoxContainer { CustomMinimumSize = new Vector2(InfoWidth, 0) };
        _infoPane.AddThemeConstantOverride("separation", HudTheme.SpaceS);
        body.AddChild(_infoPane);
        _infoName = HudText.Make(TextRole.Subtitle);
        _infoName.AutowrapMode = TextServer.AutowrapMode.WordSmart;
        _infoName.CustomMinimumSize = new Vector2(InfoWidth, 0);
        _infoPane.AddChild(_infoName);
        _infoSchool = HudText.Make(TextRole.Body);
        _infoPane.AddChild(_infoSchool);
        _infoPw = HudText.Make(TextRole.Body);
        _infoPane.AddChild(_infoPw);
        _infoFail = HudText.Make(TextRole.Body);
        _infoPane.AddChild(_infoFail);
        _infoRetention = HudText.Make(TextRole.Body);
        _infoPane.AddChild(_infoRetention);
        _star = ItemsView.StarButton(ToggleStar);
        _infoPane.AddChild(_star);
        _infoPane.AddChild(new Control { CustomMinimumSize = new Vector2(0, HudTheme.SectionGap - HudTheme.SpaceS) });
        _infoPane.AddChild(HudTheme.Divider());
        _cast = HudButton.Make(ButtonKind.Primary, "Cast", HudTheme.TextLarge);
        _cast.Name = "Cast";
        _cast.FocusMode = Control.FocusModeEnum.None;
        _cast.Pressed += Cast;
        _infoPane.AddChild(_cast);

        _hint = HudText.KeyHint();
        col.AddChild(_hint);
    }

    public override void _EnterTree()
    {
        HudButton.PadKeysChanged += ShowKeys;
        HudButton.PointerUsed += ShowRows;
    }

    public override void _ExitTree()
    {
        HudButton.PadKeysChanged -= ShowKeys;
        HudButton.PointerUsed -= ShowRows;
    }

    public override void _Ready() => GetViewport().SizeChanged += () =>
    {
        if (Visible)
            Layout();
    };

    public bool IsOpen() => Visible;

    public bool Asking() => Visible && _ask != null;

    /// <summary>The spell list, from a Snapshot that carries it; the open view follows.</summary>
    public void Apply(IReadOnlyList<SpellEntry> spells)
    {
        _spells = spells;
        if (Visible)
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
        Layout();
    }

    /// <summary>The Core's `Z` Menu: opens in prompt mode.</summary>
    public void Ask(SpellQuestion q, IReadOnlyList<SpellEntry> spells)
    {
        _spells = spells;
        _ask = q;
        _cursor = 0;
        Visible = true;
        Build(keep: false);
        Layout();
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
            case Godot.Key.Pageup: Move(-8); return;
            case Godot.Key.Pagedown: Move(8); return;
            case Godot.Key.Enter or Godot.Key.KpEnter: Accept(); return;
            case Godot.Key.Escape: Back(); return;
        }
        if (k.Unicode == '*')
        {
            ToggleStar();
            return;
        }
        if (k.Unicode <= 32 || k.Unicode >= 127)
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
        _header.AddChild(new Control { CustomMinimumSize = new Vector2(HudButton.RowInset + (HudButton.KeysShown ? ItemsView.CapColumn + HudTheme.SpaceM : 0) /* a hidden cap column takes its row gap too */ + ItemsView.GlyphColumn, 0) });
        _header.AddChild(Column("SPELL", 0, HorizontalAlignment.Left, expand: true)); // Caption: capitals
        _header.AddChild(Column("LEVEL", LevelWidth, HorizontalAlignment.Center));
        _header.AddChild(Column("SCHOOL", SchoolWidth, HorizontalAlignment.Left));
        var failHead = Column("FAIL", FailWidth, HorizontalAlignment.Right);
        failHead.Name = "FAIL";
        _header.AddChild(failHead);
        _header.AddChild(new Control { CustomMinimumSize = new Vector2(ItemsView.BadgeSize, 0) }); // the rows' star column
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

        foreach (Node c in _list.GetChildren())
        {
            _list.RemoveChild(c);
            c.QueueFree();
        }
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
        _infoPane.Visible = _ask == null && !empty; // hidden, not see-through: no Cast to click
        _infoDivider.Visible = _infoPane.Visible;

        int at = keepLetter != "" ? _lines.FindIndex(l => l.Letter == keepLetter) : -1;
        Select(at >= 0 ? at : Mathf.Clamp(_cursor, 0, Mathf.Max(0, _lines.Count - 1)));
        ShowKeys();
        if (Visible)
            Layout();
    }

    private Button MakeRow(SpellEntry sp, int i)
    {
        var b = HudButton.Make(ButtonKind.Row, "", HudTheme.TextLarge);
        b.CustomMinimumSize = new Vector2(0, RowHeight);
        b.FocusMode = Control.FocusModeEnum.None; // the cursor is ours, not Godot focus
        b.MouseFilter = Control.MouseFilterEnum.Pass; // a touch drag still scrolls the list
        b.Pressed += () => Activate(i);
        var h = new HBoxContainer { MouseFilter = Control.MouseFilterEnum.Ignore };
        h.AddThemeConstantOverride("separation", HudTheme.SpaceM);
        h.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
        h.OffsetLeft = HudButton.RowInset;
        h.OffsetRight = -HudButton.RowInset;
        b.AddChild(h);

        var cap = HudButton.Keycap(sp.Letter, HudTheme.BronzeMid, 1, inline: true);
        cap.SizeFlagsVertical = Control.SizeFlags.ShrinkCenter;
        var capBox = new CenterContainer { CustomMinimumSize = new Vector2(ItemsView.CapColumn, 0), MouseFilter = Control.MouseFilterEnum.Ignore, Visible = HudButton.KeysShown };
        capBox.AddChild(cap);
        h.AddChild(capBox);

        var star = HudText.Glyph("✦", HudTheme.GlyphRow, HudTheme.SchoolColor(sp.School));
        star.CustomMinimumSize = new Vector2(ItemsView.GlyphColumn, 0);
        star.HorizontalAlignment = HorizontalAlignment.Center;
        star.VerticalAlignment = VerticalAlignment.Center;
        h.AddChild(star);

        var name = Column(SpellsList.RowName(sp), 0, HorizontalAlignment.Left, expand: true, TextRole.Row);
        name.Name = "Name";
        h.AddChild(name);
        h.AddChild(Column(sp.Level.ToString(), LevelWidth, HorizontalAlignment.Center, role: TextRole.Row));
        h.AddChild(Column(ItemsList.Capitalise(sp.School), SchoolWidth, HorizontalAlignment.Left, role: TextRole.Row));
        var fail = Column($"{sp.Fail}%", FailWidth, HorizontalAlignment.Right, role: TextRole.Row);
        fail.Name = "Fail";
        fail.AddThemeColorOverride("font_color", FailColor(sp.Fail));
        h.AddChild(fail);
        h.AddChild(ItemsView.StarMark(_ask == null && Stars?.IsStarred(sp) == true));
        return b;
    }

    /// <summary>A sure spell reads plain; a chancy one in amber, a likely failure in red.</summary>
    public static Color FailColor(int fail) => fail switch
    {
        <= 10 => HudTheme.ParchmentText,
        < 50 => HudTheme.WarnAmber,
        _ => HudTheme.DangerRed,
    };

    /// <summary>
    /// The selected row has the selected mark, and the keys' cursor too unless a click or a touch came
    /// last (as the Items view's rows); prompt mode: the cursor only.
    /// </summary>
    private void ShowRows()
    {
        bool keysHere = !HudButton.PointerLast();
        for (int r = 0; r < _rows.Count; r++)
        {
            bool on = r == _cursor;
            if (_ask != null)
                HudButton.SetCursor(_rows[r], on); // the keys' place, not "picked" (as the Items view's prompt mode)
            else
            {
                HudButton.SetSelected(_rows[r], on);
                if (on && keysHere)
                    HudButton.SetCursor(_rows[r], true);
            }
            if (_rows[r].FindChild("Name", true, false) is Label n)
                n.AddThemeColorOverride("font_color", on ? HudTheme.HoverGold : HudTheme.ParchmentText);
        }
    }

    private void Select(int i)
    {
        _cursor = i;
        ShowRows();
        if (i < _rows.Count)
            Callable.From(() =>
            {
                if (i < _rows.Count && IsInstanceValid(_rows[i]))
                    _scroll.EnsureControlVisible(_rows[i]);
            }).CallDeferred();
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
        _infoFail.AddThemeColorOverride("font_color", FailColor(sp.Fail));
        _infoRetention.Text = sp.Retention is { Length: > 0 } r ? $"Remembered: {r}" : "";
        _infoRetention.Visible = _infoRetention.Text != "";
        ItemsView.ShowStar(_star, Stars?.IsStarred(sp) == true);
    }

    private void ShowKeys()
    {
        bool pad = HudButton.PadKeys();
        HudButton.SetKey(_cancel, pad ? "Ⓑ" : "Esc");
        HudButton.SetKey(_cast, pad ? "Ⓐ" : "Enter");
        if (_ask == null && _cursor < _lines.Count)
            ItemsView.ShowStar(_star, Stars?.IsStarred(_lines[_cursor]) == true);
        if (_ask != null)
            HudText.SetKeyHint(_hint, pad ? "{Ⓐ} casts  ·  {Ⓑ} cancels" : "A {letter} or {Enter} casts  ·  {Esc} cancels");
        else if (_lines.Count == 0)
            HudText.SetKeyHint(_hint, pad ? "{LB/RB}: view  ·  {Ⓑ} back to the game" : "{Tab}: next view  ·  {Esc}: back to the game");
        else
            HudText.SetKeyHint(_hint, pad
                ? "{Ⓐ} casts  ·  {Ⓨ} star  ·  {LB/RB}: view  ·  {Ⓑ} back to the game"
                : "Type a {letter} or {↑↓} to select  ·  {Enter} casts  ·  {*}: star  ·  {Tab}: next view  ·  {Esc}: back to the game");
    }

    private void Layout()
    {
        var vp = _root.GetViewportRect().Size;
        var r = ViewTabs.ViewRect(vp);
        if (_ask != null)
            r = new Rect2(r.Position.X, HudTheme.Edge, r.Size.X, r.End.Y - HudTheme.Edge); // no tabs while the Core asks
        ViewTabs.FitPanel(_panel, r, _scroll, _lines.Count > 0 ? ListWidth() : 0); // wider when the names need it
    }

    /// <summary>The width the rows need to show their longest name whole, at least ItemsView.MinListWidth.</summary>
    private float ListWidth()
    {
        int px = HudText.Size(TextRole.Row);
        float name = _lines.Count == 0 ? 0 : _lines.Max(sp => HudButton.SerifFont.GetStringSize(SpellsList.RowName(sp), HorizontalAlignment.Left, -1, px).X);
        float cols = ItemsView.CapColumn + ItemsView.GlyphColumn + name + LevelWidth + SchoolWidth + FailWidth + ItemsView.BadgeSize + 6 * HudTheme.SpaceM;
        return Mathf.Max(ItemsView.MinListWidth, 2 * HudButton.RowInset + cols + HudTheme.SpaceM + 1); // + room for the scroll bar
    }
}
