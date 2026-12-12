using Godot;

namespace NetHack3D;

/// <summary>
/// Glowing tapered light-streak effect for creatures jumping across multiple
/// tiles in a single turn. Builds a shared ribbon mesh once and tweens
/// a light pulse from `from` to `to`, then frees itself.
/// </summary>
public static class DashTrail
{
    public const float Duration = 0.32f;
    public const float TrailY = 0.42f;
    private const float HalfWidth = 0.36f;
    private static readonly StringName ColorParameter = "color";
    private static readonly StringName ProgressParameter = "progress";
    public static readonly Color DefaultColor = new(1.0f, 0.86f, 0.52f);

    private const string StreakShader = """
shader_type spatial;
render_mode unshaded, cull_disabled, blend_add, depth_draw_never;
uniform vec3 color : source_color = vec3(1.0, 0.86, 0.52);
uniform float progress = 0.0;

void fragment() {
	float x = UV.x * 2.0 - 1.0;
	float y = UV.y;
	float head = 1.0 - exp2(-10.0 * min(progress / 0.375, 1.0));
	float tail = smoothstep(0.08, 1.0, progress);
	float wake = smoothstep(tail, tail + 0.16, y)
		* (1.0 - smoothstep(head - 0.055, head, y));
	float spread = sin(PI * y) * (1.0 - smoothstep(head - 0.32, head, y));
	float bend = spread * 0.17 * sin(7.0 * y - 2.0 * progress);
	float offset = x - bend;
	float core = exp2(-95.0 * offset * offset);
	float halo = exp2(-9.0 * offset * offset);
	float wisp_offset = offset - spread * (0.32 + 0.12 * sin(9.0 * y));
	float wisp = exp2(-145.0 * wisp_offset * wisp_offset) * spread;
	float fade = 1.0 - smoothstep(0.4, 1.0, progress);
	ALBEDO = mix(color, vec3(1.0, 0.98, 0.9), core * 0.72) * 2.4;
	ALPHA = wake * fade * (0.65 * core + 0.32 * halo + 0.4 * wisp);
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
        mat.SetShaderParameter(ColorParameter, color);
        mat.SetShaderParameter(ProgressParameter, 0.0f);
        mi.MaterialOverride = mat;

        var fwd = delta / dist;
        var right = Vector3.Up.Cross(fwd).Normalized();
        var basis = new Basis(right, Vector3.Up, fwd * dist);
        mi.Transform = new Transform3D(basis, new Vector3(from.X, TrailY, from.Z));
        parent.AddChild(mi);

        var tw = mi.CreateTween();
        tw.TweenMethod(Callable.From<float>(p => mat.SetShaderParameter(ProgressParameter, p)), 0.0f, 1.0f, Duration);
        tw.TweenCallback(Callable.From(mi.QueueFree));
        return mi;
    }

    /// <summary>The streak's one Shader; LevelView finds live trails by it.</summary>
    public static Shader GetShader() => _shader ??= new Shader { Code = StreakShader };

    /// <summary>
    /// Unit-length horizontal canvas for the shader's soft streaks.
    /// </summary>
    private static ArrayMesh GetMesh()
    {
        if (_mesh != null)
            return _mesh;

        var st = new SurfaceTool();
        st.Begin(Mesh.PrimitiveType.Triangles);
        var side = Vector3.Right * HalfWidth;
        Quad(st, -side, side, side + Vector3.Back, -side + Vector3.Back, 0, 1);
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
