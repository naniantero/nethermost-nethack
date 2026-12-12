using System;
using System.Linq;
using System.Threading.Tasks;
using Godot;
using NetHack3D.Core;
using NetHack3D.Core.Bench;
using NetHack3D.Tests;

namespace NetHack3D.Bench;

/// <summary>
/// Plays a booted game through Main as a runner does: Commands with their settled answer awaited, questions cleared, a
/// level teleport, a wait for the camera to rest. Shared by the bench's parts and other runners (the agent testers).
/// Watches the Bridge's Snapshots from construction to <see cref="Detach"/>.
/// </summary>
internal sealed class CoreDriver
{
    /// <summary>Seconds a Command gets for its settled Snapshot: a new Level's creation, a long travel played back.</summary>
    public const double CommandTimeout = 20;

    /// <summary>Wall-clock ms the main thread waits after a Command for the Core's whole answer (a travel takes a few).</summary>
    public const ulong CoreGraceMs = 40;

    /// <summary>The same for a level teleport, which builds a new Level.</summary>
    public const ulong LevelGraceMs = 1000;

    /// <summary>Frames from a Command to its answer when the Core answered within its grace (the Bridge's next poll).</summary>
    public const ulong AnswerFrames = 1;

    /// <summary>Message lines quoted when a part fails.</summary>
    public const int SaidLines = 4;

    /// <summary>Where a failure's text turns to the last lines said (<see cref="LastSaid"/>), which vary from run to run.</summary>
    public const string SaidHead = "; last said: ";

    /// <summary>Frames the camera must hold still to count as at rest.</summary>
    private const int RestFrames = 2;

    /// <summary>Frames a wait for rest takes at most (10 s at the fixed 60 fps).</summary>
    private const int MaxRestFrames = 600;

    /// <summary>Frames a Command waits for the death sequence to end (its 2 s stage is ~120), at most (10 s at the fixed 60 fps).</summary>
    private const int MaxStagingFrames = 600;

    /// <summary>Wizard mode's level teleport.</summary>
    private static readonly int LevelTeleport = KeyCodes.Ctrl('v');

    private readonly SceneTree _tree;
    private readonly Main _main;
    private readonly GameSession _game;
    private readonly CoreQuestion _questions = new();
    private ulong _sentFrame;
    private ulong _answerFrame;

    /// <summary>Starts watching <paramref name="main"/>'s Snapshots, for the frame each Command is answered on.</summary>
    public CoreDriver(SceneTree tree, Main main, GameSession game)
    {
        _tree = tree;
        _main = main;
        _game = game;
        _main.Bridge.SnapshotReceived += OnSnapshot;
    }

    /// <summary>Runs just before every Command is sent (a sampler's hold, say); none by default.</summary>
    public Action? BeforeSend { get; set; }

    /// <summary>Who prints: the head of the driver's log lines ("bench perf d05-s1").</summary>
    public string Who { get; init; } = "bench";

    /// <summary>Commands whose answer came later than <see cref="AnswerFrames"/> frames after them.</summary>
    public int LateAnswers { get; private set; }

    /// <summary>The latest Snapshot.</summary>
    public Snapshot Snap => _game.Snap;

    /// <summary>Stops watching the Snapshots.</summary>
    public void Detach() => _main.Bridge.SnapshotReceived -= OnSnapshot;

    private void OnSnapshot(Snapshot s)
    {
        if (_answerFrame == 0)
            _answerFrame = Engine.GetProcessFrames();
    }

    /// <summary>The last <see cref="SaidLines"/> message lines, joined.</summary>
    public string LastSaid() => string.Join(" | ", _game.Said.TakeLast(SaidLines));

    /// <summary>A key through Main, as the player's.</summary>
    public Task Send(int key) => Command(() => _main.SendKey(key));

    /// <summary>The answer to the Core's open text question.</summary>
    public Task SendText(string text, ulong graceMs = CoreGraceMs) => Command(() => _main.Bridge.SendText(text), graceMs);

    /// <summary>
    /// Waits out the death sequence (Main drops keys while it plays, as it does a player's; one longer than
    /// <see cref="MaxStagingFrames"/> is stuck: the Core is fine, Main is not), sends, then holds the main thread <paramref name="graceMs"/> (no frame
    /// passes) so the Core has published its whole answer before the Bridge's next poll; then waits for the settled
    /// Snapshot, Main's playback of it included. None in <see cref="CommandTimeout"/> is a hang.
    /// <para>
    /// Determinism: every Command is answered on the same frame after it went, so the frames (and what moves in them)
    /// don't depend on how fast the Core was; and the Bridge, which merges a travel's last Step into its settled Snapshot
    /// only while both are queued, never polls between them. An answer later than that is counted in
    /// <see cref="LateAnswers"/>.
    /// </para>
    /// </summary>
    public async Task Command(Action send, ulong graceMs = CoreGraceMs)
    {
        for (int f = 0; _main.Staging(); f++)
        {
            if (f == MaxStagingFrames)
                throw new PartEnded(BenchOutcome.Stuck, BenchRunner.ExitStuck,
                    $"the death sequence still plays after {MaxStagingFrames} frames{SaidHead}{LastSaid()}");
            await NextFrame();
        }
        BeforeSend?.Invoke();
        _sentFrame = Engine.GetProcessFrames();
        _answerFrame = 0;
        send();
        OS.DelayMsec((int)graceMs);
        if (!await _game.NextSnap(CommandTimeout))
            throw new PartEnded(BenchOutcome.Hang, BenchRunner.ExitHang,
                $"no settled Snapshot in {CommandTimeout} s{SaidHead}{LastSaid()}");
        if (_answerFrame - _sentFrame > AnswerFrames)
        {
            LateAnswers++;
            GD.Print($"{Who}: the Core answered {_answerFrame - _sentFrame} frames after a Command, not {AnswerFrames}");
        }
    }

    /// <summary>Esc on every question until there is none; the same one <see cref="CoreQuestion.StuckAfter"/> times in a row ends the part.</summary>
    public async Task ClearQuestions()
    {
        while (CoreQuestion.Asking(Snap))
        {
            _questions.See(Snap);
            if (_questions.Stuck)
                throw new PartEnded(BenchOutcome.Stuck, BenchRunner.ExitStuck, $"'{_questions.Last}' came back {_questions.Repeats} times");
            await Send(KeyCodes.Esc);
        }
        Settled();
    }

    /// <summary>A Snapshot without a question: the next question starts a new count.</summary>
    public void Settled()
    {
        if (!CoreQuestion.Asking(Snap))
            _questions.See(Snap);
    }

    /// <summary>
    /// <c>^V</c> to <paramref name="level"/> (a special Level's name as the "?" menu lists it) or else
    /// <paramref name="depth"/>; unreachable when the Core asks nothing or the Hero lands off dnum
    /// <paramref name="dnum"/> depth <paramref name="depth"/>. Nothing to do when she is there already.
    /// </summary>
    public async Task Teleport(int dnum, int depth, string? level)
    {
        if (Snap.Dnum == dnum && Snap.Depth == depth)
            return;
        await Send(LevelTeleport);
        if (Snap.TextInput == null)
            throw Unreachable("^V asked no level");
        string answer = level ?? depth.ToString();
        await SendText(answer, LevelGraceMs);
        await ClearQuestions(); // a name the dungeon doesn't have is asked again: Esc cancels the teleport
        if (Snap.Dnum != dnum || Snap.Depth != depth)
            throw Unreachable($"^V {answer} left the Hero on dnum {Snap.Dnum} depth {Snap.Depth}");
    }

    /// <summary>
    /// Waits until the camera has held still <see cref="RestFrames"/> frames with nothing slowed (a hit-stop's timer runs on
    /// unscaled time, so a Command mustn't freeze over one), at most <see cref="MaxRestFrames"/>.
    /// </summary>
    public async Task Rest()
    {
        var cam = _main.Cam;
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

    /// <summary>The next process frame.</summary>
    public SignalAwaiter NextFrame() => _tree.ToSignal(_tree, SceneTree.SignalName.ProcessFrame);

    private PartEnded Unreachable(string why) =>
        new(BenchOutcome.Unreachable, BenchRunner.ExitUnreachable, $"{why}{SaidHead}{LastSaid()}");
}
