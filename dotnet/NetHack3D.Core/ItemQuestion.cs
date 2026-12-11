namespace NetHack3D.Core;

/// <summary>A selectable Menu line of an ItemQuestion that is not a pack item ("- (bare hands)").</summary>
public sealed record ItemQuestionExtra(int Index, string Letter, string Text)
{
    private const string Your = "your "; // the Core's "your bare hands"
    /// <summary>Its row's words: "your bare hands (wielded)" → "Bare hands (wielded)", "(list everything)" → "List everything".</summary>
    public string Label
    {
        get
        {
            string t = Text.Trim();
            if (t.StartsWith('(') && t.EndsWith(')'))
                t = t[1..^1];
            if (t.StartsWith(Your, StringComparison.Ordinal))
                t = t[Your.Length..];
            return ItemsList.Capitalise(t);
        }
    }
}

/// <summary>
/// A Core item Menu that asks for one item of the pack ("What do you want to wield?", force_invmenu):
/// answered in the Items view (prompt mode) instead of a dialog. Only a pick-one Menu whose every object line
/// names a pack item (same letter, same name) counts; anything else stays a dialog.
/// </summary>
public sealed class ItemQuestion
{
    private readonly Dictionary<string, int> _index;
    private readonly HashSet<string> _pack;
    private readonly int? _everything; // the "* (list everything)" line: the rest of the pack behind it

    public string Title { get; }
    public IReadOnlyList<ItemQuestionExtra> Extras { get; }

    private ItemQuestion(string title, Dictionary<string, int> index, HashSet<string> pack, int? everything,
        IReadOnlyList<ItemQuestionExtra> extras)
    {
        Title = title;
        _index = index;
        _pack = pack;
        _everything = everything;
        Extras = extras;
    }

    /// <summary>The Menu line to answer with for a pack letter, or null if the Core does not offer it.</summary>
    public int? IndexOf(string letter) => _index.TryGetValue(letter, out int i) ? i : null;

    /// <summary>
    /// How to answer with a pack item: its own line, or, for one the Core left out as unlikely,
    /// "* (list everything)" and then its letter again (`Again`). Null if the item cannot be the answer.
    /// </summary>
    public ItemMenuPick? Answer(string letter)
    {
        if (IndexOf(letter) is int i)
            return new ItemMenuPick(i, false);
        if (_everything is int all && _pack.Contains(letter))
            return new ItemMenuPick(all, true);
        return null;
    }

    /// <summary>How to answer with an extra line ("- (bare hands)"): its own line.</summary>
    public ItemMenuPick Answer(ItemQuestionExtra extra) => new(extra.Index, false);

    public static ItemQuestion? From(MenuData menu, IReadOnlyList<InventoryItem> pack)
    {
        if (menu.How != MenuHow.One)
            return null;
        var names = pack.ToDictionary(p => p.Letter, p => p.Name);
        var index = new Dictionary<string, int>();
        var extras = new List<ItemQuestionExtra>();
        int? everything = null;
        for (int i = 0; i < menu.Items.Count; i++)
        {
            var line = menu.Items[i];
            if (!line.Selectable)
                continue;
            if (!line.IsObject)
            {
                // "* (list everything)" / "? (list likely candidates)" only change which rows are
                // lit: every row answers (Answer), so neither is a button.
                if (line.Letter == CoreText.ListEverything)
                    everything = i;
                else if (line.Letter != "?")
                    extras.Add(new ItemQuestionExtra(i, line.Letter, line.Text));
                continue;
            }
            if (!names.TryGetValue(line.Letter, out var name) || name != line.Text)
                return null;
            index[line.Letter] = i;
        }
        return index.Count == 0 ? null : new ItemQuestion(menu.Prompt, index, names.Keys.ToHashSet(), everything, extras);
    }
}
