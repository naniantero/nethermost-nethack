using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Godot;
using NetHack3D.Core;

namespace NetHack3D.Tests;

public static class MeshAndFogTests
{
    /// <summary>Wall and environment meshes stay under this many triangles: they are MultiMeshed across the whole map.</summary>
    private const int MaxEnvTris = 1500;

    /// <summary>Item meshes stay under this many triangles: smooth lathes, a few per screen, MultiMeshed.</summary>
    private const int MaxItemTris = 800;

    /// <summary>A wall has more than this many triangles: masonry courses with bevelled stones, not a box.</summary>
    private const int MinWallTris = 101;

    public static async Task RunAll(TestContext ctx)
    {
        await RunDashTrail(ctx);
        await RunWallAndEnvMesh(ctx);
        await RunItemMesh(ctx);
        await RunUnseenMist(ctx);
        RunFogMask(ctx);
    }

    /// <summary>A remembered unseen creature ('I', no species) is drawn as mist, not a Card, and flares at a blow.</summary>
    public static async Task RunUnseenMist(TestContext ctx)
    {
        var v = new LevelView();
        ctx.Root.AddChild(v);
        await ctx.WaitFrame();
        var at = new Vector2I(6, 5);

        Godot.Collections.Dictionary Snap(bool marker, Godot.Collections.Array? events = null)
        {
            var snap = TestContext.MakeSnap(hero: new Vector2I(5, 5), events: events);
            var gclass = snap["gclass"].AsByteArray();
            var monsters = snap["monsters"].AsInt32Array();
            var chars = snap["chars"].AsInt32Array();
            int i = new TilePos(at.X, at.Y).Index;
            if (marker)
            {
                gclass[i] = (byte)GlyphClass.Monster;
                monsters[i] = -1;
                chars[i] = 'I';
            }
            snap["gclass"] = gclass; // Variant copies arrays: fill first, then store
            snap["monsters"] = monsters;
            snap["chars"] = chars;
            return snap;
        }

        v.Apply(Snap(true));
        var shown = v.UnseenMists().Where(q => q.Visible).ToList();
        ctx.Check("unseen creature gets no Card", v.CardsShown().Count == 0, string.Join(",", v.CardsShown()));
        ctx.Check("unseen creature gets one mist on its Tile", shown.Count == 1
            && Mathf.IsEqualApprox(shown[0].Position.X, at.X) && Mathf.IsEqualApprox(shown[0].Position.Z, at.Y),
            string.Join(",", shown.Select(q => q.Position)));
        var shader = ((ShaderMaterial)((QuadMesh)shown[0].Mesh).Material).Shader;
        ctx.Check("unseen mist shader compiles", shader.GetShaderUniformList().Count > 0);

        var hit = new Godot.Collections.Array
        {
            new Godot.Collections.Dictionary { ["kind"] = "hit", ["x"] = at.X, ["y"] = at.Y, ["from_x"] = 5, ["from_y"] = 5, ["mon"] = -1 },
        };
        v.Apply(Snap(true, hit));
        var tile = new TilePos(at.X, at.Y);
        ctx.Check("a blow at the mist flares it", v.UnseenMistFlare(tile) > 0.9f, v.UnseenMistFlare(tile)?.ToString() ?? "none");
        await ctx.WaitSeconds(UnseenMist.FlareTime + 0.2, realTime: true); // real time: a hit-stop may slow the game's
        ctx.Check("the flare settles", v.UnseenMistFlare(tile) < 0.01f, v.UnseenMistFlare(tile)?.ToString() ?? "none");

        v.Apply(Snap(false));
        ctx.Check("mist goes when the marker does", v.UnseenMists().All(q => !q.Visible));
        v.QueueFree();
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
        CheckEnvMesh(ctx, "floor", EnvMesh.Floor(), 40);
        CheckEnvMesh(ctx, "door", EnvMesh.Door(1.3f, 2), 100);
        CheckEnvMesh(ctx, "front_door", EnvMesh.Door(LevelView.FrontWallH + 0.05f, 1), 80);
        CheckEnvMesh(ctx, "stairs_up", EnvMesh.StairsUp(), 50);
        CheckEnvMesh(ctx, "stairs_down", EnvMesh.StairsDown(), 60);
        CheckMesh(ctx, "bars", EnvMesh.Bars(LevelView.WallH), 40, MaxEnvTris);
        CheckEnvMesh(ctx, "feature", EnvMesh.Feature(), 40);

        var view = new LevelView();
        ctx.Root.AddChild(view);
        await ctx.WaitFrame();
        string[] keys = { "wall", "front_wall", "floor", "door", "front_door", "stairs_up", "stairs_down", "bars", "feature" };
        foreach (var k in keys)
            ctx.Check($"LevelView {k} uses ArrayMesh", view.Blocks[k].Mesh is ArrayMesh);
        view.QueueFree();
    }

    /// <summary>
    /// What every generated mesh must be: one surface, at least <paramref name="minTris"/> and under
    /// <paramref name="maxTris"/> triangles, vertex, normal and colour arrays of one length, unit normals. Returns the
    /// normals and colours for the kind's own checks.
    /// </summary>
    private static (Vector3[] Norms, Color[] Colors) CheckMesh(TestContext ctx, string label, ArrayMesh mesh,
        int minTris, int maxTris)
    {
        ctx.Check($"{label} has surface", mesh.GetSurfaceCount() == 1);
        var arrays = mesh.SurfaceGetArrays(0);
        var verts = arrays[(int)Mesh.ArrayType.Vertex].AsVector3Array();
        var norms = arrays[(int)Mesh.ArrayType.Normal].AsVector3Array();
        var cols = arrays[(int)Mesh.ArrayType.Color].AsColorArray();
        int tris = verts.Length / 3;
        ctx.Check($"{label} polygon count", tris >= minTris && tris < maxTris, $"{tris} tris");
        ctx.Check($"{label} arrays aligned", verts.Length == norms.Length && verts.Length == cols.Length);
        ctx.Check($"{label} unit normals", norms.All(n => Mathf.IsEqualApprox(n.Length(), 1.0f)));
        return (norms, cols);
    }

    /// <summary>A normal along no axis: a bevel or facet, not a box face.</summary>
    private static bool Angled(Vector3 n) => Mathf.Abs(n.X) < 0.99f && Mathf.Abs(n.Y) < 0.99f && Mathf.Abs(n.Z) < 0.99f;

    private static void CheckWallMesh(TestContext ctx, string label, float height, int courses)
    {
        var mesh = WallMesh.Build(height, courses);
        var (norms, cols) = CheckMesh(ctx, label, mesh, MinWallTris, MaxEnvTris);
        int angled = norms.Count(Angled);
        int mortar = cols.Count(c => c.R < 0.5f);
        int stone = cols.Length - mortar;
        ctx.Check($"{label} has angled bevel/facet normals", angled > 50, $"{angled} verts");
        ctx.Check($"{label} has mortar and stone", mortar > 0 && stone > mortar, $"{mortar} mortar, {stone} stone");

        var aabb = mesh.GetAabb();
        ctx.Check($"{label} horizontal bounds within relief",
            aabb.Position.X >= -0.6f && aabb.End.X <= 0.6f && aabb.Position.Z >= -0.6f && aabb.End.Z <= 0.6f, aabb.ToString());
        ctx.Check($"{label} vertical bounds match height",
            aabb.Position.Y >= -height * 0.5f - 0.01f && aabb.End.Y <= height * 0.5f + 0.1f, aabb.ToString());
    }

    private static void CheckEnvMesh(TestContext ctx, string label, ArrayMesh mesh, int minTris)
    {
        var (norms, _) = CheckMesh(ctx, label, mesh, minTris, MaxEnvTris);
        int angled = norms.Count(Angled);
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
        ctx.Check("an item mesh for every inventory class",
            ItemMesh.ItemChars.Keys.Order().SequenceEqual(MapConstants.InventoryOrder.Select(c => (int)c).Order()));
        foreach (var kind in ItemMesh.ItemChars.Values)
        {
            var mesh = ItemMesh.Build(kind);
            var (_, cols) = CheckMesh(ctx, kind, mesh, 16, MaxItemTris);
            int tinted = cols.Count(c => c.R > 0.5f);
            ctx.Check($"{kind} has tinted vertices", tinted > 0, $"{tinted} verts");
            var aabb = mesh.GetAabb();
            ctx.Check($"{kind} grounded on y=0", Mathf.Abs(aabb.Position.Y) < 0.01f, $"min_y={aabb.Position.Y:F3}");
            ctx.Check($"{kind} fits readable tile scale",
                aabb.Size.X <= 0.65f && aabb.Size.Z <= 0.65f && aabb.Size.Y >= (kind == "weapon" ? 0.06f : 0.12f) && aabb.Size.Y <= 0.60f, aabb.Size.ToString()); // a sword lies flat
        }

        var v = new LevelView();
        ctx.Root.AddChild(v);
        await ctx.WaitFrame();

        var snap = TestContext.MakeSnap(hero: new Vector2I(8, 5));
        var flags = snap["flags"].AsByteArray();
        var gclass = TestContext.FilledBytes((byte)GlyphClass.Terrain);
        var color = TestContext.FilledBytes(7);
        var chars = TestContext.FilledInts('.');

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

        snap["flags"] = flags; // Variant copies arrays: fill first, then store
        snap["gclass"] = gclass;
        snap["color"] = color;
        snap["chars"] = chars;
        v.Apply(snap);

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

        var cards = v.CardsShown();
        ctx.Check("only unknown object uses Card", cards.Count == 1 && cards[0] == "]", string.Join(",", cards));
        v.QueueFree();
    }

    /// <summary>
    /// What the Image wrapper adds over <c>FogMaskLogic</c> (its rules: Core.Tests FogAndLightTests): the image size and
    /// format, and <c>AtTile</c>/<c>VisAtTile</c> reading the pixel of the Tile asked for.
    /// </summary>
    public static void RunFogMask(TestContext ctx)
    {
        const int C = MapConstants.Cols;
        const int R = MapConstants.Rows;
        var (t, f) = TestContext.Room(10, 4, 30, 16, TileFlags.Seen | TileFlags.CanSee);

        var img = FogMask.Build(t, f);
        ctx.Check("fog size", img.GetWidth() == C * FogMask.Res && img.GetHeight() == R * FogMask.Res && img.GetFormat() == Image.Format.Rgba8);
        var inside = FogMask.AtTile(img, new Vector2I(20, 10));
        ctx.Check("fog reads a Tile in view", inside.R >= 0.99f, inside.R.ToString());
        ctx.Check("fog reads a Tile out of view", FogMask.AtTile(img, new Vector2I(50, 10)).R <= 0.01f);

        var vimg = FogMask.BuildVisibility(t, f);
        ctx.Check("vis size", vimg.GetWidth() == C && vimg.GetHeight() == R);
        ctx.Check("vis floor open", FogMask.VisAtTile(vimg, new Vector2I(20, 10)).R >= 0.99f);
        ctx.Check("vis wall closed", FogMask.VisAtTile(vimg, new Vector2I(20, 4)).R <= 0.01f);
    }
}
