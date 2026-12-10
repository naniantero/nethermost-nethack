using System.Collections.Generic;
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
    private const string Rt = "user://test_runtime_door";

    private static InputEventKey Digit(int n) => new()
    {
        Pressed = true, Keycode = Godot.Key.Key0 + n, Unicode = (uint)('0' + n),
    };

    public static async Task Run(TestContext ctx)
    {
        TestContext.WipeDir(Rt);
        ctx.Root.Size = new Vector2I(1280, 800);
        var main = GD.Load<PackedScene>("res://main.tscn").Instantiate<Main>();
        main.RuntimeDir = Rt;
        main.DebugMode = true;
        ctx.Root.AddChild(main);
        Snapshot? snap = null;
        int count = 0;
        var said = new List<string>();
        main.Bridge.SnapshotReceived += (s, _) =>
        {
            snap = s;
            count++;
            said.AddRange(s.Messages);
        };

        async Task<bool> Until(System.Func<bool> ok, double seconds = 5)
        {
            ulong until = Time.GetTicksMsec() + (ulong)(seconds * 1000);
            while (!(ok() && snap is { Step: false } && !main.IsStepping()) && Time.GetTicksMsec() < until)
                await ctx.WaitFrame();
            await ctx.WaitSeconds(0.1);
            return ok();
        }

        ctx.Check("door: Core starts", await Until(() => snap != null));
        if (snap == null)
        {
            main.QueueFree();
            return;
        }
        HudButton.NoteDevice(new InputEventKey { Pressed = true, Keycode = Godot.Key.Shift });

        async Task<TilePos> BuildRoom()
        {
            var hero = snap!.Hero;
            string lua = "des.level_init({ style = \"solidfill\", fg = \" \" });\n"
                + "des.level_flags(\"noflip\");\n"
                + $"des.map({{ x = {hero.X - 2}, y = {hero.Y - 1}, map = [[\n----\n|..|\n----]] }});\n"
                + "des.door(\"locked\", 3, 1);\n";
            using (var f = Godot.FileAccess.Open(Rt + "/doortest.lua", Godot.FileAccess.ModeFlags.Write))
                f.StoreString(lua);
            main.SendKey('#');
            await Until(() => snap!.TextInput != null);
            main.Bridge.SendText("wizloaddes");
            await Until(() => snap!.TextInput is { Kind: "getlin" });
            main.Bridge.SendText("doortest");
            await ctx.WaitSeconds(0.5);
            main.SendKey(6); // ^F: the new level in view (the load doesn't redraw)
            var door = hero + new TilePos(1, 0);
            await Until(() => (TerrainKind)snap!.Terrain[door.Index] == TerrainKind.DoorClosed);
            return door;
        }

        // ── the bump opens the ring on the door ──
        var door = await BuildRoom();
        ctx.Check("door: #wizloaddes puts a closed door east of the Hero",
            (TerrainKind)snap.Terrain[door.Index] == TerrainKind.DoorClosed, string.Join(" | ", said.TakeLast(4)));
        said.Clear();
        main.SendKey('l');
        await Until(() => main.Ring.IsOpen());
        ctx.Check("door: walking into it says locked", said.Contains(LockedDoors.Message), string.Join(" | ", said));
        ctx.Check("door: the ring opens on its own: Kick, Check for traps, More…",
            main.Ring.IsOpen() && main.Ring.Labels().Select(v => v.AsString()).SequenceEqual(new[] { "Kick", "Check for traps", "More…" }),
            string.Join(",", main.Ring.Labels()));

        // ── with a key, Unlock: its number key unlocks the door ──
        main.Ring.Close();
        main.SendKey(23); // ^W
        await Until(() => snap.TextInput != null);
        main.Bridge.SendText("blessed skeleton key");
        ctx.Check("door: a key wished for", await Until(() => snap.Invent.Any(it => it.Name.Contains("key"))),
            string.Join(",", snap.Invent.Select(it => it.Name)));
        said.Clear();
        main.SendKey('l');
        await Until(() => main.Ring.IsOpen());
        var labels = main.Ring.Labels().Select(v => v.AsString()).ToList();
        ctx.Check("door: with a key the ring offers Unlock second", labels.IndexOf("Unlock") == 1, string.Join(",", labels));
        ctx.Root.PushInput(Digit(2));
        ctx.Check("door: 2 unlocks, every question answered",
            await Until(() => said.Contains(LockedDoors.Unlocked), 15), string.Join(" | ", said));
        ctx.Check("door: no question left open", snap.Prompt == "" && snap.Menu == null && !main.Ring.IsOpen(), snap.Prompt);
        said.Clear();
        main.SendKey('l');
        await Until(() => (TerrainKind)snap.Terrain[door.Index] != TerrainKind.DoorClosed || said.Count > 0);
        ctx.Check("door: now walking into it opens it, no ring",
            !said.Contains(LockedDoors.Message) && !main.Ring.IsOpen(), string.Join(" | ", said));

        // ── Kick reaches the Core ──
        door = await BuildRoom();
        said.Clear();
        main.SendKey('l');
        await Until(() => main.Ring.IsOpen());
        ctx.Root.PushInput(Digit(1));
        bool Kicked() => said.Any(m => m.Contains("Whamm", System.StringComparison.OrdinalIgnoreCase) || m.Contains("crashes open")
            || m.Contains("shatters"));
        await Until(Kicked);
        ctx.Check("door: 1 kicks the door", Kicked(), string.Join(" | ", said));

        main.QueueFree();
        await ctx.WaitSeconds(0.3);
    }
}
