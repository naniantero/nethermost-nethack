using System.Collections.Generic;
using Godot;
using Godot.Collections;
using NetHack3D.Core;

namespace NetHack3D;

/// <summary>
/// A Core menu over the 3D view: the Snapshot's "menu" as a list of lines,
/// or, when any line is an item (an item Menu), as a grid of item tiles
/// grouped under the Core's headings, in the Command ring's look.
/// Letter keys or a click/tap pick an item (one-pick menus answer at once,
/// many-pick menus toggle); Enter confirms, Esc cancels. A gamepad moves a
/// cursor over the pickable lines (move_cursor, press_cursor). The answer
/// goes back through `chosen` (line indexes) or `cancelled`.
/// </summary>
[GlobalClass]
public partial class MenuOverlay : CanvasLayer
{
    [Signal]
    public delegate void chosenEventHandler(int[] picks);

    [Signal]
    public delegate void cancelledEventHandler();

    public const int PICK_NONE = 0;
    public const int PICK_ONE = 1;
    public const int PICK_ANY = 2;

    public static int pick_none() => PICK_NONE;
    public static int pick_one() => PICK_ONE;
    public static int pick_any() => PICK_ANY;

    public static readonly Color TEXT = new(0.92f, 0.92f, 0.88f);
    public static readonly Color PICKED = new(1.0f, 0.85f, 0.4f);
    public static readonly Color HEADING = new(0.6f, 0.75f, 1.0f);
    public static readonly Color FILL = new(0.04f, 0.04f, 0.06f, 0.82f);
    public static readonly Color HOVER = new(0.35f, 0.28f, 0.1f, 0.92f);
    public static readonly Vector2 TILE = new(232, 66); // content: two 15 px lines + 8 px margins
    public const int TILE_GAP = 6;

    private static readonly SystemFont SerifFont = new()
    {
        FontNames = new[] { "Palatino", "Georgia", "DejaVu Serif", "serif" },
    };

    private static readonly StyleBoxFlat ListHighlight = MakeListHighlight();

    public int _how { get; private set; } = -1; // PICK_*; -1 while closed
    public Godot.Collections.Array _items { get; private set; } = new();
    public Array<bool> _selected { get; } = new();
    public Godot.Collections.Array _rows { get; } = new(); // per line: a Label (list), a tile or heading (grid); null for skipped lines
    public int _cursor { get; private set; } = -1; // the gamepad's line; -1 until the gamepad moves it

    private readonly List<Label?> _names = new(); // grid: each tile's name label; null elsewhere
    private readonly System.Collections.Generic.Dictionary<int, ShaderMaterial> _tileMats = new();
    private bool _grid;
    private int _cols = 1;
    private readonly List<List<int>> _groups = new(); // grid: the line indexes of each group's tiles, in order
    private Label _title = null!;
    private VBoxContainer _list = null!;
    private ScrollContainer _scroll = null!;
    private Label _hint = null!;
    private Control _root = null!;

    private static StyleBoxFlat MakeListHighlight()
    {
        var sb = new StyleBoxFlat
        {
            BgColor = new Color(0.32f, 0.24f, 0.11f, 0.78f),
            BorderColor = HudTheme.BronzeBright,
        };
        sb.SetBorderWidthAll(1);
        sb.SetCornerRadiusAll(2);
        sb.SetContentMarginAll(2);
        sb.ContentMarginLeft = 6;
        sb.ContentMarginRight = 6;
        return sb;
    }

    public override void _Ready()
    {
        Layer = 2; // over the MessageLog
        _root = new Control { MouseFilter = Control.MouseFilterEnum.Stop }; // no clicks through to the Level
        _root.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
        AddChild(_root);

        var dim = new ColorRect
        {
            Color = new Color(0, 0, 0, 0.55f),
            MouseFilter = Control.MouseFilterEnum.Ignore,
        };
        dim.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
        _root.AddChild(dim);

        var panel = new PanelContainer
        {
            GrowHorizontal = Control.GrowDirection.Both,
            GrowVertical = Control.GrowDirection.Both,
        };
        HudTheme.ApplyPanelShader(panel, HudTheme.ObsidianDeep, borderPx: 2.5f, cornerRadius: 4.0f, cornerAccent: 1.0f, margin: HudTheme.DialogPad);
        panel.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.Center);
        _root.AddChild(panel);

        var col = new VBoxContainer();
        col.AddThemeConstantOverride("separation", HudTheme.SectionGap);
        panel.AddChild(col);

        _title = new Label();
        Style(_title, HudTheme.TextTitle, HudTheme.GoldAccent);
        col.AddChild(_title);

        _scroll = new ScrollContainer
        {
            HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled,
        };
        col.AddChild(_scroll);

        _list = new VBoxContainer();
        _list.AddThemeConstantOverride("separation", HudTheme.RowGap);
        _scroll.AddChild(_list);

        _hint = new Label();
        Style(_hint, HudTheme.TextBody, HudTheme.MutedSepia);
        col.AddChild(_hint);

        _root.Hide();
    }

    /// <summary>Show the Snapshot's menu, or close when it has none.</summary>
    public void Apply(Dictionary s)
    {
        if (!s.TryGetValue("menu", out var menuVar))
        {
            Close();
            return;
        }
        var m = menuVar.AsGodotDictionary();
        if (m.Count == 0)
        {
            Close();
            return;
        }

        _how = m["how"].AsInt32();
        _items = m["items"].AsGodotArray();
        _selected.Clear();
        for (int i = 0; i < _items.Count; i++)
            _selected.Add(_items[i].AsGodotDictionary()["selected"].AsBool());

        string prompt = m["prompt"].AsString();
        _title.Text = prompt;
        _title.Visible = prompt != "";
        _hint.Text = _how switch
        {
            PICK_NONE => "Esc or Enter: close",
            PICK_ONE => "letter or click: pick   Esc: cancel",
            PICK_ANY => "letter or click: mark   . all   - none   Enter: OK   Esc: cancel",
            _ => "",
        };

        foreach (Node c in _list.GetChildren())
            c.QueueFree();
        _rows.Clear();
        _names.Clear();
        _tileMats.Clear();
        _groups.Clear();
        _cursor = -1;

        _grid = false;
        for (int i = 0; i < _items.Count; i++)
        {
            var it = _items[i].AsGodotDictionary();
            if (it.TryGetValue("is_object", out var isObj) && isObj.AsBool())
            {
                _grid = true;
                break;
            }
        }

        Vector2 view = GetViewport().GetVisibleRect().Size;
        if (_grid)
            BuildGrid(view);
        else
            BuildList(view);

        _scroll.ScrollVertical = 0;
        _root.Show();
    }

    public void apply(Dictionary s) => Apply(s);

    private void BuildList(Vector2 view)
    {
        _cols = 1;
        float width = 0.0f;
        float height = 0.0f;
        for (int i = 0; i < _items.Count; i++)
        {
            int idx = i;
            var l = new Label { MouseFilter = Control.MouseFilterEnum.Stop };
            l.GuiInput += (e) => OnRowInput(e, idx);
            _list.AddChild(l);
            _rows.Add(l);
            _names.Add(null);
            ShowRow(i);
            Vector2 sz = l.GetMinimumSize();
            width = Mathf.Max(width, sz.X);
            height += sz.Y + 2.0f;
        }
        _scroll.CustomMinimumSize = new Vector2(
            Mathf.Min(Mathf.Max(width + 16.0f, 320.0f), view.X * 0.9f),
            Mathf.Min(height, view.Y * 0.7f));
    }

    /// <summary>Headings become group titles; each group's lines wrap as tiles.</summary>
    private void BuildGrid(Vector2 view)
    {
        float avail = view.X * 0.9f - 32.0f;
        int widest = 1; // the most tiles in one group: no wider than that
        int run = 0;
        for (int i = 0; i < _items.Count; i++)
        {
            var it = _items[i].AsGodotDictionary();
            if (it["selectable"].AsBool())
                run++;
            else if (it["text"].AsString().Trim() != "")
                run = 0;
            widest = Mathf.Max(widest, run);
        }

        _cols = Mathf.Clamp((int)((avail + TILE_GAP) / (TILE.X + TILE_GAP)), 1, widest);
        float width = Mathf.Min(avail, _cols * (TILE.X + TILE_GAP) - TILE_GAP);
        float height = 0.0f;
        HFlowContainer? flow = null;
        int inFlow = 0;

        for (int i = 0; i < _items.Count; i++)
        {
            var it = _items[i].AsGodotDictionary();
            if (!it["selectable"].AsBool())
            {
                _names.Add(null);
                if (it["text"].AsString().Trim() == "")
                {
                    _rows.Add(default);
                    continue;
                }
                if (flow is not null)
                    height += Mathf.CeilToInt((float)inFlow / _cols) * (TILE.Y + TILE_GAP);
                flow = null;
                var h = new Label();
                _list.AddChild(h);
                _rows.Add(h);
                ShowRow(i);
                height += h.GetMinimumSize().Y + 2.0f;
                continue;
            }

            if (flow is null)
            {
                flow = new HFlowContainer { CustomMinimumSize = new Vector2(width, 0) }; // else it shrinks to one tile per row
                flow.AddThemeConstantOverride("h_separation", TILE_GAP);
                flow.AddThemeConstantOverride("v_separation", TILE_GAP);
                _list.AddChild(flow);
                inFlow = 0;
                _groups.Add(new List<int>());
            }
            flow.AddChild(MakeTile(i));
            _groups[^1].Add(i);
            inFlow++;
        }

        if (flow is not null)
            height += Mathf.CeilToInt((float)inFlow / _cols) * (TILE.Y + TILE_GAP);
        _scroll.CustomMinimumSize = new Vector2(width, Mathf.Min(height, view.Y * 0.7f));
    }

    /// <summary>
    /// One item tile: the Glyph in its colour, the item letter, the name on
    /// up to two lines; the full name as a tooltip.
    /// </summary>
    private Control MakeTile(int i)
    {
        var it = _items[i].AsGodotDictionary();
        string text = it["text"].AsString();
        string letterText = it["letter"].AsString();
        string glyphCh = it.TryGetValue("glyph_ch", out var gchVar) ? gchVar.AsString() : "";
        int glyphColor = it.TryGetValue("glyph_color", out var gcVar) ? gcVar.AsInt32() : 7;

        int idx = i;
        var t = new PanelContainer
        {
            CustomMinimumSize = TILE,
            MouseFilter = Control.MouseFilterEnum.Stop,
            MouseDefaultCursorShape = Control.CursorShape.PointingHand,
            TooltipText = text,
        };
        var mat = HudTheme.ApplySlotShader(t, HudTheme.BronzeMid, filled: true, borderPx: 1.5f, cornerRadius: 3.0f);
        t.AddThemeStyleboxOverride("panel", HudTheme.TexturedBox(8));
        HudTheme.AttachSlotJuice(t, mat);
        _tileMats[idx] = mat;
        t.GuiInput += (e) => OnRowInput(e, idx);

        var row = new HBoxContainer { MouseFilter = Control.MouseFilterEnum.Ignore };
        row.AddThemeConstantOverride("separation", HudTheme.SpaceM);
        t.AddChild(row);

        var side = new VBoxContainer // the Glyph over the item letter
        {
            Alignment = BoxContainer.AlignmentMode.Center,
            CustomMinimumSize = new Vector2(26, 0),
            MouseFilter = Control.MouseFilterEnum.Ignore,
        };
        side.AddThemeConstantOverride("separation", -4);
        row.AddChild(side);

        var g = new Label
        {
            Text = glyphCh,
            HorizontalAlignment = HorizontalAlignment.Center,
            MouseFilter = Control.MouseFilterEnum.Ignore,
        };
        Style(g, 26, NetHackPalette.At(glyphColor));
        side.AddChild(g);

        var letter = new Label
        {
            Text = letterText,
            HorizontalAlignment = HorizontalAlignment.Center,
            MouseFilter = Control.MouseFilterEnum.Ignore,
        };
        Style(letter, HudTheme.TextCaption, HEADING);
        side.AddChild(letter);

        var nm = new Label
        {
            Text = text,
            AutowrapMode = TextServer.AutowrapMode.WordSmart,
            MaxLinesVisible = 2,
            TextOverrunBehavior = TextServer.OverrunBehavior.TrimEllipsis,
            SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
            VerticalAlignment = VerticalAlignment.Center,
            CustomMinimumSize = new Vector2(TILE.X - 60, TILE.Y - 18),
            ClipText = true,
            MouseFilter = Control.MouseFilterEnum.Ignore,
        };
        row.AddChild(nm);

        _rows.Add(t);
        _names.Add(nm);
        ShowRow(i);
        return t;
    }

    public bool IsOpen() => _how >= 0;
    public bool is_open() => IsOpen();

    /// <summary>True while an item Menu shows as tiles.</summary>
    public bool IsGrid() => IsOpen() && _grid;
    public bool is_grid() => IsGrid();

    /// <summary>Tiles per grid row (1 for a list).</summary>
    public int Columns() => _cols;
    public int columns() => Columns();

    /// <summary>The lines on screen, as shown (for tests).</summary>
    public Godot.Collections.Array Lines()
    {
        var result = new Godot.Collections.Array();
        for (int i = 0; i < _items.Count; i++)
            result.Add(LineText(i));
        return result;
    }

    public Godot.Collections.Array lines() => Lines();

    private string LineText(int i)
    {
        var it = _items[i].AsGodotDictionary();
        string text = it["text"].AsString();
        if (!it["selectable"].AsBool())
            return text;
        string letter = it["letter"].AsString();
        return $"{(letter != "" ? letter : " ")} {(_selected[i] ? "+" : "-")} {text}";
    }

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
            case Key.Space:
                ConfirmInternal();
                return;
            case Key.Pagedown:
            case Key.Down:
                _scroll.ScrollVertical += (int)(_scroll.Size.Y * (e.Keycode == Key.Pagedown ? 0.8f : 0.1f));
                return;
            case Key.Pageup:
            case Key.Up:
                _scroll.ScrollVertical -= (int)(_scroll.Size.Y * (e.Keycode == Key.Pageup ? 0.8f : 0.1f));
                return;
        }

        if (e.Unicode <= 0)
            return;

        string c = char.ConvertFromUtf32((int)e.Unicode);
        if (_how == PICK_NONE)
        {
            AnswerCancel();
        }
        else if (_how == PICK_ANY && (c == "." || c == "-"))
        {
            bool mark = c == ".";
            for (int i = 0; i < _items.Count; i++)
            {
                if (_items[i].AsGodotDictionary()["selectable"].AsBool())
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
                var it = _items[i].AsGodotDictionary();
                if (it["selectable"].AsBool() && it["letter"].AsString() == c)
                {
                    Press(i);
                    return;
                }
            }
        }
    }

    public void handle_key(InputEventKey e) => HandleKey(e);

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
            i = i >= 0 ? MapConstants.PosMod(i + step, n) : (step > 0 ? 0 : n - 1);
            if (_items[i].AsGodotDictionary()["selectable"].AsBool())
                break;
        }
        if (i < 0 || !_items[i].AsGodotDictionary()["selectable"].AsBool())
            return;
        SetCursor(i);
    }

    public void move_cursor(Vector2I dir) => MoveCursor(dir);

    private void SetCursor(int i)
    {
        int old = _cursor;
        _cursor = i;
        if (old >= 0)
            ShowRow(old);
        ShowRow(i);
        if (_rows[i].AsGodotObject() is Control ctrl)
            _scroll.EnsureControlVisible(ctrl);
    }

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
        if (_how == PICK_NONE)
            AnswerCancel();
        else if (_cursor >= 0)
            Press(_cursor);
    }

    public void press_cursor() => PressCursor();

    public void Confirm() => ConfirmInternal();
    public void confirm() => ConfirmInternal();

    public void Cancel() => AnswerCancel();
    public void cancel() => AnswerCancel();

    private void OnRowInput(InputEvent e, int i)
    {
        if (e.Device == InputEvent.DeviceIdEmulation)
            return; // a mouse event made from a touch: the touch itself counts (else a tap marks twice)
        if ((e is InputEventMouseButton mb && mb.Pressed && mb.ButtonIndex == MouseButton.Left)
            || (e is InputEventScreenTouch st && st.Pressed))
        {
            GetViewport().SetInputAsHandled();
            if (_how == PICK_NONE)
                AnswerCancel();
            else if (_items[i].AsGodotDictionary()["selectable"].AsBool())
                Press(i);
        }
    }

    private void Press(int i)
    {
        if (_how == PICK_ONE)
        {
            Answer(new[] { i });
        }
        else if (_how == PICK_ANY)
        {
            _selected[i] = !_selected[i];
            ShowRow(i);
        }
    }

    private void ConfirmInternal()
    {
        if (_how == PICK_NONE)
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

    private void Close()
    {
        _how = -1;
        _root.Hide();
    }

    private void ShowRow(int i)
    {
        if (_rows[i].VariantType == Variant.Type.Nil)
            return;
        var it = _items[i].AsGodotDictionary();
        bool selectable = it["selectable"].AsBool();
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
                Style(nm, HudTheme.TextBody, sel ? HudTheme.GoldAccent : HudTheme.ParchmentText);
            return;
        }

        var l = (Label)rowControl;
        if (_grid)
        {
            l.Text = it["text"].AsString();
            Style(l, HudTheme.TextBody, HudTheme.BronzeBright);
            return;
        }

        if (selectable)
        {
            l.Text = LineText(i);
            Style(l, HudTheme.TextLarge, _selected[i] ? HudTheme.GoldAccent : HudTheme.ParchmentText);
            l.MouseDefaultCursorShape = Control.CursorShape.PointingHand;
            if (i == _cursor)
                l.AddThemeStyleboxOverride("normal", ListHighlight);
            else
                l.RemoveThemeStyleboxOverride("normal");
        }
        else
        {
            string text = it["text"].AsString();
            l.Text = text;
            Style(l, HudTheme.TextLarge, text != "" && _how != PICK_NONE ? HudTheme.BronzeBright : HudTheme.ParchmentText);
        }
    }

    /// <summary>Same look as the MessageLog: serif outlined labels.</summary>
    private static void Style(Label l, int size, Color color)
    {
        l.AddThemeFontOverride("font", SerifFont);
        l.AddThemeFontSizeOverride("font_size", size);
        l.AddThemeColorOverride("font_color", color);
        l.AddThemeColorOverride("font_outline_color", new Color(0.02f, 0.015f, 0.01f, 0.94f));
        l.AddThemeConstantOverride("outline_size", 4);
        l.AddThemeColorOverride("font_shadow_color", new Color(0, 0, 0, 0.6f));
        l.AddThemeConstantOverride("shadow_offset_x", 1);
        l.AddThemeConstantOverride("shadow_offset_y", 2);
    }
}
