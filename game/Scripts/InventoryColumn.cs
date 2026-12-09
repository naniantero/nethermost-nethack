using System.Collections.Generic;
using System.Linq;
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

    public const float WIDTH = 2 * 156.0f + GAP + 2 * HudTheme.PanelPad;
    public static readonly Vector2 TILE = new(156, ItemTile.Height);
    public const int GAP = HudTheme.TileGap;
    public const float TOP = HudTheme.Edge + Minimap.MAP_H + 150; // under the Minimap (Menu, map frame, LevelInfo tiles) until SetTop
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

    /// <summary>The colour of a BUC line in text: blessed and cursed in their frame colours, the rest quiet.</summary>
    public static Color BucTextColor(string buc) => buc switch
    {
        "blessed" => HudTheme.BucBlessed,
        "cursed" => HudTheme.BucCursed,
        "uncursed" => HudTheme.ParchmentText,
        _ => HudTheme.MutedSepia,
    };

    public static readonly Color NO_BUC = new(0.3f, 0.26f, 0.2f);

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


    private readonly System.Collections.Generic.Dictionary<string, Dictionary> _items = new(); // letter -> invent entry
    private readonly System.Collections.Generic.Dictionary<string, InventoryItem> _coreItems = new();
    private readonly Godot.Collections.Array _groups = new(); // [heading, [letters]]
    private readonly System.Collections.Generic.Dictionary<string, Control> _tiles = new(); // letter -> Control
    private string _burden = "";
    private bool _collapsed;
    private bool _narrow;
    private float _top = TOP;
    private Rect2 _below; // a HUD piece the column stops above when they share columns (the Hotbar), or empty
    private string _verbsFor = ""; // the letter whose context list is open, or ""
    private string _pressLetter = "";
    private string _clickLetter = ""; // the tile a left button went down on; it opens on release
    private Control? _dragSource;
    private ulong _pressMsec;

    private readonly PanelContainer _panel;
    private readonly VBoxContainer _list;
    private readonly ScrollContainer _scroll;
    private readonly Label _burdenLabel;
    private readonly Button _tab;
    private readonly ContextList _menu;
    private readonly VBoxContainer _askBox; // the item question's title and extra answers, over the tiles
    private readonly Label _askTitle;
    private readonly HFlowContainer _askButtons;
    private Button? _askCancel; // the question's Cancel, whose keycap follows the device
    private ItemQuestion? _ask; // the Core's open item question, answered here, or null
    private bool _openedForAsk; // the column was collapsed when the question came: collapse again after
    private Control? _tip; // the long-press tip, or null

    public InventoryColumn()
    {
        MouseFilter = MouseFilterEnum.Ignore;
        SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);

        _panel = new PanelContainer
        {
            GrowHorizontal = GrowDirection.Begin,
            MouseFilter = MouseFilterEnum.Stop, // no clicks through to the Level
        };
        HudTheme.ApplyDockedFrame(_panel);
        _panel.SetAnchorsAndOffsetsPreset(LayoutPreset.TopRight);
        _panel.OffsetLeft = -WIDTH - HudTheme.Edge;
        _panel.OffsetRight = -HudTheme.Edge;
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
        _list.AddThemeConstantOverride("separation", HudTheme.GroupGap);
        _scroll.AddChild(_list);

        _burdenLabel = HudText.Make(TextRole.Body, color: Vitals.KindColors["info"]);
        _burdenLabel.HorizontalAlignment = HorizontalAlignment.Center;
        _burdenLabel.Hide();
        col.AddChild(_burdenLabel);

        _askBox = new VBoxContainer { Visible = false };
        _askBox.AddThemeConstantOverride("separation", HudTheme.HeadingGap); // as the Here panel's title to its content
        col.AddChild(_askBox);
        col.MoveChild(_askBox, 0);
        _askTitle = HudText.Make(TextRole.Heading, color: HudTheme.GoldAccent);
        _askTitle.AutowrapMode = TextServer.AutowrapMode.WordSmart;
        _askTitle.CustomMinimumSize = new Vector2(WIDTH - 2 * HudTheme.PanelPad, 0);
        _askBox.AddChild(_askTitle);
        _askButtons = new HFlowContainer();
        _askButtons.AddThemeConstantOverride("h_separation", HudTheme.SpaceM);
        _askButtons.AddThemeConstantOverride("v_separation", HudTheme.SpaceM);
        _askBox.AddChild(_askButtons);
        _askBox.AddChild(new Control { CustomMinimumSize = new Vector2(0, HudTheme.SectionGap - HudTheme.HeadingGap) }); // the pack starts a section below

        _tab = HudButton.Icon("cmd_inventory", "Inventory\ni", Minimap.BUTTON);
        _tab.GrowHorizontal = GrowDirection.Begin;
        var key = HudText.Make(TextRole.Caption);
        key.Text = "i";
        key.MouseFilter = MouseFilterEnum.Ignore;
        _tab.AddChild(key);
        key.SetAnchorsAndOffsetsPreset(LayoutPreset.BottomRight);
        key.GrowHorizontal = GrowDirection.Begin;
        key.GrowVertical = GrowDirection.Begin;
        key.OffsetRight = -HudTheme.SpaceS;
        key.OffsetBottom = 0;
        _tab.SetAnchorsAndOffsetsPreset(LayoutPreset.TopRight);
        _tab.OffsetRight = -HudTheme.Edge;
        _tab.OffsetTop = TOP;
        _tab.Pressed += Toggle;
        _tab.Hide();
        AddChild(_tab);

        _menu = new ContextList();
        _menu.chosen += e => EmitSignal(SignalName.chosen, e);
        AddChild(_menu);
    }

    public override void _EnterTree() => HudButton.PadKeysChanged += AskKeys;

    public override void _ExitTree() => HudButton.PadKeysChanged -= AskKeys;

    private void AskKeys()
    {
        if (_askCancel != null && IsInstanceValid(_askCancel))
            HudButton.SetKey(_askCancel, HudButton.PadKeys() ? "Ⓑ" : "Esc");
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
        _openedForAsk = false; // the player chose: leave it as they set it
        Toggled?.Invoke();
    }

    /// <summary>The column was shown or hidden.</summary>
    public event System.Action? Toggled;

    public void toggle() => Toggle();

    /// <summary>An item, or an extra answer, picked: its letter and how to answer the Menu with it.</summary>
    public event System.Action<string, ItemMenuPick>? Answered;

    /// <summary>The question's Cancel button.</summary>
    public event System.Action? AskCancelled;

    /// <summary>The Core asks for one pack item: title over the tiles, offered ones lit, the rest dimmed.</summary>
    public void Ask(ItemQuestion q)
    {
        CloseVerbs();
        HideTip();
        if (_collapsed && _ask == null)
        {
            Toggle();
            _openedForAsk = true;
        }
        _ask = q;
        _askTitle.Text = q.Title;
        foreach (Node c in _askButtons.GetChildren())
            c.QueueFree();
        foreach (var extra in q.Extras)
        {
            var pick = new ItemMenuPick(extra.Index, false);
            string letter = extra.Letter;
            _askButtons.AddChild(AskButton(ExtraLabel(extra.Text), letter, () => Answered?.Invoke(letter, pick)));
        }
        _askCancel = AskButton("Cancel", HudButton.PadKeys() ? "Ⓑ" : "Esc", () => AskCancelled?.Invoke());
        _askButtons.AddChild(_askCancel);
        _askBox.Visible = true;
        ShowAsk();
        CallDeferred(MethodName.FitHeight);
    }

    /// <summary>The question is over (answered, cancelled or gone): back to the plain pack.</summary>
    public void EndAsk()
    {
        if (_ask == null)
            return;
        _ask = null;
        _askBox.Visible = false;
        ShowAsk();
        if (_openedForAsk && !_collapsed)
            Toggle();
        _openedForAsk = false;
        CallDeferred(MethodName.FitHeight);
    }

    public bool Asking() => _ask != null;

    /// <summary>How to answer with a key typed during the question (a pack letter or an extra's), or null.</summary>
    public ItemMenuPick? AskAnswer(string letter)
    {
        if (_ask == null)
            return null;
        if (_ask.Answer(letter) is { } pick)
            return pick;
        foreach (var extra in _ask.Extras)
            if (extra.Letter == letter)
                return new ItemMenuPick(extra.Index, false);
        return null;
    }

    /// <summary>The extra answers' and Cancel's labels, in order (for tests).</summary>
    public string[] AskButtonTexts() =>
        _askButtons.GetChildren().OfType<Button>().Where(b => !b.IsQueuedForDeletion()).Select(b => $"{b.Text} [{HudButton.KeyOf(b)}]").ToArray();

    /// <summary>A tile picked: answers the question when one is open, else opens the item's verbs.</summary>
    public void Activate(string letter)
    {
        if (_ask == null)
        {
            if (_coreItems.ContainsKey(letter))
                Punch(letter);
            OpenVerbs(letter);
        }
        else if (_ask.Answer(letter) is { } pick)
        {
            Punch(letter);
            Answered?.Invoke(letter, pick);
        }
    }

    /// <summary>The press punch on a tile that acts (a tile that does nothing stays still).</summary>
    public void Punch(string letter)
    {
        if (_tiles.TryGetValue(letter, out var tile))
            HudTheme.PunchSlot(tile);
    }

    /// <summary>"your bare hands" → "Bare hands", "(list everything)" → "List everything".</summary>
    private static string ExtraLabel(string text)
    {
        string t = text.Trim().TrimStart('(').TrimEnd(')');
        if (t.StartsWith("your ", System.StringComparison.Ordinal))
            t = t[5..];
        return Capitalise(t);
    }

    private static Button AskButton(string text, string key, System.Action pressed)
    {
        var b = HudButton.Make(ButtonKind.Secondary, text, HudTheme.TextBody); // as the Here panel's buttons
        HudButton.SetKey(b, key);
        b.FocusMode = FocusModeEnum.None; // the pad answers on the tiles
        b.SizeFlagsHorizontal = SizeFlags.ExpandFill; // the buttons share the row's width, as the Here panel's
        b.Pressed += pressed;
        return b;
    }

    /// <summary>
    /// Lights the offered tiles and dims the rest while asking, their letters shown (a letter answers
    /// only then); plain tiles without letters otherwise.
    /// </summary>
    private void ShowAsk()
    {
        foreach (var (letter, tile) in _tiles)
        {
            bool dim = _ask != null && _ask.IndexOf(letter) == null;
            tile.Modulate = dim ? new Color(1, 1, 1, 0.3f) : Colors.White;
            tile.MouseDefaultCursorShape = dim ? CursorShape.Arrow : CursorShape.PointingHand;
            if (tile.GetNodeOrNull<Control>(ItemTile.KeycapName) is Control cap)
                cap.Visible = _ask != null;
        }
    }

    public bool IsCollapsed() => _collapsed;

    /// <summary>Where the column (or its tab) starts: under the Minimap's frame.</summary>
    public void SetTop(float y)
    {
        _top = y;
        _panel.OffsetTop = y;
        _tab.OffsetTop = y;
        FitHeight();
    }

    /// <summary>A HUD piece at the bottom (the Hotbar): where it shares columns with the pack, the pack stops above it.</summary>
    public void SetBelow(Rect2 r)
    {
        _below = r;
        FitHeight();
    }

    /// <summary>Where the column may reach down to: above the SetBelow piece if they share columns, else the screen's bottom.</summary>
    private float Bottom()
    {
        float screen = GetViewportRect().Size.Y - Hotbar.BELOW; // the hotbar's bottom line
        float left = GetViewportRect().Size.X - WIDTH - HudTheme.Edge;
        bool shares = _below.HasArea() && _below.End.X > left && _below.Position.X < left + WIDTH;
        return shares ? Mathf.Min(screen, _below.Position.Y - HudTheme.PanelGap) : screen;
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
        Control tile = _tiles[letter];
        int before = _scroll.ScrollVertical;
        _scroll.EnsureControlVisible(tile);
        Rect2 at = tile.GetGlobalRect(); // laid out next frame: move it by the scroll now
        at.Position -= new Vector2(0, _scroll.ScrollVertical - before);
        _menu.Open(coreItem, at, bottom: Bottom());
    }

    public void open_verbs(string letter) => OpenVerbs(letter);

    public bool VerbsOpen() => _menu.IsOpen();

    /// <summary>The open context list's rect on screen.</summary>
    public Rect2 VerbsRect() => _menu.GetGlobalRect();
    public bool verbs_open() => VerbsOpen();

    /// <summary>The open context list's verbs, in order.</summary>
    public Godot.Collections.Array VerbLabels() => _menu.Labels();

    public Godot.Collections.Array verb_labels() => VerbLabels();

    /// <summary>Picks verb i of the open context list: closes it and sends its keys out.</summary>
    public void PickVerb(int i) => _menu.Pick(i);

    public void pick_verb(int i) => PickVerb(i);

    public void CloseVerbs()
    {
        _verbsFor = "";
        _menu.Close();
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
            var section = new VBoxContainer { MouseFilter = MouseFilterEnum.Ignore };
            section.AddThemeConstantOverride("separation", HudTheme.HeadingGap);
            _list.AddChild(section);
            section.AddChild(MakeHeading(g[0].AsString()));
            var grid = new GridContainer { Columns = 2 };
            grid.AddThemeConstantOverride("h_separation", GAP);
            grid.AddThemeConstantOverride("v_separation", GAP);
            section.AddChild(grid);

            var letters = g[1].AsGodotArray();
            for (int lIdx = 0; lIdx < letters.Count; lIdx++)
            {
                string letter = letters[lIdx].AsString();
                Control t = MakeTile(_items[letter], _coreItems[letter]);
                grid.AddChild(t);
                _tiles[letter] = t;
            }
        }
        ShowAsk();
        CallDeferred(MethodName.FitHeight); // the new tiles' sizes settle first
    }

    /// <summary>Down to Bottom() whatever the pack's size; longer packs scroll.</summary>
    private void FitHeight()
    {
        float burdenExtra = _burdenLabel.Visible ? _burdenLabel.GetCombinedMinimumSize().Y + 4.0f : 0.0f;
        float askExtra = _askBox.Visible ? _askBox.GetCombinedMinimumSize().Y + 4.0f : 0.0f;
        float room = Bottom() - _top - 2 * HudTheme.PanelPad - burdenExtra - askExtra;
        float y = Mathf.Max(room, TILE.Y);
        _scroll.CustomMinimumSize = new Vector2(_scroll.CustomMinimumSize.X, y);
        _panel.ResetSize();
        _panel.OffsetLeft = -WIDTH - HudTheme.Edge; // reset_size keeps the left edge; keep the right one
        _panel.OffsetRight = -HudTheme.Edge;
    }

    private static Control MakeHeading(string text)
    {
        var h = new HBoxContainer { MouseFilter = MouseFilterEnum.Ignore };
        h.AddThemeConstantOverride("separation", HudTheme.SpaceM);
        var l = HudText.Make(TextRole.Heading);
        l.Text = text;
        h.AddChild(l);

        var line = HudTheme.Divider();
        line.SizeFlagsHorizontal = SizeFlags.ExpandFill;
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
        float borderPx = coreItem.Buc is "blessed" or "cursed" ? HudTheme.SlotBorderStrong : HudTheme.SlotBorder;
        var mat = HudTheme.ApplySlotShader(t, border, filled: true, borderPx: borderPx, cornerRadius: HudTheme.SlotRadius);
        if (coreItem.Slot != "")
            mat.SetShaderParameter("active_t", 0.35f);
        HudTheme.AttachSlotJuice(t, mat);
        t.GuiInput += (e) => OnTileInput(e, letter);
        t.DragFrom = _ => DragFromTile(t, coreItem);

        string? wellIcon = coreItem.Slot != "" ? (BadgeIcons.TryGetValue(coreItem.Slot, out var ik) ? ik : "badge_shield") : null;
        // A stack's count leads its name ("3 Gold pieces"), as in the pick-up menu and the Here panel; no ×3 corner.
        string name = coreItem.Quantity > 1 ? $"{coreItem.Quantity} {ShortName(coreItem.Name)}" : ShortName(coreItem.Name);
        ItemTile.Fill(t, TILE, coreItem.GlyphCh, NetHackPalette.At(coreItem.GlyphColor), name,
            letter, border, borderPx, wellIcon);
        return t;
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
                Activate(letter);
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
                Activate(letter); // a tap; a long press only showed the tip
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
        _tip.Position = new Vector2(at.Position.X - _tip.GetCombinedMinimumSize().X - HudTheme.TipGap, at.Position.Y);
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
        HudTheme.ApplyPopoverFrame(p);
        var v = new VBoxContainer();
        v.AddThemeConstantOverride("separation", HudTheme.RowGap);
        p.AddChild(v);

        string[] lines = ItemVerbs.Tip(coreItem).Split('\n');
        Color bucColor = BucTextColor(coreItem.Buc);
        Color[] colors = { HudTheme.GoldAccent, bucColor, HudTheme.ParchmentText };
        for (int i = 0; i < lines.Length; i++)
        {
            var l = HudText.Make(i == 0 ? TextRole.Subtitle : TextRole.Body, color: colors[Mathf.Min(i, 2)]);
            l.Text = lines[i];
            v.AddChild(l);
        }
        return p;
    }

    public static Control tip_panel(Dictionary it) => TipPanel(it);

    /// <summary>
    /// "a blessed +1 long sword (weapon in hand)" -> "+1 Long sword": the name without article,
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
        return Capitalise(n);
    }

    /// <summary>"gold pieces" -> "Gold pieces", "+1 spear" -> "+1 Spear": the first letter up.</summary>
    internal static string Capitalise(string n)
    {
        for (int i = 0; i < n.Length; i++)
        {
            if (char.IsLetter(n[i]))
                return n[..i] + char.ToUpperInvariant(n[i]) + n[(i + 1)..];
        }
        return n;
    }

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
