using System;
using System.Threading.Tasks;
using Godot;
using Godot.Collections;
using NetHack3D.Bridge;
using NetHack3D.Core;

namespace NetHack3D.Tests;

/// <summary>
/// One test run's checks and the helpers every suite shares. Input reaches the game three ways, each with its meaning:
/// <list type="bullet">
/// <item><see cref="Key"/> and <see cref="Pad"/> (<c>Input.ParseInputEvent</c>): "the player pressed": queued, handled next
/// frame through Main's whole input routing.</item>
/// <item><c>Root.PushInput</c> (<see cref="Click"/>, <see cref="Hover"/>, <see cref="KeyEvent"/> pushed by hand): through the
/// viewport at once, for a check on the same frame.</item>
/// <item>Direct calls on a view or Main (<c>main.SendKey</c>, <c>Items.PickVerb</c>, a button's Pressed signal): view-unit
/// tests that skip input routing on purpose.</item>
/// </list>
/// </summary>
public sealed class TestContext
{
    /// <summary>The window size every suite starts from (<see cref="ResetShared"/>).</summary>
    public static readonly Vector2I DefaultSize = new(1280, 800);

    /// <summary>The wide window most HUD suites play at.</summary>
    public static readonly Vector2I WideSize = new(1600, 900);

    /// <summary>A phone's window in points (an iPhone 15 Pro, landscape).</summary>
    public static readonly Vector2I PhoneSize = new(852, 393);

    /// <summary>An iPhone 15 Pro's safe-area insets in landscape: the Dynamic Island's side and the home indicator.</summary>
    public static readonly SafeInsets PhoneInsets = new(59, 0, 59, 21);

    /// <summary>A stand-in for an iPhone's on-screen keyboard in landscape, its suggestion bar included (points).</summary>
    public const float PhoneKeyboard = 200;

    /// <summary>A caster for the suites that need spells (Main.Character).</summary>
    public const string Wizard = "role:Wizard,race:human,gender:male,align:neutral";

    /// <summary>After the first settled Snapshot: the HUD has laid out and the start's tweens have run.</summary>
    private const double StartSettle = 0.3;

    private readonly System.Collections.Generic.List<string> _runPaths = new();

    public SceneTree Tree { get; }
    public Window Root => Tree.Root;
    public int Fails { get; private set; }
    public int Passes { get; private set; }
    public int Skips { get; private set; }

    public TestContext(SceneTree tree)
    {
        Tree = tree;
    }

    public void Check(string name, bool ok, string detail = "")
    {
        GD.Print((ok ? "✅ " : "❌ ") + name + (detail.Length == 0 ? "" : $" ({detail})"));
        if (ok)
            Passes++;
        else
            Fails++;
    }

    /// <summary>A check this run could not reach (random map, Core state): printed and counted, so a smaller total says why.</summary>
    public void Skip(string name, string reason)
    {
        GD.Print($"⏭ {name}: {reason}");
        Skips++;
    }

    public async Task WaitFrame()
    {
        await Tree.ToSignal(Tree, SceneTree.SignalName.ProcessFrame);
    }

    /// <summary>Waits game time, or wall time with <paramref name="realTime"/> (a hit-stop's slowed Engine.TimeScale doesn't stretch it).</summary>
    public async Task WaitSeconds(double seconds, bool realTime = false)
    {
        await Tree.ToSignal(Tree.CreateTimer(seconds, true, false, realTime), SceneTreeTimer.SignalName.Timeout);
    }

    /// <summary>Four frames: a layout change, a resize or a panel's show/hide has gone through.</summary>
    public async Task Settle()
    {
        for (int i = 0; i < 4; i++)
            await WaitFrame();
    }

    /// <summary>
    /// The state one suite can leave behind for the next in <c>all</c>: the last input device, a hit-stop's time scale, the
    /// window size, a pad stick or trigger held. The runner calls it before each suite.
    /// </summary>
    public void ResetShared()
    {
        UseKeys();
        Engine.TimeScale = 1.0;
        Root.Size = DefaultSize;
        foreach (var axis in new[] { JoyAxis.LeftX, JoyAxis.LeftY, JoyAxis.RightX, JoyAxis.RightY, JoyAxis.TriggerLeft, JoyAxis.TriggerRight })
            Input.ParseInputEvent(new InputEventJoypadMotion { Axis = axis, AxisValue = 0 });
    }

    /// <summary>The HUD draws for keys (cursor frames, keycaps), as after a key press.</summary>
    public static void UseKeys() => HudButton.NoteDevice(new InputEventKey { Pressed = true, Keycode = Godot.Key.Shift });

    /// <summary>The HUD draws for the pad (its buttons on keycaps), as after a pad button press.</summary>
    public static void UsePad() => HudButton.NoteDevice(new InputEventJoypadButton { Pressed = true, ButtonIndex = JoyButton.A });

    /// <summary>The HUD draws for the pointer, as after a click.</summary>
    public static void UsePointer() => HudButton.NoteDevice(new InputEventMouseButton { Pressed = true, ButtonIndex = MouseButton.Left });

    /// <summary>
    /// A key press event; a letter key without <paramref name="ch"/>, Ctrl or Cmd types its lower-case letter. Pushed by hand
    /// where a suite needs it handled on this frame.
    /// </summary>
    public static InputEventKey KeyEvent(Key k, char ch = '\0', bool ctrl = false, bool shift = false, bool meta = false)
    {
        if (ch == '\0' && !ctrl && !meta && k >= Godot.Key.A && k <= Godot.Key.Z)
            ch = (char)('a' + (k - Godot.Key.A));
        return new InputEventKey { Keycode = k, Unicode = ch, Pressed = true, CtrlPressed = ctrl, ShiftPressed = shift, MetaPressed = meta };
    }

    /// <summary>The player presses and releases a key, then the game has 0.15 s to answer (a Core round trip).</summary>
    public async Task Key(Key k, char ch = '\0', bool ctrl = false, bool shift = false, bool meta = false)
    {
        Input.ParseInputEvent(KeyEvent(k, ch, ctrl, shift, meta));
        await WaitFrame();
        Input.ParseInputEvent(new InputEventKey { Keycode = k, Pressed = false, CtrlPressed = ctrl, ShiftPressed = shift, MetaPressed = meta });
        await WaitSeconds(0.15);
    }

    /// <summary>The player presses and releases each pad button in turn, two frames down and two up.</summary>
    public async Task Pad(params JoyButton[] buttons)
    {
        foreach (var b in buttons)
        {
            Input.ParseInputEvent(new InputEventJoypadButton { ButtonIndex = b, Pressed = true });
            await WaitFrame();
            await WaitFrame();
            Input.ParseInputEvent(new InputEventJoypadButton { ButtonIndex = b, Pressed = false });
            await WaitFrame();
            await WaitFrame();
        }
    }

    /// <summary>
    /// The player holds pad button <paramref name="button"/> (or the right or left trigger, <paramref name="trigger"/>)
    /// down while the left stick is pushed to (<paramref name="x"/>, <paramref name="y"/>), or still, for
    /// <paramref name="seconds"/> of real time; then lets go of the stick and the button.
    /// </summary>
    public async Task PadHold(double seconds, JoyButton? button = null, JoyAxis? trigger = null, float x = 0, float y = 0)
    {
        if (button is JoyButton b) Input.ParseInputEvent(new InputEventJoypadButton { ButtonIndex = b, Pressed = true });
        if (trigger is JoyAxis t) Input.ParseInputEvent(new InputEventJoypadMotion { Axis = t, AxisValue = 1 });
        Input.ParseInputEvent(new InputEventJoypadMotion { Axis = JoyAxis.LeftX, AxisValue = x });
        Input.ParseInputEvent(new InputEventJoypadMotion { Axis = JoyAxis.LeftY, AxisValue = y });
        await WaitSeconds(seconds, realTime: true);
        Input.ParseInputEvent(new InputEventJoypadMotion { Axis = JoyAxis.LeftX, AxisValue = 0 });
        Input.ParseInputEvent(new InputEventJoypadMotion { Axis = JoyAxis.LeftY, AxisValue = 0 });
        if (trigger is JoyAxis t2) Input.ParseInputEvent(new InputEventJoypadMotion { Axis = t2, AxisValue = 0 });
        if (button is JoyButton b2) Input.ParseInputEvent(new InputEventJoypadButton { ButtonIndex = b2, Pressed = false });
        await WaitFrame();
    }

    /// <summary>The right stick held at <paramref name="y"/> (down +1: the map's zoom pulls back) for <paramref name="seconds"/> of real time, then let go.</summary>
    public async Task RightStick(float y, double seconds)
    {
        Input.ParseInputEvent(new InputEventJoypadMotion { Axis = JoyAxis.RightY, AxisValue = y });
        await WaitSeconds(seconds, realTime: true);
        Input.ParseInputEvent(new InputEventJoypadMotion { Axis = JoyAxis.RightY, AxisValue = 0 });
        await WaitFrame();
    }

    /// <summary><paramref name="notches"/> notches of the mouse wheel at <paramref name="at"/>, down (pulls the map's camera back) or up, a frame each.</summary>
    public async Task Wheel(Vector2 at, bool down, int notches = 1)
    {
        var button = down ? MouseButton.WheelDown : MouseButton.WheelUp;
        for (int i = 0; i < notches; i++)
        {
            Root.PushInput(new InputEventMouseButton { ButtonIndex = button, Pressed = true, Position = at, GlobalPosition = at, Factor = 1 });
            Root.PushInput(new InputEventMouseButton { ButtonIndex = button, Pressed = false, Position = at, GlobalPosition = at, Factor = 1 });
            await WaitFrame();
        }
    }

    /// <summary>
    /// Two fingers down side by side round <paramref name="at"/>, <paramref name="from"/> points apart; the right one moves to
    /// <paramref name="to"/> apart (closer pulls the map's camera back), and both lift.
    /// </summary>
    public async Task Pinch(Vector2 at, float from, float to)
    {
        var left = at - new Vector2(from / 2, 0);
        Root.PushInput(new InputEventScreenTouch { Index = 0, Pressed = true, Position = left });
        Root.PushInput(new InputEventScreenTouch { Index = 1, Pressed = true, Position = left + new Vector2(from, 0) });
        await WaitFrame();
        Root.PushInput(new InputEventScreenDrag { Index = 1, Position = left + new Vector2(to, 0) });
        await WaitFrame();
        Root.PushInput(new InputEventScreenTouch { Index = 1, Pressed = false, Position = left + new Vector2(to, 0) });
        Root.PushInput(new InputEventScreenTouch { Index = 0, Pressed = false, Position = left });
        await WaitFrame();
    }

    /// <summary>The pointer moves to <paramref name="at"/>.</summary>
    public void Hover(Vector2 at) => Root.PushInput(new InputEventMouseMotion { Position = at, GlobalPosition = at });

    /// <summary>The pointer moves to <paramref name="at"/> and clicks there, a frame between each event.</summary>
    public async Task Click(Vector2 at, MouseButton button = MouseButton.Left)
    {
        Hover(at);
        await WaitFrame();
        var mask = button == MouseButton.Right ? MouseButtonMask.Right : MouseButtonMask.Left;
        Root.PushInput(new InputEventMouseButton { Position = at, GlobalPosition = at, ButtonIndex = button, Pressed = true, ButtonMask = mask });
        await WaitFrame();
        Root.PushInput(new InputEventMouseButton { Position = at, GlobalPosition = at, ButtonIndex = button, Pressed = false });
        await WaitFrame();
    }

    /// <summary>With HUB_SHOTS (or HUD_SHOTS) set to a folder and a window (not --headless), saves the screen there as name.png.</summary>
    public async Task Shot(string name)
    {
        string dir = OS.GetEnvironment("HUB_SHOTS");
        if (dir == "")
            dir = OS.GetEnvironment("HUD_SHOTS");
        if (dir == "")
            return;
        await WaitSeconds(0.4);
        Root.GetTexture().GetImage().SavePng($"{dir}/{name}.png");
    }

    /// <summary>
    /// A runtime folder of this run's own: <c>user://name_</c> plus $TEST_RT or the process id, so two sessions can run the
    /// same suite at once (a shared folder shares the Core's lock files and hangs). <see cref="RemoveRunPaths"/> clears it
    /// at the end; a killed run leaves it behind (set TEST_RT to a fixed tag to reuse one folder).
    /// </summary>
    public string Rt(string name) => Track($"user://{name}_{RunTag()}");

    /// <summary>A file of this run's own, as <see cref="Rt"/>: <c>user://name_tag.cfg</c>.</summary>
    public string RunFile(string name, string ext = ".cfg") => Track($"user://{name}_{RunTag()}{ext}");

    private static string RunTag() => OS.GetEnvironment("TEST_RT") is { Length: > 0 } tag ? tag : OS.GetProcessId().ToString();

    private string Track(string path)
    {
        if (!_runPaths.Contains(path))
            _runPaths.Add(path);
        return path;
    }

    /// <summary>Removes every folder and file <see cref="Rt"/> and <see cref="RunFile"/> handed out, saying which it could not;
    /// the runner calls it once every suite has freed its game.</summary>
    public void RemoveRunPaths()
    {
        foreach (var path in _runPaths)
        {
            WipeDir(path);
            DirAccess.RemoveAbsolute(path);
            if (DirAccess.DirExistsAbsolute(path) || Godot.FileAccess.FileExists(path))
                GD.PrintErr($"left behind: {ProjectSettings.GlobalizePath(path)}");
        }
        _runPaths.Clear();
    }

    /// <summary>
    /// Boots main.tscn with the real Core in <paramref name="rt"/> (wiped first) at <paramref name="size"/> and waits for its
    /// first settled Snapshot, then <see cref="StartSettle"/>. <paramref name="setup"/> sets Main's fields before it enters the
    /// tree; <paramref name="fresh"/> false keeps the folder as the last game left it (a restart restores its save). Null (the
    /// game freed) when the Core didn't start.
    /// </summary>
    public async Task<GameSession?> Boot(string rt, Vector2I size, Action<Main>? setup = null, bool fresh = true)
    {
        if (fresh)
            WipeDir(rt);
        Root.Size = size;
        var main = GD.Load<PackedScene>("res://main.tscn").Instantiate<Main>();
        main.RuntimeDir = rt;
        setup?.Invoke(main);
        Root.AddChild(main);
        var game = new GameSession(this, main);
        bool ok = await game.NextSnap();
        await WaitSeconds(StartSettle);
        if (ok)
            return game;
        await game.End();
        return null;
    }

    /// <summary><see cref="Boot"/>, checked as "<paramref name="suite"/>: Core starts".</summary>
    public async Task<GameSession?> StartGame(string suite, string rt, Vector2I size, Action<Main>? setup = null, bool fresh = true)
    {
        var game = await Boot(rt, size, setup, fresh);
        Check($"{suite}: Core starts", game != null);
        return game;
    }

    public static byte[] FilledBytes(byte value)
    {
        var arr = new byte[MapConstants.TileCount];
        System.Array.Fill(arr, value);
        return arr;
    }

    public static int[] FilledInts(int value)
    {
        var arr = new int[MapConstants.TileCount];
        System.Array.Fill(arr, value);
        return arr;
    }

    /// <summary>
    /// Stone with one room carved in: walls on the edge of <paramref name="x0"/>..<paramref name="x1"/> ×
    /// <paramref name="y0"/>..<paramref name="y1"/> (inclusive), floor inside, every room Tile flagged <paramref name="flags"/>
    /// (seen, in view and lit by default), every other Tile none.
    /// </summary>
    public static (byte[] Terrain, byte[] Flags) Room(int x0, int y0, int x1, int y1,
        TileFlags flags = TileFlags.Seen | TileFlags.CanSee | TileFlags.Lit)
    {
        var terrain = FilledBytes((byte)TerrainKind.Stone);
        var flagBytes = FilledBytes(0);
        for (int y = y0; y <= y1; y++)
            for (int x = x0; x <= x1; x++)
            {
                bool edge = y == y0 || y == y1 || x == x0 || x == x1;
                int i = new TilePos(x, y).Index;
                terrain[i] = (byte)(edge ? TerrainKind.Wall : TerrainKind.Floor);
                flagBytes[i] = (byte)flags;
            }
        return (terrain, flagBytes);
    }

    /// <summary><see cref="MakeSnap"/> of a <see cref="Room"/>, seen, in view and lit.</summary>
    public static Dictionary RoomSnap(int x0, int y0, int x1, int y1, Vector2I hero, int depth = 1)
    {
        var (terrain, flags) = Room(x0, y0, x1, y1);
        return MakeSnap(terrain, flags, hero, depth);
    }

    /// <summary>Monster index 0, the jackal: the one monster the level tests place.</summary>
    public const int Jackal = 0;

    /// <summary>
    /// Loads the jackal's model into <paramref name="view"/> under the jackal's model id, and returns the id. Without a
    /// running Core the monster names are empty (so is the id), and LevelView's own load on first sight would find no file.
    /// </summary>
    public static string UseJackal(LevelView view)
    {
        string id = LevelView.ModelId(Jackal);
        view.ModelScenes[id] = GD.Load<PackedScene>(LevelView.ModelPath("jackal"));
        return id;
    }

    /// <summary>Past the last Glyph number of the build (sewer rat statue: 7314).</summary>
    private const int GlyphBound = 20000;

    /// <summary>The first Glyph that <paramref name="test"/> holds for; -1 if none.</summary>
    public static int FirstGlyph(Func<int, bool> test)
    {
        for (int g = 0; g < GlyphBound; g++)
        {
            if (test(g))
                return g;
        }
        return -1;
    }

    /// <summary>Shows <paramref name="glyph"/> (its class and char) on <paramref name="tile"/> of <paramref name="snap"/>.</summary>
    public static Dictionary WithGlyph(Dictionary snap, Vector2I tile, GlyphClass g, int ch, int glyph)
    {
        int i = new TilePos(tile.X, tile.Y).Index;
        var gclass = snap["gclass"].AsByteArray();
        var chars = snap["chars"].AsInt32Array();
        var glyphs = snap["glyphs"].AsInt32Array();
        gclass[i] = (byte)g;
        chars[i] = ch;
        glyphs[i] = glyph;
        snap["gclass"] = gclass; // Variant copies arrays: fill first, then store
        snap["chars"] = chars;
        snap["glyphs"] = glyphs;
        return snap;
    }

    /// <summary>Puts a seen jackal (<see cref="Jackal"/>, 'd') on each of <paramref name="tiles"/> in <paramref name="snap"/>.</summary>
    public static Dictionary WithJackals(Dictionary snap, params Vector2I[] tiles)
    {
        var gclass = snap["gclass"].AsByteArray();
        var monsters = snap["monsters"].AsInt32Array();
        var chars = snap["chars"].AsInt32Array();
        foreach (var t in tiles)
        {
            int i = new TilePos(t.X, t.Y).Index;
            gclass[i] = (byte)GlyphClass.Monster;
            monsters[i] = Jackal;
            chars[i] = 'd';
        }
        snap["gclass"] = gclass; // Variant copies arrays: fill first, then store
        snap["monsters"] = monsters;
        snap["chars"] = chars;
        return snap;
    }

    /// <summary>
    /// A Snapshot Dictionary in the Bridge's keys: a lit, seen floor map with the hero at <paramref name="hero"/>, and the
    /// HUD lists (status, messages, invent, here, spells, menu) present and empty. <see cref="SnapshotParserTest"/> checks
    /// every key it sets.
    /// </summary>
    public static Dictionary MakeSnap(
        byte[]? terrain = null,
        byte[]? flags = null,
        Vector2I? hero = null,
        int depth = 1,
        int dnum = 0,
        Godot.Collections.Array? events = null)
    {
        return new Dictionary
        {
            ["terrain"] = terrain ?? FilledBytes((byte)TerrainKind.Floor),
            ["flags"] = flags ?? FilledBytes((byte)(TileFlags.Seen | TileFlags.CanSee | TileFlags.Lit)),
            ["hero"] = hero ?? new Vector2I(3, 5),
            ["chars"] = new int[MapConstants.TileCount],
            ["gclass"] = new byte[MapConstants.TileCount],
            ["color"] = new byte[MapConstants.TileCount],
            ["monsters"] = FilledInts(-1),
            ["glyphs"] = FilledInts(-1),
            ["lights"] = new Godot.Collections.Array(),
            ["depth"] = depth,
            ["dnum"] = dnum,
            ["events"] = events ?? new Godot.Collections.Array(),
            ["hp"] = 16,
            ["hp_max"] = 16,
            ["status"] = new Dictionary(),
            ["messages"] = System.Array.Empty<string>(),
            ["invent"] = new Godot.Collections.Array(),
            ["here"] = new Godot.Collections.Array(),
            ["spells"] = new Godot.Collections.Array(),
            ["menu"] = new Dictionary(),
        };
    }

    public static void WipeDir(string path)
    {
        using var d = DirAccess.Open(path);
        if (d == null)
            return;
        d.ListDirBegin();
        string name = d.GetNext();
        while (name.Length > 0)
        {
            string full = path + "/" + name;
            if (d.CurrentIsDir())
                WipeDir(full);
            DirAccess.RemoveAbsolute(full);
            name = d.GetNext();
        }
    }
}

/// <summary>The level tests build Snapshots as the Bridge sends them (<see cref="TestContext.MakeSnap"/>, then edited):
/// this passes one through <see cref="SnapshotParser"/>, as the game does.</summary>
public static class LevelViewTestApply
{
    public static void Apply(this LevelView view, Dictionary snap, float stepTime = LevelView.HeroStep) =>
        view.Apply(SnapshotParser.Parse(snap), stepTime);
}
