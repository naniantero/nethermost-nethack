using System.Threading.Tasks;
using Godot;

namespace NetHack3D.Tests;

/// <summary>
/// The minimap: a view only, in the bottom-left corner clear of the vitals; a screen too narrow for it
/// (under Minimap.FITS) hides it, and a wide one brings it back.
/// </summary>
public static class MinimapTest
{
    public static async Task Run(TestContext ctx)
    {
        var g = await ctx.StartGame("minimap", ctx.Rt("test_runtime_minimap"), TestContext.WideSize);
        if (g == null)
            return;
        var main = g.Main;

        var mini = main.Minimap;
        ctx.Root.Size = new Vector2I(1920, 1080);
        await ctx.Settle();
        ctx.Check("minimap: a wide screen shows the map", mini.View.IsVisibleInTree());
        var r = mini.GetGlobalRect();
        ctx.Check("minimap: it sits in the bottom-left corner",
            Mathf.Abs(r.Position.X - HudTheme.Edge) < 1 && Mathf.Abs(r.End.Y - (ctx.Root.Size.Y - HudTheme.Edge)) < 1, $"{r}");
        ctx.Check("minimap: PanelGap clear of the vitals' status icons' room",
            ctx.Root.Size.X / 2.0f - Vitals.LeftReach - r.End.X >= HudTheme.PanelGap - 1, $"{r}");
        ctx.Check("minimap: a view only, clicks don't travel", !mini.View.Interactive && main.MapScreen.View.Interactive);

        ctx.Root.Size = new Vector2I((int)Minimap.FITS - 1, 900);
        await ctx.Settle();
        ctx.Check("minimap: a screen too narrow for it hides it", !mini.IsVisibleInTree());

        ctx.Root.Size = new Vector2I(1920, 1080);
        await ctx.Settle();
        ctx.Check("minimap: a wide screen brings it back", mini.View.IsVisibleInTree());

        await g.End();
    }
}
