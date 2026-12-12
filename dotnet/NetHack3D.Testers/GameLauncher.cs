using System.Diagnostics;
using System.Text.Json.Nodes;
using NetHack3D.Core.Testers;

namespace NetHack3D.Testers;

/// <summary>A scenario's game, reachable on <see cref="Port"/>, or its end record (<see cref="Ended"/>) once it is over.</summary>
public sealed record Launch(IPortClient? Port, JsonObject? Ended);

/// <summary>
/// Starts each scenario's Godot from the run's frozen build on the tester's first call, and never again: a scenario
/// whose game has ended (end.json) or gone (game.pid dead) answers with its end record.
/// </summary>
public sealed class GameLauncher(RunFolder run, Func<ProcessStartInfo, Process?> start, Func<int, IPortClient> connect)
{
    /// <summary>How long a fresh game may take to boot, set the scenario up and answer.</summary>
    public static readonly TimeSpan BootLimit = TimeSpan.FromSeconds(120);

    private readonly List<int> _started = new();
    private readonly SemaphoreSlim _gate = new(1, 1);

    public static Launch EndedWith(JsonObject? ended) => new(null, ended ?? new JsonObject { ["outcome"] = ScenarioOutcome.Error });

    public async Task<Launch> Ensure(string id)
    {
        await _gate.WaitAsync();
        try
        {
            if (run.Ended(id) is { } ended) return new Launch(null, ended);
            var sc = run.Scenario(id);
            var pidPath = Path.Combine(run.ScenarioDir(id), "game.pid");
            if (File.Exists(pidPath))
                return Alive(ReadPid(pidPath)) ? new Launch(connect(sc.Port), null) : EndedWith(run.Ended(id));

            Directory.CreateDirectory(run.ScenarioDir(id));
            var proc = start(StartInfo(run, sc));
            if (proc == null) return EndedWith(null);
            File.WriteAllText(pidPath, proc.Id.ToString());
            _started.Add(proc.Id);
            return await WaitForPort(id, sc, proc);
        }
        finally { _gate.Release(); }
    }

    private async Task<Launch> WaitForPort(string id, RunScenario sc, Process proc)
    {
        var port = connect(sc.Port);
        var until = DateTime.UtcNow + BootLimit;
        while (DateTime.UtcNow < until)
        {
            if (proc.HasExited) return EndedWith(run.Ended(id));
            try
            {
                var answer = await port.Send(new JsonObject { ["op"] = "state" }, TimeSpan.FromSeconds(5));
                if (answer["ok"]?.GetValue<bool>() == true) return new Launch(port, null);
            }
            catch (Exception e) when (e is IOException or System.Net.Sockets.SocketException or OperationCanceledException) { }
            await Task.Delay(1000);
        }
        return EndedWith(run.Ended(id));
    }

    /// <summary>
    /// Godot with the agent runner's arguments (Task 7's command line; the phone renders as a phone does, on the mobile
    /// renderer), through a shell so its output goes to the scenario's godot.log and never to the MCP stdout.
    /// </summary>
    public static ProcessStartInfo StartInfo(RunFolder run, RunScenario sc)
    {
        var dir = run.ScenarioDir(sc.Id);
        var psi = new ProcessStartInfo("/bin/sh") { UseShellExecute = false };
        psi.ArgumentList.Add("-c");
        psi.ArgumentList.Add($"exec \"$@\" </dev/null >>'{Path.Combine(dir, "godot.log")}' 2>&1");
        psi.ArgumentList.Add("sh");
        psi.ArgumentList.Add(run.Info.Godot);
        if (sc.Device == "phone") { psi.ArgumentList.Add("--rendering-method"); psi.ArgumentList.Add("mobile"); }
        foreach (var a in new[]
                 {
                     "--path", run.Info.Game, "-s", "res://Testers/AgentRunner.cs", "--", "agent",
                     "--scenarios", run.Info.ScenariosPath, "--scenario", sc.Id, "--device", sc.Device,
                     "--port", sc.Port.ToString(), "--dir", dir,
                 })
            psi.ArgumentList.Add(a);
        return psi;
    }

    /// <summary>Kills the games this launcher started that still run, and only those.</summary>
    public void StopStarted()
    {
        foreach (var pid in _started)
        {
            try { using var p = Process.GetProcessById(pid); if (!p.HasExited) p.Kill(); }
            catch (ArgumentException) { } // already gone
            catch (InvalidOperationException) { }
        }
        _started.Clear();
    }

    private static int ReadPid(string path) => int.TryParse(File.ReadAllText(path).Trim(), out var pid) ? pid : -1;

    private static bool Alive(int pid)
    {
        if (pid <= 0) return false;
        try { using var p = Process.GetProcessById(pid); return !p.HasExited; }
        catch (ArgumentException) { return false; }
    }
}
