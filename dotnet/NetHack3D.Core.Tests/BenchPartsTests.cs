using NetHack3D.Core.Bench;
using Xunit;

namespace NetHack3D.Core.Tests;

public class BenchPartsTests
{
    private static RunInfo Info(string mode = "perf") => new("", "4.7", "mobile", 1280, 800, mode);

    private static PerfStop Stop(string id) => new(id, 1, "Dungeons of Doom", 1, BenchOutcome.Ok, "h", 10, 10, 1, 1, 5, "");

    private static SoakSeed Seed(ulong seed) => new(seed, BenchOutcome.Ok, 100, 1, 0, 0, []);

    [Fact]
    public void A_merge_holds_every_parts_stops_and_seeds_in_order()
    {
        var run = BenchParts.Merge([new(Info(), [Stop("a")], []), new(Info(), [Stop("b")], [Seed(2)])], "abc1234");
        Assert.Equal(new[] { "a", "b" }, run.Stops.Select(s => s.Id));
        Assert.Equal(new ulong[] { 2 }, run.Seeds.Select(s => s.Seed));
    }

    [Fact]
    public void A_merge_refuses_a_stop_or_seed_twice()
    {
        Assert.Throws<InvalidDataException>(() => BenchParts.Merge([new(Info(), [Stop("a")], []), new(Info(), [Stop("a")], [])], ""));
        Assert.Throws<InvalidDataException>(() => BenchParts.Merge([new(Info(), [], [Seed(1)]), new(Info(), [], [Seed(1)])], ""));
    }

    [Fact]
    public void A_merge_takes_the_first_measured_parts_info_with_the_commit()
    {
        var failed = BenchParts.Failed("perf", "a", BenchOutcome.Crash, "boom");
        var run = BenchParts.Merge([failed, new(Info(), [Stop("b")], [])], "abc1234");
        Assert.Equal(Info() with { Commit = "abc1234" }, run.Info);
    }

    [Fact]
    public void A_merge_of_failed_parts_only_keeps_their_mode()
    {
        var run = BenchParts.Merge([BenchParts.Failed("soak", "3", BenchOutcome.Hang, "")], "abc1234");
        Assert.Equal(("soak", "abc1234"), (run.Info.Mode, run.Info.Commit));
    }

    [Fact]
    public void A_failed_perf_part_is_its_stop_with_the_outcome_and_log_tail()
    {
        var stop = Assert.Single(BenchParts.Failed("perf", "d05-s1", BenchOutcome.Hang, "last line").Stops);
        Assert.Equal(("d05-s1", BenchOutcome.Hang, "last line"), (stop.Id, stop.Outcome, stop.LogTail));
    }

    [Fact]
    public void A_failed_soak_part_is_its_seed_with_one_error_of_its_kind()
    {
        var seed = Assert.Single(BenchParts.Failed("soak", "4", BenchOutcome.Crash, "a\nb").Seeds);
        Assert.Equal((4ul, BenchOutcome.Crash), (seed.Seed, seed.Outcome));
        var e = Assert.Single(seed.Errors);
        Assert.Equal(BenchOutcome.Crash, e.Kind);
        Assert.StartsWith("crash:", e.Signature);
        Assert.Equal(new[] { "a", "b" }, e.LastMessages);
    }

    [Fact]
    public void A_failed_soak_part_with_a_seed_that_isnt_a_number_is_refused() =>
        Assert.Throws<ArgumentException>(() => BenchParts.Failed("soak", "x", BenchOutcome.Crash, ""));

    [Fact]
    public void A_failed_part_of_an_unknown_mode_is_refused() =>
        Assert.Throws<ArgumentException>(() => BenchParts.Failed("walk", "a", BenchOutcome.Crash, ""));

    [Fact]
    public void Two_hangs_of_one_seed_sign_alike_whatever_their_logs() =>
        Assert.Equal(BenchParts.Failed("soak", "1", BenchOutcome.Hang, "x 1").Seeds[0].Errors[0].Signature,
            BenchParts.Failed("soak", "1", BenchOutcome.Hang, "y 2").Seeds[0].Errors[0].Signature);
}
