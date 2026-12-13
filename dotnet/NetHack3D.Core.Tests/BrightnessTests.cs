using NetHack3D.Core;
using Xunit;

namespace NetHack3D.Core.Tests;

public class BrightnessTests : IDisposable
{
    private readonly string _path = Path.Combine(Path.GetTempPath(), $"brightness_test_{Guid.NewGuid():N}.cfg");

    public void Dispose()
    {
        if (File.Exists(_path))
            File.Delete(_path);
    }

    [Fact]
    public void A_fresh_install_is_the_game_as_lit()
    {
        var b = new Brightness(_path);
        Assert.Equal(Brightness.Min, b.Gamma);
        Assert.True(b.IsNormal);
        Assert.False(File.Exists(_path));
    }

    [Fact]
    public void A_gamma_is_kept_on_Save_and_read_back()
    {
        var b = new Brightness(_path);
        Assert.True(b.Set(1.4567f));
        Assert.Equal(1.46f, b.Gamma);
        Assert.False(b.IsNormal);
        Assert.False(File.Exists(_path)); // a slide writes nothing until let go
        b.Save();
        Assert.Equal(1.46f, new Brightness(_path).Gamma);
    }

    [Fact]
    public void A_change_under_the_kept_places_is_no_change()
    {
        var b = new Brightness(_path);
        b.Set(1.5f);
        Assert.False(b.Set(1.502f));
        Assert.Equal(1.5f, b.Gamma);
    }

    [Fact]
    public void A_gamma_is_kept_within_the_slider()
    {
        var b = new Brightness(_path);
        b.Set(9f);
        Assert.Equal(Brightness.Max, b.Gamma);
        b.Set(0.2f);
        Assert.Equal(Brightness.Min, b.Gamma);
        b.Set(float.NaN);
        Assert.Equal(Brightness.Min, b.Gamma);
    }

    [Fact]
    public void A_bad_saved_gamma_is_kept_in_range()
    {
        File.WriteAllText(_path, "[display]\ngamma=42\n");
        Assert.Equal(Brightness.Max, new Brightness(_path).Gamma);
        File.WriteAllText(_path, "[display]\ngamma=bright\n");
        Assert.Equal(Brightness.Min, new Brightness(_path).Gamma);
    }

    [Fact]
    public void The_curve_keeps_black_and_white_and_lifts_the_darks_most()
    {
        Assert.Equal(0.0f, Brightness.Curve(0.0f, 1.6f));
        Assert.Equal(1.0f, Brightness.Curve(1.0f, 1.6f));
        Assert.Equal(0.1f, Brightness.Curve(0.1f, 1.0f), 5);
        float darkLift = Brightness.Curve(0.1f, 1.6f) - 0.1f;
        float lightLift = Brightness.Curve(0.8f, 1.6f) - 0.8f;
        Assert.True(darkLift > lightLift, $"dark +{darkLift}, light +{lightLift}");
    }
}
