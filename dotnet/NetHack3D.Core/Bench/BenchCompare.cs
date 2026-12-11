using System.Text.RegularExpressions;

namespace NetHack3D.Core.Bench;

/// <summary>
/// What a compare row says. Same, Better, LevelChanged, New, Known, Missing: not failures (Missing only means the
/// stop or seed list changed; a part with no JSON becomes a hang or crash part, which is Failed). Worse, Failed: failures.
/// </summary>
public enum Verdict { Same, Better, Worse, LevelChanged, New, Missing, Failed, Known }

/// <summary>One line of the compare table.</summary>
public record CompareRow(string Id, string Measure, string Before, string After, Verdict Verdict);

/// <summary>
/// Comparable false: Why names the field that differs and there are no rows; that is the caller's failure, AnyFailure
/// stays false. AnyFailure: any Worse or Failed row.
/// </summary>
public record CompareResult(bool Comparable, string Why, IReadOnlyList<CompareRow> Rows, bool AnyFailure);

/// <summary>Judges a run against a baseline.</summary>
public static class BenchCompare
{
    /// <summary>A number may move this far (fraction of before) and still be Same.</summary>
    public const double Tolerance = 0.02;

    private const int SignatureMax = 160;
    private static readonly Regex Digits = new(@"\d+", RegexOptions.Compiled);

    /// <summary>kind:first line of text, numbers turned to #, so the same error on another turn or seed matches.</summary>
    public static string ErrorSignature(string kind, string text)
    {
        var line = (text ?? "").Split('\n', 2)[0].TrimEnd('\r');
        var sig = kind + ":" + Digits.Replace(line, "#");
        return sig.Length > SignatureMax ? sig[..SignatureMax] : sig;
    }

    /// <summary>Rows for every stop and seed of both runs, judged within Tolerance.</summary>
    public static CompareResult Compare(BenchRun before, BenchRun after)
    {
        var why = Incomparable(before.Info, after.Info);
        if (why != null) return new CompareResult(false, why, [], false);

        var rows = new List<CompareRow>();
        CompareStops(before, after, rows);
        CompareSeeds(before, after, rows);
        var fail = rows.Any(r => r.Verdict is Verdict.Worse or Verdict.Failed);
        return new CompareResult(true, "", rows, fail);
    }

    private static string? Incomparable(RunInfo b, RunInfo a)
    {
        if (b.Renderer != a.Renderer) return $"Renderer differs: {b.Renderer} vs {a.Renderer}";
        if (b.Width != a.Width) return $"Width differs: {b.Width} vs {a.Width}";
        if (b.Height != a.Height) return $"Height differs: {b.Height} vs {a.Height}";
        if (b.Mode != a.Mode) return $"Mode differs: {b.Mode} vs {a.Mode}";
        return null;
    }

    private static void CompareStops(BenchRun before, BenchRun after, List<CompareRow> rows)
    {
        var old = before.Stops.GroupBy(s => s.Id).ToDictionary(g => g.Key, g => g.First());
        var seen = new HashSet<string>();
        foreach (var a in after.Stops)
        {
            seen.Add(a.Id);
            if (!old.TryGetValue(a.Id, out var b))
            {
                rows.Add(new(a.Id, "stop", BenchOutcome.None, a.Outcome, Verdict.New));
                continue;
            }
            if (b.Outcome != BenchOutcome.Ok)
            {
                // Already broken in the baseline: fixed is Better, the same break is Known, another break is Failed.
                var v = a.Outcome == BenchOutcome.Ok ? Verdict.Better
                    : a.Outcome == b.Outcome ? Verdict.Known : Verdict.Failed;
                rows.Add(new(a.Id, "outcome", $"was {b.Outcome}", a.Outcome, v));
                continue;
            }
            if (a.Outcome != BenchOutcome.Ok)
            {
                rows.Add(new(a.Id, "outcome", b.Outcome, a.Outcome, Verdict.Failed));
                continue;
            }
            if (a.TerrainHash != b.TerrainHash)
            {
                rows.Add(new(a.Id, "terrain", b.TerrainHash, a.TerrainHash, Verdict.LevelChanged));
                continue;
            }
            rows.Add(Number(a.Id, "tris peak", b.PeakTris, a.PeakTris));
            rows.Add(Number(a.Id, "tris median", b.MedianTris, a.MedianTris));
            rows.Add(Number(a.Id, "draws peak", b.PeakDraws, a.PeakDraws));
            rows.Add(Number(a.Id, "draws median", b.MedianDraws, a.MedianDraws));
            rows.Add(new(a.Id, "build ms", $"{b.BuildMs:0.#}", $"{a.BuildMs:0.#}", Verdict.Same));
        }
        foreach (var b in before.Stops.Where(s => !seen.Contains(s.Id)))
            rows.Add(new(b.Id, "stop", b.Outcome, BenchOutcome.None, Verdict.Missing));
    }

    private static CompareRow Number(string id, string measure, int before, int after)
    {
        Verdict v;
        if (before == 0) v = after == 0 ? Verdict.Same : Verdict.Worse;
        else if (Math.Abs((long)after - before) * 100 <= before * (long)Math.Round(Tolerance * 100)) v = Verdict.Same;
        else v = after > before ? Verdict.Worse : Verdict.Better;
        return new(id, measure, before.ToString(), after.ToString(), v);
    }

    private static void CompareSeeds(BenchRun before, BenchRun after, List<CompareRow> rows)
    {
        var old = before.Seeds.GroupBy(s => s.Seed).ToDictionary(g => g.Key, g => g.First());
        var seen = new HashSet<ulong>();
        foreach (var a in after.Seeds)
        {
            seen.Add(a.Seed);
            var id = $"seed {a.Seed}";
            if (!old.TryGetValue(a.Seed, out var b))
            {
                rows.Add(new(id, "soak", BenchOutcome.None, a.Outcome, Verdict.New));
                continue;
            }
            var known = b.Errors.Select(e => e.Signature).ToHashSet();
            foreach (var e in a.Errors)
                rows.Add(new(id, $"error {e.Signature}", BenchOutcome.None, $"game {e.Game} turn {e.Turn}",
                    known.Contains(e.Signature) ? Verdict.Known : Verdict.Failed));
            // A bad outcome with no known error of its kind behind it is its own failure.
            if (a.Outcome != BenchOutcome.Ok && !a.Errors.Any(e => e.Kind == a.Outcome && known.Contains(e.Signature)))
                rows.Add(new(id, "outcome", b.Outcome, a.Outcome, Verdict.Failed));
            rows.Add(Info(id, "turns", b.Turns, a.Turns));
            rows.Add(Info(id, "games", b.Games, a.Games));
            rows.Add(Info(id, "deaths", b.Deaths, a.Deaths));
            rows.Add(Info(id, "warnings", b.Warnings, a.Warnings));
        }
        foreach (var b in before.Seeds.Where(s => !seen.Contains(s.Seed)))
            rows.Add(new($"seed {b.Seed}", "soak", b.Outcome, BenchOutcome.None, Verdict.Missing));
    }

    private static CompareRow Info(string id, string measure, int before, int after) =>
        new(id, measure, before.ToString(), after.ToString(), Verdict.Same);
}
