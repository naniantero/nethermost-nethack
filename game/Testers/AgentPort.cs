using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.Json.Nodes;
using System.Threading.Tasks;
using Godot;
using NetHack3D.Core;
using NetHack3D.Core.Testers;
using NetHack3D.Tests;

namespace NetHack3D.Testers;

/// <summary>
/// The agent testers' debug port: line-delimited JSON on 127.0.0.1. Reads the HUD as text (<see cref="HudWalker"/>) and
/// turns requests into synthetic input (never the real mouse or keyboard, never a Command for the tester).
/// </summary>
public sealed class AgentPort(SceneTree tree, TestContext ctx, GameSession game, AgentPort.Device device, string dir)
{
    public enum Device { Deck, Desktop, Phone }

    /// <summary>How long an answer waits for the screen to settle before it answers <c>stable:false</c>.</summary>
    public const double StableLimit = 5;

    /// <summary>A Snapshot this recent means the Core may still be answering.</summary>
    private const double SnapQuiet = 0.25;

    /// <summary>A menu's fade-in: no screen is read sooner after an input.</summary>
    private const double AfterInput = 0.2;

    /// <summary>A screenshot no wider than this (pixels).</summary>
    private const int ShotWidth = 1280;

    /// <summary>How long the stick is pushed when a press names no hold (seconds), and the shortest and longest hold.</summary>
    private const double StickHold = 0.3, StickHoldMin = 0.05, StickHoldMax = 3;

    /// <summary>One zoom press, each device's way, moves the camera's distance about this factor: the right stick held
    /// <see cref="ZoomStickHold"/>, <see cref="ZoomWheelNotches"/> wheel notches, two fingers pinched from
    /// <see cref="PinchSpread"/> points apart by this factor.</summary>
    private const float ZoomStep = Main.WheelZoomStep * Main.WheelZoomStep;
    private const int ZoomWheelNotches = 2; // WheelZoomStep²: ZoomStep
    private static readonly double ZoomStickHold = Math.Log(ZoomStep) / Main.StickZoomRate; // s
    private const float PinchSpread = 120; // points

    /// <summary>How long a trigger pressed with no hold and no stick stays down (seconds): two frames, as a button's tap.</summary>
    private const double TriggerTap = 2.0 / 60;

    private static readonly Dictionary<string, JoyButton> Buttons = new()
    {
        ["A"] = JoyButton.A, ["B"] = JoyButton.B, ["X"] = JoyButton.X, ["Y"] = JoyButton.Y,
        ["Start"] = JoyButton.Start, ["Back"] = JoyButton.Back, ["LB"] = JoyButton.LeftShoulder,
        ["RB"] = JoyButton.RightShoulder, ["Up"] = JoyButton.DpadUp, ["Down"] = JoyButton.DpadDown,
        ["Left"] = JoyButton.DpadLeft, ["Right"] = JoyButton.DpadRight,
    };

    private static readonly Dictionary<string, JoyAxis> Triggers = new() { ["LT"] = JoyAxis.TriggerLeft, ["RT"] = JoyAxis.TriggerRight };

    private readonly HudWalker _walker = new();
    private IReadOnlyDictionary<int, HudTarget> _ids = new Dictionary<int, HudTarget>();
    private ulong _lastSnapMs;
    private int _shots;
    private TcpServer? _server;
    private readonly List<(StreamPeerTcp Peer, StringBuilder Buffer)> _peers = new();
    private bool _busy;

    /// <summary>The runner's end record (null while the scenario runs), sent with every answer.</summary>
    public Func<JsonObject?>? Ended { get; set; }

    /// <summary>Called once an answer has gone out (the runner counts down to quitting after the end).</summary>
    public Action? Answered { get; set; }

    private bool _hooked;

    private void Hook()
    {
        if (_hooked) return;
        _hooked = true;
        _lastSnapMs = Time.GetTicksMsec();
        game.Main.Bridge.SnapshotReceived += OnSnapshot;
    }

    private void OnSnapshot(Snapshot s) => _lastSnapMs = Time.GetTicksMsec();

    /// <summary>Does one request and answers it; every answer carries <c>ended</c>.</summary>
    public async Task<JsonObject> Handle(JsonObject request)
    {
        Hook();
        JsonObject answer;
        try { answer = await Do(request); }
        catch (Exception e) when (e is not OutOfMemoryException)
        {
            answer = new JsonObject { ["ok"] = false, ["error"] = $"{e.GetType().Name}: {e.Message}" };
            GD.PrintErr($"AgentPort: {request.ToJsonString()} failed: {e}"); // into godot.log, for the run's triage
        }
        answer["ended"] = Ended?.Invoke()?.DeepClone();
        return answer;
    }

    private async Task<JsonObject> Do(JsonObject r)
    {
        string op = r["op"]?.GetValue<string>() ?? "";
        switch (op)
        {
            case "screen":
                return await Screen(Time.GetTicksMsec());
            case "look":
                return Look();
            case "state":
                return State();
            case "press":
            {
                if (AgentKeys.TooMany(k => r[k] != null)) return Refuse(AgentKeys.OnePress);
                ulong at = Time.GetTicksMsec();
                if (r["key"]?.GetValue<string>() is string key)
                {
                    if (AgentKeys.Parse(key) is not KeySpec k) return Refuse($"There is no key called \"{key}\".");
                    await Key(k);
                }
                else if (r["zoom"]?.GetValue<string>() is string zoom)
                {
                    if (AgentKeys.Zoom(zoom) is not int dir) return Refuse($"Zoom \"out\" or \"in\", not \"{zoom}\".");
                    await Zoom(dir);
                }
                else if (r["pad"] != null || r["stick"] != null)
                {
                    string? pad = r["pad"]?.GetValue<string>(), stick = r["stick"]?.GetValue<string>();
                    double? hold = r["hold"]?.GetValue<double>();
                    JoyButton? button = pad != null && Buttons.TryGetValue(pad, out var b) ? b : null;
                    JoyAxis? trigger = pad != null && Triggers.TryGetValue(pad, out var t) ? t : null;
                    if (pad != null && button == null && trigger == null) return Refuse($"There is no button called \"{pad}\".");
                    (float X, float Y) push = (0, 0);
                    if (stick != null)
                    {
                        if (AgentKeys.Stick(stick) is not var (x, y)) return Refuse($"The stick can't push \"{stick}\": use N, NE, E, SE, S, SW, W or NW.");
                        push = (x, y);
                    }
                    if (button is JoyButton tap && stick == null && hold == null) await ctx.Pad(tap);
                    else
                        await ctx.PadHold(Math.Clamp(hold ?? (stick != null ? StickHold : TriggerTap), StickHoldMin, StickHoldMax),
                            button, trigger, push.X, push.Y);
                }
                else return Refuse("press needs a key, a pad button, a stick direction or a zoom.");
                return await Screen(at);
            }
            case "type":
            {
                ulong at = Time.GetTicksMsec();
                foreach (char c in r["text"]?.GetValue<string>() ?? "")
                    if (AgentKeys.Parse(c.ToString()) is KeySpec k) await Key(k);
                return await Screen(at);
            }
            case "tap":
            {
                int id = r["id"]?.GetValue<int>() ?? 0;
                // Ids are the last screen's, and never reused: an old one taps nothing.
                if (!_ids.TryGetValue(id, out var target) || !target.OnScreen(game.Main.Ring))
                {
                    var fresh = await Screen(Time.GetTicksMsec());
                    fresh["ok"] = false;
                    fresh["error"] = $"#{id} is no longer on screen";
                    return fresh;
                }
                ulong at = Time.GetTicksMsec();
                await Tap(target.At);
                return await Screen(at);
            }
            case "tap_tile":
            {
                if (Covering() is string view) return Refuse($"{view} covers the ground: close it first.");
                var hero = game.Snap.Hero;
                var w = LevelView.TileCentre(hero.X + (r["dx"]?.GetValue<int>() ?? 0), hero.Y + (r["dy"]?.GetValue<int>() ?? 0));
                if (game.Main.Cam.IsPositionBehind(w)) return Refuse("That spot isn't on screen.");
                var at2 = game.Main.Cam.UnprojectPosition(w);
                if (!new Rect2(Vector2.Zero, ctx.Root.GetVisibleRect().Size).HasPoint(at2)) return Refuse("That spot isn't on screen.");
                ulong at = Time.GetTicksMsec();
                await Tap(at2);
                return await Screen(at);
            }
            default:
                return Refuse($"Unknown op \"{op}\".");
        }
    }

    /// <summary>The view over the 3D one, which a tap on the ground would click instead (issue 91), or null.</summary>
    private string? Covering()
    {
        var m = game.Main;
        return m.MapScreen.IsOpen() ? "The Map"
            : m.Hub.IsOpen() ? "The Hub"
            : m.Items.IsOpen() || m.Spells.IsOpen() || m.Sheet.IsOpen() ? "A Hub view"
            : m.Favs.IsOpen() ? "Favourites"
            : m.History.IsOpen() ? "The message history"
            : m.MainMenu.IsOpen() || m.Settings.IsOpen() ? "The Main menu"
            : null;
    }

    private static JsonObject Refuse(string why) => new() { ["ok"] = false, ["error"] = why };

    private JsonObject State()
    {
        var s = game.Snap;
        return new JsonObject
        {
            ["ok"] = true,
            ["alive"] = Ended?.Invoke() == null,
            ["depth"] = s.Depth,
            ["turn"] = StatusLine.Turn(s),
        };
    }

    /// <summary>Waits for the screen to settle (or <see cref="StableLimit"/>), then reads it.</summary>
    private async Task<JsonObject> Screen(ulong inputMs)
    {
        bool stable = await WaitStable(inputMs);
        var (text, ids) = _walker.Walk(ctx.Root, game.Snap);
        _ids = ids;
        return new JsonObject { ["ok"] = true, ["screen"] = text, ["stable"] = stable };
    }

    private async Task<bool> WaitStable(ulong inputMs)
    {
        ulong end = Time.GetTicksMsec() + (ulong)(StableLimit * 1000);
        var lastCam = game.Main.Cam.GlobalTransform;
        int still = 0;
        while (Time.GetTicksMsec() < end)
        {
            await ctx.WaitFrame();
            var cam = game.Main.Cam.GlobalTransform;
            still = cam.IsEqualApprox(lastCam) ? still + 1 : 0;
            lastCam = cam;
            ulong now = Time.GetTicksMsec();
            if (now - _lastSnapMs >= SnapQuiet * 1000 && now - inputMs >= AfterInput * 1000 && still >= 2
                && !game.Main.Awaiting() && !game.Main.IsStepping() && Engine.TimeScale == 1.0)
                return true;
        }
        return false;
    }

    private Task Key(KeySpec k)
    {
        Key code = k.Named != null ? OS.FindKeycodeFromString(k.Named) : (Key)char.ToUpperInvariant(k.Char);
        return ctx.Key(code, k.Ctrl || k.Meta ? '\0' : k.Char, k.Ctrl, k.Shift, k.Meta);
    }

    /// <summary>
    /// One zoom step on the map, the device's way (`dir` +1 pulls the camera back, -1 brings it in): the right stick on
    /// the deck, the mouse wheel on the desktop, two fingers pinched on the phone (<see cref="ZoomStep"/>).
    /// </summary>
    private async Task Zoom(int dir)
    {
        var mid = ctx.Root.GetVisibleRect().Size * new Vector2(0.5f, 0.3f); // over the map, clear of the HUD's edges
        switch (device)
        {
            case Device.Deck:
                await ctx.RightStick(dir, ZoomStickHold);
                break;
            case Device.Desktop:
                await ctx.Wheel(mid, down: dir > 0, ZoomWheelNotches);
                break;
            case Device.Phone:
                float near = PinchSpread / ZoomStep; // fingers together pull back
                await ctx.Pinch(mid, dir > 0 ? PinchSpread : near, dir > 0 ? near : PinchSpread);
                break;
        }
    }

    /// <summary>A click on desktop and deck, a finger's tap (touch, emulated to a click by Godot) on the phone.</summary>
    private async Task Tap(Vector2 at)
    {
        if (device != Device.Phone)
        {
            await ctx.Click(at);
            return;
        }
        Input.ParseInputEvent(new InputEventScreenTouch { Index = 0, Position = at, Pressed = true });
        await ctx.WaitFrame();
        await ctx.WaitFrame();
        Input.ParseInputEvent(new InputEventScreenTouch { Index = 0, Position = at, Pressed = false });
        await ctx.WaitFrame();
    }

    private JsonObject Look()
    {
        var shots = Path.Combine(dir, "screens");
        Directory.CreateDirectory(shots);
        var img = ctx.Root.GetTexture().GetImage();
        if (img.GetWidth() > ShotWidth)
            img.Resize(ShotWidth, img.GetHeight() * ShotWidth / img.GetWidth(), Image.Interpolation.Bilinear);
        var path = Path.Combine(shots, $"{++_shots:000}.png");
        var err = img.SavePng(path);
        return err == Error.Ok ? new JsonObject { ["ok"] = true, ["path"] = path } : Refuse($"The screenshot didn't save ({err}).");
    }

    /// <summary>Opens the port on 127.0.0.1 (0: any free port, see <see cref="LocalPort"/>); requests are read each frame and answered one at a time.</summary>
    public void Listen(int port)
    {
        Hook();
        _server = new TcpServer();
        var err = _server.Listen((ushort)port, "127.0.0.1");
        if (err != Error.Ok)
        {
            _server = null;
            throw new IOException($"agent port {port}: {err}");
        }
        tree.ProcessFrame += Poll;
    }

    /// <summary>The port <see cref="Listen"/> opened.</summary>
    public int LocalPort => _server?.GetLocalPort() ?? 0;

    /// <summary>Closes the port and lets go of the game's Snapshots.</summary>
    public void Stop()
    {
        if (_hooked && GodotObject.IsInstanceValid(game.Main)) game.Main.Bridge.SnapshotReceived -= OnSnapshot;
        _hooked = false;
        tree.ProcessFrame -= Poll;
        foreach (var (peer, _) in _peers) peer.DisconnectFromHost();
        _peers.Clear();
        _server?.Stop();
        _server = null;
    }

    private void Poll()
    {
        while (_server != null && _server.IsConnectionAvailable())
            _peers.Add((_server.TakeConnection(), new StringBuilder()));
        for (int i = _peers.Count - 1; i >= 0; i--)
        {
            var (peer, buf) = _peers[i];
            peer.Poll();
            var status = peer.GetStatus();
            if (status is StreamPeerTcp.Status.Error or StreamPeerTcp.Status.None)
            {
                _peers.RemoveAt(i);
                continue;
            }
            int n = peer.GetAvailableBytes();
            if (n > 0)
            {
                var got = peer.GetData(n);
                if ((Error)got[0].AsInt32() == Error.Ok) buf.Append(Encoding.UTF8.GetString(got[1].AsByteArray()));
            }
            if (_busy) continue;
            var text = buf.ToString();
            int nl = text.IndexOf('\n');
            if (nl < 0) continue;
            buf.Remove(0, nl + 1);
            _ = Serve(peer, text[..nl]);
        }
    }

    private async Task Serve(StreamPeerTcp peer, string line)
    {
        _busy = true;
        try
        {
            JsonObject answer;
            try { answer = JsonNode.Parse(line) is JsonObject req ? await Handle(req) : Refuse("Send one JSON object per line."); }
            catch (System.Text.Json.JsonException e) { answer = Refuse("Bad JSON: " + e.Message); }
            peer.PutData(Encoding.UTF8.GetBytes(answer.ToJsonString() + "\n"));
            Answered?.Invoke();
        }
        finally { _busy = false; }
    }
}
