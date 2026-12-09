using System.Collections.Generic;
using System.Threading.Tasks;
using Godot;
using Godot.Collections;
using NetHack3D.Core;

namespace NetHack3D.Tests;

public static class MeshAndFogTests
{
    public static async Task RunAll(TestContext ctx)
    {
        await RunDashTrail(ctx);
        await RunWallAndEnvMesh(ctx);
        await RunItemMesh(ctx);
        RunFogMask(ctx);
    }

    public static async Task RunDashTrail(TestContext ctx)
    {
        var host = new Node3D();
        ctx.Root.AddChild(host);
        await ctx.WaitFrame();

        ctx.Check("tiny jump skipped", DashTrail.Spawn(host, new Vector3(1, 0, 1), new Vector3(1, 0, 1), DashTrail.DefaultColor) == null);

        var from = new Vector3(2, 0, 3);
        var to = new Vector3(5, 0, 7);
        var mi = DashTrail.Spawn(host, from, to, DashTrail.DefaultColor);
        ctx.Check("spawns MeshInstance3D", mi != null && mi.GetParent() == host);
        ctx.Check("ribbon mesh valid", mi!.Mesh is ArrayMesh am && am.GetSurfaceCount() == 1);
        ctx.Check("no shadow casting", mi.CastShadow == GeometryInstance3D.ShadowCastingSetting.Off);
        ctx.Check("shader material set", mi.MaterialOverride is ShaderMaterial);
        ctx.Check("starts at from", mi.Position.IsEqualApprox(new Vector3(2, DashTrail.TrailY, 3)), mi.Position.ToString());
        var tip = mi.Transform * new Vector3(0, 0, 1);
        ctx.Check("reaches to", tip.IsEqualApprox(new Vector3(5, DashTrail.TrailY, 7)), tip.ToString());

        await ctx.WaitSeconds(DashTrail.Duration + 0.1);
        ctx.Check("auto-freed after duration", !GodotObject.IsInstanceValid(mi));
        host.QueueFree();
    }

    public static async Task RunWallAndEnvMesh(TestContext ctx)
    {
        CheckStoneIds(ctx, "wall", WallMesh.Build(LevelView.WallH, 4), 16);
        CheckStoneIds(ctx, "front_wall", WallMesh.Build(LevelView.FrontWallH, 1), 8);
        CheckStoneIds(ctx, "floor", EnvMesh.Floor(), 4);
        CheckWallMesh(ctx, "wall", LevelView.WallH, 4);
        CheckWallMesh(ctx, "front_wall", LevelView.FrontWallH, 1);
        CheckEnvMesh(ctx, "floor", EnvMesh.Floor(), 40, true);
        CheckEnvMesh(ctx, "door", EnvMesh.Door(1.3f, 2), 100, true);
        CheckEnvMesh(ctx, "front_door", EnvMesh.Door(LevelView.FrontWallH + 0.05f, 1), 80, true);
        CheckEnvMesh(ctx, "stairs_up", EnvMesh.StairsUp(), 50, true);
        CheckEnvMesh(ctx, "stairs_down", EnvMesh.StairsDown(), 60, true);
        CheckEnvMesh(ctx, "bars", EnvMesh.Bars(LevelView.WallH), 40, false);
        CheckEnvMesh(ctx, "feature", EnvMesh.Feature(), 40, true);

        var view = new LevelView();
        ctx.Root.AddChild(view);
        await ctx.WaitFrame();
        string[] keys = { "wall", "front_wall", "floor", "door", "front_door", "stairs_up", "stairs_down", "bars", "feature" };
        foreach (var k in keys)
            ctx.Check($"LevelView {k} uses ArrayMesh", view.Blocks[k].Multimesh.Mesh is ArrayMesh);
        view.QueueFree();
    }

    private static void CheckWallMesh(TestContext ctx, string label, float height, int courses)
    {
        var mesh = WallMesh.Build(height, courses);
        ctx.Check($"{label} has surface", mesh.GetSurfaceCount() == 1);
        var arrays = mesh.SurfaceGetArrays(0);
        var verts = arrays[(int)Mesh.ArrayType.Vertex].AsVector3Array();
        var norms = arrays[(int)Mesh.ArrayType.Normal].AsVector3Array();
        var cols = arrays[(int)Mesh.ArrayType.Color].AsColorArray();
        int tris = verts.Length / 3;
        ctx.Check($"{label} polygon count", tris > 100 && tris < 1500, $"{tris} tris");
        ctx.Check($"{label} arrays aligned", verts.Length == norms.Length && verts.Length == cols.Length);

        bool unitOk = true;
        int angled = 0, mortar = 0, stone = 0;
        for (int i = 0; i < verts.Length; i++)
        {
            var n = norms[i];
            if (!Mathf.IsEqualApprox(n.Length(), 1.0f)) unitOk = false;
            if (Mathf.Abs(n.X) < 0.99f && Mathf.Abs(n.Y) < 0.99f && Mathf.Abs(n.Z) < 0.99f) angled++;
            if (cols[i].R < 0.5f) mortar++; else stone++;
        }
        ctx.Check($"{label} unit normals", unitOk);
        ctx.Check($"{label} has angled bevel/facet normals", angled > 50, $"{angled} verts");
        ctx.Check($"{label} has mortar and stone", mortar > 0 && stone > mortar, $"{mortar} mortar, {stone} stone");

        var aabb = mesh.GetAabb();
        ctx.Check($"{label} horizontal bounds within relief",
            aabb.Position.X >= -0.6f && aabb.End.X <= 0.6f && aabb.Position.Z >= -0.6f && aabb.End.Z <= 0.6f, aabb.ToString());
        ctx.Check($"{label} vertical bounds match height",
            aabb.Position.Y >= -height * 0.5f - 0.01f && aabb.End.Y <= height * 0.5f + 0.1f, aabb.ToString());
    }

    private static void CheckEnvMesh(TestContext ctx, string label, ArrayMesh mesh, int minTris, bool wantAngled)
    {
        ctx.Check($"{label} has surface", mesh.GetSurfaceCount() == 1);
        var arrays = mesh.SurfaceGetArrays(0);
        var verts = arrays[(int)Mesh.ArrayType.Vertex].AsVector3Array();
        var norms = arrays[(int)Mesh.ArrayType.Normal].AsVector3Array();
        var cols = arrays[(int)Mesh.ArrayType.Color].AsColorArray();
        int tris = verts.Length / 3;
        ctx.Check($"{label} polygon count", tris >= minTris && tris < 1500, $"{tris} tris");
        bool unitOk = true;
        int angled = 0;
        for (int i = 0; i < verts.Length; i++)
        {
            if (!Mathf.IsEqualApprox(norms[i].Length(), 1.0f)) unitOk = false;
            if (Mathf.Abs(norms[i].X) < 0.99f && Mathf.Abs(norms[i].Y) < 0.99f && Mathf.Abs(norms[i].Z) < 0.99f) angled++;
        }
        ctx.Check($"{label} unit normals", unitOk);
        ctx.Check($"{label} colors aligned", cols.Length == verts.Length);
        if (wantAngled)
            ctx.Check($"{label} has angled bevel normals", angled > 12, $"{angled} verts");
    }

    private static void CheckStoneIds(TestContext ctx, string label, ArrayMesh mesh, int minIds)
    {
        var cols = mesh.SurfaceGetArrays(0)[(int)Mesh.ArrayType.Color].AsColorArray();
        bool onePerTri = true;
        var ids = new HashSet<float>();
        for (int i = 0; i < cols.Length; i += 3)
        {
            float a = cols[i].A;
            if (!(Mathf.IsEqualApprox(a, cols[i + 1].A) && Mathf.IsEqualApprox(a, cols[i + 2].A)))
                onePerTri = false;
            if (cols[i].R > 0.5f)
                ids.Add(Mathf.Snapped(a, 0.001f));
        }
        ctx.Check($"{label} one stone id per triangle", onePerTri);
        ctx.Check($"{label} stones have distinct ids", ids.Count >= minIds, $"{ids.Count} ids");
    }

    public static async Task RunItemMesh(TestContext ctx)
    {
        foreach (var kind in ItemMesh.ItemChars.Values)
        {
            var mesh = ItemMesh.Build(kind);
            ctx.Check($"{kind} has surface", mesh.GetSurfaceCount() == 1);
            var arrays = mesh.SurfaceGetArrays(0);
            var verts = arrays[(int)Mesh.ArrayType.Vertex].AsVector3Array();
            var norms = arrays[(int)Mesh.ArrayType.Normal].AsVector3Array();
            var cols = arrays[(int)Mesh.ArrayType.Color].AsColorArray();
            int tris = verts.Length / 3;
            ctx.Check($"{kind} polygon count", tris >= 16 && tris < 800, $"{tris} tris"); // smooth lathes; a few per screen, MultiMeshed
            ctx.Check($"{kind} arrays aligned", verts.Length == norms.Length && verts.Length == cols.Length);
            bool unitOk = true;
            int tinted = 0;
            for (int i = 0; i < verts.Length; i++)
            {
                if (!Mathf.IsEqualApprox(norms[i].Length(), 1.0f)) unitOk = false;
                if (cols[i].R > 0.5f) tinted++;
            }
            ctx.Check($"{kind} unit normals", unitOk);
            ctx.Check($"{kind} has tinted vertices", tinted > 0, $"{tinted} verts");
            var aabb = mesh.GetAabb();
            ctx.Check($"{kind} grounded on y=0", Mathf.Abs(aabb.Position.Y) < 0.01f, $"min_y={aabb.Position.Y:F3}");
            ctx.Check($"{kind} fits readable tile scale",
                aabb.Size.X <= 0.65f && aabb.Size.Z <= 0.65f && aabb.Size.Y >= (kind == "weapon" ? 0.06f : 0.12f) && aabb.Size.Y <= 0.60f, aabb.Size.ToString()); // a sword lies flat
        }

        var v = new LevelView();
        ctx.Root.AddChild(v);
        await ctx.WaitFrame();

        var terrain = TestContext.FilledBytes((byte)TerrainKind.Floor);
        var flags = TestContext.FilledBytes((byte)(TileFlags.CanSee | TileFlags.Lit | TileFlags.Seen));
        var gclass = TestContext.FilledBytes((byte)GlyphClass.Terrain);
        var color = TestContext.FilledBytes(7);
        var chars = TestContext.FilledInts(46);
        var mons = TestContext.FilledInts(-1);

        (int X, int Y, int Ch, byte Col, byte Fl)[] items =
        {
            (10, 5, 33, 1, (byte)(TileFlags.CanSee | TileFlags.Lit | TileFlags.Seen)),
            (11, 5, 33, 4, (byte)TileFlags.Seen),
            (12, 5, 63, 7, (byte)(TileFlags.CanSee | TileFlags.Lit | TileFlags.Seen)),
            (13, 5, 36, 11, (byte)(TileFlags.CanSee | TileFlags.Lit | TileFlags.Seen)),
            (14, 5, 42, 2, (byte)(TileFlags.CanSee | TileFlags.Lit | TileFlags.Seen)),
            (15, 5, 41, 14, (byte)(TileFlags.CanSee | TileFlags.Lit | TileFlags.Seen)),
            (16, 5, 91, 9, (byte)(TileFlags.CanSee | TileFlags.Lit | TileFlags.Seen)),
            (17, 5, 47, 6, (byte)(TileFlags.CanSee | TileFlags.Lit | TileFlags.Seen)),
            (18, 5, 61, 11, (byte)(TileFlags.CanSee | TileFlags.Lit | TileFlags.Seen)),
            (19, 5, 34, 14, (byte)(TileFlags.CanSee | TileFlags.Lit | TileFlags.Seen)),
            (20, 5, 37, 3, (byte)(TileFlags.CanSee | TileFlags.Lit | TileFlags.Seen)),
            (21, 5, 40, 3, (byte)(TileFlags.CanSee | TileFlags.Lit | TileFlags.Seen)),
            (22, 5, 43, 5, (byte)(TileFlags.CanSee | TileFlags.Lit | TileFlags.Seen)),
            (23, 5, 96, 7, (byte)(TileFlags.CanSee | TileFlags.Lit | TileFlags.Seen)),
            (24, 5, 48, 0, (byte)(TileFlags.CanSee | TileFlags.Lit | TileFlags.Seen)),
            (25, 5, 95, 7, (byte)(TileFlags.CanSee | TileFlags.Lit | TileFlags.Seen)),
            (26, 5, 93, 13, (byte)(TileFlags.CanSee | TileFlags.Lit | TileFlags.Seen)),
        };
        foreach (var it in items)
        {
            int idx = it.Y * MapConstants.Cols + it.X;
            gclass[idx] = (byte)GlyphClass.Object;
            chars[idx] = it.Ch;
            color[idx] = it.Col;
            flags[idx] = it.Fl;
        }

        v.Apply(new Dictionary
        {
            ["terrain"] = terrain, ["flags"] = flags, ["gclass"] = gclass, ["color"] = color,
            ["chars"] = chars, ["monsters"] = mons, ["lights"] = new Godot.Collections.Array(),
            ["hero"] = new Vector2I(8, 5), ["depth"] = 1, ["dnum"] = 0,
        });

        foreach (var kind in ItemMesh.ItemChars.Values)
        {
            int want = kind == "potion" ? 2 : 1;
            ctx.Check($"{kind} MultiMesh count == {want}", v.Items[kind].Multimesh.InstanceCount == want);
        }
        ctx.Check("orb MultiMesh count == 16", v.ItemOrbs.Multimesh.InstanceCount == 16);

        var cdSeen = LevelView.ItemCustomData(1, true);
        var cdRem = LevelView.ItemCustomData(4, false);
        ctx.Check("potion MultiMesh uses custom data", v.Items["potion"].Multimesh.UseCustomData);
        ctx.Check("seen item custom_data.a == 1.0 and red > blue", Mathf.IsEqualApprox(cdSeen.A, 1.0f) && cdSeen.R > cdSeen.B, cdSeen.ToString());
        ctx.Check("remembered item custom_data.a == 0.0 and blue > red", Mathf.IsEqualApprox(cdRem.A, 0.0f) && cdRem.B > cdRem.R, cdRem.ToString());

        int visibleCards = 0;
        string cardText = "";
        foreach (var c in v.Cards)
        {
            if (c.Visible) { visibleCards++; cardText = c.Text; }
        }
        ctx.Check("only unknown object uses Card", visibleCards == 1 && cardText == "]", $"{visibleCards} cards ({cardText})");
        v.QueueFree();
    }

    public static void RunFogMask(TestContext ctx)
    {
        const int C = MapConstants.Cols;
        const int R = MapConstants.Rows;
        var t = TestContext.FilledBytes((byte)TerrainKind.Floor);
        var f = TestContext.FilledBytes((byte)TileFlags.Seen);
        for (int y = 5; y < 15; y++)
            for (int x = 10; x < 30; x++)
                f[y * C + x] |= (byte)TileFlags.CanSee;

        var img = FogMask.Build(t, f);
        ctx.Check("fog size", img.GetWidth() == C * FogMask.Res && img.GetHeight() == R * FogMask.Res && img.GetFormat() == Image.Format.Rgba8);
        var inside = FogMask.AtTile(img, new Vector2I(20, 10));
        ctx.Check("fog deep in view", inside.R >= 0.99f, inside.R.ToString());
        ctx.Check("fog deep remembered", FogMask.AtTile(img, new Vector2I(50, 10)).R <= 0.01f);
        ctx.Check("fog reserved channels", inside.B <= 0.01f && inside.A >= 0.99f);

        ulong t0 = Time.GetTicksUsec();
        for (int i = 0; i < 20; i++)
            FogMask.Build(t, f);
        double avg = (Time.GetTicksUsec() - t0) / 20.0;
        ctx.Check("fog fast enough", avg < 5000.0, $"{avg:F0} us");

        var vt = TestContext.FilledBytes((byte)TerrainKind.Stone);
        var vf = new byte[C * R];
        for (int y = 5; y < 10; y++)
            for (int x = 10; x < 16; x++)
            {
                bool edge = y == 5 || y == 9 || x == 10 || x == 15;
                vt[y * C + x] = (byte)(edge ? TerrainKind.Wall : TerrainKind.Floor);
                vf[y * C + x] = (byte)(TileFlags.Seen | TileFlags.CanSee);
            }
        vt[9 * C + 12] = (byte)TerrainKind.DoorClosed;
        vt[7 * C + 10] = (byte)TerrainKind.DoorClosed;
        vt[7 * C + 15] = (byte)TerrainKind.DoorOpen;
        var vimg = FogMask.BuildVisibility(vt, vf);
        ctx.Check("vis size", vimg.GetWidth() == C && vimg.GetHeight() == R);
        ctx.Check("vis floor open", FogMask.VisAtTile(vimg, new Vector2I(12, 7)).R >= 0.99f);
        ctx.Check("vis wall closed", FogMask.VisAtTile(vimg, new Vector2I(12, 5)).R <= 0.01f);
        ctx.Check("vis unseen stone unexplored", FogMask.VisAtTile(vimg, new Vector2I(1, 1)).B >= 0.99f);
        var dx = FogMask.VisAtTile(vimg, new Vector2I(12, 9));
        ctx.Check("vis closed door along X", dx.R <= 0.01f && dx.G > 0.4f && dx.G < 0.6f, dx.ToString());
        var dz = FogMask.VisAtTile(vimg, new Vector2I(10, 7));
        ctx.Check("vis closed door along Z", dz.R <= 0.01f && dz.G >= 0.99f, dz.ToString());
    }
}
