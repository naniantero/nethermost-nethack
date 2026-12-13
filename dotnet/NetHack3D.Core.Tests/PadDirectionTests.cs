using NetHack3D.Core;
using Xunit;

namespace NetHack3D.Core.Tests;

public class PadDirectionTests
{
    [Fact]
    public void A_held_direction_waits_twice_as_long_before_its_first_repeat()
    {
        Assert.Equal(2 * PadDirection.RepeatSeconds, PadDirection.RepeatAfter(first: true));
        Assert.Equal(PadDirection.RepeatSeconds, PadDirection.RepeatAfter(first: false));
    }

    [Fact]
    public void Maps_eight_ways_and_the_dead_zone()
    {
        Assert.Equal((0f, 0f), PadDirection.ApplyDeadZone(0.2f, 0.2f));
        Assert.Equal((1f, 0f), PadDirection.ApplyDeadZone(1f, 0f));

        Assert.Equal(0, PadDirection.DirKey(0f, 0f));
        Assert.Equal('l', PadDirection.DirKey(1f, 0f));
        Assert.Equal('h', PadDirection.DirKey(-1f, 0f));
        Assert.Equal('j', PadDirection.DirKey(0f, 1f));
        Assert.Equal('k', PadDirection.DirKey(0f, -1f));
        Assert.Equal('u', PadDirection.DirKey(1f, -1f));
        Assert.Equal('y', PadDirection.DirKey(-1f, -1f));
        Assert.Equal('n', PadDirection.DirKey(1f, 1f));
        Assert.Equal('b', PadDirection.DirKey(-1f, 1f));
    }

    [Theory]
    [InlineData(0.9f, 0.2f, 1, 0)]
    [InlineData(-0.9f, 0.2f, -1, 0)]
    [InlineData(0.2f, -0.9f, 0, -1)]
    [InlineData(0.6f, 0.6f, 0, 1)]   // a tie goes to the vertical
    [InlineData(-0.6f, -0.6f, 0, -1)]
    [InlineData(0f, 0f, 0, 0)]
    public void Step4_takes_the_stronger_axis(float x, float y, int dx, int dy) =>
        Assert.Equal((dx, dy), PadDirection.Step4(x, y));

    [Fact]
    public void Step4_can_give_a_tie_to_the_horizontal()
    {
        Assert.Equal((1, 0), PadDirection.Step4(0.6f, 0.6f, tieToY: false));
        Assert.Equal((-1, 0), PadDirection.Step4(-0.6f, 0.6f, tieToY: false));
        Assert.Equal((0, -1), PadDirection.Step4(0.2f, -0.9f, tieToY: false));
        Assert.Equal((0, 0), PadDirection.Step4(0f, 0f, tieToY: false));
    }

    [Theory]
    [InlineData(0.9f, 0.2f, 1, 0)]
    [InlineData(0.5f, -0.5f, 1, -1)]   // a diagonal moves on both axes
    [InlineData(-0.39f, 0.39f, -1, 1)]
    [InlineData(PadDirection.AxisTilt, 0.9f, 0, 1)] // exactly the threshold is no tilt
    [InlineData(-0.2f, -0.2f, 0, 0)]
    public void Step8_each_axis_past_its_threshold(float x, float y, int dx, int dy) =>
        Assert.Equal((dx, dy), PadDirection.Step8(x, y));

    [Theory]
    [InlineData(0.7071f, -0.7071f, true)] // a full NE push
    [InlineData(0f, -0.7071f, false)]     // its N half as the stick comes back, one axis at a time
    [InlineData(0f, -1f, true)]
    public void Aims_only_near_full_tilt(float x, float y, bool aims) =>
        Assert.Equal(aims, PadDirection.Aims(x, y));

    [Fact]
    public void RunKey_IsTheMoveKeyInUpperCase()
    {
        Assert.Equal('L', PadDirection.RunKey(1f, 0f));
        Assert.Equal('Y', PadDirection.RunKey(-0.7f, -0.7f));
        Assert.Equal(0, PadDirection.RunKey(0f, 0f));
    }
}
