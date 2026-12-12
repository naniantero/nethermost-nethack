using NetHack3D.Core;
using Xunit;

namespace NetHack3D.Core.Tests;

/// <summary>Agent-tester issue 07 (developer's choice 1c, 2026-12-12): two fingers zoom the camera.</summary>
public class PinchTests
{
    [Fact]
    public void Fingers_apart_close_in_together_pull_back()
    {
        var p = new Pinch();
        p.Touch(0, 100, 100, down: true);
        Assert.Equal(1f, p.Drag(0, 110, 100)); // one finger: no zoom
        p.Touch(1, 210, 100, down: true);
        Assert.True(p.Active);
        Assert.Equal(0.5f, p.Drag(1, 310, 100), 3); // spread 100 → 200: twice as close
        Assert.Equal(2f, p.Drag(1, 210, 100), 3); // back to 100: twice as far
        p.Touch(1, 210, 100, down: false);
        Assert.False(p.Active);
        Assert.Equal(1f, p.Drag(0, 50, 100));
    }

    [Fact]
    public void Fingers_on_one_spot_do_not_zoom()
    {
        var p = new Pinch();
        p.Touch(0, 100, 100, down: true);
        p.Touch(1, 100, 100, down: true);
        Assert.Equal(1f, p.Drag(1, 140, 100)); // from no spread: no ratio
    }
}
