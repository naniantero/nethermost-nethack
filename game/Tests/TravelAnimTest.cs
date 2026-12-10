using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Godot;
using NetHack3D.Core;

namespace NetHack3D.Tests;

public static class TravelAnimTest
{
    private const string Rt = "user://test_travel_anim";

    public static async Task Run(TestContext ctx)
    {
        TestContext.WipeDir(Rt);
        var main = GD.Load<PackedScene>("res://main.tscn").Instantiate<Main>();
        main.RuntimeDir = Rt;
        ctx.Root.AddChild(main);

        Snapshot? snap = null;
        var batch = new List<Snapshot>();
        int count = 0;
        main.Bridge.SnapshotReceived += (s, _) =>
        {
            snap = s;
            batch.Add(s);
            count++;
        };

        async Task<bool> NextFinal(double timeout = 5.0)
        {
            int before = count;
            ulong end = Time.GetTicksMsec() + (ulong)(timeout * 1000.0);
            while ((count == before || (snap != null && snap.Step)) && Time.GetTicksMsec() < end)
                await ctx.WaitFrame();
            return count != before && snap != null && !snap.Step;
        }

        TilePos FarthestFloor(Snapshot s, TilePos from)
        {
            int best = 0;
            var target = new TilePos(-1, -1);
            for (int i = 0; i < s.Terrain.Length; i++)
            {
                var p = new TilePos(i % MapConstants.Cols, i / MapConstants.Cols);
                int d = Math.Max(Math.Abs(p.X - from.X), Math.Abs(p.Y - from.Y));
                if ((TerrainKind)s.Terrain[i] == TerrainKind.Floor
                    && (s.Flags[i] & (byte)TileFlags.CanSee) != 0
                    && s.Monsters[i] < 0 && d > best)
                {
                    best = d;
                    target = p;
                }
            }
            return target;
        }

        bool ok = await NextFinal();
        ctx.Check("travel: Core starts", ok);
        if (!ok || snap == null)
        {
            main.QueueFree();
            return;
        }

        var start = snap.Hero;
        var target = FarthestFloor(snap, start);
        ctx.Check("travel: found distant floor tile", target.X >= 0 && Math.Max(Math.Abs(target.X - start.X), Math.Abs(target.Y - start.Y)) >= 2, $"{start} -> {target}");

        batch.Clear();
        main.Bridge.SendClick(target.X, target.Y);
        await NextFinal();
        if (batch.Count < 2)
        {
            start = snap.Hero;
            target = FarthestFloor(snap, start);
            batch.Clear();
            main.Bridge.SendClick(target.X, target.Y);
            await NextFinal();
        }

        int stepCount = 0;
        var prev = start;
        bool contiguous = true;
        foreach (var s in batch)
        {
            if (s.Step) stepCount++;
            int d = Math.Max(Math.Abs(s.Hero.X - prev.X), Math.Abs(s.Hero.Y - prev.Y));
            if (d > 1) contiguous = false;
            prev = s.Hero;
        }
        ctx.Check("travel: emits intermediate step Snapshots", stepCount >= 1, $"batch={batch.Count} steps={stepCount}");
        ctx.Check("travel: final Snapshot not marked step", !batch[^1].Step);
        ctx.Check("travel: each step moves at most 1 Tile", contiguous);
        ctx.Check("travel: main queues steps", main.IsStepping());

        var drawnEarly = main.Level.HeroDrawnPosition();
        var destV = new Vector3(snap.Hero.X, 0, snap.Hero.Y);
        ctx.Check("travel: Hero not teleported on frame 1", drawnEarly.DistanceTo(destV) > 0.9f, $"{drawnEarly} vs {destV}");

        ulong deadline = Time.GetTicksMsec() + 5000;
        while (main.IsStepping() && Time.GetTicksMsec() < deadline)
            await ctx.WaitFrame();
        ctx.Check("travel: step playback finishes", !main.IsStepping());
        await ctx.WaitSeconds(Main.TravelStep + 0.08);
        ctx.Check("travel: Hero reaches destination", main.Level.HeroDrawnPosition().DistanceTo(destV) < 0.05f);

        var target2 = FarthestFloor(snap, snap.Hero);
        batch.Clear();
        main.Bridge.SendClick(target2.X, target2.Y);
        await NextFinal();
        if (main.IsStepping())
        {
            main.FlushSteps();
            ctx.Check("travel: flush_steps stops stepping", !main.IsStepping());
            ctx.Check("travel: flush_steps moves level hero to final tile",
                main.Level.HeroTile.X == snap.Hero.X && main.Level.HeroTile.Y == snap.Hero.Y);
        }
        else
        {
            const string why = "the second travel finished before the flush";
            ctx.Skip("travel: flush_steps stops stepping", why);
            ctx.Skip("travel: flush_steps moves level hero to final tile", why);
        }

        main.AnimateMovement = false;
        var target3 = FarthestFloor(snap, snap.Hero);
        batch.Clear();
        main.Bridge.SendClick(target3.X, target3.Y);
        await NextFinal();
        ctx.Check("travel: with movement animation off, no steps queue", !main.IsStepping());
        var dest3 = new Vector3(snap.Hero.X, 0, snap.Hero.Y);
        ctx.Check("travel: with movement animation off, the Hero snaps", main.Level.HeroDrawnPosition().DistanceTo(dest3) < 0.01f);

        main.Bridge.SaveAndStop();
        main.QueueFree();
        await ctx.WaitFrame();
    }
}
