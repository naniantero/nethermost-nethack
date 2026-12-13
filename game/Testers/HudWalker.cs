using System.Collections.Generic;
using System.Linq;
using Godot;
using NetHack3D.Core;
using NetHack3D.Bridge;
using NetHack3D.Core.Testers;

namespace NetHack3D.Testers;

/// <summary>What an <c>#id</c> taps: a Control's middle, or a point a ring draws (its entries are no Controls).</summary>
public sealed record HudTarget(Control? Control, Vector2 Point, int RingShown = 0)
{
    /// <summary>Still on screen as it was read: the Control lives and shows, or the ring then shown still is.</summary>
    public bool OnScreen(RadialMenu? ring) => Control != null
        ? GodotObject.IsInstanceValid(Control) && Control.IsVisibleInTree()
        : ring != null && ring.IsOpen() && RadialMenu.Shown == RingShown;

    /// <summary>Where a tap goes.</summary>
    public Vector2 At => Control != null ? HudWalker.ScreenRect(Control).GetCenter() : Point;
}

/// <summary>
/// Reads the HUD as the agent testers' text view (<see cref="ScreenText"/>): the visible Controls in tree order, grouped
/// by the HUD part they belong to, each button with an id the tester taps by. No node paths, coordinates or Snapshot names.
/// A Control keeps its id across walks, and an id is never given to another Control: a stale id taps nothing.
/// </summary>
public sealed class HudWalker
{
    /// <summary>A Control fainter than this is fading out (or not yet in): not on screen for a player.</summary>
    private const float MinAlpha = 0.05f;

    /// <summary>
    /// A button or log line this faint or fainter reads "(dimmed)": drawn at <see cref="HudTheme.FadedAlpha"/>, as a row
    /// the Core didn't offer or a log line from an earlier turn (a little over it, for the alpha's float error). A fade-in
    /// passing through reads so for a frame, and a log line in the last of its time fade too: faint to a player as well.
    /// </summary>
    private const float DimAlpha = HudTheme.FadedAlpha + 0.05f;

    /// <summary>The id each ring entry was given, by the ring's showing and the entry's words.</summary>
    private readonly Dictionary<(int Shown, string Label), int> _ringGiven = new();

    /// <summary>The id each Control was given (by instance id), kept while the Control lives.</summary>
    private readonly Dictionary<ulong, int> _given = new();
    private int _lastId;

    private int IdOf(Control c)
    {
        ulong key = c.GetInstanceId();
        if (!_given.TryGetValue(key, out int id)) _given[key] = id = ++_lastId;
        return id;
    }

    /// <summary>Forgets the ids of freed Controls (instance ids aren't reused, so this only keeps the map small).</summary>
    private void Prune()
    {
        foreach (var key in _given.Keys.Where(k => !GodotObject.IsInstanceIdValid(k)).ToList()) _given.Remove(key);
        foreach (var key in _ringGiven.Keys.Where(k => k.Shown != RadialMenu.Shown).ToList()) _ringGiven.Remove(key);
    }

    private sealed class Section(string name, string? title)
    {
        public string Name { get; } = name;
        public string? Title { get; } = title;
        public List<ScreenItem> Items { get; } = new();
    }

    /// <summary>The text view, and what each <c>#id</c> in it taps.</summary>
    public (string Text, IReadOnlyDictionary<int, HudTarget> Ids) Walk(Window root, Snapshot snap)
    {
        var sections = new List<Section>();
        var byNode = new Dictionary<Node, Section>();
        var ids = new Dictionary<int, HudTarget>();
        var view = new Rect2(Vector2.Zero, root.GetVisibleRect().Size);
        HubView? hub = null; // the open Hub, whose choices are read with their place on the rose
        Prune();
        Visit(root, null);
        var text = ScreenText.Format(
            sections.Select(s => new ScreenSection(s.Name, s.Title, s.Items.Where(i => !IsTitle(s, i)).ToList())),
            ViewSummary.Lines(snap, NetHackBridgeClient.GlyphName));
        return (text, ids);

        void Visit(Node node, Section? section)
        {
            if (node is CanvasLayer { Visible: false }) return;
            if (node is CanvasItem ci && !ci.Visible) return;
            if (node is HubView h) hub = h;
            if (SectionFor(node) is var (name, title))
            {
                section = new Section(name, title);
                sections.Add(section);
                if (node is MapScreen { PadCursor: TilePos cur } map) // the gold box, read at once (issue 93)
                {
                    string tip = map.ShownTip() == "" ? map.CursorTip() : ""; // once shown, its panel's labels read it
                    section.Items.Add(new ScreenItem(null, $"cursor {ViewSummary.Offset(cur.X - snap.Hero.X, cur.Y - snap.Hero.Y)}"
                        + (tip == "" ? "" : ": " + tip.Replace("\n", " · "))));
                }
            }
            if (node is RadialMenu ring && ring.IsOpen())
            {
                // The ring draws its entries itself: no Label nodes to find.
                var (centre, entries) = ring.Drawn();
                var s = new Section("ring", Titled(centre));
                sections.Add(s);
                foreach (var e in entries)
                {
                    var rk = (RadialMenu.Shown, e.Label);
                    if (!_ringGiven.TryGetValue(rk, out int id)) _ringGiven[rk] = id = ++_lastId;
                    ids[id] = new HudTarget(null, e.Point, RadialMenu.Shown);
                    var state = (e.Aimed ? ItemState.Selected : ItemState.None) | (e.Offered ? ItemState.None : ItemState.Dimmed);
                    s.Items.Add(new ScreenItem(id, e.Label, state, e.Key));
                }
                return;
            }
            if (node is Control c && Shown(c, view))
            {
                if (c is BaseButton b)
                {
                    if (section?.Name != "minimap") AddButton(section ?? Loose("buttons"), b);
                    return; // a button is one item: its labels and keycap are read with it
                }
                if (Plain(c) is string t)
                    (section ??= Loose("other")).Items.Add(new ScreenItem(null, Seen(c, t),
                        section.Name == "message log" && Alpha(c) <= DimAlpha ? ItemState.Dimmed : ItemState.None)); // a line from an earlier turn (issue 47)
                else if (c is not (Label or RichTextLabel) && !string.IsNullOrWhiteSpace(c.TooltipText) && !Labels(c).Any())
                    (section ??= Loose("other")).Items.Add(new ScreenItem(null, c.TooltipText.Trim(), ItemState.Icon)); // a status icon
                if (c is LineEdit field)
                {
                    int id = IdOf(field);
                    ids[id] = new HudTarget(field, default);
                    var shown = field.Text != "" ? field.Text : field.PlaceholderText;
                    (section ??= Loose("other")).Items.Add(new ScreenItem(id, "text field: " + shown,
                        field.HasFocus() ? ItemState.Focused : ItemState.None));
                }
            }
            foreach (var child in node.GetChildren()) Visit(child, section);
        }

        // A button outside every HUD part goes to "buttons" (the corner icons); any other loose item to "other".
        Section Loose(string name)
        {
            var s = sections.LastOrDefault(x => x.Name == name) ?? new Section(name, null);
            if (!sections.Contains(s)) sections.Add(s);
            return s;
        }

        void AddButton(Section section, BaseButton b)
        {
            var (text, state) = ButtonText(b);
            if (text == "") return;
            if (b.Disabled) state |= ItemState.Disabled;
            if (Alpha(b) <= DimAlpha) state |= ItemState.Dimmed;
            if (b is Button btn)
            {
                if (HudButton.Marked(btn) || btn.ButtonPressed && btn.ToggleMode) state |= ItemState.Selected;
                if (HudButton.HasCursor(btn) || HudButton.BareLit(btn)) state |= ItemState.Focused;
                if (hub?.PlaceOf(btn) is string place) text += $" ({place})";
            }
            if (b.HasFocus()) state |= ItemState.Focused;
            int id = IdOf(b);
            ids[id] = new HudTarget(b, default);
            section.Items.Add(new ScreenItem(id, text, state, Key(b)));
        }
    }

    /// <summary>
    /// A text as it looks where colour or shape says what it is: the vitals' bars and diamond read as "red bar HP 16 / 16",
    /// "blue bar Pw 2 / 2", "diamond Lvl 1" (developer's choice 2026-12-12: what is seen, not what it means); the diamond
    /// reads with its caption first, as on screen, and the caption's own label isn't read again (<see cref="Plain"/>).
    /// </summary>
    private static string Seen(Control c, string text) => (string)c.Name switch
    {
        Vitals.HpTextName => "red bar " + text,
        Vitals.PwTextName => "blue bar " + text,
        Vitals.LevelTextName => $"diamond {Vitals.LevelCaption} {text}",
        _ => text,
    };

    /// <summary>The menu's or prompt's own title Label, already the section's title.</summary>
    private static bool IsTitle(Section s, ScreenItem i) => i.Id == null && s.Title != null && i.Text == s.Title;

    /// <summary>The HUD part a node starts (its section name and title), or null for a node inside one.</summary>
    private static (string Name, string? Title)? SectionFor(Node n) => n switch
    {
        MessageLog => ("message log", null),
        Vitals => ("vitals", null),
        LevelInfo => ("level", null),
        HerePanel => ("here", null),
        MenuOverlay m => ("menu", Titled(m.PromptText())),
        TextPrompt p => ("text prompt", Titled(p.PromptText())),
        HubView => ("hub", null),
        ViewTabs => ("view tabs", null),
        ItemsView => ("items", null),
        SpellsView => ("spells", null),
        CharacterSheetView => ("character", null),
        FavouritesView => ("favourites", null),
        ContextList => ("actions", null),
        HintView => ("tip", null),
        HoverTip or TileTip => ("tip popup", null),
        MinimapView => ("minimap", null),
        MapScreen => ("map", null),
        GetposView => ("pick a spot", null),
        MainMenuView => ("main menu", null),
        SettingsView => ("settings", null),
        MessageHistoryWindow => ("message history", null),
        _ => null,
    };

    private static string? Titled(string s) => string.IsNullOrWhiteSpace(s) ? null : s;

    /// <summary>On screen for a player: visible in the tree, some size, not faded out, inside the window.</summary>
    private static bool Shown(Control c, Rect2 view)
    {
        if (!c.IsVisibleInTree() || c.Size.X < 1 || c.Size.Y < 1) return false;
        if (Alpha(c) <= MinAlpha) return false;
        return ScreenRect(c).Intersects(view);
    }

    private static float Alpha(CanvasItem c)
    {
        float a = c.SelfModulate.A;
        for (Node? n = c; n is CanvasItem ci; n = n.GetParent()) a *= ci.Modulate.A;
        return a;
    }

    /// <summary>Where a Control is on the screen, in window pixels (its CanvasLayer's transform applied).</summary>
    public static Rect2 ScreenRect(Control c)
    {
        var xf = c.GetGlobalTransformWithCanvas();
        return new Rect2(xf.Origin, c.Size * xf.Scale);
    }

    /// <summary>A label's or rich text's words, or null: none, or the diamond's caption (read with its number, <see cref="Seen"/>).</summary>
    private static string? Plain(Control c)
    {
        if ((string)c.Name == Vitals.LevelCaptionName)
            return null;
        string t = c switch
        {
            Label l => l.Text,
            RichTextLabel r => r.GetParsedText(),
            _ => "",
        };
        return string.IsNullOrWhiteSpace(t) ? null : t.Trim();
    }

    private static (string Text, ItemState State) ButtonText(BaseButton b)
    {
        if (b is Button { Text: { Length: > 0 } t } && !string.IsNullOrWhiteSpace(t)) return (t.Trim(), ItemState.None);
        var labels = Labels(b).ToList();
        if (labels.Count > 0) return (string.Join(" ", labels), ItemState.None);
        return string.IsNullOrWhiteSpace(b.TooltipText) ? ("", ItemState.None) : (b.TooltipText.Trim(), ItemState.Icon);
    }

    /// <summary>The texts of the labels beneath a button (a keycap draws its key, with no label).</summary>
    private static IEnumerable<string> Labels(Node n)
    {
        foreach (var child in n.GetChildren())
        {
            if (child is CanvasItem { Visible: false }) continue;
            if (child is Control c && Plain(c) is string t) yield return t;
            foreach (var inner in Labels(child)) yield return inner;
        }
    }

    /// <summary>The key a button shows: its own (<see cref="HudButton.KeyOf"/>) or a keycap's inside it (a list row's item letter).</summary>
    private static string? Key(BaseButton b)
    {
        if (b is Button btn && HudButton.KeyOf(btn) is { Length: > 0 } k) return HudButton.CapShown(k) ? k : null; // a phone: a pad's only
        return CapKey(b);
    }

    private static string? CapKey(Node n)
    {
        foreach (var child in n.GetChildren())
        {
            if (child is CanvasItem { Visible: false }) continue;
            if (HudButton.KeycapKeyOf(child) is { Length: > 0 } k) return k;
            if (CapKey(child) is string inner) return inner;
        }
        return null;
    }
}
