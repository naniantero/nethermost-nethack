namespace NetHack3D.Core.Bench;

/// <summary>Peak and median of a stop's per-frame samples.</summary>
public static class BenchStats
{
    /// <summary>Peak and median of the samples; the median of an even count is the lower middle. Empty gives (0, 0).</summary>
    public static (int Peak, int Median) Of(IReadOnlyList<int> samples)
    {
        if (samples.Count == 0) return (0, 0);
        var sorted = samples.OrderBy(s => s).ToArray();
        return (sorted[^1], sorted[(sorted.Length - 1) / 2]);
    }
}
