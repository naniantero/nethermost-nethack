using System.Collections.Generic;
using System.Text.RegularExpressions;
using Godot;
using Godot.Collections;
using NetHack3D.Core;

namespace NetHack3D;

/// <summary>
/// The Hero's pack down the right edge, always on: the Snapshot's `invent` as a 2-column grid of
/// item tiles, grouped by class under headings in the Core's pack order. A tile shows the Glyph,
/// a short name, the letter, the quantity, a BUC-coloured border when BUC is known and a badge
/// when worn or wielded. Hovering (or a long press) shows the full name, BUC and verbs. A click
/// or tap opens the context list of ItemVerbs; a pick goes out through `chosen` as keys. Tab
/// collapses the column to a small tab; a narrow screen collapses it by itself. The burden word
/// shows at the bottom.
/// </summary>
[GlobalClass]
public partial class InventoryColumn : Control
{
    [Signal]
    public delegate void chosenEventHandler(Dictionary entry);

    public const float WIDTH = 2 * 140.0f + 6 + 16;
    public static readonly Vector2 TILE = new(140, 34);
    public const int GAP = 6;
    public const float TOP = 12 + Minimap.MAP_H + 56; // under the Minimap (map, LevelInfo row, frame) until SetTop
    public const float NARROW = 1100.0f; // a screen narrower than this (Steam Deck, phones) starts collapsed
    public const float LONG_PRESS = 0.45f; // seconds a finger rests on a tile before its tip shows
    public const string ORDER = MapConstants.InventoryOrder;

    public static string order() => ORDER;
    public static float long_press() => LONG_PRESS;

    public static readonly System.Collections.Generic.Dictionary<char, string> Headings = new()
    {
        ['$'] = "Coins",
        ['"'] = "Amulets",
        [')'] = "Weapons",
        ['['] = "Armor",
        ['%'] = "Comestibles",
        ['?'] = "Scrolls",
        ['+'] = "Spellbooks",
        ['!'] = "Potions",
        ['='] = "Rings",
        ['/'] = "Wands",
        ['('] = "Tools",
        ['*'] = "Gems",
        ['`'] = "Boulders/Statues",
        ['0'] = "Iron Balls",
        ['_'] = "Chains",
    };

    public static readonly System.Collections.Generic.Dictionary<string, Color> BucColors = new()
    {
        ["blessed"] = new Color(0.45f, 0.8f, 1.0f),
        ["uncursed"] = new Color(0.85f, 0.82f, 0.75f),
        ["cursed"] = new Color(1.0f, 0.3f, 0.25f),
    };

    public static readonly Color NO_BUC = new(0.3f, 0.26f, 0.2f);

    public static readonly System.Collections.Generic.Dictionary<string, string> Badges = new()
    {
        ["weapon"] = "⚔",
        ["offhand"] = "⛨",
        ["alt_weapon"] = "⚔",
        ["quiver"] = "➶",
        ["ring_left"] = "◯",
        ["ring_right"] = "◯",
        ["amulet"] = "◯",
        ["eyewear"] = "◉",
    };

    public static readonly System.Collections.Generic.Dictionary<string, string> BadgeIcons = new()
    {
        ["weapon"] = "badge_weapon",
        ["offhand"] = "badge_shield",
        ["alt_weapon"] = "badge_weapon",
        ["quiver"] = "badge_quiver",
        ["ring_left"] = "badge_ring",
        ["ring_right"] = "badge_ring",
        ["amulet"] = "badge_ring",
        ["eyewear"] = "badge_eyewear",
    };

    private static readonly Regex ArticleRegex = new(@"^(an? |the |\d+ )", RegexOptions.Compiled);

    private static readonly SystemFont SerifFont = new()
    {
        FontNames = new[] { "Palatino", "Georgia", "DejaVu Serif", "serif" },
    };

    private static readonly StyleBoxFlat ButtonFlat = MakeButtonBox(new Color(0, 0, 0, 0));
    private static readonly StyleBoxFlat ButtonHover = MakeButtonBox(RadialMenu.HOVER);
    private static readonly StyleBoxEmpty ButtonFocus = new();

    private readonly System.Collections.Generic.Dictionary<string, Dictionary> _items = new(); // letter -> invent entry
    private readonly System.Collections.Generic.Dictionary<string, InventoryItem> _coreItems = new();
    private readonly Godot.Collections.Array _groups = new(); // [heading, [letters]]
    private readonly System.Collections.Generic.Dictionary<string, Control> _tiles = new(); // letter -> Control
    private string _burden = "";
    private bool _collapsed;
    private bool _narrow;
    private float _top = TOP;
    private string _verbsFor = ""; // the letter whose context list is open, or ""
    private readonly List<Dictionary> _verbs = new();
    private string _pressLetter = "";
    private string _clickLetter = ""; // the tile a left button went down on; it opens on release
    private Control? _dragSource;
    private ulong _pressMsec;

    private readonly PanelContainer _panel;
    private readonly VBoxContainer _list;
    private readonly ScrollContainer _scroll;
    private readonly Label _burdenLabel;
    private readonly Button _tab;
    private readonly PanelContainer _menu; // the context list
    private readonly VBoxContainer _menuBox;
    private Control? _tip; // the long-press tip, or null

    private static StyleBoxFlat MakeButtonBox(Color bg)
    {
        var sb = new StyleBoxFlat { BgColor = bg };
        sb.SetContentMarginAll(4);
        sb.ContentMarginLeft = 10;
        sb.ContentMarginRight = 14;
        return sb;
    }

    private static StyleBoxFlat MakeTileBox(Color border)
    {
        var sb = Vitals.FrameBox(new Color(0.1f, 0.08f, 0.06f, 0.95f), 2);
        sb.BorderColor = border;
        return sb;
    }

    public InventoryColumn()
    {
        MouseFilter = MouseFilterEnum.Ignore;
        SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);

        _panel = new PanelContainer
        {
            GrowHorizontal = GrowDirection.Begin,
            MouseFilter = MouseFilterEnum.Stop, // no clicks through to the Level
        };
        HudTheme.ApplyPanelShader(_panel, HudTheme.ObsidianBg, borderPx: 2.0f, cornerRadius: 3.0f, cornerAccent: 0.85f, margin: 8);
        _panel.SetAnchorsAndOffsetsPreset(LayoutPreset.TopRight);
        _panel.OffsetLeft = -WIDTH - 12;
        _panel.OffsetRight = -12;
        _panel.OffsetTop = TOP;
        AddChild(_panel);

        var col = new VBoxContainer();
        _panel.AddChild(col);

        _scroll = new ScrollContainer
        {
            HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled,
            VerticalScrollMode = ScrollContainer.ScrollMode.ShowNever,
        };
        col.AddChild(_scroll);

        _list = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        _list.AddThemeConstantOverride("separation", 3);
        _scroll.AddChild(_list);

        _burdenLabel = Vitals.TextLabel(15, Vitals.KindColors["info"]);
        _burdenLabel.HorizontalAlignment = HorizontalAlignment.Center;
        _burdenLabel.Hide();
        col.AddChild(_burdenLabel);

        _tab = new Button
        {
            Text = "◂ Pack",
            TooltipText = "Show the inventory (Tab)",
            GrowHorizontal = GrowDirection.Begin,
        };
        StyleButton(_tab, 14);
        _tab.AddThemeStyleboxOverride("normal", Vitals.FrameBox(new Color(0.06f, 0.05f, 0.04f, 0.82f), 1));
        _tab.SetAnchorsAndOffsetsPreset(LayoutPreset.TopRight);
        _tab.OffsetRight = -12;
        _tab.OffsetTop = TOP;
        _tab.Pressed += Toggle;
        _tab.Hide();
        AddChild(_tab);

        _menu = new PanelContainer { MouseFilter = MouseFilterEnum.Stop };
        HudTheme.ApplyPanelShader(_menu, HudTheme.ObsidianDeep, borderPx: 2.0f, cornerRadius: 3.0f, cornerAccent: 0.7f, margin: 6);
        _menu.Hide();
        AddChild(_menu);

        _menuBox = new VBoxContainer();
        _menuBox.AddThemeConstantOverride("separation", 0);
        _menu.AddChild(_menuBox);
    }

    public override void _Ready()
    {
        GetViewport().SizeChanged += Fit;
        SetProcess(false);
        Fit();
    }

    /// <summary>Collapses when the screen turns narrow, shows again when it turns wide; Tab in between wins.</summary>
    private void Fit()
    {
        FitHeight();
        bool narrow = GetViewportRect().Size.X < NARROW;
        if (narrow != _narrow)
        {
            _narrow = narrow;
            if (narrow != _collapsed)
                Toggle();
        }
    }

    /// <summary>Shows the Snapshot's inventory and burden; a Snapshot without them leaves the last shown.</summary>
    public void Apply(Dictionary s)
    {
        if (s.TryGetValue("status", out var stVar))
        {
            var st = stVar.AsGodotDictionary();
            _burden = st.TryGetValue("cap", out var capVar) ? capVar.AsString() : "";
            _burdenLabel.Text = "⚖ " + _burden;
            _burdenLabel.Visible = _burden != "";
            CallDeferred(MethodName.FitHeight);
            string kind = Vitals.icon_kind(_burden);
            _burdenLabel.AddThemeColorOverride("font_color", Vitals.KindColors[kind]);
        }
        if (!s.TryGetValue("invent", out var invVar))
            return;

        var invent = invVar.AsGodotArray();
        _items.Clear();
        _coreItems.Clear();
        for (int i = 0; i < invent.Count; i++)
        {
            var it = invent[i].AsGodotDictionary();
            string letter = it["letter"].AsString();
            _items[letter] = it;
            _coreItems[letter] = ToInventoryItem(it);
        }

        _groups.Clear();
        foreach (char c in ORDER)
        {
            string cls = c.ToString();
            var letters = new Godot.Collections.Array();
            for (int i = 0; i < invent.Count; i++)
            {
                var it = invent[i].AsGodotDictionary();
                if (it["class"].AsString() == cls)
                    letters.Add(it["letter"].AsString());
            }
            if (letters.Count > 0)
            {
                var group = new Godot.Collections.Array { Headings[c], letters };
                _groups.Add(group);
            }
        }

        if (_verbsFor != "" && !_items.ContainsKey(_verbsFor))
            CloseVerbs();
        Build();
    }

    public void apply(Dictionary s) => Apply(s);

    /// <summary>[heading, [letters]] per class shown, in pack order.</summary>
    public Godot.Collections.Array Groups() => _groups;
    public Godot.Collections.Array groups() => Groups();

    /// <summary>The Core's burden word ("Burdened"…), or "" when unburdened.</summary>
    public string Burden() => _burden;
    public string burden() => Burden();

    /// <summary>Tab: hide the column behind a small tab, or show it again.</summary>
    public void Toggle()
    {
        _collapsed = !_collapsed;
        _panel.Visible = !_collapsed;
        _tab.Visible = _collapsed;
        if (_collapsed)
            CloseVerbs();
    }

    public void toggle() => Toggle();

    public bool IsCollapsed() => _collapsed;

    /// <summary>Where the column (or its tab) starts: under the Minimap's frame.</summary>
    public void SetTop(float y)
    {
        _top = y;
        _panel.OffsetTop = y;
        _tab.OffsetTop = y;
        FitHeight();
    }

    /// <summary>The column's rect on screen, or the tab's while collapsed.</summary>
    public Rect2 ShownRect() => _collapsed ? _tab.GetGlobalRect() : _panel.GetGlobalRect();
    public bool is_collapsed() => IsCollapsed();

    /// <summary>The tile for an item letter (for input and tests), or null.</summary>
    public Control? Tile(string letter) => _tiles.TryGetValue(letter, out var c) ? c : null;
    public Control? tile(string letter) => Tile(letter);

    /// <summary>Opens the context list of the item's verbs beside its tile.</summary>
    public void OpenVerbs(string letter)
    {
        if (!_coreItems.TryGetValue(letter, out var coreItem))
            return;
        HideTip();
        _verbsFor = letter;
        _verbs.Clear();
        foreach (var entry in ItemVerbs.ForItem(coreItem))
            _verbs.Add(ToEntryDict(entry));

        foreach (Node c in _menuBox.GetChildren())
            c.QueueFree();

        var head = Vitals.TextLabel(14, new Color(0.85f, 0.72f, 0.45f));
        head.Text = ShortName(coreItem.Name);
        _menuBox.AddChild(head);

        for (int i = 0; i < _verbs.Count; i++)
        {
            int idx = i;
            var b = new Button
            {
                Text = _verbs[i]["label"].AsString(),
                Alignment = HorizontalAlignment.Left,
            };
            StyleButton(b, 16);
            b.Pressed += () => PickVerb(idx);
            _menuBox.AddChild(b);
        }

        _menu.ResetSize();
        Control t = _tiles[letter];
        Rect2 at = t.GetGlobalRect();
        Vector2 sz = _menu.GetCombinedMinimumSize();
        Vector2 view = GetViewportRect().Size;
        _menu.Position = new Vector2(
            at.Position.X - sz.X - 8.0f,
            Mathf.Clamp(at.Position.Y, 8.0f, Mathf.Max(8.0f, view.Y - sz.Y - 8.0f)));
        _menu.Show();
    }

    public void open_verbs(string letter) => OpenVerbs(letter);

    public bool VerbsOpen() => _verbsFor != "";
    public bool verbs_open() => VerbsOpen();

    /// <summary>The open context list's verbs, in order.</summary>
    public Godot.Collections.Array VerbLabels()
    {
        var result = new Godot.Collections.Array();
        if (!VerbsOpen())
            return result;
        foreach (var v in _verbs)
            result.Add(v["label"]);
        return result;
    }

    public Godot.Collections.Array verb_labels() => VerbLabels();

    /// <summary>Picks verb i of the open context list: closes it and sends its keys out.</summary>
    public void PickVerb(int i)
    {
        if (!VerbsOpen() || i < 0 || i >= _verbs.Count)
            return;
        Dictionary e = _verbs[i];
        CloseVerbs();
        EmitSignal(SignalName.chosen, e);
    }

    public void pick_verb(int i) => PickVerb(i);

    public void CloseVerbs()
    {
        _verbsFor = "";
        _verbs.Clear();
        _menu.Hide();
    }

    public void close_verbs() => CloseVerbs();

    /// <summary>The tip a long press shows now, or "".</summary>
    public string ShownTip() => _tip is not null ? _tip.GetMeta("text").AsString() : "";
    public string shown_tip() => ShownTip();

    private void Build()
    {
        foreach (Node c in _list.GetChildren())
            c.QueueFree();
        _tiles.Clear();

        for (int gIdx = 0; gIdx < _groups.Count; gIdx++)
        {
            var g = _groups[gIdx].AsGodotArray();
            _list.AddChild(MakeHeading(g[0].AsString()));
            var grid = new GridContainer { Columns = 2 };
            grid.AddThemeConstantOverride("h_separation", GAP);
            grid.AddThemeConstantOverride("v_separation", 4);
            _list.AddChild(grid);

            var letters = g[1].AsGodotArray();
            for (int lIdx = 0; lIdx < letters.Count; lIdx++)
            {
                string letter = letters[lIdx].AsString();
                Control t = MakeTile(_items[letter], _coreItems[letter]);
                grid.AddChild(t);
                _tiles[letter] = t;
            }
        }
        CallDeferred(MethodName.FitHeight); // the new tiles' sizes settle first
    }

    /// <summary>As tall as the pack, at most down to the screen's bottom; longer packs scroll.</summary>
    private void FitHeight()
    {
        float burdenExtra = _burdenLabel.Visible ? _burdenLabel.GetCombinedMinimumSize().Y + 4.0f : 0.0f;
        float room = GetViewportRect().Size.Y - _top - 16.0f - 16.0f - burdenExtra;
        float y = Mathf.Clamp(_list.GetCombinedMinimumSize().Y, 0.0f, Mathf.Max(room, TILE.Y));
        _scroll.CustomMinimumSize = new Vector2(_scroll.CustomMinimumSize.X, y);
        _panel.ResetSize();
        _panel.OffsetLeft = -WIDTH - 12; // reset_size keeps the left edge; keep the right one
        _panel.OffsetRight = -12;
    }

    private static Control MakeHeading(string text)
    {
        var h = new HBoxContainer { MouseFilter = MouseFilterEnum.Ignore };
        h.AddThemeConstantOverride("separation", 6);
        var l = Vitals.TextLabel(13, new Color(0.85f, 0.72f, 0.45f));
        l.Text = text;
        h.AddChild(l);

        var line = new ColorRect
        {
            Color = new Color(Vitals.FRAME, 0.6f),
            CustomMinimumSize = new Vector2(0, 1),
            SizeFlagsHorizontal = SizeFlags.ExpandFill,
            SizeFlagsVertical = SizeFlags.ShrinkCenter,
            MouseFilter = MouseFilterEnum.Ignore,
        };
        h.AddChild(line);
        return h;
    }

    private Control MakeTile(Dictionary it, InventoryItem coreItem)
    {
        string letter = coreItem.Letter;
        var t = new InventoryItemTile
        {
            TooltipText = ItemVerbs.Tip(coreItem),
            Item = it,
            CustomMinimumSize = TILE,
            MouseDefaultCursorShape = CursorShape.PointingHand,
        };
        Color border = coreItem.Buc switch
        {
            "blessed" => HudTheme.BucBlessed,
            "uncursed" => HudTheme.BucUncursed,
            "cursed" => HudTheme.BucCursed,
            _ => HudTheme.BucUnknown,
        };
        float borderPx = coreItem.Buc is "blessed" or "cursed" ? 1.8f : 1.3f;
        var mat = HudTheme.ApplySlotShader(t, border, filled: true, borderPx: borderPx, cornerRadius: 2.5f);
        if (coreItem.Slot != "")
            mat.SetShaderParameter("active_t", 0.35f);
        HudTheme.AttachSlotJuice(t, mat);
        t.GuiInput += (e) => OnTileInput(e, letter);
        t.DragFrom = _ => DragFromTile(t, coreItem);

        var glyphWell = new ColorRect
        {
            Color = new Color(0.03f, 0.024f, 0.018f, 0.72f),
            Position = new Vector2(3, 3),
            Size = new Vector2(22, TILE.Y - 6),
            MouseFilter = MouseFilterEnum.Ignore,
        };
        t.AddChild(glyphWell);

        var g = Vitals.TextLabel(19, NetHackPalette.At(coreItem.GlyphColor));
        g.Text = coreItem.GlyphCh;
        g.HorizontalAlignment = HorizontalAlignment.Center;
        g.VerticalAlignment = VerticalAlignment.Center;
        g.Position = new Vector2(3, 2);
        g.Size = new Vector2(22, TILE.Y - 4);
        t.AddChild(g);

        bool equipped = coreItem.Slot != "";
        var nm = Vitals.TextLabel(12, HudTheme.ParchmentText);
        nm.AddThemeConstantOverride("outline_size", 3);
        nm.Text = ShortName(coreItem.Name);
        nm.ClipText = true;
        nm.TextOverrunBehavior = TextServer.OverrunBehavior.TrimEllipsis;
        nm.Position = new Vector2(28, 7);
        nm.Size = new Vector2(TILE.X - 28 - (equipped ? 32 : 18), 20); // clear of the letter and badge
        t.AddChild(nm);

        AddCorner(t, letter, HudTheme.MutedSepia, LayoutPreset.TopRight);
        if (coreItem.Quantity > 1)
            AddCorner(t, coreItem.Quantity.ToString(), Colors.White, LayoutPreset.BottomRight);
        if (equipped)
        {
            string iconKey = BadgeIcons.TryGetValue(coreItem.Slot, out var ik) ? ik : "badge_shield";
            var badgeSvg = HudTheme.MakeIconRect(iconKey, new Vector2(14, 14), HudTheme.GoldAccent);
            if (badgeSvg != null)
            {
                badgeSvg.Position = new Vector2(TILE.X - 28, (TILE.Y - 14) * 0.5f);
                t.AddChild(badgeSvg);
            }
            else
            {
                string badge = Badges.TryGetValue(coreItem.Slot, out var b) ? b : "⛨";
                AddCorner(t, badge, HudTheme.GoldAccent, LayoutPreset.TopRight, 14);
            }
        }
        return t;
    }

    private static void AddCorner(Control t, string text, Color color, LayoutPreset preset, int inset = 0)
    {
        var l = Vitals.TextLabel(11, color);
        l.Text = text;
        t.AddChild(l);
        l.SetAnchorsAndOffsetsPreset(preset);
        if (preset is LayoutPreset.TopRight or LayoutPreset.BottomRight)
        {
            l.GrowHorizontal = GrowDirection.Begin;
            l.OffsetRight = -3 - inset;
        }
        else
        {
            l.OffsetLeft = 3;
        }
        if (preset is LayoutPreset.BottomLeft or LayoutPreset.BottomRight)
        {
            l.GrowVertical = GrowDirection.Begin;
            l.OffsetBottom = 1;
        }
        else
        {
            l.OffsetTop = -1;
        }
    }

    private void OnTileInput(InputEvent e, string letter)
    {
        if (e.Device == InputEvent.DeviceIdEmulation)
            return; // a mouse event made from a touch: the touch itself counts
        if (e is InputEventMouseButton mb && mb.ButtonIndex == MouseButton.Left)
        {
            AcceptEvent();
            if (mb.Pressed)
            {
                _clickLetter = letter; // a drag may start from here: open on release
            }
            else if (_clickLetter == letter)
            {
                _clickLetter = "";
                OpenVerbs(letter);
            }
        }
        else if (e is InputEventScreenTouch st && st.Pressed)
        {
            AcceptEvent();
            _pressLetter = letter;
            _pressMsec = Time.GetTicksMsec();
            SetProcess(true);
        }
        else if (e is InputEventScreenTouch && _pressLetter != "")
        {
            AcceptEvent();
            bool tapped = _tip is null;
            _pressLetter = "";
            SetProcess(false);
            HideTip();
            if (tapped)
                OpenVerbs(letter); // a tap; a long press only showed the tip
        }
    }

    public override void _Notification(int what)
    {
        if (what == NotificationDragBegin)
        {
            _clickLetter = ""; // the release ends a drag, not a click
            _pressLetter = "";
            HideTip();
        }
        else if (what == NotificationDragEnd && _dragSource is not null)
        {
            if (IsInstanceValid(_dragSource))
                _dragSource.Modulate = Colors.White;
            _dragSource = null;
        }
    }

    /// <summary>A drag from an item tile carries its letter, to pin it on the hotbar.</summary>
    private Variant DragFromTile(Control tile, InventoryItem it)
    {
        CloseVerbs();
        if (GetViewport().GuiIsDragging())
            SetDragPreview(new DragGhost(it.GlyphCh, NetHackPalette.At(it.GlyphColor), it.Letter, null));
        _dragSource = tile;
        tile.Modulate = new Color(1, 1, 1, 0.35f);
        return new Dictionary { ["kind"] = "item", ["letter"] = it.Letter };
    }

    public override void _Process(double delta)
    {
        if (_pressLetter == "" || _tip is not null)
        {
            SetProcess(false);
            return;
        }
        if (Time.GetTicksMsec() - _pressMsec >= (ulong)(LONG_PRESS * 1000))
        {
            SetProcess(false);
            ShowTip(_pressLetter);
        }
    }

    private void ShowTip(string letter)
    {
        HideTip();
        if (!_items.TryGetValue(letter, out var it) || !_coreItems.TryGetValue(letter, out var coreItem))
            return;
        _tip = TipPanel(it);
        _tip.SetMeta("text", ItemVerbs.Tip(coreItem));
        AddChild(_tip);
        Rect2 at = _tiles[letter].GetGlobalRect();
        _tip.Position = new Vector2(at.Position.X - _tip.GetCombinedMinimumSize().X - 8.0f, at.Position.Y);
    }

    private void HideTip()
    {
        if (_tip is not null)
        {
            _tip.QueueFree();
            _tip = null;
        }
    }

    /// <summary>The tip's look: the full name in gold, the BUC line in its colour, the verbs.</summary>
    public static Control TipPanel(Dictionary it)
    {
        var coreItem = ToInventoryItem(it);
        var p = new PanelContainer { MouseFilter = MouseFilterEnum.Ignore };
        HudTheme.ApplyPanelShader(p, HudTheme.ObsidianDeep, borderPx: 2.0f, cornerRadius: 3.0f, cornerAccent: 0.7f, margin: 8);
        var v = new VBoxContainer();
        v.AddThemeConstantOverride("separation", 2);
        p.AddChild(v);

        string[] lines = ItemVerbs.Tip(coreItem).Split('\n');
        Color bucColor = BucColors.TryGetValue(coreItem.Buc, out var bc) ? bc : new Color(0.6f, 0.6f, 0.6f);
        Color[] colors = { HudTheme.GoldAccent, bucColor, HudTheme.ParchmentText };
        for (int i = 0; i < lines.Length; i++)
        {
            var l = Vitals.TextLabel(i == 0 ? 16 : 13, colors[Mathf.Min(i, 2)]);
            l.Text = lines[i];
            v.AddChild(l);
        }
        return p;
    }

    public static Control tip_panel(Dictionary it) => TipPanel(it);

    /// <summary>
    /// "a blessed +1 long sword (weapon in hand)" -> "+1 long sword": the name without article,
    /// count, BUC or the worn note, for the tile.
    /// </summary>
    internal static string ShortName(string name)
    {
        string n = name;
        int p = n.IndexOf(" (", System.StringComparison.Ordinal);
        if (p > 0)
            n = n[..p];
        var m = ArticleRegex.Match(n);
        if (m.Success)
            n = n[m.Length..];
        foreach (string w in new[] { "blessed ", "uncursed ", "cursed " })
        {
            if (n.StartsWith(w, System.StringComparison.Ordinal))
                n = n[w.Length..];
        }
        return n;
    }

    /// <summary>A list button in the HUD's look: serif, no frame, gold on hover. Shared with the Hotbar.</summary>
    public static void StyleButton(Button b, int px)
    {
        b.AddThemeFontOverride("font", SerifFont);
        b.AddThemeFontSizeOverride("font_size", px);
        b.AddThemeColorOverride("font_color", Vitals.TEXT);
        b.AddThemeColorOverride("font_hover_color", new Color(1.0f, 0.85f, 0.4f));
        b.AddThemeStyleboxOverride("normal", ButtonFlat);
        b.AddThemeStyleboxOverride("hover", ButtonHover);
        b.AddThemeStyleboxOverride("pressed", ButtonHover);
        b.AddThemeStyleboxOverride("focus", ButtonFocus);
    }

    public static void style_button(Button b, int px) => StyleButton(b, px);

    internal static InventoryItem ToInventoryItem(Dictionary it) => new(
        GetString(it, "letter"),
        GetString(it, "class"),
        GetInt(it, "glyph", -1),
        GetString(it, "glyph_ch"),
        GetInt(it, "glyph_color", 7),
        GetLong(it, "quantity", 1L),
        GetString(it, "buc"),
        GetString(it, "slot"),
        GetString(it, "name"));

    internal static Dictionary ToEntryDict(CommandEntry entry)
    {
        var d = new Dictionary
        {
            ["label"] = entry.Label,
            ["keys"] = entry.Keys is int[] arr
                ? arr
                : (entry.Keys is not null ? new List<int>(entry.Keys).ToArray() : System.Array.Empty<int>()),
        };
        if (!string.IsNullOrEmpty(entry.Pick))
            d["pick"] = entry.Pick;
        if (entry.Pinned)
            d["pinned"] = true;
        if (entry.Faded)
            d["faded"] = true;
        return d;
    }

    private static string GetString(Dictionary d, string key) =>
        d.TryGetValue(key, out var v) ? v.AsString() : "";

    private static int GetInt(Dictionary d, string key, int fallback) =>
        d.TryGetValue(key, out var v) ? v.AsInt32() : fallback;

    private static long GetLong(Dictionary d, string key, long fallback) =>
        d.TryGetValue(key, out var v) ? v.AsInt64() : fallback;
}

/// <summary>An item tile whose hover tip is drawn in the HUD's look.</summary>
public partial class InventoryItemTile : DragTile
{
    public Dictionary Item { get; set; } = new();

    public override GodotObject _MakeCustomTooltip(string forText) =>
        InventoryColumn.TipPanel(Item);
}
