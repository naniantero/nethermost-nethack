namespace NetHack3D.Core;

/// <summary>
/// The Core's own `Z` Menu ("Choose which spell to cast"): answered in the Spells view's prompt mode
/// instead of a dialog. Only a pick-one Menu whose every selectable line is a known spell (its letter,
/// and its text starting with the spell's name) counts; the `+` spell list with "[sort spells]" stays
/// a dialog.
/// </summary>
public sealed class SpellQuestion
{
    private const int PickOne = 1;

    private readonly Dictionary<string, int> _index;

    public string Title { get; }

    private SpellQuestion(string title, Dictionary<string, int> index)
    {
        Title = title;
        _index = index;
    }

    /// <summary>The Menu line to answer with for a spell letter, or null.</summary>
    public int? IndexOf(string letter) => _index.TryGetValue(letter, out int i) ? i : null;

    public static SpellQuestion? From(MenuData menu, IReadOnlyList<SpellEntry> spells)
    {
        if (menu.How != PickOne)
            return null;
        var names = spells.ToDictionary(s => s.Letter, s => s.Name);
        var index = new Dictionary<string, int>();
        for (int i = 0; i < menu.Items.Count; i++)
        {
            var line = menu.Items[i];
            if (!line.Selectable)
                continue;
            if (line.IsObject || !names.TryGetValue(line.Letter, out var name)
                || !line.Text.StartsWith(name, StringComparison.OrdinalIgnoreCase))
                return null;
            index[line.Letter] = i;
        }
        return index.Count == 0 ? null : new SpellQuestion(menu.Prompt, index);
    }
}

/// <summary>The Spells view's rows and its one verb (Hub →).</summary>
public static class SpellsList
{
    /// <summary>Cast: the Core's `Z`, then the spell's letter picked in its Menu (a direction prompt may follow).</summary>
    public static CommandEntry Cast(SpellEntry sp) => TileCommands.KeysEntry("Cast", "Z") with { Pick = sp.Letter, Spell = sp };

    /// <summary>"force bolt" → "Force bolt".</summary>
    public static string RowName(SpellEntry sp) => ItemsList.Capitalise(sp.Name);
}
