using System.Collections.Generic;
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
        await RunCorridor(ctx);
        await RunLevelLights(ctx);
        await RunLevelDash(ctx);
        await RunCombatFx(ctx);
        await RunCombatFeel(ctx);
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
        {
            var m = (ShaderMaterial)view.Blocks[kv.Key].MaterialOverride;
            ctx.Check($"{kv.Key} surface", m.GetShaderParameter("surface").AsInt32() == kv.Value);
        }
        var wantFill = new Vector3(0.3f, 0.4f, 0.7f) * 0.05f;
        foreach (var kv in view.Blocks)
        {
            if (kv.Key.StartsWith("arrow_") || kv.Key.StartsWith("fx_"))
                continue; // stairs arrows, falling water, flames: their own shaders, not the block one
            var m = (ShaderMaterial)kv.Value.MaterialOverride;
            ctx.Check($"{kv.Key} keeps fog glow",
                Mathf.IsEqualApprox(m.GetShaderParameter("glow_in_view").AsSingle(), 0.08f)
                && Mathf.IsEqualApprox(m.GetShaderParameter("glow_remembered").AsSingle(), 0.12f)
                && Mathf.IsEqualApprox(m.GetShaderParameter("remembered_shade").AsSingle(), 0.55f));
            var gotFill = m.GetShaderParameter("cold_fill").AsVector3();
            ctx.Check($"{kv.Key} has cold fill", gotFill.IsEqualApprox(wantFill), gotFill.ToString());
        }
        var blockShader = ((ShaderMaterial)view.Blocks["water"].MaterialOverride).Shader;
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
        ctx.Check("no instance colours", !view.Blocks["floor"].Multimesh.UseColors);

        view.QueueFree();
    }

    public static async Task RunCorridor(TestContext ctx)
    {
        const int C = MapConstants.Cols;
        var known = TestContext.FilledBytes((byte)TerrainKind.None);
        var terrain = TestContext.FilledBytes((byte)TerrainKind.None);
        known[5] = (byte)TerrainKind.Corridor;
        ctx.Check("merge keeps known under none", LevelView.MergeTerrain(known, terrain)[5] == (byte)TerrainKind.Corridor);
        terrain[5] = (byte)TerrainKind.Doorway;
        ctx.Check("merge takes new terrain", LevelView.MergeTerrain(known, terrain)[5] == (byte)TerrainKind.Doorway);
        ctx.Check("never seen stays none", LevelView.MergeTerrain(known, terrain)[6] == (byte)TerrainKind.None);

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
        view.Apply(TestContext.MakeSnap(terrain: t2, depth: 2));
        ctx.Check("level change resets known", view.KnownTerrain[idx] == (byte)TerrainKind.None);
        view.Apply(TestContext.MakeSnap(terrain: t2, depth: 1));
        ctx.Check("coming back remembers the Level", view.KnownTerrain[idx] == (byte)TerrainKind.Corridor);
        view.Reset();
        view.Apply(TestContext.MakeSnap(terrain: t2, depth: 1));
        ctx.Check("reset forgets Levels", view.KnownTerrain[idx] == (byte)TerrainKind.None && view.FogBlend == 1.0f);

        var tu = TestContext.FilledBytes((byte)TerrainKind.Stone);
        var fu = new byte[MapConstants.TileCount];
        for (int x = 10; x < 14; x++)
        {
            tu[5 * C + x] = (byte)TerrainKind.Corridor;
            fu[5 * C + x] = (byte)(TileFlags.Seen | TileFlags.CanSee);
        }
        fu[4 * C + 12] = (byte)TileFlags.Seen;
        fu[6 * C + 12] = (byte)TileFlags.Seen;
        ctx.Check("seen stone beside corridor is rock", LevelView.RockKind(tu, 12, 4, fu) == "rock");
        ctx.Check("seen stone south of corridor is front_rock", LevelView.RockKind(tu, 12, 6, fu) == "front_rock");
        ctx.Check("unseen stone ahead of corridor is nothing", LevelView.RockKind(tu, 14, 5, fu) == "");
        fu[5 * C + 14] = (byte)TileFlags.Seen;
        ctx.Check("seen stone at dead end is rock", LevelView.RockKind(tu, 14, 5, fu) == "rock");

        view.QueueFree();
    }

    public static async Task RunLevelLights(TestContext ctx)
    {
        const int C = MapConstants.Cols;
        Dictionary RoomSnap(Vector2I hero, int depth = 1)
        {
            var t = TestContext.FilledBytes((byte)TerrainKind.Stone);
            var f = new byte[MapConstants.TileCount];
            for (int y = 2; y < 19; y++)
                for (int x = 5; x < 46; x++)
                {
                    bool edge = y == 2 || y == 18 || x == 5 || x == 45;
                    t[y * C + x] = (byte)(edge ? TerrainKind.Wall : TerrainKind.Floor);
                    f[y * C + x] = (byte)(TileFlags.Seen | TileFlags.CanSee | TileFlags.Lit);
                }
            return TestContext.MakeSnap(terrain: t, flags: f, hero: hero, depth: depth);
        }

        var view = new LevelView();
        ctx.Root.AddChild(view);
        await ctx.WaitFrame();

        view.Apply(RoomSnap(new Vector2I(25, 10)));
        int onLights = view.Lights.Count(l => l.Visible);
        int onTorches = view.Torches.Count(tr => tr.Visible);
        ctx.Check("one light per torch, no fills", onTorches > 0 && onLights == onTorches, $"{onLights} lights, {onTorches} torches");
        bool embersMatch = view.Torches.All(tr =>
            tr.GetNodeOrNull<GpuParticles3D>("Embers") is GpuParticles3D ep && ep.Emitting == tr.Visible);
        ctx.Check("torch embers match visibility", embersMatch);
        ctx.Check("ambient dust emits after apply", view.AmbientDust != null && view.AmbientDust.Emitting);
        bool allHalf = true;
        for (int i = 0; i < view.Lights.Count; i++)
            if (view.Lights[i].Visible && !Mathf.IsEqualApprox(view.GetLightBaseEnergy(i), 1.5f))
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
        view._Process(LevelView.LightFade);
        bool cameUp = true;
        for (int i = 0; i < view.Lights.Count; i++)
            if (view.Lights[i].Visible && !(view.GetLightUp(i) == 1.0f && view.Lights[i].LightEnergy > 1.0f)) cameUp = false;
        ctx.Check("new torches come up", cameUp);

        view.QueueFree();
    }

    public static async Task RunLevelDash(TestContext ctx)
    {
        const int C = MapConstants.Cols;
        const int Y = 5;
        const int jackal = 0;

        var view = new LevelView();
        ctx.Root.AddChild(view);
        await ctx.WaitFrame();

        string id = NetHackBridgeClient.MonsterName(jackal).Replace(' ', '_');
        view.ModelScenes[id] = GD.Load<PackedScene>("res://models/monsters/jackal.glb");
        view.Models[id] = new List<Node3D>();

        Dictionary DashSnap(int mx, int depth = 1)
        {
            var s = TestContext.MakeSnap(hero: new Vector2I(3, Y), depth: depth);
            var g = s["gclass"].AsByteArray();
            var m = s["monsters"].AsInt32Array();
            var ch = s["chars"].AsInt32Array();
            g[Y * C + mx] = (byte)GlyphClass.Monster;
            m[Y * C + mx] = jackal;
            ch[Y * C + mx] = 100;
            s["gclass"] = g; s["monsters"] = m; s["chars"] = ch;
            return s;
        }

        int CountTrails() => view.GetChildren().Count(c =>
            c is MeshInstance3D mi && mi.MaterialOverride is ShaderMaterial sm && sm.Shader == DashTrail.GetShader());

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
        vs["vanishes"] = new Godot.Collections.Array { new Dictionary { ["from_x"] = 10, ["from_y"] = Y, ["x"] = 14, ["y"] = Y, ["mon"] = jackal } };
        view.Apply(DashSnap(35, 2));
        before = CountTrails();
        view.Apply(vs);
        ctx.Check("vanish: spawns trail", CountTrails() - before == 1);
        await ctx.WaitSeconds(DashTrail.Duration + 0.1);

        view.QueueFree();
    }

    public static async Task RunCombatFx(TestContext ctx)
    {
        const int C = MapConstants.Cols;
        var hero = new Vector2I(19, 10);
        var jt = new Vector2I(20, 10);
        const int jackal = 0;

        var view = new LevelView();
        ctx.Root.AddChild(view);
        await ctx.WaitFrame();

        string id = NetHackBridgeClient.MonsterName(jackal).Replace(' ', '_');
        view.ModelScenes[id] = GD.Load<PackedScene>("res://models/monsters/jackal.glb");
        view.Models[id] = new List<Node3D>();

        Dictionary CombatSnap(Vector2I[] jackals, Godot.Collections.Array? events = null, int depth = 1)
        {
            var s = TestContext.MakeSnap(hero: hero, depth: depth, events: events);
            var g = s["gclass"].AsByteArray();
            var m = s["monsters"].AsInt32Array();
            var ch = s["chars"].AsInt32Array();
            foreach (var p in jackals)
            {
                int i = p.Y * C + p.X;
                g[i] = (byte)GlyphClass.Monster;
                m[i] = jackal;
                ch[i] = 100;
            }
            s["gclass"] = g; s["monsters"] = m; s["chars"] = ch;
            return s;
        }

        Dictionary Ev(string kind, Vector2I at, Vector2I from) =>
            new() { ["kind"] = kind, ["x"] = at.X, ["y"] = at.Y, ["from_x"] = from.X, ["from_y"] = from.Y, ["mon"] = jackal };

        List<Label3D> Words() => view.Fx.FindChildren("*", "Label3D", true, false).OfType<Label3D>().Where(l => l.Visible).ToList();
        Material? OverlayOf(Node3D model) => model.FindChildren("*", "MeshInstance3D", true, false).OfType<MeshInstance3D>().First().MaterialOverlay;

        view.Apply(CombatSnap(new[] { jt }));
        var jm = view.ModelAt(jt);
        ctx.Check("combat: model_at finds jackal", jm != null && jm.Position.IsEqualApprox(new Vector3(20, 0, 10)));
        ctx.Check("combat: model_at finds Hero", view.ModelAt(hero) == view.Hero);
        bool HasRim(Node3D model) => CombatFx.Meshes(model).Any(mi =>
            mi.Mesh != null && mi.Mesh.GetSurfaceCount() > 0
            && mi.GetActiveMaterial(0)?.NextPass is ShaderMaterial sm
            && sm.Shader == CombatFx.GetRimShader());
        ctx.Check("combat: hero has fresnel rim", HasRim(view.HeroBody));
        ctx.Check("combat: monster has fresnel rim", HasRim(jm!));

        view.Apply(CombatSnap(new[] { jt }, new Godot.Collections.Array { Ev("hit", jt, hero) }));
        await ctx.WaitSeconds(0.05);
        var w = Words();
        ctx.Check("combat: hit shows word", w.Count == 1 && w[0].Text == "Hit");
        ctx.Check("combat: hit flashes target", OverlayOf(jm!) != null);
        await ctx.WaitSeconds(CombatFx.FlashTime + 0.1);
        ctx.Check("combat: flash clears", OverlayOf(jm!) == null);
        await ctx.WaitSeconds(CombatFx.WordTime);
        ctx.Check("combat: word goes away", Words().Count == 0);

        view.Apply(CombatSnap(System.Array.Empty<Vector2I>(), new Godot.Collections.Array { Ev("kill", jt, jt) }));
        ctx.Check("combat: killed monster falls at Tile", GodotObject.IsInstanceValid(jm) && jm!.Visible);
        bool hasDissolve = CombatFx.Meshes(jm!).Any(mi =>
            mi.Mesh != null && mi.Mesh.GetSurfaceCount() > 0
            && mi.GetActiveMaterial(0) is ShaderMaterial sm
            && sm.Shader == CombatFx.GetDissolveShader());
        ctx.Check("combat: killed monster uses dissolve shader", hasDissolve);
        await ctx.WaitSeconds(CombatFx.FallTime + CombatFx.SinkTime + 0.2);
        ctx.Check("combat: killed monster freed after sink", !GodotObject.IsInstanceValid(jm));
        int decals = view.Fx.FindChildren("*", "Decal", true, false).OfType<Decal>().Count(d => d.Visible);
        ctx.Check("combat: kill leaves blood", decals == 1);

        view.Apply(CombatSnap(System.Array.Empty<Vector2I>(), null, depth: 2));
        await ctx.WaitFrame();
        decals = view.Fx.FindChildren("*", "Decal", true, false).OfType<Decal>().Count(d => d.Visible);
        ctx.Check("combat: level change clears blood", decals == 0);

        view.QueueFree();
    }

    public static async Task RunCombatFeel(TestContext ctx)
    {
        async Task WaitReal(double seconds) =>
            await ctx.Tree.ToSignal(ctx.Tree.CreateTimer(seconds, true, false, true), SceneTreeTimer.SignalName.Timeout);

        var fx = new CombatFx();
        var cam = new FollowCamera();
        var body = new Node3D();
        ctx.Root.AddChild(fx);
        ctx.Root.AddChild(cam);
        fx.AddChild(body);
        await ctx.WaitFrame();

        // 1. Overlapping hit-stops: only the newest restores Engine.TimeScale to 1.0.
        fx.HitStop(0.06f, 0.08f);
        ctx.Check("feel: hit-stop slows time", Engine.TimeScale < 0.2, $"{Engine.TimeScale}");
        await WaitReal(0.03);
        fx.HitStop(0.08f, 0.05f);
        await WaitReal(0.04); // past first stop (0.06s), still inside second (0.03 + 0.08 = 0.11s)
        ctx.Check("feel: overlapping hit-stop holds until newest", Engine.TimeScale < 0.2, $"{Engine.TimeScale}");
        await WaitReal(0.07);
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
        int sparks = fx.GetChildren().OfType<CpuParticles3D>().Count();
        ctx.Check("feel: medium bundle triggers trauma, hit-stop, sparks",
            cam.Trauma > 0.0f && Engine.TimeScale < 1.0 && sparks >= 1,
            $"trauma={cam.Trauma}, ts={Engine.TimeScale}, sparks={sparks}");
        await WaitReal(0.1);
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
