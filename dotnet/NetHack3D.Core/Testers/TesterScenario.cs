using System.Text.Json;

namespace NetHack3D.Core.Testers;

/// <summary>When a scenario is won: <see cref="Descend"/> Levels below the start (if set), or <see cref="MaxTurns"/> turns survived.</summary>
public sealed record TesterGoal(int? Descend, int MaxTurns);

/// <summary>One agent tester's game: where it starts (seed, branch, depth, named Level), who plays (character, persona), what it carries (kit wish texts) and its goal.</summary>
public sealed record TesterScenario(
    string Id, ulong Seed, string Branch, int Depth, string? Level, string Character,
    IReadOnlyList<string> Kit, string Persona, TesterGoal Goal, int MaxMinutes = TesterScenarios.DefaultMaxMinutes);

/// <summary>How a scenario ended, as end.json's <c>outcome</c> says it.</summary>
public static class ScenarioOutcome
{
    /// <summary>The scenario's goal was met.</summary>
    public const string Goal = "goal";

    /// <summary>The Hero died.</summary>
    public const string Died = "died";

    /// <summary>The scenario's time limit ran out.</summary>
    public const string Stopped = "stopped";

    /// <summary>The game failed: no setup, a crash, a game that went away.</summary>
    public const string Error = "error";
}

/// <summary>Reads <c>testers/scenarios.json</c>.</summary>
public static class TesterScenarios
{
    /// <summary>A scenario's time limit when it names none (minutes of the tester's play).</summary>
    public const int DefaultMaxMinutes = 40;

    public static readonly string[] Personas = { "newcomer-pad", "veteran-keys", "phone-touch" };

    /// <summary>The branches the wizard-mode Level teleport reaches (the names <c>^V</c>'s menu uses).</summary>
    public static IEnumerable<string> Branches => Bench.DungeonBranches.Numbers.Keys;

    private static readonly JsonSerializerOptions Json = new() { PropertyNamingPolicy = JsonNamingPolicy.CamelCase };

    private sealed record Raw(string? Id, ulong? Seed, string? Branch, int Depth, string? Level, string? Character,
        List<string>? Kit, string? Persona, TesterGoal? Goal, int? MaxMinutes);

    /// <summary>The scenarios in file order. Throws <see cref="FormatException"/> naming the scenario on a duplicate id, no seed (0 is a random game), an unknown persona or branch, no turns, or a depth below 1.</summary>
    public static IReadOnlyList<TesterScenario> Parse(string json)
    {
        List<Raw> raws;
        try { raws = JsonSerializer.Deserialize<List<Raw>>(json, Json) ?? new(); }
        catch (JsonException e) { throw new FormatException("scenarios: " + e.Message, e); }

        var ids = new HashSet<string>();
        var all = new List<TesterScenario>();
        foreach (var r in raws)
        {
            var id = r.Id ?? throw new FormatException("scenarios: an entry has no id");
            void Fail(string why) => throw new FormatException($"scenario '{id}': {why}");
            if (!ids.Add(id)) Fail("duplicate id");
            if (r.Seed is null or 0) Fail("no seed (a scenario must replay the same game)");
            if (!Personas.Contains(r.Persona)) Fail($"unknown persona '{r.Persona}' (known: {string.Join(", ", Personas)})");
            if (!Branches.Contains(r.Branch)) Fail($"unknown branch '{r.Branch}' (known: {string.Join(", ", Branches)})");
            if (r.Depth < 1) Fail($"depth {r.Depth} is below 1");
            if (r.Goal == null || r.Goal.MaxTurns < 1) Fail("goal.maxTurns must be at least 1");
            all.Add(new TesterScenario(id, r.Seed!.Value, r.Branch!, r.Depth, r.Level, r.Character ?? "", r.Kit ?? new(),
                r.Persona!, r.Goal!, r.MaxMinutes ?? DefaultMaxMinutes));
        }
        return all;
    }
}

/// <summary>Whether a scenario's goal has been met.</summary>
public static class ScenarioGoal
{
    /// <summary><see cref="ScenarioOutcome.Goal"/> once the Hero is <see cref="TesterGoal.Descend"/> Levels below the start or has survived <see cref="TesterGoal.MaxTurns"/> turns; otherwise null.</summary>
    public static string? Ended(TesterGoal g, int startDepth, int startTurn, int depth, int turn)
    {
        if (g.Descend is int n && depth - startDepth >= n) return ScenarioOutcome.Goal;
        return turn - startTurn >= g.MaxTurns ? ScenarioOutcome.Goal : null;
    }
}
