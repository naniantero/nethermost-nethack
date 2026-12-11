namespace NetHack3D.Core;

/// <summary>How likely a spell is to fail, as the Spells and Favourites views colour its fail %.</summary>
public enum FailRisk { Sure, Chancy, Likely }

/// <summary>The Spells view's rows and its one verb (Hub →).</summary>
public static class SpellsList
{
    /// <summary>The rows: every spell, or in prompt mode only those the Core's cast Menu offers.</summary>
    public static IReadOnlyList<SpellEntry> Rows(IReadOnlyList<SpellEntry> spells, SpellQuestion? ask) =>
        ask == null ? spells : spells.Where(s => ask.IndexOf(s.Letter) != null).ToList();

    /// <summary>Up to 10 % sure, under 50 % chancy, from 50 % likely to fail.</summary>
    public static FailRisk RiskOf(int fail) => fail switch
    {
        <= 10 => FailRisk.Sure,
        < 50 => FailRisk.Chancy,
        _ => FailRisk.Likely,
    };

    /// <summary>Cast: the Core's `Z`, then the spell's letter picked in its Menu (a direction prompt may follow).</summary>
    public static CommandEntry Cast(SpellEntry sp) => Commands.Cast with { Pick = sp.Letter };

    /// <summary>"force bolt" → "Force bolt".</summary>
    public static string RowName(SpellEntry sp) => ItemsList.Capitalise(sp.Name);
}
