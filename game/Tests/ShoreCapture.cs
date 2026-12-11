using Godot;
using NetHack3D.Core;

namespace NetHack3D.Tests;

/// <summary>Fixed gameplay camera, room, and lighting for the shoreline comparisons.
/// OUT=/abs/dir godot-mono --path game --resolution 1280x800 --fixed-fps 60 -s res://Tests/ShoreCapture.cs
/// </summary>
public partial class ShoreCapture : SceneTree
{
    public override void _Initialize() => Callable.From(Run).CallDeferred();

    private async void Run()
    {
        var scene = GD.Load<PackedScene>("res://main.tscn").Instantiate();
        var view = scene.GetNode<LevelView>("Level");
        var cam = scene.GetNode<FollowCamera>("Camera");
        foreach (var node in new Node[] { scene.GetNode("Environment"), view, cam })
        {
            node.Owner = null;
            scene.RemoveChild(node);
            Root.AddChild(node);
        }
        scene.Free();
        cam.Follow(new Vector3(36, 0, 9));
        string output = OS.GetEnvironment("OUT");
        string frames = OS.GetEnvironment("SHORE_FRAMES");
        foreach (string light in new[] { "dim", "torch" })
        {
            var visibility = TileFlags.Seen | TileFlags.CanSee;
            if (light == "torch")
                visibility |= TileFlags.Lit;
            var (terrain, flags) = TestContext.Room(27, 4, 45, 14, visibility);
            void Put(int x, int z, TerrainKind kind) => terrain[new TilePos(x, z).Index] = (byte)kind;
            for (int z = 5; z < 14; z++)
                for (int x = 39; x < 45; x++)
                    Put(x, z, TerrainKind.Corridor);

            foreach (var (z, kind) in new[] { (6, TerrainKind.Water), (10, TerrainKind.Lava) })
            {
                Put(30, z, kind);
                Put(33, z, kind);
                Put(33, z + 1, kind);
                Put(34, z + 1, kind);
                Put(35, z, kind);
                for (int x = 38; x <= 41; x++)
                    for (int y = z; y < z + 2; y++)
                        Put(x, y, kind);
                Put(40, z + 2, kind);
            }
            Put(41, 9, TerrainKind.Water);
            Put(31, 12, TerrainKind.Feature);
            Put(34, 12, TerrainKind.Feature);
            var snap = TestContext.MakeSnap(terrain, flags, new Vector2I(36, 9));
            var chars = new int[MapConstants.TileCount];
            chars[new TilePos(31, 12).Index] = '{';
            chars[new TilePos(34, 12).Index] = '#';
            snap["chars"] = chars;
            view.Apply(snap, 0);
            for (int i = 0; i < 80; i++)
                await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
            Root.GetTexture().GetImage().SavePng($"{output}/{light}.png");
        }

        if (frames.Length > 0)
        {
            for (int i = 0; i < 120; i++)
            {
                await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
                if (i % 3 == 0)
                    Root.GetTexture().GetImage().SavePng($"{frames}/motion-{i / 3:D2}.png");
            }
        }
        Quit();
    }
}
