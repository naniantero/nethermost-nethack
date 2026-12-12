using System.Collections.Generic;
using System.Linq;
using Godot;
using NetHack3D.Core;
using NetHack3D.Core.Testers;

namespace NetHack3D.Testers;

/// <summary>
/// Reads the HUD as the agent testers' text view (<see cref="ScreenText"/>): the visible Controls in tree order, grouped
/// by the HUD part they belong to, each button with an id the tester taps by. No node paths, coordinates or Snapshot names.
/// </summary>
public sealed class HudWalker
{
    /// <summary>A Control fainter than this is fading out (or not yet in): not on screen for a player.</summary>
    private const float MinAlpha = 0.05f;

    private sealed class Section(string name, string? title)
    {
        public string Name { get; } = name;
        public string? Title { get; } = title;
        public List<ScreenItem> Items { get; } = new();
    }

    /// <summary>The text view, and which Control each <c>#id</c> in it stands for.</summary>
    public (string Text, IReadOnlyDictionary<int, Control> Ids) Walk(Window root, Snapshot snap)
    {
        var sections = new List<Section>();
        var byNode = new Dictionary<Node, Section>();
        var ids = new Dictionary<int, Control>();
        var view = new Rect2(Vector2.Zero, root.GetVisibleRect().Size);
        Visit(root, null);
        var text = ScreenText.Format(
            sections.Select(s => new ScreenSection(s.Name, s.Title, s.Items.Where(i => !IsTitle(s, i)).ToList())),
            ViewSummary.Lines(snap));
        return (text, ids);

        void Visit(Node node, Section? section)
        {
            if (node is CanvasLayer { Visible: false }) return;
            if (node is CanvasItem ci && !ci.Visible) return;
            if (SectionFor(node) is var (name, title))
            {
                section = new Section(name, title);
                sections.Add(section);
            }
            if (node is Control c && Shown(c, view))
            {
                if (c is BaseButton b)
                {
                    if (section?.Name != "minimap") AddButton(section ?? Loose("buttons"), b);
                    return; // a button is one item: its labels and keycap are read with it
                }
                if (Plain(c) is string t && !WizardTraces.Hides(t)) (section ??= Loose("other")).Items.Add(new ScreenItem(null, Seen(c, t)));
                else if (c is not (Label or RichTextLabel) && !string.IsNullOrWhiteSpace(c.TooltipText) && !Labels(c).Any())
                    (section ??= Loose("other")).Items.Add(new ScreenItem(null, c.TooltipText.Trim(), ItemState.Icon)); // a status icon
                if (c is LineEdit field)
                {
                    int id = ids.Count + 1;
                    ids[id] = field;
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
            if (text == "" || WizardTraces.Hides(text)) return;
            if (b.Disabled) state |= ItemState.Disabled;
            if (b is Button btn)
            {
                if (HudButton.Marked(btn) || btn.ButtonPressed && btn.ToggleMode) state |= ItemState.Selected;
                if (HudButton.HasCursor(btn)) state |= ItemState.Focused;
            }
            if (b.HasFocus()) state |= ItemState.Focused;
            int id = ids.Count + 1;
            ids[id] = b;
            section.Items.Add(new ScreenItem(id, text, state, Key(b)));
        }
    }

    /// <summary>
    /// A text as it looks where colour or shape says what it is: the vitals' bars and diamond carry no words on screen,
    /// so they read as "red bar 16 / 16", "blue bar 2 / 2", "diamond 1" (developer's choice 2026-12-12: what is seen,
    /// not what it means).
    /// </summary>
    private static string Seen(Control c, string text) => (string)c.Name switch
    {
        Vitals.HpTextName => "red bar " + text,
        Vitals.PwTextName => "blue bar " + text,
        Vitals.LevelTextName => "diamond " + text,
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
        RadialMenu => ("ring", null),
        HubView => ("hub", null),
        ViewTabs => ("view tabs", null),
        ItemsView => ("items", null),
        SpellsView => ("spells", null),
        CharacterSheetView => ("character", null),
        FavouritesView => ("favourites", null),
        ContextList => ("actions", null),
        HintView => ("tip", null),
        HoverTip or TileTip => ("tip popup", null),
        MinimapView or Minimap => ("minimap", null),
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

    private static string? Plain(Control c)
    {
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

    /// <summary>The texts of the labels beneath a button, its keycap's left out.</summary>
    private static IEnumerable<string> Labels(Node n)
    {
        foreach (var child in n.GetChildren())
        {
            if (child is CanvasItem { Visible: false } || child.Name == "Keycap") continue;
            if (child is Control c && Plain(c) is string t) yield return t;
            foreach (var inner in Labels(child)) yield return inner;
        }
    }

    private static string? Key(BaseButton b) =>
        HudButton.KeysShown && b is Button btn && HudButton.KeyOf(btn) is { Length: > 0 } k ? k : null;
}
