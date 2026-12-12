using System.Text.Json.Nodes;

namespace NetHack3D.Testers;

/// <summary>A tester's diary: <c>&lt;run&gt;/&lt;id&gt;/diary.jsonl</c>, one note per line.</summary>
public static class Diary
{
    public static readonly string[] Kinds = { "odd", "confused", "clunky", "broken", "good" };

    /// <summary>Appends {at, turn, depth, kind, text, expected, screenshot, screen}; turn and depth from the game's state when it still answers.</summary>
    public static async Task Note(RunFolder run, string id, IPortClient? port, string kind, string text, string? expected,
        string? screenshot, string screen, DateTimeOffset at)
    {
        JsonNode? turn = null, depth = null;
        if (port != null)
        {
            try
            {
                var state = await port.Send(new JsonObject { ["op"] = "state" }, TimeSpan.FromSeconds(10));
                turn = state["turn"]?.DeepClone();
                depth = state["depth"]?.DeepClone();
            }
            catch (Exception e) when (e is IOException or System.Net.Sockets.SocketException or OperationCanceledException) { }
        }
        if (turn == null && run.Ended(id) is { } ended)
        {
            turn = ended["turn"]?.DeepClone();
            depth = ended["depth"]?.DeepClone();
        }
        var line = new JsonObject
        {
            ["at"] = at.ToString("o"),
            ["turn"] = turn,
            ["depth"] = depth,
            ["kind"] = kind,
            ["text"] = text,
            ["expected"] = expected,
            ["screenshot"] = screenshot,
            ["screen"] = screen,
        };
        Directory.CreateDirectory(run.ScenarioDir(id));
        await File.AppendAllTextAsync(Path.Combine(run.ScenarioDir(id), "diary.jsonl"), line.ToJsonString() + "\n");
    }
}
