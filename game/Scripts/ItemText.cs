using Godot;
using Godot.Collections;
using NetHack3D.Core;

namespace NetHack3D;

/// <summary>
/// How an inventory item reads in the HUD: BUC colours, class icons and worn badges,
/// shared by the Items view, the Here panel, the pick-up menu, Favourites and the Character sheet.
/// </summary>
public static class ItemText
{
    /// <summary>The colour of a BUC line in text: blessed and cursed in their frame colours, the rest quiet.</summary>
    public static Color BucTextColor(Buc buc) => buc switch
    {
        Buc.Blessed => HudTheme.BucBlessed,
        Buc.Cursed => HudTheme.BucCursed,
        Buc.Uncursed => HudTheme.ParchmentText,
        _ => HudTheme.MutedSepia,
    };

    /// <summary>The gold icon of a worn or wielded item's slot.</summary>
    private static readonly System.Collections.Generic.Dictionary<string, string> BadgeIcons = new()
    {
        [SlotId.Weapon] = "badge_weapon",
        [SlotId.Offhand] = "badge_shield",
        [SlotId.AltWeapon] = "badge_weapon",
        [SlotId.Quiver] = "badge_quiver",
        [SlotId.RingLeft] = "badge_ring",
        [SlotId.RingRight] = "badge_ring",
        [SlotId.Amulet] = "badge_ring",
        [SlotId.Eyewear] = "badge_eyewear",
    };

    private static string BadgeIcon(string slot) => BadgeIcons.TryGetValue(slot, out var ik) ? ik : "badge_shield";

    /// <summary>The icon of an item's class (gold: the coin); "" for Other, which keeps its glyph.</summary>
    public static string ClassIcon(string itemClass) => ItemsList.IsGold(itemClass) ? "stat_gold" : ItemsList.ClassOf(itemClass) switch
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
    public static string RowIcon(InventoryItem it) => SlotIcon(it.Slot, it.ItemClass);

    /// <summary>The icon of what is (or would be) in `slot`: the quiver's or eyewear's badge there, else the class's.</summary>
    public static string SlotIcon(string slot, string itemClass) =>
        slot is SlotId.Quiver or SlotId.Eyewear ? BadgeIcon(slot) : ClassIcon(itemClass);

    /// <summary>
    /// An item's mark where a row or a slot shows what it is: `icon` at `px` in `tint`, or, where there is
    /// none (Other), the glyph at `glyphPx` in its own colour. Every item mark in the HUD goes through here.
    /// </summary>
    public static Control Mark(string icon, float px, Color tint, string glyphCh, Color glyphColor, int glyphPx)
    {
        if (HudTheme.MakeIconRect(icon, new Vector2(px, px), tint) is { } rect)
            return rect;
        return HudText.Glyph(glyphCh, glyphPx, glyphColor);
    }

    /// <summary>A row's icon colour: gold while worn or wielded, quiet in the pack.</summary>
    public static Color RowTint(InventoryItem it) => it.Slot != "" ? HudTheme.GoldAccent : HudTheme.MutedSepia;

    /// <summary>An item's <see cref="Mark"/>: its <see cref="RowIcon"/>, or its glyph.</summary>
    public static Control Mark(InventoryItem it, float px, Color tint, int glyphPx) =>
        Mark(RowIcon(it), px, tint, it.GlyphCh, NetHackPalette.At(it.GlyphColor), glyphPx);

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
