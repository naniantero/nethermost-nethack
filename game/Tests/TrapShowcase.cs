using System.Threading.Tasks;
using Godot;
using NetHack3D.Bridge;
using NetHack3D.Core;

namespace NetHack3D.Tests;

/// <summary>
/// Renders statues, a pit, a rolling boulder trap's plate and a sleeping gas trap's vent in a lit room, for judging their looks.
/// Run: OUT=/abs/dir godot-mono --path game --resolution 1280x800 -s res://Tests/TrapShowcase.cs
/// Writes OUT/traps_game.png (gameplay camera), OUT/traps_close.png, OUT/statues.png, a close-up per thing and
/// OUT/hero_in_pit.png.
/// </summary>
public partial class TrapShowcase : SceneTree
{
    private const int StatueOfSewerRat = 7314; // agent-tester tally, 2026-12-12
    private const int PitGlyph = 4036;
    private const int RollingBoulderGlyph = 4032;
    private const int SleepingGasGlyph = 4033;

    public override void _Initialize() => Callable.From(Run).CallDeferred();

    private async void Run()
    {
        string outDir = OS.GetEnvironment("OUT");
        var main = (Main)GD.Load<PackedScene>("res://main.tscn").Instantiate();
        var ctx = new TestContext(this);
        main.RuntimeDir = ctx.Rt("preview_runtime_traps");
        TestContext.WipeDir(main.RuntimeDir);
        main.HintsPath = ctx.RunFile("preview_hints_traps");
        new NewcomerHints(ProjectSettings.GlobalizePath(main.HintsPath)).TurnOff();
        main.BrightnessPath = ctx.RunFile("preview_display_traps"); // the game as lit, whatever the player chose
        System.IO.File.Delete(ProjectSettings.GlobalizePath(main.BrightnessPath));
        Root.AddChild(main);
        for (int i = 0; i < 240 && main.Level.HeroTile.X < 0; i++)
            await Frame();
        for (int i = 0; i < 20; i++)
            await Frame();
        main.GetNode("Bridge").ProcessMode = Node.ProcessModeEnum.Disabled; // no more real Snapshots

        int Mon(string name)
        {
            for (int m = 0; m < 400; m++)
            {
                if (NetHackBridgeClient.MonsterName(m) == name)
                    return m;
            }
            return -1;
        }
        int statueBase = StatueOfSewerRat - Mon("sewer rat");

        const int C = MapConstants.Cols;
        var (terrain, flags) = TestContext.Room(30, 5, 44, 13);
        var hero = new Vector2I(37, 9);
        var s = TestContext.MakeSnap(terrain, flags, hero);
        var chars = new int[MapConstants.TileCount];
        var gclass = new byte[MapConstants.TileCount];
        var color = new byte[MapConstants.TileCount];
        var glyphs = TestContext.FilledInts(-1);

        void Put(int x, int y, GlyphClass g, int ch, int glyph)
        {
            int i = y * C + x;
            gclass[i] = (byte)g;
            chars[i] = ch;
            glyphs[i] = glyph;
        }
        // statues: sewer rat (the tally's), gnome, jackal, gnomish wizard
        Put(34, 8, GlyphClass.Object, 'r', StatueOfSewerRat);
        Put(36, 8, GlyphClass.Object, 'G', statueBase + Mon("gnome"));
        Put(38, 8, GlyphClass.Object, 'd', statueBase + Mon("jackal"));
        Put(40, 8, GlyphClass.Object, 'G', statueBase + Mon("gnomish wizard"));
        // a pit, as the Bridge sends it: its own terrain, a trap glyph
        int pitAt = new TilePos(35, 10).Index;
        terrain[pitAt] = (byte)TerrainKind.Pit;
        Put(35, 10, GlyphClass.Terrain, '^', PitGlyph);
        Put(39, 10, GlyphClass.Terrain, '^', RollingBoulderGlyph);
        Put(41, 10, GlyphClass.Terrain, '^', SleepingGasGlyph);

        s["terrain"] = terrain;
        s["chars"] = chars; // Variant copies arrays: fill first, then store
        s["gclass"] = gclass;
        s["color"] = color;
        s["glyphs"] = glyphs;
        main.Level.Apply(s, 0.0f);

        async Task Shot(string name, Vector3 at, float zoom)
        {
            main.Cam.Zoom = zoom;
            main.Cam.Follow(at);
            for (int i = 0; i < 60; i++)
                await Frame();
            Root.GetTexture().GetImage().SavePng($"{outDir}/{name}.png");
        }

        await Shot("statues", new Vector3(37, 0, 8.6f), 0.36f);
        await Shot("traps_game", new Vector3(37, 0, 9.5f), 1.0f);
        await Shot("traps_close", new Vector3(37, 0, 9), 0.42f);
        foreach (int x in new[] { 34, 36, 38, 40 })
            await Shot($"statue_{x}", LevelView.TileCentre(x, 8), 0.16f);
        await Shot("pit", LevelView.TileCentre(35, 10), 0.2f);
        await Shot("plate", LevelView.TileCentre(39, 10), 0.2f);
        await Shot("gas_vent", LevelView.TileCentre(41, 10), 0.2f);

        // the Hero falls into the pit
        s["hero"] = new Vector2I(35, 10);
        flags[pitAt] |= (byte)TileFlags.InPit;
        s["flags"] = flags;
        main.Level.Apply(s, 0.0f);
        await Shot("hero_in_pit", new Vector3(35, 0, 9.6f), 0.3f);

        main.QueueFree();
        await Frame();
        ctx.RemoveRunPaths();
        Quit(0);
    }

    private SignalAwaiter Frame() => ToSignal(this, SceneTree.SignalName.ProcessFrame);
}
