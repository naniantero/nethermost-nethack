using System;
using System.Linq;
using System.Threading.Tasks;
using Godot;
using NetHack3D.Core;

namespace NetHack3D.Tests;

/// <summary>
/// The pad on the map, end to end with the real Core: A shows the Tile's commands in the Here panel, the
/// D-pad no longer walks (↑ opens Favourites), the left stick does; the full map through the Hub
/// (Start, ↓, A) moves its cursor with the D-pad and travels with A.
/// </summary>
public static class PadTest
{
    /// <summary>A start with room to walk and run and no monster near: a search or a run the Core stops proves nothing.</summary>
    private const ulong Seed = 1;

    public static async Task Run(TestContext ctx)
    {
        var g = await ctx.StartGame("pad", ctx.Rt("test_runtime_pad"), TestContext.WideSize, m => m.Seed = Seed); // no monster beside the start
        if (g == null)
            return;
        var main = g.Main;

        await ctx.Pad(JoyButton.A);
        ctx.Check("pad: A on the map shows the Tile's commands in the Here panel, Back the only button",
            main.Here.OtherOpen() && !main.Ring.IsOpen() && main.Here.OtherLabels().Contains("Search")
                && main.Here.ButtonTexts().Count == 1 && main.Here.ButtonTexts()[0].StartsWith("Back"),
            string.Join("|", main.Here.ButtonTexts()));
        ctx.Check("pad: the list's first line has the pad focus",
            main.GetViewport().GuiGetFocusOwner() is Button fb && fb.Text == main.Here.OtherLabels()[0].AsString());
        await ctx.Pad(JoyButton.B);
        ctx.Check("pad: B goes back to the Here panel's things and buttons",
            !main.Here.OtherOpen() && main.Here.ButtonTexts()[^1].StartsWith("Other…"));
        // Ⓑ on the map, the Core asking nothing: the Here panel folds to its title row (agent-tester issue 29).
        await ctx.Pad(JoyButton.B);
        ctx.Check("pad: B on the map folds the Here panel to its title row",
            main.Here.Visible && main.Here.Folded && !main.Here.ButtonsShown(), $"folded {main.Here.Folded} buttons {main.Here.ButtonsShown()}");
        await ctx.Pad(JoyButton.A);
        ctx.Check("pad: A opens the folded panel's Other…", main.Here.OtherOpen() && !main.Here.Folded);
        await ctx.Pad(JoyButton.B);
        await ctx.Pad(JoyButton.B);
        ctx.Check("pad: the panel stays folded while the Hero stays on the Tile", main.Here.Folded);

        var start = g.Snap.Hero;
        await ctx.Pad(JoyButton.DpadLeft);
        await ctx.Pad(JoyButton.DpadRight);
        await g.NextSnap(0.5);
        ctx.Check("pad: the D-pad does not walk on the map", g.Snap.Hero == start, g.Snap.Hero.ToString());
        await ctx.Pad(JoyButton.DpadUp);
        ctx.Check("pad: D-pad ↑ opens Favourites", main.Favs.IsOpen());
        await ctx.Pad(JoyButton.B);
        ctx.Check("pad: B closes Favourites", !main.Favs.IsOpen());

        // The left stick walks: push it toward a free floor tile until the Hero moves.
        foreach (var (dx, dy) in new[] { (-1, 0), (1, 0), (0, -1), (0, 1) })
        {
            int i = (start.Y + dy) * MapConstants.Cols + start.X + dx;
            if (g.Snap.Terrain[i] != (byte)TerrainKind.Floor || g.Snap.GClass[i] != (byte)GlyphClass.Terrain)
                continue;
            Input.ParseInputEvent(new InputEventJoypadMotion { Axis = dx != 0 ? JoyAxis.LeftX : JoyAxis.LeftY, AxisValue = dx + dy });
            for (int n = 0; n < 10 && g.Snap.Hero == start; n++)
                if (!await g.NextSnap(0.5))
                    break;
            Input.ParseInputEvent(new InputEventJoypadMotion { Axis = dx != 0 ? JoyAxis.LeftX : JoyAxis.LeftY, AxisValue = 0 });
            await g.NextSnap(0.5);
            break;
        }
        ctx.Check("pad: the left stick walks", g.Snap.Hero != start, g.Snap.Hero.ToString());
        ctx.Check("pad: a new Tile opens a folded Here panel again", !main.Here.Folded);

        // Ⓨ tapped searches once; held past SearchHoldMs it searches on (20s).
        async Task Answered()
        {
            for (int n = 0; n < 10; n++)
                if (!await g.NextSnap(0.5))
                    break;
        }
        int turn = StatusLine.Turn(g.Snap);
        await ctx.Pad(JoyButton.Y);
        await Answered();
        int tapped = StatusLine.Turn(g.Snap) - turn;
        ctx.Check("pad: a tapped Ⓨ searches one turn", tapped == 1, $"{tapped} turns");
        turn = StatusLine.Turn(g.Snap);
        const double pastHold = 0.3; // held this much longer than the hold needs
        await ctx.PadHold(PadDirection.SearchHoldSeconds + pastHold, JoyButton.Y);
        await Answered();
        int held = StatusLine.Turn(g.Snap) - turn;
        ctx.Check("pad: a held Ⓨ searches on (once, then a count of 20)",
            held > 2 && held <= 1 + PadDirection.HeldSearchCount && g.Said.Contains($"Count: {PadDirection.HeldSearchCount}"),
            $"{held} turns; said {string.Join(" | ", g.Said.TakeLast(3))}");

        // RT held with the stick runs: the keys' Shift+direction, over more than one Tile in one push.
        var from = g.Snap.Hero;
        bool tried = false;
        foreach (var (way, _, _) in TileCommands.MoveKeys)
        {
            var (dx, dy) = (way.X, way.Y);
            bool open = Enumerable.Range(1, 3).All(n =>
            {
                var t = new TilePos(from.X + dx * n, from.Y + dy * n);
                return t.InBounds && g.Snap.Terrain[t.Index] == (byte)TerrainKind.Floor && g.Snap.GClass[t.Index] == (byte)GlyphClass.Terrain;
            });
            if (!open)
                continue;
            tried = true;
            double onePush = PadDirection.RepeatSeconds * 2 * 0.5; // half the walk's first repeat: one step if it walked
            await ctx.PadHold(onePush, trigger: JoyAxis.TriggerRight, x: dx, y: dy);
            await Answered();
            break;
        }
        int ran = Math.Max(Math.Abs(g.Snap.Hero.X - from.X), Math.Abs(g.Snap.Hero.Y - from.Y));
        if (!tried)
            ctx.Skip("pad: RT held with the stick runs more than one Tile", "no three free floor Tiles in a line from the Hero");
        else
            ctx.Check("pad: RT held with the stick runs more than one Tile", ran >= 2, $"{from} -> {g.Snap.Hero}");

        var at = g.Snap.Hero;
        await ctx.Pad(JoyButton.Start);
        await ctx.Pad(JoyButton.DpadDown);
        await ctx.Pad(JoyButton.A);
        ctx.Check("full map: the pad cursor starts on the Hero", main.MapScreen.IsOpen() && main.MapScreen.PadCursor == at,
            $"{main.MapScreen.PadCursor} vs {at}");
        ctx.Check("full map: no tip before the cursor rests", main.MapScreen.ShownTip() == "", main.MapScreen.ShownTip());
        await ctx.WaitSeconds(MapScreen.TipDelay + 0.2);
        string atName = TileCommands.Describe(g.Snap, at, NetHack3D.Bridge.NetHackBridgeClient.GlyphName);
        ctx.Check("full map: a resting cursor shows the tile's tip",
            atName != "" && main.MapScreen.ShownTip().StartsWith(atName), $"'{main.MapScreen.ShownTip()}' vs '{atName}'");
        ctx.Check("full map: the tip's hint line has no A: (A travels)", !main.MapScreen.ShownTip().Contains("A:"), main.MapScreen.ShownTip());
        await ctx.Pad(JoyButton.DpadLeft);
        ctx.Check("full map: moving the cursor hides the tip", main.MapScreen.ShownTip() == "", main.MapScreen.ShownTip());
        ctx.Check("full map: the D-pad moves the cursor",
            main.MapScreen.PadCursor == new TilePos(at.X - 1, at.Y), $"{main.MapScreen.PadCursor}");
        await g.NextSnap(0.5);
        ctx.Check("full map: the D-pad does not walk", g.Snap.Hero == at, g.Snap.Hero.ToString());
        // Issue 81: the triggers jump to the next stairs, door, feature or creature; a held stick speeds up.
        ctx.Check("full map: the pad legend names the triggers' jumps", main.MapScreen.LegendText().Contains("stairs, doors, creatures"),
            main.MapScreen.LegendText());
        var jumpFrom = main.MapScreen.PadCursor!.Value;
        var jumpTo = MapJumps.Next(MapJumps.Points(g.Snap), jumpFrom, 1);
        Input.ParseInputEvent(new InputEventJoypadMotion { Axis = JoyAxis.TriggerRight, AxisValue = 1f });
        await ctx.WaitFrame();
        Input.ParseInputEvent(new InputEventJoypadMotion { Axis = JoyAxis.TriggerRight, AxisValue = 0f });
        await ctx.WaitFrame();
        ctx.Check("full map: RT jumps the cursor to the next point of interest", jumpTo != null && main.MapScreen.PadCursor == jumpTo,
            $"{jumpFrom} -> {main.MapScreen.PadCursor}, expected {jumpTo}");
        Input.ParseInputEvent(new InputEventJoypadMotion { Axis = JoyAxis.TriggerLeft, AxisValue = 1f });
        await ctx.WaitFrame();
        Input.ParseInputEvent(new InputEventJoypadMotion { Axis = JoyAxis.TriggerLeft, AxisValue = 0f });
        await ctx.WaitFrame();
        var back = MapJumps.Next(MapJumps.Points(g.Snap), jumpTo ?? jumpFrom, -1);
        ctx.Check("full map: LT jumps back", main.MapScreen.PadCursor == back, $"{main.MapScreen.PadCursor}, expected {back}");
        await ctx.PadHold(3.0, x: -1); // to the frame's west edge
        var west = main.MapScreen.PadCursor!.Value;
        await ctx.PadHold(0.8, x: 1);
        int moved = main.MapScreen.PadCursor!.Value.X - west.X;
        bool atEdge = main.MapScreen.View.Frame.Clamp(main.MapScreen.PadCursor!.Value + new TilePos(1, 0)) == main.MapScreen.PadCursor;
        ctx.Check("full map: a held stick steps 3 Tiles a step after half a second (single steps: 4 in 0.8 s)", moved > 4 || atEdge,
            $"{west} -> {main.MapScreen.PadCursor}, edge {atEdge}");
        await ctx.Pad(JoyButton.RightShoulder);
        ctx.Check("full map: RB moves on to the next view, Items", !main.MapScreen.IsOpen() && main.Items.IsOpen());
        await ctx.Pad(JoyButton.LeftShoulder);
        ctx.Check("full map: LB comes back to it", main.MapScreen.IsOpen() && !main.Items.IsOpen());
        await ctx.Pad(JoyButton.B);
        ctx.Check("full map: B closes it", !main.MapScreen.IsOpen());
        ctx.Check("full map: closing it hides the tip", main.MapScreen.ShownTip() == "", main.MapScreen.ShownTip());

        await ctx.Pad(JoyButton.Start);
        await ctx.Pad(JoyButton.DpadDown);
        await ctx.Pad(JoyButton.A);
        ctx.Check("pad: Start, D-pad ↓, A opens the full map through the Hub", main.MapScreen.IsOpen() && main.MapScreen.PadCursor == at,
            $"{main.MapScreen.PadCursor}");
        // A on the Hero's own Tile (the cursor's start) travels nowhere: the map stays open (agent-tester issue 30).
        await ctx.Pad(JoyButton.A);
        await g.Quiet();
        ctx.Check("full map: A on the Hero's own Tile keeps the map open", main.MapScreen.IsOpen() && g.Snap.Hero == at,
            $"open {main.MapScreen.IsOpen()} hero {g.Snap.Hero}");
        ctx.Check("full map: the pad legend says the stick moves the cursor", main.MapScreen.LegendText().Contains("Stick"),
            main.MapScreen.LegendText());
        // A travels to a free neighbouring floor tile.
        TilePos? step = null;
        foreach (var (dx, dy, b) in new[] { (-1, 0, JoyButton.DpadLeft), (1, 0, JoyButton.DpadRight), (0, -1, JoyButton.DpadUp), (0, 1, JoyButton.DpadDown) })
        {
            int i = (at.Y + dy) * MapConstants.Cols + at.X + dx;
            if (g.Snap.Terrain[i] == (byte)TerrainKind.Floor && g.Snap.GClass[i] == (byte)GlyphClass.Terrain)
            {
                await ctx.Pad(b);
                step = new TilePos(at.X + dx, at.Y + dy);
                break;
            }
        }
        if (step is TilePos target)
        {
            await ctx.Pad(JoyButton.A);
            ctx.Check("full map: A closes it", !main.MapScreen.IsOpen());
            for (int i = 0; i < 10 && g.Snap.Hero != target; i++)
                if (!await g.NextSnap(1.0))
                    break;
            ctx.Check("full map: A travels to the cursor", g.Snap.Hero == target, $"{g.Snap.Hero} vs {target}");
        }
        else
        {
            const string why = "no free floor beside the Hero";
            ctx.Skip("full map: A closes it", why);
            ctx.Skip("full map: A travels to the cursor", why);
            await ctx.Pad(JoyButton.B);
        }
        ctx.Check("pad: the full map is closed", !main.MapScreen.IsOpen());

        // A far Tile too (agent-tester issue 30: "travel from the map did nothing useful"): the D-pad walks the cursor
        // three or more Tiles out to a seen floor Tile, and A travels there.
        var home = g.Snap.Hero;
        TilePos? far = null;
        for (int i = 0; i < MapConstants.Cols * MapConstants.Rows && far == null; i++)
        {
            var t = new TilePos(i % MapConstants.Cols, i / MapConstants.Cols);
            int d = Math.Max(Math.Abs(t.X - home.X), Math.Abs(t.Y - home.Y));
            if (d >= 3 && d <= 6 && g.Snap.Terrain[i] == (byte)TerrainKind.Floor && g.Snap.GClass[i] == (byte)GlyphClass.Terrain
                && (g.Snap.Flags[i] & (byte)TileFlags.Seen) != 0)
                far = t;
        }
        if (far is TilePos goal)
        {
            await ctx.Pad(JoyButton.Start);
            await ctx.Pad(JoyButton.DpadDown);
            await ctx.Pad(JoyButton.A);
            for (int n = 0; n < Math.Abs(goal.X - home.X); n++)
                await ctx.Pad(goal.X > home.X ? JoyButton.DpadRight : JoyButton.DpadLeft);
            for (int n = 0; n < Math.Abs(goal.Y - home.Y); n++)
                await ctx.Pad(goal.Y > home.Y ? JoyButton.DpadDown : JoyButton.DpadUp);
            ctx.Check("full map: the D-pad walks the cursor to a far Tile", main.MapScreen.PadCursor == goal, $"{main.MapScreen.PadCursor} vs {goal}");
            await ctx.Pad(JoyButton.A);
            await g.Until(() => g.Snap.Hero == goal, 8);
            ctx.Check("full map: A travels to a far Tile", g.Snap.Hero == goal && !main.MapScreen.IsOpen(), $"{home} -> {g.Snap.Hero} vs {goal}");
        }
        else
            ctx.Skip("full map: A travels to a far Tile", "no seen floor Tile 3–6 away");

        // A stick held into a wall: the walk ends at it, and the second bump says what it is, once (agent-tester issue 33).
        var from2 = g.Snap.Hero;
        (int X, int Y)? wallWay = null;
        foreach (var (way, _, _) in TileCommands.MoveKeys)
        {
            if (way.X != 0 && way.Y != 0)
                continue;
            for (int n = 1; n <= 6; n++)
            {
                var t = new TilePos(from2.X + way.X * n, from2.Y + way.Y * n);
                if (!t.InBounds || g.Snap.GClass[t.Index] != (byte)GlyphClass.Terrain)
                    break;
                if (g.Snap.Terrain[t.Index] == (byte)TerrainKind.Wall)
                {
                    wallWay = (way.X, way.Y);
                    break;
                }
                if (g.Snap.Terrain[t.Index] != (byte)TerrainKind.Floor)
                    break;
            }
            if (wallWay != null)
                break;
        }
        if (wallWay is var (wx, wy))
        {
            await ctx.PadHold(3.0, x: wx, y: wy);
            await g.NextSnap(0.5);
            int walls = main.Messages.Lines().Count(l => l.AsString() == "It's a wall.");
            ctx.Check("pad: a stick held into a wall says \"It's a wall.\" once", walls == 1,
                $"{walls} in {string.Join(" | ", main.Messages.Lines())}");
        }
        else
            ctx.Skip("pad: a stick held into a wall says \"It's a wall.\" once", "no wall in a straight line of floor from the Hero");

        await CameraZoom(ctx, g);
        await HeldOntoStairs(ctx, g);
        await g.End();
        await HeldIntoAFight(ctx);
    }

    /// <summary>A stick held across the stairs stops on them (agent-tester issue 48: the held walk overshot).</summary>
    private static async Task HeldOntoStairs(TestContext ctx, GameSession g)
    {
        const string name = "pad: a stick held across the stairs stops on them";
        var snap = g.Snap;
        bool Floor(TilePos t) => t.InBounds && snap.Terrain[t.Index] == (byte)TerrainKind.Floor
            && snap.Monsters[t.Index] < 0 && MapConstants.Known(snap.Flags, t.Index);
        var stairs = Enumerable.Range(0, snap.Terrain.Length).Select(TilePos.FromIndex)
            .FirstOrDefault(t => snap.Terrain[t.Index] is (byte)TerrainKind.StairsUp or (byte)TerrainKind.StairsDown);
        var way = TileCommands.MoveKeys.Select(m => m.Step).FirstOrDefault(d => d.X * d.Y == 0
            && Floor(stairs - d) && Floor(stairs + d) && Floor(stairs + d + d));
        if (stairs == default || way == default)
        {
            ctx.Skip(name, "no stairs with open floor on both sides in a line");
            return;
        }
        var from = stairs - way;
        g.Main.Bridge.SendClick(from.X, from.Y);
        if (!await g.Until(() => g.Snap.Hero == from && !g.Main.Awaiting(), 10))
        {
            ctx.Skip(name, $"the travel to {from} ended at {g.Snap.Hero}");
            return;
        }
        await g.Quiet(0.5);
        await ctx.PadHold(2.0, x: way.X, y: way.Y);
        await g.Quiet(0.5);
        ctx.Check(name, g.Snap.Hero == stairs, $"from {from} toward {way}: stairs {stairs}, Hero at {g.Snap.Hero}");
    }

    /// <summary>
    /// A stick held into a fight stops once the Hero is hurt (agent-tester issue 28, developer's choice 2a: any HP loss):
    /// no turn passes after the Snapshot that shows the hurt until the stick comes back to the centre.
    /// </summary>
    private static async Task HeldIntoAFight(TestContext ctx)
    {
        const string name = "pad: a held stick stops attacking once the Hero is hurt";
        var g = await ctx.StartGame("pad", ctx.Rt("test_runtime_pad_hurt"), TestContext.WideSize,
            m => { m.Seed = Seed; m.DebugMode = true; });
        if (g == null)
            return;
        g.Main.SendKey(KeyCodes.Ctrl('g'));
        await g.Until(() => g.Snap.TextInput != null);
        g.Main.Bridge.SendText("orc-captain"); // wizard mode's ^G: a hostile beside the Hero that hits often and lasts a few blows
        await g.NextSnap();
        var hero = g.Snap.Hero;
        (int Dx, int Dy)? toward = null;
        foreach (var (way, _, _) in TileCommands.MoveKeys)
        {
            var t = new TilePos(hero.X + way.X, hero.Y + way.Y);
            if (t.InBounds && g.Snap.GClass[t.Index] == (byte)GlyphClass.Monster
                && Hostiles.IsHostileName(NetHack3D.Bridge.NetHackBridgeClient.GlyphName(g.Snap.Glyphs[t.Index])))
            {
                toward = (way.X, way.Y);
                break;
            }
        }
        if (toward is not var (dx, dy))
        {
            ctx.Skip(name, "no hostile beside the Hero after ^G");
            await g.End();
            return;
        }

        var seen = new System.Collections.Generic.List<(int Hp, int Turn)>();
        void Note(Snapshot s)
        {
            if (!s.Step)
                seen.Add((s.Hp, StatusLine.Turn(s)));
        }
        g.Main.Bridge.SnapshotReceived += Note;
        await ctx.PadHold(3.0, x: dx, y: dy); // about 15 repeats if nothing stopped it
        await g.NextSnap(0.5);
        g.Main.Bridge.SnapshotReceived -= Note;

        int hurt = Enumerable.Range(1, Math.Max(0, seen.Count - 1)).FirstOrDefault(i => seen[i].Hp < seen[i - 1].Hp);
        if (hurt == 0)
            ctx.Skip(name, $"the Hero wasn't hurt in the hold: {string.Join(" ", seen.Select(s => $"{s.Hp}@{s.Turn}"))}; said {string.Join(" | ", g.Said.TakeLast(12))}");
        else
            ctx.Check(name, seen.Skip(hurt + 1).All(s => s.Turn == seen[hurt].Turn),
                string.Join(" ", seen.Select(s => $"{s.Hp}@{s.Turn}")));
        await g.End();
    }

    /// <summary>The player's zoom (agent-tester issue 07): the right stick, the wheel and two fingers on the map.</summary>
    private static async Task CameraZoom(TestContext ctx, GameSession g)
    {
        var main = g.Main;
        var cam = main.Cam;
        cam.ResetPlayerZoom();
        Input.ParseInputEvent(new InputEventJoypadMotion { Axis = JoyAxis.RightY, AxisValue = 1 });
        await ctx.WaitSeconds(0.3, realTime: true);
        Input.ParseInputEvent(new InputEventJoypadMotion { Axis = JoyAxis.RightY, AxisValue = 0 });
        await ctx.WaitFrame();
        ctx.Check("pad: the right stick down pulls the camera back", cam.PlayerZoom > 1.1f, $"{cam.PlayerZoom}");

        float back = cam.PlayerZoom;
        var mid = (Vector2)ctx.Root.Size * new Vector2(0.5f, 0.3f);
        ctx.Root.PushInput(new InputEventMouseButton { ButtonIndex = MouseButton.WheelUp, Pressed = true, Position = mid, GlobalPosition = mid, Factor = 1 });
        ctx.Check("pad: the wheel up brings it in", cam.PlayerZoom < back - 0.05f, $"{back} -> {cam.PlayerZoom}");

        back = cam.PlayerZoom;
        ctx.Root.PushInput(new InputEventScreenTouch { Index = 0, Pressed = true, Position = mid - new Vector2(50, 0) });
        ctx.Root.PushInput(new InputEventScreenTouch { Index = 1, Pressed = true, Position = mid + new Vector2(50, 0) });
        ctx.Root.PushInput(new InputEventScreenDrag { Index = 1, Position = mid + new Vector2(20, 0) });
        ctx.Root.PushInput(new InputEventScreenTouch { Index = 1, Pressed = false, Position = mid + new Vector2(20, 0) });
        ctx.Root.PushInput(new InputEventScreenTouch { Index = 0, Pressed = false, Position = mid - new Vector2(50, 0) });
        ctx.Check("pad: fingers pinched together on the map pull it back, and lifted, tap nothing",
            cam.PlayerZoom > back + 0.05f && !main.Ring.IsOpen(), $"{back} -> {cam.PlayerZoom}");
        cam.ResetPlayerZoom();
        await ctx.WaitFrame();
    }
}
