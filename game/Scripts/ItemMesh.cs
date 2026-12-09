using System.Collections.Generic;
using Godot;

namespace NetHack3D;

/// <summary>
/// Procedural low-poly 3D meshes for NetHack floor items.
/// All meshes rest on y = 0.0 so they sit cleanly on dungeon flagstones.
///
/// Vertex COLOR encodes material roles for the item shader:
///   r: tint weight (1.0 = NetHack item color, 0.0 = neutral secondary color)
///   g: cavity / facet shade (0.5..1.0)
///   b: neutral base selector (0.0 = cork/leather wood, 0.25 = glass (r 1 = liquid inside),
///      0.38 = red sealing wax, 0.5 = parchment, 1.0 = steel)
///   a: gloss / metallic finish (0.0 = matte, 0.6 = glass, 0.95 = polished metal/gem)
/// </summary>
[GlobalClass]
public partial class ItemMesh : RefCounted
{
    private readonly record struct LathePoint(float Y, float Radius, Color Color);

    public static readonly IReadOnlyDictionary<int, string> ItemChars = new Dictionary<int, string>
    {
        [33] = "potion",    // '!'
        [63] = "scroll",    // '?'
        [36] = "gold",      // '$'
        [42] = "gem",       // '*'
        [41] = "weapon",    // ')'
        [91] = "armor",     // '['
        [47] = "wand",      // '/'
        [61] = "ring",      // '='
        [34] = "amulet",    // '"'
        [37] = "food",      // '%'
        [40] = "tool",      // '('
        [43] = "spellbook", // '+'
        [96] = "rock",      // '`'
        [48] = "ball",      // '0'
        [95] = "chain",     // '_'
    };

    private static Godot.Collections.Dictionary? _gdItemChars;

    /// <summary>
    /// GDScript-compatible getter for ITEM_CHARS.
    /// </summary>
    public static Godot.Collections.Dictionary item_chars()
    {
        if (_gdItemChars == null)
        {
            _gdItemChars = new Godot.Collections.Dictionary();
            foreach (var kv in ItemChars)
                _gdItemChars[kv.Key] = kv.Value;
        }
        return _gdItemChars;
    }

    public static ArrayMesh Build(string kind) => kind switch
    {
        "potion" => Potion(),
        "scroll" => Scroll(),
        "gold" => Gold(),
        "gem" => Gem(),
        "weapon" => Weapon(),
        "armor" => Armor(),
        "wand" => Wand(),
        "ring" => Ring(),
        "amulet" => Amulet(),
        "food" => Food(),
        "tool" => Tool(),
        "spellbook" => Spellbook(),
        "rock" => Rock(),
        "ball" => Ball(),
        "chain" => Chain(),
        _ => new ArrayMesh(),
    };

    public static ArrayMesh build(string kind) => Build(kind);

    public static ArrayMesh Potion()
    {
        var st = new SurfaceTool();
        st.Begin(Mesh.PrimitiveType.Triangles);
        const int sides = 16;
        // Round-bellied flask: tinted liquid fills the belly, clear glass above the liquid line.
        Color Liquid(float shade) => new(1.0f, shade, 0.25f, 0.6f);
        Color Glass(float shade) => new(0.0f, shade, 0.25f, 0.95f);
        LathePoint[] profile =
        {
            new(0.000f, 0.050f, Liquid(0.70f)),
            new(0.018f, 0.105f, Liquid(0.80f)),
            new(0.055f, 0.150f, Liquid(0.92f)),
            new(0.110f, 0.168f, Liquid(1.00f)),
            new(0.165f, 0.155f, Liquid(1.00f)),
            new(0.195f, 0.135f, Liquid(0.95f)),
            new(0.230f, 0.100f, Glass(1.0f)),
            new(0.262f, 0.060f, Glass(1.0f)),
            new(0.290f, 0.042f, Glass(1.0f)),
            new(0.350f, 0.040f, Glass(1.0f)),
            new(0.362f, 0.056f, Glass(1.0f)),
            new(0.384f, 0.056f, Glass(1.0f)),
            new(0.392f, 0.044f, Glass(1.0f)),
        };
        AddLathe(st, profile, sides, true, true);
        var cCork = new Color(0.0f, 0.95f, 0.0f, 0.06f);
        LathePoint[] cork =
        {
            new(0.380f, 0.040f, cCork),
            new(0.430f, 0.046f, cCork),
            new(0.448f, 0.040f, new Color(0.0f, 1.0f, 0.0f, 0.06f)),
        };
        AddLathe(st, cork, 10, false, true);
        return st.Commit();
    }

    public static ArrayMesh potion() => Potion();

    public static ArrayMesh Scroll()
    {
        var st = new SurfaceTool();
        st.Begin(Mesh.PrimitiveType.Triangles);
        // A parchment roll lying on its side with a length of it unrolled across the floor,
        // inked with lines of glyphs, tied with a ribbon (item colour) and a red wax seal.
        var cPaper = new Color(0.08f, 1.00f, 0.5f, 0.06f);
        var cPaperEnd = new Color(0.08f, 0.62f, 0.5f, 0.06f);
        var cInk = new Color(0.0f, 0.30f, 0.0f, 0.10f);
        var cRibbon = new Color(1.0f, 0.95f, 0.5f, 0.35f);
        var cWax = new Color(0.0f, 0.95f, 0.38f, 0.55f);
        var cKnob = new Color(0.0f, 0.80f, 0.0f, 0.30f);
        const float rollR = 0.062f;
        const float halfW = 0.165f;
        const float rollZ = -0.10f;
        var rollXf = new Transform3D(Basis.FromEuler(new Vector3(0.0f, 0.0f, Mathf.Pi * 0.5f)), new Vector3(0.0f, rollR, rollZ));
        AddLatheXf(st, new LathePoint[]
        {
            new(-halfW, rollR * 0.92f, cPaperEnd),
            new(-halfW + 0.006f, rollR, cPaper),
            new(-0.030f, rollR, cPaper),
            new(-0.028f, rollR + 0.007f, cRibbon),
            new(0.028f, rollR + 0.007f, cRibbon),
            new(0.030f, rollR, cPaper),
            new(halfW - 0.006f, rollR, cPaper),
            new(halfW, rollR * 0.92f, cPaperEnd),
        }, 14, true, true, rollXf);
        AddLatheXf(st, new LathePoint[]
        {
            new(-halfW - 0.045f, 0.012f, cKnob),
            new(-halfW - 0.035f, 0.024f, cKnob),
            new(-halfW - 0.012f, 0.018f, cKnob),
            new(-halfW + 0.004f, 0.014f, cKnob),
        }, 8, true, false, rollXf);
        AddLatheXf(st, new LathePoint[]
        {
            new(halfW - 0.004f, 0.014f, cKnob),
            new(halfW + 0.012f, 0.018f, cKnob),
            new(halfW + 0.035f, 0.024f, cKnob),
            new(halfW + 0.045f, 0.012f, cKnob),
        }, 8, false, true, rollXf);

        // The unrolled sheet leaves the roll's underside and lies forward, its far edge curling up.
        const int segs = 7;
        const float sheetLen = 0.27f;
        const float thick = 0.006f;
        float SheetY(float t) => thick + 0.002f * Mathf.Sin(t * 9.0f) + 0.035f * Mathf.Pow(Mathf.Max(0.0f, t - 0.72f) / 0.28f, 2.0f);
        float SheetW(float t) => halfW - 0.004f - 0.006f * Mathf.Sin(t * 5.0f + 0.7f);
        for (int i = 0; i < segs; i++)
        {
            float t0 = (float)i / segs, t1 = (float)(i + 1) / segs;
            float z0 = rollZ + t0 * sheetLen, z1 = rollZ + t1 * sheetLen;
            float y0 = SheetY(t0), y1 = SheetY(t1);
            float w0 = SheetW(t0), w1 = SheetW(t1);
            var a = new Vector3(-w0, y0, z0); var b = new Vector3(w0, y0, z0);
            var c = new Vector3(w1, y1, z1); var d = new Vector3(-w1, y1, z1);
            var up = (new Vector3(0, y1 - y0, z1 - z0)).Cross(Vector3.Right).Normalized();
            if (up.Y < 0) up = -up;
            AddQuad(st, a, b, c, d, up, cPaper);
            var down = new Vector3(0, -thick, 0);
            AddQuad(st, a + down, b + down, c + down, d + down, -up, cPaperEnd);
            AddQuad(st, b + down, b, c, c + down, Vector3.Right, cPaperEnd);
            AddQuad(st, a + down, a, d, d + down, Vector3.Left, cPaperEnd);
            if (i == segs - 1)
                AddQuad(st, d + down, c + down, c, d, new Vector3(0, -0.2f, 1), cPaperEnd);
        }
        // Lines of ink glyphs: short dashes of uneven length.
        for (int line = 0; line < 4; line++)
        {
            float t = 0.22f + line * 0.14f;
            float z = rollZ + t * sheetLen;
            float y = SheetY(t) + 0.0015f;
            float x = -0.13f;
            float end = line == 3 ? 0.05f : 0.13f; // the last line stops short
            int k = 0;
            while (x < end - 0.01f)
            {
                float len = 0.018f + 0.03f * Hash(line * 31 + k * 7);
                float x1 = Mathf.Min(x + len, end);
                AddQuad(st, new Vector3(x, y, z - 0.006f), new Vector3(x1, y, z - 0.006f),
                        new Vector3(x1, y, z + 0.006f), new Vector3(x, y, z + 0.006f), Vector3.Up, cInk);
                x = x1 + 0.012f;
                k++;
            }
        }
        // Wax seal on the ribbon, facing the viewer.
        var sealXf = new Transform3D(Basis.FromEuler(new Vector3(Mathf.Pi * 0.5f - 0.35f, 0.0f, 0.0f)), new Vector3(0.0f, rollR * 0.95f, rollZ + rollR * 0.95f));
        AddLatheXf(st, new LathePoint[]
        {
            new(-0.006f, 0.034f, cWax),
            new(0.006f, 0.040f, cWax),
            new(0.014f, 0.032f, cWax),
            new(0.016f, 0.018f, new Color(0.0f, 0.70f, 0.38f, 0.55f)),
        }, 10, false, true, sealXf);
        return GroundMesh(st.Commit());
    }

    private static float Hash(int n)
    {
        uint h = (uint)n * 2654435761u;
        h ^= h >> 15;
        h *= 2246822519u;
        h ^= h >> 13;
        return (h & 0xFFFF) / 65535.0f;
    }

    public static ArrayMesh scroll() => Scroll();

    public static ArrayMesh Gold()
    {
        var st = new SurfaceTool();
        st.Begin(Mesh.PrimitiveType.Triangles);
        var cTop = new Color(1.0f, 1.0f, 1.0f, 0.95f);
        var cSide = new Color(1.0f, 0.82f, 1.0f, 0.95f);
        (Vector3 Pos, Vector3 Rot, float R, float H)[] coins =
        {
            (new Vector3(-0.06f, 0.00f, 0.02f), new Vector3(0.0f, 0.1f, 0.0f), 0.105f, 0.032f),
            (new Vector3(-0.05f, 0.032f, 0.01f), new Vector3(0.0f, 0.5f, 0.0f), 0.100f, 0.032f),
            (new Vector3(-0.06f, 0.064f, 0.02f), new Vector3(0.0f, 0.9f, 0.0f), 0.095f, 0.032f),
            (new Vector3(0.08f, 0.00f, -0.04f), new Vector3(0.0f, 0.3f, 0.0f), 0.102f, 0.032f),
            (new Vector3(0.07f, 0.032f, -0.03f), new Vector3(0.0f, 0.7f, 0.0f), 0.096f, 0.032f),
            (new Vector3(0.03f, 0.068f, 0.06f), new Vector3(0.45f, 0.2f, -0.35f), 0.098f, 0.030f),
            (new Vector3(-0.01f, 0.098f, -0.02f), new Vector3(-0.32f, 0.4f, 0.25f), 0.095f, 0.030f),
        };
        foreach (var coin in coins)
        {
            var xf = new Transform3D(Basis.FromEuler(coin.Rot), coin.Pos);
            AddLatheXf(st, new LathePoint[]
            {
                new(0.0f, coin.R, cSide),
                new(coin.H, coin.R, cTop),
            }, 16, true, true, xf);
        }
        return GroundMesh(st.Commit());
    }

    public static ArrayMesh gold() => Gold();

    public static ArrayMesh Gem()
    {
        var st = new SurfaceTool();
        st.Begin(Mesh.PrimitiveType.Triangles);
        var xf = new Transform3D(Basis.FromEuler(new Vector3(0.18f, 0.3f, -0.14f)), Vector3.Zero);
        LathePoint[] profile =
        {
            new(0.00f, 0.045f, new Color(1.0f, 0.65f, 1.0f, 0.90f)),
            new(0.14f, 0.135f, new Color(1.0f, 0.95f, 1.0f, 0.92f)),
            new(0.24f, 0.120f, new Color(1.0f, 1.00f, 1.0f, 0.95f)),
            new(0.33f, 0.040f, new Color(1.0f, 1.00f, 1.0f, 0.95f)),
        };
        AddLatheXf(st, profile, 8, true, true, xf, smooth: false);
        return GroundMesh(st.Commit());
    }

    public static ArrayMesh gem() => Gem();

    public static ArrayMesh Weapon()
    {
        var st = new SurfaceTool();
        st.Begin(Mesh.PrimitiveType.Triangles);
        var xf = new Transform3D(Basis.FromEuler(new Vector3(-0.55f, 0.45f, -0.52f)), Vector3.Zero);
        var cBlade = new Color(0.85f, 1.0f, 1.0f, 0.92f);
        var cBladeEdge = new Color(0.85f, 0.85f, 1.0f, 0.92f);
        var cGuard = new Color(0.45f, 0.90f, 0.0f, 0.78f);
        var cGrip = new Color(0.0f, 0.75f, 0.0f, 0.10f);

        AddLatheXf(st, new LathePoint[]
        {
            new(-0.22f, 0.032f, cGuard),
            new(-0.19f, 0.036f, cGuard),
            new(-0.18f, 0.022f, cGrip),
            new(-0.07f, 0.024f, cGrip),
        }, 10, true, true, xf);

        AddBoxXf(st, -0.12f, 0.12f, -0.07f, -0.035f, -0.028f, 0.028f, cGuard, xf);

        Vector3[] b0 =
        {
            new(-0.044f, -0.035f, 0.0f),
            new(0.0f, -0.035f, 0.020f),
            new(0.044f, -0.035f, 0.0f),
            new(0.0f, -0.035f, -0.020f),
        };
        Vector3[] b1 =
        {
            new(-0.036f, 0.24f, 0.0f),
            new(0.0f, 0.24f, 0.016f),
            new(0.036f, 0.24f, 0.0f),
            new(0.0f, 0.24f, -0.016f),
        };
        var tip = xf * new Vector3(0.0f, 0.35f, 0.0f);
        for (int k = 0; k < 4; k++)
        {
            int kn = (k + 1) % 4;
            var p0 = xf * b0[k];
            var p1 = xf * b0[kn];
            var q0 = xf * b1[k];
            var q1 = xf * b1[kn];
            var outHint = xf.Basis * (b0[k] + b0[kn]).Normalized();
            var col = k % 2 == 0 ? cBlade : cBladeEdge;
            AddQuad(st, p0, p1, q1, q0, outHint, col);
            AddTri(st, q0, q1, tip, outHint + xf.Basis * Vector3.Up * 0.4f, col);
        }
        return GroundMesh(st.Commit());
    }

    public static ArrayMesh weapon() => Weapon();

    public static ArrayMesh Armor()
    {
        var st = new SurfaceTool();
        st.Begin(Mesh.PrimitiveType.Triangles);
        var xf = new Transform3D(Basis.FromEuler(new Vector3(-0.34f, 0.28f, 0.0f)), Vector3.Zero);
        var cBody = new Color(1.0f, 0.95f, 1.0f, 0.72f);
        var cSide = new Color(1.0f, 0.75f, 1.0f, 0.72f);
        var cBoss = new Color(0.45f, 1.0f, 1.0f, 0.92f);

        Vector2[] outline =
        {
            new(0.0f, -0.19f),
            new(0.11f, -0.10f),
            new(0.15f, 0.04f),
            new(0.14f, 0.17f),
            new(-0.14f, 0.17f),
            new(-0.15f, 0.04f),
            new(-0.11f, -0.10f),
        };
        const float zf = 0.042f;
        const float zb = -0.038f;
        var fc = xf * new Vector3(0.0f, 0.02f, zf + 0.028f);
        var bc = xf * new Vector3(0.0f, 0.02f, zb);
        var nFront = xf.Basis * new Vector3(0, 0, 1);
        var nBack = xf.Basis * new Vector3(0, 0, -1);
        int nPts = outline.Length;
        for (int k = 0; k < nPts; k++)
        {
            int kn = (k + 1) % nPts;
            var a = outline[k];
            var b = outline[kn];
            var af = xf * new Vector3(a.X, a.Y, zf);
            var bf = xf * new Vector3(b.X, b.Y, zf);
            var ab = xf * new Vector3(a.X, a.Y, zb);
            var bb = xf * new Vector3(b.X, b.Y, zb);
            AddTri(st, af, bf, fc, nFront, cBody);
            AddTri(st, bb, ab, bc, nBack, cSide);
            var edgeOut = xf.Basis * new Vector3((a.X + b.X) * 0.5f, (a.Y + b.Y) * 0.5f, 0.0f).Normalized();
            AddQuad(st, ab, bb, bf, af, edgeOut, cSide);
        }

        var bossXf = xf * new Transform3D(Basis.FromEuler(new Vector3(Mathf.Pi * 0.5f, 0.0f, 0.0f)), new Vector3(0.0f, 0.02f, zf + 0.02f));
        AddLatheXf(st, new LathePoint[]
        {
            new(0.00f, 0.055f, cBoss),
            new(0.032f, 0.022f, cBoss),
        }, 12, false, true, bossXf);
        return GroundMesh(st.Commit());
    }

    public static ArrayMesh armor() => Armor();

    public static ArrayMesh Wand()
    {
        var st = new SurfaceTool();
        st.Begin(Mesh.PrimitiveType.Triangles);
        var xf = new Transform3D(Basis.FromEuler(new Vector3(-0.50f, 0.42f, -0.58f)), Vector3.Zero);
        var cShaft = new Color(0.85f, 0.88f, 0.0f, 0.48f);
        var cCollar = new Color(0.40f, 0.95f, 1.0f, 0.88f);
        var cTip = new Color(1.0f, 1.00f, 1.0f, 0.95f);
        AddLatheXf(st, new LathePoint[]
        {
            new(-0.24f, 0.026f, cCollar),
            new(-0.21f, 0.032f, cCollar),
            new(-0.19f, 0.024f, cShaft),
            new(-0.08f, 0.025f, cShaft),
            new(-0.07f, 0.032f, cCollar),
            new(-0.04f, 0.032f, cCollar),
            new(-0.03f, 0.023f, cShaft),
            new(0.16f, 0.018f, cShaft),
            new(0.18f, 0.028f, cCollar),
            new(0.20f, 0.024f, cCollar),
        }, 10, true, true, xf);
        AddLatheXf(st, new LathePoint[]
        {
            new(0.195f, 0.022f, cTip),
            new(0.245f, 0.052f, cTip),
            new(0.305f, 0.014f, cTip),
        }, 8, false, true, xf, smooth: false);
        return GroundMesh(st.Commit());
    }

    public static ArrayMesh wand() => Wand();

    public static ArrayMesh Ring()
    {
        var st = new SurfaceTool();
        st.Begin(Mesh.PrimitiveType.Triangles);
        var xf = new Transform3D(Basis.FromEuler(new Vector3(-0.52f, 0.35f, 0.08f)), Vector3.Zero);
        var cBand = new Color(0.82f, 0.94f, 1.0f, 0.92f);
        var cBezel = new Color(0.45f, 0.96f, 1.0f, 0.90f);
        var cGem = new Color(1.0f, 1.00f, 1.0f, 0.95f);
        AddOvalTorusXf(st, 0.125f, 0.125f, 0.034f, 20, 8, cBand, xf);
        var gemXf = xf * new Transform3D(Basis.Identity, new Vector3(0.0f, 0.145f, 0.0f));
        AddLatheXf(st, new LathePoint[]
        {
            new(-0.015f, 0.042f, cBezel),
            new(0.018f, 0.056f, cBezel),
            new(0.048f, 0.054f, cGem),
            new(0.082f, 0.024f, cGem),
        }, 8, true, true, gemXf, smooth: false);
        return GroundMesh(st.Commit());
    }

    public static ArrayMesh ring() => Ring();

    public static ArrayMesh Amulet()
    {
        var st = new SurfaceTool();
        st.Begin(Mesh.PrimitiveType.Triangles);
        var xf = new Transform3D(Basis.FromEuler(new Vector3(-0.62f, 0.25f, 0.0f)), Vector3.Zero);
        var cMedallion = new Color(0.90f, 0.92f, 1.0f, 0.88f);
        var cBoss = new Color(1.0f, 1.00f, 1.0f, 0.95f);
        var cChain = new Color(0.55f, 0.90f, 1.0f, 0.85f);
        var diskXf = xf * new Transform3D(Basis.FromEuler(new Vector3(Mathf.Pi * 0.5f, 0.0f, 0.0f)), new Vector3(0.0f, -0.06f, 0.0f));
        AddLatheXf(st, new LathePoint[]
        {
            new(-0.022f, 0.105f, cMedallion),
            new(0.000f, 0.128f, cMedallion),
            new(0.022f, 0.105f, cMedallion),
            new(0.042f, 0.058f, cBoss),
            new(0.056f, 0.022f, cBoss),
        }, 16, true, true, diskXf);
        var chainXf = xf * new Transform3D(Basis.FromEuler(new Vector3(0.18f, 0.0f, 0.0f)), new Vector3(0.0f, 0.11f, -0.02f));
        AddOvalTorusXf(st, 0.105f, 0.125f, 0.015f, 18, 6, cChain, chainXf);
        return GroundMesh(st.Commit());
    }

    public static ArrayMesh amulet() => Amulet();

    public static ArrayMesh Food()
    {
        var st = new SurfaceTool();
        st.Begin(Mesh.PrimitiveType.Triangles);
        var xf = new Transform3D(Basis.FromEuler(new Vector3(0.0f, 0.30f, 0.0f)), Vector3.Zero);
        var cBoard = new Color(0.0f, 0.78f, 0.0f, 0.10f);
        var cLoaf = new Color(1.0f, 0.90f, 0.0f, 0.18f);
        var cCrust = new Color(0.85f, 1.00f, 0.0f, 0.22f);
        var cFruit = new Color(1.0f, 0.96f, 0.0f, 0.35f);
        AddLatheXf(st, new LathePoint[]
        {
            new(0.00f, 0.165f, cBoard),
            new(0.030f, 0.185f, cBoard),
        }, 14, true, true, xf);
        var loafXf = xf * new Transform3D(Basis.Identity.Scaled(new Vector3(1.25f, 1.0f, 0.85f)), new Vector3(-0.02f, 0.028f, -0.01f));
        AddLatheXf(st, new LathePoint[]
        {
            new(0.00f, 0.105f, cLoaf),
            new(0.045f, 0.125f, cLoaf),
            new(0.095f, 0.105f, cCrust),
            new(0.130f, 0.058f, cCrust),
        }, 14, false, true, loafXf);
        var fruitXf = xf * new Transform3D(Basis.Identity, new Vector3(0.095f, 0.028f, 0.075f));
        AddLatheXf(st, new LathePoint[]
        {
            new(0.00f, 0.036f, cFruit),
            new(0.035f, 0.058f, cFruit),
            new(0.075f, 0.052f, cFruit),
            new(0.100f, 0.022f, cFruit),
        }, 12, false, true, fruitXf);
        return GroundMesh(st.Commit());
    }

    public static ArrayMesh food() => Food();

    public static ArrayMesh Tool()
    {
        var st = new SurfaceTool();
        st.Begin(Mesh.PrimitiveType.Triangles);
        var xf = new Transform3D(Basis.FromEuler(new Vector3(0.0f, 0.28f, 0.0f)), Vector3.Zero);
        var cBody = new Color(0.90f, 0.88f, 0.0f, 0.25f);
        var cBand = new Color(0.25f, 0.92f, 1.0f, 0.85f);
        var cLock = new Color(0.45f, 1.00f, 1.0f, 0.92f);
        AddBoxXf(st, -0.17f, 0.17f, 0.00f, 0.15f, -0.12f, 0.12f, cBody, xf);
        AddBoxXf(st, -0.175f, 0.175f, 0.15f, 0.205f, -0.125f, 0.125f, cBody, xf);
        AddBoxXf(st, -0.17f, 0.17f, 0.205f, 0.250f, -0.090f, 0.090f, cBody, xf);
        float[] bandXs = { -0.11f, 0.11f };
        foreach (float bx in bandXs)
            AddBoxXf(st, bx - 0.022f, bx + 0.022f, 0.00f, 0.256f, -0.132f, 0.132f, cBand, xf);
        AddBoxXf(st, -0.035f, 0.035f, 0.10f, 0.18f, 0.120f, 0.145f, cLock, xf);
        return GroundMesh(st.Commit());
    }

    public static ArrayMesh tool() => Tool();

    public static ArrayMesh Spellbook()
    {
        var st = new SurfaceTool();
        st.Begin(Mesh.PrimitiveType.Triangles);
        var xf = new Transform3D(Basis.FromEuler(new Vector3(-0.22f, 0.35f, 0.06f)), Vector3.Zero);
        var cCover = new Color(1.0f, 0.92f, 0.0f, 0.32f);
        var cSpine = new Color(1.0f, 0.78f, 0.0f, 0.32f);
        var cPages = new Color(0.10f, 0.96f, 0.5f, 0.08f);
        var cClasp = new Color(0.40f, 1.00f, 1.0f, 0.88f);
        AddBoxXf(st, -0.14f, 0.14f, 0.00f, 0.024f, -0.18f, 0.18f, cCover, xf);
        AddBoxXf(st, -0.12f, 0.125f, 0.024f, 0.098f, -0.162f, 0.162f, cPages, xf);
        AddBoxXf(st, -0.14f, 0.14f, 0.098f, 0.122f, -0.18f, 0.18f, cCover, xf);
        AddBoxXf(st, -0.158f, -0.12f, 0.00f, 0.122f, -0.182f, 0.182f, cSpine, xf);
        AddBoxXf(st, -0.045f, 0.055f, 0.122f, 0.138f, -0.055f, 0.055f, cClasp, xf);
        AddBoxXf(st, 0.125f, 0.152f, 0.028f, 0.096f, -0.10f, -0.055f, cClasp, xf);
        AddBoxXf(st, 0.125f, 0.152f, 0.028f, 0.096f, 0.055f, 0.10f, cClasp, xf);
        return GroundMesh(st.Commit());
    }

    public static ArrayMesh spellbook() => Spellbook();

    public static ArrayMesh Rock()
    {
        var st = new SurfaceTool();
        st.Begin(Mesh.PrimitiveType.Triangles);
        const int sides = 8;
        LathePoint[] ringDefs =
        {
            new(0.00f, 0.21f, new Color(0.85f, 0.68f, 1.0f, 0.12f)),
            new(0.12f, 0.28f, new Color(0.85f, 0.82f, 1.0f, 0.12f)),
            new(0.27f, 0.27f, new Color(0.85f, 0.94f, 1.0f, 0.12f)),
            new(0.39f, 0.18f, new Color(0.85f, 1.00f, 1.0f, 0.12f)),
            new(0.45f, 0.08f, new Color(0.85f, 0.96f, 1.0f, 0.12f)),
        };
        var rings = new Vector3[ringDefs.Length][];
        for (int ri = 0; ri < ringDefs.Length; ri++)
        {
            float y = ringDefs[ri].Y;
            float r = ringDefs[ri].Radius;
            var ring = new Vector3[sides];
            for (int s = 0; s < sides; s++)
            {
                float ang = Mathf.Tau * s / sides + ri * 0.28f;
                float wob = 1.0f + 0.12f * Mathf.Sin(ang * 3.0f + ri * 1.7f) + 0.06f * Mathf.Cos(ang * 2.0f - ri * 2.3f);
                float dy = ri == 0 ? 0.0f : 0.018f * Mathf.Sin(ang * 2.0f + ri * 2.1f);
                ring[s] = new Vector3(Mathf.Cos(ang) * r * wob, y + dy, Mathf.Sin(ang) * r * wob * 0.92f);
            }
            rings[ri] = ring;
        }
        for (int ri = 0; ri < rings.Length - 1; ri++)
        {
            var col = ringDefs[ri + 1].Color;
            float midY = (ringDefs[ri].Y + ringDefs[ri + 1].Y) * 0.5f;
            for (int s = 0; s < sides; s++)
            {
                int sn = (s + 1) % sides;
                var p0 = rings[ri][s];
                var p1 = rings[ri][sn];
                var q0 = rings[ri + 1][s];
                var q1 = rings[ri + 1][sn];
                var mid = (p0 + p1 + q0 + q1) * 0.25f;
                AddQuad(st, p0, p1, q1, q0, mid - new Vector3(0.0f, midY, 0.0f), col);
            }
        }
        var botC = Vector3.Zero;
        var topC = new Vector3(0.0f, 0.47f, 0.0f);
        int last = rings.Length - 1;
        for (int s = 0; s < sides; s++)
        {
            int sn = (s + 1) % sides;
            AddTri(st, rings[0][sn], rings[0][s], botC, Vector3.Down, ringDefs[0].Color);
            AddTri(st, rings[last][s], rings[last][sn], topC, Vector3.Up, ringDefs[last].Color);
        }
        return GroundMesh(st.Commit());
    }

    public static ArrayMesh rock() => Rock();

    public static ArrayMesh Ball()
    {
        var st = new SurfaceTool();
        st.Begin(Mesh.PrimitiveType.Triangles);
        var cIron = new Color(0.85f, 0.88f, 1.0f, 0.80f);
        var cDark = new Color(0.85f, 0.72f, 1.0f, 0.80f);
        var cRing = new Color(0.68f, 0.96f, 1.0f, 0.88f);
        AddLathe(st, new LathePoint[]
        {
            new(0.00f, 0.075f, cDark),
            new(0.05f, 0.135f, cDark),
            new(0.14f, 0.160f, cIron),
            new(0.23f, 0.138f, cIron),
            new(0.29f, 0.078f, cIron),
            new(0.32f, 0.036f, cRing),
        }, 16, true, true);
        var shackleXf = new Transform3D(Basis.FromEuler(new Vector3(0.0f, 0.35f, 0.0f)), new Vector3(0.0f, 0.365f, 0.0f));
        AddOvalTorusXf(st, 0.056f, 0.056f, 0.017f, 14, 6, cRing, shackleXf);
        return GroundMesh(st.Commit());
    }

    public static ArrayMesh ball() => Ball();

    public static ArrayMesh Chain()
    {
        var st = new SurfaceTool();
        st.Begin(Mesh.PrimitiveType.Triangles);
        var cA = new Color(0.85f, 0.92f, 1.0f, 0.86f);
        var cB = new Color(0.85f, 0.80f, 1.0f, 0.86f);
        var xf0 = new Transform3D(Basis.FromEuler(new Vector3(Mathf.Pi * 0.5f + 0.12f, 0.25f, 0.0f)), new Vector3(-0.11f, 0.03f, 0.02f));
        AddOvalTorusXf(st, 0.095f, 0.052f, 0.021f, 16, 6, cA, xf0);
        var xf1 = new Transform3D(Basis.FromEuler(new Vector3(0.32f, -0.15f, 0.10f)), new Vector3(0.00f, 0.07f, 0.00f));
        AddOvalTorusXf(st, 0.095f, 0.052f, 0.021f, 16, 6, cB, xf1);
        var xf2 = new Transform3D(Basis.FromEuler(new Vector3(Mathf.Pi * 0.5f - 0.18f, -0.35f, 0.0f)), new Vector3(0.11f, 0.03f, -0.02f));
        AddOvalTorusXf(st, 0.095f, 0.052f, 0.021f, 16, 6, cA, xf2);
        return GroundMesh(st.Commit());
    }

    public static ArrayMesh chain() => Chain();

    private static void AddLathe(SurfaceTool st, LathePoint[] profile, int sides,
        bool capBottom, bool capTop) =>
        AddLatheXf(st, profile, sides, capBottom, capTop, Transform3D.Identity);

    private static void AddLatheXf(SurfaceTool st, LathePoint[] profile, int sides,
        bool capBottom, bool capTop, Transform3D xf, bool smooth = true)
    {
        var rings = new Vector3[profile.Length][];
        for (int i = 0; i < profile.Length; i++)
        {
            float y = profile[i].Y;
            float r = profile[i].Radius;
            var ring = new Vector3[sides];
            for (int s = 0; s < sides; s++)
            {
                float ang = Mathf.Tau * s / sides;
                ring[s] = xf * new Vector3(Mathf.Cos(ang) * r, y, Mathf.Sin(ang) * r);
            }
            rings[i] = ring;
        }

        // Smooth shading: each ring's normal averages the slopes of the segments either side of it,
        // unless they meet at a crease (> ~45°), where each segment keeps its own.
        var segN = new Vector2[profile.Length - 1]; // (radial, up) per segment
        for (int i = 0; i < segN.Length; i++)
        {
            float dr = profile[i + 1].Radius - profile[i].Radius;
            float dy = profile[i + 1].Y - profile[i].Y;
            segN[i] = new Vector2(dy, -dr).Normalized();
        }
        Vector2 RingN(int ring, int seg)
        {
            var own = segN[seg];
            int other = ring == seg ? seg - 1 : seg + 1;
            if (other < 0 || other >= segN.Length || own.Dot(segN[other]) < 0.7f)
                return own;
            return (own + segN[other]).Normalized();
        }
        for (int ri = 0; ri < rings.Length - 1; ri++)
        {
            var col = profile[ri + 1].Color;
            var n0 = RingN(ri, ri);
            var n1 = RingN(ri + 1, ri);
            if (segN[ri] == Vector2.Zero)
                continue;
            if (!smooth)
            {
                var axis = (xf * new Vector3(0.0f, profile[ri].Y, 0.0f) + xf * new Vector3(0.0f, profile[ri + 1].Y, 0.0f)) * 0.5f;
                for (int s = 0; s < sides; s++)
                {
                    int sn = (s + 1) % sides;
                    var mid = (rings[ri][s] + rings[ri][sn] + rings[ri + 1][s] + rings[ri + 1][sn]) * 0.25f;
                    AddQuad(st, rings[ri][s], rings[ri][sn], rings[ri + 1][sn], rings[ri + 1][s], mid - axis, col);
                }
                continue;
            }
            for (int s = 0; s < sides; s++)
            {
                int sn = (s + 1) % sides;
                Vector3 N(Vector2 n, int k)
                {
                    float ang = Mathf.Tau * k / sides;
                    return (xf.Basis * new Vector3(Mathf.Cos(ang) * n.X, n.Y, Mathf.Sin(ang) * n.X)).Normalized();
                }
                AddSmoothQuad(st, rings[ri][s], rings[ri][sn], rings[ri + 1][sn], rings[ri + 1][s],
                    N(n0, s), N(n0, sn), N(n1, sn), N(n1, s), col);
            }
        }

        if (capBottom && rings.Length > 0)
        {
            var center = xf * new Vector3(0.0f, profile[0].Y, 0.0f);
            var down = xf.Basis * Vector3.Down;
            var col0 = profile[0].Color;
            for (int s = 0; s < sides; s++)
            {
                int sn = (s + 1) % sides;
                AddTri(st, rings[0][sn], rings[0][s], center, down, col0);
            }
        }

        if (capTop && rings.Length > 0)
        {
            int last = rings.Length - 1;
            var center = xf * new Vector3(0.0f, profile[last].Y, 0.0f);
            var up = xf.Basis * Vector3.Up;
            var col1 = profile[last].Color;
            for (int s = 0; s < sides; s++)
            {
                int sn = (s + 1) % sides;
                AddTri(st, rings[last][s], rings[last][sn], center, up, col1);
            }
        }
    }

    private static void AddOvalTorusXf(SurfaceTool st, float rx, float ry, float minorR,
        int majorSegs, int minorSegs, Color col, Transform3D xf)
    {
        var rings = new Vector3[majorSegs][];
        var centers = new Vector3[majorSegs];
        var zDir = new Vector3(0.0f, 0.0f, 1.0f);
        for (int i = 0; i < majorSegs; i++)
        {
            float u = Mathf.Tau * i / majorSegs;
            float cu = Mathf.Cos(u);
            float su = Mathf.Sin(u);
            var center = new Vector3(rx * cu, ry * su, 0.0f);
            var tangent = new Vector3(-rx * su, ry * cu, 0.0f).Normalized();
            var outDir = new Vector3(tangent.Y, -tangent.X, 0.0f).Normalized();
            centers[i] = xf * center;
            var ring = new Vector3[minorSegs];
            for (int j = 0; j < minorSegs; j++)
            {
                float v = Mathf.Tau * j / minorSegs;
                var pt = center + (outDir * Mathf.Cos(v) + zDir * Mathf.Sin(v)) * minorR;
                ring[j] = xf * pt;
            }
            rings[i] = ring;
        }
        for (int i = 0; i < majorSegs; i++)
        {
            int inx = (i + 1) % majorSegs;
            for (int j = 0; j < minorSegs; j++)
            {
                int jnx = (j + 1) % minorSegs;
                Vector3 N(int a, int b) => (rings[a][b] - centers[a]).Normalized();
                AddSmoothQuad(st, rings[i][j], rings[inx][j], rings[inx][jnx], rings[i][jnx],
                    N(i, j), N(inx, j), N(inx, jnx), N(i, jnx), col);
            }
        }
    }

    private static void AddBoxXf(SurfaceTool st, float x0, float x1, float y0, float y1,
        float z0, float z1, Color col, Transform3D xf)
    {
        Vector3 P(float x, float y, float z) => xf * new Vector3(x, y, z);
        AddQuad(st, P(x0, y0, z1), P(x1, y0, z1), P(x1, y1, z1), P(x0, y1, z1), xf.Basis * new Vector3(0, 0, 1), col);
        AddQuad(st, P(x1, y0, z0), P(x0, y0, z0), P(x0, y1, z0), P(x1, y1, z0), xf.Basis * new Vector3(0, 0, -1), col);
        AddQuad(st, P(x1, y0, z1), P(x1, y0, z0), P(x1, y1, z0), P(x1, y1, z1), xf.Basis * new Vector3(1, 0, 0), col);
        AddQuad(st, P(x0, y0, z0), P(x0, y0, z1), P(x0, y1, z1), P(x0, y1, z0), xf.Basis * new Vector3(-1, 0, 0), col);
        AddQuad(st, P(x0, y1, z1), P(x1, y1, z1), P(x1, y1, z0), P(x0, y1, z0), xf.Basis * new Vector3(0, 1, 0), col);
        AddQuad(st, P(x0, y0, z0), P(x1, y0, z0), P(x1, y0, z1), P(x0, y0, z1), xf.Basis * new Vector3(0, -1, 0), col);
    }

    private static ArrayMesh GroundMesh(ArrayMesh mesh)
    {
        var aabb = mesh.GetAabb();
        if (Mathf.Abs(aabb.Position.Y) < 1e-5f)
            return mesh;
        var arrays = mesh.SurfaceGetArrays(0);
        var verts = arrays[(int)Mesh.ArrayType.Vertex].AsVector3Array();
        float dy = -aabb.Position.Y;
        for (int i = 0; i < verts.Length; i++)
        {
            var v = verts[i];
            v.Y += dy;
            verts[i] = v;
        }
        arrays[(int)Mesh.ArrayType.Vertex] = verts;
        var outMesh = new ArrayMesh();
        outMesh.AddSurfaceFromArrays(Mesh.PrimitiveType.Triangles, arrays);
        return outMesh;
    }

    private static void AddSmoothQuad(SurfaceTool st, Vector3 a, Vector3 b, Vector3 c, Vector3 d,
        Vector3 na, Vector3 nb, Vector3 nc, Vector3 nd, Color col)
    {
        var face = (c - a).Cross(b - a);
        var avg = na + nb + nc + nd;
        if (face.Dot(avg) < 0.0f)
        {
            (b, d) = (d, b);
            (nb, nd) = (nd, nb);
        }
        void V(Vector3 p, Vector3 n)
        {
            st.SetNormal(n);
            st.SetColor(col);
            st.AddVertex(p);
        }
        V(a, na); V(b, nb); V(c, nc);
        V(a, na); V(c, nc); V(d, nd);
    }

    private static void AddQuad(SurfaceTool st, Vector3 a, Vector3 b, Vector3 c, Vector3 d,
        Vector3 outHint, Color col)
    {
        AddTri(st, a, b, c, outHint, col);
        AddTri(st, a, c, d, outHint, col);
    }

    private static void AddTri(SurfaceTool st, Vector3 a, Vector3 b, Vector3 c,
        Vector3 outHint, Color col)
    {
        var n = (c - a).Cross(b - a);
        if (n.LengthSquared() < 1e-10f)
            return;
        if (n.Dot(outHint) < 0.0f)
        {
            (b, c) = (c, b);
            n = -n;
        }
        n = n.Normalized();
        st.SetNormal(n);
        st.SetColor(col);
        st.AddVertex(a);
        st.SetNormal(n);
        st.SetColor(col);
        st.AddVertex(b);
        st.SetNormal(n);
        st.SetColor(col);
        st.AddVertex(c);
    }
}
