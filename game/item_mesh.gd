class_name ItemMesh
extends RefCounted
## Procedural low-poly 3D meshes for NetHack floor items (pilot set).
## All meshes rest on y = 0.0 so they sit cleanly on dungeon flagstones.
##
## Vertex COLOR encodes material roles for the item shader:
##   r: tint weight (1.0 = NetHack item color, 0.0 = neutral secondary color)
##   g: cavity / facet shade (0.5..1.0)
##   b: neutral base selector (0.0 = cork/leather wood, 0.5 = parchment, 1.0 = steel)
##   a: gloss / metallic finish (0.0 = matte, 0.6 = glass, 0.95 = polished metal/gem)

const PILOT_CHARS := {
	33: "potion", # '!'
	63: "scroll", # '?'
	36: "gold",   # '$'
	42: "gem",    # '*'
	41: "weapon", # ')'
	91: "armor",  # '['
}


static func build(kind: String) -> ArrayMesh:
	match kind:
		"potion": return potion()
		"scroll": return scroll()
		"gold": return gold()
		"gem": return gem()
		"weapon": return weapon()
		"armor": return armor()
	return ArrayMesh.new()


## Faceted round-bottom alchemical flask with narrow neck, flared lip, and cork stopper.
static func potion() -> ArrayMesh:
	var st := SurfaceTool.new()
	st.begin(Mesh.PRIMITIVE_TRIANGLES)
	var sides := 8
	# Profile: [y, radius, Color(tint, shade, neutral, gloss)]
	var profile := [
		[0.00, 0.085, Color(1.0, 0.65, 1.0, 0.65)],
		[0.05, 0.145, Color(1.0, 0.85, 1.0, 0.65)],
		[0.14, 0.155, Color(1.0, 1.00, 1.0, 0.65)],
		[0.22, 0.115, Color(1.0, 0.95, 1.0, 0.65)],
		[0.27, 0.055, Color(1.0, 0.82, 1.0, 0.65)],
		[0.34, 0.055, Color(1.0, 0.92, 1.0, 0.65)],
		[0.36, 0.075, Color(0.85, 1.00, 1.0, 0.70)],
		[0.38, 0.068, Color(0.85, 0.90, 1.0, 0.70)],
	]
	_add_lathe(st, profile, sides, true, true)
	# Cork stopper protruding from the neck.
	var cork := [
		[0.37, 0.046, Color(0.0, 0.78, 0.0, 0.08)],
		[0.44, 0.054, Color(0.0, 0.98, 0.0, 0.08)],
	]
	_add_lathe(st, cork, sides, false, true)
	return st.commit()


## Rolled parchment scroll propped at an angle, with wooden end knobs and a tinted seal band.
static func scroll() -> ArrayMesh:
	var st := SurfaceTool.new()
	st.begin(Mesh.PRIMITIVE_TRIANGLES)
	var xf := Transform3D(Basis.from_euler(Vector3(0.42, 0.35, -1.08)), Vector3(0.0, 0.16, 0.0))
	var sides := 8
	var c_paper := Color(0.15, 0.96, 0.5, 0.08)
	var c_paper_dark := Color(0.15, 0.78, 0.5, 0.08)
	var c_band := Color(1.0, 1.0, 0.5, 0.45)
	var c_wood := Color(0.0, 0.85, 0.0, 0.15)
	# Main parchment roll along local Y (-0.19..0.19).
	var body := [
		[-0.19, 0.078, c_paper_dark],
		[-0.045, 0.080, c_paper],
		[-0.040, 0.088, c_band],
		[0.040, 0.088, c_band],
		[0.045, 0.080, c_paper],
		[0.19, 0.078, c_paper_dark],
	]
	_add_lathe_xf(st, body, sides, true, true, xf)
	# Wooden roller end-caps.
	_add_lathe_xf(st, [
		[-0.225, 0.036, c_wood],
		[-0.19, 0.044, c_wood],
	], sides, true, false, xf)
	_add_lathe_xf(st, [
		[0.19, 0.044, c_wood],
		[0.225, 0.036, c_wood],
	], sides, false, true, xf)
	return _ground_mesh(st.commit())


## Small pile of thick faceted coins: two short stacks and leaning coins.
static func gold() -> ArrayMesh:
	var st := SurfaceTool.new()
	st.begin(Mesh.PRIMITIVE_TRIANGLES)
	var c_top := Color(1.0, 1.0, 1.0, 0.95)
	var c_side := Color(1.0, 0.82, 1.0, 0.95)
	var coins := [
		[Vector3(-0.06, 0.00, 0.02), Vector3(0.0, 0.1, 0.0), 0.105, 0.032],
		[Vector3(-0.05, 0.032, 0.01), Vector3(0.0, 0.5, 0.0), 0.100, 0.032],
		[Vector3(-0.06, 0.064, 0.02), Vector3(0.0, 0.9, 0.0), 0.095, 0.032],
		[Vector3(0.08, 0.00, -0.04), Vector3(0.0, 0.3, 0.0), 0.102, 0.032],
		[Vector3(0.07, 0.032, -0.03), Vector3(0.0, 0.7, 0.0), 0.096, 0.032],
		[Vector3(0.03, 0.068, 0.06), Vector3(0.45, 0.2, -0.35), 0.098, 0.030],
		[Vector3(-0.01, 0.098, -0.02), Vector3(-0.32, 0.4, 0.25), 0.095, 0.030],
	]
	for coin in coins:
		var xf := Transform3D(Basis.from_euler(coin[1]), coin[0])
		var r: float = coin[2]
		var h: float = coin[3]
		_add_lathe_xf(st, [
			[0.0, r, c_side],
			[h, r, c_top],
		], 8, true, true, xf)
	return _ground_mesh(st.commit())


## Cut faceted crystal gem with bevelled crown and girdle.
static func gem() -> ArrayMesh:
	var st := SurfaceTool.new()
	st.begin(Mesh.PRIMITIVE_TRIANGLES)
	var xf := Transform3D(Basis.from_euler(Vector3(0.18, 0.3, -0.14)), Vector3.ZERO)
	var profile := [
		[0.00, 0.045, Color(1.0, 0.65, 1.0, 0.90)],
		[0.14, 0.135, Color(1.0, 0.95, 1.0, 0.92)],
		[0.24, 0.120, Color(1.0, 1.00, 1.0, 0.95)],
		[0.33, 0.040, Color(1.0, 1.00, 1.0, 0.95)],
	]
	_add_lathe_xf(st, profile, 8, true, true, xf)
	return _ground_mesh(st.commit())


## Propped faceted short sword: diamond-section blade, crossguard, grip, and pommel.
static func weapon() -> ArrayMesh:
	var st := SurfaceTool.new()
	st.begin(Mesh.PRIMITIVE_TRIANGLES)
	var xf := Transform3D(Basis.from_euler(Vector3(-0.55, 0.45, -0.52)), Vector3.ZERO)
	var c_blade := Color(0.85, 1.0, 1.0, 0.92)
	var c_blade_edge := Color(0.85, 0.85, 1.0, 0.92)
	var c_guard := Color(0.45, 0.90, 0.0, 0.78)
	var c_grip := Color(0.0, 0.75, 0.0, 0.10)

	# Pommel + grip along local Y (-0.22..-0.07).
	_add_lathe_xf(st, [
		[-0.22, 0.032, c_guard],
		[-0.19, 0.036, c_guard],
		[-0.18, 0.022, c_grip],
		[-0.07, 0.024, c_grip],
	], 6, true, true, xf)

	# Crossguard bar along local X (-0.12..0.12), Y (-0.07..-0.035).
	_add_box_xf(st, -0.12, 0.12, -0.07, -0.035, -0.028, 0.028, c_guard, xf)

	# Diamond cross-section blade tapering from y = -0.035 to tip at y = 0.34.
	var b0: Array[Vector3] = [
		Vector3(-0.044, -0.035, 0.0),
		Vector3(0.0, -0.035, 0.020),
		Vector3(0.044, -0.035, 0.0),
		Vector3(0.0, -0.035, -0.020),
	]
	var b1: Array[Vector3] = [
		Vector3(-0.036, 0.24, 0.0),
		Vector3(0.0, 0.24, 0.016),
		Vector3(0.036, 0.24, 0.0),
		Vector3(0.0, 0.24, -0.016),
	]
	var tip := xf * Vector3(0.0, 0.35, 0.0)
	for k in 4:
		var kn := (k + 1) % 4
		var p0 := xf * b0[k]
		var p1 := xf * b0[kn]
		var q0 := xf * b1[k]
		var q1 := xf * b1[kn]
		var out_hint := xf.basis * (b0[k] + b0[kn]).normalized()
		var col := c_blade if k % 2 == 0 else c_blade_edge
		_add_quad(st, p0, p1, q1, q0, out_hint, col)
		_add_tri(st, q0, q1, tip, out_hint + xf.basis * Vector3.UP * 0.4, col)
	return _ground_mesh(st.commit())


## Faceted heater shield / breastplate standing propped with a raised metallic rim and boss.
static func armor() -> ArrayMesh:
	var st := SurfaceTool.new()
	st.begin(Mesh.PRIMITIVE_TRIANGLES)
	var xf := Transform3D(Basis.from_euler(Vector3(-0.34, 0.28, 0.0)), Vector3.ZERO)
	var c_body := Color(1.0, 0.95, 1.0, 0.72)
	var c_side := Color(1.0, 0.75, 1.0, 0.72)
	var c_boss := Color(0.45, 1.0, 1.0, 0.92)

	# 7-vertex heater shield outline in local XY.
	var outline: Array[Vector2] = [
		Vector2(0.0, -0.19),
		Vector2(0.11, -0.10),
		Vector2(0.15, 0.04),
		Vector2(0.14, 0.17),
		Vector2(-0.14, 0.17),
		Vector2(-0.15, 0.04),
		Vector2(-0.11, -0.10),
	]
	var zf := 0.042
	var zb := -0.038
	var fc := xf * Vector3(0.0, 0.02, zf + 0.028)
	var bc := xf * Vector3(0.0, 0.02, zb)
	var n_front := xf.basis * Vector3(0, 0, 1)
	var n_back := xf.basis * Vector3(0, 0, -1)
	var n_pts := outline.size()
	for k in n_pts:
		var kn := (k + 1) % n_pts
		var a := outline[k]
		var b := outline[kn]
		var af := xf * Vector3(a.x, a.y, zf)
		var bf := xf * Vector3(b.x, b.y, zf)
		var ab := xf * Vector3(a.x, a.y, zb)
		var bb := xf * Vector3(b.x, b.y, zb)
		# Front faceted face (domed to center) and flat back.
		_add_tri(st, af, bf, fc, n_front, c_body)
		_add_tri(st, bb, ab, bc, n_back, c_side)
		# Rim thickness.
		var edge_out := xf.basis * Vector3((a.x + b.x) * 0.5, (a.y + b.y) * 0.5, 0.0).normalized()
		_add_quad(st, ab, bb, bf, af, edge_out, c_side)

	# Raised central shield boss.
	var boss_xf := xf * Transform3D(Basis.from_euler(Vector3(PI * 0.5, 0.0, 0.0)), Vector3(0.0, 0.02, zf + 0.02))
	_add_lathe_xf(st, [
		[0.00, 0.055, c_boss],
		[0.032, 0.022, c_boss],
	], 6, false, true, boss_xf)
	return _ground_mesh(st.commit())


static func _add_lathe(st: SurfaceTool, profile: Array, sides: int,
		cap_bottom: bool, cap_top: bool) -> void:
	_add_lathe_xf(st, profile, sides, cap_bottom, cap_top, Transform3D.IDENTITY)


static func _add_lathe_xf(st: SurfaceTool, profile: Array, sides: int,
		cap_bottom: bool, cap_top: bool, xf: Transform3D) -> void:
	var rings: Array[Array] = []
	for p in profile:
		var y: float = p[0]
		var r: float = p[1]
		var ring: Array[Vector3] = []
		for s in sides:
			var ang := TAU * float(s) / float(sides)
			ring.append(xf * Vector3(cos(ang) * r, y, sin(ang) * r))
		rings.append(ring)

	for ri in range(rings.size() - 1):
		var r0: Array = rings[ri]
		var r1: Array = rings[ri + 1]
		var col: Color = profile[ri + 1][2]
		var c0 := xf * Vector3(0.0, float(profile[ri][0]), 0.0)
		var c1 := xf * Vector3(0.0, float(profile[ri + 1][0]), 0.0)
		for s in sides:
			var sn := (s + 1) % sides
			var p0: Vector3 = r0[s]
			var p1: Vector3 = r0[sn]
			var q0: Vector3 = r1[s]
			var q1: Vector3 = r1[sn]
			var mid := (p0 + p1 + q0 + q1) * 0.25
			var axis := (c0 + c1) * 0.5
			_add_quad(st, p0, p1, q1, q0, mid - axis, col)

	if cap_bottom and rings.size() > 0:
		var y0: float = profile[0][0]
		var col0: Color = profile[0][2]
		var center := xf * Vector3(0.0, y0, 0.0)
		var down := xf.basis * Vector3.DOWN
		for s in sides:
			var sn := (s + 1) % sides
			_add_tri(st, rings[0][sn], rings[0][s], center, down, col0)

	if cap_top and rings.size() > 0:
		var last := rings.size() - 1
		var y1: float = profile[last][0]
		var col1: Color = profile[last][2]
		var center := xf * Vector3(0.0, y1, 0.0)
		var up := xf.basis * Vector3.UP
		for s in sides:
			var sn := (s + 1) % sides
			_add_tri(st, rings[last][s], rings[last][sn], center, up, col1)


static func _add_box_xf(st: SurfaceTool, x0: float, x1: float, y0: float, y1: float,
		z0: float, z1: float, col: Color, xf: Transform3D) -> void:
	var p := func(x: float, y: float, z: float) -> Vector3: return xf * Vector3(x, y, z)
	_add_quad(st, p.call(x0, y0, z1), p.call(x1, y0, z1), p.call(x1, y1, z1), p.call(x0, y1, z1), xf.basis * Vector3(0, 0, 1), col)
	_add_quad(st, p.call(x1, y0, z0), p.call(x0, y0, z0), p.call(x0, y1, z0), p.call(x1, y1, z0), xf.basis * Vector3(0, 0, -1), col)
	_add_quad(st, p.call(x1, y0, z1), p.call(x1, y0, z0), p.call(x1, y1, z0), p.call(x1, y1, z1), xf.basis * Vector3(1, 0, 0), col)
	_add_quad(st, p.call(x0, y0, z0), p.call(x0, y0, z1), p.call(x0, y1, z1), p.call(x0, y1, z0), xf.basis * Vector3(-1, 0, 0), col)
	_add_quad(st, p.call(x0, y1, z1), p.call(x1, y1, z1), p.call(x1, y1, z0), p.call(x0, y1, z0), xf.basis * Vector3(0, 1, 0), col)
	_add_quad(st, p.call(x0, y0, z0), p.call(x1, y0, z0), p.call(x1, y0, z1), p.call(x0, y0, z1), xf.basis * Vector3(0, -1, 0), col)


## Shifts a committed mesh vertically so its lowest vertex rests on y = 0.0.
static func _ground_mesh(mesh: ArrayMesh) -> ArrayMesh:
	var aabb := mesh.get_aabb()
	if absf(aabb.position.y) < 1e-5:
		return mesh
	var arrays := mesh.surface_get_arrays(0)
	var verts: PackedVector3Array = arrays[Mesh.ARRAY_VERTEX]
	var dy := -aabb.position.y
	for i in verts.size():
		verts[i].y += dy
	arrays[Mesh.ARRAY_VERTEX] = verts
	var out := ArrayMesh.new()
	out.add_surface_from_arrays(Mesh.PRIMITIVE_TRIANGLES, arrays)
	return out


static func _add_quad(st: SurfaceTool, a: Vector3, b: Vector3, c: Vector3, d: Vector3,
		out_hint: Vector3, col: Color) -> void:
	_add_tri(st, a, b, c, out_hint, col)
	_add_tri(st, a, c, d, out_hint, col)


static func _add_tri(st: SurfaceTool, a: Vector3, b: Vector3, c: Vector3,
		out_hint: Vector3, col: Color) -> void:
	var n := (c - a).cross(b - a)
	if n.length_squared() < 1e-10:
		return
	if n.dot(out_hint) < 0.0:
		var tmp := b
		b = c
		c = tmp
		n = -n
	n = n.normalized()
	st.set_normal(n)
	st.set_color(col)
	st.add_vertex(a)
	st.set_normal(n)
	st.set_color(col)
	st.add_vertex(b)
	st.set_normal(n)
	st.set_color(col)
	st.add_vertex(c)
