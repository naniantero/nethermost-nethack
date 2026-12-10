using System.Threading.Tasks;
using Godot;

namespace NetHack3D.Tests;

/// <summary>
/// The minimap: a view only, in the bottom-left corner clear of the vitals; a screen too narrow for it
/// (under Minimap.FITS) hides it, and a wide one brings it back.
/// </summary>
public static class MinimapTest
{
    private const string Rt = "user://test_runtime_minimap";

    public static async Task Run(TestContext ctx)
    {
        TestContext.WipeDir(Rt);
        ctx.Root.Size = new Vector2I(1600, 900);
        var main = GD.Load<PackedScene>("res://main.tscn").Instantiate<Main>();
        main.RuntimeDir = Rt;
        ctx.Root.AddChild(main);

        int count = 0;
        main.Bridge.SnapshotReceived += (_, _) => count++;
        ulong end = Time.GetTicksMsec() + 5000;
        while (count == 0 && Time.GetTicksMsec() < end)
            await ctx.WaitFrame();
        await ctx.WaitFrame();
        ctx.Check("minimap: Core starts", count > 0);

        var mini = main.Minimap;
        ctx.Root.Size = new Vector2I(1920, 1080);
        await ctx.WaitFrame();
        await ctx.WaitFrame();
        ctx.Check("minimap: a wide screen shows the map", mini.View.IsVisibleInTree());
        var r = mini.GetGlobalRect();
        ctx.Check("minimap: it sits in the bottom-left corner",
            Mathf.Abs(r.Position.X - HudTheme.Edge) < 1 && Mathf.Abs(r.End.Y - (ctx.Root.Size.Y - HudTheme.Edge)) < 1, $"{r}");
        ctx.Check("minimap: PanelGap clear of the vitals' status icons' room",
            ctx.Root.Size.X / 2.0f - Vitals.LeftReach - r.End.X >= HudTheme.PanelGap - 1, $"{r}");
        ctx.Check("minimap: a view only, clicks don't travel", !mini.View.Interactive && main.MapScreen.View.Interactive);

        ctx.Root.Size = new Vector2I((int)Minimap.FITS - 1, 900);
        await ctx.WaitFrame();
        await ctx.WaitFrame();
        ctx.Check("minimap: a screen too narrow for it hides it", !mini.IsVisibleInTree());

        ctx.Root.Size = new Vector2I(1920, 1080);
        await ctx.WaitFrame();
        await ctx.WaitFrame();
        ctx.Check("minimap: a wide screen brings it back", mini.View.IsVisibleInTree());

        main.QueueFree();
        await ctx.WaitFrame();
    }
}
