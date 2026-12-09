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

    /// <summary>A sword lying on the floor: ball pommel, wrapped grip, curved crossguard, and a
    /// blade with bevelled edges and a fuller, tapering to its point.</summary>
    public static ArrayMesh Weapon()
    {
        var st = new SurfaceTool();
        st.Begin(Mesh.PrimitiveType.Triangles);
        // built along +x (the point), centre line at y 0; laid diagonally across the Tile
        var xf = new Transform3D(new Basis(Vector3.Up, 0.65f) * new Basis(Vector3.Back, -0.06f), Vector3.Zero);
        var alongX = xf * new Transform3D(new Basis(Vector3.Back, -Mathf.Pi * 0.5f), Vector3.Zero); // lathe +y -> +x
        var cSteel = new Color(0.35f, 1.0f, 1.0f, 0.95f);
        var cSteelDark = new Color(0.35f, 0.72f, 1.0f, 0.9f);
        var cEdge = new Color(0.15f, 1.0f, 1.0f, 0.98f);
        var cFuller = new Color(0.45f, 0.62f, 1.0f, 0.9f);
        var cGrip = new Color(0.0f, 0.62f, 0.0f, 0.08f);
        var cGuard = new Color(0.55f, 0.95f, 1.0f, 0.9f);

        // pommel and grip (a leather wrap: alternating ridges)
        var hilt = new List<LathePoint>
        {
            new(-0.335f, 0.0f, cGuard), new(-0.33f, 0.016f, cGuard), new(-0.315f, 0.028f, cGuard),
            new(-0.295f, 0.026f, cGuard), new(-0.282f, 0.014f, cGuard),
        };
        for (int k = 0; k <= 6; k++)
        {
            float x = -0.275f + k * 0.017f;
            hilt.Add(new LathePoint(x, k % 2 == 0 ? 0.017f : 0.0195f, new Color(0.0f, k % 2 == 0 ? 0.55f : 0.7f, 0.0f, 0.08f)));
        }
        hilt.Add(new LathePoint(-0.168f, 0.017f, cGrip));
        AddLatheXf(st, hilt.ToArray(), 10, false, false, alongX);
        // crossguard: along z, thick in the middle, curling slightly toward the blade at the ends
        var guard = new List<LathePoint>();
        float[] gz = { -0.12f, -0.115f, -0.10f, -0.06f, -0.02f, 0.0f, 0.02f, 0.06f, 0.10f, 0.115f, 0.12f };
        float[] gr = { 0.0f, 0.016f, 0.018f, 0.012f, 0.015f, 0.022f, 0.015f, 0.012f, 0.018f, 0.016f, 0.0f };
        for (int k = 0; k < gz.Length; k++)
            guard.Add(new LathePoint(gz[k], gr[k], k == 5 ? cGuard : cSteelDark));
        var alongZ = xf * new Transform3D(new Basis(Vector3.Right, Mathf.Pi * 0.5f), new Vector3(-0.158f, 0.0f, 0.0f));
        AddLatheXf(st, guard.ToArray(), 10, false, false, alongZ);
        AddBoxXf(st, -0.17f, -0.145f, -0.012f, 0.012f, -0.03f, 0.03f, cGuard, xf); // the guard's block round the tang

        // blade: stations along x; each a 6-point section (edge, bevel, fuller rim) mirrored top and bottom
        float[] sx = { -0.145f, -0.06f, 0.05f, 0.16f, 0.24f, 0.30f, 0.345f };
        float[] sw = { 0.030f, 0.029f, 0.027f, 0.024f, 0.019f, 0.010f, 0.0f };
        float[] sf = { 1.0f, 1.0f, 1.0f, 0.85f, 0.4f, 0.0f, 0.0f }; // fuller depth, gone toward the point
        const float thick = 0.007f;
        Vector3[] Section(int i, float side)
        {
            float w = sw[i], x = sx[i], f = sf[i];
            return new[]
            {
                xf * new Vector3(x, 0.0f, w),
                xf * new Vector3(x, side * thick * 0.75f, w * 0.55f),
                xf * new Vector3(x, side * thick * (1.0f - 0.45f * f), w * 0.18f),
                xf * new Vector3(x, side * thick * (1.0f - 0.45f * f), -w * 0.18f),
                xf * new Vector3(x, side * thick * 0.75f, -w * 0.55f),
                xf * new Vector3(x, 0.0f, -w),
            };
        }
        Color[] bands = { cEdge, cSteel, cFuller, cSteel, cEdge };
        foreach (float side in new[] { 1.0f, -1.0f })
        {
            var up = xf.Basis * new Vector3(0, side, 0);
            for (int i = 0; i < sx.Length - 1; i++)
            {
                var a = Section(i, side);
                var b = Section(i + 1, side);
                for (int k = 0; k < 5; k++)
                {
                    var mid = (a[k] + a[k + 1]) * 0.5f;
                    var outH = up + (mid - xf * new Vector3(sx[i], 0, 0)) * 4.0f;
                    AddQuad(st, a[k], a[k + 1], b[k + 1], b[k], outH, bands[k]);
                }
            }
        }
        return GroundMesh(st.Commit());
    }

    public static ArrayMesh weapon() => Weapon();

    /// <summary>A nasal helm sitting on the floor: a smooth dome over a riveted brow band, a
    /// nose guard and a knob on top.</summary>
    public static ArrayMesh Armor()
    {
        var st = new SurfaceTool();
        st.Begin(Mesh.PrimitiveType.Triangles);
        // tipped back on its crown, the open face and nose guard toward the camera
        var xf = new Transform3D(new Basis(Vector3.Up, 0.35f) * new Basis(Vector3.Right, -0.75f), Vector3.Zero);
        var cDome = new Color(1.0f, 1.0f, 1.0f, 0.88f);
        var cBand = new Color(0.55f, 0.85f, 1.0f, 0.92f);
        var cRivet = new Color(0.3f, 1.0f, 1.0f, 0.95f);
        var cInside = new Color(0.0f, 0.35f, 0.0f, 0.1f);
        AddLatheXf(st, new LathePoint[]
        {
            new(0.000f, 0.150f, cBand), new(0.008f, 0.158f, cBand), new(0.040f, 0.158f, cBand), new(0.048f, 0.150f, cBand),
            new(0.060f, 0.147f, cDome), new(0.105f, 0.140f, cDome), new(0.150f, 0.118f, cDome), new(0.188f, 0.084f, cDome),
            new(0.212f, 0.046f, cDome), new(0.222f, 0.016f, cDome), new(0.236f, 0.016f, cBand), new(0.246f, 0.0f, cBand),
        }, 22, false, false, xf);
        // a raised ridge over the crown, front to back
        for (int k = 0; k < 9; k++)
        {
            float a0 = Mathf.Pi * k / 9, a1 = Mathf.Pi * (k + 1) / 9;
            Vector3 R(float a, float w, float lift) => xf * new Vector3(w, 0.05f + Mathf.Sin(a) * (0.172f + lift), Mathf.Cos(a) * (0.150f + lift));
            AddQuad(st, R(a0, -0.012f, 0.004f), R(a0, 0.012f, 0.004f), R(a1, 0.012f, 0.004f), R(a1, -0.012f, 0.004f),
                xf.Basis * new Vector3(0, Mathf.Sin((a0 + a1) * 0.5f), Mathf.Cos((a0 + a1) * 0.5f)), cBand);
        }
        // the inside, seen past the rim: a dark lining a little in from the band
        AddLatheXf(st, new LathePoint[]
        {
            new(0.002f, 0.145f, cInside), new(0.10f, 0.135f, cInside), new(0.17f, 0.09f, cInside), new(0.20f, 0.0f, cInside),
        }, 16, false, false, xf);
        // nose guard down the front (+z), flaring at its foot
        AddBoxXf(st, -0.017f, 0.017f, -0.07f, 0.06f, 0.150f, 0.166f, cBand, xf);
        AddBoxXf(st, -0.024f, 0.024f, -0.085f, -0.065f, 0.148f, 0.168f, cBand, xf);
        // rivets round the brow band
        for (int k = 0; k < 8; k++)
        {
            float a = Mathf.Tau * (k + 0.5f) / 8;
            var at = new Vector3(Mathf.Cos(a) * 0.158f, 0.024f, Mathf.Sin(a) * 0.158f);
            var rx = xf * new Transform3D(new Basis(Vector3.Up.Cross(new Vector3(at.X, 0, at.Z).Normalized()).Normalized(), Mathf.Pi * 0.5f), at);
            AddLatheXf(st, new LathePoint[]
            {
                new(0.0f, 0.009f, cRivet), new(0.004f, 0.008f, cRivet), new(0.007f, 0.0f, cRivet),
            }, 5, false, false, rx, smooth: false);
        }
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

    /// <summary>A roast drumstick: a smooth, browned haunch of meat on a bone with a knuckle end.</summary>
    public static ArrayMesh Food()
    {
        var st = new SurfaceTool();
        st.Begin(Mesh.PrimitiveType.Triangles);
        // built along +x; lying on its side, diagonal across the Tile
        var xf = new Transform3D(new Basis(Vector3.Up, -0.5f), Vector3.Zero);
        var alongX = xf * new Transform3D(new Basis(Vector3.Back, -Mathf.Pi * 0.5f), new Vector3(-0.17f, 0.0f, 0.0f));
        Color Meat(float shade) => new(1.0f, shade, 0.0f, 0.3f);
        var cBone = new Color(0.0f, 1.0f, 0.5f, 0.15f);
        AddLatheXf(st, new LathePoint[]
        {
            new(0.000f, 0.000f, Meat(0.6f)), new(0.012f, 0.052f, Meat(0.75f)), new(0.040f, 0.088f, Meat(0.9f)),
            new(0.085f, 0.104f, Meat(1.0f)), new(0.135f, 0.100f, Meat(1.0f)), new(0.180f, 0.082f, Meat(0.95f)),
            new(0.215f, 0.058f, Meat(0.9f)), new(0.240f, 0.038f, Meat(0.8f)), new(0.255f, 0.030f, Meat(0.65f)),
            new(0.262f, 0.018f, Meat(0.55f)),
        }, 18, false, false, alongX);
        AddLatheXf(st, new LathePoint[]
        {
            new(0.250f, 0.017f, cBone), new(0.330f, 0.014f, cBone), new(0.345f, 0.017f, cBone),
        }, 10, false, false, alongX);
        // the knuckle: two knobs side by side at the bone's end
        foreach (float kz in new[] { -0.015f, 0.015f })
        {
            var kx = alongX * new Transform3D(Basis.Identity, new Vector3(0.0f, 0.352f, kz));
            AddLatheXf(st, new LathePoint[]
            {
                new(-0.022f, 0.0f, cBone), new(-0.016f, 0.016f, cBone), new(0.0f, 0.022f, cBone),
                new(0.016f, 0.016f, cBone), new(0.022f, 0.0f, cBone),
            }, 10, false, false, kx);
        }
        return GroundMesh(st.Commit());
    }

    public static ArrayMesh food() => Food();

    /// <summary>A wooden chest: planked body, a barrel lid, iron bands over both, corner brackets
    /// and a lock plate with a keyhole.</summary>
    public static ArrayMesh Tool()
    {
        var st = new SurfaceTool();
        st.Begin(Mesh.PrimitiveType.Triangles);
        var xf = new Transform3D(new Basis(Vector3.Up, 0.28f), Vector3.Zero);
        var cWood = new Color(0.9f, 0.9f, 0.0f, 0.18f);
        var cGroove = new Color(0.9f, 0.5f, 0.0f, 0.1f);
        var cIron = new Color(0.12f, 0.72f, 1.0f, 0.8f);
        var cHole = new Color(0.0f, 0.15f, 0.0f, 0.0f);
        const float hx = 0.17f, hz = 0.12f, bodyH = 0.15f, lidH = 0.075f;
        AddBoxXf(st, -hx, hx, 0.0f, bodyH, -hz, hz, cWood, xf);
        foreach (float gy in new[] { 0.05f, 0.10f }) // plank seams on the front and back
        {
            AddBoxXf(st, -hx + 0.005f, hx - 0.005f, gy - 0.004f, gy + 0.004f, hz, hz + 0.003f, cGroove, xf);
            AddBoxXf(st, -hx + 0.005f, hx - 0.005f, gy - 0.004f, gy + 0.004f, -hz - 0.003f, -hz, cGroove, xf);
        }
        AddBarrel(st, xf, -hx - 0.005f, hx + 0.005f, bodyH, hz + 0.005f, lidH, 10, cWood, false);
        foreach (float bx in new[] { -0.105f, 0.105f })
        {
            AddBarrel(st, xf, bx - 0.02f, bx + 0.02f, bodyH, hz + 0.012f, lidH + 0.007f, 10, cIron, true);
            AddBoxXf(st, bx - 0.02f, bx + 0.02f, 0.0f, bodyH, -hz - 0.007f, hz + 0.007f, cIron, xf);
        }
        foreach (float cx in new[] { -1.0f, 1.0f }) // corner brackets
            foreach (float cz in new[] { -1.0f, 1.0f })
                AddBoxXf(st, cx * hx - 0.018f, cx * hx + 0.018f, 0.0f, 0.05f, cz * hz - 0.018f, cz * hz + 0.018f, cIron, xf);
        AddBoxXf(st, -0.035f, 0.035f, 0.085f, 0.175f, hz, hz + 0.014f, cIron, xf);
        AddBoxXf(st, -0.007f, 0.007f, 0.11f, 0.14f, hz + 0.014f, hz + 0.017f, cHole, xf);
        return GroundMesh(st.Commit());
    }

    public static ArrayMesh tool() => Tool();

    /// <summary>A half-round lid along x from x0 to x1, sitting on y0: depth ±hz, height h. Banded ones skip their ends.</summary>
    private static void AddBarrel(SurfaceTool st, Transform3D xf, float x0, float x1, float y0, float hz, float h,
        int segs, Color col, bool band)
    {
        Vector3 P(float x, int k)
        {
            float a = Mathf.Pi * k / segs;
            return xf * new Vector3(x, y0 + Mathf.Sin(a) * h, Mathf.Cos(a) * hz);
        }
        Vector3 N(int k)
        {
            float a = Mathf.Pi * k / segs;
            return (xf.Basis * new Vector3(0, Mathf.Sin(a) / h, Mathf.Cos(a) / hz)).Normalized();
        }
        for (int k = 0; k < segs; k++)
            AddSmoothQuad(st, P(x0, k), P(x1, k), P(x1, k + 1), P(x0, k + 1), N(k), N(k), N(k + 1), N(k + 1), col);
        var cL = xf * new Vector3(x0, y0, 0);
        var cR = xf * new Vector3(x1, y0, 0);
        for (int k = 0; k < segs; k++)
        {
            AddTri(st, P(x0, k), P(x0, k + 1), cL, xf.Basis * Vector3.Left, col);
            AddTri(st, P(x1, k), P(x1, k + 1), cR, xf.Basis * Vector3.Right, col);
        }
        _ = band;
    }

    /// <summary>A spellbook lying flat: bevelled covers, a rounded ribbed spine, parchment pages,
    /// metal corners, an embossed star on the cover and a strap with a clasp.</summary>
    public static ArrayMesh Spellbook()
    {
        var st = new SurfaceTool();
        st.Begin(Mesh.PrimitiveType.Triangles);
        var xf = new Transform3D(new Basis(Vector3.Up, 0.35f), Vector3.Zero);
        var cCover = new Color(1.0f, 0.92f, 0.0f, 0.3f);
        var cCoverSide = new Color(1.0f, 0.7f, 0.0f, 0.3f);
        var cPages = new Color(0.0f, 0.95f, 0.5f, 0.05f);
        var cPageLine = new Color(0.0f, 0.7f, 0.5f, 0.05f);
        var cMetal = new Color(0.25f, 1.0f, 1.0f, 0.9f);
        var cStrap = new Color(0.0f, 0.5f, 0.0f, 0.1f);
        const float hx = 0.14f, hz = 0.18f, t = 0.022f, top = 0.12f;
        AddBoxXf(st, -hx, hx, 0.0f, t, -hz, hz, cCoverSide, xf);
        AddBoxXf(st, -hx + 0.004f, hx - 0.004f, t, t + 0.002f, -hz + 0.004f, hz - 0.004f, cCover, xf);
        AddBoxXf(st, -hx + 0.012f, hx - 0.01f, t, top - t, -hz + 0.012f, hz - 0.012f, cPages, xf);
        foreach (float py in new[] { 0.045f, 0.065f, 0.085f }) // page edges on the fore-edge and ends
        {
            AddBoxXf(st, hx - 0.012f, hx - 0.009f, py, py + 0.003f, -hz + 0.02f, hz - 0.02f, cPageLine, xf);
            AddBoxXf(st, -hx + 0.03f, hx - 0.02f, py, py + 0.003f, hz - 0.012f, hz - 0.009f, cPageLine, xf);
        }
        AddBoxXf(st, -hx, hx, top - t, top, -hz, hz, cCoverSide, xf);
        AddBoxXf(st, -hx + 0.004f, hx - 0.004f, top, top + 0.002f, -hz + 0.004f, hz - 0.004f, cCover, xf);
        // spine: a half-round along z on the -x side, with raised ribs
        // barrel axis x -> z, its rise y -> -x
        var spineXf = xf * new Transform3D(new Basis(new Vector3(0, 0, 1), new Vector3(-1, 0, 0), new Vector3(0, -1, 0)),
            new Vector3(-hx + 0.01f, top * 0.5f, 0.0f));
        AddBarrel(st, spineXf, -hz, hz, 0.0f, top * 0.5f, 0.03f, 8, cCoverSide, false);
        foreach (float rz in new[] { -0.09f, 0.0f, 0.09f })
            AddBoxXf(st, -hx - 0.03f, -hx + 0.004f, 0.015f, top - 0.015f, rz - 0.01f, rz + 0.01f, cCover, xf);
        // corners
        foreach (float cz in new[] { -1.0f, 1.0f })
        {
            float z0 = cz > 0 ? hz - 0.035f : -hz - 0.003f, z1 = cz > 0 ? hz + 0.003f : -hz + 0.035f;
            AddBoxXf(st, hx - 0.035f, hx + 0.003f, top - 0.004f, top + 0.006f, z0, z1, cMetal, xf);
        }
        // embossed four-point star
        var c = xf * new Vector3(0.01f, top + 0.002f, 0.0f);
        var up = xf.Basis * Vector3.Up;
        Vector3 S(float x, float z) => xf * new Vector3(0.01f + x, top + 0.002f, z);
        var apex = c + up * 0.014f;
        var pts = new[] { S(0.0f, 0.085f), S(0.018f, 0.018f), S(0.07f, 0.0f), S(0.018f, -0.018f), S(0.0f, -0.085f), S(-0.018f, -0.018f), S(-0.07f, 0.0f), S(-0.018f, 0.018f) };
        for (int k = 0; k < pts.Length; k++)
        {
            var a = pts[k];
            var b = pts[(k + 1) % pts.Length];
            AddTri(st, a, b, apex, up + ((a + b) * 0.5f - c) * 8.0f, k % 2 == 0 ? cMetal : new Color(0.25f, 0.75f, 1.0f, 0.9f));
        }
        // strap over the fore-edge and its clasp
        AddBoxXf(st, hx - 0.05f, hx + 0.008f, top, top + 0.005f, -0.022f, 0.022f, cStrap, xf);
        AddBoxXf(st, hx + 0.003f, hx + 0.01f, 0.01f, top + 0.005f, -0.022f, 0.022f, cStrap, xf);
        AddBoxXf(st, hx + 0.006f, hx + 0.016f, 0.045f, 0.08f, -0.028f, 0.028f, cMetal, xf);
        return GroundMesh(st.Commit());
    }

    public static ArrayMesh spellbook() => Spellbook();

    /// <summary>A boulder: a lumpy, faceted stone with a flattened base, and two pebbles beside it.</summary>
    public static ArrayMesh Rock()
    {
        var st = new SurfaceTool();
        st.Begin(Mesh.PrimitiveType.Triangles);
        st.SetSmoothGroup(uint.MaxValue); // flat facets: a hewn, chipped look
        int baseIdx = 0;
        AddLump(st, ref baseIdx, new Vector3(0.0f, 0.2f, 0.0f), new Vector3(0.27f, 0.20f, 0.24f), 10, 16, 3, 0.26f);
        AddLump(st, ref baseIdx, new Vector3(0.25f, 0.03f, 0.17f), new Vector3(0.05f, 0.035f, 0.045f), 4, 7, 11, 0.2f);
        AddLump(st, ref baseIdx, new Vector3(-0.22f, 0.025f, 0.22f), new Vector3(0.04f, 0.028f, 0.035f), 4, 6, 17, 0.2f);
        st.GenerateNormals();
        return GroundMesh(st.Commit());
    }

    public static ArrayMesh rock() => Rock();

    /// <summary>
    /// An indexed, noise-displaced ellipsoid (normals come from SurfaceTool.GenerateNormals);
    /// its underside is squashed flat at the centre's height minus radii.Y * 0.8.
    /// </summary>
    private static void AddLump(SurfaceTool st, ref int baseIdx, Vector3 c, Vector3 radii, int rings, int sides, int seed, float bump)
    {
        float floorY = c.Y - radii.Y * 0.8f;
        int count = 0;
        for (int i = 0; i <= rings; i++)
        {
            float v = Mathf.Pi * i / rings;
            for (int s = 0; s < sides; s++)
            {
                float u = Mathf.Tau * s / sides;
                var d = new Vector3(Mathf.Sin(v) * Mathf.Cos(u), Mathf.Cos(v), Mathf.Sin(v) * Mathf.Sin(u));
                float n = 0.0f;
                n += Mathf.Sin(d.X * 3.1f + seed) * Mathf.Cos(d.Z * 2.7f - seed * 0.7f) * 0.6f;
                n += Mathf.Sin(d.Y * 4.3f + d.X * 2.2f + seed * 1.3f) * 0.4f;
                n += Mathf.Sin(d.Z * 7.9f + d.Y * 6.1f + seed * 2.1f) * 0.2f;
                n += Mathf.Abs(Mathf.Sin(d.X * 11.0f - d.Z * 9.0f + seed)) * 0.18f - 0.1f; // ridges
                var p = c + d * radii * (1.0f + bump * n);
                if (p.Y < floorY) p.Y = floorY;
                float shade = Mathf.Clamp(0.6f + 0.35f * n + 0.1f * d.Y, 0.35f, 0.95f);
                // lichen: a few greener, matte patches on the upper side
                float lichen = Mathf.Sin(d.X * 9.0f + seed) * Mathf.Sin(d.Z * 8.0f - seed) > 0.55f && d.Y > 0.1f ? 1.0f : 0.0f;
                st.SetColor(new Color(0.85f - 0.4f * lichen, shade, 1.0f, 0.12f - 0.1f * lichen));
                st.AddVertex(p);
                count++;
            }
        }
        for (int i = 0; i < rings; i++)
            for (int s = 0; s < sides; s++)
            {
                int sn = (s + 1) % sides;
                int a = baseIdx + i * sides + s, b = baseIdx + i * sides + sn;
                int cc = baseIdx + (i + 1) * sides + sn, dd = baseIdx + (i + 1) * sides + s;
                if (i > 0) { st.AddIndex(a); st.AddIndex(cc); st.AddIndex(b); } // clockwise from outside
                if (i < rings - 1) { st.AddIndex(a); st.AddIndex(dd); st.AddIndex(cc); }
            }
        baseIdx += count;
    }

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
