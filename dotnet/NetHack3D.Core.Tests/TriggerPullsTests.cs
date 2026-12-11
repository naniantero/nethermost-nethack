using NetHack3D.Core;
using Xunit;

namespace NetHack3D.Core.Tests;

public class TriggerPullsTests
{
    [Fact]
    public void A_pull_counts_once_until_let_go()
    {
        var t = new TriggerPulls();
        Assert.Equal(0, t.Pulled(right: false, 0.3f));
        Assert.Equal(-1, t.Pulled(right: false, TriggerPulls.HeldAt));
        Assert.Equal(0, t.Pulled(right: false, 0.9f)); // still down
        Assert.Equal(1, t.Pulled(right: true, 1f));     // the other trigger is its own
        Assert.Equal(0, t.Pulled(right: false, 0.1f)); // let go
        Assert.Equal(-1, t.Pulled(right: false, 0.8f));
    }

    [Fact]
    public void Reset_counts_both_as_up()
    {
        var t = new TriggerPulls();
        t.Pulled(right: true, 1f);
        t.Reset();
        Assert.Equal(1, t.Pulled(right: true, 1f));
    }
}
