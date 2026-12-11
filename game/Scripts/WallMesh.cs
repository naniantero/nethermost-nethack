using Godot;

namespace NetHack3D;

/// <summary>
/// Procedural 3D masonry mesh for wall tiles: a solid mortar core wrapped in
/// bevelled, chiseled stone blocks on all four sides and coping stones on top.
/// Vertex COLOR encodes (stone_mask, cavity_ao, shade, stone_id) for the block shader.
/// </summary>
public static class WallMesh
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

        st.SetUV(Vector2.Zero);
        st.SetUV2(Vector2.Zero);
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
                    float split = Mathf.Lerp(-0.08f, 0.08f, MeshKit.Hash3(sideIdx + 3, row, 91));
                    AddSideStone(st, n, t, -0.5f, split, y0, y1, false, false, sideIdx, row, 0);
                    AddSideStone(st, n, t, split, 0.5f, y0, y1, false, false, sideIdx, row, 1);
                }
                else
                {
                    float sL = -0.25f + Mathf.Lerp(-0.05f, 0.05f, MeshKit.Hash3(sideIdx + 7, row, 61));
                    float sR = 0.25f + Mathf.Lerp(-0.05f, 0.05f, MeshKit.Hash3(sideIdx + 11, row, 67));
                    AddSideStone(st, n, t, -0.5f, sL, y0, y1, true, false, sideIdx, row, 0);
                    AddSideStone(st, n, t, sL, sR, y0, y1, false, false, sideIdx, row, 1);
                    AddSideStone(st, n, t, sR, 0.5f, y0, y1, false, true, sideIdx, row, 2);
                }
            }
        }

        // Top cap: 2x2 irregular coping stones with varied heights, bevels, and chips.
        float capSx = Mathf.Lerp(-0.06f, 0.06f, MeshKit.Hash3(211, courses, 1));
        float capSz = Mathf.Lerp(-0.06f, 0.06f, MeshKit.Hash3(223, courses, 2));
        float[] xs = { -0.5f, capSx, 0.5f };
        float[] zs = { -0.5f, capSz, 0.5f };
        for (int iz = 0; iz < 2; iz++)
        {
            for (int ix = 0; ix < 2; ix++)
                AddCapStone(st, xs[ix], xs[ix + 1], zs[iz], zs[iz + 1], coreTop, ix, iz);
        }

        return st.Commit();
    }

    private static void AddCore(SurfaceTool st, float y0, float y1) =>
        MeshKit.Box(st, -CoreHalf, CoreHalf, y0, y1, -CoreHalf, CoreHalf, new Color(0.0f, 0.35f, 0.5f, 1.0f), false);

    private static void AddSideStone(SurfaceTool st, Vector3 n, Vector3 t, float u0, float u1,
        float y0, float y1, bool flushLeft, bool flushRight, int sideIdx, int row, int colIdx)
    {
        st.SetUV(new Vector2((u0 + u1) * 0.5f, (y0 + y1) * 0.5f));
        st.SetUV2(new Vector2(t.X, t.Z));
        float h0 = MeshKit.Hash3(sideIdx, row, colIdx);
        float h1 = MeshKit.Hash3(sideIdx + 17, row + 31, colIdx + 7);
        float h2 = MeshKit.Hash3(sideIdx + 53, row + 11, colIdx + 29);
        float h3 = MeshKit.Hash3(sideIdx + 89, row + 43, colIdx + 13);
        float hChip = MeshKit.Hash3(sideIdx + 101, row + 71, colIdx + 37);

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
        float id = MeshKit.Hash3(sideIdx + 149, row + 7, colIdx + 83);
        var cBase = new Color(1.0f, 0.55f, shade, id);
        var cFace = new Color(1.0f, 1.0f, shade, id);
        var cChip = new Color(1.0f, 0.72f, shade * 0.9f, id);
        var cfBl = chipCorner == 0 ? cChip : cFace;
        var cfBr = chipCorner == 1 ? cChip : cFace;
        var cfTr = chipCorner == 2 ? cChip : cFace;
        var cfTl = chipCorner == 3 ? cChip : cFace;

        MeshKit.BevelCols(st, bBl, bBr, fBr, fBl, n - Vector3.Up, cBase, cBase, cfBr, cfBl);
        MeshKit.BevelCols(st, bTr, bTl, fTl, fTr, n + Vector3.Up, cBase, cBase, cfTl, cfTr);
        MeshKit.BevelCols(st, bTl, bBl, fBl, fTl, n - t, cBase, cBase, cfBl, cfTl);
        MeshKit.BevelCols(st, bBr, bTr, fTr, fBr, n + t, cBase, cBase, cfTr, cfBr);

        MeshKit.TriCols(st, fBl, fBr, apex, n, cfBl, cfBr, cFace);
        MeshKit.TriCols(st, fBr, fTr, apex, n, cfBr, cfTr, cFace);
        MeshKit.TriCols(st, fTr, fTl, apex, n, cfTr, cfTl, cFace);
        MeshKit.TriCols(st, fTl, fBl, apex, n, cfTl, cfBl, cFace);
    }

    private static void AddCapStone(SurfaceTool st, float x0, float x1, float z0, float z1,
        float baseY, int ix, int iz)
    {
        st.SetUV(new Vector2((x0 + x1) * 0.5f, (z0 + z1) * 0.5f));
        st.SetUV2(Vector2.Zero);
        float h0 = MeshKit.Hash3(99, ix, iz);
        float h1 = MeshKit.Hash3(131, ix + 5, iz + 19);
        float h2 = MeshKit.Hash3(173, ix + 13, iz + 3);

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
        float id = MeshKit.Hash3(239, ix + 3, iz + 11);
        var cBase = new Color(1.0f, 0.6f, shade, id);
        var cFace = new Color(1.0f, 1.0f, shade, id);

        MeshKit.Bevel(st, b00, b10, f10, f00, new Vector3(0, 1, -1), cBase, cFace);
        MeshKit.Bevel(st, b10, b11, f11, f10, new Vector3(1, 1, 0), cBase, cFace);
        MeshKit.Bevel(st, b11, b01, f01, f11, new Vector3(0, 1, 1), cBase, cFace);
        MeshKit.Bevel(st, b01, b00, f00, f01, new Vector3(-1, 1, 0), cBase, cFace);

        MeshKit.Tri(st, f00, f10, apex, Vector3.Up, cFace);
        MeshKit.Tri(st, f10, f11, apex, Vector3.Up, cFace);
        MeshKit.Tri(st, f11, f01, apex, Vector3.Up, cFace);
        MeshKit.Tri(st, f01, f00, apex, Vector3.Up, cFace);
    }

    private static Vector3 SidePt(Vector3 n, Vector3 t, float u, float y, float depth) =>
        n * (CoreHalf + depth) + t * u + new Vector3(0.0f, y, 0.0f);
}
