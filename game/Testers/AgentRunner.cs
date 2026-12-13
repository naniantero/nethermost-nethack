using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Threading.Tasks;
using Godot;
using NetHack3D.Bench;
using NetHack3D.Bridge;
using NetHack3D.Core;
using NetHack3D.Core.Bench;
using NetHack3D.Core.Testers;
using NetHack3D.Tests;

namespace NetHack3D.Testers;

/// <summary>
/// One agent tester's game (spec docs/superpowers/specs/2026-12-11-agent-testers-design.md §1, §3): boots the scenario's
/// seeded wizard-mode game at the persona's device size, sets it up out of sight (kit, Level), opens the agent port, and
/// ends the scenario at its goal, on death or at its time limit.
/// <code>godot-mono [--rendering-method mobile] --path game -s res://Testers/AgentRunner.cs -- agent --scenarios &lt;abs json&gt;
///   --scenario &lt;id&gt; --device &lt;deck|desktop|phone&gt; --port &lt;n&gt; --dir &lt;abs scenario dir&gt;</code>
/// </summary>
public partial class AgentRunner : SceneTree
{
    private const string ModeName = "agent";

    /// <summary>After the end, the runner waits for the tester's next call (it reads the end), then this long before quitting.</summary>
    private const double QuitAfterAnswer = 30;

    /// <summary>The longest the runner stays up once the scenario has ended.</summary>
    private const double QuitAtMost = 120;

    /// <summary>The messages kept with the end record.</summary>
    private const int LastMessages = 8;

    private static readonly JsonSerializerOptions Json = new() { PropertyNamingPolicy = JsonNamingPolicy.CamelCase, WriteIndented = true };

    private TesterScenario _scenario = null!;
    private string _dir = "";
    private StreamWriter? _log;
    private GameSession? _game;
    private Main _main = null!;
    private readonly LetterCardTally _tally = new();
    private int _startDepth, _startTurn;

    /// <summary>Said lines from the setup (the wish, the teleport): never shown to the tester.</summary>
    private int _setupSaid;

    private ulong _startMs;
    private JsonObject? _ended;
    private bool _setupDone;
    private bool _phone;

    /// <summary>The hint card last logged ("" for none): which cards the tester was shown, and how each went.</summary>
    private string _hintLogged = "";

    /// <summary>When the last answer after the end went out; 0 before the end or with no answer since.</summary>
    private ulong _answeredAfterEnd;

    public override void _Initialize() => Callable.From(RunAsync).CallDeferred();

    private async void RunAsync()
    {
        var args = OS.GetCmdlineUserArgs();
        string? Arg(string name) => Array.IndexOf(args, name) is var i and >= 0 && i + 1 < args.Length ? args[i + 1] : null;
        string? scenarios = Arg("--scenarios"), id = Arg("--scenario"), device = Arg("--device"), dir = Arg("--dir");
        if (args.FirstOrDefault() != ModeName || scenarios == null || id == null || dir == null
            || !int.TryParse(Arg("--port"), out int port) || ParseDevice(device) is not AgentPort.Device dev)
        {
            GD.PrintErr($"Usage: -- {ModeName} --scenarios <abs json> --scenario <id> --device <deck|desktop|phone> --port <n> --dir <abs dir>");
            Quit(BenchRunner.ExitUsage);
            return;
        }
        var ctx = new TestContext(this);
        int code;
        try { code = await Run(ctx, scenarios, id, dev, port, dir); }
        catch (Exception e) when (e is not OutOfMemoryException)
        {
            Log($"failed: {e}");
            End(ScenarioOutcome.Error, e.Message);
            code = BenchRunner.ExitError;
        }
        await TearDown(ctx, code);
        Quit(code);
    }

    private static AgentPort.Device? ParseDevice(string? d) => d switch
    {
        "deck" => AgentPort.Device.Deck,
        "desktop" => AgentPort.Device.Desktop,
        "phone" => AgentPort.Device.Phone,
        _ => null,
    };

    private async Task<int> Run(TestContext ctx, string scenariosPath, string id, AgentPort.Device device, int port, string dir)
    {
        _dir = dir;
        Directory.CreateDirectory(dir);
        _log = new StreamWriter(Path.Combine(dir, "setup.log"), append: true) { AutoFlush = true };
        var found = TesterScenarios.Parse(File.ReadAllText(scenariosPath)).FirstOrDefault(s => s.Id == id);
        if (found == null)
        {
            Log($"no scenario '{id}' in {scenariosPath}");
            End(ScenarioOutcome.Error, $"no scenario '{id}'");
            return BenchRunner.ExitUsage;
        }
        _scenario = found;
        _phone = device == AgentPort.Device.Phone;

        BenchRunner.QuietWindow();
        var size = device switch
        {
            AgentPort.Device.Phone => TestContext.PhoneSize,
            AgentPort.Device.Desktop => TestContext.WideSize,
            _ => TestContext.DefaultSize,
        };
        DisplayServer.WindowSetSize(size);
        if (_phone)
        {
            HudButton.KeysShown = false;
            WindowFit.MobileForTests = true; // the phone's camera distance and folding Here panel, not a desktop's at phone size
            WindowFit.InsetsForTests = TestContext.PhoneInsets;
        }
        HudButton.NoteDevice(device == AgentPort.Device.Deck
            ? new InputEventJoypadButton { ButtonIndex = JoyButton.A, Pressed = true }
            : new InputEventKey { Keycode = Key.Shift, Pressed = true });

        // A fresh hints file: hints on, as for a new player.
        Main.HintsDefault = ctx.RunFile("agent_hints_" + id);
        File.Delete(ProjectSettings.GlobalizePath(Main.HintsDefault));
        Main.BrightnessDefault = ctx.RunFile("agent_display_" + id); // Normal, as for a new player
        File.Delete(ProjectSettings.GlobalizePath(Main.BrightnessDefault));
        Main.LevelInfoDefault = ctx.RunFile("agent_level_info_" + id); // every tile, as for a new player
        File.Delete(ProjectSettings.GlobalizePath(Main.LevelInfoDefault));

        try
        {
            _game = await ctx.Boot(ctx.Rt("agent/" + id), size, m =>
            {
                m.Seed = _scenario.Seed;
                m.DebugMode = true; // for the setup's ^W and ^V only: EndDebug below
                m.Character = _scenario.Character;
            }) ?? throw new PartEnded(BenchOutcome.Hang, BenchRunner.ExitHang, "the Core gave no first Snapshot");
            _main = _game.Main;
            var driver = new CoreDriver(this, _main, _game) { Who = "agent " + id };
            try { await Setup(driver); }
            finally { driver.Detach(); }
        }
        catch (PartEnded e)
        {
            Log($"setup: {e.Outcome}: {e.Message}");
            End(ScenarioOutcome.Error, e.Message);
            return e.ExitCode;
        }

        // From here an ordinary game: no "Die?", no wizard questions, commands or end-of-game "debug mode" lines.
        _main.Bridge.EndDebug();
        _main.Messages.Clear(); // no setup messages, no "wish"
        _main.RestartHints(); // the setup's own Snapshots met the welcome card at the start, before the teleport
        _startDepth = _game.Snap.Depth;
        _startTurn = StatusLine.Turn(_game.Snap);
        _main.Level.CardTally = _tally;
        _tally.FirstSeen += OnFirstCard;
        _startMs = Time.GetTicksMsec();
        _setupSaid = _game.Said.Count;
        _main.Bridge.SnapshotReceived += OnSnapshot;
        _main.Bridge.GameEnded += OnGameEnded;
        _setupDone = true;
        LogHint();
        Log($"setup done, wizard mode off: dnum {_game.Snap.Dnum} depth {_startDepth}, turn {_startTurn}, HP {_game.Snap.Hp}/{_game.Snap.HpMax}");

        var agentPort = new AgentPort(this, ctx, _game, device, dir) { Ended = () => _ended, Answered = OnAnswered };
        try
        {
            agentPort.Listen(port);
            Log($"listening on 127.0.0.1:{port}");
            await Play(ctx);
        }
        finally
        {
            agentPort.Stop();
            _main.Bridge.SnapshotReceived -= OnSnapshot;
            _main.Bridge.GameEnded -= OnGameEnded;
            _tally.FirstSeen -= OnFirstCard;
        }
        Log("quitting");
        return BenchRunner.ExitOk;
    }

    /// <summary>Runs until the end, then until <see cref="QuitAfterAnswer"/> after the last answer (or <see cref="QuitAtMost"/>).</summary>
    private async Task Play(TestContext ctx)
    {
        ulong endedAt = 0;
        while (true)
        {
            await ctx.WaitFrame();
            if (_phone) WindowFit.KeyboardForTests = _main.TextInput.IsOpen() ? TestContext.PhoneKeyboard : null;
            if (_ended == null && Time.GetTicksMsec() - _startMs > (ulong)_scenario.MaxMinutes * 60_000)
                End(ScenarioOutcome.Stopped, $"the {_scenario.MaxMinutes}-minute limit");
            if (_ended == null) continue;
            ulong now = Time.GetTicksMsec();
            if (endedAt == 0) endedAt = now;
            if (_answeredAfterEnd != 0 && now - _answeredAfterEnd > QuitAfterAnswer * 1000) return;
            if (now - endedAt > QuitAtMost * 1000) return;
        }
    }

    /// <summary>Every answer after the end restarts the quit countdown: the tester may still look at its death.</summary>
    private void OnAnswered()
    {
        if (_ended != null) _answeredAfterEnd = Time.GetTicksMsec();
    }

    /// <summary>Frees the game and its runtime folder, as the bench does; not a hung Core's (it can't save).</summary>
    private async Task TearDown(TestContext ctx, int code)
    {
        if (code == BenchRunner.ExitHang || _game == null) return;
        await _game.End();
        Directory.SetCurrentDirectory(ProjectSettings.GlobalizePath("user://")); // the Core ran in the folder about to go
        ctx.RemoveRunPaths();
    }

    /// <summary>The kit by wish, then the Level by teleport, then a rest: all before the tester sees anything.</summary>
    private async Task Setup(CoreDriver driver)
    {
        await driver.ClearQuestions();
        foreach (var line in _scenario.Kit)
        {
            var before = driver.Snap.Invent.Select(i => i.Letter).ToHashSet();
            await driver.Send(KeyCodes.Ctrl('w'));
            await driver.SendText(line, CoreDriver.LevelGraceMs);
            await driver.ClearQuestions();
            Log($"wished: {line}");
            if (driver.Snap.Invent.FirstOrDefault(i => !before.Contains(i.Letter)) is { } got)
                await PutOn(driver, got);
            else
                Log("not worn: no new item (merged into a stack?)");
        }
        if (!DungeonBranches.Numbers.TryGetValue(_scenario.Branch, out int dnum))
            throw new PartEnded(BenchOutcome.Error, BenchRunner.ExitUsage, $"unknown branch {_scenario.Branch}");
        await driver.Teleport(dnum, _scenario.Depth, _scenario.Level);
        await driver.Rest();
        Log($"arrived: dnum {_game!.Snap.Dnum} depth {_game.Snap.Depth}");
    }

    /// <summary>
    /// A wished item lands in the pack; a real start wears its kit: armour is worn, an amulet put on, a weapon wielded,
    /// as the Items view's verb does (the Core's item question answered by Main). A ring isn't: the finger question is
    /// cancelled. Anything else stays in the pack.
    /// </summary>
    private async Task PutOn(CoreDriver driver, InventoryItem it)
    {
        if (ItemVerbs.ForItem(it).FirstOrDefault(e => e.Label is "Wear" or "Put on" or "Wield") is not { } verb) return;
        await driver.Command(() => _main.Run(verb));
        while (_main.Awaiting()) // Main's answer to the item question
            if (!await _game!.NextSnap(CoreDriver.CommandTimeout)) break;
        await driver.ClearQuestions();
        var now = driver.Snap.Invent.FirstOrDefault(i => i.Letter == it.Letter);
        Log(now != null && !string.IsNullOrEmpty(now.Slot) ? $"worn: {it.Name} ({now.Slot})" : $"not worn: {it.Name}{CoreDriver.SaidHead}{driver.LastSaid()}");
    }

    private void OnSnapshot(Snapshot s)
    {
        LogHint();
        if (s.HeroDied)
        {
            Died();
            return;
        }
        if (_ended == null && ScenarioGoal.Ended(_scenario.Goal, _startDepth, _startTurn, s.Depth, StatusLine.Turn(s)) is string goal)
            End(goal, null);
    }

    /// <summary>The Core's game is over (after its end questions); a death already ended the scenario at its Snapshot.</summary>
    private void OnGameEnded(int status) => Died();

    /// <summary>Ends with the death's own line ("You die...") as the cause, else the last line said.</summary>
    private void Died()
    {
        if (_ended != null) return;
        var said = PlayedSaid().ToList();
        End(ScenarioOutcome.Died, said.LastOrDefault(CoreQuestion.IsDeath) ?? said.LastOrDefault());
    }

    /// <summary>Records the end (once) and writes end.json and tally.json.</summary>
    private void End(string outcome, string? cause)
    {
        if (_ended != null) return;
        var s = _game?.Snap;
        _ended = new JsonObject
        {
            ["outcome"] = outcome,
            ["depth"] = s?.Depth,
            ["turn"] = s == null ? null : StatusLine.Turn(s),
            ["cause"] = cause,
            ["lastMessages"] = new JsonArray(PlayedSaid().Select(m => (JsonNode)m!).ToArray()),
        };
        if (_dir != "") File.WriteAllText(Path.Combine(_dir, "end.json"), _ended.ToJsonString(Json));
        WriteTally();
        Log($"ended: {_ended.ToJsonString()}");
    }

    /// <summary>tally.json is written on each new card, not only at the end: a game killed from outside keeps it.</summary>
    private void OnFirstCard(LetterCard card) => WriteTally();

    private void WriteTally()
    {
        if (_dir == "") return;
        var tally = new JsonArray(_tally.Cards.Select(c => (JsonNode)new JsonObject
        {
            ["glyph"] = c.Glyph, ["letter"] = c.Letter, ["name"] = NetHackBridgeClient.GlyphName(c.Glyph),
            ["count"] = c.Count, ["firstDepth"] = c.FirstDepth, ["firstTurn"] = c.FirstTurn,
        }).ToArray());
        File.WriteAllText(Path.Combine(_dir, "tally.json"), tally.ToJsonString(Json));
    }

    /// <summary>The last <see cref="LastMessages"/> lines said since the setup; none before it is done.</summary>
    private IEnumerable<string> PlayedSaid() =>
        !_setupDone ? Enumerable.Empty<string>() : _game!.Said.Skip(_setupSaid).TakeLast(LastMessages);

    /// <summary>Logs a hint card coming or going (the hints file is deleted at teardown, so this is its only record).</summary>
    private void LogHint()
    {
        string now = _main.Hints.NoteOpen() ? "(hints turned off)" : _main.Hints.ShownId();
        if (now == _hintLogged) return;
        Log(now == "" ? $"hint gone: {_hintLogged}" : $"hint: {now}");
        _hintLogged = now;
    }

    private void Log(string line)
    {
        GD.Print($"agent {_scenario?.Id}: {line}");
        _log?.WriteLine($"{DateTime.Now:HH:mm:ss} {line}");
    }
}
