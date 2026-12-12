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
/// The agent testers' view of a real game: the HUD read as text (<see cref="HudWalker"/>), with no Snapshot names and
/// no wizard-mode traces.
/// </summary>
public static class AgentViewTest
{
    public static async Task Run(TestContext ctx)
    {
        var game = await ctx.StartGame("agentview", ctx.Rt("test_runtime_agentview"), TestContext.DefaultSize,
            m => { m.Character = TestContext.Wizard; m.DebugMode = true; });
        if (game == null) return;
        var walker = new HudWalker();

        var (text, _) = walker.Walk(ctx.Root, game.Snap);
        ctx.Check("agentview: the plain HUD lists vitals, level and message log sections",
            text.Contains("[vitals]") && text.Contains("[level]"), text);
        ctx.Check("agentview: vitals read as seen: red bar, blue bar, diamond",
            text.Contains("\"red bar ") && text.Contains("\"blue bar ") && text.Contains("\"diamond "), text);
        ctx.Check("agentview: the corner buttons read as [buttons]", text.Contains("[buttons] #") && !text.Contains("[other]"), text);

        var view = text.Split('\n').FirstOrDefault(l => l.StartsWith("[view]")) ?? "";
        ctx.Check("agentview: the view sees a creature (the kitten)", view.Contains("a creature"), view);
        var leaked = Names(game.Snap).Where(w => view.Split(' ', '·').Contains(w)).ToList();
        ctx.Check("agentview: no Snapshot names leak", leaked.Count == 0, string.Join(",", leaked) + " in " + view);

        await RunPort(ctx, game);

        var tipped = new TextureRect { TooltipText = "Hungry", CustomMinimumSize = new Vector2(24, 24), Size = new Vector2(24, 24) };
        ctx.Root.AddChild(tipped);
        await ctx.Settle();
        var (withIcon, _) = walker.Walk(ctx.Root, game.Snap);
        ctx.Check("agentview: an icon with a tip reads as its tip", withIcon.Contains("icon \"Hungry\""), withIcon);
        tipped.QueueFree();

        await ctx.Pad(JoyButton.Start);
        await ctx.Settle();
        var (hub, ids) = walker.Walk(ctx.Root, game.Snap);
        ctx.Check("agentview: the Hub lists its choices with ids",
            hub.Contains("[hub") && hub.Contains('#') && ids.Count > 0 && ids.Values.All(c => c.IsVisibleInTree()), hub);
        await ctx.Pad(JoyButton.B);
        await ctx.Settle();

        await ctx.Key(Godot.Key.Numbersign, '#');
        foreach (var ch in "wiz")
            await ctx.Key(Godot.Key.A + (ch - 'a'), ch);
        await ctx.Settle();
        var (ext, _) = walker.Walk(ctx.Root, game.Snap);
        ctx.Check("agentview: the # list is on screen", ext.Contains("[text prompt"), ext);
        ctx.Check("agentview: no wizard command shows in the # list", !ext.Contains("wizwish") && !ext.Contains("wizmap"), ext);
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
        ctx.Check("agentport: press Esc answers a screen (Esc on the map opens the Hub)",
            esc["ok"]?.GetValue<bool>() == true && esc["screen"]?.GetValue<string>().Contains("[hub") == true, esc.ToJsonString());
        await port.Handle(new JsonObject { ["op"] = "press", ["key"] = "Esc" }); // closes it: the taps below are on the map

        var stale = await port.Handle(new JsonObject { ["op"] = "tap", ["id"] = 9999 });
        ctx.Check("agentport: a stale id is refused", stale["ok"]?.GetValue<bool>() == false
            && stale["error"]?.GetValue<string>().Contains("no longer on screen") == true && stale["screen"] != null, stale.ToJsonString());

        var hero = game.Snap.Hero;
        int dx = new[] { 1, -1 }.FirstOrDefault(d => Walkable(game.Snap, new TilePos(hero.X + d, hero.Y)));
        if (dx == 0)
            ctx.Skip("agentport: tap_tile walks the Hero", "no open floor east or west of the Hero");
        else
        {
            var tapAt = game.Main.Cam.UnprojectPosition(new Vector3(hero.X + dx, 0, hero.Y));
            var tileThere = game.Main.Level.TileAt(game.Main.Cam, tapAt);
            var walked = await port.Handle(new JsonObject { ["op"] = "tap_tile", ["dx"] = dx, ["dy"] = 0 });
            ctx.Check("agentport: tap_tile walks the Hero", game.Snap.Hero.X == hero.X + dx,
                $"{hero} -> {game.Snap.Hero}; tapped {tapAt} = tile {tileThere}; hub {game.Main.Hub.IsOpen()} menu {game.Main.Menu.IsOpen()} ring {game.Main.Ring.IsOpen()} text {game.Main.TextInput.IsOpen()} items {game.Main.Items.IsOpen()}; prompt '{game.Snap.Prompt}'; said {string.Join(" / ", game.Said.TakeLast(3))}");
        }

        var far = FarFloor(game.Snap);
        if (far is not TilePos f)
            ctx.Skip("agentport: press during travel answers within the limit", "no far floor seen");
        else
        {
            await ctx.Click(game.Main.Cam.UnprojectPosition(new Vector3(f.X, 0, f.Y)));
            ulong t0 = Time.GetTicksMsec();
            var during = await port.Handle(new JsonObject { ["op"] = "press", ["key"] = "s" });
            double took = (Time.GetTicksMsec() - t0) / 1000.0;
            ctx.Check("agentport: press during travel answers within the limit", took < 6 && during["screen"] != null, $"{took:F1} s");
        }

        port.Listen(47999);
        using var tcp = new TcpClient();
        await tcp.ConnectAsync("127.0.0.1", 47999);
        var stream = tcp.GetStream();
        await stream.WriteAsync(Encoding.UTF8.GetBytes("{\"op\":\"state\"}\n"));
        using var reader = new StreamReader(stream, Encoding.UTF8);
        var read = reader.ReadLineAsync();
        ulong until = Time.GetTicksMsec() + 10000;
        while (!read.IsCompleted && Time.GetTicksMsec() < until) await ctx.WaitFrame();
        string line = read.IsCompleted ? read.Result ?? "" : "(no answer in 10 s)";
        ctx.Check("agentport: TCP round trip", line.Contains("\"ok\":true"), line);
        port.Stop();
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
