namespace NetHack3D.Core.Bench;

/// <summary>
/// The supervisor's side of a bench run (spec "Supervisor"): each runner child writes one part, a child that wrote none
/// gets a failed part in its place, and the parts merge into the run's file.
/// </summary>
public static class BenchParts
{
    /// <summary>The perf mode's name, as RunInfo.Mode and the command line say it.</summary>
    public const string PerfMode = "perf";

    /// <summary>The soak mode's name.</summary>
    public const string SoakMode = "soak";

    /// <summary>
    /// One run of <paramref name="parts"/>' stops and seeds, in order. Its Info is the first part's that was measured (a
    /// failed part knows no renderer or window), with <paramref name="commit"/>. A stop or seed in two parts is refused (<see cref="BenchRun.Validate"/>).
    /// </summary>
    public static BenchRun Merge(IReadOnlyList<BenchRun> parts, string commit)
    {
        if (parts.Count == 0)
            throw new ArgumentException("no parts to merge", nameof(parts));
        var info = (parts.FirstOrDefault(p => p.Info.Renderer.Length > 0) ?? parts[0]).Info;
        var run = new BenchRun(info with { Commit = commit },
            parts.SelectMany(p => p.Stops).ToList(), parts.SelectMany(p => p.Seeds).ToList());
        run.Validate("the merged run");
        return run;
    }

    /// <summary>
    /// The part of a child that wrote none: perf stop or soak seed <paramref name="id"/> ended as <paramref name="kind"/>
    /// (hang or crash), with the child's last log lines <paramref name="tail"/>.
    /// </summary>
    public static BenchRun Failed(string mode, string id, string kind, string tail)
    {
        var info = new RunInfo("", "", "", 0, 0, mode);
        if (mode == PerfMode)
            return new BenchRun(info, [new PerfStop(id, 0, "", 0, kind, "", 0, 0, 0, 0, 0, tail)], []);
        if (mode != SoakMode)
            throw new ArgumentException($"unknown mode '{mode}': {PerfMode} or {SoakMode}", nameof(mode));
        if (!ulong.TryParse(id, out ulong seed))
            throw new ArgumentException($"a soak part's id is its seed, not '{id}'", nameof(id));
        var error = new SoakError(kind, BenchCompare.ErrorSignature(kind, "the runner's process wrote no result"), seed, 0, 0,
            [], tail.Split('\n'));
        return new BenchRun(info, [], [new SoakSeed(seed, kind, 0, 0, 0, 0, [error])]);
    }
}
