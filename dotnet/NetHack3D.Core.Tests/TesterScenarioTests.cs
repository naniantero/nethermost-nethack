using NetHack3D.Core.Testers;
using Xunit;

namespace NetHack3D.Core.Tests;

public class TesterScenarioTests
{
    private static string One(string id = "x", string persona = "newcomer-pad", string branch = "Dungeons of Doom",
        int depth = 1, int maxTurns = 100, string seed = "\"seed\":1,") =>
        $$$"""{"id":"{{{id}}}",{{{seed}}}"branch":"{{{branch}}}","depth":{{{depth}}},"character":"role:Valkyrie","kit":[],"persona":"{{{persona}}}","goal":{"maxTurns":{{{maxTurns}}}}}""";

    [Fact]
    public void Parse_ReadsStarterFile()
    {
        var all = TesterScenarios.Parse(File.ReadAllText(Path.Combine(Fixtures.RepoRoot(), "testers", "scenarios.json")));
        Assert.True(all.Count >= 6);
        Assert.Equal(all.Count, all.Select(s => s.Id).Distinct().Count());
        Assert.Contains(all, s => s.Id == "smoke");
    }

    [Fact]
    public void Parse_ReadsAllFields()
    {
        var s = TesterScenarios.Parse("""
            [{"id":"m","seed":4201,"branch":"Gnomish Mines","depth":3,"level":null,"character":"role:Valkyrie",
              "kit":["blessed +2 long sword"],"persona":"phone-touch","goal":{"descend":3,"maxTurns":1500},"maxMinutes":20}]
            """).Single();
        Assert.Equal(new TesterScenario("m", 4201, "Gnomish Mines", 3, null, "role:Valkyrie", s.Kit, "phone-touch",
            new TesterGoal(3, 1500), 20), s);
        Assert.Equal(new[] { "blessed +2 long sword" }, s.Kit);
    }

    [Fact]
    public void Parse_MaxMinutesDefaultsTo40() =>
        Assert.Equal(TesterScenarios.DefaultMaxMinutes, TesterScenarios.Parse("[" + One() + "]").Single().MaxMinutes);

    [Theory]
    [InlineData("")]
    [InlineData("\"seed\":0,")]
    public void Parse_RejectsNoSeed(string seed)
    {
        var e = Assert.Throws<FormatException>(() => TesterScenarios.Parse("[" + One(seed: seed) + "]"));
        Assert.Contains("seed", e.Message);
    }

    [Fact]
    public void Parse_RejectsUnknownPersona()
    {
        var e = Assert.Throws<FormatException>(() => TesterScenarios.Parse("[" + One(persona: "wizard") + "]"));
        Assert.Contains("x", e.Message);
        Assert.Contains("wizard", e.Message);
    }

    [Fact]
    public void Parse_RejectsDuplicateId()
    {
        var e = Assert.Throws<FormatException>(() => TesterScenarios.Parse("[" + One("dup") + "," + One("dup") + "]"));
        Assert.Contains("dup", e.Message);
    }

    [Fact]
    public void Parse_RejectsUnknownBranch()
    {
        var e = Assert.Throws<FormatException>(() => TesterScenarios.Parse("[" + One(branch: "mines") + "]"));
        Assert.Contains("mines", e.Message);
    }

    [Fact]
    public void Parse_RejectsNoTurns() =>
        Assert.Contains("x", Assert.Throws<FormatException>(() => TesterScenarios.Parse("[" + One(maxTurns: 0) + "]")).Message);

    [Fact]
    public void Parse_RejectsDepthZero() =>
        Assert.Contains("x", Assert.Throws<FormatException>(() => TesterScenarios.Parse("[" + One(depth: 0) + "]")).Message);

    [Fact]
    public void Ended_DescendMet() => Assert.Equal(ScenarioOutcome.Goal, ScenarioGoal.Ended(new(3, 1500), 2, 100, 5, 400));

    [Fact]
    public void Ended_TurnsMet() => Assert.Equal(ScenarioOutcome.Goal, ScenarioGoal.Ended(new(null, 500), 4, 100, 4, 600));

    [Fact]
    public void Ended_NotYet() => Assert.Null(ScenarioGoal.Ended(new(3, 1500), 2, 100, 4, 900));
}
