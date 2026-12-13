using System.Linq;
using System.Threading.Tasks;
using Godot;
using NetHack3D.Core;

namespace NetHack3D.Tests;

/// <summary>
/// A locked door with the real Core in debug mode (.scratch/locked-door/spec.md): #wizloaddes builds a
/// small room round the Hero with a locked door east of him. Walking into it with a key says NetHack's words and
/// opens nothing (issue 40); with the stick it opens the Command ring on it (Kick, Check for traps); with a key
/// wished for, Unlock too, and a click on it unlocks the door (Apply → the key → direction → "Unlock it?" y,
/// answered for the player). Kick reaches the Core. A click on a closed door beside the Hero opens it.
/// </summary>
public static class DoorTest
{
    public static async Task Run(TestContext ctx)
    {
        var g = await ctx.StartGame("door", ctx.Rt("test_runtime_door"), TestContext.DefaultSize, m => m.DebugMode = true);
        if (g == null)
            return;
        var main = g.Main;

        async Task<TilePos> BuildRoom(string state = "locked")
        {
            var hero = g.Snap.Hero;
            string lua = "des.level_init({ style = \"solidfill\", fg = \" \" });\n"
                + "des.level_flags(\"noflip\");\n"
                + $"des.map({{ x = {hero.X - 2}, y = {hero.Y - 1}, map = [[\n----\n|..|\n----]] }});\n"
                + $"des.door(\"{state}\", 3, 1);\n";
            using (var f = Godot.FileAccess.Open(main.RuntimeDir + "/doortest.lua", Godot.FileAccess.ModeFlags.Write))
                f.StoreString(lua);
            main.SendKey('#');
            await g.Until(() => g.Snap.TextInput != null);
            main.Bridge.SendText("wizloaddes");
            await g.Until(() => g.Snap.TextInput is { Kind: TextInputRequest.GetLine });
            main.Bridge.SendText("doortest");
            await ctx.WaitSeconds(0.5);
            main.SendKey(KeyCodes.Ctrl('f')); // the new level in view (the load doesn't redraw)
            var door = hero + new TilePos(1, 0);
            await g.Until(() => (TerrainKind)g.Snap.Terrain[door.Index] == TerrainKind.DoorClosed);
            // The load may leave the Hero a step west, the pet between him and the door: step up to it (a swap).
            for (int i = 0; i < 3 && g.Snap.Hero != door - new TilePos(1, 0); i++)
            {
                var at = g.Snap.Hero;
                main.SendKey('l');
                await g.Until(() => g.Snap.Hero != at);
            }
            g.Said.Clear();
            return door;
        }

        // The stick pushed east into the door, once.
        async Task StickEast()
        {
            await ctx.PadHold(0.12, x: 1);
            await g.Until(() => main.Ring.IsOpen() || g.Said.Count > 0);
        }

        // ── a key's bump opens the ring on the door (developer's choice 2026-12-12) ──
        var door = await BuildRoom();
        ctx.Check("door: #wizloaddes puts a closed door east of the Hero",
            (TerrainKind)g.Snap.Terrain[door.Index] == TerrainKind.DoorClosed, string.Join(" | ", g.Said.TakeLast(4)));
        g.Said.Clear();
        await ctx.Key(Godot.Key.L);
        await g.Until(() => main.Ring.IsOpen());
        ctx.Check("door: walking into it with a key says locked", g.Said.Contains(LockedDoors.Message), string.Join(" | ", g.Said));
        ctx.Check("door: the ring opens on its own: Kick, Check for traps, More…",
            main.Ring.IsOpen() && main.Ring.Labels().Select(v => v.AsString()).SequenceEqual(new[] { "Kick", "Check for traps", "More…" }),
            string.Join(",", main.Ring.Labels()));

        // ── a count typed while that ring shows is the game's: 20s searches 20 turns (issue 40) ──
        int turn0 = StatusLine.Turn(g.Snap);
        await ctx.Key(Godot.Key.Key2, '2');
        await ctx.Key(Godot.Key.Key0, '0');
        await ctx.Key(Godot.Key.S);
        await g.Until(() => StatusLine.Turn(g.Snap) >= turn0 + 20, 15);
        ctx.Check("door: 2 0 s typed over the door's ring closes it and searches 20 turns",
            !main.Ring.IsOpen() && StatusLine.Turn(g.Snap) >= turn0 + 20, $"turn {turn0} -> {StatusLine.Turn(g.Snap)}");

        // ── the stick's bump opens it too ──
        g.Said.Clear();
        await StickEast();
        await g.Until(() => main.Ring.IsOpen());
        ctx.Check("door: the stick's bump opens the ring too", main.Ring.IsOpen() && g.Said.Contains(LockedDoors.Message),
            string.Join(" | ", g.Said));

        // ── with a key, Unlock ──
        main.Ring.Close();
        main.SendKey(KeyCodes.Ctrl('w'));
        await g.Until(() => g.Snap.TextInput != null);
        main.Bridge.SendText("blessed skeleton key");
        ctx.Check("door: a key wished for", await g.Until(() => g.Snap.Invent.Any(it => it.Name.Contains("key"))),
            string.Join(",", g.Snap.Invent.Select(it => it.Name)));
        g.Said.Clear();
        await StickEast();
        await g.Until(() => main.Ring.IsOpen());
        var labels = main.Ring.Labels().Select(v => v.AsString()).ToList();
        ctx.Check("door: with a key the ring offers Unlock second", labels.IndexOf("Unlock") == 1, string.Join(",", labels));
        await ctx.Click(main.Ring.EntryPoint(1));
        ctx.Check("door: Unlock unlocks, every question answered",
            await g.Until(() => g.Said.Contains(LockedDoors.Unlocked), 15), string.Join(" | ", g.Said));
        ctx.Check("door: no question left open", g.Snap.Prompt == "" && g.Snap.Menu == null && !main.Ring.IsOpen(), g.Snap.Prompt);
        g.Said.Clear();
        main.SendKey('l');
        await g.Until(() => (TerrainKind)g.Snap.Terrain[door.Index] != TerrainKind.DoorClosed || g.Said.Count > 0);
        ctx.Check("door: now walking into it opens it, no ring",
            !g.Said.Contains(LockedDoors.Message) && !main.Ring.IsOpen(), string.Join(" | ", g.Said));

        // ── Kick reaches the Core ──
        door = await BuildRoom();
        g.Said.Clear();
        await StickEast();
        await g.Until(() => main.Ring.IsOpen());
        await ctx.Click(main.Ring.EntryPoint(0));
        bool Kicked() => g.Said.Any(m => m.Contains("Whamm", System.StringComparison.OrdinalIgnoreCase) || m.Contains("Thwack") || m.Contains("crashes open")
            || m.Contains("shatters"));
        await g.Until(Kicked);
        ctx.Check("door: Kick kicks the door", Kicked(), string.Join(" | ", g.Said));

        // ── on the pad the game's ring opens with Kick aimed: a push and Ⓐ kick (issue 83) ──
        door = await BuildRoom();
        g.Said.Clear();
        await StickEast();
        await g.Until(() => main.Ring.IsOpen());
        var aimed = main.Ring.Drawn().Entries.Where(e => e.Aimed).Select(e => e.Label).ToList();
        ctx.Check("door: on the pad the game's ring opens with Kick aimed", aimed.Count == 1 && aimed[0] == Commands.Kick.Label, string.Join(",", aimed));
        await ctx.Pad(JoyButton.A);
        await g.Until(Kicked);
        ctx.Check("door: then Ⓐ kicks: two presses a kick", Kicked() && !main.Ring.IsOpen(), string.Join(" | ", g.Said));

        // ── the ring remembers its last pick: Unlock picked on the pad is aimed on the next locked door ──
        door = await BuildRoom();
        await StickEast();
        await g.Until(() => main.Ring.IsOpen());
        await ctx.Pad(JoyButton.DpadRight); // Kick → Unlock (the key wished for above)
        await ctx.Pad(JoyButton.A);
        await g.Until(() => g.Said.Contains(LockedDoors.Unlocked), 15);
        door = await BuildRoom();
        await StickEast();
        await g.Until(() => main.Ring.IsOpen());
        aimed = main.Ring.Drawn().Entries.Where(e => e.Aimed).Select(e => e.Label).ToList();
        ctx.Check("door: the next locked door's ring opens with Unlock, the last pick, aimed", aimed.Count == 1 && aimed[0] == "Unlock",
            string.Join(",", aimed));
        main.Ring.Close();

        // ── a click on a closed door beside the Hero opens it: the click named its direction (issue 39) ──
        door = await BuildRoom("closed");
        g.Said.Clear();
        await ctx.Click(main.Cam.UnprojectPosition(LevelView.TileCentre(door)));
        bool Tried() => (TerrainKind)g.Snap.Terrain[door.Index] != TerrainKind.DoorClosed
            || g.Said.Any(m => m.Contains("door is stuck") || m.Contains("door resists"));
        await g.Until(Tried);
        ctx.Check("door: a click on a closed door beside the Hero opens it, no direction asked",
            Tried() && !main.Ring.IsOpen() && g.Snap.Prompt == "", $"prompt '{g.Snap.Prompt}'; said {string.Join(" | ", g.Said)}");

        await g.End();
        await ctx.WaitSeconds(0.3); // the kicked door's debris and the Core's last words, before the next suite's game
    }
}
