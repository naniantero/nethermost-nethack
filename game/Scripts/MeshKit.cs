using Godot;

namespace NetHack3D;

/// <summary>
/// The SurfaceTool primitives the world's procedural meshes share (EnvMesh, WallMesh, ItemMesh): flat-shaded
/// triangles, quads, bevels and boxes, each face turned to the side `outHint` points to, and a stable 0..1 hash.
/// </summary>
internal static class MeshKit
{
    /// <summary>A flat triangle in one colour, wound to face `outHint`.</summary>
    public static void Tri(SurfaceTool st, Vector3 a, Vector3 b, Vector3 c, Vector3 outHint, Color col) =>
        TriCols(st, a, b, c, outHint, col, col, col);

    /// <summary>A flat triangle with a colour per corner, wound to face `outHint`; a degenerate one adds nothing.</summary>
    public static void TriCols(SurfaceTool st, Vector3 a, Vector3 b, Vector3 c,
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

    /// <summary>A flat quad a-b-c-d in one colour, as two triangles facing `outHint`.</summary>
    public static void Quad(SurfaceTool st, Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector3 outHint, Color col)
    {
        Tri(st, a, b, c, outHint, col);
        Tri(st, a, c, d, outHint, col);
    }

    /// <summary>A bevel strip from the base edge b0-b1 to the face edge f0-f1: the base's colour shading to the face's.</summary>
    public static void Bevel(SurfaceTool st, Vector3 b0, Vector3 b1, Vector3 f1, Vector3 f0,
        Vector3 outHint, Color cBase, Color cFace) =>
        BevelCols(st, b0, b1, f1, f0, outHint, cBase, cBase, cFace, cFace);

    /// <summary>A bevel strip with a colour per corner.</summary>
    public static void BevelCols(SurfaceTool st, Vector3 b0, Vector3 b1, Vector3 f1, Vector3 f0,
        Vector3 outHint, Color cb0, Color cb1, Color cf1, Color cf0)
    {
        TriCols(st, b0, b1, f1, outHint, cb0, cb1, cf1);
        TriCols(st, b0, f1, f0, outHint, cb0, cf1, cf0);
    }

    /// <summary>An axis-aligned box in one colour; its bottom face only when `includeBottom` (most stand on something).</summary>
    public static void Box(SurfaceTool st, float x0, float x1, float y0, float y1,
        float z0, float z1, Color col, bool includeBottom)
    {
        Quad(st, new Vector3(x0, y0, z1), new Vector3(x1, y0, z1), new Vector3(x1, y1, z1), new Vector3(x0, y1, z1), new Vector3(0, 0, 1), col);
        Quad(st, new Vector3(x1, y0, z0), new Vector3(x0, y0, z0), new Vector3(x0, y1, z0), new Vector3(x1, y1, z0), new Vector3(0, 0, -1), col);
        Quad(st, new Vector3(x1, y0, z1), new Vector3(x1, y0, z0), new Vector3(x1, y1, z0), new Vector3(x1, y1, z1), new Vector3(1, 0, 0), col);
        Quad(st, new Vector3(x0, y0, z0), new Vector3(x0, y0, z1), new Vector3(x0, y1, z1), new Vector3(x0, y1, z0), new Vector3(-1, 0, 0), col);
        Quad(st, new Vector3(x0, y1, z1), new Vector3(x1, y1, z1), new Vector3(x1, y1, z0), new Vector3(x0, y1, z0), new Vector3(0, 1, 0), col);
        if (includeBottom)
            Quad(st, new Vector3(x0, y0, z0), new Vector3(x1, y0, z0), new Vector3(x1, y0, z1), new Vector3(x0, y0, z1), new Vector3(0, -1, 0), col);
    }

    /// <summary><see cref="Box"/> placed by `xf`.</summary>
    public static void BoxXf(SurfaceTool st, Transform3D xf, float x0, float x1, float y0, float y1,
        float z0, float z1, Color col, bool includeBottom)
    {
        Vector3 P(float x, float y, float z) => xf * new Vector3(x, y, z);
        var b = xf.Basis;
        Quad(st, P(x0, y0, z1), P(x1, y0, z1), P(x1, y1, z1), P(x0, y1, z1), b * Vector3.Back, col);
        Quad(st, P(x1, y0, z0), P(x0, y0, z0), P(x0, y1, z0), P(x1, y1, z0), b * Vector3.Forward, col);
        Quad(st, P(x1, y0, z1), P(x1, y0, z0), P(x1, y1, z0), P(x1, y1, z1), b * Vector3.Right, col);
        Quad(st, P(x0, y0, z0), P(x0, y0, z1), P(x0, y1, z1), P(x0, y1, z0), b * Vector3.Left, col);
        Quad(st, P(x0, y1, z1), P(x1, y1, z1), P(x1, y1, z0), P(x0, y1, z0), b * Vector3.Up, col);
        if (includeBottom)
            Quad(st, P(x0, y0, z0), P(x1, y0, z0), P(x1, y0, z1), P(x0, y0, z1), b * Vector3.Down, col);
    }

    /// <summary>A stable hash of three ints to 0..1 (four decimal steps): the same stone gets the same shape every build.</summary>
    public static float Hash3(int a, int b, int c)
    {
        long raw = ((long)a * 73856093L) ^ ((long)b * 19349663L) ^ ((long)c * 83492791L);
        long h = ((raw % 10000L) + 10000L) % 10000L;
        return h / 10000.0f;
    }
}
