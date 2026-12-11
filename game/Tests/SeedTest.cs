using System.Linq;
using System.Threading.Tasks;
using Godot;
using NetHack3D.Core;

namespace NetHack3D.Tests;

/// <summary>The same seed makes the same first level and Hero; another seed makes another level.</summary>
public static class SeedTest
{
    public static async Task Run(TestContext ctx)
    {
        var a = await Play(ctx, "test_runtime_seed_a", 7);
        var b = await Play(ctx, "test_runtime_seed_b", 7);
        var c = await Play(ctx, "test_runtime_seed_c", 8);
        ctx.Check("seed: the three seeded games started", a != null && b != null && c != null);
        if (a == null || b == null || c == null)
            return;
        ctx.Check("seed: the same seed gives the same terrain", a.Terrain.SequenceEqual(b.Terrain));
        ctx.Check("seed: the same seed gives the same Hero Tile", a.Hero == b.Hero, $"{a.Hero} {b.Hero}");
        ctx.Check("seed: another seed gives other terrain", !a.Terrain.SequenceEqual(c.Terrain));
    }

    private static async Task<Snapshot?> Play(TestContext ctx, string rt, ulong seed)
    {
        var game = await ctx.StartGame("seed", ctx.Rt(rt), TestContext.DefaultSize, m => m.Seed = seed);
        if (game == null)
            return null;
        var snap = game.Snap;
        await game.End();
        return snap;
    }
}
