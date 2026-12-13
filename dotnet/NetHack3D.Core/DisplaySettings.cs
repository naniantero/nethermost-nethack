using System.Globalization;

namespace NetHack3D.Core;

/// <summary>
/// The player's Display settings, the sliders on Settings' Display page (agent-tester issue 07), stepless: the 3D view's
/// brightness, a gamma (developer's choice 2026-12-13: a dark Level is lifted by the player's choice, not relit), and the
/// camera's distance (developer's choice 2026-12-13: a cramped view is pulled back by the player, the wheel, pinch and
/// right stick moving the same value). Saved when a slider is let go or a zoom settles (<see cref="Save"/>).
/// </summary>
public sealed class DisplaySettings
{
    /// <summary>The game as lit: the Brightness slider's left end and a fresh install's gamma.</summary>
    public const float GammaMin = 1.0f;
    /// <summary>The Brightness slider's right end.</summary>
    public const float GammaMax = 2.0f;
    /// <summary>The camera at its closest, a share of the screen's own distance.</summary>
    public const float CameraMin = 0.8f;
    /// <summary>The camera pulled back the furthest.</summary>
    public const float CameraMax = 1.8f;
    /// <summary>The screen's own distance: a fresh install's.</summary>
    public const float CameraNormal = 1.0f;
    private const int Decimals = 2; // what is kept and saved

    private readonly string _path;
    private bool _unsaved;

    /// <summary>The gamma, <see cref="GammaMin"/>..<see cref="GammaMax"/>.</summary>
    public float Gamma { get; private set; } = GammaMin;

    /// <summary>The camera's distance as a share of the screen's own, <see cref="CameraMin"/>..<see cref="CameraMax"/>.</summary>
    public float Camera { get; private set; } = CameraNormal;

    /// <summary>The game as lit: no curve to apply.</summary>
    public bool IsNormalGamma => Gamma <= GammaMin;

    /// <summary>Reads the saved values at `path` (Godot ConfigFile-compatible INI); a missing file or unreadable value is
    /// the fresh install's, an out-of-range one is clamped.</summary>
    public DisplaySettings(string path)
    {
        _path = path;
        foreach (var (key, val) in CoreFiles.ReadValues(_path))
        {
            if (!float.TryParse(val, NumberStyles.Float, CultureInfo.InvariantCulture, out float v))
                continue;
            if (key == "gamma")
                Gamma = KeepGamma(v);
            else if (key == "camera")
                Camera = KeepCamera(v);
        }
    }

    /// <summary>Sets the gamma (clamped, to <see cref="Decimals"/> places), unsaved; true when it changed.</summary>
    public bool SetGamma(float gamma)
    {
        float g = KeepGamma(gamma);
        if (g == Gamma)
            return false;
        Gamma = g;
        _unsaved = true;
        return true;
    }

    /// <summary>Sets the camera's distance (clamped, to <see cref="Decimals"/> places), unsaved; true when it changed.</summary>
    public bool SetCamera(float camera)
    {
        float c = KeepCamera(camera);
        if (c == Camera)
            return false;
        Camera = c;
        _unsaved = true;
        return true;
    }

    /// <summary>Writes both, if a Set changed one since the last save (a slider let go, a zoom settled).</summary>
    public void Save()
    {
        if (!_unsaved)
            return;
        _unsaved = false;
        CoreFiles.WriteAll(_path, "[display]\n"
            + $"gamma={Gamma.ToString(CultureInfo.InvariantCulture)}\n"
            + $"camera={Camera.ToString(CultureInfo.InvariantCulture)}\n");
    }

    /// <summary>A 0..1 channel value through the gamma curve: black and white stay, the darks lift most.</summary>
    public static float Curve(float x, float gamma) => MathF.Pow(Math.Clamp(x, 0.0f, 1.0f), 1.0f / gamma);

    private static float KeepGamma(float g) => float.IsFinite(g) ? MathF.Round(Math.Clamp(g, GammaMin, GammaMax), Decimals) : GammaMin;
    private static float KeepCamera(float c) => float.IsFinite(c) ? MathF.Round(ClampCamera(c), Decimals) : CameraNormal;

    /// <summary>A camera distance within <see cref="CameraMin"/>..<see cref="CameraMax"/>, unrounded (the camera's own,
    /// so a slow zoom never stalls on the kept places).</summary>
    public static float ClampCamera(float c) => Math.Clamp(c, CameraMin, CameraMax);
}
