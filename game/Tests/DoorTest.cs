using System.Linq;
using System.Threading.Tasks;
using Godot;
using NetHack3D.Core;

namespace NetHack3D.Tests;

/// <summary>
/// A locked door with the real Core in debug mode (.scratch/locked-door/spec.md): #wizloaddes builds a
/// small room round the Hero with a locked door east of him. Walking into it opens the Command ring on
/// it (Kick, Check for traps); with a key wished for, Unlock too, and its number key unlocks the door
/// (Apply → the key → direction → "Unlock it?" y, answered for the player). Kick reaches the Core.
/// </summary>
public static class DoorTest
{
    public static async Task Run(TestContext ctx)
    {
        var g = await ctx.StartGame("door", ctx.Rt("test_runtime_door"), TestContext.DefaultSize, m => m.DebugMode = true);
        if (g == null)
            return;
        var main = g.Main;

        async Task<TilePos> BuildRoom()
        {
            var hero = g.Snap.Hero;
            string lua = "des.level_init({ style = \"solidfill\", fg = \" \" });\n"
                + "des.level_flags(\"noflip\");\n"
                + $"des.map({{ x = {hero.X - 2}, y = {hero.Y - 1}, map = [[\n----\n|..|\n----]] }});\n"
                + "des.door(\"locked\", 3, 1);\n";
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
            return door;
        }

        // ── the bump opens the ring on the door ──
        var door = await BuildRoom();
        ctx.Check("door: #wizloaddes puts a closed door east of the Hero",
            (TerrainKind)g.Snap.Terrain[door.Index] == TerrainKind.DoorClosed, string.Join(" | ", g.Said.TakeLast(4)));
        g.Said.Clear();
        main.SendKey('l');
        await g.Until(() => main.Ring.IsOpen());
        ctx.Check("door: walking into it says locked", g.Said.Contains(LockedDoors.Message), string.Join(" | ", g.Said));
        ctx.Check("door: the ring opens on its own: Kick, Check for traps, More…",
            main.Ring.IsOpen() && main.Ring.Labels().Select(v => v.AsString()).SequenceEqual(new[] { "Kick", "Check for traps", "More…" }),
            string.Join(",", main.Ring.Labels()));

        // ── with a key, Unlock: its number key unlocks the door ──
        main.Ring.Close();
        main.SendKey(KeyCodes.Ctrl('w'));
        await g.Until(() => g.Snap.TextInput != null);
        main.Bridge.SendText("blessed skeleton key");
        ctx.Check("door: a key wished for", await g.Until(() => g.Snap.Invent.Any(it => it.Name.Contains("key"))),
            string.Join(",", g.Snap.Invent.Select(it => it.Name)));
        g.Said.Clear();
        main.SendKey('l');
        await g.Until(() => main.Ring.IsOpen());
        var labels = main.Ring.Labels().Select(v => v.AsString()).ToList();
        ctx.Check("door: with a key the ring offers Unlock second", labels.IndexOf("Unlock") == 1, string.Join(",", labels));
        ctx.Root.PushInput(TestContext.KeyEvent(Godot.Key.Key2, '2'));
        ctx.Check("door: 2 unlocks, every question answered",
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
        main.SendKey('l');
        await g.Until(() => main.Ring.IsOpen());
        ctx.Root.PushInput(TestContext.KeyEvent(Godot.Key.Key1, '1'));
        bool Kicked() => g.Said.Any(m => m.Contains("Whamm", System.StringComparison.OrdinalIgnoreCase) || m.Contains("Thwack") || m.Contains("crashes open")
            || m.Contains("shatters"));
        await g.Until(Kicked);
        ctx.Check("door: 1 kicks the door", Kicked(), string.Join(" | ", g.Said));

        await g.End();
        await ctx.WaitSeconds(0.3); // the kicked door's debris and the Core's last words, before the next suite's game
    }
}
