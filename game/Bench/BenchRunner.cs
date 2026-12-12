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
/// The bench's one part per process (docs/superpowers/specs/2026-12-11-bench-design.md, "The runner"). Run windowed:
/// <c>godot-mono --rendering-method mobile --fixed-fps 60 --path game -s res://Bench/BenchRunner.cs -- perf --stop &lt;id&gt; [--out &lt;abs json&gt;]</c>.
/// Writes a <see cref="BenchRun"/> with the part's result, then exits with <see cref="ExitOk"/>, <see cref="ExitUnreachable"/>,
/// <see cref="ExitHang"/> or <see cref="ExitStuck"/>; <see cref="ExitUsage"/> for bad arguments or a runner fault.
/// </summary>
public partial class BenchRunner : SceneTree
{
    /// <summary>The part ran to its end.</summary>
    public const int ExitOk = 0;

    /// <summary>Bad arguments, or no valid result: a runner fault or a window that could not draw (its JSON then says error).</summary>
    public const int ExitUsage = 1;

    /// <summary>The perf stop's Level can't be reached on its seed.</summary>
    public const int ExitUnreachable = 2;

    /// <summary>The Core gave no settled Snapshot in time.</summary>
    public const int ExitHang = 3;

    /// <summary>A question kept coming back however it was answered.</summary>
    public const int ExitStuck = 4;

    /// <summary>The perf mode's name on the command line and in RunInfo.Mode.</summary>
    internal const string PerfModeName = "perf";
    private const string StopArg = "--stop";
    private const string OutArg = "--out";

    public override void _Initialize()
    {
        Callable.From(RunAsync).CallDeferred();
    }

    private async void RunAsync()
    {
        var args = OS.GetCmdlineUserArgs();
        string mode = args.Length > 0 ? args[0] : "";
        int code;
        if (mode == PerfModeName)
            code = await new PerfPart(this).Run(Arg(args, StopArg), Arg(args, OutArg));
        else
        {
            GD.PrintErr($"Unknown mode '{mode}'. Usage: -- {PerfModeName} {StopArg} <id> [{OutArg} <abs json>]");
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
/// the frame after it went (<see cref="Command"/>), so the frames that are sampled are the same in every run.
/// </summary>
internal sealed class PerfPart(BenchRunner tree)
{
    private const string StopsPath = "res://Bench/perf-stops.json";

    /// <summary>Survives random play longest (spec); no pet, so nothing else walks the route.</summary>
    private const string Valkyrie = "role:Valkyrie,race:human,gender:female,align:neutral,pettype:none";

    /// <summary>Snapshots a route target gets (one per travel click or answered question) before the walk moves on.</summary>
    private const int SnapsPerTarget = 60;

    /// <summary>The same question this many times in a row, each answered with Esc, ends the part as stuck.</summary>
    private const int StuckAfter = SoakBot.StuckAfter;

    /// <summary>Seconds a Command gets for its settled Snapshot: a new Level's creation, a long travel played back.</summary>
    private const double CommandTimeout = 20;

    /// <summary>Frames the camera must hold still to count as at rest.</summary>
    private const int RestFrames = 2;

    /// <summary>Frames a wait for rest takes at most (10 s at the fixed 60 fps).</summary>
    private const int MaxRestFrames = 600;

    /// <summary>Wall-clock ms the main thread waits after a Command for the Core's whole answer (a travel takes a few).</summary>
    private const ulong CoreGraceMs = 40;

    /// <summary>The same for a level teleport, which builds a new Level.</summary>
    private const ulong LevelGraceMs = 1000;

    /// <summary>Frames from a Command to its answer when the Core answered within its grace (the Bridge's next poll).</summary>
    private const ulong AnswerFrames = 1;

    /// <summary>The wizard-mode command that sets the Hero's experience level.</summary>
    private const string LevelChange = "levelchange";

    /// <summary>The Hero's experience level on the walk: the top, for the hit points to cross a deep Level's monsters.</summary>
    private const int HeroLevel = 30;

    /// <summary>The eight move keys, the <see cref="Orthogonal"/> four first: the order <see cref="BlockerKey"/> looks round the Hero in.</summary>
    private const string MoveKeys = "hjklyubn";

    /// <summary>How many of <see cref="MoveKeys"/> step straight, not diagonally.</summary>
    private const int Orthogonal = 4;

    /// <summary>Message lines quoted when a stop fails or a route target is missed.</summary>
    private const int SaidLines = 4;

    /// <summary>Snapshot.Dnum of each branch a stop can name: the order of dat/dungeon.lua's dungeons.</summary>
    private static readonly Dictionary<string, int> DungeonNumbers = new()
    {
        ["Dungeons of Doom"] = 0,
        ["Gehennom"] = 1,
        ["Gnomish Mines"] = 2,
        ["Sokoban"] = 4,
    };

    private static readonly JsonSerializerOptions Json = new() { PropertyNamingPolicy = JsonNamingPolicy.CamelCase };

    private readonly BenchLogger _logger = new();
    private readonly BenchSampler _sampler = new();
    private PerfStopEntry _stop = null!;
    private int _dnum;
    private Main? _main;
    private GameSession? _game;
    private bool _arrived;
    private string _question = "";
    private int _repeats;
    private ulong _sentFrame;
    private ulong _answerFrame;

    private Snapshot Snap => _game!.Snap;
    private bool AtStop => Snap.Dnum == _dnum && Snap.Depth == _stop.Depth;

    /// <summary>Runs the stop <paramref name="id"/> and writes its result to <paramref name="outPath"/>; returns the exit code.</summary>
    public async Task<int> Run(string? id, string? outPath)
    {
        var stops = JsonSerializer.Deserialize<List<PerfStopEntry>>(Godot.FileAccess.GetFileAsString(StopsPath), Json) ?? new();
        var stop = stops.FirstOrDefault(s => s.Id == id);
        if (stop == null || !DungeonNumbers.TryGetValue(stop.Branch, out _dnum))
        {
            GD.PrintErr(stop == null
                ? $"No perf stop '{id}' in {StopsPath}. Stops: {string.Join(", ", stops.Select(s => s.Id))}"
                : $"Stop {stop.Id}: unknown branch '{stop.Branch}'. Branches: {string.Join(", ", DungeonNumbers.Keys)}");
            return BenchRunner.ExitUsage;
        }
        _stop = stop;
        outPath ??= BenchRunner.DefaultOut(BenchRunner.PerfModeName, stop.Id);

        OS.AddLogger(_logger);
        BenchRunner.QuietWindow();
        var ctx = new TestContext(tree);
        Main.HintsDefault = ctx.RunFile("bench_hints_off"); // no Newcomer hint cards on the walk
        new NewcomerHints(ProjectSettings.GlobalizePath(Main.HintsDefault)).TurnOff();
        tree.Root.AddChild(_sampler);
        GD.Seed(stop.Seed); // Godot's own random (particles' scatter, hence their bounds and culling) repeats too

        string hash = "";
        PerfStop result;
        int code = BenchRunner.ExitOk;
        try
        {
            _game = await ctx.Boot(ctx.Rt("bench/" + stop.Id), TestContext.DefaultSize, m =>
            {
                m.Seed = stop.Seed;
                m.DebugMode = true;
                m.Character = Valkyrie;
                m.Ready += OnMainReady;
                _main = m;
            }) ?? throw new PartEnded(BenchOutcome.Hang, BenchRunner.ExitHang, "the Core gave no first Snapshot");
            await ClearQuestions();
            await Teleport();
            await Rest();
            await LevelUp();
            await Send(KeyCodes.Ctrl('f')); // wizard magic mapping: the whole Level, the phone's worst case
            await ClearQuestions();
            await Rest();
            hash = TerrainHash.Of(Snap.Terrain);
            await Walk();
            if (_sampler.UndrawnFrames > 0)
                throw new PartEnded(BenchOutcome.Error, BenchRunner.ExitUsage,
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
            code = BenchRunner.ExitUsage;
        }

        Directory.CreateDirectory(Path.GetDirectoryName(outPath)!);
        new BenchRun(BenchRunner.Info(tree.Root, BenchRunner.PerfModeName), new[] { result }, Array.Empty<SoakSeed>()).Save(outPath);
        GD.Print($"bench perf {stop.Id}: {result.Outcome}, wrote {outPath}");

        if (_main != null)
        {
            _main.Ready -= OnMainReady;
            if (_main.Bridge != null)
                _main.Bridge.SnapshotReceived -= OnSnapshot;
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

    private PerfStop Stop(string outcome, string hash, int peakTris, int medianTris, int peakDraws, int medianDraws, string tail) =>
        new(_stop.Id, _stop.Seed, _stop.Branch, _stop.Depth, outcome, hash, peakTris, medianTris, peakDraws, medianDraws,
            Math.Max(_sampler.BuildMs, 0), tail);

    /// <summary>Main has just entered the tree: its Snapshots are watched, and the sampler goes after it (this frame, before any input) to see and swallow the OS's input first.</summary>
    private void OnMainReady()
    {
        _main!.Bridge.SnapshotReceived += OnSnapshot;
        Callable.From(() => tree.Root.MoveChild(_sampler, -1)).CallDeferred(); // the Root is busy adding Main now
    }

    /// <summary>After Main has applied it: notes the frame a Command was answered on; the first Snapshot on the stop's Level starts the build timing.</summary>
    private void OnSnapshot(Snapshot s)
    {
        if (_answerFrame == 0)
            _answerFrame = Engine.GetProcessFrames();
        if (_arrived || s.Dnum != _dnum || s.Depth != _stop.Depth)
            return;
        _arrived = true;
        _sampler.MarkArrival();
    }

    /// <summary><c>^V</c> and the stop's depth or Level name; unreachable when the Core asks nothing or lands elsewhere.</summary>
    private async Task Teleport()
    {
        if (AtStop)
            return; // the game starts here: Boot's first Snapshot was the arrival
        await Send(KeyCodes.Ctrl('v'));
        if (Snap.TextInput == null)
            throw Unreachable("^V asked no level");
        string answer = _stop.Level ?? _stop.Depth.ToString();
        await Command(() => _main!.Bridge.SendText(answer), LevelGraceMs);
        await ClearQuestions(); // a name the dungeon doesn't have is asked again: Esc cancels the teleport
        if (!AtStop)
            throw Unreachable($"^V {answer} left the Hero on dnum {Snap.Dnum} depth {Snap.Depth}");
        GD.Print($"bench perf {_stop.Id}: arrived (dnum {Snap.Dnum}, depth {Snap.Depth}), build {_sampler.BuildMs:F1} ms");
    }

    /// <summary>#levelchange to <see cref="HeroLevel"/>: a level-1 Valkyrie dies over and over among a deep Level's monsters.</summary>
    private async Task LevelUp()
    {
        await Send('#');
        if (Snap.TextInput == null)
            throw new PartEnded(BenchOutcome.Error, BenchRunner.ExitUsage, "# asked for no command");
        await Command(() => _main!.Bridge.SendText(LevelChange));
        if (Snap.TextInput == null)
            throw new PartEnded(BenchOutcome.Error, BenchRunner.ExitUsage, $"#{LevelChange} asked for no level");
        await Command(() => _main!.Bridge.SendText(HeroLevel.ToString()));
        await ClearQuestions();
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
                if (Asking(Snap))
                    await ClearQuestions(); // wizard mode's "Die?" (Esc: no), or left by a fight key ("Really attack?")
                else
                {
                    var from = Snap.Hero;
                    await Command(() => _main!.Bridge.SendClick(t.X, t.Y));
                    if (Asking(Snap) && !Snap.Prompt.StartsWith(SoakBot.DiePrompt, StringComparison.Ordinal))
                    {
                        // The travel itself asks (a known trap on the way): declined, so this target is out of reach.
                        declined = Question(Snap);
                        await Rest();
                        await ClearQuestions();
                        await Rest();
                        break;
                    }
                    Settled();
                    if (Snap.Hero == from && !Asking(Snap) && BlockerKey() is char key)
                    {
                        await Rest();
                        await Send(key); // travel neither attacks nor opens doors: either would block the walk
                    }
                }
                await Rest();
            }
            string missed = Snap.Hero == t ? ""
                : (declined.Length > 0 ? $"; declined '{declined}'" : "") + "; last said: " + string.Join(" | ", _game!.Said.TakeLast(SaidLines));
            GD.Print($"bench perf {_stop.Id}: target {i + 1}/{targets.Count} ({t.X},{t.Y}): Hero at ({Snap.Hero.X},{Snap.Hero.Y}) after {n} Snapshots, {_sampler.Tris.Count} frames{missed}");
        }
        _sampler.Sampling = false;
    }

    /// <summary>Esc on every question until there is none; the same one <see cref="StuckAfter"/> times in a row ends the part.</summary>
    private async Task ClearQuestions()
    {
        while (Asking(Snap))
            await Answer();
        Settled();
    }

    private async Task Answer()
    {
        string question = Question(Snap);
        _repeats = question == _question ? _repeats + 1 : 1;
        _question = question;
        if (_repeats >= StuckAfter)
            throw new PartEnded(BenchOutcome.Stuck, BenchRunner.ExitStuck, $"'{question}' came back {_repeats} times");
        await Send(KeyCodes.Esc);
    }

    /// <summary>A Snapshot without a question: the next question starts a new count.</summary>
    private void Settled()
    {
        if (Asking(Snap))
            return;
        _question = "";
        _repeats = 0;
    }

    /// <summary>
    /// The move key into what stops a travel next to the Hero, or null: a monster (moving into it attacks), else a closed
    /// door straight ahead (moving into it opens it; doors can't be entered diagonally). Looked for in <see cref="MoveKeys"/> order.
    /// </summary>
    private char? BlockerKey()
    {
        foreach (char k in MoveKeys)
        {
            var p = Snap.Hero + TileCommands.Step(k)!.Value;
            if (p.InBounds && Snap.Monsters[p.Index] >= 0)
                return k;
        }
        foreach (char k in MoveKeys.AsSpan(0, Orthogonal))
        {
            var p = Snap.Hero + TileCommands.Step(k)!.Value;
            if (p.InBounds && (TerrainKind)Snap.Terrain[p.Index] == TerrainKind.DoorClosed)
                return k;
        }
        return null;
    }

    private static bool Asking(Snapshot s) => s.Menu != null || s.TextInput != null || s.Getpos != null || s.Prompt.Length > 0;

    private static string Question(Snapshot s) =>
        s.Menu != null ? "menu: " + s.Menu.Prompt
        : s.TextInput != null ? "text: " + s.TextInput.Prompt
        : s.Getpos != null ? "getpos"
        : s.Prompt;

    /// <summary>A key through Main, as the player's.</summary>
    private Task Send(int key) => Command(() => _main!.SendKey(key));

    /// <summary>
    /// Sends, then holds the main thread <paramref name="graceMs"/> (no frame passes) so the Core has published its whole
    /// answer before the Bridge's next poll; then waits for the settled Snapshot, Main's playback of it included. None in
    /// <see cref="CommandTimeout"/> is a hang.
    /// <para>
    /// Determinism: every Command is answered on the same frame after it went, so the frames (and what moves in them)
    /// don't depend on how fast the Core was; and the Bridge, which merges a travel's last Step into its settled Snapshot
    /// only while both are queued, never polls between them. An answer later than that is logged, as the run may then differ.
    /// </para>
    /// </summary>
    private async Task Command(Action send, ulong graceMs = CoreGraceMs)
    {
        _sentFrame = Engine.GetProcessFrames();
        _answerFrame = 0;
        send();
        OS.DelayMsec((int)graceMs);
        if (!await _game!.NextSnap(CommandTimeout))
            throw new PartEnded(BenchOutcome.Hang, BenchRunner.ExitHang,
                $"no settled Snapshot in {CommandTimeout} s; last said: {string.Join(" | ", _game.Said.TakeLast(SaidLines))}");
        if (_answerFrame - _sentFrame > AnswerFrames)
            GD.Print($"bench perf {_stop.Id}: the Core answered {_answerFrame - _sentFrame} frames after a Command, not {AnswerFrames}: this run may differ from others");
    }

    /// <summary>
    /// Waits until the camera has held still <see cref="RestFrames"/> frames with nothing slowed (a hit-stop's timer runs on
    /// unscaled time, so a Command mustn't freeze over one), at most <see cref="MaxRestFrames"/>.
    /// </summary>
    private async Task Rest()
    {
        var cam = _main!.Cam;
        var last = cam.GlobalPosition;
        int still = 0;
        for (int f = 0; f < MaxRestFrames && still < RestFrames; f++)
        {
            await NextFrame();
            var now = cam.GlobalPosition;
            still = now == last && !_main.IsStepping() && Engine.TimeScale == 1.0 ? still + 1 : 0;
            last = now;
        }
    }

    private SignalAwaiter NextFrame() => tree.ToSignal(tree, SceneTree.SignalName.ProcessFrame);

    private PartEnded Unreachable(string why) =>
        new(BenchOutcome.Unreachable, BenchRunner.ExitUnreachable,
            $"{why}; last said: {string.Join(" | ", _game!.Said.TakeLast(SaidLines))}");
}
