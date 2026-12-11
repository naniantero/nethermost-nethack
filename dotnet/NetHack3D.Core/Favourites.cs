using System.Globalization;
using System.Text;

namespace NetHack3D.Core;

/// <summary>A Favourites row: a starred item or spell, with its letter.</summary>
public sealed record Favourite(string Letter, InventoryItem? Item, SpellEntry? Spell);

/// <summary>A typed letter in the Favourites list: the row it goes to, and whether that picks the row.</summary>
public readonly record struct FavouriteTyped(int Row, bool Pick);

/// <summary>
/// The Favourites list: items starred by hand, spells starred once when learned (an unstar sticks). An
/// item's star belongs to the item at its letter; it goes when the letter empties or comes to hold a
/// different kind of item (another glyph). Saved per game at once to `path`, one line per star. Pure C#.
/// </summary>
public sealed class Favourites
{
    private readonly string _path;
    private readonly Dictionary<string, int> _items = new(StringComparer.Ordinal); // letter -> glyph
    private readonly Dictionary<string, string> _spells = new(StringComparer.Ordinal); // starred: letter -> name
    private readonly Dictionary<string, string> _seen = new(StringComparer.Ordinal); // every spell starred once: letter -> name

    public Favourites(string path)
    {
        _path = path;
        Load();
    }

    public bool IsStarred(InventoryItem it) => _items.TryGetValue(it.Letter, out int g) && Same(it, it.Letter, g);

    /// <summary>The item at a letter is the same item while it keeps its glyph.</summary>
    private static bool Same(InventoryItem it, string letter, int glyph) => it.Letter == letter && it.Glyph == glyph;

    /// <summary>The pack's item that still is `it` (same letter and glyph), or null.</summary>
    public static InventoryItem? Holding(IReadOnlyList<InventoryItem> pack, InventoryItem it) =>
        pack.FirstOrDefault(p => Same(p, it.Letter, it.Glyph));

    /// <summary>
    /// A typed letter: one row holds it, that row is picked; an item and a spell share it, the cursor goes to
    /// the next of them (the first when it is on neither) and Enter picks. Null: no row holds it.
    /// </summary>
    public static FavouriteTyped? Typed(IReadOnlyList<Favourite> rows, int cursor, string letter)
    {
        var at = Enumerable.Range(0, rows.Count).Where(i => rows[i].Letter == letter).ToList();
        if (at.Count == 0)
            return null;
        if (at.Count == 1)
            return new FavouriteTyped(at[0], true);
        return new FavouriteTyped(at.Contains(cursor) ? at.FirstOrDefault(i => i > cursor, at[0]) : at[0], false);
    }

    public void Toggle(InventoryItem it)
    {
        if (IsStarred(it))
            _items.Remove(it.Letter);
        else
            _items[it.Letter] = it.Glyph;
        Save();
    }

    public bool IsStarred(SpellEntry sp) => _spells.TryGetValue(sp.Letter, out var n) && n == sp.Name;

    public void Toggle(SpellEntry sp)
    {
        if (IsStarred(sp))
            _spells.Remove(sp.Letter);
        else
            _spells[sp.Letter] = sp.Name;
        _seen[sp.Letter] = sp.Name;
        Save();
    }

    /// <summary>The spell list now: a spell not seen before is starred, once (an unstar sticks).</summary>
    public void SyncSpells(IReadOnlyList<SpellEntry> spells)
    {
        bool changed = false;
        foreach (var sp in spells)
        {
            if (_seen.TryGetValue(sp.Letter, out var n) && n == sp.Name)
                continue;
            _seen[sp.Letter] = sp.Name;
            _spells[sp.Letter] = sp.Name;
            changed = true;
        }
        if (changed)
            Save();
    }

    /// <summary>The pack now (a Snapshot that carries it).</summary>
    public void SyncPack(IReadOnlyList<InventoryItem> pack)
    {
        var gone = _items.Where(kv => !pack.Any(it => Same(it, kv.Key, kv.Value))).Select(kv => kv.Key).ToList();
        foreach (string letter in gone)
            _items.Remove(letter);
        if (gone.Count > 0)
            Save();
    }

    /// <summary>A new game (no save to restore): no stars, no spells seen.</summary>
    public void Clear()
    {
        _items.Clear();
        _spells.Clear();
        _seen.Clear();
        Save();
    }

    /// <summary>The starred rows: items in pack order, then spells.</summary>
    public List<Favourite> Rows(IReadOnlyList<InventoryItem> pack, IReadOnlyList<SpellEntry> spells)
    {
        var rows = new List<Favourite>();
        foreach (var it in pack)
        {
            if (IsStarred(it))
                rows.Add(new Favourite(it.Letter, it, null));
        }
        foreach (var sp in spells)
        {
            if (IsStarred(sp))
                rows.Add(new Favourite(sp.Letter, null, sp));
        }
        return rows;
    }

    private void Load()
    {
        if (!File.Exists(_path))
            return;
        foreach (string raw in File.ReadLines(_path))
        {
            string[] f = raw.Trim().Split(' ', 3);
            if (f.Length < 3)
                continue;
            if (f[0] == "item" && int.TryParse(f[2], NumberStyles.Integer, CultureInfo.InvariantCulture, out int g))
                _items[f[1]] = g;
            else if (f[0] == "spell")
                _spells[f[1]] = f[2];
            else if (f[0] == "seen")
                _seen[f[1]] = f[2];
        }
    }

    private void Save()
    {
        var sb = new StringBuilder();
        foreach (var kv in _items)
            sb.Append("item ").Append(kv.Key).Append(' ').Append(kv.Value.ToString(CultureInfo.InvariantCulture)).Append('\n');
        foreach (var kv in _spells)
            sb.Append("spell ").Append(kv.Key).Append(' ').Append(kv.Value).Append('\n');
        foreach (var kv in _seen)
            sb.Append("seen ").Append(kv.Key).Append(' ').Append(kv.Value).Append('\n');
        CoreFiles.WriteAll(_path, sb.ToString());
    }
}
