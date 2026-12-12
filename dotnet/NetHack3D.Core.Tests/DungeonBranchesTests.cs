using System.Text.Json;
using NetHack3D.Core.Bench;
using Xunit;

namespace NetHack3D.Core.Tests;

public class DungeonBranchesTests
{
    [Fact]
    public void EveryPerfStopBranchHasANumber()
    {
        using var doc = JsonDocument.Parse(File.ReadAllText(Path.Combine(Fixtures.RepoRoot(), "game", "Bench", "perf-stops.json")));
        var branches = doc.RootElement.EnumerateArray().Select(s => s.GetProperty("branch").GetString()!).Distinct().ToList();
        Assert.NotEmpty(branches);
        Assert.All(branches, b => Assert.True(DungeonBranches.Numbers.ContainsKey(b), $"no Dnum for '{b}'"));
    }

    [Fact]
    public void NumbersFollowDungeonLua()
    {
        Assert.Equal(0, DungeonBranches.Numbers["Dungeons of Doom"]);
        Assert.Equal(2, DungeonBranches.Numbers["Gnomish Mines"]);
        Assert.Equal(4, DungeonBranches.Numbers["Sokoban"]);
    }
}
