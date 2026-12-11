using System.Collections.Generic;
using System.Linq;
using Godot;
using NetHack3D.Core;

namespace NetHack3D;

/// <summary>
/// The Character sheet (Ctrl-X, or the Hub's ↑ view): full screen over the blurred world, under the views' tabs. On the left the paper
/// doll, slots laid out like a body with the weapons in a row below, empty slots faded; on the
/// right Str..Cha, AC, level, XP, alignment, hunger and conditions over the Core's attributes text.
/// </summary>
public partial class CharacterSheetView : CanvasLayer
{
    /// <summary>A verb of the slot's list picked: the sheet has closed.</summary>
    public event System.Action<CommandEntry>? Chosen;

    private static readonly Color Faded = new(HudTheme.ParchmentText, 0.35f);
    private static readonly Color EmptySlot = new(HudTheme.MutedSepia, 0.28f); // an empty slot's icon or glyph
    private static readonly Color AcColor = new(0.84f, 0.88f, 0.94f); // near LevelInfo's two AC colours (ticket 52, decision 4)
    private const float BodySlot = 64; // a doll slot's side
    private const float WeaponSlot = 58; // a weapon row slot's side
    private const float CaptionOverhang = 24; // a slot's caption may run this much wider than the slot
    private const float FilledGlow = 0.25f; // a filled slot's resting glow (the slot shader's active_t)
    private const float HeadingGap = 10; // air above a heading in the attributes text
    private const float AbilityWidth = 72; // a Str..Cha box's least width
    private const int AbilityColumns = 6; // Str..Cha in one row
    private const int AbilityLineGap = -2; // the label and its figure drawn close
    private const int AbilityPadX = 8; // a Str..Cha box's frame to its words
    private const int AbilityPadTop = 5;
    private const int AbilityPadBottom = 6;
    private const int TextLineGap = 1; // between the attributes text's lines

    /// <summary>The body-shaped grid, 3 columns; "" leaves a cell empty.</summary>
    private static readonly string[] BodyGrid =
    {
        SlotId.Eyewear, SlotId.Helmet, SlotId.Amulet,
        SlotId.Cloak, SlotId.Body, SlotId.Shirt,
        SlotId.RingLeft, SlotId.Gloves, SlotId.RingRight,
        "", SlotId.Boots, "",
    };

    private static readonly string[] WeaponRow = { SlotId.Weapon, SlotId.Offhand, SlotId.AltWeapon, SlotId.Quiver };

    /// <summary>What an empty slot shows: the Glyph class of what goes there.</summary>
    private static readonly Dictionary<string, string> EmptyGlyph = new()
    {
        [SlotId.Weapon] = ")", [SlotId.Offhand] = "[", [SlotId.AltWeapon] = ")", [SlotId.Quiver] = ")", [SlotId.Helmet] = "[",
        [SlotId.Cloak] = "[", [SlotId.Body] = "[", [SlotId.Shirt] = "[", [SlotId.Gloves] = "[", [SlotId.Boots] = "[",
        [SlotId.Amulet] = "\"", [SlotId.RingLeft] = "=", [SlotId.RingRight] = "=", [SlotId.Eyewear] = "(",
    };

    /// <summary>An empty slot's Glyph class; "" (no glyph, no icon) for a slot added to CharacterSheet.SlotOrder without a glyph here.</summary>
    private static string EmptyGlyphOf(string id) => EmptyGlyph.TryGetValue(id, out var g) ? g : "";

    private readonly Control _root;
    private readonly PanelContainer _panel;
    private readonly Label _title;
    private readonly GridContainer _body;
    private readonly HBoxContainer _weapons;
    private readonly GridContainer _abilities;
    private readonly ScrollContainer _dollScroll;
    private readonly VBoxContainer _doll;
    private readonly VBoxContainer _right;
    private readonly HFlowContainer _info;
    private readonly VBoxContainer _text;
    private readonly ScrollContainer _scroll;
    private readonly Dictionary<string, Control> _slots = new();
    private readonly ContextList _verbs;
    private readonly Control _glow; // the keys' cursor: a gold frame, over the panel
    private readonly List<string[]> _rows = new(); // slot ids per screen row, for the keys' cursor
    private int _row;
    private int _col;
    private string _frameSlot = ""; // where the frame was drawn last, "" when hidden
    private IReadOnlyList<string> _lines = System.Array.Empty<string>();
    private CharacterSheet? _sheet;
    private readonly RichTextLabel _hint;

    public override void _EnterTree()
    {
        HudButton.PadKeysChanged += ShowHint;
        HudButton.PointerUsed += _glow.QueueRedraw;
        GetViewport().SizeChanged += Relayout;
    }

    public override void _ExitTree()
    {
        HudButton.PadKeysChanged -= ShowHint;
        HudButton.PointerUsed -= _glow.QueueRedraw;
        GetViewport().SizeChanged -= Relayout;
    }

    private void ShowHint() => HudText.SetKeyHint(_hint, HudButton.PadKeys()
        ? HudText.JoinHints("{D-pad}: slot", "{Ⓐ} its verbs", ViewTabs.HintTail(true))
        : HudText.JoinHints("{Click} a slot for its verbs", ViewTabs.HintTail(false, "Ctrl-X")));

    public CharacterSheetView()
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
        var row = new HBoxContainer();
        row.AddThemeConstantOverride("separation", HudTheme.SpaceXxl);
        _panel.AddChild(row);

        var doll = _doll = new VBoxContainer();
        doll.AddThemeConstantOverride("separation", HudTheme.SpaceM);
        // The doll scrolls in a short window (a phone); the keys' cursor brings its slot into view.
        _dollScroll = new ScrollContainer { HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled };
        _dollScroll.AddChild(doll);
        row.AddChild(_dollScroll);
        _title = HudText.Make(TextRole.Title);
        doll.AddChild(_title);
        _body = new GridContainer { Columns = 3 };
        _body.AddThemeConstantOverride("h_separation", HudTheme.SpaceL);
        _body.AddThemeConstantOverride("v_separation", HudTheme.SpaceM);
        doll.AddChild(_body);
        doll.AddChild(HudTheme.Divider());
        _weapons = new HBoxContainer();
        _weapons.AddThemeConstantOverride("separation", HudTheme.TileGap);
        doll.AddChild(_weapons);

        var right = _right = new VBoxContainer { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill };
        right.AddThemeConstantOverride("separation", HudTheme.SectionGap);
        row.AddChild(right);
        _abilities = new GridContainer { Columns = AbilityColumns };
        _abilities.AddThemeConstantOverride("h_separation", HudTheme.TileGap);
        _abilities.AddThemeConstantOverride("v_separation", HudTheme.TileGap);
        right.AddChild(_abilities);
        _info = new HFlowContainer();
        _info.AddThemeConstantOverride("h_separation", HudTheme.SpaceXl);
        right.AddChild(_info);
        right.AddChild(HudTheme.Divider());
        _scroll = new ScrollContainer
        {
            SizeFlagsVertical = Control.SizeFlags.ExpandFill,
            HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled,
        };
        right.AddChild(_scroll);
        _text = new VBoxContainer { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill };
        _text.AddThemeConstantOverride("separation", TextLineGap);
        _scroll.AddChild(_text);
        _hint = HudText.KeyHint();
        right.AddChild(_hint);
        ShowHint();

        HudTheme.OnClickBeside(_root, CloseVerbs);
        _glow = new Control { MouseFilter = Control.MouseFilterEnum.Ignore };
        _glow.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
        _glow.Draw += () =>
        {
            _frameSlot = "";
            if (CursorShown() && _slots.TryGetValue(FocusedSlot(), out var t) && _dollScroll.GetGlobalRect().Encloses(t.GetGlobalRect()))
            {
                HudTheme.DrawGlow(_glow, t.GetGlobalRect());
                _frameSlot = FocusedSlot();
            }
        };
        _root.AddChild(_glow);
        _dollScroll.GetVScrollBar().ValueChanged += _ => _glow.QueueRedraw(); // the frame follows its slot as the doll scrolls
        _verbs = new ContextList();
        _verbs.Chosen += e =>
        {
            Close();
            Chosen?.Invoke(e);
        };
        _root.AddChild(_verbs);
    }

    public bool IsOpen() => Visible;

    /// <summary>The panel's rect on screen (for tests).</summary>
    public Rect2 PanelRect() => _panel.GetGlobalRect();

    /// <summary>Opens the sheet with the Core's Ctrl-X text lines and the Snapshot it came with.</summary>
    public void Open(Snapshot s, IReadOnlyList<string> attributeLines)
    {
        _lines = attributeLines;
        Apply(s);
        _row = _rows.Count - 1; // the weapon row
        _col = 0;
        Visible = true;
        Layout();
    }

    public void Close()
    {
        CloseVerbs();
        Visible = false;
    }

    /// <summary>Opens the Context list of a filled slot's item beside it; an empty slot opens nothing.</summary>
    private void OpenSlotVerbs(string id)
    {
        var item = _sheet?.Slots.FirstOrDefault(s => s.Id == id)?.Item;
        if (item == null || !_slots.TryGetValue(id, out var tile))
            return;
        HudTheme.PunchSlot(tile);
        _verbs.Open(item, tile.GetGlobalRect());
    }

    public bool VerbsOpen() => _verbs.IsOpen();

    /// <summary>The open Context list's verbs, in order.</summary>
    public Godot.Collections.Array VerbLabels() => _verbs.Labels();

    /// <summary>Picks verb i of the open Context list: the sheet closes and its keys go out.</summary>
    public void PickVerb(int i) => _verbs.Pick(i);

    private void CloseVerbs() => _verbs.Close();

    /// <summary>Whether the keys' gold frame shows on the focused slot: not after a click or a touch, until the keys or the pad again.</summary>
    private static bool CursorShown() => !HudButton.PointerLast();

    /// <summary>The slot the frame was last drawn on, "" while hidden (for tests).</summary>
    public string FrameSlot() => _frameSlot;

    /// <summary>The slot the keys' cursor is on (drawn or not).</summary>
    public string FocusedSlot() => _rows.Count == 0 ? "" : _rows[_row][Mathf.Clamp(_col, 0, _rows[_row].Length - 1)];

    /// <summary>The D-pad: along a row, or to the next row's slot nearest on screen.</summary>
    public void MoveCursor(int dx, int dy)
    {
        if (dy != 0)
        {
            int to = Mathf.Clamp(_row + dy, 0, _rows.Count - 1);
            if (to != _row)
            {
                float x = SlotRect(FocusedSlot()).GetCenter().X;
                _row = to;
                _col = 0;
                for (int i = 1; i < _rows[to].Length; i++)
                    if (Mathf.Abs(SlotRect(_rows[to][i]).GetCenter().X - x) < Mathf.Abs(SlotRect(_rows[to][_col]).GetCenter().X - x))
                        _col = i;
            }
        }
        else
            _col = Mathf.Clamp(_col + dx, 0, _rows[_row].Length - 1);
        if (_slots.TryGetValue(FocusedSlot(), out var slot))
            _dollScroll.EnsureControlVisible(slot);
        _glow.QueueRedraw();
    }

    /// <summary>
    /// A key while the sheet is open: the arrows walk the doll as the D-pad does (and stay put while a slot's
    /// verbs are open: those have focus), Enter/Space open the slot's verbs as Ⓐ, Esc closes them; false for any
    /// other key (Main closes the sheet and passes it on).
    /// </summary>
    public bool Key(InputEventKey k)
    {
        _glow.QueueRedraw(); // after a click the frame shows again
        switch (k.Keycode)
        {
            case Godot.Key.Up or Godot.Key.Down or Godot.Key.Left or Godot.Key.Right:
                if (!VerbsOpen())
                {
                    var d = PadInput.Dir(k.Keycode);
                    MoveCursor(d.X, d.Y);
                }
                return true;
            case var key when PadInput.IsAccept(key) && !VerbsOpen():
                Accept();
                return true;
            case Godot.Key.Escape when VerbsOpen():
                CloseVerbs();
                return true;
        }
        return false;
    }

    /// <summary>A pad button while the sheet is open; false for one that should close it and go on.</summary>
    public bool PadButton(JoyButton b)
    {
        _glow.QueueRedraw(); // after a click the frame shows again
        switch (b)
        {
            case JoyButton.DpadUp or JoyButton.DpadDown or JoyButton.DpadLeft or JoyButton.DpadRight:
                return true; // moved in MoveCursor, with repeat
            case JoyButton.A:
                Accept();
                return true;
            case JoyButton.B when VerbsOpen():
                CloseVerbs();
                return true;
            case JoyButton.B:
                Close();
                return true;
        }
        return false;
    }

    /// <summary>Ⓐ: the focused line of an open Context list; Ⓐ, Enter or Space with none open: the focused slot's list, its first line focused.</summary>
    private void Accept()
    {
        if (VerbsOpen())
            _verbs.PressFocused();
        else
        {
            OpenSlotVerbs(FocusedSlot());
            _verbs.FocusFirst();
        }
    }

    /// <summary>A slot's rect on screen (for input and tests).</summary>
    public Rect2 SlotRect(string id) => _slots.TryGetValue(id, out var c) ? c.GetGlobalRect() : default;

    /// <summary>Refreshes the doll and stats from a newer Snapshot; the attributes text stays. An open sheet that would
    /// show the same keeps its tiles.</summary>
    public void Apply(Snapshot s)
    {
        var sheet = CharacterSheet.Build(s, _lines);
        if (Visible && _sheet != null && sheet.SameAs(_sheet))
            return;
        _sheet = sheet;
        _title.Text = _sheet.Title != "" ? _sheet.Title : "Character";

        HudTheme.Clear(_body);
        HudTheme.Clear(_weapons);
        _slots.Clear();
        foreach (string id in BodyGrid)
            _body.AddChild(id == "" ? new Control() : SlotTile(Slot(id), BodySlot));
        foreach (string id in WeaponRow)
            _weapons.AddChild(SlotTile(Slot(id), WeaponSlot));
        _rows.Clear();
        for (int r = 0; r < BodyGrid.Length; r += 3)
            _rows.Add(BodyGrid.Skip(r).Take(3).Where(id => id != "").ToArray());
        _rows.Add(WeaponRow);
        _glow.QueueRedraw();

        HudTheme.Clear(_abilities);
        foreach (var (label, value) in _sheet.Abilities)
            _abilities.AddChild(AbilityBox(label, value));

        HudTheme.Clear(_info);
        AddInfoIcon("stat_ac", "AC " + _sheet.Ac, AcColor);
        AddInfo("Lvl " + _sheet.Level, HudTheme.GoldAccent);
        if (_sheet.Experience != "")
            AddInfo("XP " + _sheet.Experience, HudTheme.ParchmentText);
        AddInfo(_sheet.Alignment, HudTheme.ParchmentText);
        AddInfo(_sheet.Hunger, HudTheme.ParchmentText);
        if (_sheet.Conditions.Count == 0)
            AddInfo("No conditions", Faded);
        else
            AddInfo(string.Join(" · ", _sheet.Conditions), HudTheme.StatusBad);

        HudTheme.Clear(_text);
        foreach (var line in _sheet.Attributes)
        {
            if (line.IsHeading && _text.GetChildCount() > 0)
                _text.AddChild(new Control { CustomMinimumSize = new Vector2(0, HeadingGap) });
            var l = HudText.Make(line.IsHeading ? TextRole.Heading : TextRole.Body);
            l.Text = line.Text;
            l.AutowrapMode = TextServer.AutowrapMode.WordSmart;
            l.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
            _text.AddChild(l);
        }
        if (Visible)
            Layout();
    }

    /// <summary>A slot's tooltip: the worn item's full name, or the slot's name when empty.</summary>
    public string SlotTip(string id) => _slots.TryGetValue(id, out var c) ? c.TooltipText : "";

    public bool SlotEmpty(string id) => _sheet?.Slots.FirstOrDefault(s => s.Id == id)?.Item == null;

    public string AttributesText() =>
        _sheet == null ? "" : string.Join("\n", _sheet.Attributes.Select(a => a.Text));

    private void Relayout()
    {
        if (Visible)
            Layout();
    }

    private DollSlot Slot(string id) => _sheet!.Slots.First(s => s.Id == id);

    private Control SlotTile(DollSlot slot, float size)
    {
        var it = slot.Item;
        var col = new VBoxContainer { MouseFilter = Control.MouseFilterEnum.Ignore };
        col.AddThemeConstantOverride("separation", HudTheme.RowGap);
        var tile = new TipPanelContainer
        {
            CustomMinimumSize = new Vector2(size, size),
            TooltipText = it?.Name ?? slot.Name + " (empty)",
        };
        var mat = HudTheme.ApplySlotShader(
            tile,
            it != null ? HudTheme.BronzeMid : HudTheme.BronzeDark,
            filled: it != null,
            borderPx: it != null ? HudTheme.SlotBorderStrong : HudTheme.SlotBorderFaint,
            cornerRadius: HudTheme.SlotRadius);
        if (it != null)
            mat.SetShaderParameter("active_t", FilledGlow);
        HudTheme.AttachSlotJuice(tile, mat);
        string id = slot.Id;
        HudTheme.TapOnRelease(tile, () => OpenSlotVerbs(id)); // like an inventory tile; a drag scrolls the doll
        // What is worn there: its icon in gold (the glyph for Other); empty, the slot's icon faded.
        string empty = EmptyGlyphOf(slot.Id);
        var g = it != null
            ? ItemText.Mark(it, HudTheme.IconCommand, HudTheme.GoldAccent, HudTheme.GlyphDoll)
            : ItemText.Mark(ItemText.SlotIcon(slot.Id, empty), HudTheme.IconCommand, EmptySlot, empty, EmptySlot, HudTheme.GlyphDoll);
        g.MouseFilter = Control.MouseFilterEnum.Ignore;
        var centre = new CenterContainer { MouseFilter = Control.MouseFilterEnum.Ignore };
        centre.AddChild(g);
        tile.AddChild(centre);
        col.AddChild(tile);
        _slots[slot.Id] = tile;

        var caption = HudText.Make(TextRole.SlotLabel, color: it != null ? HudTheme.ParchmentText : Faded);
        caption.Text = it != null ? ItemsList.ShortName(it.Name) : slot.Name;
        caption.HorizontalAlignment = HorizontalAlignment.Center;
        caption.CustomMinimumSize = new Vector2(size + CaptionOverhang, 0);
        caption.ClipText = true;
        caption.TextOverrunBehavior = TextServer.OverrunBehavior.TrimEllipsis;
        col.AddChild(caption);
        return col;
    }

    private static Control AbilityBox(string label, string value)
    {
        var p = new PanelContainer { CustomMinimumSize = new Vector2(AbilityWidth, 0) };
        HudTheme.ApplySlotShader(p, HudTheme.BronzeMid, filled: true, borderPx: HudTheme.SlotBorder, cornerRadius: HudTheme.SlotRadius);
        p.AddThemeStyleboxOverride("panel", HudTheme.TexturedBox(AbilityPadX, AbilityPadTop, AbilityPadX, AbilityPadBottom));
        var v = new VBoxContainer();
        v.AddThemeConstantOverride("separation", AbilityLineGap);
        var a = HudText.Make(TextRole.Caption, color: HudTheme.BronzeBright);
        a.Text = label;
        a.HorizontalAlignment = HorizontalAlignment.Center;
        var b = HudText.Make(TextRole.Figure, color: HudTheme.ParchmentText);
        b.Text = value;
        b.HorizontalAlignment = HorizontalAlignment.Center;
        v.AddChild(a);
        v.AddChild(b);
        p.AddChild(v);
        return p;
    }

    private void AddInfoIcon(string iconName, string text, Color c)
    {
        var box = new HBoxContainer { MouseFilter = Control.MouseFilterEnum.Ignore };
        box.AddThemeConstantOverride("separation", HudTheme.SpaceS);
        var icon = HudTheme.MakeIconRect(iconName, HudTheme.IconBadgeSize, c);
        if (icon != null)
        {
            icon.SizeFlagsVertical = Control.SizeFlags.ShrinkCenter;
            box.AddChild(icon);
        }
        var l = HudText.Make(TextRole.Row, color: c);
        l.Text = icon != null ? text : "⛨ " + text;
        box.AddChild(l);
        _info.AddChild(box);
    }

    private void AddInfo(string text, Color c)
    {
        if (text == "")
            return;
        var l = HudText.Make(TextRole.Row, color: c);
        l.Text = text;
        _info.AddChild(l);
    }

    /// <summary>Str..Cha in a row over the text, or on a phone in two rows under the title, in the doll's scroll.</summary>
    private void PlaceAbilities(bool compact)
    {
        var parent = compact ? _doll : _right;
        if (_abilities.GetParent() == parent)
            return;
        _abilities.GetParent().RemoveChild(_abilities);
        parent.AddChild(_abilities);
        parent.MoveChild(_abilities, compact ? 1 : 0);
        _abilities.Columns = compact ? AbilityColumns / 2 : AbilityColumns;
    }

    /// <summary>A Hub view: the whole screen under the views' title bar.</summary>
    private void Layout()
    {
        var vp = _root.GetViewportRect().Size;
        var r = ViewTabs.ViewRect(vp);
        bool compact = HudTheme.Compact(vp);
        PlaceAbilities(compact);
        if (compact)
            ViewTabs.FitPanel(_panel, r, _scroll, r.Size.X); // the text takes the room the doll leaves
        else
            ViewTabs.FitPanel(_panel, r); // as wide as the sheet's text
        _glow.QueueRedraw();
    }
}
