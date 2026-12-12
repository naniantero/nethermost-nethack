using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Godot;
using NetHack3D.Core;
using NetHack3D.Core.Bench;
using NetHack3D.Tests;

namespace NetHack3D.Bench;

/// <summary>
/// One soak seed (spec "Soak mode"): a seeded wizard-mode Valkyrie played by <see cref="SoakBot"/> until the Core's turn
/// count, summed over the seed's games (<see cref="SoakTally"/>), reaches the budget. Game k of run seed s plays Core seed
/// <c>s * 1000 + k</c>; a death ends a game and Main starts the next (the restart path, ADR 0002). Godot errors, the
/// Core's own faults (<see cref="SoakFaults"/>) and the probe error are recorded once per signature; a hang or a question
/// the bot can't get past ends the seed.
/// </summary>
internal sealed class SoakPart(BenchRunner tree)
{
    /// <summary>Game k of run seed s plays Core seed s * GamesPerSeed + k.</summary>
    public const ulong GamesPerSeed = 1000;

    /// <summary>Engine time scale while soaking, so Main's animations go by fast. A hit-stop or a new Level sets it back to 1.</summary>
    private const double TimeScale = 8;

    /// <summary>Commands and message lines kept for each record.</summary>
    private const int LastLines = 20;

    /// <summary>The Core's log of panics and impossibles, in its runtime dir.</summary>
    private const string PanicLog = "paniclog";

    /// <summary>The text of the error <c>--probe</c> raises, to show the error path works.</summary>
    private const string ProbeText = "bench probe";

    private readonly BenchLogger _logger = new();
    private readonly BenchSampler _guard = new(); // samples nothing: only keeps the OS's input from the game
    private readonly SoakTally _tally = new();
    private readonly List<SoakError> _errors = new();
    private readonly HashSet<string> _signatures = new();
    private readonly Queue<string> _commands = new();
    private ulong _seed;
    private Main? _main;
    private GameSession? _game;
    private string _panicLog = "";
    private long _panicLength;
    private int _panicLines;
    private int _loggedErrors;
    private int _saidLines;

    private Snapshot Snap => _game!.Snap;

    /// <summary>Soaks run seed <paramref name="seed"/> for <paramref name="turns"/> turns and writes the result to <paramref name="outPath"/>; returns the exit code.</summary>
    public async Task<int> Run(ulong seed, int turns, bool probe, string? outPath)
    {
        _seed = seed;
        outPath ??= BenchRunner.DefaultOut(BenchRunner.SoakModeName, $"s{seed}");
        var ctx = BenchRunner.Prepare(tree, _logger, _guard);
        GD.Seed(seed);
        string rt = ctx.Rt($"bench/soak-s{seed}");
        _panicLog = Path.Combine(ProjectSettings.GlobalizePath(rt), PanicLog);

        string outcome = BenchOutcome.Ok;
        int code = BenchRunner.ExitOk;
        CoreDriver? driver = null;
        try
        {
            ulong next = 0;
            _game = await ctx.Boot(rt, TestContext.DefaultSize, m =>
            {
                m.Seed = seed * GamesPerSeed;
                m.NextSeed = () => seed * GamesPerSeed + ++next;
                m.DebugMode = true;
                m.Character = BenchRunner.Valkyrie;
                m.Ready += OnMainReady;
                _main = m;
            }) ?? throw new PartEnded(BenchOutcome.Hang, BenchRunner.ExitHang, "the Core gave no first Snapshot");
            driver = new CoreDriver(tree, _main!, _game) { Who = $"bench soak {seed}" };
            var bot = new SoakBot(seed);
            if (probe)
                GD.PushError(ProbeText);
            while (_tally.Turns < turns)
            {
                var action = bot.Next(Snap);
                if (bot.Stuck)
                    throw new PartEnded(BenchOutcome.Stuck, BenchRunner.ExitStuck,
                        $"the bot met '{CoreQuestion.Key(Snap)}' {CoreQuestion.StuckAfter} times in a row");
                Remember(action.Label);
                if (Engine.TimeScale == 1)
                    Engine.TimeScale = TimeScale; // not during a hit-stop, which sets its own and restores 1
                if (action.Travel is TilePos t)
                    await driver.Command(() => _main!.Bridge.SendClick(t.X, t.Y));
                else
                    await driver.Send(action.Key);
                CollectErrors();
            }
            GD.Print($"bench soak {seed}: {_tally.Turns} turns, {_tally.Games} games, {_tally.Deaths} deaths, {_errors.Count} errors");
        }
        catch (PartEnded ended)
        {
            GD.PrintErr($"bench soak {seed}: {ended.Outcome}: {ended.Message}");
            CollectErrors();
            outcome = ended.Outcome;
            code = ended.ExitCode;
            Record(ended.Outcome, BenchCompare.ErrorSignature(ended.Outcome, ended.Message.Split(CoreDriver.SaidHead)[0]));
        }
        catch (Exception ex)
        {
            GD.PrintErr($"bench soak {seed}: runner fault: {ex}");
            CollectErrors();
            outcome = BenchOutcome.Error;
            code = BenchRunner.ExitError;
            Record(BenchOutcome.Error, BenchCompare.ErrorSignature(BenchOutcome.Error, "runner fault: " + ex.Message));
        }
        Engine.TimeScale = 1;

        var result = new SoakSeed(seed, outcome, _tally.Turns, _tally.Games, _tally.Deaths, _logger.WarningCount, _errors.ToList());
        Directory.CreateDirectory(Path.GetDirectoryName(outPath)!);
        new BenchRun(BenchRunner.Info(tree.Root, BenchRunner.SoakModeName), Array.Empty<PerfStop>(), new[] { result }).Save(outPath);
        GD.Print($"bench soak {seed}: {outcome}, wrote {outPath}");

        driver?.Detach();
        if (_main != null)
        {
            _main.Ready -= OnMainReady;
            if (_main.Bridge != null)
            {
                _main.Bridge.SnapshotReceived -= _tally.Note;
                _main.Bridge.GameEnded -= OnGameEnded;
            }
        }
        if (code != BenchRunner.ExitHang && _game != null) // a hung Core can't save: leave it to the quit, keep its folder
        {
            await _game.End();
            Directory.SetCurrentDirectory(ProjectSettings.GlobalizePath("user://")); // the Core ran in the folder about to go
            ctx.RemoveRunPaths();
        }
        OS.RemoveLogger(_logger);
        return code;
    }

    /// <summary>
    /// Main has just entered the tree: its Snapshots and game ends are tallied (the Bridge says a game ended after that
    /// poll's Snapshots, so every Snapshot is counted in its own game), and the guard goes after it to see the OS's input first.
    /// </summary>
    private void OnMainReady()
    {
        _main!.Bridge.SnapshotReceived += _tally.Note;
        _main.Bridge.GameEnded += OnGameEnded;
        Callable.From(() => tree.Root.MoveChild(_guard, -1)).CallDeferred(); // the Root is busy adding Main now
    }

    /// <summary>A game ended; Main starts the next one within the Command's wait.</summary>
    private void OnGameEnded(int status)
    {
        int game = _tally.Game;
        _tally.Ended();
        GD.Print($"bench soak {_seed}: game {game} ended (status {status}) at turn {_tally.Turns}; game {_tally.Game} starts");
    }

    /// <summary>Godot errors, new paniclog lines (or, without one, a "Program in disorder") since the last look.</summary>
    private void CollectErrors()
    {
        if (_logger.ErrorCount > _loggedErrors)
        {
            var logged = _logger.Errors();
            for (; _loggedErrors < logged.Count; _loggedErrors++)
                Record(BenchOutcome.Error, BenchCompare.ErrorSignature(BenchOutcome.Error, logged[_loggedErrors]));
        }

        bool panicLogged = false;
        var panic = new FileInfo(_panicLog);
        if (panic.Exists && panic.Length != _panicLength)
        {
            _panicLength = panic.Length;
            var lines = File.ReadAllLines(_panicLog);
            for (; _panicLines < lines.Length; _panicLines++)
            {
                Record(BenchOutcome.Error, SoakFaults.PanicSignature(lines[_panicLines]));
                panicLogged = true;
            }
        }

        if (_game == null)
            return;
        var said = _game.Said;
        for (; _saidLines < said.Count; _saidLines++)
            if (!panicLogged && SoakFaults.DisorderSignature(said, _saidLines) is string signature)
                Record(BenchOutcome.Error, signature);
    }

    /// <summary>Keeps a failure with the last Commands and messages, once per signature in the seed.</summary>
    private void Record(string kind, string signature)
    {
        if (!_signatures.Add(signature))
            return;
        var said = _game?.Said.TakeLast(LastLines).ToList() ?? new List<string>();
        _errors.Add(new SoakError(kind, signature, _seed, _tally.Game, _tally.Turns, _commands.ToList(), said));
        GD.Print($"bench soak {_seed}: {signature} (game {_tally.Game}, turn {_tally.Turns})");
    }

    private void Remember(string label)
    {
        _commands.Enqueue(label);
        if (_commands.Count > LastLines)
            _commands.Dequeue();
    }
}
