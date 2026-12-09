namespace NetHack3D.Core;

/// <summary>A selectable Menu line of an ItemQuestion that is not a pack item ("- (bare hands)", "* (list everything)").</summary>
public sealed record ItemQuestionExtra(int Index, string Letter, string Text);

/// <summary>
/// A Core item Menu that asks for one item of the pack ("What do you want to wield?", force_invmenu):
/// answered in the pack column instead of a dialog. Only a pick-one Menu whose every object line
/// names a pack item (same letter, same name) counts; anything else stays a dialog.
/// </summary>
public sealed class ItemQuestion
{
    private const int PickOne = 1;

    private readonly Dictionary<string, int> _index;

    public string Title { get; }
    public IReadOnlyList<ItemQuestionExtra> Extras { get; }

    private ItemQuestion(string title, Dictionary<string, int> index, IReadOnlyList<ItemQuestionExtra> extras)
    {
        Title = title;
        _index = index;
        Extras = extras;
    }

    /// <summary>The pack letters the Core offers.</summary>
    public IEnumerable<string> Letters => _index.Keys;

    /// <summary>The Menu line to answer with for a pack letter, or null if the Core does not offer it.</summary>
    public int? IndexOf(string letter) => _index.TryGetValue(letter, out int i) ? i : null;

    public static ItemQuestion? From(MenuData menu, IReadOnlyList<InventoryItem> pack)
    {
        if (menu.How != PickOne)
            return null;
        var names = pack.ToDictionary(p => p.Letter, p => p.Name);
        var index = new Dictionary<string, int>();
        var extras = new List<ItemQuestionExtra>();
        for (int i = 0; i < menu.Items.Count; i++)
        {
            var line = menu.Items[i];
            if (!line.Selectable)
                continue;
            if (!line.IsObject)
            {
                extras.Add(new ItemQuestionExtra(i, line.Letter, line.Text));
                continue;
            }
            if (!names.TryGetValue(line.Letter, out var name) || name != line.Text)
                return null;
            index[line.Letter] = i;
        }
        return index.Count == 0 ? null : new ItemQuestion(menu.Prompt, index, extras);
    }
}
