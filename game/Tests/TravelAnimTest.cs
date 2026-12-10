using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Godot;
using NetHack3D.Core;

namespace NetHack3D.Tests;

public static class TravelAnimTest
{
    public static async Task Run(TestContext ctx)
    {
        var g = await ctx.StartGame("travel", ctx.Rt("test_travel_anim"), TestContext.DefaultSize);
        if (g == null)
            return;
        var main = g.Main;
        var batch = new List<Snapshot>();
        main.Bridge.SnapshotReceived += (s, _) => batch.Add(s);

        // The final Snapshot of a travel, not waiting for Main to play its steps back: the checks below watch that.
        Task<bool> NextFinal() => g.NextSnap(waitSteps: false, extraFrames: 0);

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

        var start = g.Snap.Hero;
        var target = FarthestFloor(g.Snap, start);
        ctx.Check("travel: found distant floor tile", target.X >= 0 && Math.Max(Math.Abs(target.X - start.X), Math.Abs(target.Y - start.Y)) >= 2, $"{start} -> {target}");

        batch.Clear();
        main.Bridge.SendClick(target.X, target.Y);
        await NextFinal();
        if (batch.Count < 2)
        {
            start = g.Snap.Hero;
            target = FarthestFloor(g.Snap, start);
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
        var destV = new Vector3(g.Snap.Hero.X, 0, g.Snap.Hero.Y);
        ctx.Check("travel: Hero not teleported on frame 1", drawnEarly.DistanceTo(destV) > 0.9f, $"{drawnEarly} vs {destV}");

        ulong deadline = Time.GetTicksMsec() + 5000;
        while (main.IsStepping() && Time.GetTicksMsec() < deadline)
            await ctx.WaitFrame();
        ctx.Check("travel: step playback finishes", !main.IsStepping());
        await ctx.WaitSeconds(Main.TravelStep + 0.08);
        ctx.Check("travel: Hero reaches destination", main.Level.HeroDrawnPosition().DistanceTo(destV) < 0.05f);

        var target2 = FarthestFloor(g.Snap, g.Snap.Hero);
        batch.Clear();
        main.Bridge.SendClick(target2.X, target2.Y);
        await NextFinal();
        if (main.IsStepping())
        {
            main.FlushSteps();
            ctx.Check("travel: flush_steps stops stepping", !main.IsStepping());
            ctx.Check("travel: flush_steps moves level hero to final tile",
                main.Level.HeroTile.X == g.Snap.Hero.X && main.Level.HeroTile.Y == g.Snap.Hero.Y);
        }
        else
        {
            const string why = "the second travel finished before the flush";
            ctx.Skip("travel: flush_steps stops stepping", why);
            ctx.Skip("travel: flush_steps moves level hero to final tile", why);
        }

        main.AnimateMovement = false;
        var target3 = FarthestFloor(g.Snap, g.Snap.Hero);
        batch.Clear();
        main.Bridge.SendClick(target3.X, target3.Y);
        await NextFinal();
        ctx.Check("travel: with movement animation off, no steps queue", !main.IsStepping());
        var dest3 = new Vector3(g.Snap.Hero.X, 0, g.Snap.Hero.Y);
        ctx.Check("travel: with movement animation off, the Hero snaps", main.Level.HeroDrawnPosition().DistanceTo(dest3) < 0.01f);

        main.Bridge.SaveAndStop();
        await g.End();
    }
}
