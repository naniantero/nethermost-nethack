using NetHack3D.Core;
using Xunit;

namespace NetHack3D.Core.Tests;

public class HostilesTests
{
    private static readonly TilePos Hero = new(10, 5);

    private static string Name(int g) => g switch { 1 => "sewer rat", 2 => "tame kitten", _ => "" };

    private static Snapshot Room() =>
        Fixtures.Map(hero: Hero, glyphFill: 0, flags: (byte)(TileFlags.CanSee | TileFlags.Seen));

    private static void Monster(Snapshot s, TilePos at, int glyph)
    {
        s.GClass[at.Index] = (byte)GlyphClass.Monster;
        s.Glyphs[at.Index] = glyph;
    }

    [Fact]
    public void AHostileNextToTheHero_IsBeside()
    {
        var s = Room();
        Monster(s, new TilePos(11, 6), 1);
        Assert.True(Hostiles.Beside(s, Name));
    }

    [Fact]
    public void APetBeside_OrAHostileTwoAway_IsNot()
    {
        var s = Room();
        Monster(s, new TilePos(9, 5), 2);
        Monster(s, new TilePos(12, 5), 1);
        Assert.False(Hostiles.Beside(s, Name));
    }

    [Fact]
    public void AHostileBesideOutOfSight_IsNot()
    {
        var s = Room();
        var at = new TilePos(11, 5);
        Monster(s, at, 1);
        s.Flags[at.Index] = (byte)TileFlags.Seen; // remembered, not seen now
        Assert.False(Hostiles.Beside(s, Name));
    }
}
