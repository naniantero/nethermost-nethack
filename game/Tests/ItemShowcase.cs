using System.Threading.Tasks;
using Godot;
using NetHack3D.Core;

namespace NetHack3D.Tests;

/// <summary>
/// Renders every floor item kind, both staircases and an altar in a lit room, for judging item looks.
/// Run: OUT=/abs/dir godot-mono --path game -s res://Tests/ItemShowcase.cs
/// Writes OUT/items_game.png (gameplay camera) and OUT/items_close.png (close-up).
/// </summary>
public partial class ItemShowcase : SceneTree
{
    public override void _Initialize() => Callable.From(Run).CallDeferred();

    private async void Run()
    {
        string outDir = OS.GetEnvironment("OUT");
        var main = (Main)GD.Load<PackedScene>("res://main.tscn").Instantiate();
        main.RuntimeDir = "user://preview_runtime_items";
        TestContext.WipeDir(main.RuntimeDir); // a fresh game each run: no restore, no stale lock
        main.HintsPath = "user://preview_hints_items.cfg";
        new NewcomerHints(ProjectSettings.GlobalizePath(main.HintsPath)).TurnOff();
        Root.AddChild(main);
        for (int i = 0; i < 240 && main.Level.HeroTile.X < 0; i++)
            await Frame();
        for (int i = 0; i < 20; i++)
            await Frame();
        main.GetNode("Bridge").ProcessMode = Node.ProcessModeEnum.Disabled; // no more real Snapshots

        const int C = MapConstants.Cols;
        var terrain = TestContext.FilledBytes((byte)TerrainKind.Stone);
        var flags = new byte[MapConstants.TileCount];
        const byte lit = (byte)(TileFlags.CanSee | TileFlags.Lit | TileFlags.Seen);
        for (int y = 5; y <= 13; y++)
            for (int x = 30; x <= 44; x++)
            {
                int i = y * C + x;
                terrain[i] = (byte)(y == 5 || y == 13 || x == 30 || x == 44 ? TerrainKind.Wall : TerrainKind.Floor);
                flags[i] = lit;
            }
        var hero = new Vector2I(37, 11);
        var s = TestContext.MakeSnap(terrain, flags, hero);
        var chars = new int[MapConstants.TileCount];
        var gclass = new byte[MapConstants.TileCount];
        var color = new byte[MapConstants.TileCount];
        // ch, NetHack colour: two rows of items across the room.
        (int Ch, int Col)[] items =
        {
            (33, 1), (33, 4), (33, 2), (63, 7), (63, 7), (36, 11), (42, 12),
            (41, 6), (91, 7), (47, 6), (61, 11), (34, 14), (37, 3), (40, 3), (43, 5), (96, 7), (48, 0), (95, 7),
        };
        for (int k = 0; k < items.Length; k++)
        {
            int x = 32 + k % 9 + (k % 9 >= 5 ? 1 : 0);
            int y = 7 + k / 9 * 2;
            int i = y * C + x;
            gclass[i] = (byte)GlyphClass.Object;
            chars[i] = items[k].Ch;
            color[i] = (byte)items[k].Col;
        }
        // Terrain glyphs sit under objects in gclass Terrain (0), as the Bridge sends them.
        terrain[11 * C + 33] = (byte)TerrainKind.StairsUp;
        chars[11 * C + 33] = '<';
        terrain[11 * C + 41] = (byte)TerrainKind.StairsDown;
        chars[11 * C + 41] = '>';
        terrain[11 * C + 39] = (byte)TerrainKind.Feature;
        chars[11 * C + 39] = '_';

        s["terrain"] = terrain;
        s["chars"] = chars; // Variant copies arrays: fill first, then store
        s["gclass"] = gclass;
        s["color"] = color;
        main.Level.Apply(s, 0.0f);
        main.Cam.Follow(new Vector3(37, 0, 9));
        for (int i = 0; i < 60; i++)
            await Frame();
        Root.GetTexture().GetImage().SavePng(outDir + "/items_game.png");

        main.Cam.Zoom = 0.42f;
        main.Cam.Follow(new Vector3(36, 0, 8.5f));
        for (int i = 0; i < 60; i++)
            await Frame();
        Root.GetTexture().GetImage().SavePng(outDir + "/items_close.png");

        main.Cam.Follow(new Vector3(37, 0, 10.6f));
        for (int i = 0; i < 60; i++)
            await Frame();
        Root.GetTexture().GetImage().SavePng(outDir + "/items_stairs.png");

        main.Cam.Zoom = 0.26f;
        foreach (var (name, x) in new[] { ("stairs_up", 33), ("stairs_down", 41), ("altar", 39) })
        {
            main.Cam.Follow(new Vector3(x, 0, 11));
            for (int i = 0; i < 50; i++)
                await Frame();
            Root.GetTexture().GetImage().SavePng(outDir + $"/{name}.png");
        }
        Quit(0);
    }

    private SignalAwaiter Frame() => ToSignal(this, SceneTree.SignalName.ProcessFrame);
}
