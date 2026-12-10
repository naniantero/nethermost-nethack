using System.Threading.Tasks;
using Godot;

namespace NetHack3D.Tests;

/// <summary>
/// The minimap on a narrow screen: the map frame hides and a map button shows instead, the
/// button opens the full map, and a wide screen brings the map back. Either sits in the bottom-left corner.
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
        ctx.Check("minimap: a wide screen shows the map", !mini.IsCollapsed() && mini.View.IsVisibleInTree());
        ctx.Check("minimap: no map button on a wide screen", !mini.MapButton.IsVisibleInTree());
        float wideHeight = mini.GetGlobalRect().Size.Y;

        ctx.Root.Size = new Vector2I(1000, 620);
        await ctx.WaitFrame();
        await ctx.WaitFrame();
        ctx.Check("minimap: a narrow screen collapses it", mini.IsCollapsed() && !mini.View.IsVisibleInTree());
        ctx.Check("minimap: the map button shows", mini.MapButton.IsVisibleInTree());
        var btn = mini.MapButton.GetGlobalRect();
        ctx.Check("minimap: the collapsed frame is just the map button", mini.GetGlobalRect().Size.Y < wideHeight - 40,
            $"{mini.GetGlobalRect()} vs {wideHeight}");
        ctx.Check("minimap: the map button sits in the bottom-left corner",
            Mathf.Abs(btn.Position.X - HudTheme.Edge) < 1 && Mathf.Abs(btn.End.Y - (ctx.Root.Size.Y - HudTheme.Edge)) < 1, $"{btn}");

        mini.MapButton.EmitSignal(BaseButton.SignalName.Pressed);
        await ctx.WaitFrame();
        ctx.Check("minimap: the map button opens the full map", main.MapScreen.IsOpen());
        mini.MapButton.EmitSignal(BaseButton.SignalName.Pressed);
        await ctx.WaitFrame();
        ctx.Check("minimap: the map button closes it again", !main.MapScreen.IsOpen());

        ctx.Root.Size = new Vector2I(1600, 900);
        await ctx.WaitFrame();
        await ctx.WaitFrame();
        ctx.Check("minimap: a wide screen brings the map back",
            !mini.IsCollapsed() && mini.View.IsVisibleInTree() && !mini.MapButton.IsVisibleInTree());

        main.QueueFree();
        await ctx.WaitFrame();
    }
}
