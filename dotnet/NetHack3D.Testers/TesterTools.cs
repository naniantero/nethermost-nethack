using System.ComponentModel;
using System.Diagnostics;
using System.Text.Json.Nodes;
using ModelContextProtocol.Protocol;
using ModelContextProtocol.Server;
using NetHack3D.Core.Testers;

namespace NetHack3D.Testers;

/// <summary>What one server holds for its testers: the run, the games it launched, each tester's last screen.</summary>
public sealed class TesterSession
{
    /// <summary>Longer than the port's own 5 s wait for a stable screen.</summary>
    private static readonly TimeSpan AnswerLimit = TimeSpan.FromSeconds(30);

    private readonly Dictionary<string, string> _lastScreen = new();

    public RunFolder Run { get; }
    public GameLauncher Launcher { get; }
    public IReadOnlyDictionary<string, Persona> Personas { get; }
    public IReadOnlyList<TesterScenario> Scenarios { get; }

    public TesterSession(RunFolder run, GameLauncher launcher)
    {
        Run = run;
        Launcher = launcher;
        Personas = Testers.Personas.Load(run.PersonasDir);
        Scenarios = TesterScenarios.Parse(File.ReadAllText(run.Info.ScenariosPath));
    }

    public static TesterSession Open(RunFolder run) =>
        new(run, new GameLauncher(run, Process.Start, port => new PortClient(port)));

    public Persona PersonaOf(string tester) => Personas[Run.Scenario(tester).Persona];

    public TesterScenario ScenarioOf(string tester) => Scenarios.First(s => s.Id == tester);

    public string LastScreen(string tester) => _lastScreen.GetValueOrDefault(tester, "");

    /// <summary>Sends a request to the tester's game (launching it on first use) after checking the persona's input allows it.</summary>
    public async Task<string> Forward(string tester, string tool, JsonObject request)
    {
        if (Testers.Personas.Allows(PersonaOf(tester).Input, tool, request, LastScreen(tester)) is string refusal) return refusal;
        var (answer, ended) = await Ask(tester, request);
        return answer == null ? EndedText(ended!) : Render(tester, answer);
    }

    /// <summary>The game's answer, or null and the end record once the game is over or gone.</summary>
    public async Task<(JsonObject? Answer, JsonObject? Ended)> Ask(string tester, JsonObject request)
    {
        var launch = await Launcher.Ensure(tester);
        if (launch.Port == null) return (null, launch.Ended);
        try { return (await launch.Port.Send(request, AnswerLimit), null); }
        catch (Exception e) when (e is IOException or System.Net.Sockets.SocketException or OperationCanceledException)
        {
            // The game went away mid-call: what it left behind, or an error.
            return (null, GameLauncher.EndedWith(Run.Ended(tester)).Ended);
        }
    }

    private string Render(string tester, JsonObject answer)
    {
        var screen = answer["screen"]?.GetValue<string>();
        if (screen != null) _lastScreen[tester] = screen;
        var parts = new List<string>();
        if (answer["ok"]?.GetValue<bool>() == false) parts.Add(answer["error"]?.GetValue<string>() ?? "That didn't work.");
        if (screen != null) parts.Add(screen);
        if (answer["stable"]?.GetValue<bool>() == false) parts.Add("(The screen was still changing when this was read.)");
        if (answer["ended"] is JsonObject ended) parts.Add(EndedText(ended));
        return string.Join("\n\n", parts);
    }

    public static string EndedText(JsonObject ended)
    {
        string how = ended["outcome"]?.GetValue<string>() switch
        {
            ScenarioOutcome.Goal => "You reached your goal.",
            ScenarioOutcome.Died => "You died.",
            ScenarioOutcome.Stopped => "Time is up.",
            _ => "The game stopped unexpectedly.",
        };
        return $"The game has ended. {how} Write any last notes, then stop.\n{ended.ToJsonString()}";
    }
}

/// <summary>The tester agents' tools. Every tool takes <c>tester</c>, the scenario id the tester was given.</summary>
[McpServerToolType]
public sealed class TesterTools(TesterSession session)
{
    [McpServerTool(Name = "brief"), Description("Who you are: read this first.")]
    public string Brief([Description("Your tester id.")] string tester) => session.PersonaOf(tester).Brief;

    [McpServerTool(Name = "scenario"), Description("Where you are in the game and what you set out to do.")]
    public string Scenario([Description("Your tester id.")] string tester) => ScenarioText.For(session.ScenarioOf(tester));

    [McpServerTool(Name = "screen"), Description("Read what is on the screen now, as text. Items with #N can be tapped or clicked.")]
    public Task<string> Screen([Description("Your tester id.")] string tester) =>
        session.Forward(tester, "screen", new JsonObject { ["op"] = "screen" });

    [McpServerTool(Name = "look"), Description("Take a screenshot and look at it: use it when the words aren't enough, and before any note about how something looks.")]
    public async Task<CallToolResult> Look([Description("Your tester id.")] string tester)
    {
        var (answer, ended) = await session.Ask(tester, new JsonObject { ["op"] = "look" });
        if (answer?["path"]?.GetValue<string>() is not string path || !File.Exists(path))
            return Text(ended != null ? TesterSession.EndedText(ended) : "The screenshot didn't work.");
        return new CallToolResult
        {
            Content = new List<ContentBlock>
            {
                ImageContentBlock.FromBytes(await File.ReadAllBytesAsync(path), "image/png"),
                new TextContentBlock { Text = path },
            },
        };
    }

    [McpServerTool(Name = "press"), Description("Press one key (\"s\", \"S\", \"ctrl+d\", \"Esc\", \"Enter\", \"Tab\", \"Up\"…), one pad button (A, B, X, Y, Start, Back, LB, RB, LT, RT, Up, Down, Left, Right), push the stick (N, NE, E, SE, S, SW, W, NW) for a moment, or zoom the camera on the map (out: pull it back to see more; in: closer) your device's way. A key or a zoom goes alone; a pad button given with the stick is held down while the stick is pushed. A short push is a flick; a held stick (hold 1 or more) keeps going that way.")]
    public Task<string> Press(
        [Description("Your tester id.")] string tester,
        [Description("A keyboard key.")] string? key = null,
        [Description("A controller button.")] string? pad = null,
        [Description("A stick direction.")] string? stick = null,
        [Description("Seconds to hold the stick, or the pad button when there is no stick (default: the stick 0.3, a button a tap); not for a key or a zoom.")] double? hold = null,
        [Description("Zoom the camera on the map one step: \"out\" or \"in\" (the right stick on the pad, the mouse wheel on keys, a two-finger pinch on the phone).")] string? zoom = null)
    {
        var req = new JsonObject { ["op"] = "press" };
        if (key != null) req["key"] = key;
        if (pad != null) req["pad"] = pad;
        if (stick != null) req["stick"] = stick;
        if (hold != null) req["hold"] = hold;
        if (zoom != null) req["zoom"] = zoom;
        return session.Forward(tester, "press", req);
    }

    [McpServerTool(Name = "type"), Description("Type text, a character at a time. Text only: for Ctrl or Alt keys use press (\"ctrl+d\").")]
    public Task<string> Type([Description("Your tester id.")] string tester, [Description("The text.")] string text) =>
        session.Forward(tester, "type", new JsonObject { ["op"] = "type", ["text"] = text });

    [McpServerTool(Name = "tap"), Description("Tap or click the item #id from the last screen.")]
    public Task<string> Tap([Description("Your tester id.")] string tester, [Description("The number after # on the screen.")] int id) =>
        session.Forward(tester, "tap", new JsonObject { ["op"] = "tap", ["id"] = id });

    [McpServerTool(Name = "tap_tile"), Description("Tap the ground dx steps east (negative: west) and dy steps south (negative: north) of you, in the 3D view: refused while the Map, the Hub, a Hub view or the Main menu covers it.")]
    public Task<string> TapTile([Description("Your tester id.")] string tester, int dx, int dy) =>
        session.Forward(tester, "tap_tile", new JsonObject { ["op"] = "tap_tile", ["dx"] = dx, ["dy"] = dy });

    [McpServerTool(Name = "note"), Description("Write one diary note: one thing per note, in your own words.")]
    public async Task<string> Note(
        [Description("Your tester id.")] string tester,
        [Description("odd, confused, clunky, broken or good.")] string kind,
        [Description("What happened, in your own words.")] string text,
        [Description("What you wanted or expected instead.")] string? expected = null,
        [Description("Take a screenshot with the note.")] bool screenshot = false)
    {
        if (!Diary.Kinds.Contains(kind)) return $"kind must be one of: {string.Join(", ", Diary.Kinds)}.";
        string? shot = null;
        if (screenshot)
        {
            var (answer, _) = await session.Ask(tester, new JsonObject { ["op"] = "look" });
            shot = answer?["path"]?.GetValue<string>();
        }
        var launch = await session.Launcher.Ensure(tester);
        await Diary.Note(session.Run, tester, launch.Port, kind, text, expected, shot, session.LastScreen(tester), DateTimeOffset.Now);
        return "Noted.";
    }

    private static CallToolResult Text(string text) => new() { Content = new List<ContentBlock> { new TextContentBlock { Text = text } } };
}
