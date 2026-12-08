using Godot;

namespace NetHack3D;

/// <summary>
/// Procedural 3D polygon meshes for non-wall dungeon geometry:
/// bevelled flagstones (floor), planked iron-banded doors,
/// stone staircases, iron bars, and carved stone features.
/// Vertex COLOR encodes (surface_mask, cavity_ao, shade_or_iron, 1.0).
/// </summary>
[GlobalClass]
public partial class EnvMesh : RefCounted
{
    /// <summary>
    /// 1x0.1x1 dungeon floor tile: dark mortar bed topped with 2x2 irregular,
    /// bevelled, chiseled flagstones (with occasional chipped corners).
    /// </summary>
    public static ArrayMesh Floor()
    {
        var st = new SurfaceTool();
        st.Begin(Mesh.PrimitiveType.Triangles);

        const float bedY0 = -0.05f;
        const float bedY1 = 0.032f;
        var mortar = new Color(0.0f, 0.32f, 0.5f, 1.0f);
        AddBox(st, -0.5f, 0.5f, bedY0, bedY1, -0.5f, 0.5f, mortar, false);

        float sx = Mathf.Lerp(-0.06f, 0.06f, Hash3(11, 23, 37));
        float sz = Mathf.Lerp(-0.06f, 0.06f, Hash3(19, 41, 53));
        float[] xs = { -0.5f, sx, 0.5f };
        float[] zs = { -0.5f, sz, 0.5f };
        for (int iz = 0; iz < 2; iz++)
        {
            for (int ix = 0; ix < 2; ix++)
                AddFlagstone(st, xs[ix], xs[ix + 1], zs[iz], zs[iz + 1], bedY1,
                    0.02f, 0.032f, 0.016f, 0.026f, ix * 2 + iz + 1);
        }

        return st.Commit();
    }

    public static ArrayMesh floor() => Floor();

    /// <summary>
    /// 1xheightx0.15 wooden door: 4 bevelled vertical planks with V-grooves,
    /// `bands` raised iron strap bands wrapping both faces, and 3D iron rivets.
    /// </summary>
    public static ArrayMesh Door(float height, int bands)
    {
        var st = new SurfaceTool();
        st.Begin(Mesh.PrimitiveType.Triangles);

        float halfH = height * 0.5f;
        const float coreD = 0.052f;
        const float plankD = 0.075f;
        const float gap = 0.012f;
        const float bv = 0.018f;

        var cGroove = new Color(0.0f, 0.35f, 0.0f, 1.0f);
        AddBox(st, -0.5f, 0.5f, -halfH, halfH, -coreD, coreD, cGroove, false);

        float[] signs = { -1.0f, 1.0f };
        for (int i = 0; i < 4; i++)
        {
            float x0 = -0.5f + i * 0.25f + gap;
            float x1 = -0.5f + (i + 1) * 0.25f - gap;
            float h0 = Hash3(71, i, bands);
            float pd = plankD + Mathf.Lerp(-0.006f, 0.008f, h0);
            var cBase = new Color(1.0f, 0.55f, 0.0f, 1.0f);
            var cFace = new Color(1.0f, 1.0f, 0.0f, 1.0f);

            foreach (float s in signs)
            {
                var n = new Vector3(0, 0, s);
                float z0 = s * coreD;
                float z1 = s * pd;
                float fx0 = x0 + bv;
                float fx1 = x1 - bv;
                float fy0 = -halfH + bv;
                float fy1 = halfH - bv;
                var bBl = new Vector3(x0, -halfH, z0);
                var bBr = new Vector3(x1, -halfH, z0);
                var bTr = new Vector3(x1, halfH, z0);
                var bTl = new Vector3(x0, halfH, z0);
                var fBl = new Vector3(fx0, fy0, z1);
                var fBr = new Vector3(fx1, fy0, z1);
                var fTr = new Vector3(fx1, fy1, z1);
                var fTl = new Vector3(fx0, fy1, z1);
                AddBevel(st, bBl, bBr, fBr, fBl, n - Vector3.Up, cBase, cFace);
                AddBevel(st, bTr, bTl, fTl, fTr, n + Vector3.Up, cBase, cFace);
                AddBevel(st, bTl, bBl, fBl, fTl, n - Vector3.Right, cBase, cFace);
                AddBevel(st, bBr, bTr, fTr, fBr, n + Vector3.Right, cBase, cFace);
                AddQuad(st, fBl, fBr, fTr, fTl, n, cFace);
            }
        }

        float[] bandYs = bands == 1
            ? new[] { 0.0f }
            : new[] { -halfH + 0.3f, -halfH + 0.9f };
        var cIron = new Color(1.0f, 0.92f, 1.0f, 1.0f);
        var cIronDark = new Color(1.0f, 0.55f, 1.0f, 1.0f);
        foreach (float by in bandYs)
        {
            const float bh = 0.042f;
            float bd = plankD + 0.018f;
            AddBox(st, -0.505f, 0.505f, by - bh, by + bh, -bd, bd, cIron, false);
            for (int i = 0; i < 4; i++)
            {
                float rx = -0.375f + i * 0.25f;
                foreach (float s in signs)
                    AddPyramid(st, new Vector3(rx, by, s * bd), new Vector3(0, 0, s), 0.02f, 0.018f, cIronDark, cIron);
            }
        }

        return st.Commit();
    }

    public static ArrayMesh door(float height, int bands) => Door(height, bands);

    /// <summary>
    /// Ascending 4-step bevelled stone staircase (0.72x0.42x0.72, centred at origin).
    /// </summary>
    public static ArrayMesh StairsUp()
    {
        var st = new SurfaceTool();
        st.Begin(Mesh.PrimitiveType.Triangles);
        const int steps = 4;
        const float w = 0.72f;
        const float h = 0.42f;
        const float d = 0.72f;
        const float stepH = h / steps;
        const float stepD = d / steps;
        for (int i = 0; i < steps; i++)
        {
            float y0 = -h * 0.5f;
            float y1 = y0 + (i + 1) * stepH;
            float z0 = d * 0.5f - (i + 1) * stepD;
            float z1 = d * 0.5f - i * stepD;
            float ao = Mathf.Lerp(0.75f, 1.0f, (float)i / (steps - 1));
            var col = new Color(1.0f, ao, 1.0f, 1.0f);
            AddBevelBox(st, -w * 0.5f, w * 0.5f, y0, y1, z0, z1, 0.018f, col);
        }
        return st.Commit();
    }

    public static ArrayMesh stairs_up() => StairsUp();

    /// <summary>
    /// Sunken stone stairwell curb with descending steps (0.78x0.12x0.78).
    /// </summary>
    public static ArrayMesh StairsDown()
    {
        var st = new SurfaceTool();
        st.Begin(Mesh.PrimitiveType.Triangles);
        const float outer = 0.39f;
        const float inner = 0.27f;
        var rim = new Color(1.0f, 0.85f, 1.0f, 1.0f);
        AddBevelBox(st, -outer, outer, -0.02f, 0.06f, -outer, -inner, 0.018f, rim);
        AddBevelBox(st, -outer, outer, -0.02f, 0.06f, inner, outer, 0.018f, rim);
        AddBevelBox(st, -outer, -inner, -0.02f, 0.06f, -inner, inner, 0.018f, rim);
        AddBevelBox(st, inner, outer, -0.02f, 0.06f, -inner, inner, 0.018f, rim);
        AddBox(st, -inner, inner, -0.03f, -0.01f, -inner, inner, new Color(0.0f, 0.15f, 0.0f, 1.0f), false);
        for (int i = 0; i < 3; i++)
        {
            float t0 = -inner + i * ((inner * 2.0f) / 3.0f);
            float t1 = t0 + (inner * 2.0f) / 3.0f;
            float ty = 0.035f - i * 0.016f;
            float ao = 0.55f - i * 0.15f;
            AddBox(st, -inner, inner, -0.02f, ty, t0, t1, new Color(1.0f, ao, 1.0f, 1.0f), false);
        }
        return st.Commit();
    }

    public static ArrayMesh stairs_down() => StairsDown();

    /// <summary>
    /// Iron portcullis / jail bars (0.12xheightx1.0).
    /// </summary>
    public static ArrayMesh Bars(float height)
    {
        var st = new SurfaceTool();
        st.Begin(Mesh.PrimitiveType.Triangles);
        float halfH = height * 0.5f;
        var col = new Color(1.0f, 0.88f, 1.0f, 1.0f);
        AddBox(st, -0.045f, 0.045f, halfH - 0.09f, halfH - 0.02f, -0.5f, 0.5f, col, true);
        AddBox(st, -0.045f, 0.045f, -halfH + 0.02f, -halfH + 0.09f, -0.5f, 0.5f, col, true);
        for (int i = 0; i < 4; i++)
        {
            float z = -0.375f + i * 0.25f;
            AddBox(st, -0.032f, 0.032f, -halfH, halfH, z - 0.032f, z + 0.032f, col, false);
        }
        return st.Commit();
    }

    public static ArrayMesh bars(float height) => Bars(height);

    /// <summary>
    /// Carved stepped stone altar / pedestal (0.6x0.54x0.6, centred at origin).
    /// </summary>
    public static ArrayMesh Feature()
    {
        var st = new SurfaceTool();
        st.Begin(Mesh.PrimitiveType.Triangles);
        AddBevelBox(st, -0.30f, 0.30f, -0.27f, -0.15f, -0.30f, 0.30f, 0.02f, new Color(1.0f, 0.78f, 1.0f, 1.0f));
        AddBevelBox(st, -0.22f, 0.22f, -0.15f, 0.15f, -0.22f, 0.22f, 0.02f, new Color(1.0f, 0.9f, 1.0f, 1.0f));
        AddBevelBox(st, -0.29f, 0.29f, 0.15f, 0.27f, -0.29f, 0.29f, 0.022f, new Color(1.0f, 1.0f, 1.0f, 1.0f));
        return st.Commit();
    }

    public static ArrayMesh feature() => Feature();

    private static void AddFlagstone(SurfaceTool st, float x0, float x1, float z0, float z1,
        float baseY, float mortar, float bevel, float minH, float maxH, int seed)
    {
        float h0 = Hash3(seed, 17, 3);
        float h1 = Hash3(seed, 43, 19);
        float h2 = Hash3(seed, 79, 29);
        float hChip = Hash3(seed, 113, 59);

        float bx0 = x0 + mortar;
        float bx1 = x1 - mortar;
        float bz0 = z0 + mortar;
        float bz1 = z1 - mortar;
        if (bx1 - bx0 < 0.08f || bz1 - bz0 < 0.08f)
            return;

        float bv = Mathf.Min(bevel, Mathf.Min(bx1 - bx0, bz1 - bz0) * 0.28f);
        float fx0 = bx0 + bv;
        float fx1 = bx1 - bv;
        float fz0 = bz0 + bv;
        float fz1 = bz1 - bv;

        float lift = Mathf.Lerp(minH, maxH, h0);
        float tx = Mathf.Lerp(-0.005f, 0.005f, h1);
        float tz = Mathf.Lerp(-0.005f, 0.005f, h2);

        var b00 = new Vector3(bx0, baseY, bz0);
        var b10 = new Vector3(bx1, baseY, bz0);
        var b11 = new Vector3(bx1, baseY, bz1);
        var b01 = new Vector3(bx0, baseY, bz1);

        float cx00 = fx0, cz00 = fz0, y00 = baseY + lift - tx - tz;
        float cx10 = fx1, cz10 = fz0, y10 = baseY + lift + tx - tz;
        float cx11 = fx1, cz11 = fz1, y11 = baseY + lift + tx + tz;
        float cx01 = fx0, cz01 = fz1, y01 = baseY + lift - tx + tz;

        int chip = -1;
        if (hChip < 0.35f)
        {
            chip = (int)(hChip * 100.0f) % 4;
            float dx = (fx1 - fx0) * 0.22f;
            float dz = (fz1 - fz0) * 0.22f;
            switch (chip)
            {
                case 0: cx00 += dx; cz00 += dz; y00 = baseY + lift * 0.45f; break;
                case 1: cx10 -= dx; cz10 += dz; y10 = baseY + lift * 0.45f; break;
                case 2: cx11 -= dx; cz11 -= dz; y11 = baseY + lift * 0.45f; break;
                case 3: cx01 += dx; cz01 -= dz; y01 = baseY + lift * 0.45f; break;
            }
        }

        var f00 = new Vector3(cx00, y00, cz00);
        var f10 = new Vector3(cx10, y10, cz10);
        var f11 = new Vector3(cx11, y11, cz11);
        var f01 = new Vector3(cx01, y01, cz01);

        float ax = Mathf.Lerp(fx0, fx1, Mathf.Lerp(0.35f, 0.65f, h1));
        float az = Mathf.Lerp(fz0, fz1, Mathf.Lerp(0.35f, 0.65f, h2));
        float ay = baseY + lift + Mathf.Lerp(0.003f, 0.009f, h0);
        var apex = new Vector3(ax, ay, az);

        float shade = 0.82f + 0.36f * h0;
        float id = Hash3(seed, 151, 71);
        var cBase = new Color(1.0f, 0.55f, shade, id);
        var cFace = new Color(1.0f, 1.0f, shade, id);
        var cChip = new Color(1.0f, 0.72f, shade * 0.9f, id);
        var cf00 = chip == 0 ? cChip : cFace;
        var cf10 = chip == 1 ? cChip : cFace;
        var cf11 = chip == 2 ? cChip : cFace;
        var cf01 = chip == 3 ? cChip : cFace;

        AddBevelCols(st, b00, b10, f10, f00, new Vector3(0, 1, -1), cBase, cBase, cf10, cf00);
        AddBevelCols(st, b10, b11, f11, f10, new Vector3(1, 1, 0), cBase, cBase, cf11, cf10);
        AddBevelCols(st, b11, b01, f01, f11, new Vector3(0, 1, 1), cBase, cBase, cf01, cf11);
        AddBevelCols(st, b01, b00, f00, f01, new Vector3(-1, 1, 0), cBase, cBase, cf00, cf01);

        AddTriCols(st, f00, f10, apex, Vector3.Up, cf00, cf10, cFace);
        AddTriCols(st, f10, f11, apex, Vector3.Up, cf10, cf11, cFace);
        AddTriCols(st, f11, f01, apex, Vector3.Up, cf11, cf01, cFace);
        AddTriCols(st, f01, f00, apex, Vector3.Up, cf01, cf00, cFace);
    }

    private static void AddBevelBox(SurfaceTool st, float x0, float x1, float y0, float y1,
        float z0, float z1, float bv, Color col)
    {
        var cSide = new Color(col.R, col.G * 0.85f, col.B, 1.0f);
        float yt = y1 - bv;
        AddQuad(st, new Vector3(x0, y0, z1), new Vector3(x1, y0, z1), new Vector3(x1, yt, z1), new Vector3(x0, yt, z1), new Vector3(0, 0, 1), cSide);
        AddQuad(st, new Vector3(x1, y0, z0), new Vector3(x0, y0, z0), new Vector3(x0, yt, z0), new Vector3(x1, yt, z0), new Vector3(0, 0, -1), cSide);
        AddQuad(st, new Vector3(x1, y0, z1), new Vector3(x1, y0, z0), new Vector3(x1, yt, z0), new Vector3(x1, yt, z1), new Vector3(1, 0, 0), cSide);
        AddQuad(st, new Vector3(x0, y0, z0), new Vector3(x0, y0, z1), new Vector3(x0, yt, z1), new Vector3(x0, yt, z0), new Vector3(-1, 0, 0), cSide);

        float fx0 = x0 + bv, fx1 = x1 - bv;
        float fz0 = z0 + bv, fz1 = z1 - bv;
        var b00 = new Vector3(x0, yt, z0); var b10 = new Vector3(x1, yt, z0);
        var b11 = new Vector3(x1, yt, z1); var b01 = new Vector3(x0, yt, z1);
        var f00 = new Vector3(fx0, y1, fz0); var f10 = new Vector3(fx1, y1, fz0);
        var f11 = new Vector3(fx1, y1, fz1); var f01 = new Vector3(fx0, y1, fz1);
        AddBevel(st, b00, b10, f10, f00, new Vector3(0, 1, -1), cSide, col);
        AddBevel(st, b10, b11, f11, f10, new Vector3(1, 1, 0), cSide, col);
        AddBevel(st, b11, b01, f01, f11, new Vector3(0, 1, 1), cSide, col);
        AddBevel(st, b01, b00, f00, f01, new Vector3(-1, 1, 0), cSide, col);
        AddQuad(st, f00, f10, f11, f01, Vector3.Up, col);
    }

    private static void AddBox(SurfaceTool st, float x0, float x1, float y0, float y1,
        float z0, float z1, Color col, bool includeBottom)
    {
        AddQuad(st, new Vector3(x0, y0, z1), new Vector3(x1, y0, z1), new Vector3(x1, y1, z1), new Vector3(x0, y1, z1), new Vector3(0, 0, 1), col);
        AddQuad(st, new Vector3(x1, y0, z0), new Vector3(x0, y0, z0), new Vector3(x0, y1, z0), new Vector3(x1, y1, z0), new Vector3(0, 0, -1), col);
        AddQuad(st, new Vector3(x1, y0, z1), new Vector3(x1, y0, z0), new Vector3(x1, y1, z0), new Vector3(x1, y1, z1), new Vector3(1, 0, 0), col);
        AddQuad(st, new Vector3(x0, y0, z0), new Vector3(x0, y0, z1), new Vector3(x0, y1, z1), new Vector3(x0, y1, z0), new Vector3(-1, 0, 0), col);
        AddQuad(st, new Vector3(x0, y1, z1), new Vector3(x1, y1, z1), new Vector3(x1, y1, z0), new Vector3(x0, y1, z0), new Vector3(0, 1, 0), col);
        if (includeBottom)
            AddQuad(st, new Vector3(x0, y0, z0), new Vector3(x1, y0, z0), new Vector3(x1, y0, z1), new Vector3(x0, y0, z1), new Vector3(0, -1, 0), col);
    }

    private static void AddPyramid(SurfaceTool st, Vector3 baseCenter, Vector3 n,
        float halfW, float height, Color cBase, Color cTip)
    {
        var u = Vector3.Right;
        var v = Vector3.Up;
        var p0 = baseCenter + (-u - v) * halfW;
        var p1 = baseCenter + (u - v) * halfW;
        var p2 = baseCenter + (u + v) * halfW;
        var p3 = baseCenter + (-u + v) * halfW;
        var tip = baseCenter + n * height;
        AddTriCols(st, p0, p1, tip, n - v, cBase, cBase, cTip);
        AddTriCols(st, p1, p2, tip, n + u, cBase, cBase, cTip);
        AddTriCols(st, p2, p3, tip, n + v, cBase, cBase, cTip);
        AddTriCols(st, p3, p0, tip, n - u, cBase, cBase, cTip);
    }

    private static void AddBevel(SurfaceTool st, Vector3 b0, Vector3 b1, Vector3 f1, Vector3 f0,
        Vector3 outHint, Color cBase, Color cFace) =>
        AddBevelCols(st, b0, b1, f1, f0, outHint, cBase, cBase, cFace, cFace);

    private static void AddBevelCols(SurfaceTool st, Vector3 b0, Vector3 b1, Vector3 f1, Vector3 f0,
        Vector3 outHint, Color cb0, Color cb1, Color cf1, Color cf0)
    {
        AddTriCols(st, b0, b1, f1, outHint, cb0, cb1, cf1);
        AddTriCols(st, b0, f1, f0, outHint, cb0, cf1, cf0);
    }

    private static void AddQuad(SurfaceTool st, Vector3 a, Vector3 b, Vector3 c, Vector3 d,
        Vector3 outHint, Color col)
    {
        AddTriCols(st, a, b, c, outHint, col, col, col);
        AddTriCols(st, a, c, d, outHint, col, col, col);
    }

    private static void AddTriCols(SurfaceTool st, Vector3 a, Vector3 b, Vector3 c,
        Vector3 outHint, Color ca, Color cb, Color cc)
    {
        var n = (c - a).Cross(b - a);
        if (n.LengthSquared() < 1e-10f)
            return;
        if (n.Dot(outHint) < 0.0f)
        {
            (b, c) = (c, b);
            (cb, cc) = (cc, cb);
            n = -n;
        }
        n = n.Normalized();
        st.SetNormal(n);
        st.SetColor(ca);
        st.AddVertex(a);
        st.SetNormal(n);
        st.SetColor(cb);
        st.AddVertex(b);
        st.SetNormal(n);
        st.SetColor(cc);
        st.AddVertex(c);
    }

    private static float Hash3(int a, int b, int c)
    {
        long raw = ((long)a * 73856093L) ^ ((long)b * 19349663L) ^ ((long)c * 83492791L);
        long h = ((raw % 10000L) + 10000L) % 10000L;
        return h / 10000.0f;
    }
}
