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
    /// Ascending 5-step stone staircase rising toward -z, built of jointed, bevelled blocks
    /// between stepped side walls (0.94x0.69x0.86; base at y = -0.21, where LevelView places it).
    /// </summary>
    public static ArrayMesh StairsUp()
    {
        var st = new SurfaceTool();
        st.Begin(Mesh.PrimitiveType.Triangles);
        const int steps = 5;
        const float y0 = -0.21f;
        const float h = 0.62f;
        const float hw = 0.36f;    // half width of the treads
        const float wall = 0.09f;  // side wall thickness
        const float zf = 0.43f;
        const float zb = -0.43f;
        const float stepH = h / steps;
        const float stepD = (zf - zb) / steps;
        const float joint = 0.006f;
        for (int i = 0; i < steps; i++)
        {
            float top = y0 + (i + 1) * stepH;
            float z1 = zf - i * stepD;
            float z0 = zb;
            float ao = Mathf.Lerp(0.62f, 1.0f, (float)i / (steps - 1));
            // riser block, then a tread slab whose nosing overhangs the riser below
            float shade = ao * Mathf.Lerp(0.88f, 1.04f, Hash3(i, 1, 13));
            const float slab = 0.035f;
            const float nose = 0.025f;
            AddBox(st, -hw + joint, hw - joint, y0, top - slab, z0, z1 - nose, new Color(1.0f, shade * 0.38f, 1.0f, 1.0f), false);
            AddBevelBox(st, -hw + joint, hw - joint, top - slab, top + Mathf.Lerp(-0.004f, 0.004f, Hash3(i, 2, 11)),
                z0, z1, 0.014f, new Color(1.0f, shade, 1.0f, 1.0f));
        }
        // sloped parapets either side, following the step nosings a hand higher, capped with a coping
        float yFront = y0 + stepH + 0.07f;
        float yBack = y0 + h + 0.07f;
        float zSlope0 = zf - stepD * 0.5f, zSlope1 = zb + stepD * 0.5f;
        foreach (float side in new[] { -1.0f, 1.0f })
        {
            float xa = side * (hw + joint), xb = side * (hw + wall);
            float xo = Mathf.Max(xa, xb), xi = Mathf.Min(xa, xb);
            var cWall = new Color(1.0f, 0.50f, 1.0f, 1.0f);
            var cCap = new Color(1.0f, 0.78f, 1.0f, 1.0f);
            // outline in (z, y): front foot, front top, slope start, slope end, back top, back foot
            Vector2[] o =
            {
                new(zf, y0), new(zf, yFront), new(zSlope0, yFront), new(zSlope1, yBack), new(zb, yBack), new(zb, y0),
            };
            Vector3 P(float x, Vector2 q) => new(x, q.Y, q.X);
            // two side faces as a fan from the foot centre
            var footMid = new Vector2((zf + zb) * 0.5f, y0);
            for (int k = 0; k < o.Length - 1; k++)
            {
                AddTriCols(st, P(xo, footMid), P(xo, o[k]), P(xo, o[k + 1]), Vector3.Right, cWall, cWall, cWall);
                AddTriCols(st, P(xi, footMid), P(xi, o[k]), P(xi, o[k + 1]), Vector3.Left, cWall, cWall, cWall);
            }
            // top edge strips (front face, coping along the top, back face)
            for (int k = 0; k < o.Length - 1; k++)
            {
                var a = o[k];
                var b = o[k + 1];
                var d = b - a;
                var outN = new Vector3(0, -d.X, d.Y); // (z,y) edge normal, pointing out of the outline
                if (outN.Dot(new Vector3(0, a.Y + b.Y - 2 * y0, a.X + b.X)) < 0) outN = -outN;
                var col = k >= 1 && k <= 3 ? cCap : cWall;
                AddQuad(st, P(xi, a), P(xo, a), P(xo, b), P(xi, b), outN, col);
            }
            // coping: a thin raised strip along the slope
            var c0 = o[2] + new Vector2(0, 0.022f);
            var c1 = o[3] + new Vector2(0, 0.022f);
            float m = 0.012f;
            AddQuad(st, P(xi - m, c0), P(xo + m, c0), P(xo + m, c1), P(xi - m, c1), Vector3.Up + Vector3.Back, cCap);
            AddQuad(st, P(xo + m, o[2]), P(xo + m, c0), P(xo + m, c1), P(xo + m, o[3]), Vector3.Right, cWall);
            AddQuad(st, P(xi - m, o[2]), P(xi - m, c0), P(xi - m, c1), P(xi - m, o[3]), Vector3.Left, cWall);
        }
        return st.Commit();
    }

    public static ArrayMesh stairs_up() => StairsUp();

    /// <summary>
    /// Stairwell sunk into the floor: a curb of jointed stones round a 0.6x0.6 opening, and steps
    /// descending toward -z into the dark (1x1 Tile; LevelView draws no floor under it).
    /// </summary>
    public static ArrayMesh StairsDown()
    {
        var st = new SurfaceTool();
        st.Begin(Mesh.PrimitiveType.Triangles);
        const float outer = 0.5f;
        const float inner = 0.30f;
        const float curbTop = 0.03f;
        const float curbBot = -0.07f;
        const float pitBot = -0.85f;
        const float joint = 0.006f;
        // curb: front/back runs span the full width, side runs fill between; two stones each
        void Curb(float x0, float x1, float z0, float z1, int seed)
        {
            bool alongX = x1 - x0 > z1 - z0;
            float lo = alongX ? x0 : z0, hi = alongX ? x1 : z1;
            float cut = Mathf.Lerp(lo, hi, Mathf.Lerp(0.38f, 0.62f, Hash3(seed, 5, 3)));
            for (int k = 0; k < 2; k++)
            {
                float a = k == 0 ? lo : cut + joint, b = k == 0 ? cut - joint : hi;
                float shade = Mathf.Lerp(0.82f, 1.0f, Hash3(seed, k, 19));
                float top = curbTop + Mathf.Lerp(-0.006f, 0.004f, Hash3(seed, k, 23));
                var c = new Color(1.0f, shade, 1.0f, 1.0f);
                if (alongX) AddBevelBox(st, a, b, curbBot, top, z0, z1, 0.02f, c);
                else AddBevelBox(st, x0, x1, curbBot, top, a, b, 0.02f, c);
            }
        }
        Curb(-outer, outer, -outer, -inner - joint, 1);
        Curb(-outer, outer, inner + joint, outer, 2);
        Curb(-outer, -inner - joint, -inner, inner, 3);
        Curb(inner + joint, outer, -inner, inner, 4);

        // pit walls facing inward, darkening with depth
        var lit = new Color(1.0f, 0.42f, 1.0f, 1.0f);
        var dark = new Color(1.0f, 0.03f, 1.0f, 1.0f);
        void Wall(Vector3 a, Vector3 b, Vector3 inward)
        {
            var a1 = new Vector3(a.X, pitBot, a.Z);
            var b1 = new Vector3(b.X, pitBot, b.Z);
            AddTriCols(st, a, b, b1, inward, lit, lit, dark);
            AddTriCols(st, a, b1, a1, inward, lit, dark, dark);
        }
        Wall(new Vector3(-inner, curbBot, -inner), new Vector3(inner, curbBot, -inner), Vector3.Back);
        Wall(new Vector3(-inner, curbBot, inner), new Vector3(inner, curbBot, inner), Vector3.Forward);
        Wall(new Vector3(-inner, curbBot, -inner), new Vector3(-inner, curbBot, inner), Vector3.Right);
        Wall(new Vector3(inner, curbBot, -inner), new Vector3(inner, curbBot, inner), Vector3.Left);

        // steps going down from the front edge toward the back wall
        const int steps = 5;
        const float stepD = inner * 2.0f / steps;
        const float stepH = 0.11f;
        for (int k = 0; k < steps; k++)
        {
            float z1 = inner - k * stepD;
            float z0 = z1 - stepD;
            float top = curbBot - (k + 1) * stepH + 0.04f;
            float shade = Mathf.Lerp(0.78f, 0.08f, (float)k / (steps - 1)) * Mathf.Lerp(0.9f, 1.05f, Hash3(k, 2, 29));
            AddBevelBox(st, -inner + joint, inner - joint, pitBot, top, z0 + joint, z1, 0.018f,
                new Color(1.0f, shade, 1.0f, 1.0f));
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
