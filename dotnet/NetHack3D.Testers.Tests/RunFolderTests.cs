using System.Diagnostics;
using System.Text.Json.Nodes;
using Xunit;

namespace NetHack3D.Testers.Tests;

public class RunFolderTests
{
    private sealed class FakePort(Func<JsonObject, JsonObject> answer) : IPortClient
    {
        public List<JsonObject> Sent { get; } = new();

        public Task<JsonObject> Send(JsonObject request, TimeSpan timeout)
        {
            Sent.Add(request);
            return Task.FromResult(answer(request));
        }
    }

    private static RunFolder MakeRun(string id = "dlvl1-pad")
    {
        var dir = Directory.CreateTempSubdirectory("run").FullName;
        File.WriteAllText(Path.Combine(dir, "run.json"), $$"""
            {"runId":"r1","startedAt":"2026-12-12T10:00:00Z","commit":"abc","dirty":false,"godot":"/bin/false",
             "game":"{{dir}}/game","scenariosPath":"{{dir}}/scenarios.json",
             "scenarios":[{"id":"{{id}}","port":47300,"device":"deck","persona":"newcomer-pad"}]}
            """);
        Directory.CreateDirectory(Path.Combine(dir, id));
        return new RunFolder(dir);
    }

    [Fact]
    public void RunFolder_ReadsRunJson()
    {
        var run = MakeRun();
        Assert.Equal("r1", run.Info.RunId);
        Assert.Equal(new RunScenario("dlvl1-pad", 47300, "deck", "newcomer-pad"), run.Scenario("dlvl1-pad"));
    }

    [Fact]
    public async Task RunFolder_EndedNeverRelaunches()
    {
        var run = MakeRun();
        File.WriteAllText(Path.Combine(run.ScenarioDir("dlvl1-pad"), "end.json"), """{"outcome":"died","depth":3,"turn":120}""");
        var launcher = new GameLauncher(run, _ => throw new Xunit.Sdk.XunitException("must not start a game"),
            _ => throw new Xunit.Sdk.XunitException("must not connect"));
        var launch = await launcher.Ensure("dlvl1-pad");
        Assert.Null(launch.Port);
        Assert.Equal("died", launch.Ended!["outcome"]!.GetValue<string>());
    }

    [Fact]
    public async Task RunFolder_GoneWithoutEndIsError()
    {
        var run = MakeRun();
        File.WriteAllText(Path.Combine(run.ScenarioDir("dlvl1-pad"), "game.pid"), "999999");
        var launcher = new GameLauncher(run, _ => throw new Xunit.Sdk.XunitException("must not start a game"),
            _ => throw new Xunit.Sdk.XunitException("must not connect"));
        var launch = await launcher.Ensure("dlvl1-pad");
        Assert.Equal("error", launch.Ended!["outcome"]!.GetValue<string>());
    }

    [Fact]
    public void Launcher_ArgumentsFollowTheDevice()
    {
        var run = MakeRun();
        var psi = GameLauncher.StartInfo(run, new RunScenario("p", 47301, "phone", "phone-touch"));
        var all = psi.ArgumentList.ToList();
        Assert.Equal("/bin/sh", psi.FileName); // a shell that execs Godot with its output in the scenario's godot.log, not the MCP stdout
        var args = all.SkipWhile(a => a != "/bin/false").Skip(1).ToList();
        Assert.Equal(new[] { "--rendering-method", "mobile", "--path", run.Info.Game, "-s", "res://Testers/AgentRunner.cs", "--",
            "agent", "--scenarios", run.Info.ScenariosPath, "--scenario", "p", "--device", "phone", "--port", "47301",
            "--dir", run.ScenarioDir("p") }, args);
        var deck = GameLauncher.StartInfo(run, new RunScenario("d", 47300, "deck", "newcomer-pad")).ArgumentList
            .SkipWhile(a => a != "/bin/false").Skip(1).ToList();
        Assert.Equal("--path", deck[0]);
    }

    [Fact]
    public async Task Note_StampsTurnAndScreen()
    {
        var run = MakeRun();
        var port = new FakePort(_ => JsonNode.Parse("""{"ok":true,"alive":true,"depth":3,"turn":42,"ended":null}""")!.AsObject());
        await Diary.Note(run, "dlvl1-pad", port, "clunky", "Too many presses to eat.", "One press.", null,
            "[vitals] \"HP 9/16\"", DateTimeOffset.Parse("2026-12-12T10:05:00Z"));
        var lines = File.ReadAllLines(Path.Combine(run.ScenarioDir("dlvl1-pad"), "diary.jsonl"));
        var line = JsonNode.Parse(Assert.Single(lines))!.AsObject();
        Assert.Equal(42, line["turn"]!.GetValue<int>());
        Assert.Equal(3, line["depth"]!.GetValue<int>());
        Assert.Equal("clunky", line["kind"]!.GetValue<string>());
        Assert.Equal("One press.", line["expected"]!.GetValue<string>());
        Assert.Equal("[vitals] \"HP 9/16\"", line["screen"]!.GetValue<string>());
        Assert.Equal("state", Assert.Single(port.Sent)["op"]!.GetValue<string>());
    }

    [Fact]
    public void Goal_InPlayerWords()
    {
        var s = new NetHack3D.Core.Testers.TesterScenario("m", 4201, "Gnomish Mines", 3, null, "role:Valkyrie",
            new[] { "blessed +2 long sword" }, "phone-touch", new(3, 1500));
        var text = ScenarioText.For(s);
        Assert.Contains("Gnomish Mines", text);
        Assert.Contains("three levels deeper", text);
        Assert.DoesNotContain("4201", text);
        Assert.DoesNotContain("long sword", text);
    }

    [Fact]
    public void AGoalWithNoDepth_GivesSokobansPuzzle_AndPlaysOnToTheEnd()
    {
        // soko-keys stopped by itself at turn 2-3 in every run: "explore" gave a veteran nothing to do (testers/README.md).
        var s = new NetHack3D.Core.Testers.TesterScenario("s", 4203, "Sokoban", 7, "soko4", "role:Wizard",
            Array.Empty<string>(), "veteran-keys", new(null, 1000));
        var text = ScenarioText.For(s);
        Assert.Contains("boulder", text);
        Assert.Contains("stairs up", text);
        Assert.Contains("until the game says the session has ended", text);
    }

    [Fact]
    public void MinetownsGoal_IsTheTown()
    {
        // minetown-phone dug from Minetown to its goal in 26 turns (run 20261212-231038): the town is the goal now.
        var s = new NetHack3D.Core.Testers.TesterScenario("m", 4204, "Gnomish Mines", 5, "minetn", "role:Valkyrie,race:dwarf",
            new[] { "uncursed pick-axe" }, "phone-touch", new(null, 1500));
        var text = ScenarioText.For(s);
        Assert.Contains("town", text);
        Assert.DoesNotContain("deeper", text);
        Assert.DoesNotContain("pick-axe", text);
    }
}
