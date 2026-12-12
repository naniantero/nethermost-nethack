using Xunit;

namespace NetHack3D.Core.Tests;

public class SnapshotTests
{
    [Fact]
    public void HeroDied_OnlyWithTheHeroDieEvent()
    {
        Assert.False(new Snapshot().HeroDied);
        Assert.False(new Snapshot { Events = new[] { new CombatEvent(CombatEvent.Kill, 1, 1, 1, 1, 5) } }.HeroDied);
        Assert.True(new Snapshot { Events = new[] { new CombatEvent(CombatEvent.HeroDie, 1, 1, 1, 1, -1) } }.HeroDied);
    }
}
