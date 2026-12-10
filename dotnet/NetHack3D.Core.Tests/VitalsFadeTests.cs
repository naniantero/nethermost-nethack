using NetHack3D.Core;
using Xunit;

namespace NetHack3D.Core.Tests;

public class VitalsFadeTests
{
    [Fact]
    public void Full_vitals_with_no_icon_fade_after_the_delay()
    {
        var f = new VitalsFade();
        f.Status(16, 16, 5, 5, 0);
        Assert.True(f.Shown);
        f.Tick(VitalsFade.Delay - 0.1f);
        Assert.True(f.Shown);
        f.Tick(0.2f);
        Assert.False(f.Shown);
    }

    [Theory]
    [InlineData(9, 16, 5, 5, 0)] // hurt
    [InlineData(16, 16, 2, 5, 0)] // short of Pw
    [InlineData(16, 16, 5, 5, 1)] // Hungry
    public void Anything_short_keeps_the_vitals(int hp, int hpMax, int pw, int pwMax, int icons)
    {
        var f = new VitalsFade();
        f.Status(hp, hpMax, pw, pwMax, icons);
        f.Tick(60);
        Assert.True(f.Shown);
    }

    [Theory]
    [InlineData(12, 16, 5, 5, 0)] // hit
    [InlineData(20, 20, 5, 5, 0)] // a level up: still full, but changed
    [InlineData(16, 16, 3, 5, 0)] // cast a spell
    [InlineData(16, 16, 5, 5, 1)] // got Hungry
    public void Faded_vitals_come_back_on_a_change(int hp, int hpMax, int pw, int pwMax, int icons)
    {
        var f = Faded();
        f.Status(hp, hpMax, pw, pwMax, icons);
        Assert.True(f.Shown);
    }

    [Fact]
    public void The_same_status_again_leaves_them_faded()
    {
        var f = Faded();
        f.Status(16, 16, 5, 5, 0);
        Assert.False(f.Shown);
    }

    [Fact]
    public void Healed_back_to_full_they_fade_after_the_delay_again()
    {
        var f = Faded();
        f.Status(12, 16, 5, 5, 0);
        f.Tick(60);
        f.Status(16, 16, 5, 5, 0);
        f.Tick(VitalsFade.Delay - 0.1f);
        Assert.True(f.Shown);
        f.Tick(0.2f);
        Assert.False(f.Shown);
    }

    [Fact]
    public void The_clock_runs_only_while_whole_and_shown()
    {
        var f = new VitalsFade();
        f.Status(9, 16, 5, 5, 0);
        Assert.False(f.Counting); // hurt: nothing to count down
        f.Status(16, 16, 5, 5, 0);
        Assert.True(f.Counting);
        f.Tick(VitalsFade.Delay + 1);
        Assert.False(f.Counting); // faded: done
    }

    private static VitalsFade Faded()
    {
        var f = new VitalsFade();
        f.Status(16, 16, 5, 5, 0);
        f.Tick(VitalsFade.Delay + 1);
        Assert.False(f.Shown);
        return f;
    }
}
