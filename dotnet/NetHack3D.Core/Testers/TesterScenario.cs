using System.Text.Json;

namespace NetHack3D.Core.Testers;

/// <summary>When a scenario is won: <see cref="Descend"/> Levels below the start (if set), or <see cref="MaxTurns"/> turns survived.</summary>
public sealed record TesterGoal(int? Descend, int MaxTurns);

/// <summary>One agent tester's game: where it starts (seed, branch, depth, named Level), who plays (character, persona), what it carries (kit wish texts) and its goal.</summary>
public sealed record TesterScenario(
    string Id, ulong Seed, string Branch, int Depth, string? Level, string Character,
    IReadOnlyList<string> Kit, string Persona, TesterGoal Goal, int MaxMinutes = 40);

/// <summary>Reads <c>testers/scenarios.json</c>.</summary>
public static class TesterScenarios
{
    public static readonly string[] Personas = { "newcomer-pad", "veteran-keys", "phone-touch" };

    /// <summary>The branches the wizard-mode Level teleport reaches (the names <c>^V</c>'s menu uses).</summary>
    public static readonly string[] Branches = { "Dungeons of Doom", "Gnomish Mines", "Sokoban", "Gehennom" };

    private static readonly JsonSerializerOptions Json = new() { PropertyNamingPolicy = JsonNamingPolicy.CamelCase };

    private sealed record Raw(string? Id, ulong Seed, string? Branch, int Depth, string? Level, string? Character,
        List<string>? Kit, string? Persona, TesterGoal? Goal, int? MaxMinutes);

    /// <summary>The scenarios in file order. Throws <see cref="FormatException"/> naming the scenario on a duplicate id, an unknown persona or branch, no turns, or a depth below 1.</summary>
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
            if (!Personas.Contains(r.Persona)) Fail($"unknown persona '{r.Persona}' (known: {string.Join(", ", Personas)})");
            if (!Branches.Contains(r.Branch)) Fail($"unknown branch '{r.Branch}' (known: {string.Join(", ", Branches)})");
            if (r.Depth < 1) Fail($"depth {r.Depth} is below 1");
            if (r.Goal == null || r.Goal.MaxTurns < 1) Fail("goal.maxTurns must be at least 1");
            all.Add(new TesterScenario(id, r.Seed, r.Branch!, r.Depth, r.Level, r.Character ?? "", r.Kit ?? new(),
                r.Persona!, r.Goal!, r.MaxMinutes ?? 40));
        }
        return all;
    }
}

/// <summary>Whether a scenario's goal has been met.</summary>
public static class ScenarioGoal
{
    /// <summary>"goal" once the Hero is <see cref="TesterGoal.Descend"/> Levels below the start or has survived <see cref="TesterGoal.MaxTurns"/> turns; otherwise null.</summary>
    public static string? Ended(TesterGoal g, int startDepth, int startTurn, int depth, int turn)
    {
        if (g.Descend is int n && depth - startDepth >= n) return "goal";
        return turn - startTurn >= g.MaxTurns ? "goal" : null;
    }
}
