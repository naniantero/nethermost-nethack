using System.Threading.Tasks;
using Godot;
using NetHack3D.Core;

namespace NetHack3D.Tests;

/// <summary>
/// Renders the 3D view at Brightness 1.0, 1.3, 1.6 and 2.0 (Settings' Display page, agent-tester issue 07): a lit room with the Hero,
/// a remembered corridor and a remembered room out of sight, for judging the range.
/// Run: OUT=/abs/dir godot-mono --path game --resolution 1280x800 -s res://Tests/BrightnessShowcase.cs
/// Writes OUT/brightness_&lt;width&gt;_&lt;gamma&gt;.png.
/// </summary>
public partial class BrightnessShowcase : SceneTree
{
    public override void _Initialize() => Callable.From(Run).CallDeferred();

    private async void Run()
    {
        string outDir = OS.GetEnvironment("OUT");
        var main = (Main)GD.Load<PackedScene>("res://main.tscn").Instantiate();
        var ctx = new TestContext(this);
        main.RuntimeDir = ctx.Rt("preview_runtime_brightness");
        TestContext.WipeDir(main.RuntimeDir);
        main.HintsPath = ctx.RunFile("preview_hints_brightness");
        new NewcomerHints(ProjectSettings.GlobalizePath(main.HintsPath)).TurnOff();
        main.BrightnessPath = ctx.RunFile("preview_display_brightness");
        System.IO.File.Delete(ProjectSettings.GlobalizePath(main.BrightnessPath));
        Root.AddChild(main);
        for (int i = 0; i < 240 && main.Level.HeroTile.X < 0; i++)
            await Frame();
        for (int i = 0; i < 20; i++)
            await Frame();
        main.GetNode("Bridge").ProcessMode = Node.ProcessModeEnum.Disabled; // no more real Snapshots

        var (terrain, flags) = TestContext.Room(30, 6, 38, 12);
        const TileFlags remembered = TileFlags.Seen;
        void Remember(int x, int y, TerrainKind t)
        {
            int i = new TilePos(x, y).Index;
            terrain[i] = (byte)t;
            flags[i] = (byte)remembered;
        }
        for (int y = 4; y <= 14; y++) // a remembered room east, out of sight
            for (int x = 46; x <= 54; x++)
                Remember(x, y, y == 4 || y == 14 || x == 46 || x == 54 ? TerrainKind.Wall : TerrainKind.Floor);
        Remember(38, 9, TerrainKind.Doorway);
        for (int x = 39; x <= 45; x++) // a remembered corridor between them
            Remember(x, 9, TerrainKind.Corridor);
        Remember(46, 9, TerrainKind.Doorway);
        for (int y = 12; y <= 16; y++) // and one going south from the east room's corner
            Remember(42, y, TerrainKind.Corridor);
        for (int x = 42; x <= 46; x++)
            Remember(x, 12, TerrainKind.Corridor);
        var s = TestContext.MakeSnap(terrain, flags, new Vector2I(36, 9));
        main.Level.Apply(s, 0.0f);

        int width = (int)Root.GetVisibleRect().Size.X;
        main.Cam.Follow(new Vector3(40, 0, 9.5f));
        foreach (float gamma in new[] { 1.0f, 1.3f, 1.6f, 2.0f })
        {
            main.Settings.SetBrightness(gamma);
            for (int i = 0; i < 60; i++)
                await Frame();
            Root.GetTexture().GetImage().SavePng($"{outDir}/brightness_{width}_{gamma:0.0}.png");
        }

        main.QueueFree();
        await Frame();
        ctx.RemoveRunPaths();
        Quit(0);
    }

    private SignalAwaiter Frame() => ToSignal(this, SceneTree.SignalName.ProcessFrame);
}
