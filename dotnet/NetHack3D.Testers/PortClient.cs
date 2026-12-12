using System.Net.Sockets;
using System.Text;
using System.Text.Json.Nodes;

namespace NetHack3D.Testers;

/// <summary>Talks to a scenario's agent port: one JSON line out, one JSON line back.</summary>
public interface IPortClient
{
    Task<JsonObject> Send(JsonObject request, TimeSpan timeout);
}

/// <summary>A TCP connection to 127.0.0.1:port per request, so a game that restarts or quits never leaves a stale socket.</summary>
public sealed class PortClient(int port) : IPortClient
{
    public async Task<JsonObject> Send(JsonObject request, TimeSpan timeout)
    {
        using var cts = new CancellationTokenSource(timeout);
        using var tcp = new TcpClient();
        await tcp.ConnectAsync("127.0.0.1", port, cts.Token);
        await using var stream = tcp.GetStream();
        var line = Encoding.UTF8.GetBytes(request.ToJsonString() + "\n");
        await stream.WriteAsync(line, cts.Token);
        using var reader = new StreamReader(stream, Encoding.UTF8);
        var answer = await reader.ReadLineAsync(cts.Token) ?? throw new IOException("the game closed the connection");
        return JsonNode.Parse(answer)?.AsObject() ?? throw new IOException("the game answered nothing");
    }
}
