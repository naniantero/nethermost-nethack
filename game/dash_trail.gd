class_name DashTrail
extends RefCounted
## Glowing tapered light-streak effect for creatures jumping across multiple
## tiles in a single turn. Builds a crossed double-ribbon mesh once and tweens
## a light pulse from `from` to `to`, then frees itself.

const DURATION := 0.32
const TRAIL_Y := 0.42
const HALF_WIDTH := 0.18
const DEFAULT_COLOR := Color(1.0, 0.86, 0.52)

const STREAK_SHADER := """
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
"""

static var _mesh: ArrayMesh
static var _shader: Shader


static func spawn(parent: Node3D, from: Vector3, to: Vector3,
		color := DEFAULT_COLOR) -> MeshInstance3D:
	var delta := Vector3(to.x - from.x, 0.0, to.z - from.z)
	var dist := delta.length()
	if dist < 0.05:
		return null
	var mi := MeshInstance3D.new()
	mi.mesh = _get_mesh()
	mi.cast_shadow = GeometryInstance3D.SHADOW_CASTING_SETTING_OFF
	var mat := ShaderMaterial.new()
	mat.shader = _get_shader()
	mat.set_shader_parameter("color", color)
	mat.set_shader_parameter("progress", 0.0)
	mi.material_override = mat
	var fwd := delta / dist
	var right := Vector3.UP.cross(fwd).normalized()
	var basis := Basis(right, Vector3.UP, fwd * dist)
	mi.transform = Transform3D(basis, Vector3(from.x, TRAIL_Y, from.z))
	parent.add_child(mi)
	var tw := mi.create_tween()
	tw.tween_method(func(p: float) -> void: mat.set_shader_parameter("progress", p),
		0.0, 1.0, DURATION)
	tw.tween_callback(mi.queue_free)
	return mi


static func _get_shader() -> Shader:
	if _shader == null:
		_shader = Shader.new()
		_shader.code = STREAK_SHADER
	return _shader


## Unit-length (z in [0, 1]) crossed horizontal + vertical tapered ribbon.
static func _get_mesh() -> ArrayMesh:
	if _mesh != null:
		return _mesh
	var st := SurfaceTool.new()
	st.begin(Mesh.PRIMITIVE_TRIANGLES)
	var zs := [0.0, 0.85, 1.0]
	var ws := [HALF_WIDTH * 0.25, HALF_WIDTH, HALF_WIDTH * 0.1]
	# Horizontal ribbon (reads clearly from top-down camera) + vertical ribbon.
	for axis: Vector3 in [Vector3.RIGHT, Vector3.UP]:
		for i in zs.size() - 1:
			var z0: float = zs[i]
			var z1: float = zs[i + 1]
			var w0: float = ws[i]
			var w1: float = ws[i + 1]
			var p00 := -axis * w0 + Vector3(0, 0, z0)
			var p10 := axis * w0 + Vector3(0, 0, z0)
			var p11 := axis * w1 + Vector3(0, 0, z1)
			var p01 := -axis * w1 + Vector3(0, 0, z1)
			_quad(st, p00, p10, p11, p01, z0, z1)
	_mesh = st.commit()
	return _mesh


static func _quad(st: SurfaceTool, a: Vector3, b: Vector3, c: Vector3, d: Vector3,
		v0: float, v1: float) -> void:
	st.set_uv(Vector2(0.0, v0)); st.add_vertex(a)
	st.set_uv(Vector2(1.0, v0)); st.add_vertex(b)
	st.set_uv(Vector2(1.0, v1)); st.add_vertex(c)
	st.set_uv(Vector2(0.0, v0)); st.add_vertex(a)
	st.set_uv(Vector2(1.0, v1)); st.add_vertex(c)
	st.set_uv(Vector2(0.0, v1)); st.add_vertex(d)
