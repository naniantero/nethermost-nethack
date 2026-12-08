using System.Collections.Generic;
using System.Linq;
using Godot;
using NetHack3D.Core;

namespace NetHack3D;

/// <summary>
/// The Character sheet (Ctrl-X): a centred bronze box over a dimmed view. On the left the paper
/// doll, slots laid out like a body with the weapons in a row below, empty slots faded; on the
/// right Str..Cha, AC, level, XP, alignment, hunger and conditions over the Core's attributes text.
/// </summary>
public partial class CharacterSheetView : CanvasLayer
{
    private static readonly Color Faded = new(Vitals.TEXT, 0.35f);
    private static readonly Color Bg = new(0.06f, 0.05f, 0.04f, 0.94f);

    /// <summary>The body-shaped grid, 3 columns; "" leaves a cell empty.</summary>
    private static readonly string[] BodyGrid =
    {
        "eyewear", "helmet", "amulet",
        "cloak", "body", "shirt",
        "ring_left", "gloves", "ring_right",
        "", "boots", "",
    };

    private static readonly string[] WeaponRow = { "weapon", "offhand", "alt_weapon", "quiver" };

    /// <summary>What an empty slot shows: the Glyph class of what goes there.</summary>
    private static readonly Dictionary<string, string> EmptyGlyph = new()
    {
        ["weapon"] = ")", ["offhand"] = "[", ["alt_weapon"] = ")", ["quiver"] = ")", ["helmet"] = "[",
        ["cloak"] = "[", ["body"] = "[", ["shirt"] = "[", ["gloves"] = "[", ["boots"] = "[",
        ["amulet"] = "\"", ["ring_left"] = "=", ["ring_right"] = "=", ["eyewear"] = "(",
    };

    private readonly Control _root;
    private readonly PanelContainer _panel;
    private readonly Label _title;
    private readonly GridContainer _body;
    private readonly HBoxContainer _weapons;
    private readonly HBoxContainer _abilities;
    private readonly HFlowContainer _info;
    private readonly VBoxContainer _text;
    private readonly ScrollContainer _scroll;
    private readonly Dictionary<string, Control> _slots = new();
    private IReadOnlyList<string> _lines = System.Array.Empty<string>();
    private CharacterSheet? _sheet;

    public CharacterSheetView()
    {
        Layer = 6; // with the full-screen map, under getpos, text input and history
        Visible = false;
        _root = new Control { MouseFilter = Control.MouseFilterEnum.Stop };
        _root.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
        AddChild(_root);
        var dim = new ColorRect { Color = new Color(0, 0, 0, 0.72f), MouseFilter = Control.MouseFilterEnum.Ignore };
        dim.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
        _root.AddChild(dim);

        _panel = new PanelContainer();
        _panel.AddThemeStyleboxOverride("panel", Vitals.FrameBox(Bg, 2));
        _root.AddChild(_panel);
        var row = new HBoxContainer();
        row.AddThemeConstantOverride("separation", 28);
        _panel.AddChild(row);

        var doll = new VBoxContainer();
        doll.AddThemeConstantOverride("separation", 8);
        row.AddChild(doll);
        _title = Vitals.TextLabel(20, Vitals.FRAME);
        doll.AddChild(_title);
        _body = new GridContainer { Columns = 3 };
        _body.AddThemeConstantOverride("h_separation", 14);
        _body.AddThemeConstantOverride("v_separation", 8);
        doll.AddChild(_body);
        doll.AddChild(new HSeparator());
        _weapons = new HBoxContainer();
        _weapons.AddThemeConstantOverride("separation", 4);
        doll.AddChild(_weapons);

        var right = new VBoxContainer { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill };
        right.AddThemeConstantOverride("separation", 10);
        row.AddChild(right);
        _abilities = new HBoxContainer();
        _abilities.AddThemeConstantOverride("separation", 6);
        right.AddChild(_abilities);
        _info = new HFlowContainer();
        _info.AddThemeConstantOverride("h_separation", 18);
        right.AddChild(_info);
        right.AddChild(new HSeparator());
        _scroll = new ScrollContainer
        {
            SizeFlagsVertical = Control.SizeFlags.ExpandFill,
            HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled,
        };
        right.AddChild(_scroll);
        _text = new VBoxContainer { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill };
        _text.AddThemeConstantOverride("separation", 1);
        _scroll.AddChild(_text);
        var hint = Vitals.TextLabel(13, Faded);
        hint.Text = "Ctrl-X / Esc closes";
        right.AddChild(hint);
    }

    public bool IsOpen() => Visible;

    /// <summary>Opens the sheet with the Core's Ctrl-X text lines and the Snapshot it came with.</summary>
    public void Open(Snapshot s, IReadOnlyList<string> attributeLines)
    {
        _lines = attributeLines;
        Apply(s);
        Visible = true;
        Layout();
    }

    public void Close() => Visible = false;

    /// <summary>Refreshes the doll and stats from a newer Snapshot; the attributes text stays.</summary>
    public void Apply(Snapshot s)
    {
        _sheet = CharacterSheet.Build(s, _lines);
        _title.Text = _sheet.Title != "" ? _sheet.Title : "Character";

        Clear(_body);
        Clear(_weapons);
        _slots.Clear();
        foreach (string id in BodyGrid)
            _body.AddChild(id == "" ? new Control() : SlotTile(Slot(id), 64));
        foreach (string id in WeaponRow)
            _weapons.AddChild(SlotTile(Slot(id), 58));

        Clear(_abilities);
        foreach (var (label, value) in _sheet.Abilities)
            _abilities.AddChild(AbilityBox(label, value));

        Clear(_info);
        AddInfo("⛨ AC " + _sheet.Ac, Vitals.TEXT);
        AddInfo("Lvl " + _sheet.Level, Vitals.TEXT);
        if (_sheet.Experience != "")
            AddInfo("XP " + _sheet.Experience, Vitals.TEXT);
        AddInfo(_sheet.Alignment, Vitals.TEXT);
        AddInfo(_sheet.Hunger, Vitals.TEXT);
        if (_sheet.Conditions.Count == 0)
            AddInfo("No conditions", Faded);
        else
            AddInfo(string.Join(" · ", _sheet.Conditions), Vitals.KindColors["bad"]);

        Clear(_text);
        foreach (var line in _sheet.Attributes)
        {
            if (line.IsHeading && _text.GetChildCount() > 0)
                _text.AddChild(new Control { CustomMinimumSize = new Vector2(0, 10) });
            var l = Vitals.TextLabel(line.IsHeading ? 15 : 14, line.IsHeading ? Vitals.FRAME : Vitals.TEXT);
            l.Text = line.Text;
            l.AutowrapMode = TextServer.AutowrapMode.WordSmart;
            l.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
            _text.AddChild(l);
        }
    }

    /// <summary>A slot's tooltip: the worn item's full name, or the slot's name when empty.</summary>
    public string SlotTip(string id) => _slots.TryGetValue(id, out var c) ? c.TooltipText : "";

    public bool SlotEmpty(string id) => _sheet?.Slots.FirstOrDefault(s => s.Id == id)?.Item == null;

    public string AttributesText() =>
        _sheet == null ? "" : string.Join("\n", _sheet.Attributes.Select(a => a.Text));

    public override void _Ready() => GetViewport().SizeChanged += () =>
    {
        if (Visible)
            Layout();
    };

    private DollSlot Slot(string id) => _sheet!.Slots.First(s => s.Id == id);

    private Control SlotTile(DollSlot slot, float size)
    {
        var it = slot.Item;
        var col = new VBoxContainer { MouseFilter = Control.MouseFilterEnum.Ignore };
        col.AddThemeConstantOverride("separation", 2);
        var tile = new PanelContainer
        {
            CustomMinimumSize = new Vector2(size, size),
            TooltipText = it?.Name ?? slot.Name + " (empty)",
            MouseFilter = Control.MouseFilterEnum.Stop,
        };
        var sb = Vitals.FrameBox(new Color(Bg, it == null ? 0.45f : 0.9f), it == null ? 1 : 2);
        if (it == null)
            sb.BorderColor = new Color(Vitals.FRAME, 0.35f);
        tile.AddThemeStyleboxOverride("panel", sb);
        var g = Vitals.TextLabel((int)(size * 0.45f),
            it == null ? new Color(0.6f, 0.55f, 0.45f, 0.3f) : NetHackPalette.At(it.GlyphColor));
        g.Text = it?.GlyphCh ?? EmptyGlyph[slot.Id];
        g.HorizontalAlignment = HorizontalAlignment.Center;
        g.VerticalAlignment = VerticalAlignment.Center;
        tile.AddChild(g);
        col.AddChild(tile);
        _slots[slot.Id] = tile;

        var caption = Vitals.TextLabel(12, it != null ? Vitals.TEXT : Faded);
        caption.Text = it != null ? InventoryColumn.ShortName(it.Name) : slot.Name;
        caption.HorizontalAlignment = HorizontalAlignment.Center;
        caption.CustomMinimumSize = new Vector2(size + 24, 0);
        caption.ClipText = true;
        caption.TextOverrunBehavior = TextServer.OverrunBehavior.TrimEllipsis;
        col.AddChild(caption);
        return col;
    }

    private static Control AbilityBox(string label, string value)
    {
        var p = new PanelContainer { CustomMinimumSize = new Vector2(70, 0) };
        p.AddThemeStyleboxOverride("panel", Vitals.FrameBox(new Color(0.06f, 0.05f, 0.04f, 0.75f)));
        var v = new VBoxContainer();
        v.AddThemeConstantOverride("separation", -2);
        var a = Vitals.TextLabel(12, Vitals.FRAME);
        a.Text = label;
        a.HorizontalAlignment = HorizontalAlignment.Center;
        var b = Vitals.TextLabel(22, Vitals.TEXT);
        b.Text = value;
        b.HorizontalAlignment = HorizontalAlignment.Center;
        v.AddChild(a);
        v.AddChild(b);
        p.AddChild(v);
        return p;
    }

    private void AddInfo(string text, Color c)
    {
        if (text == "")
            return;
        var l = Vitals.TextLabel(16, c);
        l.Text = text;
        _info.AddChild(l);
    }

    private static void Clear(Node n)
    {
        foreach (var c in n.GetChildren())
        {
            n.RemoveChild(c);
            c.QueueFree();
        }
    }

    private void Layout()
    {
        var vp = _root.GetViewportRect().Size;
        // The hotbar stays readable under a sheet that fits; a small screen gets all of it.
        var size = new Vector2(Mathf.Min(vp.X - 40, 1180), Mathf.Min(vp.Y - 200, 700));
        _panel.CustomMinimumSize = new Vector2(Mathf.Max(size.X, 0), Mathf.Max(size.Y, 0));
        _panel.ResetSize();
        var at = ((vp - _panel.Size) / 2).Floor() - new Vector2(0, 30);
        _panel.Position = new Vector2(Mathf.Max(at.X, 0), Mathf.Max(at.Y, 0));
    }
}
