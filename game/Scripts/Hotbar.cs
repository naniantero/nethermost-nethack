using System;
using System.Collections.Generic;
using Godot;
using Godot.Collections;
using NetHack3D.Bridge;
using NetHack3D.Core;

namespace NetHack3D;

/// <summary>
/// The hotbar at the bottom centre, under the vitals: one bronze-framed bar with the tabs Common,
/// Items and Spells stacked inside its left end and 12 slots, F1–F12 (the digits stay NetHack's
/// count prefix). HotbarSlots says what each slot holds; a slot goes out through `chosen` as the
/// Core's keys, like a Command ring entry. Pins and Common edits live in a HotbarStore.
/// </summary>
[GlobalClass]
public partial class Hotbar : Control
{
    [Signal]
    public delegate void chosenEventHandler(Dictionary entry);

    public const float SLOT = 56.0f; // a slot's width: twelve of them and the Here panel share a 1600 px screen with the pack
    public const float SLOT_H = 64.0f; // its height: the icon, air, then the name
    public const float GAP = HudTheme.TileGap;
    public const float TABS_W = 100.0f;
    public const float PAD = HudTheme.PanelPad; // the frame to the slots, top and bottom
    public const float HEIGHT = SLOT_H + 2 * PAD;
    private const float LABEL_H = 14; // a slot name's line
    private const float LABEL_Y = SLOT_H - HudTheme.TilePad - LABEL_H; // a slot's name, TilePad above its bottom
    private const float ICON = 22;
    private const float ICON_Y = LABEL_Y - HudTheme.SpaceM - ICON; // the icon, SpaceM of air above the name
    private const float TAB_W = TABS_W - PAD - HudTheme.SpaceM;
    public const float TAB_H = 20; // three tabs stacked beside the slots, TAB_STEP apart: 3 × 20 + 2 × 2 = SLOT_H
    private const float TAB_STEP = (SLOT_H - 3 * TAB_H) / 2;
    public const float BELOW = HudTheme.Edge; // pixels from the screen's bottom: the line the Here panel and pack end on too
    public const float WIDTH = TABS_W + 8.0f + HotbarSlots.Slots * (SLOT + GAP) + 26.0f; // the page arrows at the end
    public static readonly string[] TABS = { "common", "items", "spells" };
    public static readonly System.Collections.Generic.Dictionary<string, string> TabNames = new()
    {
        ["common"] = "Common",
        ["items"] = "Items",
        ["spells"] = "Spells",
    };
    public const float LONG_PRESS = 0.45f; // seconds a finger rests on a slot before its list opens

    public static float long_press() => LONG_PRESS;

    public static readonly System.Collections.Generic.Dictionary<string, Color> SchoolColors = new()
    {
        ["attack"] = new Color(1.0f, 0.45f, 0.3f),
        ["healing"] = new Color(0.4f, 1.0f, 0.5f),
        ["divination"] = new Color(0.6f, 0.7f, 1.0f),
        ["enchantment"] = new Color(1.0f, 0.6f, 1.0f),
        ["clerical"] = new Color(1.0f, 0.95f, 0.6f),
        ["escape"] = new Color(0.6f, 1.0f, 1.0f),
        ["matter"] = new Color(0.9f, 0.7f, 0.4f),
    };

    /// <summary>A symbol per Common Command; others show their first letter.</summary>
    public static readonly System.Collections.Generic.Dictionary<string, string> Icons = new()
    {
        ["Search"] = "⌕", ["Pray"] = "✟", ["Kick"] = "↯", ["Force"] = "⚒", ["Loot"] = "⧈", ["Enhance"] = "★",
        ["Look here"] = "◎", ["Pick up"] = "⇡", ["Rest"] = "☾", ["Travel"] = "➹", ["Cast"] = "✦", ["Fire"] = "➶",
        ["Chat"] = "❝", ["Offer"] = "♁", ["Sit"] = "⑁", ["Eat"] = "%", ["Quaff"] = "!", ["Read"] = "?",
        ["Apply"] = "(", ["Wield"] = ")", ["Throw"] = "➚", ["Drop"] = "⤓", ["Drop many"] = "⤓", ["Wear"] = "[",
        ["Take off"] = "[", ["Put on"] = "=", ["Remove"] = "=", ["Quiver"] = "➶", ["Swap weapons"] = "⇄",
        ["Discoveries"] = "✧", ["Messages"] = "✉", ["Attributes"] = "☉", ["Overview"] = "▤", ["Help"] = "?",
    };

    /// <summary>SVG icon name per Common Command (res://Assets/Icons/{name}.svg).</summary>
    public static readonly System.Collections.Generic.Dictionary<string, string> CommandIconNames = new()
    {
        ["Search"] = "cmd_search", ["Pray"] = "cmd_pray", ["Kick"] = "cmd_kick",
        ["Force"] = "cmd_force", ["Loot"] = "cmd_loot", ["Enhance"] = "cmd_enhance",
        ["Look here"] = "cmd_look", ["Pick up"] = "cmd_pickup", ["Rest"] = "cmd_rest",
        ["Travel"] = "cmd_travel", ["Cast"] = "cmd_cast", ["Fire"] = "cmd_fire",
        ["Chat"] = "cmd_chat", ["Offer"] = "cmd_offer", ["Sit"] = "cmd_sit",
        ["Eat"] = "cmd_eat", ["Quaff"] = "cmd_quaff", ["Read"] = "cmd_read",
        ["Apply"] = "cmd_apply", ["Wield"] = "cmd_wield", ["Throw"] = "cmd_throw",
        ["Drop"] = "cmd_drop", ["Drop many"] = "cmd_drop", ["Wear"] = "cmd_wear",
        ["Take off"] = "cmd_takeoff", ["Put on"] = "cmd_ring", ["Remove"] = "cmd_ring",
        ["Quiver"] = "cmd_fire", ["Swap weapons"] = "cmd_swap",
        ["Discoveries"] = "cmd_discoveries", ["Messages"] = "cmd_messages",
        ["Attributes"] = "cmd_attributes", ["Overview"] = "cmd_overview", ["Help"] = "cmd_help",
    };

    /// <summary>Slot names for Commands too long for a slot; the tip has the full one.</summary>
    public static readonly System.Collections.Generic.Dictionary<string, string> ShortLabels = new()
    {
        ["Look here"] = "Look", ["Drop many"] = "Drop+", ["Swap weapons"] = "Swap",
        ["Discoveries"] = "Known", ["Attributes"] = "Attrib", ["Overview"] = "Overvw",
    };

    /// <summary>The store file for a new Hotbar: the test runner points it away from the player's.</summary>
    public static string StoreDefault { get; set; } = "user://hotbar.cfg";

    private readonly HotbarStore _coreStore;

    private readonly Dictionary _snap = new();
    private Snapshot _coreSnap = new();
    private readonly System.Collections.Generic.Dictionary<string, Dictionary> _inventByLetter = new();
    private readonly System.Collections.Generic.Dictionary<string, Dictionary> _spellsByLetter = new();

    private string _tab = "common";
    private int _page;
    private Godot.Collections.Array _slots = new();
    private readonly List<HotbarSlotTile> _slotNodes = new();
    private readonly List<Label> _badges = new();
    private readonly List<ShaderMaterial> _slotMats = new();
    private readonly System.Collections.Generic.Dictionary<string, Button> _tabNodes = new(); // Row buttons; the open one Selected
    private int _pressSlot = -1;
    private int _clickSlot = -1; // the slot a left button went down on; it acts on release
    private Dictionary? _dragged; // a drag from a slot, until it ends
    private Control? _dragSource;
    private ulong _pressMsec;
    private bool _pressOpened;
    private int _editSlot = -1; // the slot whose edit list is open, or -1
    private readonly List<(string Label, Action Act, bool KeepOpen)> _edit = new();

    private readonly PanelContainer _menu;
    private readonly Button _prev;
    private readonly Button _next;
    private readonly Label _pageLabel;
    private readonly GridContainer _menuBox;

    /// <summary>Moves the bar sideways from the screen's centre by dx pixels.</summary>
    public void ShiftX(float dx)
    {
        OffsetLeft = -WIDTH / 2.0f + dx;
        OffsetRight = WIDTH / 2.0f + dx;
    }

    public Hotbar()
    {
        _coreStore = new HotbarStore(ProjectSettings.GlobalizePath(StoreDefault));

        MouseFilter = MouseFilterEnum.Ignore;
        SetAnchorsAndOffsetsPreset(LayoutPreset.CenterBottom);
        OffsetLeft = -WIDTH / 2.0f;
        OffsetRight = WIDTH / 2.0f;
        OffsetTop = -BELOW - HEIGHT;
        OffsetBottom = -BELOW;

        var frame = new DragTile
        {
            Size = new Vector2(WIDTH, HEIGHT),
            MouseFilter = MouseFilterEnum.Stop, // no clicks through to the Level
            Accepts = _ => true, // a drop between the slots cancels the drag
        };
        HudTheme.ApplyDockedFrame(frame, margin: 0);
        AddChild(frame);

        for (int i = 0; i < TABS.Length; i++)
        {
            string tabId = TABS[i];
            var t = HudButton.Make(ButtonKind.Row, TabNames[tabId], HudTheme.TextSmall);
            HudButton.SetPadding(t, 0, HudTheme.SpaceM);
            t.FocusMode = FocusModeEnum.None;
            t.Alignment = HorizontalAlignment.Left;
            t.Position = new Vector2(PAD, PAD + i * (TAB_H + TAB_STEP));
            t.ButtonDown += () => SetTab(tabId);
            AddChild(t); // sized in _Ready: out of the tree its min height is the default theme's 31, and a Control never shrinks below it
            _tabNodes[tabId] = t;
        }

        var sep = HudTheme.Divider(vertical: true);
        sep.Position = new Vector2(TABS_W, PAD);
        sep.Size = new Vector2(1, SLOT_H);
        AddChild(sep);

        for (int i = 0; i < HotbarSlots.Slots; i++)
        {
            int idx = i;
            var s = new HotbarSlotTile
            {
                Position = new Vector2(TABS_W + HudTheme.SpaceM + i * (SLOT + GAP), PAD),
                Size = new Vector2(SLOT, SLOT_H),
                MouseDefaultCursorShape = CursorShape.PointingHand,
            };
            var slotMat = HudTheme.ApplySlotShader(s, HudTheme.BronzeMid, filled: false, borderPx: HudTheme.SlotBorder, cornerRadius: HudTheme.SlotRadius);
            HudTheme.AttachSlotJuice(s, slotMat);
            s.GuiInput += (e) => OnSlotInput(e, idx);
            s.DragFrom = _ => DragFromSlot(idx);
            s.Accepts = _ => true;
            s.DropHere = d => DropOnSlot(idx, d);
            AddChild(s);
            _slotNodes.Add(s);
            _slotMats.Add(slotMat);
        }

        foreach (var s in _slotNodes)
        {
            var badge = MakeBadge();
            badge.Position = s.Position + new Vector2((SLOT - 15) * 0.5f, -8);
            AddChild(badge);
            _badges.Add(badge);
        }

        float ax = TABS_W + HudTheme.SpaceM + HotbarSlots.Slots * (SLOT + GAP);
        _prev = MakeArrow("▴", new Vector2(ax, PAD - 2), -1);
        _next = MakeArrow("▾", new Vector2(ax, PAD + SLOT_H - 18), 1);
        _pageLabel = MakeLabel("", TextRole.Caption, null, new Rect2(ax, PAD + SLOT_H / 2.0f - 7, 22, 14));
        AddChild(_pageLabel);

        _menu = new PanelContainer { MouseFilter = MouseFilterEnum.Stop };
        HudTheme.ApplyPopoverFrame(_menu);
        _menu.Hide();
        AddChild(_menu);

        _menuBox = new GridContainer();
        _menuBox.AddThemeConstantOverride("v_separation", 0);
        _menu.AddChild(_menuBox);

        DrawBar();
    }

    public override void _Ready()
    {
        SetProcess(false);
        foreach (var t in _tabNodes.Values)
            t.Size = new Vector2(TAB_W, TAB_H);
    }

    /// <summary>Shows the Snapshot's items and spells; a Snapshot without them leaves the last shown.</summary>
    public void Apply(Dictionary s)
    {
        foreach (string k in new[] { "invent", "spells", "status" })
        {
            if (s.TryGetValue(k, out var val))
                _snap[k] = val;
        }

        _inventByLetter.Clear();
        if (_snap.TryGetValue("invent", out var invVar))
        {
            var invArr = invVar.AsGodotArray();
            for (int i = 0; i < invArr.Count; i++)
            {
                var it = invArr[i].AsGodotDictionary();
                _inventByLetter[it["letter"].AsString()] = it;
            }
        }

        _spellsByLetter.Clear();
        if (_snap.TryGetValue("spells", out var spVar))
        {
            var spArr = spVar.AsGodotArray();
            for (int i = 0; i < spArr.Count; i++)
            {
                var sp = spArr[i].AsGodotDictionary();
                _spellsByLetter[sp["letter"].AsString()] = sp;
            }
        }

        _coreSnap = SnapshotParser.Parse(_snap);
        DrawBar();
    }

    public void apply(Dictionary s) => Apply(s);

    private Button MakeArrow(string text, Vector2 at, int step)
    {
        var b = new TipButton
        {
            Text = text,
            Position = at,
            Size = new Vector2(22, 20),
            TooltipText = step > 0 ? "Next page\nPgDn" : "Previous page\nPgUp",
        };
        HudButton.Style(b, ButtonKind.Row, HudTheme.TextSmall);
        HudButton.SetPadding(b, HudTheme.SpaceXs);
        b.AddThemeColorOverride("font_hover_color", HudTheme.HoverGold); // a command on the bar, not a list line: the faint Row hover alone is too little
        b.FocusMode = FocusModeEnum.None; // the pad turns pages with the D-pad
        b.Pressed += () => Turn(step);
        AddChild(b);
        return b;
    }

    /// <summary>Turns `step` pages, within the tab's pages.</summary>
    public void Turn(int step)
    {
        _page = Mathf.Clamp(_page + step, 0, Pages() - 1);
        CloseEdit();
        DrawBar();
    }

    public void turn(int step) => Turn(step);

    public int Page() => _page;
    public int page() => Page();

    public bool ArrowsVisible() => _next.Visible;
    public bool arrows_visible() => ArrowsVisible();

    /// <summary>The ▸ button (for input and tests).</summary>
    public Control NextArrow() => _next;
    public Control next_arrow() => NextArrow();

    private int Pages() => HotbarSlots.Pages(_coreSnap, _tab, GetCommon(), GetPins());

    public int PageCount() => Pages();
    public int page_count() => PageCount();

    /// <summary>Hotbar Chord badges: slot index → the face button ("A", "B", "X", "Y") that uses it.</summary>
    public void ShowBadges(IReadOnlyDictionary<int, string> badges)
    {
        for (int i = 0; i < _badges.Count; i++)
        {
            string b = badges.TryGetValue(i, out var t) ? t : "";
            _badges[i].Text = b;
            _badges[i].Visible = b != "";
            if (b != "")
                ((StyleBoxFlat)_badges[i].GetThemeStylebox("normal")).BgColor = BadgeColors[b];
        }
    }

    /// <summary>The face button shown on slot i, or "".</summary>
    public string Badge(int i) => _badges[i].Visible ? _badges[i].Text : "";
    public string badge(int i) => Badge(i);

    private static readonly System.Collections.Generic.Dictionary<string, Color> BadgeColors = new()
    {
        ["A"] = new Color(0.30f, 0.62f, 0.22f),
        ["B"] = new Color(0.72f, 0.22f, 0.18f),
        ["X"] = new Color(0.22f, 0.42f, 0.78f),
        ["Y"] = new Color(0.80f, 0.64f, 0.16f),
    };

    private static Label MakeBadge()
    {
        var l = HudText.Make(TextRole.Count, color: Colors.White);
        var sb = new StyleBoxFlat { BgColor = BadgeColors["A"] };
        sb.SetCornerRadiusAll(7);
        sb.SetBorderWidthAll(1);
        sb.BorderColor = new Color(0.1f, 0.08f, 0.06f);
        l.AddThemeStyleboxOverride("normal", sb);
        l.HorizontalAlignment = HorizontalAlignment.Center;
        l.VerticalAlignment = VerticalAlignment.Center;
        l.Size = new Vector2(15, 15);
        l.MouseFilter = MouseFilterEnum.Ignore;
        l.Visible = false;
        return l;
    }

    public string Tab() => _tab;
    public string tab() => Tab();

    public void SetTab(string t)
    {
        _tab = t;
        _page = 0;
        DrawBar();
    }

    public void set_tab(string t) => SetTab(t);

    /// <summary>The tab's clickable box (for input and tests).</summary>
    public Control TabNode(string t) => _tabNodes[t];
    public Control tab_node(string t) => TabNode(t);

    /// <summary>Slot i's box (for input and tests).</summary>
    public Control SlotNode(int i) => _slotNodes[i];
    public Control slot_node(int i) => SlotNode(i);

    /// <summary>The slots shown now, as HotbarSlots gives them.</summary>
    public Godot.Collections.Array Slots() => _slots;
    public Godot.Collections.Array slots() => Slots();

    /// <summary>F1–F12 press their slot; true when the key was the hotbar's.</summary>
    public bool HandleKey(InputEventKey e)
    {
        if (!e.Pressed || e.Echo)
            return false;
        if (e.Keycode >= Key.F1 && e.Keycode <= Key.F12)
        {
            Press((int)(e.Keycode - Key.F1));
            return true;
        }
        if (e.Keycode is Key.Pageup or Key.Pagedown)
        {
            Turn(e.Keycode == Key.Pagedown ? 1 : -1);
            return true;
        }
        return false;
    }

    public bool handle_key(InputEventKey e) => HandleKey(e);

    /// <summary>Slot i sends its entry out, unless it is empty or faded.</summary>
    public void Press(int i)
    {
        if (i < 0 || i >= _slots.Count)
            return;
        var e = _slots[i].AsGodotDictionary();
        if (e.Count == 0 || (e.TryGetValue("faded", out var fVar) && fVar.AsBool()))
            return;
        HudTheme.PunchSlot(_slotNodes[i], _slotMats[i]);
        EmitSignal(SignalName.chosen, e);
    }

    public void press(int i) => Press(i);

    /// <summary>Opens slot i's edit list: Pin or Unpin for an item or spell, "Change to…" in Common.</summary>
    public void OpenEdit(int i)
    {
        CloseEdit();
        Dictionary e = i >= 0 && i < _slots.Count ? _slots[i].AsGodotDictionary() : new Dictionary();
        var lines = new List<(string Label, Action Act, bool KeepOpen)>();
        int n = _page * HotbarSlots.Slots + i;

        if (_tab == "common")
        {
            lines.Add(("Change to…", () => OpenChange(i), true));
        }
        else if (e.TryGetValue("pinned", out var pinVar) && pinVar.AsBool())
        {
            lines.Add(("Unpin", () => UnpinStore(Character(), _tab, n), false));
        }
        else if (e.Count > 0)
        {
            string letter = e.TryGetValue("item", out var itemVar)
                ? itemVar.AsGodotDictionary()["letter"].AsString()
                : e["spell"].AsGodotDictionary()["letter"].AsString();
            lines.Add(("Pin", () => SetPinStore(Character(), _tab, n, letter), false));
        }

        if (lines.Count == 0)
            return;
        ShowEdit(i, lines, 1);
    }

    public void open_edit(int i) => OpenEdit(i);

    /// <summary>What sits right over the bar (the Vitals): the edit list opens above it, not on it.</summary>
    public Func<Rect2>? Above { get; set; }

    public bool EditOpen() => _editSlot >= 0;
    public bool edit_open() => EditOpen();

    public Godot.Collections.Array EditLabels()
    {
        var result = new Godot.Collections.Array();
        foreach (var line in _edit)
            result.Add(line.Label);
        return result;
    }

    public Godot.Collections.Array edit_labels() => EditLabels();

    /// <summary>Picks line j of the open edit list.</summary>
    public void PickEdit(int j)
    {
        if (j < 0 || j >= _edit.Count)
            return;
        var (_, act, keepOpen) = _edit[j];
        if (!keepOpen)
            CloseEdit();
        act();
        DrawBar();
    }

    public void pick_edit(int j) => PickEdit(j);

    public void CloseEdit()
    {
        _editSlot = -1;
        _edit.Clear();
        _menu.Hide();
    }

    public void close_edit() => CloseEdit();

    /// <summary>The open edit list on screen (empty when shut).</summary>
    public Rect2 EditRect() => _menu.Visible ? _menu.GetGlobalRect() : new Rect2();

    /// <summary>The Change to… list: Empty, then every Command.</summary>
    private void OpenChange(int i)
    {
        var lines = new List<(string Label, Action Act, bool KeepOpen)>
        {
            ("Empty", () => SetCommon(i, ""), false),
        };
        foreach (var c in HotbarSlots.Catalogue())
        {
            string label = c.Label;
            lines.Add((label, () => SetCommon(i, label), false));
        }
        ShowEdit(i, lines, 4);
    }

    private void SetCommon(int i, string label)
    {
        CloseEdit();
        SetCommonStore(_page * HotbarSlots.Slots + i, label);
    }

    private void ShowEdit(int i, List<(string Label, Action Act, bool KeepOpen)> lines, int columns)
    {
        _editSlot = i;
        _edit.Clear();
        _edit.AddRange(lines);

        foreach (Node c in _menuBox.GetChildren())
        {
            _menuBox.RemoveChild(c);
            c.QueueFree();
        }
        _menuBox.Columns = columns;

        for (int j = 0; j < lines.Count; j++)
        {
            int idx = j;
            var b = new Button
            {
                Text = lines[j].Label,
                Alignment = HorizontalAlignment.Left,
            };
            HudButton.Style(b, ButtonKind.Row, HudTheme.TextBody);
            b.Pressed += () => PickEdit(idx);
            _menuBox.AddChild(b);
        }

        _menu.ResetSize();
        Vector2 sz = _menu.GetCombinedMinimumSize();
        float x = Mathf.Clamp(_slotNodes[i].Position.X, 0.0f, WIDTH - sz.X);
        // TipGap over the slot, and over the Vitals where they overlap: never on the HP numbers.
        float top = 0;
        if (Above?.Invoke() is { } r)
        {
            float gx = GlobalPosition.X + x;
            if (gx < r.End.X && gx + sz.X > r.Position.X)
                top = Mathf.Min(top, r.Position.Y - GlobalPosition.Y);
        }
        _menu.Position = new Vector2(x, top - sz.Y - HudTheme.TipGap);
        _menu.Show();
    }

    public override void _Notification(int what)
    {
        if (what == NotificationDragBegin)
        {
            _clickSlot = -1; // the release ends a drag, not a click
            _pressSlot = -1;
            SetProcess(true);
        }
        else if (what == NotificationDragEnd)
        {
            if (_dragSource is not null)
                _dragSource.Modulate = Colors.White;
            if (_dragged is not null && !GetViewport().GuiIsDragSuccessful())
                DropOffBar(_dragged);
            _dragged = null;
            _dragSource = null;
            Highlight(-1);
        }
    }

    /// <summary>What a drag from slot i carries, with its copy under the pointer; empty slots don't drag.</summary>
    private Variant DragFromSlot(int i)
    {
        if (i >= _slots.Count)
            return default;
        var e = _slots[i].AsGodotDictionary();
        if (e.Count == 0)
            return default;
        CloseEdit();
        bool pinned = e.TryGetValue("pinned", out var pinVar) && pinVar.AsBool();
        var data = new Dictionary
        {
            ["kind"] = "slot",
            ["tab"] = _tab,
            ["n"] = _page * HotbarSlots.Slots + i,
            ["pinned"] = pinned,
            ["letter"] = "",
        };

        string glyph, letter = "";
        Color color = HudTheme.GoldAccent;
        if (e.TryGetValue("item", out var itemVar))
        {
            var it = itemVar.AsGodotDictionary();
            letter = it["letter"].AsString();
            glyph = it["glyph_ch"].AsString();
            color = NetHackPalette.At(it["glyph_color"].AsInt32());
        }
        else if (e.TryGetValue("spell", out var spellVar))
        {
            var sp = spellVar.AsGodotDictionary();
            letter = sp["letter"].AsString();
            glyph = "✦";
            color = SchoolColors.TryGetValue(sp["school"].AsString(), out var sc) ? sc : HudTheme.ParchmentText;
        }
        else
        {
            string label = e["label"].AsString();
            glyph = Icons.TryGetValue(label, out var ic) ? ic : (label.Length > 0 ? label[..1] : "");
            if (pinned)
                letter = label; // a faded pin: its letter is the label
        }
        data["letter"] = letter;

        bool removable = _tab == "common" || pinned;
        Func<bool>? offBar = removable ? () => !GetGlobalRect().HasPoint(GetGlobalMousePosition()) : null;
        if (GetViewport().GuiIsDragging())
            SetDragPreview(new DragGhost(glyph, color, letter, offBar, _tab == "common" ? "✕ Empty" : "✕ Unpin"));
        _dragged = data;
        _dragSource = _slotNodes[i];
        _dragSource.Modulate = new Color(1, 1, 1, 0.35f);
        return data;
    }

    /// <summary>Pins a pack item on slot i, as a dropped item would (the pack column that dragged them is gone; tests).</summary>
    public void PinItem(int i, string letter) => DropOnSlot(i, new Dictionary { ["kind"] = "item", ["letter"] = letter });

    /// <summary>A drop on slot i: an item pins in Items, a slot moves (a pin there swaps back).</summary>
    private void DropOnSlot(int i, Dictionary d)
    {
        string kind = d.TryGetValue("kind", out var k) ? k.AsString() : "";
        if (kind == "item")
        {
            if (_tab != "items")
                SetTab("items");
            SetPinStore(Character(), "items", _page * HotbarSlots.Slots + i, d["letter"].AsString());
        }
        else if (kind == "slot" && d["tab"].AsString() == _tab)
        {
            int from = d["n"].AsInt32();
            int to = _page * HotbarSlots.Slots + i;
            if (from == to)
                return;
            if (_tab == "common")
                _coreStore.MoveCommon(from, to);
            else if (d["pinned"].AsBool())
                _coreStore.MovePin(Character(), _tab, from, to);
            else
                SetPinStore(Character(), _tab, to, d["letter"].AsString());
        }
        DrawBar();
    }

    /// <summary>A slot dropped anywhere but the bar: a pin unpins, a Common slot empties.</summary>
    private void DropOffBar(Dictionary d)
    {
        if (d["tab"].AsString() != _tab)
            return;
        int n = d["n"].AsInt32();
        if (_tab == "common")
            SetCommonStore(n, "");
        else if (d["pinned"].AsBool())
            UnpinStore(Character(), _tab, n);
        DrawBar();
    }

    /// <summary>Lights slot i gold as a drop target (-1: none).</summary>
    private void Highlight(int i)
    {
        for (int j = 0; j < _slotMats.Count; j++)
            _slotMats[j].SetShaderParameter("active_t", j == i ? 1.0f : 0.0f);
    }

    public override void _Process(double delta)
    {
        if (GetViewport().GuiIsDragging())
        {
            int over = -1;
            Variant data = GetViewport().GuiGetDragData();
            if (data.VariantType == Variant.Type.Dictionary)
            {
                Vector2 m = GetGlobalMousePosition();
                for (int j = 0; j < _slotNodes.Count; j++)
                {
                    if (_slotNodes[j].GetGlobalRect().HasPoint(m))
                        over = j;
                }
            }
            Highlight(over);
            return;
        }
        if (_pressSlot < 0 || _pressOpened)
        {
            SetProcess(false);
            return;
        }
        if (Time.GetTicksMsec() - _pressMsec >= (ulong)(LONG_PRESS * 1000))
        {
            _pressOpened = true;
            SetProcess(false);
            OpenEdit(_pressSlot);
        }
    }

    private void OnSlotInput(InputEvent e, int i)
    {
        if (e.Device == InputEvent.DeviceIdEmulation)
            return;
        if (e is InputEventMouseButton mb && mb.ButtonIndex == MouseButton.Left)
        {
            AcceptEvent();
            if (mb.Pressed)
            {
                _clickSlot = i; // a drag may start from here: act on release
            }
            else if (_clickSlot == i)
            {
                _clickSlot = -1;
                CloseEdit();
                Press(i);
            }
        }
        else if (e is InputEventMouseButton mbR && mbR.Pressed && mbR.ButtonIndex == MouseButton.Right)
        {
            AcceptEvent();
            OpenEdit(i);
        }
        else if (e is InputEventScreenTouch st && st.Pressed)
        {
            AcceptEvent();
            _pressSlot = i;
            _pressMsec = Time.GetTicksMsec();
            _pressOpened = false;
            SetProcess(true);
        }
        else if (e is InputEventScreenTouch && _pressSlot >= 0)
        {
            AcceptEvent();
            bool tapped = !_pressOpened;
            _pressSlot = -1;
            _pressOpened = false;
            SetProcess(false);
            if (tapped)
            {
                CloseEdit();
                Press(i);
            }
        }
    }

    /// <summary>The character's name, for the pins: the status title up to " the ".</summary>
    public string Character()
    {
        string title = "";
        if (_snap.TryGetValue("status", out var stVar))
        {
            var st = stVar.AsGodotDictionary();
            if (st.TryGetValue("title", out var tVar))
                title = tVar.AsString();
        }
        int p = title.IndexOf(" the ", StringComparison.Ordinal);
        return p > 0 ? title[..p] : title;
    }

    public string character() => Character();

    private IReadOnlyList<string> GetCommon() => _coreStore.Common();

    private System.Collections.Generic.Dictionary<int, string> GetPins()
    {
        if (_tab == "common")
            return new System.Collections.Generic.Dictionary<int, string>();
        return _coreStore.Pins(Character(), _tab);
    }

    private void SetCommonStore(int n, string label) => _coreStore.SetCommon(n, label);
    private void SetPinStore(string ch, string tab, int n, string letter) => _coreStore.SetPin(ch, tab, n, letter);
    private void UnpinStore(string ch, string tab, int n) => _coreStore.Unpin(ch, tab, n);

    private void DrawBar()
    {
        var common = GetCommon();
        var pins = GetPins();
        int pages = HotbarSlots.Pages(_coreSnap, _tab, common, pins);
        _page = Mathf.Min(_page, pages - 1); // the pack shrank
        var built = HotbarSlots.Build(_coreSnap, _tab, common, pins, _page);

        _slots = new Godot.Collections.Array();
        for (int i = 0; i < built.Length; i++)
        {
            var entry = built[i];
            if (entry is null)
            {
                _slots.Add(new Dictionary());
            }
            else
            {
                var d = ItemText.ToEntryDict(entry);
                if (entry.Item is not null && _inventByLetter.TryGetValue(entry.Item.Letter, out var itemDict))
                    d["item"] = itemDict;
                if (entry.Spell is not null && _spellsByLetter.TryGetValue(entry.Spell.Letter, out var spellDict))
                    d["spell"] = spellDict;
                _slots.Add(d);
            }
        }

        _prev.Visible = pages > 1;
        _next.Visible = pages > 1;
        _pageLabel.Visible = pages > 1;
        _pageLabel.Text = $"{_page + 1}/{pages}";

        foreach (string t in TABS)
        {
            HudButton.SetSelected(_tabNodes[t], t == _tab);
        }

        for (int i = 0; i < _slotNodes.Count; i++)
            DrawSlot(_slotNodes[i], _slotMats[i], i, _slots[i].AsGodotDictionary());
    }

    private void DrawSlot(HotbarSlotTile node, ShaderMaterial mat, int i, Dictionary e)
    {
        foreach (Node c in node.GetChildren())
            c.QueueFree();

        node.Entry = e;
        node.TooltipText = SlotTip(e, i);

        bool faded = e.TryGetValue("faded", out var fVar) && fVar.AsBool();
        bool pinned = e.TryGetValue("pinned", out var pinVar) && pinVar.AsBool();
        float letterX = HudTheme.TilePad - 1 + (pinned ? 12 : 0); // the item letter top left, after the pin
        bool hasEntry = e.Count > 0 && !faded;
        mat.SetShaderParameter("filled", hasEntry ? 1.0f : 0.0f);
        mat.SetShaderParameter("border_color", hasEntry ? HudTheme.BronzeMid : HudTheme.BronzeDark);

        if (e.TryGetValue("item", out var itemVar))
        {
            var it = itemVar.AsGodotDictionary();
            string glyphCh = it["glyph_ch"].AsString();
            int glyphColor = it["glyph_color"].AsInt32();
            string letter = it["letter"].AsString();
            long qty = it["quantity"].AsInt64();
            string label = e["label"].AsString();

            node.AddChild(MakeGlyph(glyphCh, NetHackPalette.At(glyphColor), new Rect2(0, 2, SLOT, LABEL_Y - 2)));
            node.AddChild(FitLabel(MakeLabel(ItemText.Capitalise(label), TextRole.SlotLabel, null, new Rect2(1, LABEL_Y, SLOT - 2, LABEL_H))));
            node.AddChild(MakeLabel(letter, TextRole.Caption, null, new Rect2(letterX, 2, 12, 12), HorizontalAlignment.Left));
            if (qty > 1)
                node.AddChild(MakeLabel($"×{qty}", TextRole.Count, null, new Rect2(0, 16, SLOT - 4, 12), HorizontalAlignment.Right));
        }
        else if (e.TryGetValue("spell", out var spellVar))
        {
            var sp = spellVar.AsGodotDictionary();
            string school = sp["school"].AsString();
            int pw = sp["pw"].AsInt32();
            string letter = sp["letter"].AsString();
            Color schoolColor = SchoolColors.TryGetValue(school, out var sc) ? sc : HudTheme.ParchmentText;

            var svg = HudTheme.MakeIconRect("cmd_cast", new Vector2(ICON, ICON), schoolColor);
            if (svg != null)
            {
                svg.Position = new Vector2((SLOT - ICON) * 0.5f, ICON_Y);
                node.AddChild(svg);
            }
            else
            {
                node.AddChild(MakeGlyph("✦", schoolColor, new Rect2(0, 2, SLOT, LABEL_Y - 2)));
            }
            node.AddChild(MakeLabel($"{pw} Pw", TextRole.SlotLabel, HudTheme.ManaBlue, new Rect2(0, LABEL_Y, SLOT, LABEL_H)));
            node.AddChild(MakeLabel(letter, TextRole.Caption, null, new Rect2(letterX, 2, 12, 12), HorizontalAlignment.Left));
        }
        else if (faded)
        {
            node.AddChild(MakeLabel(e["label"].AsString(), TextRole.SlotLabel, HudTheme.MutedSepia, new Rect2(0, 0, SLOT, SLOT_H - 10)));
        }
        else if (e.Count > 0)
        {
            string label = e["label"].AsString();
            string shortLabel = ShortLabels.TryGetValue(label, out var sl) ? sl : label;
            TextureRect? svg = CommandIconNames.TryGetValue(label, out var iconKey)
                ? HudTheme.MakeIconRect(iconKey, new Vector2(ICON, ICON), HudTheme.GoldAccent)
                : null;
            if (svg != null)
            {
                svg.Position = new Vector2((SLOT - ICON) * 0.5f, ICON_Y);
                node.AddChild(svg);
            }
            else
            {
                string icon = Icons.TryGetValue(label, out var ic) ? ic : (label.Length > 0 ? label[..1] : "");
                node.AddChild(MakeGlyph(icon, HudTheme.GoldAccent, new Rect2(0, 2, SLOT, LABEL_Y - 2)));
            }
            node.AddChild(FitLabel(MakeLabel(shortLabel, TextRole.SlotLabel, null, new Rect2(1, LABEL_Y, SLOT - 2, LABEL_H))));
        }

        if (pinned)
        {
            var pinSvg = HudTheme.MakeIconRect("badge_pin", new Vector2(10, 10), HudTheme.GoldAccent);
            if (pinSvg != null)
            {
                pinSvg.Position = new Vector2(HudTheme.TilePad - 1, 4);
                node.AddChild(pinSvg);
            }
            else
            {
                node.AddChild(MakeLabel("◆", TextRole.Caption, HudTheme.GoldAccent, new Rect2(HudTheme.TilePad - 1, 2, 11, 11)));
            }
        }

        var fkey = HudButton.Keycap($"F{i + 1}", hasEntry ? HudTheme.BronzeMid : HudTheme.BronzeDark, 1.5f);
        if (!hasEntry)
            fkey.Modulate = new Color(1, 1, 1, 0.55f);
        HudButton.PlaceKeycap(node, fkey);
    }

    /// <summary>The slot's tip: an item's own tip, a spell's numbers, a Command's name; the F-key last.</summary>
    private static string SlotTip(Dictionary e, int i)
    {
        if (e.Count == 0)
            return "";
        if (e.TryGetValue("item", out var itemVar))
            return ItemVerbs.Tip(ItemText.ToInventoryItem(itemVar.AsGodotDictionary()));
        string key = $"F{i + 1}";
        if (e.TryGetValue("spell", out var spellVar))
        {
            var sp = spellVar.AsGodotDictionary();
            return $"{sp["name"].AsString()}\nLevel {sp["level"].AsInt32()} {sp["school"].AsString()}\n{sp["pw"].AsInt32()} Pw · {sp["fail"].AsInt32()}% fail · {key}";
        }
        string label = e["label"].AsString();
        if (e.TryGetValue("faded", out var fVar) && fVar.AsBool())
            return $"{label}: not in the pack\n{key}";
        return $"{label}\n{key}";
    }

    /// <summary>A slot name a size down (to 9 px) until it clears the slot's frame by TilePad - 2 a side.</summary>
    private static Label FitLabel(Label l)
    {
        float room = SLOT - 2 * (HudTheme.TilePad - 2);
        Font font = l.GetThemeFont("font");
        int px = l.GetThemeFontSize("font_size");
        while (px > 9 && font.GetStringSize(l.Text, HorizontalAlignment.Left, -1, px).X > room)
            px--;
        l.AddThemeFontSizeOverride("font_size", px);
        return l;
    }

    /// <summary>A glyph (or a text icon) in the room above a slot's name, at GlyphSlot.</summary>
    private static Label MakeGlyph(string text, Color color, Rect2 rect)
    {
        var l = MakeLabel(text, TextRole.ItemName, color, rect);
        l.AddThemeFontSizeOverride("font_size", HudTheme.GlyphSlot);
        return l;
    }

    private static Label MakeLabel(string text, TextRole role, Color? color, Rect2 rect, HorizontalAlignment align = HorizontalAlignment.Center)
    {
        var l = HudText.Make(role, text, color);
        l.HorizontalAlignment = align;
        l.VerticalAlignment = VerticalAlignment.Center;
        l.ClipText = true; // before Size: an unclipped label grows to its text and drifts off centre
        l.TextOverrunBehavior = TextServer.OverrunBehavior.TrimEllipsis;
        l.Position = rect.Position;
        l.Size = rect.Size;
        l.Ready += () => l.Size = rect.Size; // out of the tree it measures with the default font, too tall
        return l;
    }
}

/// <summary>A slot, holding its entry for the tip.</summary>
public partial class HotbarSlotTile : DragTile
{
    public Dictionary Entry { get; set; } = new();

    public override GodotObject _MakeCustomTooltip(string forText)
    {
        if (Entry.TryGetValue("item", out var itemVar))
            return ItemText.TipPanel(itemVar.AsGodotDictionary());
        return HudTip.Panel(forText);
    }
}
