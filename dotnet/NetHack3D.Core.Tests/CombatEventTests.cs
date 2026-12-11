using NetHack3D.Core;
using Xunit;

namespace NetHack3D.Core.Tests;

public class CombatEventTests
{
    [Theory]
    [InlineData(CombatEvent.Hit, 5, 6)]      // the hero's blow lands on the monster's Tile
    [InlineData(CombatEvent.Miss, 5, 6)]
    [InlineData(CombatEvent.HeroHit, 4, 7)]  // the monster struck from its Tile
    [InlineData(CombatEvent.HeroMiss, 4, 7)]
    public void A_blow_names_the_monster_Tile(string kind, int x, int y)
    {
        var e = new CombatEvent(kind, 5, 6, 4, 7, -1);
        Assert.Equal(new TilePos(x, y), e.MonsterTile);
    }

    [Theory]
    [InlineData(CombatEvent.Kill)]
    [InlineData(CombatEvent.HeroDie)]
    public void A_death_has_no_monster_Tile(string kind)
    {
        Assert.Null(new CombatEvent(kind, 5, 6, 4, 7, -1).MonsterTile);
    }
}
