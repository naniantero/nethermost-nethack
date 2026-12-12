using System.Text.Json;
using System.Text.Json.Nodes;

namespace NetHack3D.Testers;

/// <summary>One scenario's slot in a run: its port, and the persona's device.</summary>
public sealed record RunScenario(string Id, int Port, string Device, string Persona);

/// <summary><c>run.json</c>: what <c>scripts/agent-testers.sh prepare</c> wrote.</summary>
public sealed record RunInfo(string RunId, string StartedAt, string Commit, bool Dirty, string Godot, string Game,
    string ScenariosPath, IReadOnlyList<RunScenario> Scenarios);

/// <summary>A run's folder (<c>.local/agent-testers/&lt;runId&gt;</c>): run.json, and one folder per scenario.</summary>
public sealed class RunFolder
{
    private static readonly JsonSerializerOptions Json = new() { PropertyNamingPolicy = JsonNamingPolicy.CamelCase };

    public string Path { get; }
    public RunInfo Info { get; }

    public RunFolder(string path)
    {
        Path = System.IO.Path.GetFullPath(path);
        Info = JsonSerializer.Deserialize<RunInfo>(File.ReadAllText(System.IO.Path.Combine(Path, "run.json")), Json)
            ?? throw new InvalidDataException("run.json is empty");
    }

    /// <summary>$AGENT_TESTERS_RUN, or else <c>&lt;repo&gt;/.local/agent-testers/current</c> resolved.</summary>
    public static RunFolder Locate(string repoRoot)
    {
        var env = Environment.GetEnvironmentVariable("AGENT_TESTERS_RUN");
        if (!string.IsNullOrEmpty(env)) return new RunFolder(env);
        var current = new DirectoryInfo(System.IO.Path.Combine(repoRoot, ".local", "agent-testers", "current"));
        var target = current.ResolveLinkTarget(true)?.FullName ?? current.FullName;
        return new RunFolder(target);
    }

    /// <summary>The repo that holds the scenarios file (its personas sit beside it).</summary>
    public string PersonasDir => System.IO.Path.Combine(System.IO.Path.GetDirectoryName(Info.ScenariosPath)!, "personas");

    public string ScenarioDir(string id) => System.IO.Path.Combine(Path, id);

    public RunScenario Scenario(string id) =>
        Info.Scenarios.FirstOrDefault(s => s.Id == id)
        ?? throw new KeyNotFoundException($"No tester '{id}' in this run. Testers: {string.Join(", ", Info.Scenarios.Select(s => s.Id))}");

    /// <summary>The scenario's <c>end.json</c>, or null while it still runs.</summary>
    public JsonObject? Ended(string id)
    {
        var path = System.IO.Path.Combine(ScenarioDir(id), "end.json");
        return File.Exists(path) ? JsonNode.Parse(File.ReadAllText(path))?.AsObject() : null;
    }
}
