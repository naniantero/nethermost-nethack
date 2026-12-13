using System;
using System.IO;
using System.Linq;
using System.Net.Sockets;
using System.Text;
using System.Text.Json.Nodes;
using System.Threading.Tasks;
using Godot;
using NetHack3D.Bridge;
using NetHack3D.Core;
using NetHack3D.Testers;

namespace NetHack3D.Tests;

/// <summary>
/// The agent testers' view of a real game: the HUD read as text (<see cref="HudWalker"/>), with no Snapshot names, and
/// wizard mode turned off after a wizard-mode setup.
/// </summary>
public static class AgentViewTest
{
    public static async Task Run(TestContext ctx)
    {
        var game = await ctx.StartGame("agentview", ctx.Rt("test_runtime_agentview"), TestContext.DefaultSize,
            m => { m.Character = TestContext.Wizard; m.DebugMode = true; m.Seed = 2; }); // seeded: the Shift run below has open floor, clear of creatures
        if (game == null) return;
        var walker = new HudWalker();

        var (text, _) = walker.Walk(ctx.Root, game.Snap);
        ctx.Check("agentview: the plain HUD lists vitals and level sections",
            text.Contains("[vitals]") && text.Contains("[level]"), text);
        var level = text.Split('\n').FirstOrDefault(l => l.StartsWith("[level]")) ?? "";
        ctx.Check("agentview: the level panel shows the depth first: DLVL 1", level.StartsWith("[level] \"DLVL\"  \"1\""), level);
        var vitals = text.Split('\n').FirstOrDefault(l => l.StartsWith("[vitals]")) ?? "";
        ctx.Check("agentview: vitals read as seen and labelled: red bar HP, blue bar Pw, the diamond with its caption first",
            vitals.Contains("\"red bar HP ") && vitals.Contains("\"blue bar Pw ") && vitals.Contains($"\"diamond {Vitals.LevelCaption} 1\"")
                && !vitals.Contains($"\"{Vitals.LevelCaption}\""), vitals);
        ctx.Check("agentview: the corner buttons read as [buttons]", text.Contains("[buttons] #") && !text.Contains("[other]"), text);

        var view = text.Split('\n').FirstOrDefault(l => l.StartsWith("[view]")) ?? "";
        ctx.Check("agentview: the view sees the pet as your pet (issue 41)", view.Contains("your pet"), view);
        await ctx.Shot("agentview-start"); // the pet beside the Hero, on its ring (issue 41)
        var leaked = Names(game.Snap).Where(w => view.Split(' ', '·').Contains(w)).ToList();
        ctx.Check("agentview: no Snapshot names leak", leaked.Count == 0, string.Join(",", leaked) + " in " + view);

        // Issue 79: what is wielded or worn reads as words in the Items list, not only as the icon's gold.
        game.Main.Items.Open();
        await ctx.Settle();
        var (itemsText, _) = walker.Walk(ctx.Root, game.Snap);
        ctx.Check("agentview: the wielded quarterstaff's row says WIELDED, the cloak's WORN",
            itemsText.Contains("WIELDED") && itemsText.Contains("WORN"), itemsText);
        await ctx.Shot("agentview-items-worn");
        await ctx.Key(Godot.Key.Escape);

        await RunPort(ctx, game);

        var tipped = new TextureRect { TooltipText = "Hungry", CustomMinimumSize = new Vector2(24, 24), Size = new Vector2(24, 24) };
        ctx.Root.AddChild(tipped);
        await ctx.Settle();
        var (withIcon, _) = walker.Walk(ctx.Root, game.Snap);
        ctx.Check("agentview: an icon with a tip reads as its tip", withIcon.Contains("icon \"Hungry\""), withIcon);
        tipped.QueueFree();

        var faded = new Button { Text = "A faded row", Size = new Vector2(160, 40), Position = new Vector2(400, 300),
            Modulate = new Color(1, 1, 1, HudTheme.FadedAlpha) };
        ctx.Root.AddChild(faded);
        await ctx.Settle();
        var (withFaded, _) = walker.Walk(ctx.Root, game.Snap);
        ctx.Check("agentview: a button drawn faded (a row the Core didn't offer) reads (dimmed)",
            System.Text.RegularExpressions.Regex.IsMatch(withFaded, "\"A faded row\" \\(dimmed\\)"), withFaded);
        faded.QueueFree();

        int turn = StatusLine.Turn(game.Snap);
        game.Main.Messages.Apply(new Snapshot { Status = new System.Collections.Generic.Dictionary<string, string> { ["time"] = $"{turn + 1000}" }, Messages = new[] { "A line from the turn before." } });
        game.Main.Messages.Apply(new Snapshot { Status = new System.Collections.Generic.Dictionary<string, string> { ["time"] = $"{turn + 1001}" } });
        await ctx.Settle();
        var (withEarlier, _) = walker.Walk(ctx.Root, game.Snap);
        ctx.Check("agentview: a log line from an earlier turn reads (dimmed) (issue 47)",
            withEarlier.Contains("\"A line from the turn before.\" (dimmed)"), withEarlier);

        var (row, _) = ListRow.Make("q", 40, HudTheme.TextBody);
        row.Size = new Vector2(300, 40);
        row.AddChild(new Label { Text = "a test row" });
        ctx.Root.AddChild(row);
        await ctx.Settle();
        var (withRow, _) = walker.Walk(ctx.Root, game.Snap);
        ctx.Check("agentview: a list row reads with its keycap's letter", withRow.Contains("\"a test row\" [key q]"), withRow);
        row.QueueFree();

        // The Command ring draws its entries itself: the walker lists them, the aimed one selected.
        var ringEntries = new[] { "Pick up", "Search", "Look here" }.Select(l => new CommandEntry(l, new[] { (int)'x' })).ToArray();
        game.Main.Ring.Open(new Vector2(400, 300), ringEntries, "you", false);
        await ctx.Pad(JoyButton.DpadUp, JoyButton.DpadRight);
        var (withRing, _) = walker.Walk(ctx.Root, game.Snap);
        ctx.Check("agentview: an open ring lists its entries under its title, the aimed one selected",
            withRing.Contains("[ring") && withRing.Contains("you") && withRing.Contains("\"Pick up\"")
                && withRing.Contains("\"Search\" (selected)") && !withRing.Contains("\"Look here\" (selected)"), withRing);
        game.Main.Ring.Close();

        await ctx.Pad(JoyButton.Start);
        await ctx.Settle();
        var (hub, ids) = walker.Walk(ctx.Root, game.Snap);
        ctx.Check("agentview: the Hub lists its choices with ids",
            hub.Contains("[hub") && hub.Contains('#') && ids.Count > 0 && ids.Values.All(t => t.OnScreen(game.Main.Ring)), hub);
        await ctx.Pad(JoyButton.DpadDown);
        await ctx.Settle();
        var (hubDown, _) = walker.Walk(ctx.Root, game.Snap);
        var mapLine = hubDown.Split('\n').FirstOrDefault(l => l.Contains("\"Map (south)\"")) ?? "";
        ctx.Check("agentview: the Hub names each choice's place, and D-pad Down lights Map (south)",
            mapLine.Contains("focused") && hubDown.Contains("\"Items (west)\"") && !hubDown.Contains("\"Items (west)\" (focused)"), hubDown);
        // Ⓐ opens the Map with the pad's cursor; RT jumps it. The text names the cursor's place and its Tile's tip at
        // once, as the gold box shows it (agent-tester issue 93: the tip waits 0.5 s, the port reads at 0.2 s).
        await ctx.Pad(JoyButton.A);
        await ctx.Settle();
        await ctx.PadHold(0.05, trigger: JoyAxis.TriggerRight); // RT: the nearest stairs, door or creature
        await ctx.Settle();
        var cursor = game.Main.MapScreen.PadCursor;
        string tip = game.Main.MapScreen.CursorTip().Replace("\n", " · ");
        var (mapText, _) = walker.Walk(ctx.Root, game.Snap);
        var mapSection = mapText.Split('\n').FirstOrDefault(l => l.StartsWith("[map]")) ?? "";
        string where = cursor is TilePos c ? NetHack3D.Core.Testers.ViewSummary.Offset(c.X - game.Snap.Hero.X, c.Y - game.Snap.Hero.Y) : "";
        ctx.Check("agentview: RT jumps the Map's pad cursor off the Hero, and it reads with its place and tip",
            cursor is TilePos at && at != game.Snap.Hero && tip != "" && mapSection.Contains($"\"cursor {where}: {tip}\""),
            $"cursor {cursor} ({where}); tip '{tip}'; {mapSection}");
        await ctx.Pad(JoyButton.B);
        await ctx.Settle();
        ctx.Check("agentview: Ⓑ on the Map is back on the game", !game.Main.MapScreen.IsOpen() && !game.Main.Hub.IsOpen(),
            $"map {game.Main.MapScreen.IsOpen()} hub {game.Main.Hub.IsOpen()}");

        game.Main.Bridge.EndDebug(); // as the agent runner does after its setup
        await ctx.Key(Godot.Key.W, ctrl: true);
        await game.Quiet();
        ctx.Check("agentview: with wizard mode off, ^W asks no wish",
            !game.Main.TextInput.IsOpen() && !game.Snap.Prompt.Contains("wish"), $"prompt '{game.Snap.Prompt}', said {string.Join(" / ", game.Said.TakeLast(2))}");
        for (int i = 0; i < 2 && game.Main.TextInput.IsOpen(); i++) await ctx.Key(Godot.Key.Escape);

        await ctx.Key(Godot.Key.Numbersign, '#');
        foreach (var ch in "wiz")
            await ctx.Key(Godot.Key.A + (ch - 'a'), ch);
        await ctx.Settle();
        var (ext, _) = walker.Walk(ctx.Root, game.Snap);
        ctx.Check("agentview: the # list is on screen", ext.Contains("[text prompt"), ext);
        var list = ext.Split('\n').FirstOrDefault(l => l.StartsWith("[text prompt")) ?? ""; // the log may say ^W's "Unavailable command 'wizwish'", as any game does
        ctx.Check("agentview: with wizard mode off, no wizard command shows in the # list", !list.Contains("wizwish") && !list.Contains("wizmap"), ext);
        for (int i = 0; i < 3 && game.Main.TextInput.IsOpen(); i++)
            await ctx.Key(Godot.Key.Escape); // the first Esc may only clear the typed text
        ctx.Check("agentview: Esc closes the # list", !game.Main.TextInput.IsOpen());

        await game.End();
    }

    /// <summary>The agent port's answers, through <see cref="AgentPort.Handle"/> and once over TCP.</summary>
    private static async Task RunPort(TestContext ctx, GameSession game)
    {
        var dir = ProjectSettings.GlobalizePath(ctx.Rt("test_agentport"));
        var port = new AgentPort(ctx.Tree, ctx, game, AgentPort.Device.Desktop, dir);

        var esc = await port.Handle(new JsonObject { ["op"] = "press", ["key"] = "Esc" });
        ctx.Check("agentview: port press Esc answers a screen (Esc on the map opens the Hub)",
            esc["ok"]?.GetValue<bool>() == true && esc["screen"]?.GetValue<string>().Contains("[hub") == true, esc.ToJsonString());
        await port.Handle(new JsonObject { ["op"] = "press", ["key"] = "Esc" }); // closes it: the taps below are on the map

        var cam = game.Main.Cam;
        const float Moved = 1.1f; // a zoom press moves the distance by more than this factor
        foreach (var dev in new[] { AgentPort.Device.Desktop, AgentPort.Device.Deck, AgentPort.Device.Phone })
        {
            var zp = dev == AgentPort.Device.Desktop ? port : new AgentPort(ctx.Tree, ctx, game, dev, dir);
            float z0 = cam.PlayerZoom;
            var zoomOut = await zp.Handle(new JsonObject { ["op"] = "press", ["zoom"] = "out" });
            float z1 = cam.PlayerZoom;
            await zp.Handle(new JsonObject { ["op"] = "press", ["zoom"] = "in" });
            float z2 = cam.PlayerZoom;
            if (zp != port)
                zp.Stop();
            ctx.Check($"agentview: port press zoom out pulls the camera back, in brings it closer ({dev})",
                zoomOut["ok"]?.GetValue<bool>() == true && z1 > z0 * Moved && z2 < z1 / Moved, $"{z0} -> {z1} -> {z2}");
        }
        var badZoom = await port.Handle(new JsonObject { ["op"] = "press", ["zoom"] = "far" });
        var zoomAndKey = await port.Handle(new JsonObject { ["op"] = "press", ["zoom"] = "out", ["key"] = "s" });
        ctx.Check("agentview: port refuses a zoom that is neither out nor in, and a zoom with a key",
            badZoom["ok"]?.GetValue<bool>() == false && zoomAndKey["ok"]?.GetValue<bool>() == false, $"{badZoom} {zoomAndKey}");
        game.Main.Settings.SetCamera(DisplaySettings.CameraNormal); // as the player would, for the checks after
        cam.SetPlayerZoom(DisplaySettings.CameraNormal); // and exactly Normal, should the slider already have shown 1.00

        var buttonA = new Button { Text = "Button A", Size = new Vector2(120, 40), Position = new Vector2(400, 300) };
        ctx.Root.AddChild(buttonA);
        var withA = await port.Handle(new JsonObject { ["op"] = "screen" });
        int? a = IdOf(withA, "Button A");
        buttonA.Free();
        var buttonB = new Button { Text = "Button B", Size = new Vector2(120, 40), Position = new Vector2(400, 300) };
        ctx.Root.AddChild(buttonB);
        var withB = await port.Handle(new JsonObject { ["op"] = "screen" });
        int? b = IdOf(withB, "Button B");
        ctx.Check("agentview: port a new button never takes a freed button's id", a != null && b != null && a != b, $"A #{a}, B #{b}");
        var tapA = await port.Handle(new JsonObject { ["op"] = "tap", ["id"] = a ?? 0 });
        ctx.Check("agentview: port tapping the freed button's id taps nothing",
            tapA["ok"]?.GetValue<bool>() == false && tapA["error"]?.GetValue<string>().Contains("no longer on screen") == true, tapA.ToJsonString());
        buttonB.QueueFree();

        // A direction ring's entries carry ids that tap the entry itself (issue 38); the ones its prompt leaves out read dimmed.
        // Every entry looks (:) here, so a tap moves nothing.
        var dig = PromptAnswers.ForPrompt("In what direction do you want to dig? [hb>]", "")!;
        CommandEntry Look(CommandEntry e) => e with { Keys = new[] { (int)':' } };
        void OpenDig() => game.Main.Ring.Open(new Vector2(640, 400), dig.Entries.Select(Look).ToList(), dig.Title, false,
            Look(dig.Center!), RingPurpose.Prompt, Look(dig.Up!), Look(dig.Down!));
        string tapped = "";
        void Picked(CommandEntry e) => tapped = e.Label;
        game.Main.Ring.Chosen += Picked;
        foreach (var want in new[] { "E", "Down", "Self" })
        {
            tapped = "";
            OpenDig();
            var ringScreen = await port.Handle(new JsonObject { ["op"] = "screen" });
            int? id = IdOf(ringScreen, want);
            if (want == "E")
                ctx.Check("agentview: a direction ring's left-out entries read dimmed, the listed ones not",
                    ringScreen["screen"]!.GetValue<string>() is var rs && rs.Contains("\"E\" (dimmed)") && rs.Contains("\"W\"")
                        && !rs.Contains("\"W\" (dimmed)"), ringScreen.ToJsonString());
            await port.Handle(new JsonObject { ["op"] = "tap", ["id"] = id ?? 0 });
            ctx.Check($"agentview: port tap on a ring's {want} id picks {want}", id != null && tapped == want,
                $"#{id} picked '{tapped}' in {ringScreen["screen"]}");
            game.Main.Ring.Close();
        }
        game.Main.Ring.Chosen -= Picked;

        var stale = await port.Handle(new JsonObject { ["op"] = "tap", ["id"] = 9999 });
        ctx.Check("agentview: port a stale id is refused", stale["ok"]?.GetValue<bool>() == false
            && stale["error"]?.GetValue<string>().Contains("no longer on screen") == true && stale["screen"] != null, stale.ToJsonString());

        // A tap on the ground with the Map over it would click the Map (agent-tester issue 91: a 50-square travel).
        var heroUnder = game.Snap.Hero;
        await port.Handle(new JsonObject { ["op"] = "press", ["key"] = "ctrl+m" });
        var covered = await port.Handle(new JsonObject { ["op"] = "tap_tile", ["dx"] = 1, ["dy"] = 0 });
        ctx.Check("agentview: port tap_tile is refused while the Map covers the view",
            game.Main.MapScreen.IsOpen() && covered["ok"]?.GetValue<bool>() == false
            && covered["error"]?.GetValue<string>().Contains("Map") == true && game.Snap.Hero == heroUnder, covered.ToJsonString());
        if (game.Main.MapScreen.IsOpen()) await port.Handle(new JsonObject { ["op"] = "press", ["key"] = "Esc" });

        var hero = game.Snap.Hero;
        int dx = new[] { 1, -1 }.FirstOrDefault(d => Walkable(game.Snap, new TilePos(hero.X + d, hero.Y)));
        if (dx == 0)
            ctx.Skip("agentview: port tap_tile walks the Hero", "no open floor east or west of the Hero");
        else
        {
            var tapAt = game.Main.Cam.UnprojectPosition(LevelView.TileCentre(hero.X + dx, hero.Y));
            var tileThere = game.Main.Level.TileAt(game.Main.Cam, tapAt);
            var walked = await port.Handle(new JsonObject { ["op"] = "tap_tile", ["dx"] = dx, ["dy"] = 0 });
            ctx.Check("agentview: port tap_tile walks the Hero", game.Snap.Hero.X == hero.X + dx,
                $"{hero} -> {game.Snap.Hero}; tapped {tapAt} = tile {tileThere}; hub {game.Main.Hub.IsOpen()} menu {game.Main.Menu.IsOpen()} ring {game.Main.Ring.IsOpen()} text {game.Main.TextInput.IsOpen()} items {game.Main.Items.IsOpen()}; prompt '{game.Snap.Prompt}'; said {string.Join(" / ", game.Said.TakeLast(3))}");
        }

        // shift+<letter> types the capital, and the Hero runs (agent-tester issue 05: "Shift+direction runs only one step").
        var runFrom = game.Snap.Hero;
        // Open floor three Tiles on, and no creature within two Tiles of that line: NetHack's rush stops for one in front.
        bool Clear((string, int, int) w) => Enumerable.Range(1, 3).All(n => Walkable(game.Snap, new TilePos(runFrom.X + w.Item2 * n, runFrom.Y + w.Item3 * n)))
            && !Enumerable.Range(0, game.Snap.Terrain.Length).Any(i => game.Snap.GClass[i] == (byte)GlyphClass.Monster
                && Enumerable.Range(1, 3).Any(n => TilePos.FromIndex(i) is var m && m != runFrom
                    && System.Math.Max(System.Math.Abs(m.X - (runFrom.X + w.Item2 * n)), System.Math.Abs(m.Y - (runFrom.Y + w.Item3 * n))) <= 2));
        var runWay = new[] { ("l", 1, 0), ("h", -1, 0), ("j", 0, 1), ("k", 0, -1) }.FirstOrDefault(Clear);
        if (runWay.Item1 == null)
            ctx.Skip("agentview: port press shift+<direction> runs more than one Tile", "no line of three open floor Tiles clear of creatures");
        else
        {
            await port.Handle(new JsonObject { ["op"] = "press", ["key"] = "shift+" + runWay.Item1 });
            await game.Until(() => game.Snap.Hero != runFrom);
            await game.Quiet(1.0); // the run's later steps
            int ran = System.Math.Max(System.Math.Abs(game.Snap.Hero.X - runFrom.X), System.Math.Abs(game.Snap.Hero.Y - runFrom.Y));
            ctx.Check("agentview: port press shift+<direction> runs more than one Tile", ran >= 2,
                $"shift+{runWay.Item1}: {runFrom} -> {game.Snap.Hero}; said {string.Join(" / ", game.Said.TakeLast(3))}");
        }

        var far = FarFloor(game.Snap);
        if (far is not TilePos f)
            ctx.Skip("agentview: port press during travel answers within the limit", "no far floor seen");
        else
        {
            await ctx.Click(game.Main.Cam.UnprojectPosition(LevelView.TileCentre(f.X, f.Y)));
            ulong t0 = Time.GetTicksMsec();
            var during = await port.Handle(new JsonObject { ["op"] = "press", ["key"] = "s" });
            double took = (Time.GetTicksMsec() - t0) / 1000.0;
            ctx.Check("agentview: port press during travel answers within the limit", took < AgentPort.StableLimit + 1 && during["screen"] != null, $"{took:F1} s");
        }

        // Issue 05 again (run 20261213-140731): "Shift-run stops after one step in dark rooms and corridors". The port's
        // shift+<letter> along a straight corridor (the Level wizard-mapped, the Hero travelled to its start), then across
        // a room a cursed scroll of light made dark. Each should run on as on lit floor.
        await game.Quiet();
        var ways = new[] { ("l", 1, 0), ("h", -1, 0), ("j", 0, 1), ("k", 0, -1) };
        TilePos On(TilePos p, (string, int, int) w, int n) => new(p.X + w.Item2 * n, p.Y + w.Item3 * n);
        async Task RunsOn(string where, TilePos from, (string Key, int, int) way)
        {
            await port.Handle(new JsonObject { ["op"] = "press", ["key"] = "shift+" + way.Key });
            await game.Until(() => game.Snap.Hero != from);
            await game.Quiet(1.0);
            int ran = System.Math.Max(System.Math.Abs(game.Snap.Hero.X - from.X), System.Math.Abs(game.Snap.Hero.Y - from.Y));
            ctx.Check($"agentview: port press shift+<direction> runs on {where} (issue 05)", ran >= 2,
                $"shift+{way.Key}: {from} -> {game.Snap.Hero}; said {string.Join(" / ", game.Said.TakeLast(3))}");
        }

        game.Main.SendKey(KeyCodes.Ctrl('f')); // wizard mode: map the Level
        await game.Quiet();
        bool Corr(TilePos p) => p.InBounds && game.Snap.Terrain[p.Index] == (byte)TerrainKind.Corridor;
        var straight = Enumerable.Range(0, game.Snap.Terrain.Length).Select(TilePos.FromIndex)
            .SelectMany(p => ways.Select(w => (At: p, Way: w)))
            .FirstOrDefault(c => Enumerable.Range(0, 5).All(n => Corr(On(c.At, c.Way, n))));
        if (straight.Way.Item1 == null)
            ctx.Skip("agentview: port press shift+<direction> runs on in a straight corridor (issue 05)", "no straight corridor of five Tiles");
        else
        {
            game.Main.SendKey(KeyCodes.Ctrl('t')); // wizard mode: teleport where the cursor says
            await game.Until(() => game.Main.Getpos.IsOpen() || game.Snap.Menu != null);
            if (game.Snap.Menu != null) // the game's first getpos shows NetHack's getpos help (issue 101)
            {
                game.Main.SendKey(KeyCodes.Esc);
                await game.Until(() => game.Main.Getpos.IsOpen());
            }
            game.Main.Getpos.Point(straight.At);
            game.Main.Getpos.ConfirmButton.EmitSignal(BaseButton.SignalName.Pressed);
            await game.Until(() => game.Snap.Hero == straight.At);
            await game.Quiet();
            if (game.Snap.Hero != straight.At)
                ctx.Skip("agentview: port press shift+<direction> runs on in a straight corridor (issue 05)", $"teleport to {straight.At} ended at {game.Snap.Hero}; getpos {game.Main.Getpos.IsOpen()} prompt '{game.Snap.Prompt}' menu {game.Snap.Menu != null}; said {string.Join(" / ", game.Said.TakeLast(4))}");
            else
                await RunsOn("in a straight corridor", straight.At, straight.Way);
        }

        bool Floor(TilePos p) => p.InBounds && game.Snap.Terrain[p.Index] == (byte)TerrainKind.Floor;
        var open = Enumerable.Range(0, game.Snap.Terrain.Length).Select(TilePos.FromIndex)
            .SelectMany(p => ways.Select(w => (At: p, Way: w)))
            .FirstOrDefault(c => Enumerable.Range(-1, 6).All(n => Floor(On(c.At, c.Way, n)))
                && Floor(On(c.At, (c.Way.Item1, c.Way.Item3, c.Way.Item2), 1)) && Floor(On(c.At, (c.Way.Item1, -c.Way.Item3, -c.Way.Item2), 1)));
        if (open.Way.Item1 == null)
            ctx.Skip("agentview: port press shift+<direction> runs on in a dark room (issue 05)", "no room floor six Tiles long");
        else
        {
            game.Main.SendKey(KeyCodes.Ctrl('t'));
            await game.Until(() => game.Main.Getpos.IsOpen());
            game.Main.Getpos.Point(open.At);
            game.Main.Getpos.ConfirmButton.EmitSignal(BaseButton.SignalName.Pressed);
            await game.Until(() => game.Snap.Hero == open.At);
            await game.Quiet();
            var had = game.Snap.Invent.Select(i => i.Letter).ToHashSet();
            game.Main.SendKey(KeyCodes.Ctrl('w'));
            await game.Until(() => game.Snap.TextInput != null);
            game.Main.Bridge.SendText("cursed scroll of light");
            await game.Until(() => game.Snap.TextInput == null);
            await game.Quiet();
            var scroll = game.Snap.Invent.FirstOrDefault(i => !had.Contains(i.Letter));
            string asked = "";
            if (scroll != null)
            {
                game.Main.SendKey('r');
                await game.Until(() => game.Snap.Prompt != "" || game.Snap.Menu != null);
                asked = $"prompt '{game.Snap.Prompt}' menu {game.Snap.Menu?.Prompt} items {game.Main.Items.IsOpen()}";
                char letter = scroll.Letter[0];
                await ctx.Key(Godot.Key.A + (letter - 'a'), letter); // the Items view answers the question
                await game.Until(() => game.Snap.Invent.All(i => i.Letter != scroll.Letter));
                await game.Quiet();
                for (int i = 0; i < 3 && (game.Main.Items.IsOpen() || game.Snap.Menu != null); i++) await ctx.Key(Godot.Key.Escape);
            }
            bool dark = (game.Snap.Flags[On(open.At, open.Way, 2).Index] & (byte)TileFlags.Lit) == 0;
            if (game.Snap.Hero != open.At || !dark)
                ctx.Skip("agentview: port press shift+<direction> runs on in a dark room (issue 05)",
                    $"hero {game.Snap.Hero} (wanted {open.At}), scroll {scroll?.Letter}, asked {asked}, dark {dark}; now prompt '{game.Snap.Prompt}' menu {game.Snap.Menu?.Prompt} items {game.Main.Items.IsOpen()}; said {string.Join(" / ", game.Said.TakeLast(4))}");
            else
                await RunsOn("in a dark room", open.At, open.Way);
        }

        try
        {
            port.Listen(0);
            using var tcp = new TcpClient();
            await tcp.ConnectAsync("127.0.0.1", port.LocalPort);
            var stream = tcp.GetStream();
            await stream.WriteAsync(Encoding.UTF8.GetBytes("{\"op\":\"state\"}\n"));
            using var reader = new StreamReader(stream, Encoding.UTF8);
            var read = reader.ReadLineAsync();
            ulong until = Time.GetTicksMsec() + 10000;
            while (!read.IsCompleted && Time.GetTicksMsec() < until) await ctx.WaitFrame();
            string line = read.IsCompleted ? read.Result ?? "" : "(no answer in 10 s)";
            ctx.Check("agentview: port TCP round trip", line.Contains("\"ok\":true"), line);
        }
        finally { port.Stop(); }
    }

    /// <summary>The #id the port's screen gives the button reading <paramref name="text"/>, or null.</summary>
    private static int? IdOf(JsonObject answer, string text)
    {
        var screen = answer["screen"]?.GetValue<string>() ?? "";
        var m = System.Text.RegularExpressions.Regex.Match(screen, $"#(\\d+) \"{text}\"");
        return m.Success ? int.Parse(m.Groups[1].Value) : null;
    }

    private static bool Walkable(Snapshot s, TilePos p) =>
        p.InBounds && s.Terrain[p.Index] == (byte)TerrainKind.Floor && s.Monsters[p.Index] < 0 && MapConstants.CanSee(s.Flags, p.Index);

    /// <summary>A seen Floor Tile at least 5 steps from the Hero, for a travel.</summary>
    private static TilePos? FarFloor(Snapshot s)
    {
        for (int i = 0; i < s.Terrain.Length; i++)
        {
            var p = TilePos.FromIndex(i);
            if (Walkable(s, p) && System.Math.Max(System.Math.Abs(p.X - s.Hero.X), System.Math.Abs(p.Y - s.Hero.Y)) >= 5) return p;
        }
        return null;
    }

    /// <summary>Every word of the names of the monsters and objects the Snapshot shows.</summary>
    private static string[] Names(Snapshot s) => Enumerable.Range(0, s.Glyphs.Length)
        .Where(i => s.Monsters[i] >= 0 || s.GClass[i] == (byte)GlyphClass.Object)
        .SelectMany(i => NetHackBridgeClient.GlyphName(s.Glyphs[i]).Split(' ', System.StringSplitOptions.RemoveEmptyEntries))
        .Where(w => w.Length > 2) // "of", "a": they appear in the view's own words
        .Distinct().ToArray();
}
