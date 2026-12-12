using System.Text.Json;

namespace NetHack3D.Core.Bench;

/// <summary>What a bench run ran on: the commit, engine, renderer and window size that make two runs comparable.</summary>
public record RunInfo(string Commit, string Godot, string Renderer, int Width, int Height, string Mode);

/// <summary>One perf stop. Outcome: ok | unreachable | hang | crash | stuck.</summary>
public record PerfStop(
    string Id, ulong Seed, string Branch, int Depth, string Outcome, string TerrainHash,
    int PeakTris, int MedianTris, int PeakDraws, int MedianDraws, double BuildMs, string LogTail);

/// <summary>One failure found while soaking a seed. Kind: hang | crash | error | stuck.</summary>
public record SoakError(
    string Kind, string Signature, ulong Seed, int Game, int Turn,
    IReadOnlyList<string> LastCommands, IReadOnlyList<string> LastMessages);

/// <summary>The soak of one seed.</summary>
public record SoakSeed(
    ulong Seed, string Outcome, int Turns, int Games, int Deaths, int Warnings, IReadOnlyList<SoakError> Errors);

/// <summary>Words used in outcomes and rows.</summary>
public static class BenchOutcome
{
    /// <summary>The stop or seed ran to its end.</summary>
    public const string Ok = "ok";

    /// <summary>The perf stop's Level could not be reached by level teleport on its seed.</summary>
    public const string Unreachable = "unreachable";

    /// <summary>The Core gave no settled Snapshot in time (the runner's wait, or the supervisor's wall-clock limit).</summary>
    public const string Hang = "hang";

    /// <summary>The part's process died without writing its JSON (the supervisor's word).</summary>
    public const string Crash = "crash";

    /// <summary>The same question came back every time it was answered: the run could not go on.</summary>
    public const string Stuck = "stuck";

    /// <summary>The part has no valid result: the runner failed, or (perf) the window could not draw some sampled frames.</summary>
    public const string Error = "error";

    /// <summary>Shown in a row where there is no value (no such stop before or after).</summary>
    public const string None = "-";
}

/// <summary>Everything one bench run measured; written as JSON, merged and compared by the CLI.</summary>
public record BenchRun(RunInfo Info, IReadOnlyList<PerfStop> Stops, IReadOnlyList<SoakSeed> Seeds)
{
    private static readonly JsonSerializerOptions Json = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        WriteIndented = true,
    };

    /// <summary>Reads a run; throws InvalidDataException naming what is missing or duplicated.</summary>
    public static BenchRun Load(string path)
    {
        var run = JsonSerializer.Deserialize<BenchRun>(File.ReadAllText(path), Json)
            ?? throw new InvalidDataException($"Not a bench run: {path}");
        run.Validate(path);
        return run;
    }

    private void Validate(string path)
    {
        if (Info == null) throw Bad(path, "info");
        if (Stops == null) throw Bad(path, "stops");
        if (Seeds == null) throw Bad(path, "seeds");
        var ids = new HashSet<string>();
        for (var i = 0; i < Stops.Count; i++)
        {
            if (Stops[i] == null) throw Bad(path, $"stops[{i}]");
            if (!ids.Add(Stops[i].Id)) throw new InvalidDataException($"{path}: duplicate stop id {Stops[i].Id}");
        }
        var seeds = new HashSet<ulong>();
        for (var i = 0; i < Seeds.Count; i++)
        {
            var s = Seeds[i] ?? throw Bad(path, $"seeds[{i}]");
            if (!seeds.Add(s.Seed)) throw new InvalidDataException($"{path}: duplicate seed {s.Seed}");
            if (s.Errors == null) throw Bad(path, $"seeds[{i}].errors");
            for (var j = 0; j < s.Errors.Count; j++)
            {
                var e = s.Errors[j] ?? throw Bad(path, $"seeds[{i}].errors[{j}]");
                if (e.LastCommands == null) throw Bad(path, $"seeds[{i}].errors[{j}].lastCommands");
                if (e.LastMessages == null) throw Bad(path, $"seeds[{i}].errors[{j}].lastMessages");
            }
        }
    }

    private static InvalidDataException Bad(string path, string field) => new($"{path}: missing {field}");

    /// <summary>Writes the run as indented camelCase JSON.</summary>
    public void Save(string path) => File.WriteAllText(path, JsonSerializer.Serialize(this, Json));
}
