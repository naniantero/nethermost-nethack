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

/// <summary>Everything one bench run measured; written as JSON, merged and compared by the CLI.</summary>
public record BenchRun(RunInfo Info, IReadOnlyList<PerfStop> Stops, IReadOnlyList<SoakSeed> Seeds)
{
    private static readonly JsonSerializerOptions Json = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        WriteIndented = true,
    };

    public static BenchRun Load(string path) =>
        JsonSerializer.Deserialize<BenchRun>(File.ReadAllText(path), Json)
        ?? throw new InvalidDataException($"Not a bench run: {path}");

    public void Save(string path) => File.WriteAllText(path, JsonSerializer.Serialize(this, Json));
}
