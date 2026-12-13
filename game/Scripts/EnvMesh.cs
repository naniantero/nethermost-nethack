using Godot;

namespace NetHack3D;

/// <summary>
/// Procedural 3D polygon meshes for dungeon geometry:
/// bevelled flagstones (floor), planked iron-banded doors,
/// stone staircases, iron bars, and carved stone features.
/// Vertex COLOR encodes (surface_mask, cavity_ao, shade_or_iron, 1.0).
/// </summary>
public static class EnvMesh
{
    public static readonly Vector2 FloorSplit = new(
        Mathf.Lerp(-0.06f, 0.06f, MeshKit.Hash3(11, 23, 37)),
        Mathf.Lerp(-0.06f, 0.06f, MeshKit.Hash3(19, 41, 53)));

    /// <summary>
    /// 1x1 dungeon floor tile, y -0.05 to about 0.06: dark mortar bed topped with 2x2 irregular,
    /// bevelled, chiseled flagstones (with occasional chipped corners).
    /// </summary>
    public static ArrayMesh Floor()
    {
        var st = new SurfaceTool();
        st.Begin(Mesh.PrimitiveType.Triangles);

        st.SetUV(Vector2.Zero);
        MeshKit.Box(st, -0.5f, 0.5f, FloorBedY0, FloorBedY1, -0.5f, 0.5f, MortarColor, false);

        float[] xs = { -0.5f, FloorSplit.X, 0.5f };
        float[] zs = { -0.5f, FloorSplit.Y, 0.5f };
        for (int iz = 0; iz < 2; iz++)
        {
            for (int ix = 0; ix < 2; ix++)
                AddFlagstone(st, xs[ix], xs[ix + 1], zs[iz], zs[iz + 1], ix * 2 + iz + 1);
        }

        return st.Commit();
    }

    // The floor's mortar bed and the flagstones on it (Floor, and PitRim round a pit).
    private const float FloorBedY0 = -0.05f;
    private const float FloorBedY1 = 0.032f;
    private static readonly Color MortarColor = new(0.0f, 0.32f, 0.5f, 1.0f); // the floor shader's mortar mask
    private const float FlagstoneGap = 0.02f; // mortar between flagstones
    private const float FlagstoneBevel = 0.032f;
    private const float FlagstoneLiftMin = 0.016f;
    private const float FlagstoneLiftMax = 0.026f;

    /// <summary>A flagstone's height over the bed and its vertex colours (the floor shader's face/side mask, its shade and id), by seed.</summary>
    private readonly record struct Flagstone(float Hash, float Id)
    {
        public static Flagstone Of(int seed) => new(MeshKit.Hash3(seed, 17, 3), MeshKit.Hash3(seed, 151, 71));

        public float Lift => Mathf.Lerp(FlagstoneLiftMin, FlagstoneLiftMax, Hash);
        private float Shade => 0.82f + 0.36f * Hash;
        public Color Face => new(1.0f, 1.0f, Shade, Id);
        public Color Side => new(1.0f, 0.55f, Shade, Id);
        /// <summary>A chipped corner, on the floor's flagstones.</summary>
        public Color Chipped => new(1.0f, 0.72f, Shade * 0.9f, Id);
        /// <summary>The edge broken off round a pit: rougher and darker than a chip.</summary>
        public Color Broken => new(1.0f, 0.62f, Shade * 0.85f, Id);
    }

    public static ArrayMesh FloorFragment(int variant, bool slab)
    {
        var st = new SurfaceTool();
        st.Begin(Mesh.PrimitiveType.Triangles);
        var rng = new System.Random(9701 + variant);
        int sides = slab ? 4 + variant % 2 : 5 + variant % 3;
        var outline = new Vector2[sides];
        for (int i = 0; i < sides; i++)
        {
            float angle = Mathf.Tau * (i + rng.NextSingle() * 0.4f) / sides;
            outline[i] = Vector2.FromAngle(angle) * (0.65f + 0.35f * rng.NextSingle());
        }
        var size = slab ? new Vector3(DebrisSlabReach, 0.043f, 0.13f) : new Vector3(DebrisStoneReach, 0.085f, 0.09f);
        float topWidth = slab ? 0.94f : 0.46f;
        var centre = Vector3.Zero;
        // SurfFlat reads red as the material selector and green as cavity shading.
        var stone = new Color(1, 0.90f, 0, 1);
        var foot = new Color(1, 0.48f, 0, 1);
        for (int i = 0; i < outline.Length; i++)
        {
            Vector3 Rim(Vector2 point) => new(point.X * size.X, 0, point.Y * size.Z);
            var a = Rim(outline[i]);
            var b = Rim(outline[(i + 1) % outline.Length]);
            var crown = Vector3.Up * size.Y;
            var topA = crown + a * topWidth + Vector3.Up * (a.X * 0.08f);
            var topB = crown + b * topWidth + Vector3.Up * (b.X * 0.08f);
            MeshKit.Bevel(st, centre + a, centre + b, topB, topA, a + b, foot, stone);
            MeshKit.Tri(st, topA, topB, crown + Vector3.Up * (slab ? 0.001f : 0.018f), Vector3.Up, stone);
        }
        return st.Commit();
    }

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
        MeshKit.Box(st, -0.5f, 0.5f, -halfH, halfH, -coreD, coreD, cGroove, false);

        float[] signs = { -1.0f, 1.0f };
        for (int i = 0; i < 4; i++)
        {
            float x0 = -0.5f + i * 0.25f + gap;
            float x1 = -0.5f + (i + 1) * 0.25f - gap;
            float h0 = MeshKit.Hash3(71, i, bands);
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
                MeshKit.Bevel(st, bBl, bBr, fBr, fBl, n - Vector3.Up, cBase, cFace);
                MeshKit.Bevel(st, bTr, bTl, fTl, fTr, n + Vector3.Up, cBase, cFace);
                MeshKit.Bevel(st, bTl, bBl, fBl, fTl, n - Vector3.Right, cBase, cFace);
                MeshKit.Bevel(st, bBr, bTr, fTr, fBr, n + Vector3.Right, cBase, cFace);
                MeshKit.Quad(st, fBl, fBr, fTr, fTl, n, cFace);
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
            MeshKit.Box(st, -0.505f, 0.505f, by - bh, by + bh, -bd, bd, cIron, false);
            for (int i = 0; i < 4; i++)
            {
                float rx = -0.375f + i * 0.25f;
                foreach (float s in signs)
                    AddPyramid(st, new Vector3(rx, by, s * bd), new Vector3(0, 0, s), 0.02f, 0.018f, cIronDark, cIron);
            }
        }

        return st.Commit();
    }

    internal const float StairsBase = -0.21f; // the stairs up mesh's floor, below its origin (LevelView lifts the block as much)

    /// <summary>
    /// Ascending 5-step stone staircase rising toward -z, built of jointed, bevelled blocks
    /// between stepped side walls (0.94x0.69x0.86; base at y = StairsBase, where LevelView places it).
    /// </summary>
    public static ArrayMesh StairsUp()
    {
        var st = new SurfaceTool();
        st.Begin(Mesh.PrimitiveType.Triangles);
        const int steps = 5;
        const float y0 = StairsBase;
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
            float shade = ao * Mathf.Lerp(0.88f, 1.04f, MeshKit.Hash3(i, 1, 13));
            const float slab = 0.035f;
            const float nose = 0.025f;
            MeshKit.Box(st, -hw + joint, hw - joint, y0, top - slab, z0, z1 - nose, new Color(1.0f, shade * 0.38f, 1.0f, 1.0f), false);
            AddBevelBox(st, -hw + joint, hw - joint, top - slab, top + Mathf.Lerp(-0.004f, 0.004f, MeshKit.Hash3(i, 2, 11)),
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
                MeshKit.Tri(st, P(xo, footMid), P(xo, o[k]), P(xo, o[k + 1]), Vector3.Right, cWall);
                MeshKit.Tri(st, P(xi, footMid), P(xi, o[k]), P(xi, o[k + 1]), Vector3.Left, cWall);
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
                MeshKit.Quad(st, P(xi, a), P(xo, a), P(xo, b), P(xi, b), outN, col);
            }
            // coping: a thin raised strip along the slope
            var c0 = o[2] + new Vector2(0, 0.022f);
            var c1 = o[3] + new Vector2(0, 0.022f);
            float m = 0.012f;
            MeshKit.Quad(st, P(xi - m, c0), P(xo + m, c0), P(xo + m, c1), P(xi - m, c1), Vector3.Up + Vector3.Back, cCap);
            MeshKit.Quad(st, P(xo + m, o[2]), P(xo + m, c0), P(xo + m, c1), P(xo + m, o[3]), Vector3.Right, cWall);
            MeshKit.Quad(st, P(xi - m, o[2]), P(xi - m, c0), P(xi - m, c1), P(xi - m, o[3]), Vector3.Left, cWall);
        }
        return st.Commit();
    }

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
            float cut = Mathf.Lerp(lo, hi, Mathf.Lerp(0.38f, 0.62f, MeshKit.Hash3(seed, 5, 3)));
            for (int k = 0; k < 2; k++)
            {
                float a = k == 0 ? lo : cut + joint, b = k == 0 ? cut - joint : hi;
                float shade = Mathf.Lerp(0.82f, 1.0f, MeshKit.Hash3(seed, k, 19));
                float top = curbTop + Mathf.Lerp(-0.006f, 0.004f, MeshKit.Hash3(seed, k, 23));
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
            MeshKit.TriCols(st, a, b, b1, inward, lit, lit, dark);
            MeshKit.TriCols(st, a, b1, a1, inward, lit, dark, dark);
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
            float shade = Mathf.Lerp(0.78f, 0.08f, (float)k / (steps - 1)) * Mathf.Lerp(0.9f, 1.05f, MeshKit.Hash3(k, 2, 29));
            AddBevelBox(st, -inner + joint, inner - joint, pitBot, top, z0 + joint, z1, 0.018f,
                new Color(1.0f, shade, 1.0f, 1.0f));
        }
        return st.Commit();
    }

    /// <summary>Depth of <see cref="Pit"/>'s bottom below the floor.</summary>
    private const float PitDepth = 0.75f;

    private const int PitSpokes = 16; // every 22.5 degrees: the quadrants' edges fall on spokes

    /// <summary>The pit's ragged opening: its radius along each of <see cref="PitSpokes"/> spokes.</summary>
    private static float PitRadius(int spoke) => Mathf.Lerp(0.28f, 0.35f, MeshKit.Hash3(spoke % PitSpokes, 7, 61));

    private static Vector2 PitSpoke(int spoke)
    {
        float a = Mathf.Tau * spoke / PitSpokes;
        return new Vector2(Mathf.Cos(a), Mathf.Sin(a));
    }

    /// <summary>
    /// The floor round a pit, in the floor's material and heights (<see cref="Floor"/>): its 2x2 flagstones with the
    /// ragged opening cut out of them, over a mortar bed with the same hole.
    /// </summary>
    public static ArrayMesh PitRim()
    {
        var st = new SurfaceTool();
        st.Begin(Mesh.PrimitiveType.Triangles);
        for (int q = 0; q < 4; q++)
        {
            // the quadrant's outline seen from its outer corner: one axis edge, the arc, the other axis edge
            var sign = new Vector2(q == 0 || q == 3 ? 1 : -1, q < 2 ? 1 : -1);
            var arc = new Vector2[5];
            for (int k = 0; k < 5; k++)
                arc[k] = PitSpoke(q * 4 + k) * PitRadius(q * 4 + k);
            Vector2 Clamp(Vector2 p, float m) =>
                new Vector2(Mathf.Clamp(p.X * sign.X, m, 0.5f - m) * sign.X, Mathf.Clamp(p.Y * sign.Y, m, 0.5f - m) * sign.Y);
            Vector2[] Outline(float m)
            {
                var o = new Vector2[arc.Length + 2];
                o[0] = Clamp(PitSpoke(q * 4) * 0.5f, m); // where the hole's edge meets the axis, out to the Tile's side
                for (int k = 0; k < arc.Length; k++)
                    o[k + 1] = Clamp(arc[k], m);
                o[^1] = Clamp(PitSpoke(q * 4 + 4) * 0.5f, m);
                return o;
            }
            var bed = Outline(0.0f);
            var stone = Outline(FlagstoneGap);
            var corner = new Vector2(0.5f, 0.5f) * sign;
            var stoneCorner = corner - sign * FlagstoneGap;

            st.SetUV(Vector2.Zero);
            for (int k = 0; k + 1 < bed.Length; k++)
                MeshKit.Tri(st, V(corner, FloorBedY1), V(bed[k], FloorBedY1), V(bed[k + 1], FloorBedY1), Vector3.Up, MortarColor);
            for (int k = 1; k + 2 < bed.Length; k++) // the bed's cut face, down into the pit
                MeshKit.Quad(st, V(bed[k], FloorBedY1), V(bed[k + 1], FloorBedY1), V(bed[k + 1], FloorBedY0), V(bed[k], FloorBedY0),
                    -V(bed[k] + bed[k + 1], 0), MortarColor);

            var look = Flagstone.Of(40 + q);
            var cFace = look.Face;
            var cSide = look.Side;
            var cBroken = look.Broken;
            float top = FloorBedY1 + look.Lift;
            st.SetUV(corner * 0.5f);
            for (int k = 0; k + 1 < stone.Length; k++)
                MeshKit.Tri(st, V(stoneCorner, top), V(stone[k], top), V(stone[k + 1], top), Vector3.Up, cFace);
            // sides: the four edges along the Tile's sides and axes stand in the mortar; the broken arc drops into the pit
            var middle = corner * 0.5f;
            void Side(Vector2 a, Vector2 b, float y0, Color c) =>
                MeshKit.Quad(st, V(a, top), V(b, top), V(b, y0), V(a, y0), V((a + b) * 0.5f - middle, 0), c);
            Side(stoneCorner, stone[0], FloorBedY1, cSide);
            Side(stone[0], stone[1], FloorBedY1, cSide);
            Side(stone[^2], stone[^1], FloorBedY1, cSide);
            Side(stone[^1], stoneCorner, FloorBedY1, cSide);
            for (int k = 1; k + 2 < stone.Length; k++)
                Side(stone[k], stone[k + 1], FloorBedY0, cBroken);
        }
        return st.Commit();
    }

    private static Vector3 V(Vector2 p, float y) => new(p.X, y, p.Y);

    /// <summary>
    /// A pit dug through the floor, under <see cref="PitRim"/> (1x1 Tile; LevelView draws no floor under it): earth
    /// walls from the rim's ragged opening, narrowing as they fall into the dark.
    /// </summary>
    public static ArrayMesh Pit()
    {
        var st = new SurfaceTool();
        st.Begin(Mesh.PrimitiveType.Triangles);
        const float lipY = -0.02f;
        const float bottom = -PitDepth;
        const float narrow = 0.62f; // the bottom's width: the walls lean back, so the camera sees them
        var wallTop = new Color(1.0f, 0.9f, 1.0f, 1.0f);
        var wallBottom = new Color(1.0f, 0.08f, 1.0f, 1.0f);
        for (int i = 0; i < PitSpokes; i++)
        {
            var a = PitSpoke(i) * (PitRadius(i) - 0.004f);
            var b = PitSpoke(i + 1) * (PitRadius(i + 1) - 0.004f);
            var inward = -V(a + b, 0);
            MeshKit.TriCols(st, V(a, lipY), V(b, lipY), V(b * narrow, bottom), inward, wallTop, wallTop, wallBottom);
            MeshKit.TriCols(st, V(a, lipY), V(b * narrow, bottom), V(a * narrow, bottom), inward, wallTop, wallBottom, wallBottom);
            MeshKit.Tri(st, Vector3.Up * bottom, V(a * narrow, bottom), V(b * narrow, bottom), Vector3.Up, wallBottom);
        }
        return st.Commit();
    }

    /// <summary>
    /// A rolling boulder trap's pressure plate, sitting on the floor (about 0.6x0.6): a raised stone plate in a dark
    /// groove, iron studs at its corners and a round iron boss in the middle.
    /// </summary>
    public static ArrayMesh PressurePlate()
    {
        var st = new SurfaceTool();
        st.Begin(Mesh.PrimitiveType.Triangles);
        const float half = 0.29f;
        const float gap = 0.025f;
        MeshKit.Box(st, -half - gap, half + gap, 0.0f, 0.014f, -half - gap, half + gap, new Color(1.0f, 0.12f, 1.0f, 1.0f), false);
        AddBevelBox(st, -half, half, 0.0f, 0.032f, -half, half, 0.014f, new Color(1.0f, 0.92f, 1.0f, 1.0f));
        var iron = new Color(0.0f, 0.75f, 1.0f, 1.0f); // accent
        float s = half - 0.05f;
        foreach (var (sx, sz) in new[] { (-1, -1), (1, -1), (1, 1), (-1, 1) })
            AddBevelBox(st, sx * s - 0.018f, sx * s + 0.018f, 0.03f, 0.042f, sz * s - 0.018f, sz * s + 0.018f, 0.006f, iron);
        // the boss: a low octagonal dome
        const int m = 8;
        const float bossR = 0.09f;
        var top = new Vector3(0, 0.05f, 0);
        for (int i = 0; i < m; i++)
        {
            float a0 = Mathf.Tau * i / m, a1 = Mathf.Tau * (i + 1) / m;
            var p0 = new Vector3(Mathf.Cos(a0) * bossR, 0.03f, Mathf.Sin(a0) * bossR);
            var p1 = new Vector3(Mathf.Cos(a1) * bossR, 0.03f, Mathf.Sin(a1) * bossR);
            MeshKit.Tri(st, p0, p1, top, (p0 + p1) with { Y = 0.15f }, iron);
        }
        return st.Commit();
    }

    /// <summary>
    /// A sleeping gas trap's vent, sitting on the floor (about 0.56 across): a round stone collar with four iron bolts
    /// around an iron-rimmed throat going dark at its middle, a grille of slats across it.
    /// </summary>
    public static ArrayMesh GasVent()
    {
        var st = new SurfaceTool();
        st.Begin(Mesh.PrimitiveType.Triangles);
        const int sides = 16;
        const float collarY = 0.03f, rimY = 0.036f, throatY = 0.006f, slatY = 0.026f;
        const float collarR = 0.25f, rimR = 0.205f, throatR = 0.175f;
        AddLatheY(st, Vector3.Zero, new (float, float, float)[]
        {
            (0.0f, 0.28f, 0.72f), (collarY, collarR, 0.9f), (collarY, rimR, 0.9f), (0.0f, rimR, 0.5f),
        }, sides);
        AddLatheY(st, Vector3.Zero, new (float, float, float)[]
        {
            (collarY, rimR, 0.5f), (rimY, rimR - 0.005f, 0.75f), (rimY, throatR, 0.75f), (throatY, throatR, 0.45f),
            (throatY, throatR - 0.005f, 0.08f), (throatY, 0.0f, 0.04f),
        }, sides, baseCol: Accent(1.0f));
        // the grille: slats across the throat, ends tucked under the rim, on a cross brace
        var iron = Accent(0.75f);
        const float slatHalf = 0.012f, slatDepth = 0.014f;
        for (int k = -2; k <= 2; k++)
        {
            float z = k * 0.064f;
            float halfLen = Mathf.Sqrt(rimR * rimR - z * z);
            MeshKit.Box(st, -halfLen, halfLen, slatY - slatDepth, slatY, z - slatHalf, z + slatHalf, iron, false);
        }
        MeshKit.Box(st, -slatHalf, slatHalf, slatY - 0.02f, slatY - 0.006f, -rimR, rimR, Accent(0.5f), false);
        const float boltHalf = 0.014f;
        for (int i = 0; i < 4; i++)
        {
            float a = Mathf.Tau * (i + 0.5f) / 4;
            float r = (collarR + rimR) * 0.5f;
            float x = Mathf.Cos(a) * r, z = Mathf.Sin(a) * r;
            AddBevelBox(st, x - boltHalf, x + boltHalf, collarY, collarY + 0.01f, z - boltHalf, z + boltHalf, 0.004f, iron);
        }
        return st.Commit();
    }

    /// <summary>
    /// Iron portcullis / jail bars (0.12xheightx1.0).
    /// </summary>
    public static ArrayMesh Bars(float height)
    {
        var st = new SurfaceTool();
        st.Begin(Mesh.PrimitiveType.Triangles);
        float halfH = height * 0.5f;
        var col = new Color(1.0f, 0.88f, 1.0f, 1.0f);
        MeshKit.Box(st, -0.045f, 0.045f, halfH - 0.09f, halfH - 0.02f, -0.5f, 0.5f, col, true);
        MeshKit.Box(st, -0.045f, 0.045f, -halfH + 0.02f, -halfH + 0.09f, -0.5f, 0.5f, col, true);
        for (int i = 0; i < 4; i++)
        {
            float z = -0.375f + i * 0.25f;
            MeshKit.Box(st, -0.032f, 0.032f, -halfH, halfH, z - 0.032f, z + 0.032f, col, false);
        }
        return st.Commit();
    }

    /// <summary>The altar under the generic name the mesh tests check (MeshAndFogTests).</summary>
    public static ArrayMesh Feature() => Altar();

    internal const float FeatureBase = -0.27f; // a feature mesh's floor, below its origin (LevelView lifts the block as much)

    // Feature vertex roles in COLOR.r (SurfFlat blocks): 1 the block's base material,
    // 0 its accent, 0.25 its second accent. COLOR.g is the shade, as everywhere.
    private static Color Base(float shade) => new(1.0f, shade, 1.0f, 1.0f);
    private static Color Accent(float shade) => new(0.0f, shade, 1.0f, 1.0f);
    private static Color Accent2(float shade) => new(0.25f, shade, 1.0f, 1.0f);

    /// <summary>Candle tops on the altar (wick tips), shared by the candles and their flames.</summary>
    private static readonly Vector3[] AltarWicks =
    {
        new(-0.23f, FeatureBase + 0.53f + 0.15f, -0.13f),
        new(0.23f, FeatureBase + 0.53f + 0.12f, -0.14f),
        new(-0.15f, FeatureBase + 0.53f + 0.08f, -0.05f),
    };

    /// <summary>
    /// Stone altar: stepped plinth, a carved block with a recessed front panel, an overhanging
    /// top slab under a cloth (accent), and three wax candles (accent2) whose flames are
    /// <see cref="AltarFlames"/> (0.76x0.56x0.6; base at y = -0.27, where LevelView places features).
    /// </summary>
    public static ArrayMesh Altar()
    {
        var st = new SurfaceTool();
        st.Begin(Mesh.PrimitiveType.Triangles);
        float y = FeatureBase;
        AddBevelBox(st, -0.38f, 0.38f, y, y + 0.07f, -0.30f, 0.30f, 0.02f, Base(0.70f));
        AddBevelBox(st, -0.33f, 0.33f, y + 0.07f, y + 0.12f, -0.26f, 0.26f, 0.015f, Base(0.78f));
        AddBevelBox(st, -0.27f, 0.27f, y + 0.12f, y + 0.44f, -0.20f, 0.20f, 0.02f, Base(0.86f));
        // recessed panel on the front, a darker inset with a raised border
        MeshKit.Box(st, -0.20f, 0.20f, y + 0.17f, y + 0.39f, 0.195f, 0.205f, Base(0.55f), false);
        MeshKit.Box(st, -0.07f, 0.07f, y + 0.20f, y + 0.36f, 0.200f, 0.212f, Base(0.80f), false);
        float top = y + 0.53f;
        AddBevelBox(st, -0.34f, 0.34f, y + 0.44f, top, -0.26f, 0.26f, 0.025f, Base(1.0f));
        // altar cloth: over the slab front to back, hanging down in front, a darker hem
        MeshKit.Box(st, -0.13f, 0.13f, top, top + 0.008f, -0.265f, 0.268f, Accent(0.95f), false);
        MeshKit.Box(st, -0.13f, 0.13f, y + 0.31f, top + 0.008f, 0.262f, 0.270f, Accent(0.80f), true);
        MeshKit.Box(st, -0.13f, 0.13f, y + 0.29f, y + 0.315f, 0.258f, 0.274f, Accent(0.55f), true);
        MeshKit.Box(st, -0.13f, 0.13f, y + 0.47f, top, -0.270f, -0.262f, Accent(0.80f), true);
        // candles: wax with drips, a dark wick, each in a little stone dish
        foreach (var w in AltarWicks)
        {
            float h = w.Y - top;
            AddLatheY(st, new Vector3(w.X, top, w.Z), new (float, float, float)[]
            {
                (0.0f, 0.052f, 0.8f), (0.012f, 0.055f, 0.95f), (0.018f, 0.040f, 0.85f),
            }, 20);
            AddLatheY(st, new Vector3(w.X, top + 0.012f, w.Z), new (float, float, float)[]
            {
                (0.0f, 0.034f, 0.85f), (0.02f, 0.037f, 0.95f), (h * 0.45f, 0.031f, 1.0f), (h * 0.55f, 0.034f, 1.0f),
                (h * 0.62f, 0.030f, 1.0f), (h - 0.022f, 0.029f, 1.0f), (h - 0.012f, 0.024f, 1.0f), (h - 0.010f, 0.012f, 0.9f),
            }, 16, baseCol: Accent2(1.0f));
            MeshKit.Box(st, w.X - 0.004f, w.X + 0.004f, w.Y - 0.012f, w.Y + 0.006f, w.Z - 0.004f, w.Z + 0.004f, Base(0.12f), false);
        }
        return st.Commit();
    }

    /// <summary>The altar candles' flames, for the additive flame material; same placement as the altar.</summary>
    public static ArrayMesh AltarFlames()
    {
        var st = new SurfaceTool();
        st.Begin(Mesh.PrimitiveType.Triangles);
        for (int k = 0; k < AltarWicks.Length; k++)
        {
            // teardrop: COLOR.g runs 0 at the base to 1 at the tip, COLOR.r is the flame's phase
            AddSheetLathe(st, Transform3D.Identity.Translated(AltarWicks[k]), new (float, float)[]
            {
                (-0.004f, 0.0f), (0.004f, 0.011f), (0.016f, 0.017f), (0.030f, 0.016f),
                (0.046f, 0.010f), (0.062f, 0.004f), (0.072f, 0.0f),
            }, 12, k / 3.0f);
        }
        return st.Commit();
    }

    // Each face is a row of split glass columns. Shared corners and a closed cap
    // keep the black cutaway continuous even where tall and short walls meet.
    public static ArrayMesh ObsidianWall(float height)
    {
        var st = new SurfaceTool();
        st.Begin(Mesh.PrimitiveType.Triangles);
        float half = height / 2;
        var normals = new[] { Vector3.Back, Vector3.Right, Vector3.Forward, Vector3.Left };
        for (int side = 0; side < normals.Length; side++)
        {
            var normal = normals[side];
            var across = Vector3.Up.Cross(normal);
            Vector3 Point(int i, int row)
            {
                float x = i / 6f - 0.5f;
                float y = row == 1 ? height * (MeshKit.Hash3(i, side, 7) - 0.5f) * 0.65f : (row - 1) * half;
                if (i == 0 || i == 6) return normal * 0.5f + across * x + Vector3.Up * y;
                float split = MeshKit.Hash3(i, side, row + 9);
                float depth = i % 2 == 0 ? 0.49f : 0.54f + split * 0.055f;
                return normal * depth + across * (x + (split - 0.5f) * 0.15f) + Vector3.Up * y;
            }
            for (int i = 0; i < 6; i++)
            {
                for (int row = 0; row < 2; row++)
                    MeshKit.Quad(st, Point(i, row), Point(i + 1, row), Point(i + 1, row + 1),
                        Point(i, row + 1), normal, Colors.White);
                MeshKit.Tri(st, Vector3.Up * half, Point(i, 2), Point(i + 1, 2), Vector3.Up, Colors.White);
            }
        }
        return st.Commit();
    }

    // One raised paving block per Tile. The recessed bed joins neighbouring blocks even
    // where the corners are clipped. Floor layers have their origin 0.05 below ground.
    public static ArrayMesh PlanePaver(float corner, float inset, float depth)
    {
        var st = new SurfaceTool();
        st.Begin(Mesh.PrimitiveType.Triangles);
        float bed = 0.055f - depth;
        MeshKit.Box(st, -0.5f, 0.5f, bed - 0.08f, bed, -0.5f, 0.5f, new Color(1, 0.46f, 1), false);
        float r = 0.5f - inset;
        float a = r - corner;
        Vector2[] rim = { new(-a, -r), new(a, -r), new(r, -a), new(r, a),
            new(a, r), new(-a, r), new(-r, a), new(-r, -a) };
        Vector3 Point(int index, float y, float scale) =>
            new(rim[index].X * scale, y, rim[index].Y * scale);
        for (int i = 0; i < rim.Length; i++)
        {
            int j = (i + 1) % rim.Length;
            var left = Point(i, bed, 1);
            var right = Point(j, bed, 1);
            var l = Point(i, 0.055f, 0.94f);
            var rTop = Point(j, 0.055f, 0.94f);
            MeshKit.Bevel(st, left, right, rTop, l, Vector3.Up, new Color(1, 0.55f, 1), Colors.White);
            MeshKit.Tri(st, l, rTop, Vector3.Up * 0.055f, Vector3.Up, Colors.White);
        }
        return st.Commit();
    }

    // All four sides can face the camera after tile rotation. Green is relief,
    // blue selects the fort's iron (0) and brass (0.5) from the stone (1).
    public static ArrayMesh WorkshopWall(float height)
    {
        var st = new SurfaceTool();
        st.Begin(Mesh.PrimitiveType.Triangles);
        float h = height / 2;
        var rail = new Color(1, 0.36f, 1);
        MeshKit.Box(st, -0.485f, 0.485f, -h, h, -0.485f, 0.485f, Colors.White, false);
        foreach (int sign in new[] { -1, 1 })
        {
            float y = sign * h * 0.5f;
            MeshKit.Box(st, -0.5f, 0.5f, y - h * 0.08f, y + h * 0.08f, -0.5f, 0.5f, rail, true);
            foreach (int other in new[] { -1, 1 })
            {
                float x = sign * 0.44f, z = other * 0.44f;
                MeshKit.Box(st, x - 0.07f, x + 0.07f, -h, h, z - 0.07f, z + 0.07f, rail, false);
            }
        }
        return st.Commit();
    }

    public static ArrayMesh FortWall(float height)
    {
        var st = new SurfaceTool();
        st.Begin(Mesh.PrimitiveType.Triangles);
        float h = height / 2;
        MeshKit.Box(st, -0.5f, 0.5f, -h, 0.62f * h, -0.5f, 0.5f, new Color(1, 0.75f, 1), false);
        MeshKit.Box(st, -0.52f, 0.52f, 0.46f * h, 0.65f * h, -0.52f, 0.52f, Colors.White, true);
        MeshKit.Box(st, -0.26f, 0.26f, 0.65f * h, h, -0.5f, 0.5f, Colors.White, false);
        for (int i = 0; i < 4; i++)
        {
            var face = new Transform3D(new Basis(Vector3.Up, i * Mathf.Pi / 2), Vector3.Zero);
            MeshKit.BoxXf(st, face, 0.30f, 0.5f, -h, 0.46f * h, 0.49f, 0.56f, Colors.White, false);
            if (height < 1) continue;
            MeshKit.BoxXf(st, face, -0.06f, 0.06f, -0.36f, 0.18f, 0.49f, 0.504f, new Color(1, 0.14f, 1), false);
            MeshKit.BoxXf(st, face, -0.5f, 0.5f, -0.66f, -0.54f, 0.49f, 0.52f, new Color(1, 1, 0), false);
            MeshKit.BoxXf(st, face, 0.36f, 0.44f, -0.64f, -0.56f, 0.55f, 0.58f, new Color(1, 1, 0.5f), false);
        }
        return st.Commit();
    }

    public static ArrayMesh GothicWall(float height)
    {
        var st = new SurfaceTool();
        st.Begin(Mesh.PrimitiveType.Triangles);
        float h = height / 2;
        MeshKit.Box(st, -0.46f, 0.46f, -h, h, -0.46f, 0.46f, new Color(1, 0.25f, 1), false);
        MeshKit.Box(st, -0.5f, 0.5f, h * 0.87f, h, -0.5f, 0.5f, Colors.White, true);
        for (int i = 0; i < 4; i++)
        {
            var face = new Transform3D(new Basis(Vector3.Up, i * Mathf.Pi / 2), Vector3.Zero);
            MeshKit.BoxXf(st, face, 0.36f, 0.51f, -h, h, 0.36f, 0.51f, Colors.White, false);
            if (height < 1) continue;
            foreach (int sign in new[] { -1, 1 })
            {
                float x = sign * 0.32f;
                MeshKit.BoxXf(st, face, x - 0.05f, x + 0.05f, -h, 0.08f, 0.45f, 0.53f, Colors.White, false);
                var rib = new Transform3D(new Basis(Vector3.Back, sign * 0.52f), new Vector3(x, 0.05f, 0));
                MeshKit.BoxXf(st, face * rib, -0.05f, 0.05f, 0, 0.65f, 0.45f, 0.53f, Colors.White, true);
            }
        }
        return st.Commit();
    }

    // Quest walls are built on all four faces because each Tile rotates independently.
    // Blue selects the role's trim (0), shared brass (0.5) or wall material (1).
    internal static ArrayMesh QuestWall(QuestBuilding building, float height)
    {
        var st = new SurfaceTool();
        st.Begin(Mesh.PrimitiveType.Triangles);
        float h = height / 2;
        var trim = new Color(1, 1, 0);
        var brass = new Color(1, 1, 0.5f);
        var shade = new Color(1, 0.55f, 1);
        bool tall = height > 1;
        void Course(float radius, float bottom, float top, Color color) =>
            MeshKit.Box(st, -radius, radius, bottom * h, top * h, -radius, radius, color, bottom > -1);

        switch (building)
        {
            case QuestBuilding.Cavern:
                // Offset strata follow the wallified edges of the cave maps.
                for (int i = 0; i < 4; i++)
                {
                    float y = i * 0.5f - 1;
                    Course(i % 2 == 0 ? 0.50f : 0.475f, y, y + 0.5f, i == 1 ? shade : Colors.White);
                }
                return st.Commit();
            case QuestBuilding.Tower:
                Course(0.43f, -1, 1, shade);
                var diagonal = new Transform3D(new Basis(Vector3.Up, Mathf.Pi / 4), Vector3.Zero);
                MeshKit.BoxXf(st, diagonal, -0.35f, 0.35f, -h, h, -0.35f, 0.35f, Colors.White, false);
                MeshKit.BoxXf(st, diagonal, -0.37f, 0.37f, h * 0.55f, h * 0.65f, -0.37f, 0.37f, brass, true);
                break;
            case QuestBuilding.Sanctuary:
                Course(0.51f, -1, -0.67f, shade);
                Course(0.48f, -0.67f, 0.54f, Colors.White);
                Course(0.50f, 0.54f, 0.69f, trim);
                Course(0.52f, 0.69f, 0.79f, brass);
                Course(0.46f, 0.79f, 1, Colors.White);
                break;
            default:
                Course(0.47f, -1, 0.70f, Colors.White);
                Course(0.515f, 0.70f, 0.84f, trim);
                Course(0.48f, 0.84f, 1, shade);
                break;
        }

        for (int i = 0; i < 4; i++)
        {
            var face = new Transform3D(new Basis(Vector3.Up, i * Mathf.Pi / 2), Vector3.Zero);
            void Detail(float x, float width, float bottom, float top, float z, Color color) =>
                MeshKit.BoxXf(st, face, x - width / 2, x + width / 2, bottom * h, top * h, 0.405f, z, color, bottom > -1);

            switch (building)
            {
                case QuestBuilding.Court:
                case QuestBuilding.Hall:
                    Detail(0.43f, 0.13f, -1, 0.70f, 0.495f, trim);
                    Detail(0, 1, -0.65f, -0.53f, 0.50f, trim);
                    Detail(0, 1, 0.41f, 0.54f, 0.50f, trim);
                    if (building == QuestBuilding.Hall && tall)
                        foreach (int side in new[] { -1, 1 })
                        {
                            var brace = new Transform3D(new Basis(Vector3.Back, side * 0.73f), new Vector3(0, -0.05f, 0));
                            MeshKit.BoxXf(st, face * brace, -0.044f, 0.044f, -0.54f, 0.54f, 0.46f, 0.49f, shade, true);
                        }
                    Detail(0.43f, 0.09f, 0.42f, 0.53f, 0.512f, brass);
                    break;
                case QuestBuilding.Tower:
                    Detail(0.41f, 0.15f, -1, 1, 0.485f, trim);
                    Detail(0.41f, 0.18f, -0.78f, -0.61f, 0.50f, brass);
                    break;
                case QuestBuilding.Keep:
                    Detail(0.38f, 0.24f, -1, 0.69f, 0.54f, shade);
                    Detail(0.34f, 0.32f, -1, -0.28f, 0.57f, Colors.White);
                    if (tall)
                    {
                        Detail(0, 0.28f, -0.39f, 0.69f, 0.485f, trim);
                        Detail(0, 0.06f, -0.24f, 0.51f, 0.495f, brass);
                    }
                    break;
                case QuestBuilding.Sanctuary:
                    Detail(0, 0.29f, -0.67f, 0.54f, 0.52f, shade);
                    Detail(0, 0.13f, -0.67f, 0.54f, 0.535f, trim);
                    break;
                case QuestBuilding.City:
                    Detail(0.39f, 0.17f, -1, 0.70f, 0.51f, shade);
                    if (tall)
                    {
                        Detail(0, 0.50f, -0.22f, 0.47f, 0.48f, trim);
                        for (int j = -1; j <= 1; j++)
                            Detail(j * 0.17f, 0.045f, -0.22f, 0.47f, 0.49f, shade);
                        Detail(0, 0.61f, -0.30f, -0.22f, 0.54f, Colors.White);
                    }
                    break;
                case QuestBuilding.Grove:
                    for (int j = -1; j <= 1; j++)
                        Detail(j * 0.32f, 0.28f, -1, 0.70f, j == 0 ? 0.54f : 0.50f, j == 0 ? shade : Colors.White);
                    Detail(0, 1, -0.55f, -0.42f, 0.55f, trim);
                    break;
            }
        }
        return st.Commit();
    }

    internal static Mesh QuestFloor(QuestBuilding building)
    {
        if (building == QuestBuilding.Cavern)
            return new BoxMesh { Size = new Vector3(1, 0.11f, 1) };
        if (building == QuestBuilding.Grove)
            return PlanePaver(0.12f, 0.008f, 0.026f);
        if (building is not (QuestBuilding.Court or QuestBuilding.Tower))
            return PlanePaver(0.045f, 0.009f, 0.024f);

        var st = new SurfaceTool();
        st.Begin(Mesh.PrimitiveType.Triangles);
        MeshKit.Box(st, -0.5f, 0.5f, -0.05f, 0.03f, -0.5f, 0.5f, new Color(1, 0.40f, 1), false);
        if (building == QuestBuilding.Court)
        {
            foreach (int side in new[] { -1, 1 })
                MeshKit.Box(st, -0.49f, 0.49f, 0.03f, 0.055f, side * 0.25f - 0.24f, side * 0.25f + 0.24f, Colors.White, false);
        }
        else
        {
            MeshKit.Box(st, -0.49f, 0.49f, 0.03f, 0.054f, -0.49f, 0.49f, new Color(1, 0.84f, 1), false);
            var diagonal = new Transform3D(new Basis(Vector3.Up, Mathf.Pi / 4), Vector3.Zero);
            MeshKit.BoxXf(st, diagonal, -0.34f, 0.34f, 0.054f, 0.055f, -0.34f, 0.34f, Colors.White, false);
        }
        return st.Commit();
    }

    public static ArrayMesh TempleWall(float height)
    {
        var st = new SurfaceTool();
        st.Begin(Mesh.PrimitiveType.Triangles);
        float half = height / 2;
        float shaft = half * 0.72f;
        MeshKit.Box(st, -0.5f, 0.5f, -half, -shaft, -0.5f, 0.5f, Colors.White, false);
        MeshKit.Box(st, -0.5f, 0.5f, shaft, half, -0.5f, 0.5f, Colors.White, false);
        foreach (var face in new[] { Vector3.Back, Vector3.Right, Vector3.Forward, Vector3.Left })
        {
            var across = Vector3.Up.Cross(face);
            Vector3 Flute(int i) => across * (i / 12f - 0.5f) + face * (i % 2 == 0 ? 0.5f : 0.455f);
            var up = Vector3.Up * shaft;
            for (int i = 0; i < 12; i++)
            {
                var a = Flute(i);
                var b = Flute(i + 1);
                MeshKit.Quad(st, a - up, b - up, b + up, a + up, face, Colors.White);
            }
        }
        return st.Commit();
    }

    public static ArrayMesh Brazier()
    {
        var st = new SurfaceTool();
        st.Begin(Mesh.PrimitiveType.Triangles);
        MeshKit.Box(st, -0.09f, 0.09f, -0.34f, 0.08f, -0.02f, 0.12f, Colors.White, true);
        MeshKit.Box(st, -0.05f, 0.05f, -0.22f, -0.14f, 0, 0.34f, Colors.White, true);
        var center = new Vector3(0, 0, 0.30f);
        AddLatheY(st, center, new (float, float, float)[] {
            (-0.18f, 0, 1), (-0.18f, 0.11f, 1), (-0.035f, 0.21f, 1),
            (-0.035f, 0.23f, 1), (0.01f, 0.23f, 1), (0.01f, 0.19f, 1), (-0.07f, 0, 1)
        }, 10);
        for (int i = 0; i < 6; i++)
        {
            var xf = new Transform3D(new Basis(Vector3.Up, i * Mathf.Tau / 6), center);
            MeshKit.BoxXf(st, xf, -0.018f, 0.018f, -0.045f, 0.095f, 0.18f, 0.213f, Colors.White, true);
        }
        return st.Commit();
    }

    // Local +Z points away from the wall. Keep the cage and bracket in one surface.
    public static ArrayMesh LanternCage()
    {
        var st = new SurfaceTool();
        st.Begin(Mesh.PrimitiveType.Triangles);
        void Bar(float x, float y, float z, float w, float h, float d) =>
            MeshKit.Box(st, x - w / 2, x + w / 2, y - h / 2, y + h / 2,
                z - d / 2, z + d / 2, Colors.White, true);

        Bar(0, 0.10f, 0, 0.09f, 0.32f, 0.08f);
        Bar(0, 0.27f, 0.14f, 0.052f, 0.055f, 0.32f);
        Bar(0, 0.22f, 0.26f, 0.09f, 0.08f, 0.09f);
        Bar(0, 0.17f, 0.26f, 0.30f, 0.04f, 0.30f);
        Bar(0, -0.17f, 0.26f, 0.28f, 0.05f, 0.28f);
        foreach (float x in new[] { -0.12f, 0.12f })
            foreach (float z in new[] { 0.14f, 0.38f })
                Bar(x, 0, z, 0.032f, 0.31f, 0.032f);
        Bar(0, -0.02f, 0.26f, 0.26f, 0.024f, 0.26f);
        return st.Commit();
    }

    public static ArrayMesh TorchFlame()
    {
        var st = new SurfaceTool();
        st.Begin(Mesh.PrimitiveType.Triangles);
        AddSheetLathe(st, Transform3D.Identity, new (float, float)[]
        {
            (0.00f, 0.012f), (0.04f, 0.054f), (0.08f, 0.073f), (0.12f, 0.059f),
            (0.16f, 0.039f), (0.20f, 0.017f), (0.24f, 0.0f),
        }, 12, 0f);
        return st.Commit();
    }

    internal const float FountainSpoutLanding = 0.335f; // how far from the centre the spouts land (LevelView's rings)

    // Fountain heights above the floor (world y; the block sits at y 0).
    private const float FountainPoolY = 0.155f;
    private const float FountainBowlY = 0.465f;

    /// <summary>Round stone basin with a moulded rim, a pillar, an upper bowl and a finial.</summary>
    public static ArrayMesh Fountain()
    {
        var st = new SurfaceTool();
        st.Begin(Mesh.PrimitiveType.Triangles);
        var at = new Vector3(0, FeatureBase, 0);
        AddLatheY(st, at, new (float, float, float)[]
        {
            (0.00f, 0.455f, 0.55f), (0.025f, 0.465f, 0.70f), (0.045f, 0.45f, 0.75f), (0.06f, 0.435f, 0.80f),
            (0.15f, 0.43f, 0.88f), (0.165f, 0.445f, 0.95f), (0.19f, 0.45f, 1.0f), (0.205f, 0.44f, 1.0f),
            (0.21f, 0.42f, 1.0f), (0.205f, 0.40f, 0.95f), (0.19f, 0.39f, 0.80f), (0.12f, 0.385f, 0.55f),
            (0.05f, 0.375f, 0.40f),
        }, 48);
        AddLatheY(st, at, new (float, float, float)[]
        {
            (0.04f, 0.11f, 0.55f), (0.07f, 0.10f, 0.65f), (0.09f, 0.075f, 0.75f), (0.12f, 0.065f, 0.8f),
            (0.30f, 0.058f, 0.9f), (0.32f, 0.072f, 0.95f), (0.34f, 0.075f, 0.95f), (0.36f, 0.07f, 0.9f),
            (0.38f, 0.09f, 0.85f), (0.41f, 0.14f, 0.9f), (0.435f, 0.18f, 0.95f), (0.455f, 0.205f, 1.0f),
            (0.47f, 0.215f, 1.0f), (0.485f, 0.21f, 1.0f), (0.49f, 0.20f, 1.0f), (0.485f, 0.19f, 0.9f),
            (0.46f, 0.175f, 0.7f), (0.44f, 0.13f, 0.55f), (0.43f, 0.06f, 0.5f), (0.43f, 0.035f, 0.6f),
            (0.47f, 0.03f, 0.75f), (0.52f, 0.035f, 0.85f), (0.545f, 0.045f, 0.95f), (0.565f, 0.04f, 1.0f),
            (0.585f, 0.02f, 1.0f), (0.60f, 0.012f, 1.0f),
        }, 40);
        return st.Commit();
    }

    /// <summary>
    /// Water in the fountain's basin and upper bowl, drawn as SurfWater. The block sits at y 0 and
    /// the water is above 0 in the mesh, so the water shader's waves move it.
    /// </summary>
    public static ArrayMesh FountainWater()
    {
        var st = new SurfaceTool();
        st.Begin(Mesh.PrimitiveType.Triangles);
        var c = new Color(1.0f, 1.0f, 1.0f, 1.0f);
        AddWaterDisc(st, new Vector3(0, FountainPoolY, 0), 0.392f, 5, 48, c);
        AddWaterDisc(st, new Vector3(0, FountainBowlY, 0), 0.182f, 3, 32, c);
        return st.Commit();
    }

    /// <summary>
    /// Falling water for the stream material (block at y 0): a crown jet from the finial into
    /// the upper bowl, and a sheet over the bowl's rim down to the pool. COLOR.g is 0 where
    /// the water leaves and 1 where it lands; COLOR.r tells the sheets apart.
    /// </summary>
    public static ArrayMesh FountainStream()
    {
        var st = new SurfaceTool();
        st.Begin(Mesh.PrimitiveType.Triangles);
        var xf = Transform3D.Identity; // heights are above the floor: the block sits at y 0
        AddSheetLathe(st, xf, new (float, float)[]
        {
            (0.60f, 0.006f), (0.655f, 0.02f), (0.672f, 0.045f), (0.665f, 0.07f), (0.64f, 0.095f),
            (0.60f, 0.12f), (0.55f, 0.14f), (0.50f, 0.155f), (0.468f, 0.163f),
        }, 32, 0.0f);
        // six spouts arc from notches in the bowl's rim out into the pool
        const int spouts = 6, steps = 10;
        for (int k = 0; k < spouts; k++)
        {
            float a = Mathf.Tau * (k + 0.5f) / spouts;
            var dir = new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a));
            var path = new Vector3[steps + 1];
            var radii = new float[steps + 1];
            for (int i = 0; i <= steps; i++)
            {
                float t = i / (float)steps;
                // a parabola: out from the rim at 0.215, landing at FountainSpoutLanding; up a little, then down
                float r = Mathf.Lerp(0.215f, FountainSpoutLanding, t);
                float h = Mathf.Lerp(0.478f, FountainPoolY, t * t) + 0.03f * t * (1.0f - t);
                path[i] = dir * r + new Vector3(0, h, 0);
                radii[i] = Mathf.Lerp(0.013f, 0.009f, t);
            }
            AddTube(st, path, radii, 6, 0.5f + 0.08f * k);
        }
        return st.Commit();
    }

    /// <summary>Throne: a stone dais, a gilt seat with a velvet cushion (accent), armrests, and a tall
    /// back between turned posts under an arched crest. The dais stone is accent2.</summary>
    public static ArrayMesh Throne()
    {
        var st = new SurfaceTool();
        st.Begin(Mesh.PrimitiveType.Triangles);
        float y = FeatureBase;
        AddBevelBox(st, -0.42f, 0.42f, y, y + 0.05f, -0.40f, 0.42f, 0.02f, Accent2(0.75f));
        AddBevelBox(st, -0.36f, 0.36f, y + 0.05f, y + 0.09f, -0.36f, 0.34f, 0.015f, Accent2(0.90f));
        float s0 = y + 0.09f;
        // seat
        AddBevelBox(st, -0.25f, 0.25f, s0, s0 + 0.20f, -0.20f, 0.24f, 0.02f, Base(0.80f));
        MeshKit.Box(st, -0.20f, 0.20f, s0 + 0.04f, s0 + 0.16f, 0.24f, 0.25f, Base(0.55f), false); // front panel inset
        AddBevelBox(st, -0.23f, 0.23f, s0 + 0.20f, s0 + 0.27f, -0.19f, 0.23f, 0.03f, Accent(1.0f)); // cushion
        // armrests on short posts, ending in round knobs
        foreach (float sx in new[] { -1.0f, 1.0f })
        {
            float cx = sx * 0.28f;
            AddBevelBox(st, cx - 0.035f, cx + 0.035f, s0, s0 + 0.32f, 0.14f, 0.21f, 0.012f, Base(0.85f));
            AddBevelBox(st, cx - 0.045f, cx + 0.045f, s0 + 0.32f, s0 + 0.36f, -0.20f, 0.22f, 0.012f, Base(1.0f));
            AddLatheY(st, new Vector3(cx, s0 + 0.36f, 0.20f), new (float, float, float)[]
            {
                (0.0f, 0.035f, 0.9f), (0.02f, 0.05f, 1.0f), (0.045f, 0.045f, 1.0f), (0.065f, 0.02f, 1.0f), (0.07f, 0.0f, 1.0f),
            }, 16);
        }
        // back: turned posts with ball finials, a gilt frame round a velvet panel, an arched crest
        float bz0 = -0.29f, bz1 = -0.20f;
        foreach (float sx in new[] { -1.0f, 1.0f })
        {
            AddLatheY(st, new Vector3(sx * 0.27f, s0, -0.245f), new (float, float, float)[]
            {
                (0.0f, 0.055f, 0.8f), (0.04f, 0.055f, 0.9f), (0.06f, 0.042f, 0.85f), (0.80f, 0.038f, 1.0f),
                (0.82f, 0.05f, 1.0f), (0.85f, 0.05f, 1.0f), (0.87f, 0.03f, 0.9f), (0.89f, 0.04f, 1.0f),
                (0.92f, 0.05f, 1.0f), (0.95f, 0.04f, 1.0f), (0.97f, 0.0f, 1.0f),
            }, 16);
        }
        AddBevelBox(st, -0.24f, 0.24f, s0 + 0.20f, s0 + 0.82f, bz0, bz1, 0.015f, Base(0.85f));
        AddBevelBox(st, -0.18f, 0.18f, s0 + 0.30f, s0 + 0.76f, bz1, bz1 + 0.02f, 0.012f, Accent(0.85f));
        var arch = new System.Collections.Generic.List<Vector2> { new(-0.24f, 0.0f), new(0.24f, 0.0f) };
        for (int k = 0; k <= 12; k++)
        {
            float a = Mathf.Pi * k / 12;
            arch.Add(new Vector2(Mathf.Cos(a) * 0.24f, Mathf.Sin(a) * 0.17f));
        }
        AddExtrudedOutline(st, arch, new Vector2(0.0f, 0.06f), Transform3D.Identity.Translated(new Vector3(0, s0 + 0.82f, 0)),
            bz0 + 0.01f, bz1 - 0.01f, Base(1.0f), Base(0.8f));
        AddLatheY(st, new Vector3(0, s0 + 0.98f, -0.245f), new (float, float, float)[]
        {
            (0.0f, 0.025f, 0.9f), (0.03f, 0.05f, 1.0f), (0.065f, 0.04f, 1.0f), (0.09f, 0.0f, 1.0f),
        }, 16);
        return st.Commit();
    }

    // Sink heights above the floor (world y; its water block sits at y 0) and the spout.
    private const float SinkWaterY = 0.37f;
    private const float SinkBowlZ = -0.02f;
    // A debris piece's reach from its centre along x at scale 1: a slab's, a stone's (LevelView keeps them inside the Tile).
    internal const float DebrisSlabReach = 0.19f;
    internal const float DebrisStoneReach = 0.105f;
    internal static readonly Vector3 SinkNozzle = new(0.0f, 0.52f, -0.19f); // its stream lands under it (LevelView's rings)

    /// <summary>
    /// Sink: a round stone washbasin on a turned pedestal, a splashback slab, and a metal
    /// tap (accent) with a cross handle. Its water and trickle are their own blocks.
    /// </summary>
    public static ArrayMesh Sink()
    {
        var st = new SurfaceTool();
        st.Begin(Mesh.PrimitiveType.Triangles);
        float y = FeatureBase;
        var at = new Vector3(0, y, SinkBowlZ);
        AddLatheY(st, at, new (float, float, float)[]
        {
            (0.0f, 0.13f, 0.6f), (0.03f, 0.13f, 0.7f), (0.05f, 0.095f, 0.75f), (0.08f, 0.075f, 0.8f),
            (0.22f, 0.068f, 0.85f), (0.26f, 0.09f, 0.9f), (0.28f, 0.12f, 0.9f),
        }, 32);
        AddLatheY(st, at, new (float, float, float)[]
        {
            (0.27f, 0.10f, 0.7f), (0.30f, 0.20f, 0.8f), (0.34f, 0.28f, 0.92f), (0.38f, 0.33f, 1.0f),
            (0.40f, 0.345f, 1.0f), (0.415f, 0.345f, 1.0f), (0.42f, 0.335f, 1.0f), (0.415f, 0.32f, 0.9f),
            (0.39f, 0.31f, 0.7f), (0.36f, 0.26f, 0.55f), (0.33f, 0.19f, 0.45f), (0.315f, 0.10f, 0.4f),
            (0.31f, 0.04f, 0.35f),
        }, 48);
        // splashback with a small cornice
        AddBevelBox(st, -0.30f, 0.30f, y, y + 0.74f, -0.46f, -0.38f, 0.015f, Base(0.78f));
        AddBevelBox(st, -0.33f, 0.33f, y + 0.74f, y + 0.79f, -0.48f, -0.35f, 0.015f, Base(0.95f));
        // tap: wall flange, a spout out over the basin, a down-turned nozzle, a cross handle
        var n = SinkNozzle + new Vector3(0, y, 0);
        float sy = n.Y + 0.05f;
        var toFront = new Basis(Vector3.Right, Mathf.Pi * 0.5f); // lathe +y becomes +z
        AddLatheXf(st, new Transform3D(toFront, new Vector3(0, sy, -0.38f)), new (float, float, float)[]
        {
            (0.0f, 0.045f, 0.8f), (0.012f, 0.045f, 0.9f), (0.02f, 0.026f, 1.0f), (n.Z + 0.38f, 0.022f, 1.0f),
        }, 16, Accent(1.0f));
        AddLatheY(st, new Vector3(0, sy - 0.02f, n.Z), new (float, float, float)[]
        {
            (-0.035f, 0.016f, 0.85f), (-0.025f, 0.022f, 0.95f), (0.0f, 0.024f, 1.0f), (0.02f, 0.026f, 1.0f),
            (0.035f, 0.016f, 0.9f), (0.04f, 0.0f, 0.9f),
        }, 16, baseCol: Accent(1.0f));
        AddLatheY(st, new Vector3(0, sy, -0.32f), new (float, float, float)[]
        {
            (0.0f, 0.012f, 0.9f), (0.06f, 0.012f, 1.0f), (0.065f, 0.02f, 1.0f), (0.075f, 0.0f, 1.0f),
        }, 12, baseCol: Accent(1.0f));
        MeshKit.Box(st, -0.05f, 0.05f, sy + 0.055f, sy + 0.068f, -0.326f, -0.314f, Accent(0.9f), true);
        MeshKit.Box(st, -0.006f, 0.006f, sy + 0.055f, sy + 0.068f, -0.37f, -0.27f, Accent(0.9f), true);
        return st.Commit();
    }

    /// <summary>Water in the sink's basin (block at y 0, water above 0 in the mesh).</summary>
    public static ArrayMesh SinkWater()
    {
        var st = new SurfaceTool();
        st.Begin(Mesh.PrimitiveType.Triangles);
        AddWaterDisc(st, new Vector3(0, SinkWaterY, SinkBowlZ), 0.285f, 4, 40, new Color(1, 1, 1, 1));
        return st.Commit();
    }

    /// <summary>The trickle from the sink tap to its water, for the stream material (block at y 0).</summary>
    public static ArrayMesh SinkStream()
    {
        var st = new SurfaceTool();
        st.Begin(Mesh.PrimitiveType.Triangles);
        var xf = Transform3D.Identity.Translated(new Vector3(SinkNozzle.X, 0, SinkNozzle.Z));
        AddSheetLathe(st, xf, new (float, float)[]
        {
            (SinkNozzle.Y, 0.011f), (SinkNozzle.Y - 0.04f, 0.008f), (SinkWaterY + 0.02f, 0.006f), (SinkWaterY - 0.005f, 0.007f),
        }, 10, 0.25f);
        return st.Commit();
    }

    /// <summary>Grave: a weathered, slightly leaning round-topped headstone on a plinth, a rounded
    /// mound of earth (accent) with a few tufts of grass (accent2).</summary>
    public static ArrayMesh Grave()
    {
        var st = new SurfaceTool();
        st.Begin(Mesh.PrimitiveType.Triangles);
        float y = FeatureBase;
        AddBevelBox(st, -0.25f, 0.25f, y, y + 0.06f, -0.38f, -0.22f, 0.015f, Base(0.72f));
        const float hw = 0.20f, shoulder = 0.40f;
        var outline = new System.Collections.Generic.List<Vector2> { new(-hw, 0.0f), new(hw, 0.0f), new(hw, shoulder) };
        const int arc = 16;
        for (int k = 1; k < arc; k++)
        {
            float a = Mathf.Pi * k / arc;
            // a chipped shoulder: one side of the arc bites in a little
            float bite = k > 2 && k < 5 ? 0.88f : 1.0f;
            outline.Add(new Vector2(Mathf.Cos(a) * hw * bite, shoulder + Mathf.Sin(a) * hw * bite));
        }
        outline.Add(new Vector2(-hw, shoulder));
        var lean = new Transform3D(new Basis(Vector3.Right, -0.07f) * new Basis(Vector3.Back, 0.04f),
            new Vector3(0, y + 0.055f, -0.30f));
        AddExtrudedOutline(st, outline, new Vector2(0, shoulder * 0.6f), lean, -0.045f, 0.045f, Base(0.95f), Base(0.78f));
        // carved cross and a name line on the face
        var cCut = Base(0.45f);
        MeshKit.BoxXf(st, lean, -0.018f, 0.018f, 0.22f, 0.48f, 0.045f, 0.051f, cCut, false);
        MeshKit.BoxXf(st, lean, -0.08f, 0.08f, 0.38f, 0.416f, 0.045f, 0.051f, cCut, false);
        MeshKit.BoxXf(st, lean, -0.11f, 0.11f, 0.10f, 0.12f, 0.045f, 0.051f, cCut, false);
        MeshKit.BoxXf(st, lean, -0.08f, 0.08f, 0.06f, 0.075f, 0.045f, 0.051f, cCut, false);
        // the plot: a kerb of stones round a low hump of earth
        var cKerb = Base(0.8f);
        AddBevelBox(st, -0.23f, 0.23f, y, y + 0.05f, -0.21f, -0.15f, 0.012f, cKerb);
        AddBevelBox(st, -0.23f, 0.23f, y, y + 0.05f, 0.36f, 0.42f, 0.012f, cKerb);
        AddBevelBox(st, -0.23f, -0.17f, y, y + 0.05f, -0.15f, 0.36f, 0.012f, Base(0.72f));
        AddBevelBox(st, 0.17f, 0.23f, y, y + 0.05f, -0.15f, 0.36f, 0.012f, Base(0.76f));
        AddLatheY(st, new Vector3(0, y, 0.105f), new (float, float, float)[]
        {
            (0.0f, 1.0f, 0.6f), (0.04f, 0.97f, 0.75f), (0.065f, 0.85f, 0.9f), (0.08f, 0.6f, 1.0f),
            (0.088f, 0.3f, 1.0f), (0.09f, 0.0f, 1.0f),
        }, 24, new Vector3(0.18f, 1.0f, 0.26f), Accent(1.0f));
        // grass tufts round the stone and the mound
        foreach (var (gx, gy, gz, gs) in new[]
        {
            (-0.27f, 0.0f, -0.24f, 1.0f), (0.26f, 0.0f, -0.20f, 0.8f), (0.27f, 0.0f, 0.38f, 0.9f), (-0.27f, 0.0f, 0.30f, 0.7f),
            (-0.07f, 0.085f, 0.08f, 0.6f), (0.08f, 0.07f, 0.24f, 0.5f), (0.27f, 0.0f, 0.08f, 0.6f), (-0.12f, 0.04f, 0.30f, 0.5f),
        })
            AddTuft(st, new Vector3(gx, y + gy, gz), 0.09f * gs, (int)(gx * 100 + gz * 37));
        return st.Commit();
    }

    private static void AddTuft(SurfaceTool st, Vector3 at, float h, int seed)
    {
        for (int k = 0; k < 7; k++)
        {
            float a = Mathf.Tau * (k / 7.0f + MeshKit.Hash3(seed, k, 7) * 0.2f);
            var dir = new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a));
            var side = new Vector3(-dir.Z, 0, dir.X) * 0.012f;
            var foot = at + dir * 0.012f;
            var tip = at + dir * (0.03f + 0.03f * MeshKit.Hash3(seed, k, 11)) + new Vector3(0, h * (0.7f + 0.5f * MeshKit.Hash3(seed, k, 13)), 0);
            MeshKit.TriCols(st, foot - side, foot + side, tip, dir + Vector3.Up, Accent2(0.75f), Accent2(0.75f), Accent2(1.0f));
            MeshKit.TriCols(st, foot + side, foot - side, tip, -dir, Accent2(0.6f), Accent2(0.6f), Accent2(0.85f));
        }
    }

    /// <summary>
    /// A convex 2D outline (x, y) extruded between z0 and z1, placed by xf; `fanAt` is an inner point
    /// the faces fan from. Faces take `face`, the rim `side`.
    /// </summary>
    private static void AddExtrudedOutline(SurfaceTool st, System.Collections.Generic.List<Vector2> outline, Vector2 fanAt,
        Transform3D xf, float z0, float z1, Color face, Color side)
    {
        var cf = xf * new Vector3(fanAt.X, fanAt.Y, z1);
        var cb = xf * new Vector3(fanAt.X, fanAt.Y, z0);
        var nf = xf.Basis * Vector3.Back;
        for (int k = 0; k < outline.Count; k++)
        {
            var a = outline[k];
            var b = outline[(k + 1) % outline.Count];
            var af = xf * new Vector3(a.X, a.Y, z1); var bf = xf * new Vector3(b.X, b.Y, z1);
            var ab = xf * new Vector3(a.X, a.Y, z0); var bb = xf * new Vector3(b.X, b.Y, z0);
            MeshKit.Tri(st, af, bf, cf, nf, face);
            MeshKit.Tri(st, bb, ab, cb, -nf, face);
            var mid = (a + b) * 0.5f - fanAt;
            MeshKit.Quad(st, ab, bb, bf, af, xf.Basis * new Vector3(mid.X, mid.Y, 0), side);
        }
    }

    /// <summary>
    /// A chunky arrow pointing up (+y), 0.42 tall, centred at the origin, for the stairs markers.
    /// </summary>
    public static ArrayMesh Arrow()
    {
        var st = new SurfaceTool();
        st.Begin(Mesh.PrimitiveType.Triangles);
        Vector2[] o =
        {
            new(-0.065f, -0.21f), new(0.065f, -0.21f), new(0.065f, 0.0f), new(0.17f, 0.0f),
            new(0.0f, 0.21f), new(-0.17f, 0.0f), new(-0.065f, 0.0f),
        };
        const float d = 0.045f;
        var cFace = new Color(1.0f, 1.0f, 1.0f, 1.0f);
        var cSide = new Color(1.0f, 0.65f, 1.0f, 1.0f);
        // faces: shaft quad + head triangle, both sides
        foreach (float z in new[] { d, -d })
        {
            var n = new Vector3(0, 0, Mathf.Sign(z));
            Vector3 P(Vector2 q) => new(q.X, q.Y, z);
            MeshKit.Quad(st, P(o[0]), P(o[1]), P(o[2]), P(o[6]), n, cFace);
            MeshKit.Tri(st, P(o[3]), P(o[4]), P(o[5]), n, cFace);
        }
        for (int k = 0; k < o.Length; k++)
        {
            var a = o[k];
            var b = o[(k + 1) % o.Length];
            var e = b - a;
            var outN = new Vector3(e.Y, -e.X, 0);
            MeshKit.Quad(st, new Vector3(a.X, a.Y, -d), new Vector3(b.X, b.Y, -d), new Vector3(b.X, b.Y, d), new Vector3(a.X, a.Y, d), outN, cSide);
        }
        return st.Commit();
    }

    /// <summary>A tube along `path` for the stream material: COLOR is (id, t along the path, 1, 1).</summary>
    private static void AddTube(SurfaceTool st, Vector3[] path, float[] radii, int sides, float id)
    {
        int n = path.Length;
        var ringsP = new Vector3[n][];
        var ringsN = new Vector3[n][];
        for (int i = 0; i < n; i++)
        {
            var tan = (path[System.Math.Min(i + 1, n - 1)] - path[System.Math.Max(i - 1, 0)]).Normalized();
            var u = tan.Cross(Vector3.Up);
            if (u.LengthSquared() < 1e-6f) u = Vector3.Right;
            u = u.Normalized();
            var v = u.Cross(tan).Normalized();
            ringsP[i] = new Vector3[sides];
            ringsN[i] = new Vector3[sides];
            for (int s = 0; s < sides; s++)
            {
                float a = Mathf.Tau * s / sides;
                var d = u * Mathf.Cos(a) + v * Mathf.Sin(a);
                ringsN[i][s] = d;
                ringsP[i][s] = path[i] + d * radii[i];
            }
        }
        for (int i = 0; i < n - 1; i++)
        {
            var c0 = new Color(id, i / (float)(n - 1), 1.0f, 1.0f);
            var c1 = new Color(id, (i + 1) / (float)(n - 1), 1.0f, 1.0f);
            for (int s = 0; s < sides; s++)
            {
                int sn = (s + 1) % sides;
                AddSmoothQuadCols(st, ringsP[i][s], ringsP[i][sn], ringsP[i + 1][sn], ringsP[i + 1][s],
                    ringsN[i][s], ringsN[i][sn], ringsN[i + 1][sn], ringsN[i + 1][s], c0, c0, c1, c1);
            }
        }
    }

    /// <summary>A flat, upward disc in `rings` concentric bands, so a vertex wave can bend it.</summary>
    private static void AddWaterDisc(SurfaceTool st, Vector3 c, float r, int rings, int sides, Color col)
    {
        Vector3 P(int ring, int s)
        {
            float a = Mathf.Tau * s / sides, rr = r * ring / rings;
            return c + new Vector3(Mathf.Cos(a) * rr, 0, Mathf.Sin(a) * rr);
        }
        for (int k = 0; k < rings; k++)
            for (int s = 0; s < sides; s++)
            {
                if (k == 0)
                    MeshKit.Tri(st, c, P(1, s), P(1, s + 1), Vector3.Up, col);
                else
                    MeshKit.Quad(st, P(k, s), P(k, s + 1), P(k + 1, s + 1), P(k + 1, s), Vector3.Up, col);
            }
    }

    /// <summary>
    /// An open lathe sheet (no caps) for water and flames: profile (y, radius), placed by xf.
    /// COLOR is (id, t, 1, 1) where t runs 0 at the profile's first ring to 1 at its last.
    /// </summary>
    private static void AddSheetLathe(SurfaceTool st, Transform3D xf, (float Y, float R)[] profile, int sides, float id)
    {
        int n = profile.Length;
        for (int i = 0; i < n - 1; i++)
        {
            var c0 = new Color(id, i / (float)(n - 1), 1.0f, 1.0f);
            var c1 = new Color(id, (i + 1) / (float)(n - 1), 1.0f, 1.0f);
            float dr = profile[i + 1].R - profile[i].R, dy = profile[i + 1].Y - profile[i].Y;
            var segN = new Vector2(dy, -dr).Normalized();
            for (int s = 0; s < sides; s++)
            {
                Vector3 P(int ii, int k)
                {
                    float a = Mathf.Tau * k / sides;
                    return xf * new Vector3(Mathf.Cos(a) * profile[ii].R, profile[ii].Y, Mathf.Sin(a) * profile[ii].R);
                }
                Vector3 N(int k)
                {
                    float a = Mathf.Tau * k / sides;
                    return (xf.Basis * new Vector3(Mathf.Cos(a) * segN.X, segN.Y, Mathf.Sin(a) * segN.X)).Normalized();
                }
                AddSmoothQuadCols(st, P(i, s), P(i, s + 1), P(i + 1, s + 1), P(i + 1, s),
                    N(s), N(s + 1), N(s + 1), N(s), c0, c0, c1, c1);
            }
        }
    }

    /// <summary>
    /// Lathe round the y axis through `at`; profile (y, radius, shade). The top is capped when
    /// the last radius is above 0. `scale` squashes it; `baseCol` sets the other channels.
    /// Smooth shaded, except at creases sharper than about 45°.
    /// </summary>
    private static void AddLatheY(SurfaceTool st, Vector3 at, (float Y, float R, float Shade)[] profile, int sides,
        Vector3? scale = null, Color? baseCol = null)
    {
        var sc = scale ?? Vector3.One;
        AddLatheXf(st, new Transform3D(Basis.FromScale(sc), at), profile, sides, baseCol ?? Base(1.0f));
    }

    /// <summary>Lathe round the local y axis, placed by xf (see <see cref="AddLatheY"/>).</summary>
    private static void AddLatheXf(SurfaceTool st, Transform3D xf, (float Y, float R, float Shade)[] profile, int sides, Color bc)
    {
        // normals live in the lathe's own (unscaled) space, then go through the inverse transpose
        var nBasis = xf.Basis.Inverse().Transposed();
        Vector3 P(int i, int s)
        {
            float a = Mathf.Tau * s / sides;
            return xf * new Vector3(Mathf.Cos(a) * profile[i].R, profile[i].Y, Mathf.Sin(a) * profile[i].R);
        }
        int segs = profile.Length - 1;
        var segN = new Vector2[segs]; // (radial, up) per segment
        for (int i = 0; i < segs; i++)
        {
            float dr = profile[i + 1].R - profile[i].R, dy = profile[i + 1].Y - profile[i].Y;
            var v = new Vector2(dy, -dr);
            segN[i] = v.LengthSquared() < 1e-12f ? Vector2.Zero : v.Normalized();
        }
        Vector2 RingN(int ring, int seg)
        {
            var own = segN[seg];
            int other = ring == seg ? seg - 1 : seg + 1;
            if (other < 0 || other >= segs || own.Dot(segN[other]) < 0.7f)
                return own;
            return (own + segN[other]).Normalized();
        }
        Vector3 N(Vector2 n, int s)
        {
            float a = Mathf.Tau * s / sides;
            return (nBasis * new Vector3(Mathf.Cos(a) * n.X, n.Y, Mathf.Sin(a) * n.X)).Normalized();
        }
        for (int i = 0; i < segs; i++)
        {
            if (segN[i] == Vector2.Zero)
                continue;
            var col = new Color(bc.R, profile[i + 1].Shade, bc.B, bc.A);
            var n0 = RingN(i, i);
            var n1 = RingN(i + 1, i);
            for (int s = 0; s < sides; s++)
                AddSmoothQuadCols(st, P(i, s), P(i, s + 1), P(i + 1, s + 1), P(i + 1, s),
                    N(n0, s), N(n0, s + 1), N(n1, s + 1), N(n1, s), col, col, col, col);
        }
        int last = profile.Length - 1;
        if (profile[last].R > 0.0001f)
        {
            var center = xf * new Vector3(0, profile[last].Y, 0);
            var col = new Color(bc.R, profile[last].Shade, bc.B, bc.A);
            var up = (nBasis * Vector3.Up).Normalized();
            for (int s = 0; s < sides; s++)
                MeshKit.Tri(st, P(last, s), P(last, s + 1), center, up, col);
        }
    }

    private static void AddSmoothQuadCols(SurfaceTool st, Vector3 a, Vector3 b, Vector3 c, Vector3 d,
        Vector3 na, Vector3 nb, Vector3 nc, Vector3 nd, Color ca, Color cb, Color cc, Color cd)
    {
        var face = (c - a).Cross(b - a);
        if (face.LengthSquared() < 1e-14f)
        {
            face = (d - a).Cross(c - a); // a quad with a collapsed edge (a lathe tip)
            if (face.LengthSquared() < 1e-14f)
                return;
        }
        if (face.Dot(na + nb + nc + nd) < 0.0f)
        {
            (b, d) = (d, b);
            (nb, nd) = (nd, nb);
            (cb, cd) = (cd, cb);
        }
        void V(Vector3 p, Vector3 n, Color col)
        {
            st.SetNormal(n);
            st.SetColor(col);
            st.AddVertex(p);
        }
        if ((c - a).Cross(b - a).LengthSquared() > 1e-14f) { V(a, na, ca); V(b, nb, cb); V(c, nc, cc); }
        if ((d - a).Cross(c - a).LengthSquared() > 1e-14f) { V(a, na, ca); V(c, nc, cc); V(d, nd, cd); }
    }

    private static void AddFlagstone(SurfaceTool st, float x0, float x1, float z0, float z1, int seed)
    {
        st.SetUV(new Vector2((x0 + x1) * 0.5f, (z0 + z1) * 0.5f));
        var look = Flagstone.Of(seed);
        float h1 = MeshKit.Hash3(seed, 43, 19);
        float h2 = MeshKit.Hash3(seed, 79, 29);
        float hChip = MeshKit.Hash3(seed, 113, 59);

        float bx0 = x0 + FlagstoneGap;
        float bx1 = x1 - FlagstoneGap;
        float bz0 = z0 + FlagstoneGap;
        float bz1 = z1 - FlagstoneGap;
        if (bx1 - bx0 < 0.08f || bz1 - bz0 < 0.08f)
            return;

        float bv = Mathf.Min(FlagstoneBevel, Mathf.Min(bx1 - bx0, bz1 - bz0) * 0.28f);
        float fx0 = bx0 + bv;
        float fx1 = bx1 - bv;
        float fz0 = bz0 + bv;
        float fz1 = bz1 - bv;

        float lift = look.Lift;
        float tx = Mathf.Lerp(-0.005f, 0.005f, h1);
        float tz = Mathf.Lerp(-0.005f, 0.005f, h2);

        var b00 = new Vector3(bx0, FloorBedY1, bz0);
        var b10 = new Vector3(bx1, FloorBedY1, bz0);
        var b11 = new Vector3(bx1, FloorBedY1, bz1);
        var b01 = new Vector3(bx0, FloorBedY1, bz1);

        float cx00 = fx0, cz00 = fz0, y00 = FloorBedY1 + lift - tx - tz;
        float cx10 = fx1, cz10 = fz0, y10 = FloorBedY1 + lift + tx - tz;
        float cx11 = fx1, cz11 = fz1, y11 = FloorBedY1 + lift + tx + tz;
        float cx01 = fx0, cz01 = fz1, y01 = FloorBedY1 + lift - tx + tz;

        int chip = -1;
        if (hChip < 0.35f)
        {
            chip = (int)(hChip * 100.0f) % 4;
            float dx = (fx1 - fx0) * 0.22f;
            float dz = (fz1 - fz0) * 0.22f;
            switch (chip)
            {
                case 0: cx00 += dx; cz00 += dz; y00 = FloorBedY1 + lift * 0.45f; break;
                case 1: cx10 -= dx; cz10 += dz; y10 = FloorBedY1 + lift * 0.45f; break;
                case 2: cx11 -= dx; cz11 -= dz; y11 = FloorBedY1 + lift * 0.45f; break;
                case 3: cx01 += dx; cz01 -= dz; y01 = FloorBedY1 + lift * 0.45f; break;
            }
        }

        var f00 = new Vector3(cx00, y00, cz00);
        var f10 = new Vector3(cx10, y10, cz10);
        var f11 = new Vector3(cx11, y11, cz11);
        var f01 = new Vector3(cx01, y01, cz01);

        float ax = Mathf.Lerp(fx0, fx1, Mathf.Lerp(0.35f, 0.65f, h1));
        float az = Mathf.Lerp(fz0, fz1, Mathf.Lerp(0.35f, 0.65f, h2));
        float ay = FloorBedY1 + lift + Mathf.Lerp(0.003f, 0.009f, look.Hash);
        var apex = new Vector3(ax, ay, az);

        var cBase = look.Side;
        var cFace = look.Face;
        var cChip = look.Chipped;
        var cf00 = chip == 0 ? cChip : cFace;
        var cf10 = chip == 1 ? cChip : cFace;
        var cf11 = chip == 2 ? cChip : cFace;
        var cf01 = chip == 3 ? cChip : cFace;

        MeshKit.BevelCols(st, b00, b10, f10, f00, new Vector3(0, 1, -1), cBase, cBase, cf10, cf00);
        MeshKit.BevelCols(st, b10, b11, f11, f10, new Vector3(1, 1, 0), cBase, cBase, cf11, cf10);
        MeshKit.BevelCols(st, b11, b01, f01, f11, new Vector3(0, 1, 1), cBase, cBase, cf01, cf11);
        MeshKit.BevelCols(st, b01, b00, f00, f01, new Vector3(-1, 1, 0), cBase, cBase, cf00, cf01);

        MeshKit.TriCols(st, f00, f10, apex, Vector3.Up, cf00, cf10, cFace);
        MeshKit.TriCols(st, f10, f11, apex, Vector3.Up, cf10, cf11, cFace);
        MeshKit.TriCols(st, f11, f01, apex, Vector3.Up, cf11, cf01, cFace);
        MeshKit.TriCols(st, f01, f00, apex, Vector3.Up, cf01, cf00, cFace);
    }

    private static void AddBevelBox(SurfaceTool st, float x0, float x1, float y0, float y1,
        float z0, float z1, float bv, Color col)
    {
        var cSide = new Color(col.R, col.G * 0.85f, col.B, 1.0f);
        float yt = y1 - bv;
        MeshKit.Quad(st, new Vector3(x0, y0, z1), new Vector3(x1, y0, z1), new Vector3(x1, yt, z1), new Vector3(x0, yt, z1), new Vector3(0, 0, 1), cSide);
        MeshKit.Quad(st, new Vector3(x1, y0, z0), new Vector3(x0, y0, z0), new Vector3(x0, yt, z0), new Vector3(x1, yt, z0), new Vector3(0, 0, -1), cSide);
        MeshKit.Quad(st, new Vector3(x1, y0, z1), new Vector3(x1, y0, z0), new Vector3(x1, yt, z0), new Vector3(x1, yt, z1), new Vector3(1, 0, 0), cSide);
        MeshKit.Quad(st, new Vector3(x0, y0, z0), new Vector3(x0, y0, z1), new Vector3(x0, yt, z1), new Vector3(x0, yt, z0), new Vector3(-1, 0, 0), cSide);

        float fx0 = x0 + bv, fx1 = x1 - bv;
        float fz0 = z0 + bv, fz1 = z1 - bv;
        var b00 = new Vector3(x0, yt, z0); var b10 = new Vector3(x1, yt, z0);
        var b11 = new Vector3(x1, yt, z1); var b01 = new Vector3(x0, yt, z1);
        var f00 = new Vector3(fx0, y1, fz0); var f10 = new Vector3(fx1, y1, fz0);
        var f11 = new Vector3(fx1, y1, fz1); var f01 = new Vector3(fx0, y1, fz1);
        MeshKit.Bevel(st, b00, b10, f10, f00, new Vector3(0, 1, -1), cSide, col);
        MeshKit.Bevel(st, b10, b11, f11, f10, new Vector3(1, 1, 0), cSide, col);
        MeshKit.Bevel(st, b11, b01, f01, f11, new Vector3(0, 1, 1), cSide, col);
        MeshKit.Bevel(st, b01, b00, f00, f01, new Vector3(-1, 1, 0), cSide, col);
        MeshKit.Quad(st, f00, f10, f11, f01, Vector3.Up, col);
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
        MeshKit.TriCols(st, p0, p1, tip, n - v, cBase, cBase, cTip);
        MeshKit.TriCols(st, p1, p2, tip, n + u, cBase, cBase, cTip);
        MeshKit.TriCols(st, p2, p3, tip, n + v, cBase, cBase, cTip);
        MeshKit.TriCols(st, p3, p0, tip, n - u, cBase, cBase, cTip);
    }
}
