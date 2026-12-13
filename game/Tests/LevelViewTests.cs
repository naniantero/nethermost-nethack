using System;
using System.Linq;
using System.Threading.Tasks;
using Godot;
using Godot.Collections;
using NetHack3D.Bridge;
using NetHack3D.Core;

namespace NetHack3D.Tests;

public static class LevelViewTests
{
    public static async Task RunAll(TestContext ctx)
    {
        await RunBlockSurface(ctx);
        await RunMinesLook(ctx);
        await RunGehennomLook(ctx);
        await RunPlaneLooks(ctx);
        await RunBranchArchitecture(ctx);
        await RunQuestLooks(ctx);
        await RunCorridor(ctx);
        await RunLevelLights(ctx);
        await RunPoolMist(ctx);
        await RunPoolBanks(ctx);
        await RunPit(ctx);
        await RunStatueAndTrapBlocks(ctx);
        await RunLevelDash(ctx);
        await RunCombatFx(ctx);
        await RunCombatFeel(ctx);
        await RunCardTally(ctx);
        await RunPetMark(ctx);
    }

    /// <summary>A pet (the Core's Glyph names it "tame …") stands on a gold ring; any other monster on none (issue 41).</summary>
    public static async Task RunPetMark(TestContext ctx)
    {
        // Without a running Core species names are empty, but a pet Glyph still reads "tame …".
        int petGlyph = TestContext.FirstGlyph(g => Hostiles.IsPetName(NetHackBridgeClient.GlyphName(g)));
        int wildGlyph = TestContext.FirstGlyph(g => !Hostiles.IsPetName(NetHackBridgeClient.GlyphName(g)));
        var v = new LevelView();
        ctx.Root.AddChild(v);
        await ctx.WaitFrame();
        TestContext.UseJackal(v);
        var tile = new Vector2I(10, 5);
        bool? Marked(int glyph)
        {
            var snap = TestContext.WithJackals(TestContext.MakeSnap(hero: new Vector2I(8, 5)), tile);
            var glyphs = snap["glyphs"].AsInt32Array();
            glyphs[tile.Y * MapConstants.Cols + tile.X] = glyph;
            snap["glyphs"] = glyphs;
            v.Apply(snap);
            return v.PetMarked(tile);
        }
        ctx.Check("pet mark: a tame jackal stands on the pet ring", Marked(petGlyph) == true, $"glyph {petGlyph}");
        ctx.Check("pet mark: a wild jackal on none", Marked(wildGlyph) == false, $"glyph {wildGlyph}");
        v.QueueFree();
    }

    /// <summary>The agent testers' missing-models tally: a glyph drawn as a letter Card is counted, with its letter and its own Snapshot's depth and turn.</summary>
    public static async Task RunCardTally(TestContext ctx)
    {
        var v = new LevelView { CardTally = new NetHack3D.Core.Testers.LetterCardTally() };
        ctx.Root.AddChild(v);
        await ctx.WaitFrame();

        var snap = TestContext.MakeSnap(hero: new Vector2I(8, 5), depth: 4);
        snap["status"] = new Godot.Collections.Dictionary { ["time"] = "77" };
        var flags = snap["flags"].AsByteArray();
        var gclass = TestContext.FilledBytes((byte)GlyphClass.Terrain);
        var chars = TestContext.FilledInts('.');
        var glyphs = snap["glyphs"].AsInt32Array();
        int i = 5 * MapConstants.Cols + 16;
        gclass[i] = (byte)GlyphClass.Object;
        chars[i] = ']'; // a strange object: no item mesh, so a Card
        glyphs[i] = 4321;
        flags[i] = (byte)(TileFlags.CanSee | TileFlags.Lit | TileFlags.Seen);
        snap["flags"] = flags; // Variant copies arrays: fill first, then store
        snap["gclass"] = gclass;
        snap["chars"] = chars;
        snap["glyphs"] = glyphs;
        v.Apply(snap);

        var cards = v.CardTally.Cards;
        ctx.Check("a letter Card is tallied with its letter, depth and turn",
            cards.Count == 1 && cards[0] == new NetHack3D.Core.Testers.LetterCard(4321, "]", 1, 4, 77),
            string.Join(",", cards));
        v.QueueFree();
    }

    public static async Task RunBlockSurface(TestContext ctx)
    {
        var view = new LevelView();
        ctx.Root.AddChild(view);
        await ctx.WaitFrame();

        var want = new System.Collections.Generic.Dictionary<string, int>
        {
            ["floor"] = LevelView.SurfFloor,
            ["wall"] = LevelView.SurfWall, ["front_wall"] = LevelView.SurfWall,
            ["corridor"] = LevelView.SurfCorridor,
            ["rock"] = LevelView.SurfRock, ["front_rock"] = LevelView.SurfRock,
            ["door"] = LevelView.SurfDoor, ["front_door"] = LevelView.SurfDoor,
            ["stairs_up"] = LevelView.SurfFlat, ["stairs_down"] = LevelView.SurfFlat,
            ["feature"] = LevelView.SurfFlat, ["tree"] = LevelView.SurfFlat, ["bars"] = LevelView.SurfFlat,
            ["water"] = LevelView.SurfWater, ["lava"] = LevelView.SurfLava,
        };
        foreach (var kv in want)
            ctx.Check($"{kv.Key} surface", view.BlockLookOf(kv.Key)?.Surface == kv.Value);
        var fill = LevelView.ColdFill * LevelView.ColdFillStrength;
        var wantFill = new Vector3(fill.R, fill.G, fill.B);
        foreach (var block in view.Blocks.Keys)
        {
            if (block.StartsWith("arrow_") || block.StartsWith("fx_"))
                continue; // stairs arrows, falling water, flames: their own shaders, not the block one
            var look = view.BlockLookOf(block);
            ctx.Check($"{block} keeps fog glow", look is { } l
                && Mathf.IsEqualApprox(l.GlowInView, LevelView.GlowInView)
                && Mathf.IsEqualApprox(l.GlowRemembered, LevelView.GlowRemembered)
                && Mathf.IsEqualApprox(l.RememberedShade, LevelView.RememberedShade), look == null ? "not the block shader" : "");
            ctx.Check($"{block} has cold fill", look?.ColdFill.IsEqualApprox(wantFill) == true, look?.ColdFill.ToString() ?? "");
        }
        var blockShader = ((ShaderMaterial)view.Blocks["water"].Material).Shader;
        ctx.Check("block shader compiles", blockShader != null && blockShader.GetShaderUniformList().Count > 0);
        ctx.Check("rim shader compiles", CombatFx.GetRimShader().GetShaderUniformList().Count > 0);
        ctx.Check("dissolve shader compiles", CombatFx.GetDissolveShader().GetShaderUniformList().Count > 0);

        view.Apply(TestContext.MakeSnap(depth: 1));
        ctx.Check("first snapshot no fade", view.FogBlend == 1.0f);
        view.Apply(TestContext.MakeSnap(depth: 1));
        ctx.Check("same depth fades", view.FogBlend == 0.0f);
        view._Process(LevelView.FogFade / 2.0);
        ctx.Check("fade advances", view.FogBlend > 0.0f && view.FogBlend < 1.0f);
        view.Apply(TestContext.MakeSnap(depth: 1));
        ctx.Check("rapid snapshots restart fade", view.FogBlend == 0.0f);
        view._Process(1.0);
        ctx.Check("fade ends at 1", view.FogBlend == 1.0f);
        view.Apply(TestContext.MakeSnap(depth: 2));
        ctx.Check("depth change snaps", view.FogBlend == 1.0f);
        view.Apply(TestContext.MakeSnap(depth: 2, dnum: 3));
        ctx.Check("dnum change snaps", view.FogBlend == 1.0f);
        view.Apply(TestContext.MakeSnap(depth: 2, dnum: 3));
        ctx.Check("same level fades", view.FogBlend == 0.0f);
        ctx.Check("no instance colours", view.Blocks["floor"].Chunks.All(c => !c.Multimesh.UseColors));
        var floorChunks = view.Blocks["floor"].Chunks.Where(c => c.Visible).ToList();
        ctx.Check("floor drawn per chunk", floorChunks.Count == MapChunks.Count && view.Blocks["floor"].InstanceCount == MapConstants.TileCount,
            $"chunks={floorChunks.Count} instances={view.Blocks["floor"].InstanceCount}");
        static int[] ChunksIn(MultiMeshInstance3D c) => Enumerable.Range(0, c.Multimesh.InstanceCount)
            .Select(i => LevelView.TileOf(c.Multimesh.GetInstanceTransform(i).Origin)).Select(t => MapChunks.Of(t.X, t.Y)).Distinct().ToArray();
        ctx.Check("each floor chunk holds one chunk of Tiles", floorChunks.All(c => ChunksIn(c).Length == 1),
            string.Join(" ", floorChunks.Select(c => ChunksIn(c).Length)));
        view.Apply(TestContext.RoomSnap(1, 1, 8, 5, new Vector2I(3, 3), depth: 3)); // floor only in chunk 0
        var shown = view.Blocks["floor"].Chunks.Where(c => c.Visible).ToList();
        ctx.Check("chunks left empty are hidden", shown.Count == 1 && view.Blocks["floor"].Chunks.Where(c => !c.Visible).All(c => c.Multimesh.InstanceCount == 0),
            $"shown={shown.Count}");
        var withFountain = TestContext.FilledBytes((byte)TerrainKind.Floor);
        int fountain = new TilePos(15, 10).Index;
        withFountain[fountain] = (byte)TerrainKind.Feature;
        var fountainSnap = TestContext.MakeSnap(withFountain, depth: 4);
        var chars = fountainSnap["chars"].AsInt32Array();
        chars[fountain] = '{'; // its stream is an fx block, shadows off before any chunk was made
        fountainSnap["chars"] = chars;
        view.Apply(fountainSnap);
        var stream = view.Blocks["fx_fountain_stream"];
        ctx.Check("a chunk made after shadows went off casts none", stream.Chunks.Any()
            && stream.Chunks.All(c => c.CastShadow == GeometryInstance3D.ShadowCastingSetting.Off), $"chunks={stream.Chunks.Count()}");

        view.QueueFree();
    }

    private static async Task RunMinesLook(TestContext ctx)
    {
        var view = new LevelView();
        ctx.Root.AddChild(view);
        await ctx.WaitFrame();

        ShaderMaterial MaterialOf(string name) => (ShaderMaterial)view.Blocks[name].Material;
        Color Tint(string name, string parameter = "base") => MaterialOf(name).GetShaderParameter(parameter).AsColor();
        bool HasOre(string name) => MaterialOf(name).GetShaderParameter("mine_stone").AsBool();
        string[] stone = { "rock", "front_rock", "wall", "front_wall" };
        var room = TestContext.RoomSnap(5, 2, 45, 18, new Vector2I(25, 10), depth: 5);
        view.Apply(room);
        var original = view.Blocks.Keys.Where(name => stone.Contains(name) || name is "floor" or "pit_rim" or "bank" or "corridor")
            .ToDictionary(name => name, name => Tint(name));

        var floor = view.Blocks["floor"];
        var stoneFloor = floor.Mesh;
        var flame = view.TorchFlame(0).Mesh;
        room["dnum"] = 2;
        view.Apply(room);
        ctx.Check("Mines switch existing chunks to timber", floor.Mesh != stoneFloor
            && floor.Chunks.All(c => c.Multimesh.Mesh == floor.Mesh) && MaterialOf("floor").GetShaderParameter("timber").AsBool());
        ctx.Check("Mines replace flames with enclosed lamps", view.TorchFlame(0).Mesh != flame
            && view.Torches[0].Visible && !view.TorchEmbersOn(0));
        ctx.Check("Mines stone has ore on tall and cutaway faces", stone.All(HasOre));
        ctx.Check("Mines recolour all ground and stone", original.All(pair => Tint(pair.Key) != pair.Value));
        ctx.Check("Mines keep stone around pits and banks", Tint("floor") != Tint("pit_rim") && Tint("pit_rim") == Tint("bank")
            && Tint("corridor") == Tint("bank", "corridor_tint"));

        room["dnum"] = 0;
        view.Apply(room);
        ctx.Check("leaving restores the torch and flagstone meshes", view.TorchFlame(0).Mesh == flame && view.TorchEmbersOn(0)
            && floor.Mesh == stoneFloor && floor.Chunks.All(c => c.Multimesh.Mesh == stoneFloor)
            && !MaterialOf("floor").GetShaderParameter("timber").AsBool());
        ctx.Check("leaving the Mines restores stone and ground at the same depth",
            !stone.Any(HasOre) && original.All(pair => Tint(pair.Key) == pair.Value)
            && Tint("bank", "corridor_tint") == original["corridor"]);
        view.QueueFree();
    }

    private static async Task RunGehennomLook(TestContext ctx)
    {
        var air = new Godot.Environment { AmbientLightColor = Colors.Azure, VolumetricFogDensity = 0.006f };
        var view = new LevelView { Atmosphere = air };
        ctx.Root.AddChild(view);
        await ctx.WaitFrame();

        var room = TestContext.RoomSnap(5, 2, 45, 18, new Vector2I(25, 10), depth: 5);
        view.Apply(room);
        var original = new[] { "wall", "front_wall", "floor" }.ToDictionary(n => n, n => view.Blocks[n].Mesh);
        var bracket = view.Torches[0].GetNode<MeshInstance3D>("Bracket");
        var wood = bracket.Mesh;
        var normal = (air.AmbientLightColor, air.AmbientLightEnergy, air.VolumetricFogAlbedo,
            air.VolumetricFogEmission, air.VolumetricFogDensity);
        bool Restored() => normal == (air.AmbientLightColor, air.AmbientLightEnergy, air.VolumetricFogAlbedo,
            air.VolumetricFogEmission, air.VolumetricFogDensity);
        bool Volcanic(string name) => ((ShaderMaterial)view.Blocks[name].Material).GetShaderParameter("volcanic").AsBool();
        string[] surfaces = { "wall", "front_wall", "rock", "front_rock", "floor", "corridor" };

        room["dnum"] = 1;
        view.Apply(room);
        ctx.Check("Gehennom swaps tall and cutaway walls and floor in existing chunks",
            original.All(p => view.Blocks[p.Key].Mesh != p.Value
                && view.Blocks[p.Key].Chunks.All(c => c.Multimesh.Mesh == view.Blocks[p.Key].Mesh)));
        ctx.Check("Gehennom leaves lava and water distinct", surfaces.All(Volcanic) && !Volcanic("lava") && !Volcanic("water"));
        ctx.Check("Gehennom has red haze", air.VolumetricFogEmission.R > air.VolumetricFogEmission.G
            && air.VolumetricFogDensity > normal.VolumetricFogDensity);
        ctx.Check("Gehennom reuses torches as iron braziers", bracket.Mesh != wood
            && bracket.MaterialOverride is StandardMaterial3D { Metallic: > 0.5f }
            && view.TorchEmbersOn(0) && view.TorchFlame(0).Scale.X > 1);

        room["dnum"] = 2;
        view.Apply(room);
        ctx.Check("Mines recover lanterns and normal air", Restored() && !surfaces.Any(Volcanic)
            && !view.TorchEmbersOn(0) && view.TorchFlame(0).Scale == Vector3.One);
        room["dnum"] = 1;
        view.Apply(room);
        view.Reset();
        ctx.Check("reset restores original air, meshes and torch", Restored() && !surfaces.Any(Volcanic)
            && original.All(p => view.Blocks[p.Key].Mesh == p.Value) && bracket.Mesh == wood
            && view.TorchFlame(0).Scale == Vector3.One);
        view.QueueFree();
    }

    private static async Task RunPlaneLooks(TestContext ctx)
    {
        var air = new Godot.Environment { AmbientLightColor = Colors.Azure, VolumetricFogDensity = 0.006f };
        var view = new LevelView { Atmosphere = air };
        ctx.Root.AddChild(view);
        await ctx.WaitFrame();

        var room = TestContext.RoomSnap(5, 2, 45, 18, new Vector2I(25, 10), depth: -1);
        view.Apply(room);
        var floor = view.Blocks["floor"];
        int tiles = floor.InstanceCount;
        int RealmOf(string name) => ((ShaderMaterial)view.Blocks[name].Material).GetShaderParameter("realm").AsInt32();
        var original = new[] { "wall", "front_wall", "floor" }.ToDictionary(n => n, n => view.Blocks[n].Mesh);
        var paving = new System.Collections.Generic.HashSet<Mesh>();
        var lights = new System.Collections.Generic.HashSet<Color>();
        ctx.Check("negative depth outside the endgame keeps dungeon stone", RealmOf("floor") == 0);
        room["dnum"] = 1;
        view.Apply(room);
        room["dnum"] = 7;
        for (int plane = 1; plane <= 5; plane++)
        {
            room["depth"] = -plane;
            view.Apply(room);
            ctx.Check($"plane {plane} has its own paving and light, with unchanged walkable area",
                paving.Add(floor.Mesh) && lights.Add(air.AmbientLightColor) && floor.InstanceCount == tiles
                && floor.Chunks.All(c => c.Multimesh.Mesh == floor.Mesh)
                && RealmOf("floor") == plane && RealmOf("bank") == plane && RealmOf("lava") == 0
                && !((ShaderMaterial)floor.Material).GetShaderParameter("volcanic").AsBool());
            ctx.Check($"plane {plane} uses temple walls only on Astral",
                new[] { "wall", "front_wall" }.All(n => (view.Blocks[n].Mesh != original[n]) == (plane == 5)));
        }
        room["dnum"] = 2;
        view.Apply(room);
        ctx.Check("Astral to Mines restores lanterns, brick and original atmosphere",
            RealmOf("water") == 0 && RealmOf("floor") == 0 && !view.TorchEmbersOn(0)
            && view.Blocks["wall"].Mesh == original["wall"] && air.AmbientLightColor == Colors.Azure
            && Mathf.IsEqualApprox(air.VolumetricFogDensity, 0.006f));
        room["dnum"] = 7;
        view.Apply(room);
        view.Reset();
        ctx.Check("reset from Astral clears plane materials and geometry",
            original.All(p => view.Blocks[p.Key].Mesh == p.Value && RealmOf(p.Key) == 0)
            && air.AmbientLightColor == Colors.Azure);
        view.QueueFree();
    }

    private static async Task RunQuestLooks(TestContext ctx)
    {
        var air = new Godot.Environment { AmbientLightColor = Colors.Azure };
        var view = new LevelView { Atmosphere = air };
        ctx.Root.AddChild(view);
        await ctx.WaitFrame();
        var room = TestContext.RoomSnap(5, 2, 45, 18, new Vector2I(25, 10), depth: 13);
        view.Apply(room);
        Variant Param(string name, string key) => ((ShaderMaterial)view.Blocks[name].Material).GetShaderParameter(key);
        Color Tint(string name) => Param(name, "base").AsColor();
        var names = new[] { "wall", "front_wall", "floor", "pit_rim", "rock", "front_rock", "corridor", "bank" };
        var original = names.ToDictionary(n => n, n => (view.Blocks[n].Mesh, Color: Tint(n)));
        var walls = new System.Collections.Generic.HashSet<Mesh>();
        var colors = new System.Collections.Generic.HashSet<Color>();
        int tiles = view.Blocks["floor"].InstanceCount;
        int depth = 13;
        room["dnum"] = 3;
        foreach (var role in "Arc Bar Cav Hea Kni Mon Pri Ran Rog Sam Tou Val Wiz".Split(' '))
        {
            room["quest_role"] = role;
            room["depth"] = ++depth;
            view.Apply(room);
            walls.Add(view.Blocks["wall"].Mesh);
            ctx.Check($"Quest {role} has its own palette, fitted walls and clear hazards",
                colors.Add(Tint("floor")) && Tint("floor") == Tint("pit_rim")
                && view.Blocks["floor"].InstanceCount == tiles
                && view.Blocks["wall"].Chunks.All(c => c.Multimesh.Mesh == view.Blocks["wall"].Mesh)
                && Mathf.IsEqualApprox(view.Blocks["wall"].Mesh.GetAabb().Size.Y, LevelView.WallH)
                && Mathf.IsEqualApprox(view.Blocks["front_wall"].Mesh.GetAabb().Size.Y, LevelView.FrontWallH)
                && Param("water", "architecture").AsInt32() == 0 && Param("lava", "architecture").AsInt32() == 0);
        }
        ctx.Check("Quest has eight architectural families", walls.Count == 8);
        var tower = view.Blocks["wall"].Mesh;
        room["dnum"] = 1;
        view.Apply(room);
        ctx.Check("Gehennom replaces the Quest", Param("wall", "volcanic").AsBool()
            && Param("wall", "architecture").AsInt32() == 0);
        room["dnum"] = 3;
        view.Apply(room);
        ctx.Check("Wizard tower returns with cached masonry", view.Blocks["wall"].Mesh == tower);
        room["dnum"] = 0;
        view.Apply(room);
        ctx.Check("Leaving the Quest ignores stale role data and restores dungeon air and surfaces",
            air.AmbientLightColor == Colors.Azure && original.All(p => p.Value.Mesh == view.Blocks[p.Key].Mesh
                && p.Value.Color == Tint(p.Key)));
        room["dnum"] = 3;
        room["quest_role"] = "Val";
        view.Apply(room);
        view.Reset();
        ctx.Check("Reset clears Quest timber and light", !Param("wall", "quest_wood").AsBool()
            && air.AmbientLightColor == Colors.Azure && view.Blocks["wall"].Mesh == original["wall"].Mesh);
        view.QueueFree();
    }

    private static async Task RunBranchArchitecture(TestContext ctx)
    {
        var air = new Godot.Environment { AmbientLightColor = Colors.Azure, VolumetricFogDensity = 0.006f };
        var view = new LevelView { Atmosphere = air };
        ctx.Root.AddChild(view);
        await ctx.WaitFrame();
        var room = TestContext.RoomSnap(5, 2, 45, 18, new Vector2I(25, 10), depth: 6);
        view.Apply(room);
        var names = new[] { "wall", "front_wall", "floor" };
        var defaults = names.ToDictionary(n => n, n => view.Blocks[n].Mesh);
        var seen = new System.Collections.Generic.HashSet<Mesh>(defaults.Values);
        int tiles = view.Blocks["floor"].InstanceCount;
        int Style(string name) => ((ShaderMaterial)view.Blocks[name].Material).GetShaderParameter("architecture").AsInt32();
        bool Restored() => defaults.All(p => view.Blocks[p.Key].Mesh == p.Value && Style(p.Key) == 0)
            && Style("pit_rim") == 0 && air.AmbientLightColor == Colors.Azure
            && Mathf.IsEqualApprox(air.VolumetricFogDensity, 0.006f);

        room["dnum"] = 1;
        view.Apply(room);
        foreach (var (branch, style, fog) in new[] { (4, 1, 0.005f), (5, 2, 0.011f), (6, 3, 0.014f) })
        {
            room["dnum"] = branch;
            view.Apply(room);
            ctx.Check($"branch {branch} replaces tall walls, cutaways and paving in existing chunks",
                names.All(n => seen.Add(view.Blocks[n].Mesh) && Style(n) == style
                    && view.Blocks[n].Chunks.All(c => c.Multimesh.Mesh == view.Blocks[n].Mesh))
                && view.Blocks["floor"].InstanceCount == tiles
                && Mathf.IsEqualApprox(view.Blocks["front_wall"].Mesh.GetAabb().Size.Y, LevelView.FrontWallH));
            ctx.Check($"branch {branch} changes air and pit rims and preserves hazards",
                Mathf.IsEqualApprox(air.VolumetricFogDensity, fog) && Style("pit_rim") == style
                && Style("lava") == 0 && Style("water") == 0);
            if (branch == 4)
                ctx.Check("Sokoban keeps push lanes clear", new[] { "loose_stones", "stone_chip", "stone_chunk",
                    "fallen_tile", "slab_shard" }.All(n => view.Blocks[n].InstanceCount == 0));
        }
        room["dnum"] = 0;
        view.Apply(room);
        ctx.Check("leaving the tower restores dungeon geometry, materials and air", Restored());
        room["dnum"] = 4;
        view.Apply(room);
        ctx.Check("returning to Sokoban reuses meshes", names.All(n => seen.Contains(view.Blocks[n].Mesh) && Style(n) == 1));
        view.Reset();
        ctx.Check("reset from Sokoban restores dungeon", Restored());
        view.QueueFree();
    }

    public static async Task RunCorridor(TestContext ctx)
    {
        const int C = MapConstants.Cols;
        var view = new LevelView();
        ctx.Root.AddChild(view);
        await ctx.WaitFrame();

        int idx = 5 * C + 10;
        var t1 = TestContext.FilledBytes((byte)TerrainKind.Stone);
        t1[idx] = (byte)TerrainKind.Corridor;
        view.Apply(TestContext.MakeSnap(terrain: t1));
        var t2 = TestContext.FilledBytes((byte)TerrainKind.Stone);
        t2[idx] = (byte)TerrainKind.None;
        view.Apply(TestContext.MakeSnap(terrain: t2));
        ctx.Check("apply remembers", view.KnownTerrain[idx] == (byte)TerrainKind.Corridor);
        view.Reset();
        view.Apply(TestContext.MakeSnap(terrain: t2, depth: 1));
        ctx.Check("reset forgets Levels", view.KnownTerrain[idx] == (byte)TerrainKind.None && view.FogBlend == 1.0f);

        view.QueueFree();
    }

    public static async Task RunLevelLights(TestContext ctx)
    {
        const int C = MapConstants.Cols;
        Dictionary RoomSnap(Vector2I hero, int depth = 1) => TestContext.RoomSnap(5, 2, 45, 18, hero, depth);

        var view = new LevelView();
        ctx.Root.AddChild(view);
        await ctx.WaitFrame();

        view.Apply(RoomSnap(new Vector2I(25, 10)));
        int onLights = view.Lights.Count(l => l.Visible);
        int onTorches = view.Torches.Count(tr => tr.Visible);
        ctx.Check("one light per torch, no fills", onTorches > 0 && onLights == onTorches, $"{onLights} lights, {onTorches} torches");
        bool embersMatch = Enumerable.Range(0, view.Torches.Count).All(i => view.TorchEmbersOn(i) == view.Torches[i].Visible);
        ctx.Check("torch embers match visibility", embersMatch);
        ctx.Check("ambient dust emits after apply", view.AmbientDust != null && view.AmbientDust.Emitting);
        bool allHalf = true;
        for (int i = 0; i < view.Lights.Count; i++)
            if (view.Lights[i].Visible && !Mathf.IsEqualApprox(view.GetLightBaseEnergy(i), LevelView.TorchEnergy))
                allHalf = false;
        ctx.Check("torches at half strength", allHalf);

        view.Apply(RoomSnap(new Vector2I(60, 10)));
        view.Apply(RoomSnap(new Vector2I(62, 11)));
        view.Apply(RoomSnap(new Vector2I(63, 11)));
        ctx.Check("step starts at old Tile", Mathf.IsEqualApprox(view.Hero.Position.X, 62.0f), view.Hero.Position.ToString());
        ctx.Check("hero faces step", view.HeroBody.GlobalBasis.Z.IsEqualApprox(Vector3.Right));
        ctx.Check("hero walks", view.HeroAnim != null && view.HeroAnim.CurrentAnimation == "walk");
        await ctx.WaitSeconds(LevelView.HeroStep * 2);
        ctx.Check("step ends on new Tile", Mathf.IsEqualApprox(view.Hero.Position.X, 63.0f));
        await ctx.WaitSeconds(LevelView.HeroIdleAfter);
        ctx.Check("hero idles after step", view.HeroAnim != null && view.HeroAnim.CurrentAnimation == "idle");

        view.Apply(RoomSnap(new Vector2I(70, 11)));
        ctx.Check("long jump snaps", Mathf.IsEqualApprox(view.Hero.Position.X, 70.0f));

        view.Apply(RoomSnap(new Vector2I(25, 10), depth: 2));
        bool startDark = true;
        for (int i = 0; i < view.Lights.Count; i++)
            if (view.Lights[i].Visible && view.GetLightUp(i) != 0.0f) startDark = false;
        ctx.Check("new torches start dark", startDark);
        ctx.Check("new torch energy starts at zero before the first frame",
            view.Lights.Where(l => l.Visible).All(l => l.LightEnergy == 0f));
        view._Process(LevelView.LightFade / 2);
        view.Apply(RoomSnap(new Vector2I(25, 10), depth: 2));
        ctx.Check("rebuilding lights preserves discovery fade",
            Enumerable.Range(0, view.Lights.Count).Where(i => view.Lights[i].Visible)
                .All(i => Mathf.IsEqualApprox(view.GetLightUp(i), 0.5f))
            && Enumerable.Range(0, view.Torches.Count).Where(i => view.Torches[i].Visible)
                .All(i => Mathf.IsEqualApprox(view.TorchFlameFade(i), 0.5f)));
        view._Process(LevelView.LightFade);
        bool cameUp = true;
        for (int i = 0; i < view.Lights.Count; i++)
            if (view.Lights[i].Visible && !(view.GetLightUp(i) == 1.0f && view.Lights[i].LightEnergy > 1.0f)) cameUp = false;
        ctx.Check("new torches come up", cameUp);
        ctx.Check("only two wall torches cast shadows", view.Lights.Count(l => l.Visible && l.ShadowEnabled) == 2);

        var first = view.TorchFlame(0);
        var second = view.TorchFlame(1);
        ctx.Check("wall flames share a mesh and spatial material",
            first.Mesh is ArrayMesh && first.Mesh == second.Mesh && first.MaterialOverride == second.MaterialOverride
            && first.MaterialOverride is ShaderMaterial);
        bool CheckTorchSlots(int sourceCount)
        {
            var dst = RoomSnap(new Vector2I(25, 10), depth: 2);
            var terrain = dst["terrain"].AsByteArray();
            terrain[10 * C + 25] = (byte)TerrainKind.Feature; // altar after the wall lights
            dst["terrain"] = terrain;
            var sources = new Godot.Collections.Array();
            for (int i = 0; i < sourceCount; i++)
                sources.Add(new Vector3(30 + i, 12, 1));
            dst["lights"] = sources;
            view.Apply(dst);
            view._Process(0.13);
            float Energy(float motion) => LevelView.TorchEnergy * (1f + LevelView.TorchEnergyFlicker * LightLayout.FlickerAmplitude * motion);
            return !Mathf.IsEqualApprox(view.TorchFlameMotion(0), view.TorchFlameMotion(1))
                && Mathf.IsEqualApprox(view.TorchLight(0).LightEnergy, Energy(view.TorchFlameMotion(0)))
                && Mathf.IsEqualApprox(view.TorchLight(1).LightEnergy, Energy(view.TorchFlameMotion(1)));
        }
        bool shifted = CheckTorchSlots(2);
        bool restored = CheckTorchSlots(0);
        ctx.Check("out-of-phase flames follow their wall lights as sources come and go", shifted && restored);

        var fixture = RoomSnap(new Vector2I(25, 10));
        var north = LightLayout.Torches(fixture["terrain"].AsByteArray(), fixture["flags"].AsByteArray())
            .Where(p => p.Facing.Y == 1 && p.Tile.X >= 15).Take(2).ToArray();
        int x0 = north[0].Tile.X;
        int x1 = north[1].Tile.X;
        int row = north[0].Tile.Y + 1;
        Vector2I near = new(x0, row);
        Vector2I far = new(x0, row + 6);
        Dictionary FillSnap(Vector2I hero, int depth = 3, bool firstTorch = true, bool secondTorch = false,
            TerrainKind? barrier = null, bool remembered = false)
        {
            var snap = RoomSnap(hero, depth);
            var t = snap["terrain"].AsByteArray();
            var f = snap["flags"].AsByteArray();
            for (int i = 0; i < f.Length; i++)
                f[i] &= unchecked((byte)~(byte)TileFlags.Lit);
            if (firstTorch) f[row * C + x0] |= (byte)TileFlags.Lit;
            if (secondTorch) f[row * C + x1] |= (byte)TileFlags.Lit;
            if (remembered) f[row * C + x0] &= unchecked((byte)~(byte)TileFlags.CanSee);
            if (barrier.HasValue) t[(row + 1) * C + x0] = (byte)barrier.Value;
            snap["terrain"] = t;
            snap["flags"] = f;
            return snap;
        }

        const float Dark = LevelView.HeroLightEnergy, NearTorch = LevelView.HeroLightNearTorch;
        float Settle(Dictionary snap)
        {
            view.Apply(snap);
            view._Process(2.0);
            return view.HeroFillEnergy();
        }
        bool AtEnergy(float actual, float want) => Mathf.IsEqualApprox(actual, want);
        ctx.Check("beyond torch range the hero keeps the dark fill", AtEnergy(Settle(FillSnap(far)), Dark));
        ctx.Check("beside a lit torch the hero settles to the low fill", AtEnergy(Settle(FillSnap(near)), NearTorch));

        view.Apply(FillSnap(near + Vector2I.Down));
        view._Process(0.03);
        ctx.Check("torch influence starts from the drawn hero position", AtEnergy(view.HeroFillEnergy(), NearTorch));
        await ctx.WaitSeconds(LevelView.HeroStep + 0.05);
        view._Process(2.0);
        ctx.Check("torch influence follows the hero as the step ends", view.HeroFillEnergy() > NearTorch && view.HeroFillEnergy() < Dark);

        view.AnimateMovement = false;
        Vector2I across = new(x0, row + 2);
        ctx.Check("an open door admits torch influence", Settle(FillSnap(across, barrier: TerrainKind.DoorOpen)) < Dark);
        ctx.Check("a closed door blocks torch influence",
            AtEnergy(Settle(FillSnap(across, barrier: TerrainKind.DoorClosed)), Dark));
        ctx.Check("a solid wall blocks torch influence",
            AtEnergy(Settle(FillSnap(across, barrier: TerrainKind.Wall)), Dark));
        ctx.Check("a remembered torch cannot lower the fill",
            AtEnergy(Settle(FillSnap(near, remembered: true)), Dark) && view.Torches.Count(t => t.Visible) == 1);

        Vector2I overlap = new((x0 + x1) / 2, row + 2);
        float one = Settle(FillSnap(overlap));
        float other = Settle(FillSnap(overlap, firstTorch: false, secondTorch: true));
        float both = Settle(FillSnap(overlap, secondTorch: true));
        ctx.Check("overlapping torches use the strongest influence", one < Dark && other < Dark
            && AtEnergy(both, Mathf.Min(one, other)));

        Settle(FillSnap(near));
        var noTorch = FillSnap(near, firstTorch: false);
        noTorch["lights"] = new Godot.Collections.Array { new Vector3(near.X, near.Y, 3) };
        var noTorchTerrain = noTorch["terrain"].AsByteArray();
        noTorchTerrain[row * C + x0 + 1] = (byte)TerrainKind.Feature; // default altar
        noTorch["terrain"] = noTorchTerrain;
        view.Apply(noTorch);
        view._Process(LevelView.HeroLightResponse); // one time constant of the fill's easing
        ctx.Check("removing the last torch eases toward the dark fill",
            AtEnergy(view.HeroFillEnergy(), Mathf.Lerp(NearTorch, Dark, 1f - Mathf.Exp(-1f))));
        ctx.Check("source lights and altars do not substitute for a wall torch",
            AtEnergy(Settle(noTorch), Dark));
        Settle(FillSnap(near));
        view.Apply(FillSnap(far, depth: 4, firstTorch: false));
        ctx.Check("a depth change immediately resets the hero fill", AtEnergy(view.HeroFillEnergy(), Dark));

        view.QueueFree();
    }

    public static async Task RunPoolMist(TestContext ctx)
    {
        var scene = GD.Load<PackedScene>("res://main.tscn").Instantiate();
        ctx.Check("dungeon global fog density is 0.006",
            Mathf.IsEqualApprox(scene.GetNode<WorldEnvironment>("Environment").Environment.VolumetricFogDensity, 0.006f));
        scene.Free();

        var view = new LevelView();
        ctx.Root.AddChild(view);
        await ctx.WaitFrame();
        const int col = 20, row = 10;

        Dictionary PoolSnap((int X, int Y)[] tiles, bool visible = true, int depth = 1, bool fountain = false,
            TerrainKind waterTerrain = TerrainKind.Water)
        {
            var snap = TestContext.MakeSnap(depth: depth);
            var terrain = snap["terrain"].AsByteArray();
            var flags = snap["flags"].AsByteArray();
            foreach (var (x, y) in tiles)
            {
                int i = (row + y) * MapConstants.Cols + col + x;
                terrain[i] = (byte)waterTerrain;
                flags[i] = (byte)(visible ? TileFlags.Seen | TileFlags.CanSee : TileFlags.Seen);
            }
            if (fountain)
            {
                int i = row * MapConstants.Cols + col - 1;
                terrain[i] = (byte)TerrainKind.Feature;
                var chars = snap["chars"].AsInt32Array();
                chars[i] = '{';
                snap["chars"] = chars;
            }
            snap["terrain"] = terrain;
            snap["flags"] = flags;
            return snap;
        }

        FogVolume[] Volumes() => view.MistVolumes().ToArray();
        FogVolume[] Active() => Volumes().Where(v => v.IsVisibleInTree()).ToArray();
        bool Covers(FogVolume v, int x, int y) =>
            Mathf.Abs(v.GlobalPosition.X - (col + x)) < v.Size.X / 2f
            && Mathf.Abs(v.GlobalPosition.Z - (row + y)) < v.Size.Z / 2f;

        view.Apply(PoolSnap(new[] { (0, 0) }));
        var single = Active();
        ctx.Check("one visible water tile has a shallow box of mist", single.Length == 1
            && single[0].Shape == RenderingServer.FogVolumeShape.Box
            && single[0].Size.IsEqualApprox(new Vector3(1, 0.3f, 1)) && Covers(single[0], 0, 0)
            && Mathf.IsEqualApprox(single[0].GlobalPosition.Y - single[0].Size.Y / 2f, -0.125f));

        var lShape = PoolSnap(new[] { (0, 0), (1, 0), (0, 1), (0, 2) });
        view.Apply(lShape);
        var lVolumes = Active();
        ctx.Check("matching runs merge and the dry corner of an L-shaped pool stays clear",
            lVolumes.Length == 2 && lVolumes.Any(v => v.Size.X == 1 && v.Size.Z == 2)
            && lVolumes.Any(v => Covers(v, 1, 0)) && lVolumes.All(v => !Covers(v, 1, 1)));
        ctx.Check("pool volumes share a compiled fog material",
            lVolumes.Length == 2 && lVolumes[0].Material == lVolumes[1].Material
            && lVolumes[0].Material is ShaderMaterial sm && sm.Shader.GetShaderUniformList().Count > 0);

        view.Apply(lShape);
        ctx.Check("repeated pool snapshots reuse the same volumes",
            lVolumes.Length == 2 && lVolumes.SequenceEqual(Active()) && Volumes().Length == 2);

        var ring = (from y in Enumerable.Range(0, 3) from x in Enumerable.Range(0, 3)
                    where x != 1 || y != 1 select (x, y)).ToArray();
        view.Apply(PoolSnap(ring));
        var ringVolumes = Active();
        ctx.Check("a pool with a dry center leaves the hole clear",
            ringVolumes.Length == 4 && ringVolumes.All(v => !Covers(v, 1, 1))
            && ring.All(p => ringVolumes.Count(v => Covers(v, p.x, p.y)) == 1));

        view.Apply(PoolSnap(ring, visible: false, fountain: true, waterTerrain: TerrainKind.None));
        ctx.Check("a fountain and remembered pool have no mist", Active().Length == 0
            && view.KnownTerrain[row * MapConstants.Cols + col] == (byte)TerrainKind.Water);
        view.Apply(lShape);
        ctx.Check("returning to view reuses the pool volume nodes",
            Active().Length == 2 && Volumes().SequenceEqual(ringVolumes));
        view.Apply(PoolSnap(System.Array.Empty<(int, int)>(), depth: 2));
        ctx.Check("changing to a dry depth hides all previous mist", Active().Length == 0);
        view.QueueFree();
    }

    private static async Task RunPoolBanks(TestContext ctx)
    {
        var view = new LevelView();
        ctx.Root.AddChild(view);
        await ctx.WaitFrame();
        var (terrain, flags) = TestContext.Room(8, 8, 12, 12);
        var corner = new TilePos(9, 9);
        var hero = new Vector2I(12, 12);
        for (int y = 9; y <= 11; y++)
            for (int x = 9; x <= 11; x++)
                terrain[new TilePos(x, y).Index] = (byte)TerrainKind.Water;

        int Apply()
        {
            view.Apply(TestContext.MakeSnap(terrain, flags, hero));
            return view.Blocks["bank"].InstanceCount;
        }

        byte CornerKind()
        {
            using var mask = FogMask.BuildVisibility(view.KnownTerrain, flags);
            return (byte)mask.GetPixel(corner.X, corner.Y).A8;
        }

        ctx.Check("connected 3x3 water has only eight bank instances", Apply() == 8);
        flags[corner.Index] = 0;
        ctx.Check("unrevealed diagonal closes the center corner", Apply() == 8
            && view.Blocks["water"].InstanceCount == 8 && CornerKind() == 0);
        terrain[corner.Index] = (byte)TerrainKind.Corridor;
        ctx.Check("hidden corridor gives the same bank and shader input as hidden water",
            Apply() == 8 && CornerKind() == 0);
        flags[corner.Index] = (byte)TileFlags.CanSee;
        ctx.Check("revealing corridor selects exposed rock at that corner",
            Apply() == 8 && CornerKind() == (byte)TerrainKind.Corridor);
        terrain[corner.Index] = (byte)TerrainKind.Lava;
        ctx.Check("lava meeting water has its own bank", Apply() == 9
            && view.Blocks["lava"].InstanceCount == 1 && CornerKind() == (byte)TerrainKind.Lava);
        terrain[corner.Index] = (byte)TerrainKind.None;
        flags[corner.Index] = (byte)TileFlags.Seen;
        ctx.Check("remembered lava retains its shoreline", Apply() == 9 && CornerKind() == (byte)TerrainKind.Lava);
        view.Apply(TestContext.MakeSnap(depth: 2));
        ctx.Check("dry depth clears the bank batch", view.Blocks["bank"].InstanceCount == 0);
        ctx.Check("returning restores the remembered shoreline", Apply() == 9 && CornerKind() == (byte)TerrainKind.Lava);
        terrain[corner.Index] = (byte)TerrainKind.Water;
        flags[corner.Index] = (byte)TileFlags.CanSee;
        ctx.Check("revealed water opens the center corner", Apply() == 8 && view.Blocks["lava"].InstanceCount == 0);
        view.QueueFree();
    }

    /// <summary>
    /// A pit opens the floor, stays when a creature stands on it, shows no trap Card, and whoever the Core has down in
    /// it stands down in it.
    /// </summary>
    private static async Task RunPit(TestContext ctx)
    {
        var view = new LevelView();
        ctx.Root.AddChild(view);
        await ctx.WaitFrame();
        string id = TestContext.UseJackal(view);
        var (terrain, flags) = TestContext.Room(8, 8, 12, 12);
        var pit = new Vector2I(10, 10);
        int at = new TilePos(pit.X, pit.Y).Index;
        terrain[at] = (byte)TerrainKind.Pit;
        var down = LevelView.TileCentre(pit) + Vector3.Down * LevelView.PitSink;

        view.Apply(WithTrap(TestContext.MakeSnap(terrain, flags, new Vector2I(9, 9)), pit, glyph: -1));
        int floors = view.Blocks["floor"].InstanceCount;
        ctx.Check("pit: its own floor, no flagstones under it", view.Blocks["pit"].InstanceCount == 1
            && view.Blocks["pit_rim"].InstanceCount == 1 && floors == 3 * 3 - 1,
            $"pit {view.Blocks["pit"].InstanceCount}, rim {view.Blocks["pit_rim"].InstanceCount}, floors {floors}");
        ctx.Check("pit: no trap Card", VisibleCards(view) == 0, $"{VisibleCards(view)} Cards");

        // a jackal on the pit, not in it (flying, or climbed out); the Bridge sends the pit under it (nhb_terrain_under)
        view.Apply(TestContext.WithJackals(TestContext.MakeSnap(terrain, flags, new Vector2I(9, 9)), pit));
        var jackal = view.Models[id][0].Position;
        ctx.Check("pit: kept under a creature", view.Blocks["pit"].InstanceCount == 1, $"{view.Blocks["pit"].InstanceCount} pits");
        ctx.Check("pit: a creature not in it stands at the rim", jackal.IsEqualApprox(LevelView.TileCentre(pit)), $"{jackal}");

        view.Apply(TestContext.MakeSnap(terrain, flags, new Vector2I(9, 9))); // out of sight: it shows up again in place
        var inPit = (byte[])flags.Clone();
        inPit[at] |= (byte)TileFlags.InPit;
        view.Apply(TestContext.WithJackals(TestContext.MakeSnap(terrain, inPit, new Vector2I(9, 9)), pit));
        jackal = view.Models[id][0].Position;
        ctx.Check("pit: a creature in it stands down in it", jackal.IsEqualApprox(down), $"{jackal}");

        view.AnimateMovement = false;
        view.Apply(TestContext.MakeSnap(terrain, inPit, pit));
        ctx.Check("pit: the Hero in it stands down in it", view.HeroDrawnPosition().IsEqualApprox(down), $"{view.HeroDrawnPosition()}");
        view.QueueFree();
    }

    /// <summary>
    /// A statue draws its monster's model (a Card without one); a rolling boulder trap draws its plate and no Card,
    /// and the plate stays while a creature stands on it; a sleeping gas trap draws its vent and no Card.
    /// </summary>
    private static async Task RunStatueAndTrapBlocks(TestContext ctx)
    {
        var view = new LevelView();
        ctx.Root.AddChild(view);
        await ctx.WaitFrame();
        string id = TestContext.UseJackal(view);
        var (terrain, flags) = TestContext.Room(8, 8, 12, 12);
        var hero = new Vector2I(9, 9);
        var tile = new Vector2I(10, 10);
        int statue = TestContext.FirstGlyph(g => NetHackBridgeClient.StatueSpecies(g) == TestContext.Jackal);
        int plate = TestContext.FirstGlyph(g => NetHackBridgeClient.TrapType(g) == TrapKind.RollingBoulder);

        var withStatue = TestContext.MakeSnap(terrain, flags, hero);
        TestContext.WithGlyph(withStatue, tile, GlyphClass.Object, 'd', statue);
        view.Apply(withStatue);
        var drawn = view.Statues[id];
        ctx.Check("statue: its monster's model, no Card", drawn.Count == 1 && drawn[0].Visible && VisibleCards(view) == 0,
            $"glyph {statue}, {drawn.Count} statues, {VisibleCards(view)} Cards");

        var scene = view.ModelScenes[id];
        view.ModelScenes[id] = null;
        view.Apply(withStatue);
        ctx.Check("statue: a Card without a model", !drawn[0].Visible && VisibleCards(view) == 1, $"{VisibleCards(view)} Cards");
        view.ModelScenes[id] = scene;

        view.Apply(WithTrap(TestContext.MakeSnap(terrain, flags, hero), tile, plate));
        ctx.Check("plate: its block, no Card", view.Blocks["trap_plate"].InstanceCount == 1 && VisibleCards(view) == 0,
            $"glyph {plate}, {view.Blocks["trap_plate"].InstanceCount} plates, {VisibleCards(view)} Cards");
        view.Apply(TestContext.WithJackals(TestContext.MakeSnap(terrain, flags, hero), tile));
        ctx.Check("plate: kept under a creature", view.Blocks["trap_plate"].InstanceCount == 1,
            $"{view.Blocks["trap_plate"].InstanceCount} plates");

        int vent = TestContext.FirstGlyph(g => NetHackBridgeClient.TrapType(g) == TrapKind.SleepingGas);
        view.Apply(WithTrap(TestContext.MakeSnap(terrain, flags, hero), new Vector2I(11, 10), vent));
        ctx.Check("gas vent: its block, no Card", view.Blocks["trap_gas_vent"].InstanceCount == 1 && VisibleCards(view) == 0,
            $"glyph {vent}, {view.Blocks["trap_gas_vent"].InstanceCount} vents, {VisibleCards(view)} Cards");
        view.QueueFree();
    }

    private static int VisibleCards(LevelView view) => view.Cards.Count(c => c.Visible);

    /// <summary>A trap (its char, '^', and <paramref name="glyph"/>) shown on <paramref name="tile"/> of <paramref name="snap"/>.</summary>
    private static Dictionary WithTrap(Dictionary snap, Vector2I tile, int glyph) =>
        TestContext.WithGlyph(snap, tile, GlyphClass.Terrain, TerrainShapes.TrapChar, glyph);

    public static async Task RunLevelDash(TestContext ctx)
    {
        const int Y = 5;

        var view = new LevelView();
        ctx.Root.AddChild(view);
        await ctx.WaitFrame();
        string id = TestContext.UseJackal(view);

        Dictionary DashSnap(int mx, int depth = 1) =>
            TestContext.WithJackals(TestContext.MakeSnap(hero: new Vector2I(3, Y), depth: depth), new Vector2I(mx, Y));

        int CountTrails() => view.TrailCount();

        view.Apply(DashSnap(10));
        ctx.Check("dash: first sight places model", view.Models[id].Count == 1 && view.Models[id][0].Visible);
        ctx.Check("dash: first sight no trail", CountTrails() == 0);

        view.Apply(DashSnap(11));
        ctx.Check("dash: 1 tile no trail", CountTrails() == 0);
        await ctx.WaitSeconds(0.35);

        int before = CountTrails();
        view.Apply(DashSnap(14));
        ctx.Check("dash: 3 tiles spawns trail", CountTrails() - before == 1);
        await ctx.WaitSeconds(DashTrail.Duration + 0.1);

        before = CountTrails();
        view.Apply(DashSnap(35));
        ctx.Check("dash: >14 tiles snaps without trail", CountTrails() - before == 0 && view.Models[id][0].Position.IsEqualApprox(new Vector3(35, 0, Y)));

        var vs = DashSnap(35, 2);
        vs["vanishes"] = new Godot.Collections.Array { new Dictionary { ["from_x"] = 10, ["from_y"] = Y, ["x"] = 14, ["y"] = Y, ["mon"] = TestContext.Jackal } };
        view.Apply(DashSnap(35, 2));
        before = CountTrails();
        view.Apply(vs);
        ctx.Check("vanish: spawns trail", CountTrails() - before == 1);
        await ctx.WaitSeconds(DashTrail.Duration + 0.1);

        view.QueueFree();
    }

    public static async Task RunCombatFx(TestContext ctx)
    {
        var hero = new Vector2I(19, 10);
        var jt = new Vector2I(20, 10);

        var view = new LevelView();
        ctx.Root.AddChild(view);
        await ctx.WaitFrame();
        TestContext.UseJackal(view);

        Dictionary CombatSnap(Vector2I[] jackals, Godot.Collections.Array? events = null, int depth = 1) =>
            TestContext.WithJackals(TestContext.MakeSnap(hero: hero, depth: depth, events: events), jackals);

        Dictionary Ev(string kind, Vector2I at, Vector2I from) => new()
        {
            ["kind"] = kind, ["x"] = at.X, ["y"] = at.Y, ["from_x"] = from.X, ["from_y"] = from.Y, ["mon"] = TestContext.Jackal,
        };

        view.Apply(CombatSnap(new[] { jt }));
        var jm = view.ModelAt(jt);
        ctx.Check("combat: ModelAt finds jackal", jm != null && jm.Position.IsEqualApprox(new Vector3(20, 0, 10)));
        ctx.Check("combat: ModelAt finds Hero", view.ModelAt(hero) == view.Hero);
        ctx.Check("combat: hero has fresnel rim", CombatFx.HasRim(view.HeroBody));
        ctx.Check("combat: monster has fresnel rim", CombatFx.HasRim(jm!));

        view.Apply(CombatSnap(new[] { jt }, new Godot.Collections.Array { Ev("hit", jt, hero) }));
        await ctx.WaitSeconds(0.05);
        var w = view.Fx.WordsShown();
        ctx.Check("combat: hit shows word", w.Count == 1 && w[0] == "Hit");
        ctx.Check("combat: hit flashes target", CombatFx.IsFlashing(jm!));
        await ctx.WaitSeconds(CombatFx.FlashTime + 0.1);
        ctx.Check("combat: flash clears", !CombatFx.IsFlashing(jm!));
        await ctx.WaitSeconds(CombatFx.WordTime);
        ctx.Check("combat: word goes away", view.Fx.WordsShown().Count == 0);

        view.Apply(CombatSnap(System.Array.Empty<Vector2I>(), new Godot.Collections.Array { Ev("kill", jt, jt) }));
        ctx.Check("combat: killed monster falls at Tile", GodotObject.IsInstanceValid(jm) && jm!.Visible);
        ctx.Check("combat: killed monster uses dissolve shader", CombatFx.IsDissolving(jm!));
        await ctx.WaitSeconds(CombatFx.FallTime + CombatFx.SinkTime + 0.2);
        ctx.Check("combat: killed monster freed after sink", !GodotObject.IsInstanceValid(jm));
        ctx.Check("combat: kill leaves blood", view.Fx.BloodShown() == 1);

        // The Core reports the kill two Tiles on from where the jackal was last drawn: that model dies there.
        var back = new Vector2I(22, 10);
        var ahead = new Vector2I(24, 10);
        view.Apply(CombatSnap(new[] { back }));
        var left = view.ModelAt(back);
        view.Apply(CombatSnap(System.Array.Empty<Vector2I>(), new Godot.Collections.Array { Ev("kill", ahead, ahead) }));
        ctx.Check("combat: a kill takes the model left behind", left != null && view.ModelAt(ahead) == left
            && left.Position.IsEqualApprox(LevelView.TileCentre(ahead)));

        view.Apply(CombatSnap(System.Array.Empty<Vector2I>(), null, depth: 2));
        await ctx.WaitFrame();
        ctx.Check("combat: level change clears blood", view.Fx.BloodShown() == 0);

        view.QueueFree();
    }

    public static async Task RunCombatFeel(TestContext ctx)
    {
        var fx = new CombatFx();
        var cam = new FollowCamera();
        var body = new Node3D();
        ctx.Root.AddChild(fx);
        ctx.Root.AddChild(cam);
        fx.AddChild(body);
        await ctx.WaitFrame();

        // 1. Overlapping hit-stops: only the newest restores Engine.TimeScale to 1.0. Hit-stop runs on real time, so the
        // waits leave 0.2 s either side of each edge: a slow frame cannot land a check on the wrong side.
        fx.HitStop(0.3f, 0.08f);
        ctx.Check("feel: hit-stop slows time", Engine.TimeScale < 0.2, $"{Engine.TimeScale}");
        await ctx.WaitSeconds(0.1, realTime: true);
        fx.HitStop(0.6f, 0.05f);
        await ctx.WaitSeconds(0.4, realTime: true); // past the first stop (0.3 s), inside the second (0.1 + 0.6 = 0.7 s)
        ctx.Check("feel: overlapping hit-stop holds until newest", Engine.TimeScale < 0.2, $"{Engine.TimeScale}");
        await ctx.WaitSeconds(0.4, realTime: true);
        ctx.Check("feel: overlapping hit-stop restores time scale to 1.0",
            Mathf.IsEqualApprox((float)Engine.TimeScale, 1.0f), $"{Engine.TimeScale}");

        // 2. Camera trauma: respects ShakeStrength, decays in real time during hit-stop, returns to rest pose.
        cam.Follow(new Vector3(10, 0, 10));
        cam._Process(0.016);
        var restPos = cam.Position;
        var restBasis = cam.Basis;

        cam.ShakeStrength = 0.0f;
        cam.AddTrauma(0.8f);
        cam._Process(0.05);
        ctx.Check("feel: ShakeStrength 0 keeps rest pose",
            cam.Position.IsEqualApprox(restPos) && cam.Basis.IsEqualApprox(restBasis));
        cam.ResetShake();
        cam.ShakeStrength = 1.0f;

        cam.AddTrauma(0.8f);
        Engine.TimeScale = 0.05;
        cam._Process(0.016 * 0.05); // scaled delta during hit-stop
        Engine.TimeScale = 1.0;
        ctx.Check("feel: trauma decays during hit-stop", cam.Trauma < 0.8f && cam.Trauma > 0.0f, $"{cam.Trauma}");
        ctx.Check("feel: active trauma offsets camera", !cam.Position.IsEqualApprox(restPos));

        int steps = Mathf.CeilToInt((1.0f / cam.ShakeDecay + 0.2f) / 0.1f);
        for (int i = 0; i < steps; i++)
            cam._Process(0.1);
        ctx.Check("feel: trauma decays to 0", cam.Trauma == 0.0f, $"{cam.Trauma}");
        ctx.Check("feel: camera returns to rest pose",
            cam.Position.IsEqualApprox(restPos) && cam.Basis.IsEqualApprox(restBasis));

        // 3. Overlapping squash-and-stretch tweens always settle at Vector3.One.
        fx.SquashStretch(body, new Vector3(1.3f, 0.7f, 1.3f), 0.12f);
        ctx.Check("feel: squash applies peak scale", !body.Scale.IsEqualApprox(Vector3.One));
        await ctx.WaitSeconds(0.04);
        fx.SquashStretch(body, new Vector3(1.25f, 0.75f, 1.25f), 0.12f);
        await ctx.WaitSeconds(0.2);
        ctx.Check("feel: overlapping squash ends at Vector3.One", body.Scale.IsEqualApprox(Vector3.One), body.Scale.ToString());

        // 4. Tiered feedback bundle wires trauma, hit-stop, and spark particles together.
        fx.Camera = cam;
        fx.Feedback(CombatFx.FeedbackTier.Medium, Vector3.Zero);
        int sparks = fx.BurstCount();
        ctx.Check("feel: medium bundle triggers trauma, hit-stop, sparks",
            cam.Trauma > 0.0f && Engine.TimeScale < 1.0 && sparks >= 1,
            $"trauma={cam.Trauma}, ts={Engine.TimeScale}, sparks={sparks}");
        await ctx.WaitSeconds(0.3, realTime: true); // well past the medium hit-stop
        ctx.Check("feel: bundle hit-stop restores time scale",
            Mathf.IsEqualApprox((float)Engine.TimeScale, 1.0f), $"{Engine.TimeScale}");

        // 5. Sparks land at the struck model's height: low on a newt, high on a titan.
        var newt = GD.Load<PackedScene>("res://models/monsters/newt.glb").Instantiate<Node3D>();
        var titan = GD.Load<PackedScene>("res://models/monsters/titan.glb").Instantiate<Node3D>();
        fx.AddChild(newt);
        fx.AddChild(titan);
        float hn = CombatFx.HitHeight(newt), ht = CombatFx.HitHeight(titan);
        ctx.Check("feel: hit height follows the model", hn < 0.15f && ht > 1.2f && CombatFx.HitHeight(null) == CombatFx.DefaultHitHeight,
            $"newt={hn:F2} titan={ht:F2}");
        newt.QueueFree();
        titan.QueueFree();

        cam.QueueFree();
        fx.QueueFree();
    }
}
