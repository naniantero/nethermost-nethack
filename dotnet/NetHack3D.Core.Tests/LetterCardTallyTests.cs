using NetHack3D.Core.Testers;
using Xunit;

namespace NetHack3D.Core.Tests;

public class LetterCardTallyTests
{
    [Fact]
    public void Tally_CountsPerGlyph()
    {
        var t = new LetterCardTally();
        t.Saw(10, 'd', 3, 50);
        t.Saw(10, 'd', 4, 60);
        t.Saw(11, 'k', 4, 61);
        Assert.Equal(2, t.Cards.Count);
        Assert.Equal(new LetterCard(10, "d", 2, 3, 50), t.Cards.Single(c => c.Glyph == 10));
        Assert.Equal(new LetterCard(11, "k", 1, 4, 61), t.Cards.Single(c => c.Glyph == 11));
    }

    [Fact]
    public void Tally_StartsEmpty() => Assert.Empty(new LetterCardTally().Cards);
}
