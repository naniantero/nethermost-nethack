using Godot;
using NetHack3D.Core;

namespace NetHack3D.Tests;

/// <summary>
/// Renders the game camera at several zooms over a big lit room with doors and remembered corridors (agent-tester
/// issue 07: "the 3D camera hides much of the room"), HUD on, for judging the default distance.
/// Run: OUT=/abs/dir [MOBILE=1] godot-mono --path game --resolution 1280x800 -s res://Tests/CameraShowcase.cs
/// Writes OUT/camera_&lt;width&gt;_&lt;zoom&gt;.png and OUT/camera_&lt;width&gt;_settings.png (Settings → Display at the last zoom).
/// </summary>
public partial class CameraShowcase : SceneTree
{
    public override void _Initialize() => Callable.From(Run).CallDeferred();

    private async void Run()
    {
        string outDir = OS.GetEnvironment("OUT");
        if (OS.GetEnvironment("MOBILE") == "1")
            WindowFit.MobileForTests = true; // before the camera is made: it reads its screen distance once
        var main = (Main)GD.Load<PackedScene>("res://main.tscn").Instantiate();
        var ctx = new TestContext(this);
        main.RuntimeDir = ctx.Rt("preview_runtime_camera");
        TestContext.WipeDir(main.RuntimeDir);
        main.HintsPath = ctx.RunFile("preview_hints_camera");
        new NewcomerHints(ProjectSettings.GlobalizePath(main.HintsPath)).TurnOff();
        main.DisplayPath = ctx.RunFile("preview_display_camera");
        System.IO.File.Delete(ProjectSettings.GlobalizePath(main.DisplayPath));
        Root.AddChild(main);
        for (int i = 0; i < 240 && main.Level.HeroTile.X < 0; i++)
            await Frame();
        for (int i = 0; i < 20; i++)
            await Frame();
        main.GetNode("Bridge").ProcessMode = Node.ProcessModeEnum.Disabled; // no more real Snapshots

        // A 23×9 lit room (NetHack's big rooms), doors on three sides, remembered corridors leaving them.
        var (terrain, flags) = TestContext.Room(20, 5, 44, 15);
        void Remember(int x, int y, TerrainKind t)
        {
            int i = new TilePos(x, y).Index;
            terrain[i] = (byte)t;
            flags[i] = (byte)TileFlags.Seen;
        }
        void Door(int x, int y)
        {
            int i = new TilePos(x, y).Index;
            terrain[i] = (byte)TerrainKind.Doorway;
        }
        Door(20, 9);
        for (int x = 12; x <= 19; x++)
            Remember(x, 9, TerrainKind.Corridor);
        Door(44, 12);
        for (int x = 45; x <= 52; x++)
            Remember(x, 12, TerrainKind.Corridor);
        Door(31, 15);
        for (int y = 16; y <= 19; y++)
            Remember(31, y, TerrainKind.Corridor);
        var hero = new Vector2I(26, 10);
        main.Level.Apply(TestContext.MakeSnap(terrain, flags, hero), 0.0f);
        main.Cam.Follow(LevelView.TileCentre(hero));

        int width = (int)Root.GetVisibleRect().Size.X;
        foreach (float zoom in new[] { 1.0f, 1.3f, 1.6f })
        {
            main.Settings.SetCamera(zoom); // as the player does: the camera and its slider together
            for (int i = 0; i < 60; i++)
                await Frame();
            Root.GetTexture().GetImage().SavePng($"{outDir}/camera_{width}_{zoom:0.0}.png");
        }
        main.Settings.Open();
        main.Settings.OpenPage(SettingsView.Page.Display);
        for (int i = 0; i < 40; i++)
            await Frame();
        Root.GetTexture().GetImage().SavePng($"{outDir}/camera_{width}_settings.png");

        main.QueueFree();
        await Frame();
        ctx.RemoveRunPaths();
        Quit(0);
    }

    private SignalAwaiter Frame() => ToSignal(this, SceneTree.SignalName.ProcessFrame);
}
