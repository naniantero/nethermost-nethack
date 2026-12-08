using Godot;

namespace NetHack3D;

/// <summary>
/// Procedural 3D masonry mesh for wall tiles: a solid mortar core wrapped in
/// bevelled, chiseled stone blocks on all four sides and coping stones on top.
/// Vertex COLOR encodes (stone_mask, cavity_ao, shade, stone_id) for the block shader.
/// </summary>
[GlobalClass]
public partial class WallMesh : RefCounted
{
    public const float CoreHalf = 0.5f;
    public const float MortarHalf = 0.018f;
    public const float Bevel = 0.042f;
    public const float SeamDepth = 0.048f;
    public const float CapRecess = 0.025f;

    private static readonly (Vector3 Normal, Vector3 Tangent)[] Sides =
    {
        (new Vector3(0, 0, 1), new Vector3(1, 0, 0)),   // +Z (south)
        (new Vector3(0, 0, -1), new Vector3(-1, 0, 0)), // -Z (north)
        (new Vector3(1, 0, 0), new Vector3(0, 0, -1)),  // +X (east)
        (new Vector3(-1, 0, 0), new Vector3(0, 0, 1)),  // -X (west)
    };

    /// <summary>
    /// Builds a 1xheightx1 wall mesh centred at the origin, with `courses` rows of
    /// running-bond stones on each side and 2x2 coping stones on top.
    /// </summary>
    public static ArrayMesh Build(float height, int courses)
    {
        var st = new SurfaceTool();
        st.Begin(Mesh.PrimitiveType.Triangles);

        float halfH = height * 0.5f;
        float coreTop = halfH - CapRecess;
        AddCore(st, -halfH, coreTop);

        float rowH = (coreTop - (-halfH)) / courses;
        for (int sideIdx = 0; sideIdx < Sides.Length; sideIdx++)
        {
            var (n, t) = Sides[sideIdx];
            for (int row = 0; row < courses; row++)
            {
                float y0 = -halfH + row * rowH;
                float y1 = y0 + rowH;
                if (row % 2 == 0)
                {
                    float split = Mathf.Lerp(-0.08f, 0.08f, Hash3(sideIdx + 3, row, 91));
                    AddSideStone(st, n, t, -0.5f, split, y0, y1, false, false, sideIdx, row, 0);
                    AddSideStone(st, n, t, split, 0.5f, y0, y1, false, false, sideIdx, row, 1);
                }
                else
                {
                    float sL = -0.25f + Mathf.Lerp(-0.05f, 0.05f, Hash3(sideIdx + 7, row, 61));
                    float sR = 0.25f + Mathf.Lerp(-0.05f, 0.05f, Hash3(sideIdx + 11, row, 67));
                    AddSideStone(st, n, t, -0.5f, sL, y0, y1, true, false, sideIdx, row, 0);
                    AddSideStone(st, n, t, sL, sR, y0, y1, false, false, sideIdx, row, 1);
                    AddSideStone(st, n, t, sR, 0.5f, y0, y1, false, true, sideIdx, row, 2);
                }
            }
        }

        // Top cap: 2x2 irregular coping stones with varied heights, bevels, and chips.
        float capSx = Mathf.Lerp(-0.06f, 0.06f, Hash3(211, courses, 1));
        float capSz = Mathf.Lerp(-0.06f, 0.06f, Hash3(223, courses, 2));
        float[] xs = { -0.5f, capSx, 0.5f };
        float[] zs = { -0.5f, capSz, 0.5f };
        for (int iz = 0; iz < 2; iz++)
        {
            for (int ix = 0; ix < 2; ix++)
                AddCapStone(st, xs[ix], xs[ix + 1], zs[iz], zs[iz + 1], coreTop, ix, iz);
        }

        return st.Commit();
    }

    public static ArrayMesh build(float height, int courses) => Build(height, courses);

    private static void AddCore(SurfaceTool st, float y0, float y1)
    {
        float h = CoreHalf;
        var col = new Color(0.0f, 0.35f, 0.5f, 1.0f);
        AddQuad(st, new Vector3(-h, y0, h), new Vector3(h, y0, h), new Vector3(h, y1, h), new Vector3(-h, y1, h), new Vector3(0, 0, 1), col);
        AddQuad(st, new Vector3(h, y0, -h), new Vector3(-h, y0, -h), new Vector3(-h, y1, -h), new Vector3(h, y1, -h), new Vector3(0, 0, -1), col);
        AddQuad(st, new Vector3(h, y0, h), new Vector3(h, y0, -h), new Vector3(h, y1, -h), new Vector3(h, y1, h), new Vector3(1, 0, 0), col);
        AddQuad(st, new Vector3(-h, y0, -h), new Vector3(-h, y0, h), new Vector3(-h, y1, h), new Vector3(-h, y1, -h), new Vector3(-1, 0, 0), col);
        AddQuad(st, new Vector3(-h, y1, h), new Vector3(h, y1, h), new Vector3(h, y1, -h), new Vector3(-h, y1, -h), new Vector3(0, 1, 0), col);
    }

    private static void AddSideStone(SurfaceTool st, Vector3 n, Vector3 t, float u0, float u1,
        float y0, float y1, bool flushLeft, bool flushRight, int sideIdx, int row, int colIdx)
    {
        float h0 = Hash3(sideIdx, row, colIdx);
        float h1 = Hash3(sideIdx + 17, row + 31, colIdx + 7);
        float h2 = Hash3(sideIdx + 53, row + 11, colIdx + 29);
        float h3 = Hash3(sideIdx + 89, row + 43, colIdx + 13);
        float hChip = Hash3(sideIdx + 101, row + 71, colIdx + 37);

        float bu0 = flushLeft ? u0 : u0 + MortarHalf;
        float bu1 = flushRight ? u1 : u1 - MortarHalf;
        float jitterY = (flushLeft || flushRight) ? 0.0f : Mathf.Lerp(-0.005f, 0.005f, h3);
        float by0 = y0 + MortarHalf + jitterY;
        float by1 = y1 - MortarHalf + jitterY;

        float bvL = flushLeft ? 0.0f : Mathf.Min(Bevel, (bu1 - bu0) * 0.28f);
        float bvR = flushRight ? 0.0f : Mathf.Min(Bevel, (bu1 - bu0) * 0.28f);
        float bvY = Mathf.Min(Bevel * 0.85f, (by1 - by0) * 0.28f);

        float fu0 = bu0 + bvL;
        float fu1 = bu1 - bvR;
        float fy0 = by0 + bvY;
        float fy1 = by1 - bvY;

        float baseD = (flushLeft || flushRight) ? SeamDepth : Mathf.Lerp(0.03f, 0.072f, h0);
        float tiltU = (flushLeft || flushRight) ? 0.0f : Mathf.Lerp(-0.014f, 0.014f, h1);
        float tiltY = Mathf.Lerp(-0.012f, 0.012f, h2);

        float dBl = flushLeft ? SeamDepth : Mathf.Max(0.02f, baseD - tiltU - tiltY);
        float dBr = flushRight ? SeamDepth : Mathf.Max(0.02f, baseD + tiltU - tiltY);
        float dTr = flushRight ? SeamDepth : Mathf.Max(0.02f, baseD + tiltU + tiltY);
        float dTl = flushLeft ? SeamDepth : Mathf.Max(0.02f, baseD - tiltU + tiltY);

        var bBl = SidePt(n, t, bu0, by0, 0.0f);
        var bBr = SidePt(n, t, bu1, by0, 0.0f);
        var bTr = SidePt(n, t, bu1, by1, 0.0f);
        var bTl = SidePt(n, t, bu0, by1, 0.0f);

        float cuBl = fu0, cyBl = fy0;
        float cuBr = fu1, cyBr = fy0;
        float cuTr = fu1, cyTr = fy1;
        float cuTl = fu0, cyTl = fy1;
        int chipCorner = -1;
        if (hChip < 0.36f && !flushLeft && !flushRight)
        {
            chipCorner = (int)(hChip * 100.0f) % 4;
            float du = (fu1 - fu0) * 0.22f;
            float dy = (fy1 - fy0) * 0.26f;
            switch (chipCorner)
            {
                case 0: cuBl += du; cyBl += dy; dBl *= 0.45f; break;
                case 1: cuBr -= du; cyBr += dy; dBr *= 0.45f; break;
                case 2: cuTr -= du; cyTr -= dy; dTr *= 0.45f; break;
                case 3: cuTl += du; cyTl -= dy; dTl *= 0.45f; break;
            }
        }

        var fBl = SidePt(n, t, cuBl, cyBl, dBl);
        var fBr = SidePt(n, t, cuBr, cyBr, dBr);
        var fTr = SidePt(n, t, cuTr, cyTr, dTr);
        var fTl = SidePt(n, t, cuTl, cyTl, dTl);

        float au = Mathf.Lerp(fu0, fu1, Mathf.Lerp(0.32f, 0.68f, h1));
        float ay = Mathf.Lerp(fy0, fy1, Mathf.Lerp(0.32f, 0.68f, h2));
        float ad = (dBl + dBr + dTr + dTl) * 0.25f + Mathf.Lerp(0.008f, 0.022f, h3);
        var apex = SidePt(n, t, au, ay, ad);

        float shade = 0.82f + 0.36f * h0;
        float id = Hash3(sideIdx + 149, row + 7, colIdx + 83);
        var cBase = new Color(1.0f, 0.55f, shade, id);
        var cFace = new Color(1.0f, 1.0f, shade, id);
        var cChip = new Color(1.0f, 0.72f, shade * 0.9f, id);
        var cfBl = chipCorner == 0 ? cChip : cFace;
        var cfBr = chipCorner == 1 ? cChip : cFace;
        var cfTr = chipCorner == 2 ? cChip : cFace;
        var cfTl = chipCorner == 3 ? cChip : cFace;

        AddBevelCols(st, bBl, bBr, fBr, fBl, n - Vector3.Up, cBase, cBase, cfBr, cfBl);
        AddBevelCols(st, bTr, bTl, fTl, fTr, n + Vector3.Up, cBase, cBase, cfTl, cfTr);
        AddBevelCols(st, bTl, bBl, fBl, fTl, n - t, cBase, cBase, cfBl, cfTl);
        AddBevelCols(st, bBr, bTr, fTr, fBr, n + t, cBase, cBase, cfTr, cfBr);

        AddTriCols(st, fBl, fBr, apex, n, cfBl, cfBr, cFace);
        AddTriCols(st, fBr, fTr, apex, n, cfBr, cfTr, cFace);
        AddTriCols(st, fTr, fTl, apex, n, cfTr, cfTl, cFace);
        AddTriCols(st, fTl, fBl, apex, n, cfTl, cfBl, cFace);
    }

    private static void AddCapStone(SurfaceTool st, float x0, float x1, float z0, float z1,
        float baseY, int ix, int iz)
    {
        float h0 = Hash3(99, ix, iz);
        float h1 = Hash3(131, ix + 5, iz + 19);
        float h2 = Hash3(173, ix + 13, iz + 3);

        float bx0 = x0 + MortarHalf;
        float bx1 = x1 - MortarHalf;
        float bz0 = z0 + MortarHalf;
        float bz1 = z1 - MortarHalf;

        float bv = Bevel;
        float fx0 = bx0 + bv;
        float fx1 = bx1 - bv;
        float fz0 = bz0 + bv;
        float fz1 = bz1 - bv;

        float lift = Mathf.Lerp(0.03f, 0.055f, h0);
        float tx = Mathf.Lerp(-0.01f, 0.01f, h1);
        float tz = Mathf.Lerp(-0.01f, 0.01f, h2);

        var b00 = new Vector3(bx0, baseY, bz0);
        var b10 = new Vector3(bx1, baseY, bz0);
        var b11 = new Vector3(bx1, baseY, bz1);
        var b01 = new Vector3(bx0, baseY, bz1);

        var f00 = new Vector3(fx0, baseY + lift - tx - tz, fz0);
        var f10 = new Vector3(fx1, baseY + lift + tx - tz, fz0);
        var f11 = new Vector3(fx1, baseY + lift + tx + tz, fz1);
        var f01 = new Vector3(fx0, baseY + lift - tx + tz, fz1);

        float ax = Mathf.Lerp(fx0, fx1, Mathf.Lerp(0.35f, 0.65f, h1));
        float az = Mathf.Lerp(fz0, fz1, Mathf.Lerp(0.35f, 0.65f, h2));
        float ay = baseY + lift + Mathf.Lerp(0.008f, 0.018f, h0);
        var apex = new Vector3(ax, ay, az);

        float shade = 0.85f + 0.3f * h0;
        float id = Hash3(239, ix + 3, iz + 11);
        var cBase = new Color(1.0f, 0.6f, shade, id);
        var cFace = new Color(1.0f, 1.0f, shade, id);

        AddBevel(st, b00, b10, f10, f00, new Vector3(0, 1, -1), cBase, cFace);
        AddBevel(st, b10, b11, f11, f10, new Vector3(1, 1, 0), cBase, cFace);
        AddBevel(st, b11, b01, f01, f11, new Vector3(0, 1, 1), cBase, cFace);
        AddBevel(st, b01, b00, f00, f01, new Vector3(-1, 1, 0), cBase, cFace);

        AddTri(st, f00, f10, apex, Vector3.Up, cFace);
        AddTri(st, f10, f11, apex, Vector3.Up, cFace);
        AddTri(st, f11, f01, apex, Vector3.Up, cFace);
        AddTri(st, f01, f00, apex, Vector3.Up, cFace);
    }

    private static Vector3 SidePt(Vector3 n, Vector3 t, float u, float y, float depth) =>
        n * (CoreHalf + depth) + t * u + new Vector3(0.0f, y, 0.0f);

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
        AddTri(st, a, b, c, outHint, col);
        AddTri(st, a, c, d, outHint, col);
    }

    private static void AddTri(SurfaceTool st, Vector3 a, Vector3 b, Vector3 c,
        Vector3 outHint, Color col) =>
        AddTriCols(st, a, b, c, outHint, col, col, col);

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
