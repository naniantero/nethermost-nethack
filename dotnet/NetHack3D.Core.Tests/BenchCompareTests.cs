using System.Text.Json;
using NetHack3D.Core.Bench;
using Xunit;

namespace NetHack3D.Core.Tests;

public class BenchCompareTests
{
    private static RunInfo Info(string renderer = "mobile", int w = 1280, int h = 720) =>
        new("abc", "4.4", renderer, w, h, "perf");

    private static PerfStop Stop(string id = "s1", string outcome = BenchOutcome.Ok, string hash = "h", int tris = 1000,
        int draws = 100, double build = 10) =>
        new(id, 1, "main", 1, outcome, hash, tris, tris, draws, draws, build, "");

    private static SoakError Err(string kind = "error", string sig = "error:x", ulong seed = 1) =>
        new(kind, sig, seed, 1, 5, ["a"], ["m"]);

    private static SoakSeed Seed(ulong seed = 1, string outcome = BenchOutcome.Ok, int deaths = 0, params SoakError[] errors) =>
        new(seed, outcome, 100, 2, deaths, 0, errors);

    private static BenchRun Run(RunInfo? info = null, PerfStop[]? stops = null, SoakSeed[]? seeds = null) =>
        new(info ?? Info(), stops ?? [], seeds ?? []);

    private static Verdict Of(CompareResult r, string measure) => r.Rows.Single(x => x.Measure == measure).Verdict;

    [Theory]
    [InlineData(1019, Verdict.Same)]
    [InlineData(1021, Verdict.Worse)]
    [InlineData(980, Verdict.Same)]
    [InlineData(981, Verdict.Same)]
    [InlineData(1020, Verdict.Same)]
    [InlineData(979, Verdict.Better)]
    public void Tolerance_Tris(int after, Verdict expected)
    {
        var r = BenchCompare.Compare(Run(stops: [Stop(tris: 1000)]), Run(stops: [Stop(tris: after)]));
        Assert.Equal(expected, Of(r, "tris peak"));
        Assert.Equal(expected, Of(r, "tris median"));
    }

    [Theory]
    [InlineData(102, Verdict.Same)]
    [InlineData(103, Verdict.Worse)]
    [InlineData(97, Verdict.Better)]
    public void Tolerance_Draws(int after, Verdict expected)
    {
        var r = BenchCompare.Compare(Run(stops: [Stop(draws: 100)]), Run(stops: [Stop(draws: after)]));
        Assert.Equal(expected, Of(r, "draws peak"));
        Assert.Equal(expected, Of(r, "draws median"));
    }

    [Fact]
    public void ZeroBefore()
    {
        var same = BenchCompare.Compare(Run(stops: [Stop(tris: 0)]), Run(stops: [Stop(tris: 0)]));
        Assert.Equal(Verdict.Same, Of(same, "tris peak"));
        var worse = BenchCompare.Compare(Run(stops: [Stop(tris: 0)]), Run(stops: [Stop(tris: 5)]));
        Assert.Equal(Verdict.Worse, Of(worse, "tris peak"));
    }

    [Fact]
    public void LevelChanged()
    {
        var r = BenchCompare.Compare(Run(stops: [Stop(hash: "a")]), Run(stops: [Stop(hash: "b", tris: 9999)]));
        var row = Assert.Single(r.Rows);
        Assert.Equal(Verdict.LevelChanged, row.Verdict);
        Assert.False(r.AnyFailure);
    }

    [Fact]
    public void NewStop()
    {
        var r = BenchCompare.Compare(Run(), Run(stops: [Stop()]));
        Assert.Equal(Verdict.New, Assert.Single(r.Rows).Verdict);
        Assert.False(r.AnyFailure);
    }

    [Fact]
    public void MissingStop()
    {
        var r = BenchCompare.Compare(Run(stops: [Stop()]), Run());
        Assert.Equal(Verdict.Missing, Assert.Single(r.Rows).Verdict);
        Assert.False(r.AnyFailure);
    }

    [Theory]
    [InlineData("webgl", 1280, 720, "Renderer")]
    [InlineData("mobile", 800, 720, "Width")]
    [InlineData("mobile", 1280, 600, "Height")]
    public void Incomparable(string renderer, int w, int h, string field)
    {
        var r = BenchCompare.Compare(Run(), Run(Info(renderer, w, h)));
        Assert.False(r.Comparable);
        Assert.Contains(field, r.Why);
        Assert.Empty(r.Rows);
    }

    [Fact]
    public void Incomparable_Mode()
    {
        var r = BenchCompare.Compare(Run(), Run(Info() with { Mode = "soak" }));
        Assert.False(r.Comparable);
        Assert.Contains("Mode", r.Why);
    }

    [Fact]
    public void StopOutcome()
    {
        var r = BenchCompare.Compare(Run(stops: [Stop()]), Run(stops: [Stop(outcome: "hang")]));
        Assert.Equal(Verdict.Failed, Assert.Single(r.Rows).Verdict);
        Assert.True(r.AnyFailure);
    }

    [Fact]
    public void WorseIsAFailure()
    {
        var r = BenchCompare.Compare(Run(stops: [Stop(tris: 1000)]), Run(stops: [Stop(tris: 2000)]));
        Assert.True(r.AnyFailure);
    }

    [Fact]
    public void SoakKnownError()
    {
        var r = BenchCompare.Compare(Run(seeds: [Seed(errors: Err())]), Run(seeds: [Seed(errors: Err())]));
        Assert.Equal(Verdict.Known, r.Rows.Single(x => x.Measure.StartsWith("error")).Verdict);
        Assert.False(r.AnyFailure);
    }

    [Fact]
    public void SoakNewError()
    {
        var r = BenchCompare.Compare(Run(seeds: [Seed()]), Run(seeds: [Seed(errors: Err())]));
        Assert.Equal(Verdict.Failed, r.Rows.Single(x => x.Measure.StartsWith("error")).Verdict);
        Assert.True(r.AnyFailure);
    }

    [Fact]
    public void SoakBadOutcomeWithoutKnownError()
    {
        var r = BenchCompare.Compare(Run(seeds: [Seed()]), Run(seeds: [Seed(outcome: "hang")]));
        Assert.Equal(Verdict.Failed, Of(r, "outcome"));
        Assert.True(r.AnyFailure);
    }

    [Fact]
    public void SoakBadOutcomeCoveredByKnownError()
    {
        var e = Err(kind: "hang", sig: "hang:x");
        var r = BenchCompare.Compare(Run(seeds: [Seed(errors: e)]), Run(seeds: [Seed(outcome: "hang", errors: e)]));
        Assert.False(r.AnyFailure);
    }

    [Fact]
    public void SoakNewAndMissingSeeds()
    {
        var r = BenchCompare.Compare(Run(seeds: [Seed(1)]), Run(seeds: [Seed(2)]));
        Assert.Contains(r.Rows, x => x.Id == "seed 2" && x.Verdict == Verdict.New);
        Assert.Contains(r.Rows, x => x.Id == "seed 1" && x.Verdict == Verdict.Missing);
        Assert.False(r.AnyFailure);
    }

    [Fact]
    public void BuildMsNotJudged()
    {
        var r = BenchCompare.Compare(Run(stops: [Stop(build: 10)]), Run(stops: [Stop(build: 50)]));
        Assert.Equal(Verdict.Same, Of(r, "build ms"));
        Assert.False(r.AnyFailure);
    }

    [Fact]
    public void DeathsNotJudged()
    {
        var r = BenchCompare.Compare(Run(seeds: [Seed(deaths: 2)]), Run(seeds: [Seed(deaths: 5)]));
        Assert.Equal(Verdict.Same, Of(r, "deaths"));
        Assert.False(r.AnyFailure);
    }

    [Fact]
    public void ErrorSignature_StripsNumbers() =>
        Assert.Equal("error:Program in disorder at #,#",
            BenchCompare.ErrorSignature("error", "Program in disorder at 12,3\nstack"));

    [Fact]
    public void ErrorSignature_TrimmedTo160() =>
        Assert.Equal(160, BenchCompare.ErrorSignature("error", new string('x', 500)).Length);

    [Fact]
    public void A_save_leaves_only_its_file_and_replaces_an_old_one()
    {
        var dir = Directory.CreateDirectory(Path.Combine(Path.GetTempPath(), $"bench-{Guid.NewGuid():N}")).FullName;
        try
        {
            var path = Path.Combine(dir, "run.json");
            Run(stops: [Stop("old")]).Save(path);
            Run(stops: [Stop("new")]).Save(path);
            Assert.Equal(new[] { path }, Directory.GetFiles(dir));
            Assert.Equal("new", BenchRun.Load(path).Stops.Single().Id);
        }
        finally { Directory.Delete(dir, recursive: true); }
    }

    [Fact]
    public void RoundTrip()
    {
        var run = Run(stops: [Stop()], seeds: [Seed(errors: Err())]);
        var path = Path.Combine(Path.GetTempPath(), $"bench-{Guid.NewGuid():N}.json");
        try
        {
            run.Save(path);
            var back = BenchRun.Load(path);
            var opts = new JsonSerializerOptions();
            Assert.Equal(JsonSerializer.Serialize(run, opts), JsonSerializer.Serialize(back, opts));
            Assert.Contains("\"peakTris\"", File.ReadAllText(path));
        }
        finally { File.Delete(path); }
    }

    [Fact]
    public void BeforeBroken_AfterOk_IsBetter()
    {
        var r = BenchCompare.Compare(Run(stops: [Stop(outcome: "hang", hash: "a")]), Run(stops: [Stop(hash: "b")]));
        var row = Assert.Single(r.Rows);
        Assert.Equal(Verdict.Better, row.Verdict);
        Assert.Contains("hang", row.Before);
        Assert.False(r.AnyFailure);
    }

    [Fact]
    public void BeforeBroken_SameBreak_IsKnown()
    {
        var r = BenchCompare.Compare(Run(stops: [Stop(outcome: "hang")]), Run(stops: [Stop(outcome: "hang")]));
        Assert.Equal(Verdict.Known, Assert.Single(r.Rows).Verdict);
        Assert.False(r.AnyFailure);
    }

    [Fact]
    public void BeforeBroken_OtherBreak_IsFailed()
    {
        var r = BenchCompare.Compare(Run(stops: [Stop(outcome: "hang")]), Run(stops: [Stop(outcome: "crash")]));
        Assert.Equal(Verdict.Failed, Assert.Single(r.Rows).Verdict);
        Assert.True(r.AnyFailure);
    }

    [Fact]
    public void ErrorSignature_MultiDigitAndEmpty()
    {
        Assert.Equal("error:at #,# of #", BenchCompare.ErrorSignature("error", "at 123,4 of 56"));
        Assert.Equal("error:", BenchCompare.ErrorSignature("error", ""));
        Assert.Equal("error:", BenchCompare.ErrorSignature("error", null!));
    }

    private static string Written(string json)
    {
        var path = Path.Combine(Path.GetTempPath(), $"bench-{Guid.NewGuid():N}.json");
        File.WriteAllText(path, json);
        return path;
    }

    private const string Info1 = "\"info\":{\"commit\":\"a\",\"godot\":\"g\",\"renderer\":\"r\",\"width\":1,\"height\":1,\"mode\":\"perf\"}";

    [Theory]
    [InlineData("{\"stops\":[],\"seeds\":[]}", "info")]
    [InlineData("{" + Info1 + ",\"seeds\":[]}", "stops")]
    [InlineData("{" + Info1 + ",\"stops\":[]}", "seeds")]
    [InlineData("{" + Info1 + ",\"stops\":[],\"seeds\":[{\"seed\":1,\"outcome\":\"ok\"}]}", "errors")]
    [InlineData("{" + Info1 + ",\"stops\":[],\"seeds\":[{\"seed\":1,\"outcome\":\"ok\",\"errors\":[{\"kind\":\"error\",\"lastMessages\":[]}]}]}", "lastCommands")]
    public void Load_RejectsMissingFields(string json, string field)
    {
        var path = Written(json);
        try { Assert.Contains(field, Assert.Throws<InvalidDataException>(() => BenchRun.Load(path)).Message); }
        finally { File.Delete(path); }
    }

    [Fact]
    public void Load_RejectsDuplicates()
    {
        var path = Path.Combine(Path.GetTempPath(), $"bench-{Guid.NewGuid():N}.json");
        try
        {
            Run(stops: [Stop("dup"), Stop("dup")]).Save(path);
            Assert.Contains("dup", Assert.Throws<InvalidDataException>(() => BenchRun.Load(path)).Message);
            Run(seeds: [Seed(7), Seed(7)]).Save(path);
            Assert.Contains("7", Assert.Throws<InvalidDataException>(() => BenchRun.Load(path)).Message);
        }
        finally { File.Delete(path); }
    }

    [Fact]
    public void Compare_SurvivesDuplicateIds()
    {
        var r = BenchCompare.Compare(Run(stops: [Stop("a"), Stop("a")]), Run(stops: [Stop("a")]));
        Assert.True(r.Comparable);
    }
}
