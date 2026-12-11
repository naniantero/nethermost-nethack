using System.Text.RegularExpressions;
using Godot;
using Godot.Collections;
using NetHack3D.Core;

namespace NetHack3D;

/// <summary>
/// How an inventory item reads in the HUD: names, BUC colours and worn badges,
/// shared by the Items view, the Here panel, the pick-up menu, Favourites and the Character sheet.
/// </summary>
public static class ItemText
{
    private static readonly Regex ArticleRegex = new(@"^(an? |the |\d+ )", RegexOptions.Compiled);

    /// <summary>The colour of a BUC line in text: blessed and cursed in their frame colours, the rest quiet.</summary>
    public static Color BucTextColor(string buc) => buc switch
    {
        "blessed" => HudTheme.BucBlessed,
        "cursed" => HudTheme.BucCursed,
        "uncursed" => HudTheme.ParchmentText,
        _ => HudTheme.MutedSepia,
    };

    /// <summary>The gold icon of a worn or wielded item's slot.</summary>
    private static readonly System.Collections.Generic.Dictionary<string, string> BadgeIcons = new()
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

    private static string BadgeIcon(string slot) => BadgeIcons.TryGetValue(slot, out var ik) ? ik : "badge_shield";

    /// <summary>The icon of an item's class (gold: the coin); "" for Other, which keeps its glyph.</summary>
    public static string ClassIcon(string itemClass) => itemClass == "$" ? "stat_gold" : ItemsList.ClassOf(itemClass) switch
    {
        ItemClassTab.Weapons => "badge_weapon",
        ItemClassTab.Armour => "badge_shield",
        ItemClassTab.Rings => "badge_ring",
        ItemClassTab.Amulets => "item_amulet",
        ItemClassTab.Tools => "cmd_apply",
        ItemClassTab.Food => "item_food",
        ItemClassTab.Potions => "cmd_quaff",
        ItemClassTab.Scrolls => "cmd_read",
        ItemClassTab.Spellbooks => "item_spellbook",
        ItemClassTab.Wands => "item_wand",
        ItemClassTab.Gems => "item_gem",
        _ => "",
    };

    /// <summary>
    /// The icon at the start of an Items view row: its class's, but the quiver's or eyewear's badge
    /// when it is there (what it does then matters more than what it is); "" keeps the glyph.
    /// </summary>
    public static string RowIcon(InventoryItem it) =>
        it.Slot is "quiver" or "eyewear" ? BadgeIcon(it.Slot) : ClassIcon(it.ItemClass);

    /// <summary>
    /// "a blessed +1 long sword (weapon in hand)" -> "+1 Long sword": the name without article,
    /// count, BUC or the worn note, for a slot or tile.
    /// </summary>
    public static string ShortName(string name)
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
    public static string Capitalise(string n) => ItemsList.Capitalise(n);

    /// <summary>Command entries as the array the Command ring opens with.</summary>
    public static Godot.Collections.Array ToEntryArray(IReadOnlyList<CommandEntry> entries)
    {
        var arr = new Godot.Collections.Array();
        foreach (var e in entries)
            arr.Add(ToEntryDict(e));
        return arr;
    }

    /// <summary>A Command entry as the dictionary Main.OnRingChosen takes: only the fields it has.</summary>
    public static Dictionary ToEntryDict(CommandEntry e)
    {
        var d = new Dictionary { ["label"] = e.Label };
        if (e.Keys != null)
        {
            var keys = new Godot.Collections.Array();
            foreach (int k in e.Keys)
                keys.Add(k);
            d["keys"] = keys;
        }
        if (e.Travel.HasValue)
            d["travel"] = new Vector2I(e.Travel.Value.X, e.Travel.Value.Y);
        if (e.Then != null)
        {
            var then = new Godot.Collections.Array();
            foreach (int k in e.Then)
                then.Add(k);
            d["then"] = then;
        }
        if (e.More != null)
            d["more"] = ToEntryArray(e.More);
        if (e.Pick != null)
            d["pick"] = e.Pick;
        if (e.Answers != null)
        {
            var answers = new Godot.Collections.Array();
            foreach (var a in e.Answers)
                answers.Add(new Dictionary { ["ask"] = a.Ask, ["key"] = a.Key });
            d["answers"] = answers;
        }
        return d;
    }
}
