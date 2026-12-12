using System.Text.Json.Nodes;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using NetHack3D.Testers;

// The agent testers' MCP server (stdio), or with --probe <id> a one-off look at a scenario from the shell.
var repo = FindRepo();
var run = RunFolder.Locate(repo);
var session = TesterSession.Open(run);

if (args.Length >= 2 && args[0] == "--probe")
    return await Probe(session, args[1]);

var builder = Host.CreateApplicationBuilder(Array.Empty<string>());
builder.Logging.ClearProviders();
builder.Logging.AddConsole(o => o.LogToStandardErrorThreshold = LogLevel.Trace); // stdout is the MCP channel
builder.Services.AddSingleton(session);
builder.Services.AddMcpServer().WithStdioServerTransport().WithTools<TesterTools>();
var app = builder.Build();
app.Services.GetRequiredService<IHostApplicationLifetime>().ApplicationStopping.Register(session.Launcher.StopStarted);
await app.RunAsync();
session.Launcher.StopStarted(); // stdin closed: the games this server started go too
return 0;

static async Task<int> Probe(TesterSession session, string id)
{
    var tools = new TesterTools(session);
    Console.WriteLine("== brief\n" + tools.Brief(id));
    Console.WriteLine("\n== scenario\n" + tools.Scenario(id));
    Console.WriteLine("\n== screen\n" + await tools.Screen(id));
    Console.WriteLine("\n== screen after i\n" + await Raw(session, id, new JsonObject { ["op"] = "press", ["key"] = "i" }));
    await Raw(session, id, new JsonObject { ["op"] = "press", ["key"] = "Esc" });
    var look = await session.Ask(id, new JsonObject { ["op"] = "look" });
    Console.WriteLine("\n== look\n" + (look.Answer?["path"]?.GetValue<string>() ?? "(none)"));
    return 0; // the game keeps running: `scripts/agent-testers.sh down` stops it
}

// The probe drives with keys whatever the persona's input, to look at the screens.
static async Task<string> Raw(TesterSession session, string id, JsonObject request)
{
    var (answer, ended) = await session.Ask(id, request);
    return answer?["screen"]?.GetValue<string>() ?? TesterSession.EndedText(ended!);
}

static string FindRepo()
{
    foreach (var start in new[] { Directory.GetCurrentDirectory(), AppContext.BaseDirectory })
    {
        for (var d = new DirectoryInfo(start); d != null; d = d.Parent)
            if (File.Exists(Path.Combine(d.FullName, "NetHack3D.sln"))) return d.FullName;
    }
    throw new DirectoryNotFoundException("NetHack3D.sln not found above the working folder or the server");
}
