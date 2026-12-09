using System.Threading.Tasks;
using Godot;

namespace NetHack3D.Tests;

/// <summary>
/// The minimap on a narrow screen: the map frame hides and a map button shows beside Menu, the
/// button opens the full map, and a wide screen brings the map back. The Inventory column
/// starts under the frame either way.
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
        float wideBottom = mini.GetGlobalRect().End.Y;
        ctx.Check("minimap: the inventory column starts under the frame",
            main.Inventory.ShownRect().Position.Y > wideBottom, $"{main.Inventory.ShownRect()} vs {wideBottom}");

        ctx.Root.Size = new Vector2I(1000, 620);
        await ctx.WaitFrame();
        await ctx.WaitFrame();
        ctx.Check("minimap: a narrow screen collapses it", mini.IsCollapsed() && !mini.View.IsVisibleInTree());
        ctx.Check("minimap: the map button shows", mini.MapButton.IsVisibleInTree());
        float narrowBottom = mini.GetGlobalRect().End.Y;
        ctx.Check("minimap: the collapsed frame is shorter", narrowBottom < wideBottom - 40,
            $"{narrowBottom} vs {wideBottom}");
        var shown = main.Inventory.ShownRect();
        ctx.Check("minimap: the Pack tab moves up under the collapsed frame",
            shown.Position.Y > narrowBottom && shown.Position.Y < narrowBottom + 40, $"{shown} vs {narrowBottom}");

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
