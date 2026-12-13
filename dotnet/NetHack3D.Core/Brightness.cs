using System.Globalization;

namespace NetHack3D.Core;

/// <summary>
/// The player's brightness for the 3D view, a gamma set by the slider on Settings' Display page (agent-tester issue
/// 07, developer's choice 2026-12-13: stepless): a dark Level is lifted by the player's choice, not relit. Saved when the slider is let go (<see cref="Save"/>).
/// </summary>
public sealed class Brightness
{
    /// <summary>The game as lit: the slider's left end and a fresh install's gamma.</summary>
    public const float Min = 1.0f;
    /// <summary>The slider's right end.</summary>
    public const float Max = 2.0f;
    private const int Decimals = 2; // what is kept and saved

    private readonly string _path;
    private bool _unsaved;

    /// <summary>The gamma, <see cref="Min"/>..<see cref="Max"/>.</summary>
    public float Gamma { get; private set; } = Min;

    /// <summary>The game as lit: no curve to apply.</summary>
    public bool IsNormal => Gamma <= Min;

    /// <summary>Reads the saved gamma at `path` (Godot ConfigFile-compatible INI); a missing file or unreadable value is
    /// <see cref="Min"/>, an out-of-range one is clamped.</summary>
    public Brightness(string path)
    {
        _path = path;
        foreach (var (key, val) in CoreFiles.ReadValues(_path))
        {
            if (key == "gamma" && float.TryParse(val, NumberStyles.Float, CultureInfo.InvariantCulture, out float g))
                Gamma = Keep(g);
        }
    }

    /// <summary>Sets the gamma (clamped, to <see cref="Decimals"/> places), unsaved; true when it changed.</summary>
    public bool Set(float gamma)
    {
        float g = Keep(gamma);
        if (g == Gamma)
            return false;
        Gamma = g;
        _unsaved = true;
        return true;
    }

    /// <summary>Writes the gamma, if <see cref="Set"/> changed it since the last save (the player let the slider go).</summary>
    public void Save()
    {
        if (!_unsaved)
            return;
        _unsaved = false;
        CoreFiles.WriteAll(_path, $"[display]\ngamma={Gamma.ToString(CultureInfo.InvariantCulture)}\n");
    }

    /// <summary>A 0..1 channel value through the gamma curve: black and white stay, the darks lift most.</summary>
    public static float Curve(float x, float gamma) => MathF.Pow(Math.Clamp(x, 0.0f, 1.0f), 1.0f / gamma);

    private static float Keep(float gamma) => float.IsFinite(gamma) ? MathF.Round(Math.Clamp(gamma, Min, Max), Decimals) : Min;
}
