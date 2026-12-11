using System.Collections.Generic;
using Godot;
using Godot.Collections;
using NetHack3D.Bridge;
using NetHack3D.Core;

namespace NetHack3D;

/// <summary>
/// A Core menu over the 3D view: the Snapshot's "menu" as a list of lines,
/// or, when any line is an item (an item Menu), as a grid of item tiles
/// grouped under the Core's headings, in the Command ring's look.
/// Letter keys or a click/tap pick an item (one-pick menus answer at once,
/// many-pick menus toggle); Enter confirms, Esc cancels. The keys' and the pad's
/// cursor starts on the Primary (OK, Close; nowhere in a one-pick menu); Tab / Shift-Tab walk the
/// pickable lines then the footer, ↑↓ (a grid: the arrows) and the pad move it over the lines (MoveCursor);
/// Space and Ⓐ press what's under it (PressCursor; a line picks or toggles), Enter a footer button
/// or else the Primary (.scratch/keyboard-cursor/spec.md). The answer
/// goes back through `chosen` (line indexes) or `cancelled`.
/// </summary>
[GlobalClass]
public partial class MenuOverlay : CanvasLayer
{
    [Signal]
    public delegate void chosenEventHandler(int[] picks);

    [Signal]
    public delegate void cancelledEventHandler();

    public static readonly Vector2 TILE = new(232, ItemTile.Height);
    public const int TILE_GAP = HudTheme.TileGap;
    private const float PageStep = 0.8f; // of the list's height PgUp/PgDn scrolls
    private const float MinListWidth = 320; // a list menu's narrowest
    private const float MaxWidthShare = 0.9f; // of the screen's width, the widest a menu goes
    private const float MinScrollHeight = TILE_GAP + ItemTile.Height; // on the shortest screen, about one line or tile still shows

    private MenuHow? _how; // null while closed
    private IReadOnlyList<MenuLine> _items = System.Array.Empty<MenuLine>();
    private readonly Array<bool> _selected = new();
    private readonly Godot.Collections.Array _rows = new(); // per line: a Row button (pickable list line), a Label (heading, text), a tile (grid); null for skipped lines
    private int _cursor = -1; // the keys' or pad's line; -1 when the cursor is on the footer or nowhere
    private int _foot = -1; // the cursor on a footer button: 0 OK/Close, 1 Cancel; -1 on a line or nowhere

    private readonly List<Label?> _names = new(); // grid: each tile's name label; null elsewhere
    private readonly System.Collections.Generic.Dictionary<int, ShaderMaterial> _tileMats = new();
    private bool _grid;
    private int _cols = 1;
    private readonly List<List<int>> _groups = new(); // grid: the line indexes of each group's tiles, in order
    private Label _title = null!;
    private VBoxContainer _list = null!;
    private ScrollContainer _scroll = null!;
    private HBoxContainer _hint = null!;
    private Button _okButton = null!;     // a pick-any menu's answer; Close on a menu that only shows
    private Button _cancelButton = null!; // hidden on a menu that only shows
    private Control _root = null!;
    private PanelContainer _panel = null!;
    private float _content; // the lines' full height; the list scrolls when the screen has less room
    private float _builtWidth; // the screen's width the lines were laid out for
    private bool _relayoutPending; // a rebuild waits for the end of the frame (a window edge dragged sends many sizes)

    public override void _EnterTree()
    {
        HudButton.PadKeysChanged += Keys;
        HudButton.PadKeysChanged += ShowHint;
        HudButton.PointerUsed += HideCursor;
        GetViewport().SizeChanged += Relayout;
    }

    public override void _ExitTree()
    {
        GetViewport().SizeChanged -= Relayout;
        HudButton.PadKeysChanged -= Keys;
        HudButton.PadKeysChanged -= ShowHint;
        HudButton.PointerUsed -= HideCursor;
    }

    /// <summary>The footer buttons' keycaps, for the device in use.</summary>
    private void Keys()
    {
        if (_okButton == null || _cancelButton == null)
            return;
        bool pad = HudButton.PadKeys();
        HudButton.SetKey(_okButton, _how == MenuHow.None ? HudButton.BackKey() : (pad ? "Start" : "Enter"));
        HudButton.SetKey(_cancelButton, HudButton.BackKey());
    }

    /// <summary>
    /// The footer's hint, its keys in keycaps: the letters' range ("Click or press [a]–[c] to select",
    /// [.] all, [-] none in a pick-any menu), or the pad's Ⓐ.
    /// </summary>
    private void ShowHint()
    {
        if (_hint == null)
            return;
        bool pad = HudButton.PadKeys();
        string verb = _how == MenuHow.Any ? "select" : "pick";
        string text = "";
        if (_how is MenuHow.One or MenuHow.Any)
        {
            var letters = new List<string>();
            for (int i = 0; i < _items.Count; i++)
            {
                var it = _items[i];
                if (it.Selectable && it.Letter != "")
                    letters.Add(it.Letter);
            }
            string keys = letters.Count switch
            {
                0 => "",
                1 => $"{{{letters[0]}}}",
                _ => $"{{{letters[0]}}}–{{{letters[^1]}}}",
            };
            text = !HudButton.KeysShown ? $"Tap to {verb}"
                : pad ? $"{{Ⓐ}} {verb}s"
                : keys == "" ? $"Click to {verb}"
                : $"Click or press {keys} to {verb}";
            if (_how == MenuHow.Any && !pad && HudButton.KeysShown)
                text += "   {.} all   {-} none";
        }
        HudText.SetKeycapHint(_hint, text);
    }

    public override void _Ready()
    {
        Layer = HudLayers.Menu;
        _root = new Control { MouseFilter = Control.MouseFilterEnum.Stop }; // no clicks through to the Level
        _root.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
        AddChild(_root);

        var dim = HudTheme.Dim(HudTheme.DimDialog, stop: false);
        _root.AddChild(dim);

        var panel = _panel = new PanelContainer
        {
            GrowHorizontal = Control.GrowDirection.Both,
            GrowVertical = Control.GrowDirection.Both,
        };
        HudTheme.ApplyDialogFrame(panel);
        panel.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.Center);
        _root.AddChild(panel);

        var col = new VBoxContainer();
        col.AddThemeConstantOverride("separation", HudTheme.SectionGap);
        panel.AddChild(col);

        _title = new Label();
        HudText.Apply(_title, TextRole.Title);
        col.AddChild(_title);

        _scroll = new ScrollContainer
        {
            HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled,
        };
        col.AddChild(_scroll);

        _list = new VBoxContainer { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill }; // Rows span the list
        _list.AddThemeConstantOverride("separation", HudTheme.RowGap);
        _scroll.AddChild(_list);

        var footer = new HBoxContainer();
        footer.AddThemeConstantOverride("separation", HudTheme.SpaceXl);
        col.AddChild(footer);
        _hint = HudText.KeycapHint();
        _hint.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
        _hint.SizeFlagsVertical = Control.SizeFlags.ShrinkCenter;
        footer.AddChild(_hint);
        _cancelButton = HudButton.Make(ButtonKind.Secondary, "Cancel");
        _okButton = HudButton.Make(ButtonKind.Primary, "OK");
        foreach (var b in new[] { _okButton, _cancelButton }) // the Primary first, then the Secondary
        {
            b.FocusMode = Control.FocusModeEnum.None;
            footer.AddChild(b);
        }
        _cancelButton.Pressed += AnswerCancel;
        _okButton.Pressed += ConfirmInternal;

        _root.Hide();
    }

    /// <summary>
    /// <see cref="Apply(MenuData?)"/> for a Snapshot Dictionary in the Bridge's keys: GDScript's way in (the
    /// ux-reviewer's screenshot recipe shows a menu without a game).
    /// </summary>
    public void Apply(Dictionary snapshot) => Apply(SnapshotParser.Parse(snapshot).Menu);

    /// <summary>Show the Snapshot's menu, or close when it has none.</summary>
    public void Apply(MenuData? m)
    {
        if (m == null)
        {
            Close();
            return;
        }

        _how = m.How;
        _items = m.Items;
        _selected.Clear();
        foreach (var line in _items)
            _selected.Add(line.Selected);

        _title.Text = m.Prompt;
        _title.Visible = m.Prompt != "";
        _okButton.Text = _how == MenuHow.None ? "Close" : "OK";
        ShowHint();
        Keys();
        _okButton.Visible = _how != MenuHow.One;   // one pick answers at once
        _cancelButton.Visible = _how != MenuHow.None;

        Build();
        _scroll.ScrollVertical = 0;
        _foot = _okButton.Visible && !HudButton.PointerLast() ? 0 : -1; // on the Primary, unless the mouse was used last
        FrameFooter();
        _root.Show();
    }

    /// <summary>
    /// The window's size changed while the menu shows: a new height only fits the list again; a new width lays
    /// the lines out again (once, at the end of the frame), the marks, the cursor and the scroll kept.
    /// </summary>
    private void Relayout()
    {
        if (!IsOpen())
            return;
        Vector2 view = GetViewport().GetVisibleRect().Size;
        if (view.X == _builtWidth)
        {
            FitHeight(view);
            RestoreScrollLater(_scroll.ScrollVertical);
            return;
        }
        if (_relayoutPending)
            return;
        _relayoutPending = true;
        Callable.From(Rebuild).CallDeferred();
    }

    private void Rebuild()
    {
        _relayoutPending = false;
        if (!IsOpen())
            return;
        int cursor = _cursor;
        int scroll = _scroll.ScrollVertical;
        Build();
        if (cursor >= 0)
            SetCursor(cursor);
        RestoreScrollLater(scroll);
    }

    /// <summary>
    /// Rows just built or a list just resized have no layout until the containers sort: the scroll comes
    /// back, and the cursor's line into view, on the next frame.
    /// </summary>
    private void RestoreScrollLater(int scroll)
    {
        GetTree().Connect(SceneTree.SignalName.ProcessFrame, Callable.From(() =>
        {
            if (!IsOpen())
                return;
            _scroll.ScrollVertical = scroll;
            if (_cursor >= 0 && _rows[_cursor].AsGodotObject() is Control row && IsInstanceValid(row))
                _scroll.EnsureControlVisible(row);
        }), (uint)ConnectFlags.OneShot);
    }

    /// <summary>The lines as a list or a grid of tiles, for the screen's size; marks from _selected.</summary>
    private void Build()
    {
        HudTheme.Clear(_list);
        _rows.Clear();
        _names.Clear();
        _tileMats.Clear();
        _groups.Clear();
        _cursor = -1;

        _grid = false;
        _list.AddThemeConstantOverride("separation", HudTheme.RowGap);
        foreach (var line in _items)
        {
            if (line.IsObject)
            {
                _grid = true;
                break;
            }
        }

        Vector2 view = GetViewport().GetVisibleRect().Size;
        _builtWidth = view.X;
        if (_grid)
            BuildGrid(view);
        else
            BuildList(view);
        FitHeight(view);
    }

    /// <summary>
    /// The list as tall as its lines, but no taller than the screen leaves once the frame, the title and the
    /// footer have their room (the screen's rect, `HudTheme.ScreenRect`): past that it scrolls, the footer stays.
    /// </summary>
    private void FitHeight(Vector2 view)
    {
        _scroll.CustomMinimumSize = new Vector2(_scroll.CustomMinimumSize.X, 0);
        float chrome = _panel.GetCombinedMinimumSize().Y - _scroll.GetCombinedMinimumSize().Y;
        var screen = HudTheme.ScreenRect(view);
        float room = Mathf.Max(screen.Size.Y - chrome, MinScrollHeight);
        _scroll.CustomMinimumSize = new Vector2(_scroll.CustomMinimumSize.X, Mathf.Min(_content, room));
        _panel.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.Center); // shrink back round the new list, centred
        Vector2 shift = screen.GetCenter() - view / 2; // in the screen's rect: clear of a phone's camera cutout
        _panel.OffsetLeft += shift.X;
        _panel.OffsetRight += shift.X;
        _panel.OffsetTop += shift.Y;
        _panel.OffsetBottom += shift.Y;
    }

    /// <summary>
    /// A pickable line is a Row button (hover, the cursor frame, its letter in a keycap);
    /// a heading or a line to read is a Label, its text where a Row's starts.
    /// </summary>
    private void BuildList(Vector2 view)
    {
        _cols = 1;
        float width = 0.0f;
        float height = 0.0f;
        // Every line's words start where a lettered Row's words do, when any line has a letter.
        float indent = 0.0f;
        for (int i = 0; i < _items.Count; i++)
        {
            var it = _items[i];
            if (_how != MenuHow.None && it.Selectable && it.Letter != "")
                indent = Mathf.Max(indent, HudButton.KeyRoomFor(it.Letter));
        }
        for (int i = 0; i < _items.Count; i++)
        {
            int idx = i;
            Control row;
            if (_how != MenuHow.None && _items[i].Selectable)
            {
                var b = HudButton.Make(ButtonKind.Row, "");
                b.Alignment = HorizontalAlignment.Left;
                b.MouseFilter = Control.MouseFilterEnum.Pass; // a touch drag still scrolls the list
                b.FocusMode = Control.FocusModeEnum.None; // the pad walks the lines with MoveCursor
                b.Pressed += () => Press(idx);
                if (indent > 0)
                    HudButton.SetIndent(b, indent);
                row = b;
            }
            else
            {
                var l = new Label();
                l.AddThemeStyleboxOverride("normal", new StyleBoxEmpty { ContentMarginLeft = HudTheme.SpaceM + indent, ContentMarginRight = HudTheme.SpaceM });
                HudTheme.TapOnRelease(l, () => RowTapped(idx)); // a drag scrolls the list
                row = l;
            }
            _list.AddChild(row);
            _rows.Add(row);
            _names.Add(null);
            ShowRow(i);
            Vector2 sz = row.GetCombinedMinimumSize();
            width = Mathf.Max(width, sz.X);
            height += sz.Y + (i > 0 ? HudTheme.RowGap : 0);
        }
        _scroll.CustomMinimumSize = new Vector2(Mathf.Min(Mathf.Max(width, MinListWidth), MaxListWidth(view)), 0);
        _content = height;
    }

    /// <summary>The widest the lines go: `MaxWidthShare` of the screen, inside its rect, less the frame's padding.</summary>
    private static float MaxListWidth(Vector2 view) =>
        Mathf.Min(view.X * MaxWidthShare, HudTheme.ScreenRect(view).Size.X) - 2 * HudTheme.DialogPad;

    /// <summary>Headings become group titles; each group's lines wrap as tiles.</summary>
    private void BuildGrid(Vector2 view)
    {
        float avail = MaxListWidth(view);
        int widest = 1; // the most tiles in one group: no wider than that
        int run = 0;
        for (int i = 0; i < _items.Count; i++)
        {
            var it = _items[i];
            if (it.Selectable)
                run++;
            else if (it.Text.Trim() != "")
                run = 0;
            widest = Mathf.Max(widest, run);
        }

        _cols = Mathf.Clamp((int)((avail + TILE_GAP) / (TILE.X + TILE_GAP)), 1, widest);
        float width = Mathf.Min(avail, _cols * (TILE.X + TILE_GAP) - TILE_GAP);
        float height = 0.0f;
        _list.AddThemeConstantOverride("separation", HudTheme.GroupGap);
        VBoxContainer? section = null; // a heading and its tiles, HeadingGap apart; sections GroupGap apart
        HFlowContainer? flow = null;
        int inFlow = 0;

        VBoxContainer Section()
        {
            var v = new VBoxContainer();
            v.AddThemeConstantOverride("separation", HudTheme.HeadingGap);
            _list.AddChild(v);
            if (_list.GetChildCount() > 1)
                height += HudTheme.GroupGap;
            return v;
        }

        for (int i = 0; i < _items.Count; i++)
        {
            var it = _items[i];
            if (!it.Selectable)
            {
                _names.Add(null);
                if (it.Text.Trim() == "")
                {
                    _rows.Add(default);
                    continue;
                }
                if (flow is not null)
                    height += FlowHeight(inFlow);
                flow = null;
                section = Section();
                var h = new Label();
                section.AddChild(h);
                _rows.Add(h);
                ShowRow(i);
                height += h.GetMinimumSize().Y + HudTheme.HeadingGap;
                continue;
            }

            if (flow is null)
            {
                flow = new HFlowContainer { CustomMinimumSize = new Vector2(width, 0) }; // else it shrinks to one tile per row
                flow.AddThemeConstantOverride("h_separation", TILE_GAP);
                flow.AddThemeConstantOverride("v_separation", TILE_GAP);
                (section ?? Section()).AddChild(flow);
                section = null;
                inFlow = 0;
                _groups.Add(new List<int>());
            }
            flow.AddChild(MakeTile(i));
            _groups[^1].Add(i);
            inFlow++;
        }

        if (flow is not null)
            height += FlowHeight(inFlow);
        _scroll.CustomMinimumSize = new Vector2(width, 0);
        _content = height;
    }

    private float FlowHeight(int tiles)
    {
        int rows = Mathf.CeilToInt((float)tiles / _cols);
        return rows * TILE.Y + (rows - 1) * TILE_GAP;
    }

    /// <summary>
    /// One item tile: its class's gold icon (the Glyph in its colour for Other), the item letter, the
    /// name on up to two lines; the full name as a tooltip.
    /// </summary>
    private Control MakeTile(int i)
    {
        var it = _items[i];
        int idx = i;
        var t = new TipPanel
        {
            CustomMinimumSize = TILE,
            MouseDefaultCursorShape = Control.CursorShape.PointingHand,
            TooltipText = it.Text,
        };
        var mat = HudTheme.ApplySlotShader(t, HudTheme.BronzeMid, filled: true, borderPx: HudTheme.SlotBorder, cornerRadius: HudTheme.SlotRadius);
        HudTheme.AttachSlotJuice(t, mat);
        _tileMats[idx] = mat;
        HudTheme.TapOnRelease(t, () => RowTapped(idx)); // a drag scrolls the tiles
        string icon = ItemText.ClassIcon(it.GlyphCh); // the map symbol is the class's: [ armour, ! potion…
        var nm = ItemTile.Fill(t, TILE, it.GlyphCh, NetHackPalette.At(it.GlyphColor), ItemsList.Capitalise(ItemsList.NoArticle(it.Text)), it.Letter,
            HudTheme.BronzeMid, HudTheme.SlotBorder, icon != "" ? icon : null);

        _rows.Add(t);
        _names.Add(nm);
        ShowRow(i);
        return t;
    }

    /// <summary>
    /// Hides the menu without an answer: Main calls it when the Core's question goes to the Items or Spells view
    /// instead. Nothing when none is open.
    /// </summary>
    public void Close()
    {
        _how = null;
        _root.Hide();
    }

    public bool IsOpen() => _how != null;

    /// <summary>The panel's rect on screen (for tests).</summary>
    public Rect2 PanelRect() => _panel.GetGlobalRect();

    /// <summary>A key while the menu is open; every key is the menu's while it shows.</summary>
    public void HandleKey(InputEventKey e)
    {
        switch (e.Keycode)
        {
            case Key.Escape:
                AnswerCancel();
                return;
            case Key.Enter:
            case Key.KpEnter:
                if (FooterAt() is Button eb)
                    eb.EmitSignal(BaseButton.SignalName.Pressed);
                else if (_how == MenuHow.One && _cursor >= 0)
                    Press(_cursor); // no Primary to press: the line is the answer
                else
                    ConfirmInternal();
                return;
            case Key.Space:
                if (_foot >= 0 || _cursor >= 0)
                    PressCursor();
                else
                    ConfirmInternal();
                return;
            case Key.Tab:
                StepCursor(e.ShiftPressed ? -1 : 1);
                return;
            case Key.Down or Key.Up:
                MoveCursor(PadInput.Dir(e.Keycode));
                return;
            case Key.Left or Key.Right when _grid:
                MoveCursor(PadInput.Dir(e.Keycode));
                return;
            case Key.Pagedown:
                _scroll.ScrollVertical += (int)(_scroll.Size.Y * PageStep);
                return;
            case Key.Pageup:
                _scroll.ScrollVertical -= (int)(_scroll.Size.Y * PageStep);
                return;
        }

        if (e.Unicode <= 0)
            return;

        string c = char.ConvertFromUtf32((int)e.Unicode);
        if (_how == MenuHow.None)
        {
            AnswerCancel();
        }
        else if (_how == MenuHow.Any && (c == "." || c == "-"))
        {
            bool mark = c == ".";
            for (int i = 0; i < _items.Count; i++)
            {
                if (_items[i].Selectable)
                {
                    _selected[i] = mark;
                    ShowRow(i);
                }
            }
        }
        else
        {
            for (int i = 0; i < _items.Count; i++)
            {
                var it = _items[i];
                if (it.Selectable && it.Letter == c)
                {
                    Press(i);
                    return;
                }
            }
        }
    }

    /// <summary>
    /// Gamepad: the cursor one step in `dir` (each axis -1, 0 or 1). A list
    /// moves up and down only; a grid moves one tile sideways or one row.
    /// </summary>
    public void MoveCursor(Vector2I dir)
    {
        if (_grid)
        {
            int to = GridStep(dir);
            if (to >= 0)
                SetCursor(to);
            return;
        }
        if (dir.Y == 0)
            return;

        int step = dir.Y;
        int n = _items.Count;
        int i = _cursor;
        for (int k = 0; k < n; k++)
        {
            i = i >= 0 ? Mathf.PosMod(i + step, n) : (step > 0 ? 0 : n - 1);
            if (_items[i].Selectable)
                break;
        }
        if (i < 0 || !_items[i].Selectable)
            return;
        SetCursor(i);
    }

    private void SetCursor(int i)
    {
        int old = _cursor;
        _cursor = i;
        if (old >= 0)
            ShowRow(old);
        if (i < 0)
            return;
        if (_foot >= 0)
        {
            _foot = -1;
            FrameFooter();
        }
        ShowRow(i);
        if (_rows[i].AsGodotObject() is Control ctrl)
            _scroll.EnsureControlVisible(ctrl);
    }

    /// <summary>The footer buttons that show, in Tab order (the Primary first).</summary>
    private List<Button> Footer()
    {
        var f = new List<Button>();
        if (_okButton.Visible)
            f.Add(_okButton);
        if (_cancelButton.Visible)
            f.Add(_cancelButton);
        return f;
    }

    private Button? FooterAt() => _foot >= 0 && _foot < Footer().Count ? Footer()[_foot] : null;

    private void FrameFooter()
    {
        var f = Footer();
        HudButton.SetCursor(_okButton, _foot >= 0 && _foot < f.Count && f[_foot] == _okButton);
        HudButton.SetCursor(_cancelButton, _foot >= 0 && _foot < f.Count && f[_foot] == _cancelButton);
        Keys(); // the keycaps' room follows the frame
    }

    /// <summary>Tab (+1) / Shift-Tab (-1): the pickable lines in order, then the footer buttons, round again.</summary>
    private void StepCursor(int d)
    {
        var stops = new List<int>(); // a line's index, or -1 - k for footer button k
        if (_how != MenuHow.None)
            for (int i = 0; i < _items.Count; i++)
                if (_items[i].Selectable)
                    stops.Add(i);
        int lines = stops.Count;
        for (int k = 0; k < Footer().Count; k++)
            stops.Add(-1 - k);
        if (stops.Count == 0)
            return;
        int at = _foot >= 0 ? lines + _foot : _cursor >= 0 ? stops.IndexOf(_cursor) : -1;
        int to = at < 0 ? (d > 0 ? 0 : stops.Count - 1) : Mathf.PosMod(at + d, stops.Count);
        if (stops[to] >= 0)
            SetCursor(stops[to]);
        else
        {
            SetCursor(-1);
            _foot = -1 - stops[to];
            FrameFooter();
        }
    }

    /// <summary>The mouse or a touch was used: no keys' cursor until Tab or an arrow.</summary>
    private void HideCursor()
    {
        if (!IsOpen())
            return;
        SetCursor(-1);
        _foot = -1;
        FrameFooter();
    }

    /// <summary>The title's rect on screen (for tests).</summary>
    public Rect2 TitleRect() => _title.GetGlobalRect();

    /// <summary>The OK/Close button's rect on screen (for tests).</summary>
    public Rect2 FooterRect() => _okButton.GetGlobalRect();

    /// <summary>Line i's control on screen (a Row, a tile), or an empty rect (for tests).</summary>
    public Rect2 LineRect(int i) =>
        i >= 0 && i < _rows.Count && _rows[i].AsGodotObject() is Control c ? c.GetGlobalRect() : new Rect2();

    /// <summary>The keys' or pad's line, -1 on the footer or nowhere (for tests).</summary>
    public int CursorLine() => _cursor;

    /// <summary>True when tile i draws as marked: its frame lit (for tests; a grid menu).</summary>
    public bool MarkShown(int i) => _tileMats.TryGetValue(i, out var m) && m.GetShaderParameter("active_t").AsSingle() > 0.5f;

    /// <summary>True when line i is marked (for tests).</summary>
    public bool IsMarked(int i) => i >= 0 && i < _selected.Count && _selected[i];

    /// <summary>The words under the keys' cursor (a line's or a footer button's), or "".</summary>
    public string CursorText() =>
        FooterAt() is Button f ? f.Text
        : _cursor >= 0 && _rows[_cursor].AsGodotObject() is Button b ? b.Text
        : _cursor >= 0 ? _items[_cursor].Text
        : "";

    /// <summary>
    /// The tile one step from the cursor in `dir`, or -1 to stay. Sideways
    /// follows reading order across groups; up and down keep the column,
    /// moving into the previous or next group past a group's edge.
    /// </summary>
    private int GridStep(Vector2I dir)
    {
        if (_groups.Count == 0)
            return -1;
        if (_cursor < 0)
            return _groups[0][0];

        int gi = -1;
        int pos = -1;
        for (int g = 0; g < _groups.Count; g++)
        {
            pos = _groups[g].IndexOf(_cursor);
            if (pos >= 0)
            {
                gi = g;
                break;
            }
        }
        if (gi < 0)
            return _groups[0][0];

        var group = _groups[gi];
        if (dir.X != 0)
        {
            var flat = new List<int>();
            foreach (var g in _groups)
                flat.AddRange(g);
            int k = flat.IndexOf(_cursor) + dir.X;
            return k >= 0 && k < flat.Count ? flat[k] : -1;
        }
        if (dir.Y > 0)
        {
            if (pos + _cols < group.Count)
                return group[pos + _cols];
            if (pos / _cols < (group.Count - 1) / _cols)
                return group[^1]; // the last row is shorter
            if (gi + 1 < _groups.Count)
            {
                var next = _groups[gi + 1];
                return next[Mathf.Min(pos % _cols, next.Count - 1)];
            }
        }
        else if (dir.Y < 0)
        {
            if (pos - _cols >= 0)
                return group[pos - _cols];
            if (gi > 0)
            {
                var prev = _groups[gi - 1];
                int lastRow = (prev.Count - 1) / _cols;
                return prev[Mathf.Min(lastRow * _cols + pos % _cols, prev.Count - 1)];
            }
        }
        return -1;
    }

    /// <summary>Gamepad: pick or mark the cursor's line (a list to read just closes).</summary>
    public void PressCursor()
    {
        if (FooterAt() is Button f)
            f.EmitSignal(BaseButton.SignalName.Pressed);
        else if (_how == MenuHow.None)
            AnswerCancel();
        else if (_cursor >= 0)
            Press(_cursor);
    }

    public void Confirm() => ConfirmInternal();

    public void Cancel() => AnswerCancel();

    /// <summary>A tap on a line or tile: a text window closes; a pickable line is pressed.</summary>
    private void RowTapped(int i)
    {
        if (_how == MenuHow.None)
            AnswerCancel();
        else if (_items[i].Selectable)
            Press(i);
    }

    private void Press(int i)
    {
        if (_grid && _rows[i].AsGodotObject() is Control tile)
            HudTheme.PunchSlot(tile);
        if (_how == MenuHow.One)
        {
            Answer(new[] { i });
        }
        else if (_how == MenuHow.Any)
        {
            _selected[i] = !_selected[i];
            ShowRow(i);
        }
    }

    private void ConfirmInternal()
    {
        if (_how == MenuHow.None)
        {
            AnswerCancel();
            return;
        }
        var picks = new List<int>();
        for (int i = 0; i < _items.Count; i++)
        {
            if (_selected[i])
                picks.Add(i);
        }
        Answer(picks.ToArray());
    }

    private void Answer(int[] picks)
    {
        Close();
        EmitSignal(SignalName.chosen, picks);
    }

    private void AnswerCancel()
    {
        Close();
        EmitSignal(SignalName.cancelled);
    }

    /// <summary>
    /// A picked line (pick-any menu): the selected Row's look, gold text over the Hub's mark (glow, a
    /// fading line, the ◆ pip), kept under hover and the cursor (its frame over the mark), so the pick
    /// shows without colour alone.
    /// </summary>
    private static void MarkPicked(Button b, bool cursor)
    {
        if (!cursor)
            HudButton.SetSelected(b, true);
        HudButton.ShowMark(b, true, keepLine: true);
    }

    private void ShowRow(int i)
    {
        if (_rows[i].VariantType == Variant.Type.Nil)
            return;
        var it = _items[i];
        bool selectable = it.Selectable;
        var rowControl = (Control)_rows[i].AsGodotObject();

        if (_grid && selectable)
        {
            bool hovered = i == _cursor;
            bool sel = _selected[i];
            if (_tileMats.TryGetValue(i, out var mat))
            {
                mat.SetShaderParameter("hover_t", hovered ? 1.0f : 0.0f);
                mat.SetShaderParameter("active_t", sel ? 1.0f : 0.0f);
                mat.SetShaderParameter("border_color", sel ? HudTheme.GoldAccent : HudTheme.BronzeMid);
            }
            if (_names[i] is { } nm)
                HudText.Apply(nm, TextRole.ItemName, sel ? HudTheme.GoldAccent : null);
            return;
        }

        if (rowControl is Button b)
        {
            b.Text = it.Text;
            HudButton.SetKey(b, it.Letter);
            bool cursor = i == _cursor;
            HudButton.SetCursor(b, cursor);
            if (_selected[i])
                MarkPicked(b, cursor);
            return;
        }

        var l = (Label)rowControl;
        string line = it.Text;
        l.Text = line;
        HudText.Apply(l, line != "" && _how != MenuHow.None ? TextRole.Heading : TextRole.Row);
    }
}
