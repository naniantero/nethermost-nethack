using NetHack3D.Core;
using Xunit;

namespace NetHack3D.Core.Tests;

public class DisplaySettingsTests : IDisposable
{
    private readonly string _path = Path.Combine(Path.GetTempPath(), $"display_test_{Guid.NewGuid():N}.cfg");

    public void Dispose()
    {
        if (File.Exists(_path))
            File.Delete(_path);
    }

    [Fact]
    public void A_fresh_install_is_the_game_as_lit_at_the_screens_own_distance()
    {
        var d = new DisplaySettings(_path);
        Assert.Equal(DisplaySettings.GammaMin, d.Gamma);
        Assert.True(d.IsNormalGamma);
        Assert.Equal(DisplaySettings.CameraNormal, d.Camera);
        Assert.False(File.Exists(_path));
    }

    [Fact]
    public void A_gamma_is_kept_on_Save_and_read_back()
    {
        var d = new DisplaySettings(_path);
        Assert.True(d.SetGamma(1.4567f));
        Assert.Equal(1.46f, d.Gamma);
        Assert.False(d.IsNormalGamma);
        Assert.False(File.Exists(_path)); // a slide writes nothing until let go
        d.Save();
        Assert.Equal(1.46f, new DisplaySettings(_path).Gamma);
    }

    [Fact]
    public void A_change_under_the_kept_places_is_no_change()
    {
        var d = new DisplaySettings(_path);
        d.SetGamma(1.5f);
        Assert.False(d.SetGamma(1.502f));
        Assert.Equal(1.5f, d.Gamma);
        d.SetCamera(1.3f);
        Assert.False(d.SetCamera(1.302f));
        Assert.Equal(1.3f, d.Camera);
    }

    [Fact]
    public void A_gamma_is_kept_within_the_slider()
    {
        var d = new DisplaySettings(_path);
        d.SetGamma(9f);
        Assert.Equal(DisplaySettings.GammaMax, d.Gamma);
        d.SetGamma(0.2f);
        Assert.Equal(DisplaySettings.GammaMin, d.Gamma);
        d.SetGamma(float.NaN);
        Assert.Equal(DisplaySettings.GammaMin, d.Gamma);
    }

    [Fact]
    public void A_camera_distance_is_kept_within_the_slider()
    {
        var d = new DisplaySettings(_path);
        d.SetCamera(9f);
        Assert.Equal(DisplaySettings.CameraMax, d.Camera);
        d.SetCamera(0.1f);
        Assert.Equal(DisplaySettings.CameraMin, d.Camera);
        d.SetCamera(float.NaN);
        Assert.Equal(DisplaySettings.CameraNormal, d.Camera);
    }

    [Fact]
    public void Gamma_and_camera_distance_are_saved_together_and_read_back()
    {
        var d = new DisplaySettings(_path);
        d.SetGamma(1.6f);
        d.Save();
        d.SetCamera(1.45f);
        d.Save();
        var back = new DisplaySettings(_path);
        Assert.Equal(1.6f, back.Gamma);
        Assert.Equal(1.45f, back.Camera);
    }

    [Fact]
    public void A_file_saved_before_the_camera_slider_keeps_the_screens_own_distance()
    {
        File.WriteAllText(_path, "[display]\ngamma=1.3\n");
        var d = new DisplaySettings(_path);
        Assert.Equal(1.3f, d.Gamma);
        Assert.Equal(DisplaySettings.CameraNormal, d.Camera);
    }

    [Fact]
    public void A_save_with_nothing_changed_writes_nothing()
    {
        var d = new DisplaySettings(_path);
        d.SetCamera(DisplaySettings.CameraNormal);
        d.Save();
        Assert.False(File.Exists(_path));
    }

    [Fact]
    public void Bad_saved_values_are_kept_in_range()
    {
        File.WriteAllText(_path, "[display]\ngamma=42\ncamera=0.01\n");
        var d = new DisplaySettings(_path);
        Assert.Equal(DisplaySettings.GammaMax, d.Gamma);
        Assert.Equal(DisplaySettings.CameraMin, d.Camera);
        File.WriteAllText(_path, "[display]\ngamma=bright\ncamera=far\n");
        d = new DisplaySettings(_path);
        Assert.Equal(DisplaySettings.GammaMin, d.Gamma);
        Assert.Equal(DisplaySettings.CameraNormal, d.Camera);
    }

    [Fact]
    public void The_curve_keeps_black_and_white_and_lifts_the_darks_most()
    {
        Assert.Equal(0.0f, DisplaySettings.Curve(0.0f, 1.6f));
        Assert.Equal(1.0f, DisplaySettings.Curve(1.0f, 1.6f));
        Assert.Equal(0.1f, DisplaySettings.Curve(0.1f, 1.0f), 5);
        float darkLift = DisplaySettings.Curve(0.1f, 1.6f) - 0.1f;
        float lightLift = DisplaySettings.Curve(0.8f, 1.6f) - 0.8f;
        Assert.True(darkLift > lightLift, $"dark +{darkLift}, light +{lightLift}");
    }
}
