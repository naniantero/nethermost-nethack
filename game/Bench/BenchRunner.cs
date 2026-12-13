using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Threading.Tasks;
using Godot;
using NetHack3D.Core;
using NetHack3D.Core.Bench;
using NetHack3D.Tests;

namespace NetHack3D.Bench;

/// <summary>
/// The bench's one part per process (docs/superpowers/specs/2026-12-11-bench-design.md, "The runner"). Run windowed, both
/// modes alike:
/// <c>godot-mono --rendering-method mobile --fixed-fps 60 --path game -s res://Bench/BenchRunner.cs -- perf --stop &lt;id&gt; [--out &lt;abs json&gt;]</c>
/// or <c>... -- soak --seed &lt;s&gt; [--turns &lt;n&gt;] [--probe] [--out &lt;abs json&gt;]</c> (<see cref="SoakPart"/>).
/// Writes a <see cref="BenchRun"/> with the part's result, then exits with its code: 0 ok (<see cref="ExitOk"/>), 1 bad
/// arguments (<see cref="ExitUsage"/>, nothing written), 2 unreachable (<see cref="ExitUnreachable"/>), 3 hang
/// (<see cref="ExitHang"/>), 4 stuck (<see cref="ExitStuck"/>), 5 error (<see cref="ExitError"/>: no valid result).
/// </summary>
public partial class BenchRunner : SceneTree
{
    /// <summary>The part ran to its end.</summary>
    public const int ExitOk = 0;

    /// <summary>Bad arguments: no such mode, stop or branch. Nothing is written.</summary>
    public const int ExitUsage = 1;

    /// <summary>The perf stop's Level can't be reached on its seed.</summary>
    public const int ExitUnreachable = 2;

    /// <summary>The Core gave no settled Snapshot in time.</summary>
    public const int ExitHang = 3;

    /// <summary>A question kept coming back however it was answered.</summary>
    public const int ExitStuck = 4;

    /// <summary>
    /// No valid result (its JSON says error): a runner fault, headless or not the mobile renderer, a window that couldn't
    /// draw, or a Core that answered late.
    /// </summary>
    public const int ExitError = 5;

    /// <summary>The perf mode's name on the command line and in RunInfo.Mode.</summary>
    internal const string PerfModeName = BenchParts.PerfMode;

    /// <summary>The soak mode's name on the command line and in RunInfo.Mode.</summary>
    internal const string SoakModeName = BenchParts.SoakMode;

    /// <summary>The spec's lawful Valkyrie, who survives random play longest.</summary>
    internal const string Valkyrie = "role:Valkyrie,race:human,gender:female,align:lawful";

    /// <summary>A soak's turn budget when no --turns is given (the spec's default).</summary>
    private const int DefaultTurns = 2000;

    /// <summary>The highest soak seed: its games' Core seeds (seed * 1000 + game) stay far from wrapping.</summary>
    private const ulong MaxSeed = 1_000_000_000;

    private const string StopArg = "--stop";
    private const string OutArg = "--out";
    private const string SeedArg = "--seed";
    private const string TurnsArg = "--turns";
    private const string ProbeArg = "--probe";

    /// <summary>Starts the part once the tree is up.</summary>
    public override void _Initialize()
    {
        Callable.From(RunAsync).CallDeferred();
    }

    private async void RunAsync()
    {
        var args = OS.GetCmdlineUserArgs();
        string mode = args.Length > 0 ? args[0] : "";
        int code;
        string usage = $"Usage: -- {PerfModeName} {StopArg} <id> [{OutArg} <abs json>]"
            + $" | -- {SoakModeName} {SeedArg} <1..{MaxSeed}> [{TurnsArg} <n ≥ 1, default {DefaultTurns}>] [{ProbeArg}] [{OutArg} <abs json>]";
        if (mode == PerfModeName)
            code = await new PerfPart(this).Run(Arg(args, StopArg), Arg(args, OutArg));
        else if (mode == SoakModeName)
        {
            string? turnsText = Arg(args, TurnsArg);
            int turns = turnsText == null ? DefaultTurns : int.TryParse(turnsText, out int t) ? t : 0;
            if (ulong.TryParse(Arg(args, SeedArg), out ulong seed) && seed is > 0 and <= MaxSeed && turns > 0)
                code = await new SoakPart(this).Run(seed, turns, args.Contains(ProbeArg), Arg(args, OutArg));
            else
            {
                GD.PrintErr($"Soak needs {SeedArg} (a whole number from 1 to {MaxSeed}) and, if given, a positive {TurnsArg}. {usage}");
                code = ExitUsage;
            }
        }
        else
        {
            GD.PrintErr($"Unknown mode '{mode}'. {usage}");
            code = ExitUsage;
        }
        Quit(code);
    }

    /// <summary>The value after <paramref name="name"/> in the user args, or null.</summary>
    private static string? Arg(string[] args, string name)
    {
        int i = Array.IndexOf(args, name);
        return i >= 0 && i + 1 < args.Length ? args[i + 1] : null;
    }

    /// <summary>The window doesn't take the developer's focus, stay on top or catch their mouse; frames aren't held to vsync.</summary>
    internal static void QuietWindow()
    {
        DisplayServer.WindowSetFlag(DisplayServer.WindowFlags.AlwaysOnTop, false);
        DisplayServer.WindowSetFlag(DisplayServer.WindowFlags.NoFocus, true);
        DisplayServer.WindowSetFlag(DisplayServer.WindowFlags.MousePassthrough, true);
        DisplayServer.WindowSetVsyncMode(DisplayServer.VSyncMode.Disabled);
    }

    /// <summary>
    /// A part's shared start: <paramref name="logger"/> catches Godot's log, the window goes quiet, the Newcomer hint cards
    /// are off and <paramref name="guard"/> joins the Root (it must be moved last once Main is in; see <see cref="BenchSampler"/>).
    /// </summary>
    internal static TestContext Prepare(SceneTree tree, BenchLogger logger, BenchSampler guard)
    {
        OS.AddLogger(logger);
        QuietWindow();
        var ctx = new TestContext(tree);
        Main.HintsDefault = ctx.RunFile("bench_hints_off");
        new NewcomerHints(ProjectSettings.GlobalizePath(Main.HintsDefault)).TurnOff();
        Main.LevelInfoDefault = ctx.RunFile("bench_level_info"); // every tile: the player's fold doesn't change the draws
        File.Delete(ProjectSettings.GlobalizePath(Main.LevelInfoDefault));
        Main.DisplayDefault = ctx.RunFile("bench_display"); // Normal, the camera at the screen's own: the player's display stays theirs
        File.Delete(ProjectSettings.GlobalizePath(Main.DisplayDefault));
        tree.Root.AddChild(guard);
        return ctx;
    }

    /// <summary>
    /// A part's shared end: writes <paramref name="run"/> to <paramref name="outPath"/> and says so after
    /// <paramref name="said"/>, lets go of the game and frees it with its runtime folder (not a hung Core's: it can't save,
    /// so its folder is left to the quit), and stops catching the log. Returns <paramref name="code"/>.
    /// </summary>
    internal static async Task<int> Finish(TestContext ctx, BenchRun run, string outPath, string said, int code,
        CoreDriver? driver, GameSession? game, BenchLogger logger)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(outPath)!);
        run.Save(outPath);
        GD.Print($"{said}, wrote {outPath}");
        driver?.Detach();
        if (code != ExitHang && game != null)
        {
            await game.End();
            Directory.SetCurrentDirectory(ProjectSettings.GlobalizePath("user://")); // the Core ran in the folder about to go
            ctx.RemoveRunPaths();
        }
        OS.RemoveLogger(logger);
        return code;
    }

    /// <summary>The run's description; Commit is left for the CLI to fill.</summary>
    internal static RunInfo Info(Window root, string mode) =>
        new("", Engine.GetVersionInfo()["string"].AsString(), RenderingServer.GetCurrentRenderingMethod(),
            root.Size.X, root.Size.Y, mode);

    /// <summary>Where a part writes when no --out is given: user://bench/&lt;mode&gt;-&lt;part&gt;-&lt;time&gt;.json.</summary>
    internal static string DefaultOut(string mode, string part) =>
        ProjectSettings.GlobalizePath($"user://bench/{mode}-{part}-{DateTime.Now:yyyyMMdd-HHmmss}.json");
}

/// <summary>One line of res://Bench/perf-stops.json. Level, when set, is a special Level's name as the <c>^V</c> "?" menu lists it.</summary>
internal sealed record PerfStopEntry(string Id, ulong Seed, string Branch, int Depth, string? Level);

/// <summary>Why a part ended early: its outcome word, its exit code and what happened.</summary>
internal sealed class PartEnded(string outcome, int exitCode, string why) : Exception(why)
{
    public string Outcome { get; } = outcome;
    public int ExitCode { get; } = exitCode;
}

/// <summary>
/// One perf stop (spec "Perf mode"): a fresh seeded wizard-mode Valkyrie level-teleports to the stop's Level, rises to
/// level <see cref="HeroLevel"/>, maps it (<c>^F</c>), and travels to each <see cref="PerfRoute"/> target while
/// <see cref="BenchSampler"/> reads tris and draws. Where a travel stops short she attacks the monster or opens the door in
/// the way; a travel the Core asks about (a known trap) is declined and the target skipped. Each Command is answered on
/// the frame after it went (<see cref="CoreDriver.Command"/>), so the frames that are sampled are the same in every run.
/// </summary>
internal sealed class PerfPart(BenchRunner tree)
{
    private const string StopsPath = "res://Bench/perf-stops.json";

    /// <summary>The spec's Valkyrie with pettype:none (not in the spec), so nothing else walks the route.</summary>
    private const string RouteValkyrie = BenchRunner.Valkyrie + ",pettype:none";

    /// <summary>The renderer the numbers stand for: the phone's.</summary>
    private const string MobileRenderer = "mobile";

    /// <summary>DisplayServer's name when there is no window (headless draws nothing: 0 tris).</summary>
    private const string HeadlessDisplay = "headless";

    /// <summary>NetHack's extended-command key.</summary>
    private const int ExtendedCommand = '#';

    /// <summary>Wizard mode's magic mapping.</summary>
    private static readonly int MapLevel = KeyCodes.Ctrl('f');

    /// <summary>Snapshots a route target gets (one per travel click or answered question) before the walk moves on.</summary>
    private const int SnapsPerTarget = 60;

    /// <summary>The wizard-mode command that sets the Hero's experience level.</summary>
    private const string LevelChange = "levelchange";

    /// <summary>The Hero's experience level on the walk: the top, for the hit points to cross a deep Level's monsters.</summary>
    private const int HeroLevel = 30;

    private static readonly JsonSerializerOptions Json = new() { PropertyNamingPolicy = JsonNamingPolicy.CamelCase };

    private readonly BenchLogger _logger = new();
    private readonly BenchSampler _sampler = new();
    private PerfStopEntry _stop = null!;
    private int _dnum;
    private Main? _main;
    private GameSession? _game;
    private CoreDriver? _driver;
    private bool _arrived;

    private CoreDriver Driver => _driver!;
    private Snapshot Snap => _game!.Snap;
    private bool AtStop => Snap.Dnum == _dnum && Snap.Depth == _stop.Depth;

    /// <summary>Runs the stop <paramref name="id"/> and writes its result to <paramref name="outPath"/>; returns the exit code.</summary>
    public async Task<int> Run(string? id, string? outPath)
    {
        var stops = JsonSerializer.Deserialize<List<PerfStopEntry>>(Godot.FileAccess.GetFileAsString(StopsPath), Json) ?? new();
        var stop = stops.FirstOrDefault(s => s.Id == id);
        if (stop == null || !DungeonBranches.Numbers.TryGetValue(stop.Branch, out _dnum))
        {
            GD.PrintErr(stop == null
                ? $"No perf stop '{id}' in {StopsPath}. Stops: {string.Join(", ", stops.Select(s => s.Id))}"
                : $"Stop {stop.Id}: unknown branch '{stop.Branch}'. Branches: {string.Join(", ", DungeonBranches.Numbers.Keys)}");
            return BenchRunner.ExitUsage;
        }
        _stop = stop;
        outPath ??= BenchRunner.DefaultOut(BenchRunner.PerfModeName, stop.Id);

        var ctx = BenchRunner.Prepare(tree, _logger, _sampler);
        GD.Seed(stop.Seed); // Godot's own random (particles' scatter, hence their bounds and culling) repeats too

        string hash = "";
        PerfStop result;
        int code = BenchRunner.ExitOk;
        try
        {
            RefuseUnmeasurable();
            _game = await ctx.Boot(ctx.Rt("bench/" + stop.Id), TestContext.DefaultSize, m =>
            {
                m.Seed = stop.Seed;
                m.DebugMode = true;
                m.Character = RouteValkyrie;
                m.Ready += OnMainReady;
                _main = m;
            }) ?? throw new PartEnded(BenchOutcome.Hang, BenchRunner.ExitHang, "the Core gave no first Snapshot");
            _driver = new CoreDriver(tree, _main!, _game) { Who = $"bench perf {stop.Id}" };
            await Driver.ClearQuestions();
            await Teleport();
            await Driver.Rest();
            await LevelUp();
            await Driver.Send(MapLevel); // the whole Level, the phone's worst case
            await Driver.ClearQuestions();
            await Driver.Rest();
            hash = TerrainHash.Of(Snap.Terrain);
            await Walk();
            if (Driver.LateAnswers > 0)
                throw new PartEnded(BenchOutcome.Error, BenchRunner.ExitError,
                    $"the Core answered late {Driver.LateAnswers} times (after {CoreDriver.CoreGraceMs} ms); machine busy, run again");
            if (_sampler.UndrawnFrames > 0)
                throw new PartEnded(BenchOutcome.Error, BenchRunner.ExitError,
                    $"the window couldn't draw {_sampler.UndrawnFrames} of {_sampler.Tris.Count} sampled frames (hidden or minimized): its numbers are stale, run it again with the window on screen");
            var (peakTris, medianTris) = BenchStats.Of(_sampler.Tris);
            var (peakDraws, medianDraws) = BenchStats.Of(_sampler.Draws);
            if (_sampler.BlockedInputs > 0)
                GD.Print($"bench perf {stop.Id}: swallowed {_sampler.BlockedInputs} input events from the OS");
            GD.Print($"bench perf {stop.Id}: {_sampler.Tris.Count} frames, tris {peakTris}/{medianTris}, draws {peakDraws}/{medianDraws}, build {_sampler.BuildMs:F1} ms");
            result = Stop(BenchOutcome.Ok, hash, peakTris, medianTris, peakDraws, medianDraws,
                _logger.ErrorCount > 0 ? _logger.Tail() : "");
        }
        catch (PartEnded ended)
        {
            GD.PrintErr($"bench perf {stop.Id}: {ended.Outcome}: {ended.Message}");
            result = Stop(ended.Outcome, hash, 0, 0, 0, 0, _logger.Tail());
            code = ended.ExitCode;
        }
        catch (Exception ex)
        {
            GD.PrintErr($"bench perf {stop.Id}: runner fault: {ex}");
            result = Stop(BenchOutcome.Error, hash, 0, 0, 0, 0, _logger.Tail());
            code = BenchRunner.ExitError;
        }

        if (_main != null)
        {
            _main.Ready -= OnMainReady;
            if (_main.Bridge != null)
                _main.Bridge.SnapshotReceived -= OnSnapshot;
        }
        var run = new BenchRun(BenchRunner.Info(tree.Root, BenchRunner.PerfModeName), new[] { result }, Array.Empty<SoakSeed>());
        return await BenchRunner.Finish(ctx, run, outPath, $"bench perf {stop.Id}: {result.Outcome}", code, _driver, _game, _logger);
    }

    /// <summary>Headless draws nothing, and another renderer isn't the phone's: either run's numbers would mean nothing.</summary>
    private static void RefuseUnmeasurable()
    {
        if (DisplayServer.GetName() == HeadlessDisplay)
            throw new PartEnded(BenchOutcome.Error, BenchRunner.ExitError, "headless: no frame is drawn, run it windowed");
        string renderer = RenderingServer.GetCurrentRenderingMethod();
        if (renderer != MobileRenderer)
            throw new PartEnded(BenchOutcome.Error, BenchRunner.ExitError,
                $"renderer {renderer}, not {MobileRenderer}: run with --rendering-method {MobileRenderer}");
    }

    private PerfStop Stop(string outcome, string hash, int peakTris, int medianTris, int peakDraws, int medianDraws, string tail) =>
        new(_stop.Id, _stop.Seed, _stop.Branch, _stop.Depth, outcome, hash, peakTris, medianTris, peakDraws, medianDraws,
            Math.Max(_sampler.BuildMs, 0), tail);

    /// <summary>Main has just entered the tree: its Snapshots are watched, and the sampler goes after it (this frame, before any input) to see and swallow the OS's input first.</summary>
    private void OnMainReady()
    {
        _main!.Bridge.SnapshotReceived += OnSnapshot;
        Callable.From(() => tree.Root.MoveChild(_sampler, -1)).CallDeferred(); // the Root is busy adding Main now
    }

    /// <summary>After Main has applied it: the first Snapshot on the stop's Level starts the build timing.</summary>
    private void OnSnapshot(Snapshot s)
    {
        if (_arrived || s.Dnum != _dnum || s.Depth != _stop.Depth)
            return;
        _arrived = true;
        _sampler.MarkArrival();
    }

    /// <summary>The level teleport to the stop (<see cref="CoreDriver.Teleport"/>), timed from the arrival Snapshot.</summary>
    private async Task Teleport()
    {
        if (AtStop)
            return; // the game starts here: Boot's first Snapshot was the arrival
        await Driver.Teleport(_dnum, _stop.Depth, _stop.Level);
        GD.Print($"bench perf {_stop.Id}: arrived (dnum {Snap.Dnum}, depth {Snap.Depth}), build {_sampler.BuildMs:F1} ms");
    }

    /// <summary>#levelchange to <see cref="HeroLevel"/>: a level-1 Valkyrie dies over and over among a deep Level's monsters.</summary>
    private async Task LevelUp()
    {
        await Driver.Send(ExtendedCommand);
        if (Snap.TextInput == null)
            throw new PartEnded(BenchOutcome.Error, BenchRunner.ExitError, "# asked for no command");
        await Driver.SendText(LevelChange);
        if (Snap.TextInput == null)
            throw new PartEnded(BenchOutcome.Error, BenchRunner.ExitError, $"#{LevelChange} asked for no level");
        await Driver.SendText(HeroLevel.ToString());
        await Driver.ClearQuestions();
    }

    /// <summary>Travels to each route target until the Hero is there or <see cref="SnapsPerTarget"/> Snapshots pass, sampling every frame that moves.</summary>
    private async Task Walk()
    {
        var targets = PerfRoute.Targets(Snap.Terrain, Snap.Hero);
        GD.Print($"bench perf {_stop.Id}: {targets.Count} targets from ({Snap.Hero.X},{Snap.Hero.Y})");
        _sampler.Sampling = true;
        for (int i = 0; i < targets.Count; i++)
        {
            var t = targets[i];
            int n = 0;
            string declined = "";
            for (; n < SnapsPerTarget && Snap.Hero != t; n++)
            {
                if (!AtStop)
                {
                    GD.Print($"bench perf {_stop.Id}: the walk left the Level (dnum {Snap.Dnum}, depth {Snap.Depth}); it ends here");
                    _sampler.Sampling = false;
                    return;
                }
                if (CoreQuestion.Asking(Snap))
                    await Driver.ClearQuestions(); // wizard mode's "Die?" (Esc: no), or left by a fight key ("Really attack?")
                else
                {
                    var from = Snap.Hero;
                    await Driver.Command(() => _main!.Bridge.SendClick(t.X, t.Y));
                    if (CoreQuestion.Asking(Snap) && !CoreQuestion.IsDie(Snap))
                    {
                        // The travel itself asks (a known trap on the way): declined, so this target is out of reach.
                        declined = CoreQuestion.Key(Snap);
                        await Driver.Rest();
                        await Driver.ClearQuestions();
                        await Driver.Rest();
                        break;
                    }
                    Driver.Settled();
                    if (Snap.Hero == from && !CoreQuestion.Asking(Snap) && PerfWalk.BlockerKey(Snap) is char key)
                    {
                        await Driver.Rest();
                        await Driver.Send(key);
                    }
                }
                await Driver.Rest();
            }
            string missed = Snap.Hero == t ? ""
                : (declined.Length > 0 ? $"; declined '{declined}'" : "") + CoreDriver.SaidHead + Driver.LastSaid();
            GD.Print($"bench perf {_stop.Id}: target {i + 1}/{targets.Count} ({t.X},{t.Y}): Hero at ({Snap.Hero.X},{Snap.Hero.Y}) after {n} Snapshots, {_sampler.Tris.Count} frames{missed}");
        }
        _sampler.Sampling = false;
    }
}
