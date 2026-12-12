namespace NetHack3D.Core.Testers;

/// <summary>A glyph drawn as a letter card instead of a model: its letter, how often, and where first. The game adds the glyph's name.</summary>
public sealed record LetterCard(int Glyph, string Letter, int Count, int FirstDepth, int FirstTurn);

/// <summary>Counts the glyphs a Level drew as letter cards (missing models), per glyph.</summary>
public sealed class LetterCardTally
{
    private readonly Dictionary<int, LetterCard> _cards = new();
    private readonly List<int> _order = new();

    /// <summary>A glyph's first card, stamped with the depth and turn it was drawn at (its owner saves the tally).</summary>
    public event Action<LetterCard>? FirstSeen;

    /// <summary>Counts one card for <paramref name="glyph"/>, drawn at <paramref name="depth"/> on <paramref name="turn"/>.</summary>
    public void Saw(int glyph, int ch, int depth, int turn)
    {
        if (_cards.TryGetValue(glyph, out var c)) { _cards[glyph] = c with { Count = c.Count + 1 }; return; }
        var card = new LetterCard(glyph, ((char)ch).ToString(), 1, depth, turn);
        _cards[glyph] = card;
        _order.Add(glyph);
        FirstSeen?.Invoke(card);
    }

    /// <summary>One card per glyph, in the order first seen.</summary>
    public IReadOnlyList<LetterCard> Cards => _order.Select(g => _cards[g]).ToList();
}
