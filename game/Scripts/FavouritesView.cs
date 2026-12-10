using System.Collections.Generic;
using System.Linq;
using Godot;
using Godot.Collections;
using NetHack3D.Core;

namespace NetHack3D;

/// <summary>
/// Favourites: a popover under the ★ button (top left) with the starred items, then the starred spells, as rows
/// (letter keycap, glyph or school star, name). Picking an item row shows its verbs in the popover (the
/// Context list's ItemVerbs); picking a spell row casts it. Either goes out through Chosen; Main closes
/// the popover first. Typing a letter picks its row (a letter held by an item and a spell moves the
/// cursor between them; Enter picks). Esc / B goes back from the verbs, then closes.
/// Opens with pad D-pad ↑ on the map, the ★ button, or `~` / F1. Sends nothing to the Core until a pick.
/// </summary>
public partial class FavouritesView : CanvasLayer
{
    public const float Width = 300;

    /// <summary>An item's verb or a spell's Cast, as the dictionary Main.OnItemVerb takes.</summary>
    public event System.Action<Dictionary>? Chosen;

    private readonly Control _root;
    private readonly PanelContainer _panel;
    private readonly Label _title;
    private readonly VBoxContainer _list;
    private readonly Label _empty;
    private readonly Button _back;
    private readonly RichTextLabel _hint;

    private Favourites? _store;
    private IReadOnlyList<InventoryItem> _pack = System.Array.Empty<InventoryItem>();
    private IReadOnlyList<SpellEntry> _spells = System.Array.Empty<SpellEntry>();
    private readonly List<Favourite> _rows = new();
    private readonly List<Button> _buttons = new();
    private readonly List<Dictionary> _verbs = new();
    private readonly List<string> _verbKeys = new();
    private InventoryItem? _item; // the item whose verbs show, or null on the list
    private int _cursor;

    /// <summary>The Hero's Pw now: a spell row costing more shows its Pw in red.</summary>
    public System.Func<int> Pw { get; set; } = () => int.MaxValue;

    /// <summary>Where the ★ button is now (global): the popover sits under it, also after a resize.</summary>
    public System.Func<Rect2> Anchor { get; set; } = () => new Rect2();

    public FavouritesView()
    {
        Layer = 5; // over the HUD, under the full-screen views
        Visible = false;
        _root = new Control { MouseFilter = Control.MouseFilterEnum.Stop }; // a click beside the popover closes it
        _root.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
        _root.GuiInput += e =>
        {
            if (e is InputEventMouseButton { Pressed: true } or InputEventScreenTouch { Pressed: true })
                Close();
        };
        AddChild(_root);

        _panel = new PanelContainer { Name = "Panel" };
        HudTheme.ApplyPopoverFrame(_panel, hasButtons: true); // its rows and Back are buttons: PanelPad
        _root.AddChild(_panel);
        // The title over its rows (HeadingGap), then the footer (Back, the hint) SectionGap below, as a dialog's.
        var col = new VBoxContainer { CustomMinimumSize = new Vector2(Width, 0) };
        col.AddThemeConstantOverride("separation", HudTheme.SectionGap);
        _panel.AddChild(col);
        var body = new VBoxContainer();
        body.AddThemeConstantOverride("separation", HudTheme.HeadingGap);
        col.AddChild(body);
        _title = HudText.Make(TextRole.Heading);
        _title.AutowrapMode = TextServer.AutowrapMode.WordSmart;
        body.AddChild(_title);
        _list = new VBoxContainer();
        _list.AddThemeConstantOverride("separation", HudTheme.RowGap);
        body.AddChild(_list);
        _empty = HudText.Make(TextRole.Body);
        _empty.AutowrapMode = TextServer.AutowrapMode.WordSmart;
        body.AddChild(_empty);
        var footer = new VBoxContainer();
        footer.AddThemeConstantOverride("separation", HudTheme.SpaceM);
        col.AddChild(footer);
        _back = HudButton.Make(ButtonKind.Secondary, "Back", HudTheme.TextBody); // the verbs' way back, for touch and mouse too
        _back.Name = "Back";
        _back.SizeFlagsHorizontal = Control.SizeFlags.ShrinkBegin;
        _back.FocusMode = Control.FocusModeEnum.None;
        _back.Pressed += Back;
        footer.AddChild(_back);
        _hint = HudText.KeyHint(centre: false); // left, as a dialog's footer hint
        _hint.AutowrapMode = TextServer.AutowrapMode.WordSmart;
        footer.AddChild(_hint);
    }

    public override void _EnterTree() => HudButton.PadKeysChanged += ShowKeys;

    public override void _Ready() => GetViewport().SizeChanged += () => Callable.From(Place).CallDeferred();

    public override void _ExitTree() => HudButton.PadKeysChanged -= ShowKeys;

    public bool IsOpen() => Visible;

    /// <summary>Opens on the list, under the ★ button (Anchor).</summary>
    public void Open(Favourites store, IReadOnlyList<InventoryItem> pack, IReadOnlyList<SpellEntry> spells)
    {
        _store = store;
        _pack = pack;
        _spells = spells;
        _item = null;
        _cursor = 0;
        Visible = true;
        Build();
    }

    /// <summary>A Snapshot changed the pack or the spells: the open list follows (the verbs go back to it if their item went).</summary>
    public void Apply(IReadOnlyList<InventoryItem> pack, IReadOnlyList<SpellEntry> spells)
    {
        _pack = pack;
        _spells = spells;
        if (!Visible)
            return;
        if (_item != null)
            _item = pack.FirstOrDefault(p => p.Letter == _item.Letter && p.Glyph == _item.Glyph);
        Build();
    }

    public void Close()
    {
        Visible = false;
        _item = null;
    }

    // ── state, for Main and tests ────────────────────────────────────────────

    /// <summary>The list's rows as "item a" / "spell b", top to bottom ([] while the verbs show).</summary>
    /// <summary>A spell row's Pw cost and fail % as shown ("5 Pw", "12% fail"), for tests; empty for an item row.</summary>
    public (string Pw, string Fail) SpellFigures(int row) =>
        row < _buttons.Count && _buttons[row].FindChild("Pw", true, false) is Label pw && _buttons[row].FindChild("Fail", true, false) is Label fail
            ? (pw.Text, fail.Text) : ("", "");

    public string[] RowKeys() => _item != null ? System.Array.Empty<string>()
        : _rows.Select(r => (r.Item != null ? "item " : "spell ") + r.Letter).ToArray();

    /// <summary>The verbs on show, or [] on the list.</summary>
    public string[] VerbLabels() => _verbs.Select(v => v["label"].AsString()).ToArray();

    public string Title() => _title.Text;

    public string EmptyText() => _empty.Visible ? _empty.Text : "";

    public Rect2 PanelRect() => _panel.GetGlobalRect();

    public Button? Button(int i) => i >= 0 && i < _buttons.Count ? _buttons[i] : null;

    public Button BackButton => _back;

    // ── input ────────────────────────────────────────────────────────────────

    /// <summary>A click, tap, A or Enter on line i: an item shows its verbs, a spell casts, a verb goes out.</summary>
    public void Activate(int i)
    {
        if (_item != null)
        {
            if (i >= 0 && i < _verbs.Count)
                Chosen?.Invoke(_verbs[i]);
            return;
        }
        if (i < 0 || i >= _rows.Count)
            return;
        var row = _rows[i];
        if (row.Spell != null)
        {
            Chosen?.Invoke(ItemText.ToEntryDict(SpellsList.Cast(row.Spell)));
            return;
        }
        _item = row.Item;
        _cursor = 0;
        Build();
    }

    /// <summary>The D-pad, stick or arrows: up and down the lines.</summary>
    public void Move(int dy)
    {
        int n = _buttons.Count;
        if (dy == 0 || n == 0)
            return;
        _cursor = Mathf.Clamp(_cursor + dy, 0, n - 1);
        ShowCursor();
    }

    /// <summary>Esc / B: from the verbs back to the list; from the list, closes.</summary>
    public void Back()
    {
        if (_item != null)
        {
            string letter = _item.Letter;
            _item = null;
            Build();
            _cursor = Mathf.Max(0, _rows.FindIndex(r => r.Item?.Letter == letter));
            ShowCursor();
        }
        else
        {
            Close();
        }
    }

    public void Key(InputEventKey k)
    {
        switch (k.Keycode)
        {
            case Godot.Key.Up: Move(-1); return;
            case Godot.Key.Down: Move(1); return;
            case Godot.Key.Tab: Move(k.ShiftPressed ? -1 : 1); return; // as every popover (.scratch/keyboard-cursor)
            case Godot.Key.Enter or Godot.Key.KpEnter or Godot.Key.Space: Activate(_cursor); return;
            case Godot.Key.Escape: Back(); return;
            case Godot.Key.F1: Close(); return; // its own key closes it again
        }
        if (k.Unicode == '~')
        {
            Close();
            return;
        }
        if (k.Unicode <= 32 || k.Unicode >= 127)
            return;
        string letter = ((char)k.Unicode).ToString();
        if (_item != null)
        {
            if (_verbKeys.IndexOf(letter) is int v and >= 0)
                Activate(v);
            return;
        }
        var at = Enumerable.Range(0, _rows.Count).Where(i => _rows[i].Letter == letter).ToList();
        if (at.Count == 1)
            Activate(at[0]);
        else if (at.Count > 1)
        {
            // An item and a spell share the letter: the cursor goes to the next of them; Enter picks.
            int next = at.FirstOrDefault(i => i > _cursor, at[0]);
            _cursor = at.Contains(_cursor) ? next : at[0];
            ShowCursor();
        }
    }

    public void PadButton(JoyButton b)
    {
        switch (b)
        {
            case JoyButton.A: Activate(_cursor); break;
            case JoyButton.B: Back(); break;
        }
    }

    // ── building ─────────────────────────────────────────────────────────────

    private void Build()
    {
        foreach (Node c in _list.GetChildren())
        {
            _list.RemoveChild(c);
            c.QueueFree();
        }
        _buttons.Clear();
        _rows.Clear();
        _verbs.Clear();
        _verbKeys.Clear();
        if (_item != null)
        {
            _title.Text = ItemText.ShortName(_item.Name);
            foreach (var entry in ItemVerbs.ForItem(_item))
            {
                int idx = _verbs.Count;
                _verbs.Add(ItemText.ToEntryDict(entry));
                string key = entry.Keys is { Length: > 0 } keys && keys[0] > 32 && keys[0] < 127 ? ((char)keys[0]).ToString() : "";
                _verbKeys.Add(key);
                var b = Line(key, null, entry.Label); // lined up with the list's rows
                b.Pressed += () => Activate(idx);
                _list.AddChild(b);
                _buttons.Add(b);
            }
        }
        else
        {
            _title.Text = "Favourites";
            if (_store != null)
                _rows.AddRange(_store.Rows(_pack, _spells));
            for (int i = 0; i < _rows.Count; i++)
            {
                var b = MakeRow(_rows[i], i);
                _list.AddChild(b);
                _buttons.Add(b);
            }
        }
        _empty.Visible = _item == null && _rows.Count == 0;
        _list.Visible = !_empty.Visible;
        _back.Visible = _item != null;
        _cursor = Mathf.Clamp(_cursor, 0, Mathf.Max(0, _buttons.Count - 1));
        ShowCursor();
        ShowKeys();
        Callable.From(Place).CallDeferred(); // after the rows have their sizes
    }

    private Button MakeRow(Favourite f, int i)
    {
        var glyph = f.Item != null
            ? HudText.Glyph(f.Item.GlyphCh, HudTheme.GlyphRow, NetHackPalette.At(f.Item.GlyphColor))
            : HudText.Glyph("✦", HudTheme.GlyphRow, HudTheme.SchoolColor(f.Spell!.School));
        var b = Line(f.Letter, glyph, f.Item != null ? ItemsList.RowName(f.Item) : SpellsList.RowName(f.Spell!));
        if (f.Spell is SpellEntry sp)
        {
            var h = b.GetChild<HBoxContainer>(0);
            var pw = Column($"{sp.Pw} Pw", Fit("99 Pw"), sp.Pw > Pw() ? HudTheme.DangerRed : HudTheme.ParchmentText);
            pw.Name = "Pw";
            h.AddChild(pw);
            var fail = Column($"{sp.Fail}% fail", Fit("100% fail"), SpellsView.FailColor(sp.Fail)); // no header here: the word says what it is
            fail.Name = "Fail";
            h.AddChild(fail);
        }
        b.Pressed += () => Activate(i);
        return b;
    }

    /// <summary>A figure column's width: its widest text in the rows' font, so the rows line up and the name keeps its room.</summary>
    private static float Fit(string widest) =>
        Mathf.Ceil(HudButton.SerifFont.GetStringSize(widest, HorizontalAlignment.Left, -1, HudTheme.TextBody).X);

    /// <summary>A spell row's right-aligned figure (Pw cost, fail %), as the Spells view colours it.</summary>
    private static Label Column(string text, float width, Color color)
    {
        var l = HudText.Make(TextRole.ItemName, text);
        l.CustomMinimumSize = new Vector2(width, 0);
        l.HorizontalAlignment = HorizontalAlignment.Right;
        l.VerticalAlignment = VerticalAlignment.Center;
        l.AddThemeColorOverride("font_color", color);
        return l;
    }

    /// <summary>A line of the popover, row or verb: the key's cap, the glyph's column (empty for a verb), the words.</summary>
    private static Button Line(string key, Label? glyph, string text)
    {
        var b = HudButton.Make(ButtonKind.Row, "", HudTheme.TextBody);
        b.CustomMinimumSize = new Vector2(0, HudTheme.ButtonBody);
        b.FocusMode = Control.FocusModeEnum.None;
        var h = new HBoxContainer { MouseFilter = Control.MouseFilterEnum.Ignore };
        h.AddThemeConstantOverride("separation", HudTheme.SpaceM);
        h.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
        h.OffsetLeft = HudButton.RowInset;
        h.OffsetRight = -HudButton.RowInset;
        b.AddChild(h);

        var capBox = new CenterContainer { CustomMinimumSize = new Vector2(ItemsView.CapColumn, 0), MouseFilter = Control.MouseFilterEnum.Ignore };
        if (key != "")
        {
            var cap = HudButton.Keycap(key, HudTheme.BronzeMid, 1, inline: true);
            cap.SizeFlagsVertical = Control.SizeFlags.ShrinkCenter;
            capBox.AddChild(cap);
        }
        h.AddChild(capBox);

        glyph ??= HudText.Glyph("", HudTheme.GlyphRow, HudTheme.ParchmentText);
        glyph.CustomMinimumSize = new Vector2(ItemsView.GlyphColumn, 0);
        glyph.HorizontalAlignment = HorizontalAlignment.Center;
        glyph.VerticalAlignment = VerticalAlignment.Center;
        h.AddChild(glyph);

        var name = HudText.Make(TextRole.ItemName, text);
        name.Name = "Name";
        name.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
        name.VerticalAlignment = VerticalAlignment.Center;
        name.ClipText = true;
        name.TextOverrunBehavior = TextServer.OverrunBehavior.TrimEllipsis;
        h.AddChild(name);
        return b;
    }

    private void ShowCursor()
    {
        for (int i = 0; i < _buttons.Count; i++)
        {
            HudButton.SetCursor(_buttons[i], i == _cursor);
            if (_buttons[i].FindChild("Name", true, false) is Label n)
                n.AddThemeColorOverride("font_color", i == _cursor ? HudTheme.CursorGold : HudTheme.ParchmentText);
        }
    }

    private void ShowKeys()
    {
        bool pad = HudButton.PadKeys();
        HudButton.SetKey(_back, pad ? "Ⓑ" : "Esc");
        _empty.Text = pad ? "Star items in the Items view: Ⓨ" : "Star items with the Items view's Star button (*).";
        if (_item != null)
            HudText.SetKeyHint(_hint, pad ? "{Ⓐ} does it  ·  {Ⓑ} back" : "A verb's {key} or {Enter} does it  ·  {Esc}: back");
        else if (_rows.Count == 0)
            HudText.SetKeyHint(_hint, pad ? "{Ⓑ} closes" : "{Esc} closes");
        else
            HudText.SetKeyHint(_hint, pad ? "{Ⓐ} picks  ·  {Ⓑ} closes" : "A {letter} or {Enter} picks  ·  {Esc} closes");
    }

    /// <summary>TipGap under the ★ button (top left), its left edge on the button's, kept on screen.</summary>
    private void Place()
    {
        if (!Visible)
            return;
        _panel.ResetSize();
        var size = _panel.GetCombinedMinimumSize();
        var view = _root.GetViewportRect().Size;
        var anchor = Anchor();
        float x = Mathf.Clamp(anchor.Position.X, HudTheme.Edge, Mathf.Max(HudTheme.Edge, view.X - size.X - HudTheme.Edge));
        float y = Mathf.Clamp(anchor.End.Y + HudTheme.TipGap, HudTheme.Edge, Mathf.Max(HudTheme.Edge, view.Y - size.Y - HudTheme.Edge));
        _panel.Position = new Vector2(x, y);
        _panel.Size = size;
    }
}
