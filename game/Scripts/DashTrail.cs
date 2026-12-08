using Godot;

namespace NetHack3D;

/// <summary>
/// Glowing tapered light-streak effect for creatures jumping across multiple
/// tiles in a single turn. Builds a crossed double-ribbon mesh once and tweens
/// a light pulse from `from` to `to`, then frees itself.
/// </summary>
[GlobalClass]
public partial class DashTrail : RefCounted
{
    public const float Duration = 0.32f;
    public const float TrailY = 0.42f;
    public const float HalfWidth = 0.18f;
    public static readonly Color DefaultColor = new(1.0f, 0.86f, 0.52f);

    // GDScript-compatible constant getters
    public static float duration() => Duration;
    public static float trail_y() => TrailY;
    public static float half_width() => HalfWidth;
    public static Color default_color() => DefaultColor;

    private const string StreakShader = """
shader_type spatial;
render_mode unshaded, cull_disabled, blend_add, depth_draw_never;
uniform vec3 color : source_color = vec3(1.0, 0.86, 0.52);
uniform float progress = 0.0;

void fragment() {
	float across = 1.0 - abs(UV.x * 2.0 - 1.0);
	float core = pow(clamp(across, 0.0, 1.0), 2.2);
	float head = clamp(progress * 3.2, 0.0, 1.0);
	float tail = smoothstep(0.12, 1.0, progress);
	float along = smoothstep(tail, min(tail + 0.38, 1.0), UV.y)
		* (1.0 - smoothstep(max(head - 0.06, 0.0), head + 0.02, UV.y));
	float fade = 1.0 - smoothstep(0.55, 1.0, progress);
	float intensity = clamp(along * core * fade, 0.0, 1.0);
	ALBEDO = mix(color, vec3(1.0, 0.98, 0.9), core * 0.65) * 2.4;
	ALPHA = intensity;
}
""";

    private static ArrayMesh? _mesh;
    private static Shader? _shader;

    public static MeshInstance3D? Spawn(Node3D parent, Vector3 from, Vector3 to, Color color)
    {
        var delta = new Vector3(to.X - from.X, 0.0f, to.Z - from.Z);
        float dist = delta.Length();
        if (dist < 0.05f)
            return null;

        var mi = new MeshInstance3D
        {
            Mesh = GetMesh(),
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
        };
        var mat = new ShaderMaterial { Shader = GetShader() };
        mat.SetShaderParameter("color", color);
        mat.SetShaderParameter("progress", 0.0f);
        mi.MaterialOverride = mat;

        var fwd = delta / dist;
        var right = Vector3.Up.Cross(fwd).Normalized();
        var basis = new Basis(right, Vector3.Up, fwd * dist);
        mi.Transform = new Transform3D(basis, new Vector3(from.X, TrailY, from.Z));
        parent.AddChild(mi);

        var tw = mi.CreateTween();
        tw.TweenMethod(Callable.From<float>(p => mat.SetShaderParameter("progress", p)), 0.0f, 1.0f, Duration);
        tw.TweenCallback(Callable.From(mi.QueueFree));
        return mi;
    }

    public static MeshInstance3D? spawn(Node3D parent, Vector3 from, Vector3 to, Color color) =>
        Spawn(parent, from, to, color);

    public static Shader GetShader()
    {
        if (_shader == null)
        {
            _shader = new Shader { Code = StreakShader };
        }
        return _shader;
    }

    public static Shader get_shader() => GetShader();

    /// <summary>
    /// Unit-length (z in [0, 1]) crossed horizontal + vertical tapered ribbon.
    /// </summary>
    private static ArrayMesh GetMesh()
    {
        if (_mesh != null)
            return _mesh;

        var st = new SurfaceTool();
        st.Begin(Mesh.PrimitiveType.Triangles);
        float[] zs = { 0.0f, 0.85f, 1.0f };
        float[] ws = { HalfWidth * 0.25f, HalfWidth, HalfWidth * 0.1f };
        Vector3[] axes = { Vector3.Right, Vector3.Up };
        foreach (var axis in axes)
        {
            for (int i = 0; i < zs.Length - 1; i++)
            {
                float z0 = zs[i];
                float z1 = zs[i + 1];
                float w0 = ws[i];
                float w1 = ws[i + 1];
                var p00 = -axis * w0 + new Vector3(0, 0, z0);
                var p10 = axis * w0 + new Vector3(0, 0, z0);
                var p11 = axis * w1 + new Vector3(0, 0, z1);
                var p01 = -axis * w1 + new Vector3(0, 0, z1);
                Quad(st, p00, p10, p11, p01, z0, z1);
            }
        }
        _mesh = st.Commit();
        return _mesh;
    }

    private static void Quad(SurfaceTool st, Vector3 a, Vector3 b, Vector3 c, Vector3 d, float v0, float v1)
    {
        st.SetUV(new Vector2(0.0f, v0)); st.AddVertex(a);
        st.SetUV(new Vector2(1.0f, v0)); st.AddVertex(b);
        st.SetUV(new Vector2(1.0f, v1)); st.AddVertex(c);
        st.SetUV(new Vector2(0.0f, v0)); st.AddVertex(a);
        st.SetUV(new Vector2(1.0f, v1)); st.AddVertex(c);
        st.SetUV(new Vector2(0.0f, v1)); st.AddVertex(d);
    }
}
