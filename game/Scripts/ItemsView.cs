using System.Collections.Generic;
using System.Linq;
using Godot;
using Godot.Collections;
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
    public const float InfoWidth = 320;
    public const float RowHeight = HudTheme.ButtonLarge;
    public const float BadgeSize = 14; // a badge icon's size (design system: icons at 14 or 22)
    private const float BucWidth = 64;  // the BUC column, wide enough for UNCURSED at TextSmall
    /// <summary>A row's letter keycap column, centred (Items, Spells, Favourites); none when keys are hidden.</summary>
    public static float CapColumn => HudButton.KeysShown ? HudButton.KeycapHeight + 6 : 0;
    public const float GlyphColumn = HudTheme.GlyphRow + 4;    // a row's glyph or school star (Spells, Favourites)
    private const float IconSize = 22;                          // a row's class icon (design system: icons at 14 or 22)
    public const float MinListWidth = 400;                     // the rows' column when the names are short

    /// <summary>A verb picked (normal mode): Main closes the view and sends it.</summary>
    public event System.Action<Dictionary>? VerbChosen;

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
    private readonly VBoxContainer _classes;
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
    private readonly List<Button> _verbs = new();
    private readonly List<Dictionary> _verbEntries = new();
    private readonly List<string> _verbKeys = new(); // each verb's keycap ("" without one)
    private int _cursor;
    private int _verb = -1; // the verb the keys/pad are on, -1 while they're on the rows
    private bool _onClasses; // the keys/pad are on the class tabs (← from the rows), not the rows
    private ItemQuestion? _ask;

    public ItemsView()
    {
        Layer = 6; // with the full-screen views, under getpos, text input and history
        Visible = false;
        _root = new Control { MouseFilter = Control.MouseFilterEnum.Stop };
        _root.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
        AddChild(_root);
        _root.AddChild(HudTheme.Blur()); // the world blurred, as behind the Hub: Hub → a view doesn't jump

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

        _classes = new VBoxContainer { CustomMinimumSize = new Vector2(ClassWidth, 0) };
        _classes.AddThemeConstantOverride("separation", HudTheme.RowGap);
        body.AddChild(_classes);
        body.AddChild(HudTheme.Divider(vertical: true));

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
        _infoPane = new VBoxContainer { CustomMinimumSize = new Vector2(InfoWidth, 0) };
        _infoPane.AddThemeConstantOverride("separation", HudTheme.SpaceS);
        body.AddChild(_infoPane);
        _infoName = HudText.Make(TextRole.Subtitle);
        _infoName.AutowrapMode = TextServer.AutowrapMode.WordSmart;
        _infoName.CustomMinimumSize = new Vector2(InfoWidth, 0);
        _infoPane.AddChild(_infoName);
        _infoBuc = HudText.Make(TextRole.Body);
        _infoPane.AddChild(_infoBuc);
        _infoWorn = HudText.Make(TextRole.Body);
        _infoPane.AddChild(_infoWorn);
        _star = StarButton(ToggleStar);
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

    /// <summary>The pack, from a Snapshot that carries it; the open view follows.</summary>
    public void Apply(IReadOnlyList<InventoryItem> pack)
    {
        _pack = pack;
        if (Visible)
            Build(keep: true);
    }

    /// <summary>Opens on the All tab (or the one last used), its first row selected.</summary>
    public void Open()
    {
        _ask = null;
        _cursor = 0;
        _verb = -1;
        _onClasses = false;
        Visible = true;
        Build(keep: false);
        Layout();
    }

    /// <summary>The Core asks for one pack item: opens in prompt mode on All, the offered items first.</summary>
    public void Ask(ItemQuestion q, IReadOnlyList<InventoryItem> pack)
    {
        _pack = pack;
        _ask = q;
        _class = ItemClassTab.All;
        _cursor = 0;
        _verb = -1;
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

    public void Close()
    {
        Visible = false;
        _verb = -1;
        _onClasses = false;
    }

    // ── state, for Main and tests ────────────────────────────────────────────

    public ItemClassTab Class() => _class;
    public IReadOnlyList<ItemClassTab> Classes() => _classTabs;

    /// <summary>The middle list's letters, top to bottom (extras first in prompt mode).</summary>
    public string[] RowLetters() => _lines.Select(l => l.Letter).ToArray();

    /// <summary>Whether a row is lit (dimmed: the Core didn't offer it).</summary>
    public bool RowLit(string letter) => _lines.FirstOrDefault(l => l.Letter == letter)?.Lit ?? false;

    public string SelectedLetter() => _cursor < _lines.Count ? _lines[_cursor].Letter : "";

    public string Title() => _title.Text;

    /// <summary>The selected item's verbs, in order ([] in prompt mode).</summary>
    public string[] VerbLabels() => _verbEntries.Select(v => v["label"].AsString()).ToArray();

    public bool VerbsFocused() => _verb >= 0;

    /// <summary>Whether the keys/pad are on the class tabs.</summary>
    public bool ClassesFocused() => _onClasses;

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
        int i = _lines.FindIndex(l => l.Letter == letter);
        if (i < 0 && _class != ItemClassTab.All && _pack.Any(p => p.Letter == letter))
        {
            _class = ItemClassTab.All;
            Build(keep: false);
            i = _lines.FindIndex(l => l.Letter == letter);
        }
        if (i < 0)
            return false;
        _verb = -1;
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
        ItemMenuPick? pick = line.Extra is { } x ? new ItemMenuPick(x.Index, false) : _ask.Answer(line.Letter);
        if (pick == null)
            return;
        Answered?.Invoke(line.Letter, pick);
    }

    public void ActivateLetter(string letter)
    {
        int i = _lines.FindIndex(l => l.Letter == letter);
        if (i < 0 && _class != ItemClassTab.All && _pack.Any(p => p.Letter == letter))
        {
            _class = ItemClassTab.All;
            Build(keep: false);
            i = _lines.FindIndex(l => l.Letter == letter);
        }
        if (i >= 0)
            Activate(i);
    }

    /// <summary>Picks verb i of the selected item: its keys go out through VerbChosen.</summary>
    public void PickVerb(int i)
    {
        if (i < 0 || i >= _verbEntries.Count)
            return;
        VerbChosen?.Invoke(_verbEntries[i]);
    }

    /// <summary>Pad Y, `*`, the Star button: the selected item into Favourites, or out.</summary>
    public void ToggleStar()
    {
        if (_ask != null || Stars == null || (_cursor < _lines.Count ? _lines[_cursor].Item : null) is not { } it)
            return;
        Stars.Toggle(it);
        Build(keep: true);
    }

    /// <summary>LT/RT, `[` / `]`: the previous or next class tab, wrapping.</summary>
    public void StepClass(int step)
    {
        int at = Mathf.Max(0, _classTabs.ToList().IndexOf(_class));
        SetClass(_classTabs[Mathf.PosMod(at + System.Math.Sign(step), _classTabs.Count)]);
    }

    public void SetClass(ItemClassTab t)
    {
        if (!_classTabs.Contains(t))
            return;
        _class = t;
        _cursor = 0;
        _verb = -1;
        Build(keep: false);
    }

    /// <summary>
    /// The D-pad, stick or arrows over three columns: the class tabs ← the rows → the verbs. Up/down walk the
    /// rows or verbs; on the tabs they open the class above or below at once (no wrap).
    /// </summary>
    public void Move(int dx, int dy)
    {
        if (_onClasses)
        {
            if (dx > 0)
                LeaveClasses();
            else if (dy != 0)
            {
                int at = Mathf.Max(0, _classTabs.ToList().IndexOf(_class));
                int to = Mathf.Clamp(at + System.Math.Sign(dy), 0, _classTabs.Count - 1);
                if (to != at)
                    SetClass(_classTabs[to]);
            }
            return;
        }
        if (dx < 0 && _verb < 0 && _ask == null && _classTabs.Count > 1)
        {
            _onClasses = true;
            ShowClassTabs();
        }
        else if (dx > 0 && _verb < 0 && _ask == null && _verbs.Count > 0)
            FocusVerbs();
        else if (dx < 0 && _verb >= 0)
            LeaveVerbs();
        else if (dy != 0 && _verb >= 0)
        {
            _verb = Mathf.Clamp(_verb + dy, 0, _verbs.Count - 1);
            ShowVerbCursor();
        }
        else if (dy != 0)
            Select(Mathf.Clamp(_cursor + dy, 0, Mathf.Max(0, _lines.Count - 1)));
    }

    /// <summary>The keys/pad leave the class tabs for the rows.</summary>
    private void LeaveClasses()
    {
        _onClasses = false;
        ShowClassTabs();
    }

    /// <summary>The open tab selected (the Hub's mark); the keys' cursor over it while they're on the tabs.</summary>
    private void ShowClassTabs()
    {
        for (int i = 0; i < _classes.GetChildCount() && i < _classTabs.Count; i++)
        {
            var b = _classes.GetChild<Button>(i);
            bool open = _classTabs[i] == _class;
            HudButton.SetCursor(b, false);
            HudButton.SetSelected(b, open);
            if (_onClasses && open)
                HudButton.SetCursor(b, true);
        }
        ShowRows();
    }

    /// <summary>The tab of a class (for tests).</summary>
    public Button ClassTab(ItemClassTab c) => _classes.GetChild<Button>(_classTabs.ToList().IndexOf(c));

    /// <summary>Enter / A: on a row, into its verbs (prompt mode: answers); on a verb, picks it; on the tabs, back to the rows.</summary>
    public void Accept()
    {
        if (_onClasses)
            LeaveClasses();
        else if (_ask != null)
            Activate(_cursor);
        else if (_verb >= 0)
            PickVerb(_verb);
        else if (_verbs.Count > 0)
            FocusVerbs();
    }

    /// <summary>Esc / B: out of the verbs first; then cancels the question, or closes the view.</summary>
    public void Back()
    {
        if (_onClasses)
            LeaveClasses();
        else if (_verb >= 0)
            LeaveVerbs();
        else if (_ask != null)
            AskCancelled?.Invoke();
        else
            Close();
    }

    /// <summary>A key while the view is open (Tab, Shift-Tab are Main's: they change views).</summary>
    public void Key(InputEventKey k)
    {
        switch (k.Keycode)
        {
            case Godot.Key.Up: Move(0, -1); return;
            case Godot.Key.Down: Move(0, 1); return;
            case Godot.Key.Left: Move(-1, 0); return;
            case Godot.Key.Right: Move(1, 0); return;
            case Godot.Key.Pageup: Move(0, -8); return;
            case Godot.Key.Pagedown: Move(0, 8); return;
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
        if (k.Unicode <= 32 || k.Unicode >= 127)
            return;
        string letter = ((char)k.Unicode).ToString();
        if (_ask == null && _verbKeys.IndexOf(letter) is int v and >= 0)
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

        foreach (Node c in _classes.GetChildren())
        {
            _classes.RemoveChild(c);
            c.QueueFree();
        }
        foreach (var t in _classTabs)
        {
            var tab = t;
            var b = HudButton.Make(ButtonKind.Row, ClassName(t));
            HudButton.TabFace(b);
            b.Alignment = HorizontalAlignment.Left;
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

        _title.Text = _ask?.Title ?? (_class == ItemClassTab.All ? "Items" : ClassName(_class));
        _cancel.Visible = _ask != null;
        _infoPane.Visible = _ask == null && !empty;
        _infoDivider.Visible = _infoPane.Visible;

        int at = keepLetter != "" ? _lines.FindIndex(l => l.Letter == keepLetter) : -1;
        if (at < 0 && !keep && _ask != null)
            at = _lines.FindIndex(l => l.Item != null && l.Lit); // not on an extra: Enter at once mustn't answer "bare hands"
        Select(at >= 0 ? at : Mathf.Clamp(_cursor, 0, Mathf.Max(0, _lines.Count - 1)));
        ShowKeys();
        Layout();
    }

    private static string ClassName(ItemClassTab t) => t.ToString();

    private Button MakeRow(Line line, int i)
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

        var cap = HudButton.Keycap(line.Letter, HudTheme.BronzeMid, 1, inline: true);
        cap.SizeFlagsVertical = Control.SizeFlags.ShrinkCenter;
        var capBox = new CenterContainer { CustomMinimumSize = new Vector2(CapColumn, 0), MouseFilter = Control.MouseFilterEnum.Ignore, Visible = HudButton.KeysShown };
        capBox.AddChild(cap);
        h.AddChild(capBox);

        var it = line.Item;
        h.AddChild(RowIcon(it));

        var name = HudText.Make(TextRole.Row);
        name.Name = "Name";
        name.Text = it != null ? ItemsList.RowName(it) : ExtraLabel(line.Extra!.Text);
        name.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
        name.VerticalAlignment = VerticalAlignment.Center;
        name.ClipText = true;
        name.TextOverrunBehavior = TextServer.OverrunBehavior.TrimEllipsis;
        h.AddChild(name);

        if (it != null)
        {
            string mark = BucMark(it.Buc);
            if (mark.Length > 0)
            {
                var buc = HudText.Make(TextRole.Caption, mark, ItemText.BucTextColor(it.Buc));
                buc.CustomMinimumSize = new Vector2(BucWidth, 0);
                buc.HorizontalAlignment = HorizontalAlignment.Right;
                buc.VerticalAlignment = VerticalAlignment.Center;
                h.AddChild(buc);
            }
            if (Stars?.IsStarred(it) == true)
                h.AddChild(StarMark(true));
        }
        if (!line.Lit)
        {
            b.Modulate = new Color(1, 1, 1, HudTheme.FadedAlpha);
            if (_ask != null && line.Item != null && _ask.Answer(line.Letter) == null)
                b.MouseDefaultCursorShape = Control.CursorShape.Arrow; // no "list everything": it can't be the answer
        }
        return b;
    }

    /// <summary>
    /// A row's class icon (ItemText.RowIcon), gold while worn or wielded and quiet in the pack; the
    /// glyph where its class has none (Other), nothing on an extra answer.
    /// </summary>
    private static Control RowIcon(InventoryItem? it)
    {
        var box = new CenterContainer { Name = "Glyph", CustomMinimumSize = new Vector2(IconSize + 4, 0), MouseFilter = Control.MouseFilterEnum.Ignore };
        if (it == null)
            return box;
        var tint = it.Slot != "" ? HudTheme.GoldAccent : HudTheme.MutedSepia;
        if (HudTheme.MakeIconRect(ItemText.RowIcon(it), new Vector2(IconSize, IconSize), tint) is { } icon)
            box.AddChild(icon);
        else
            box.AddChild(HudText.Glyph(it.GlyphCh, HudTheme.GlyphRow, NetHackPalette.At(it.GlyphColor)));
        return box;
    }

    /// <summary>The width the rows need to show their longest name whole, at least MinListWidth.</summary>
    private float ListWidth()
    {
        int px = HudText.Size(TextRole.Row);
        float name = 0;
        foreach (var l in _lines)
        {
            string text = l.Item != null ? ItemsList.RowName(l.Item) : ExtraLabel(l.Extra!.Text);
            name = Mathf.Max(name, HudButton.SerifFont.GetStringSize(text, HorizontalAlignment.Left, -1, px).X);
        }
        float cols = CapColumn + IconSize + 4 + name + BucWidth + BadgeSize + 4 * HudTheme.SpaceM;
        return Mathf.Max(MinListWidth, 2 * HudButton.RowInset + cols + HudTheme.SpaceM + 1); // + room for the scroll bar
    }

    /// <summary>BUC as a quiet word in its colour; unknown shows nothing.</summary>
    private static string BucMark(string buc) => buc switch
    {
        "blessed" => "BLESSED",
        "uncursed" => "UNCURSED",
        "cursed" => "CURSED",
        _ => "",
    };

    /// <summary>"your bare hands (wielded)" → "Bare hands (wielded)", "(list everything)" → "List everything".</summary>
    private static string ExtraLabel(string text)
    {
        string t = text.Trim();
        if (t.StartsWith('(') && t.EndsWith(')'))
            t = t[1..^1];
        if (t.StartsWith("your ", System.StringComparison.Ordinal))
            t = t[5..];
        return ItemsList.Capitalise(t);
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

    /// <summary>
    /// The selected row has the selected mark, and the keys' cursor too while the keys are on the rows
    /// (not on the class tabs or the verbs, and not after a click or a touch); prompt mode: the cursor only.
    /// </summary>
    private void ShowRows()
    {
        bool keysHere = !_onClasses && _verb < 0 && !HudButton.PointerLast();
        for (int r = 0; r < _rows.Count; r++)
        {
            bool on = r == _cursor;
            if (_ask != null)
                HudButton.SetCursor(_rows[r], on); // the keys' place, not "picked" (as MenuOverlay's cursor)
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

    private void ShowInfo()
    {
        foreach (Node c in _verbBox.GetChildren())
        {
            _verbBox.RemoveChild(c);
            c.QueueFree();
        }
        _verbs.Clear();
        _verbEntries.Clear();
        _verbKeys.Clear();
        var it = _cursor < _lines.Count ? _lines[_cursor].Item : null;
        _infoPane.Modulate = it == null ? Colors.Transparent : Colors.White;
        if (it == null || _ask != null)
            return;
        _infoName.Text = ItemsList.RowName(it); // what it's worn as goes on its own line
        _infoBuc.Text = it.Buc == "" ? "BUC unknown" : ItemsList.Capitalise(it.Buc);
        _infoBuc.AddThemeColorOverride("font_color", ItemText.BucTextColor(it.Buc));
        string worn = ItemsList.WornAs(it);
        _infoWorn.Text = worn;
        _infoWorn.Visible = worn != "";
        ShowStar(_star, Stars?.IsStarred(it) == true);
        foreach (var entry in ItemVerbs.ForItem(it))
        {
            var d = ItemText.ToEntryDict(entry);
            int idx = _verbEntries.Count;
            _verbEntries.Add(d);
            var b = HudButton.Make(ButtonKind.Row, entry.Label, HudTheme.TextLarge);
            b.Alignment = HorizontalAlignment.Left;
            b.FocusMode = Control.FocusModeEnum.None;
            string key = entry.Keys is { Length: > 0 } keys && keys[0] > 32 && keys[0] < 127 ? ((char)keys[0]).ToString() : "";
            _verbKeys.Add(key);
            if (key != "")
                HudButton.SetKey(b, key);
            b.Pressed += () => PickVerb(idx);
            _verbBox.AddChild(b);
            _verbs.Add(b);
        }
        if (_verb >= _verbs.Count)
            _verb = -1;
        ShowVerbCursor();
    }

    private void FocusVerbs()
    {
        _verb = 0;
        ShowRows();
        ShowVerbCursor();
        ShowKeys();
    }

    private void LeaveVerbs()
    {
        _verb = -1;
        ShowRows();
        ShowVerbCursor();
        ShowKeys();
    }

    private void ShowVerbCursor()
    {
        for (int i = 0; i < _verbs.Count; i++)
            HudButton.SetCursor(_verbs[i], i == _verb);
    }

    /// <summary>The info pane's Star button: Star, or Unstar when the row is in Favourites.</summary>
    public static Button StarButton(System.Action toggle)
    {
        var b = HudButton.Make(ButtonKind.Secondary, "Star", HudTheme.TextLarge);
        b.Name = "Star";
        b.SizeFlagsHorizontal = Control.SizeFlags.ShrinkBegin;
        b.FocusMode = Control.FocusModeEnum.None;
        b.Pressed += toggle;
        return b;
    }

    public static void ShowStar(Button b, bool starred)
    {
        b.Text = starred ? "Unstar" : "Star";
        HudButton.SetKey(b, HudButton.PadKeys() ? "Ⓨ" : "*");
    }

    /// <summary>A row's star column: the gold star when it is in Favourites, empty room otherwise.</summary>
    public static Control StarMark(bool starred)
    {
        var box = new CenterContainer { Name = "Star", CustomMinimumSize = new Vector2(BadgeSize, 0), MouseFilter = Control.MouseFilterEnum.Ignore };
        if (HudTheme.MakeIconRect("badge_star", new Vector2(BadgeSize, BadgeSize), HudTheme.GoldAccent) is { } icon)
            box.AddChild(icon);
        box.Modulate = starred ? Colors.White : Colors.Transparent; // keeps its room: the columns stay lined up
        return box;
    }

    private void ShowKeys()
    {
        bool pad = HudButton.PadKeys();
        HudButton.SetKey(_cancel, pad ? "Ⓑ" : "Esc");
        if (_ask == null && _cursor < _lines.Count && _lines[_cursor].Item is { } starIt)
            ShowStar(_star, Stars?.IsStarred(starIt) == true);
        string hint;
        if (_ask != null)
            hint = pad
                ? "{Ⓐ} answers  ·  {LT/RT}: class  ·  {Ⓑ} cancels"
                : "A {letter} or {Enter} answers  ·  {[ ]}: class  ·  {Esc} cancels";
        else if (_verb >= 0)
            hint = pad ? "{Ⓐ} does it  ·  {Ⓑ} back to the items" : "{Enter} does it  ·  {←} or {Esc}: back to the items";
        else
            hint = pad
                ? "{Ⓐ} verbs  ·  {Ⓨ} star  ·  {LT/RT}: class  ·  {LB/RB}: view  ·  {Ⓑ} back to the game"
                : "Type a {letter} or {↑↓} to select  ·  {Enter}: verbs  ·  {*}: star  ·  {←} or {[ ]}: class  ·  {Tab}: next view  ·  {Esc}: back to the game";
        HudText.SetKeyHint(_hint, hint);
    }

    private void Layout()
    {
        var vp = _root.GetViewportRect().Size;
        var r = ViewTabs.ViewRect(vp);
        if (_ask != null)
            r = new Rect2(r.Position.X, HudTheme.Edge, r.Size.X, r.End.Y - HudTheme.Edge); // no tabs while the Core asks
        ViewTabs.FitPanel(_panel, r, _scroll, ListWidth()); // wider when the names need it
    }
}
