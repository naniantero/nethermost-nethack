using System.Text.RegularExpressions;

namespace NetHack3D.Core;

/// <summary>A class tab down the Items view's left side: All, then the classes carried, in this order.</summary>
public enum ItemClassTab
{
    All,
    Weapons,
    Armour,
    Rings,
    Amulets,
    Tools,
    Food,
    Potions,
    Scrolls,
    Spellbooks,
    Wands,
    Gems,
    Other,
}

/// <summary>A row of the Items view: the item, and whether it is lit (dimmed: the Core didn't offer it).</summary>
public sealed record ItemRow(InventoryItem Item, bool Lit);

/// <summary>
/// The Items view's lists (Hub ←): the class tabs the pack fills and the rows of one tab. In prompt mode
/// (the Core asks for one item, an ItemQuestion) the offered items are lit and come first; the rest
/// follow dimmed, still pickable, as NetHack's `*` allows. Also how an item's name is cut for any view.
/// </summary>
public static class ItemsList
{
    private static readonly Regex Article = new(@"^(an? |the )", RegexOptions.Compiled);
    private static readonly Regex ArticleOrCount = new(@"^(an? |the |\d+ )", RegexOptions.Compiled);
    private static readonly Regex BucPrefix = new(@"^(\d+ )?(blessed|uncursed|cursed) ", RegexOptions.Compiled);

    /// <summary>The Bridge's BUC word (`nhb_buc_name`, bridge/nhbridge.h) as a Buc; an unknown word is Unknown.</summary>
    public static Buc ParseBuc(string word) => Enum.GetValues<Buc>().FirstOrDefault(b => BucWord(b) == word);

    /// <summary>A Buc as NetHack (and `nhb_buc_name`) words it: "blessed", "uncursed", "cursed"; "" unknown.</summary>
    public static string BucWord(Buc buc) => buc switch
    {
        Buc.Blessed => "blessed",
        Buc.Uncursed => "uncursed",
        Buc.Cursed => "cursed",
        _ => "",
    };

    /// <summary>The gold class ("$"): the coin, not a class tab of its own.</summary>
    public static bool IsGold(string itemClass) => itemClass == "$";

    public static ItemClassTab ClassOf(string itemClass) => itemClass switch
    {
        ")" => ItemClassTab.Weapons,
        "[" => ItemClassTab.Armour,
        "=" => ItemClassTab.Rings,
        "\"" => ItemClassTab.Amulets,
        "(" => ItemClassTab.Tools,
        "%" => ItemClassTab.Food,
        "!" => ItemClassTab.Potions,
        "?" => ItemClassTab.Scrolls,
        "+" => ItemClassTab.Spellbooks,
        "/" => ItemClassTab.Wands,
        "*" => ItemClassTab.Gems,
        _ => ItemClassTab.Other,
    };

    /// <summary>All, then each class the pack holds, in tab order.</summary>
    public static IReadOnlyList<ItemClassTab> Classes(IReadOnlyList<InventoryItem> pack)
    {
        var carried = pack.Select(p => ClassOf(p.ItemClass)).ToHashSet();
        return Enum.GetValues<ItemClassTab>().Where(t => t == ItemClassTab.All || carried.Contains(t)).ToList();
    }

    /// <summary>The tab's rows in NetHack's pack order; with a question, the offered ones first.</summary>
    public static IReadOnlyList<ItemRow> Rows(IReadOnlyList<InventoryItem> pack, ItemClassTab tab, ItemQuestion? ask = null)
    {
        var rows = pack
            .Where(p => tab == ItemClassTab.All || ClassOf(p.ItemClass) == tab)
            .Select((p, i) => (Item: p, Order: PackOrder(p.ItemClass), At: i))
            .OrderBy(x => x.Order).ThenBy(x => x.At)
            .Select(x => new ItemRow(x.Item, ask == null || ask.IndexOf(x.Item.Letter) != null))
            .ToList();
        return ask == null ? rows : rows.Where(r => r.Lit).Concat(rows.Where(r => !r.Lit)).ToList();
    }

    /// <summary>
    /// "3 uncursed daggers" → "3 Daggers": the count stays, as in the pick-up menu; the article, the worn
    /// note and the BUC word go (BUC has its own column, developer's choice 2026-12-10).
    /// </summary>
    public static string RowName(InventoryItem it)
    {
        string n = it.Name;
        int p = n.IndexOf(" (", StringComparison.Ordinal);
        if (p > 0)
            n = n[..p];
        n = Article.Replace(n, "");
        if (BucPrefix.Match(n) is { Success: true } m && ParseBuc(m.Groups[2].Value) == it.Buc)
            n = m.Groups[1].Value + n[m.Length..]; // only what the BUC column shows: never hides a word
        return Capitalise(n);
    }

    /// <summary>
    /// A row's word for where the item is (agent-tester issue 79: the gold icon alone carried it): Wielded (both hands'
    /// weapons), Alternate, Quivered, else Worn; "" in the pack.
    /// </summary>
    public static string SlotWord(InventoryItem it) => it.Slot switch
    {
        "" => "",
        SlotId.Weapon or SlotId.Offhand => "Wielded",
        SlotId.AltWeapon => "Alternate",
        SlotId.Quiver => "Quivered",
        _ => "Worn",
    };

    /// <summary>"(weapon in hand)" → "Weapon in hand"; "" for an item not worn or wielded.</summary>
    public static string WornAs(InventoryItem it)
    {
        int p = it.Name.IndexOf(" (", StringComparison.Ordinal);
        if (p < 0 || !it.Name.EndsWith(')'))
            return "";
        return Capitalise(it.Name[(p + 2)..^1]);
    }

    /// <summary>
    /// "a blessed +1 long sword (weapon in hand)" → "+1 Long sword": the name without article, count,
    /// BUC word or worn note, for a slot, a context list or a favourite.
    /// </summary>
    public static string ShortName(string name)
    {
        string n = name;
        int p = n.IndexOf(" (", StringComparison.Ordinal);
        if (p > 0)
            n = n[..p];
        n = BucPrefix.Replace(ArticleOrCount.Replace(n, ""), "");
        return Capitalise(n);
    }

    /// <summary>"a +1 long sword (weapon in hand)" → "+1 long sword (weapon in hand)": only the article goes.</summary>
    public static string NoArticle(string name) => Article.Replace(name, "");

    /// <summary>"gold pieces" → "Gold pieces", "+1 spear" → "+1 Spear": the first letter up.</summary>
    public static string Capitalise(string n)
    {
        for (int i = 0; i < n.Length; i++)
            if (char.IsLetter(n[i]))
                return n[..i] + char.ToUpperInvariant(n[i]) + n[(i + 1)..];
        return n;
    }

    private static int PackOrder(string itemClass)
    {
        int i = itemClass.Length == 1 ? MapConstants.InventoryOrder.IndexOf(itemClass[0]) : -1;
        return i < 0 ? MapConstants.InventoryOrder.Length : i;
    }
}
