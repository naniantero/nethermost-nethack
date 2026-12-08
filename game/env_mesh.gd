class_name EnvMesh
extends RefCounted
## Procedural 3D polygon meshes for non-wall dungeon geometry:
## bevelled flagstones (floor), planked iron-banded
## doors, stone staircases, iron bars, and carved stone features.
## Vertex COLOR encodes (surface_mask, cavity_ao, shade_or_iron, 1.0).


## 1x0.1x1 dungeon floor tile: dark mortar bed topped with 2x2 irregular,
## bevelled, chiseled flagstones (with occasional chipped corners).
static func floor() -> ArrayMesh:
	var st := SurfaceTool.new()
	st.begin(Mesh.PRIMITIVE_TRIANGLES)

	var bed_y0 := -0.05
	var bed_y1 := 0.032
	var mortar := Color(0.0, 0.32, 0.5, 1.0)
	_add_box(st, -0.5, 0.5, bed_y0, bed_y1, -0.5, 0.5, mortar, false)

	var sx := lerpf(-0.06, 0.06, _hash3(11, 23, 37))
	var sz := lerpf(-0.06, 0.06, _hash3(19, 41, 53))
	var xs := [-0.5, sx, 0.5]
	var zs := [-0.5, sz, 0.5]
	for iz in 2:
		for ix in 2:
			_add_flagstone(st, xs[ix], xs[ix + 1], zs[iz], zs[iz + 1], bed_y1,
				0.02, 0.032, 0.016, 0.026, ix * 2 + iz + 1)

	return st.commit()


## 1xheightx0.15 wooden door: 4 bevelled vertical planks with V-grooves,
## `bands` raised iron strap bands wrapping both faces, and 3D iron rivets.
## Vertex COLOR: r = plank_mask, g = cavity_ao, b = iron_mask (0 wood, 1 iron).
static func door(height: float, bands: int) -> ArrayMesh:
	var st := SurfaceTool.new()
	st.begin(Mesh.PRIMITIVE_TRIANGLES)

	var half_h := height * 0.5
	var core_d := 0.052
	var plank_d := 0.075
	var gap := 0.012
	var bv := 0.018

	# Solid inner dark core so grooves between planks have depth and no light leaks.
	var c_groove := Color(0.0, 0.35, 0.0, 1.0)
	_add_box(st, -0.5, 0.5, -half_h, half_h, -core_d, core_d, c_groove, false)

	# 4 vertical bevelled wooden planks.
	for i in 4:
		var x0 := -0.5 + i * 0.25 + gap
		var x1 := -0.5 + (i + 1) * 0.25 - gap
		var h0 := _hash3(71, i, bands)
		var pd := plank_d + lerpf(-0.006, 0.008, h0)
		var c_base := Color(1.0, 0.55, 0.0, 1.0)
		var c_face := Color(1.0, 1.0, 0.0, 1.0)
		# Front (+Z) and back (-Z) bevelled plank faces.
		for s: float in [-1.0, 1.0]:
			var n := Vector3(0, 0, s)
			var z0 := s * core_d
			var z1 := s * pd
			var fx0 := x0 + bv
			var fx1 := x1 - bv
			var fy0 := -half_h + bv
			var fy1 := half_h - bv
			var b_bl := Vector3(x0, -half_h, z0)
			var b_br := Vector3(x1, -half_h, z0)
			var b_tr := Vector3(x1, half_h, z0)
			var b_tl := Vector3(x0, half_h, z0)
			var f_bl := Vector3(fx0, fy0, z1)
			var f_br := Vector3(fx1, fy0, z1)
			var f_tr := Vector3(fx1, fy1, z1)
			var f_tl := Vector3(fx0, fy1, z1)
			_add_bevel(st, b_bl, b_br, f_br, f_bl, n - Vector3.UP, c_base, c_face)
			_add_bevel(st, b_tr, b_tl, f_tl, f_tr, n + Vector3.UP, c_base, c_face)
			_add_bevel(st, b_tl, b_bl, f_bl, f_tl, n - Vector3.RIGHT, c_base, c_face)
			_add_bevel(st, b_br, b_tr, f_tr, f_br, n + Vector3.RIGHT, c_base, c_face)
			_add_quad(st, f_bl, f_br, f_tr, f_tl, n, c_face)

	# Raised horizontal iron strap bands + 3D pyramidal rivets.
	var band_ys: Array[float] = []
	if bands == 1:
		band_ys.append(0.0)
	else:
		band_ys.append(-half_h + 0.3)
		band_ys.append(-half_h + 0.9)
	var c_iron := Color(1.0, 0.92, 1.0, 1.0)
	var c_iron_dark := Color(1.0, 0.55, 1.0, 1.0)
	for by in band_ys:
		var bh := 0.042
		var bd := plank_d + 0.018
		_add_box(st, -0.505, 0.505, by - bh, by + bh, -bd, bd, c_iron, false)
		# Rivets along each plank centre on both faces.
		for i in 4:
			var rx := -0.375 + i * 0.25
			for s: float in [-1.0, 1.0]:
				_add_pyramid(st, Vector3(rx, by, s * bd), Vector3(0, 0, s), 0.02, 0.018, c_iron_dark, c_iron)

	return st.commit()


## Ascending 4-step bevelled stone staircase (0.72x0.42x0.72, centred at origin).
static func stairs_up() -> ArrayMesh:
	var st := SurfaceTool.new()
	st.begin(Mesh.PRIMITIVE_TRIANGLES)
	var steps := 4
	var w := 0.72
	var h := 0.42
	var d := 0.72
	var step_h := h / float(steps)
	var step_d := d / float(steps)
	for i in steps:
		var y0 := -h * 0.5
		var y1 := y0 + (i + 1) * step_h
		var z0 := d * 0.5 - (i + 1) * step_d
		var z1 := d * 0.5 - i * step_d
		var ao := lerpf(0.75, 1.0, float(i) / float(steps - 1))
		var col := Color(1.0, ao, 1.0, 1.0)
		_add_bevel_box(st, -w * 0.5, w * 0.5, y0, y1, z0, z1, 0.018, col)
	return st.commit()


## Sunken stone stairwell curb with descending steps (0.78x0.12x0.78).
static func stairs_down() -> ArrayMesh:
	var st := SurfaceTool.new()
	st.begin(Mesh.PRIMITIVE_TRIANGLES)
	var outer := 0.39
	var inner := 0.27
	var rim := Color(1.0, 0.85, 1.0, 1.0)
	# Four bevelled stone curb blocks framing the pit.
	_add_bevel_box(st, -outer, outer, -0.02, 0.06, -outer, -inner, 0.018, rim)
	_add_bevel_box(st, -outer, outer, -0.02, 0.06, inner, outer, 0.018, rim)
	_add_bevel_box(st, -outer, -inner, -0.02, 0.06, -inner, inner, 0.018, rim)
	_add_bevel_box(st, inner, outer, -0.02, 0.06, -inner, inner, 0.018, rim)
	# Dark pit floor + 3 descending interior treads.
	_add_box(st, -inner, inner, -0.03, -0.01, -inner, inner, Color(0.0, 0.15, 0.0, 1.0), false)
	for i in 3:
		var t0 := -inner + i * ((inner * 2.0) / 3.0)
		var t1 := t0 + (inner * 2.0) / 3.0
		var ty := 0.035 - i * 0.016
		var ao := 0.55 - i * 0.15
		_add_box(st, -inner, inner, -0.02, ty, t0, t1, Color(1.0, ao, 1.0, 1.0), false)
	return st.commit()


## Iron portcullis / jail bars (0.12xheightx1.0).
static func bars(height: float) -> ArrayMesh:
	var st := SurfaceTool.new()
	st.begin(Mesh.PRIMITIVE_TRIANGLES)
	var half_h := height * 0.5
	var col := Color(1.0, 0.88, 1.0, 1.0)
	# Top and bottom horizontal crossbars.
	_add_box(st, -0.045, 0.045, half_h - 0.09, half_h - 0.02, -0.5, 0.5, col, true)
	_add_box(st, -0.045, 0.045, -half_h + 0.02, -half_h + 0.09, -0.5, 0.5, col, true)
	# 4 vertical iron bars.
	for i in 4:
		var z := -0.375 + i * 0.25
		_add_box(st, -0.032, 0.032, -half_h, half_h, z - 0.032, z + 0.032, col, false)
	return st.commit()


## Carved stepped stone altar / pedestal (0.6x0.54x0.6, centred at origin).
static func feature() -> ArrayMesh:
	var st := SurfaceTool.new()
	st.begin(Mesh.PRIMITIVE_TRIANGLES)
	_add_bevel_box(st, -0.30, 0.30, -0.27, -0.15, -0.30, 0.30, 0.02, Color(1.0, 0.78, 1.0, 1.0))
	_add_bevel_box(st, -0.22, 0.22, -0.15, 0.15, -0.22, 0.22, 0.02, Color(1.0, 0.9, 1.0, 1.0))
	_add_bevel_box(st, -0.29, 0.29, 0.15, 0.27, -0.29, 0.29, 0.022, Color(1.0, 1.0, 1.0, 1.0))
	return st.commit()


static func _add_flagstone(st: SurfaceTool, x0: float, x1: float, z0: float, z1: float,
		base_y: float, mortar: float, bevel: float, min_h: float, max_h: float, seed: int) -> void:
	var h0 := _hash3(seed, 17, 3)
	var h1 := _hash3(seed, 43, 19)
	var h2 := _hash3(seed, 79, 29)
	var h_chip := _hash3(seed, 113, 59)

	var bx0 := x0 + mortar
	var bx1 := x1 - mortar
	var bz0 := z0 + mortar
	var bz1 := z1 - mortar
	if bx1 - bx0 < 0.08 or bz1 - bz0 < 0.08:
		return

	var bv := minf(bevel, minf(bx1 - bx0, bz1 - bz0) * 0.28)
	var fx0 := bx0 + bv
	var fx1 := bx1 - bv
	var fz0 := bz0 + bv
	var fz1 := bz1 - bv

	var lift := lerpf(min_h, max_h, h0)
	var tx := lerpf(-0.005, 0.005, h1)
	var tz := lerpf(-0.005, 0.005, h2)

	var b00 := Vector3(bx0, base_y, bz0)
	var b10 := Vector3(bx1, base_y, bz0)
	var b11 := Vector3(bx1, base_y, bz1)
	var b01 := Vector3(bx0, base_y, bz1)

	var cx00 := fx0; var cz00 := fz0; var y00 := base_y + lift - tx - tz
	var cx10 := fx1; var cz10 := fz0; var y10 := base_y + lift + tx - tz
	var cx11 := fx1; var cz11 := fz1; var y11 := base_y + lift + tx + tz
	var cx01 := fx0; var cz01 := fz1; var y01 := base_y + lift - tx + tz

	var chip := -1
	if h_chip < 0.35:
		chip = int(h_chip * 100.0) % 4
		var dx := (fx1 - fx0) * 0.22
		var dz := (fz1 - fz0) * 0.22
		match chip:
			0: cx00 += dx; cz00 += dz; y00 = base_y + lift * 0.45
			1: cx10 -= dx; cz10 += dz; y10 = base_y + lift * 0.45
			2: cx11 -= dx; cz11 -= dz; y11 = base_y + lift * 0.45
			3: cx01 += dx; cz01 -= dz; y01 = base_y + lift * 0.45

	var f00 := Vector3(cx00, y00, cz00)
	var f10 := Vector3(cx10, y10, cz10)
	var f11 := Vector3(cx11, y11, cz11)
	var f01 := Vector3(cx01, y01, cz01)

	var ax := lerpf(fx0, fx1, lerpf(0.35, 0.65, h1))
	var az := lerpf(fz0, fz1, lerpf(0.35, 0.65, h2))
	var ay := base_y + lift + lerpf(0.003, 0.009, h0)
	var apex := Vector3(ax, ay, az)

	var shade := 0.82 + 0.36 * h0
	var id := _hash3(seed, 151, 71) # stone id for the shader's tint
	var c_base := Color(1.0, 0.55, shade, id)
	var c_face := Color(1.0, 1.0, shade, id)
	var c_chip := Color(1.0, 0.72, shade * 0.9, id)
	var cf00 := c_chip if chip == 0 else c_face
	var cf10 := c_chip if chip == 1 else c_face
	var cf11 := c_chip if chip == 2 else c_face
	var cf01 := c_chip if chip == 3 else c_face

	_add_bevel_cols(st, b00, b10, f10, f00, Vector3(0, 1, -1), c_base, c_base, cf10, cf00)
	_add_bevel_cols(st, b10, b11, f11, f10, Vector3(1, 1, 0), c_base, c_base, cf11, cf10)
	_add_bevel_cols(st, b11, b01, f01, f11, Vector3(0, 1, 1), c_base, c_base, cf01, cf11)
	_add_bevel_cols(st, b01, b00, f00, f01, Vector3(-1, 1, 0), c_base, c_base, cf00, cf01)

	_add_tri_cols(st, f00, f10, apex, Vector3.UP, cf00, cf10, c_face)
	_add_tri_cols(st, f10, f11, apex, Vector3.UP, cf10, cf11, c_face)
	_add_tri_cols(st, f11, f01, apex, Vector3.UP, cf11, cf01, c_face)
	_add_tri_cols(st, f01, f00, apex, Vector3.UP, cf01, cf00, c_face)


static func _add_bevel_box(st: SurfaceTool, x0: float, x1: float, y0: float, y1: float,
		z0: float, z1: float, bv: float, col: Color) -> void:
	var c_side := Color(col.r, col.g * 0.85, col.b, 1.0)
	var yt := y1 - bv
	# Lower vertical walls up to bevel line.
	_add_quad(st, Vector3(x0, y0, z1), Vector3(x1, y0, z1), Vector3(x1, yt, z1), Vector3(x0, yt, z1), Vector3(0, 0, 1), c_side)
	_add_quad(st, Vector3(x1, y0, z0), Vector3(x0, y0, z0), Vector3(x0, yt, z0), Vector3(x1, yt, z0), Vector3(0, 0, -1), c_side)
	_add_quad(st, Vector3(x1, y0, z1), Vector3(x1, y0, z0), Vector3(x1, yt, z0), Vector3(x1, yt, z1), Vector3(1, 0, 0), c_side)
	_add_quad(st, Vector3(x0, y0, z0), Vector3(x0, y0, z1), Vector3(x0, yt, z1), Vector3(x0, yt, z0), Vector3(-1, 0, 0), c_side)
	# Top bevelled cap.
	var fx0 := x0 + bv; var fx1 := x1 - bv
	var fz0 := z0 + bv; var fz1 := z1 - bv
	var b00 := Vector3(x0, yt, z0); var b10 := Vector3(x1, yt, z0)
	var b11 := Vector3(x1, yt, z1); var b01 := Vector3(x0, yt, z1)
	var f00 := Vector3(fx0, y1, fz0); var f10 := Vector3(fx1, y1, fz0)
	var f11 := Vector3(fx1, y1, fz1); var f01 := Vector3(fx0, y1, fz1)
	_add_bevel(st, b00, b10, f10, f00, Vector3(0, 1, -1), c_side, col)
	_add_bevel(st, b10, b11, f11, f10, Vector3(1, 1, 0), c_side, col)
	_add_bevel(st, b11, b01, f01, f11, Vector3(0, 1, 1), c_side, col)
	_add_bevel(st, b01, b00, f00, f01, Vector3(-1, 1, 0), c_side, col)
	_add_quad(st, f00, f10, f11, f01, Vector3.UP, col)


static func _add_box(st: SurfaceTool, x0: float, x1: float, y0: float, y1: float,
		z0: float, z1: float, col: Color, include_bottom: bool) -> void:
	_add_quad(st, Vector3(x0, y0, z1), Vector3(x1, y0, z1), Vector3(x1, y1, z1), Vector3(x0, y1, z1), Vector3(0, 0, 1), col)
	_add_quad(st, Vector3(x1, y0, z0), Vector3(x0, y0, z0), Vector3(x0, y1, z0), Vector3(x1, y1, z0), Vector3(0, 0, -1), col)
	_add_quad(st, Vector3(x1, y0, z1), Vector3(x1, y0, z0), Vector3(x1, y1, z0), Vector3(x1, y1, z1), Vector3(1, 0, 0), col)
	_add_quad(st, Vector3(x0, y0, z0), Vector3(x0, y0, z1), Vector3(x0, y1, z1), Vector3(x0, y1, z0), Vector3(-1, 0, 0), col)
	_add_quad(st, Vector3(x0, y1, z1), Vector3(x1, y1, z1), Vector3(x1, y1, z0), Vector3(x0, y1, z0), Vector3(0, 1, 0), col)
	if include_bottom:
		_add_quad(st, Vector3(x0, y0, z0), Vector3(x1, y0, z0), Vector3(x1, y0, z1), Vector3(x0, y0, z1), Vector3(0, -1, 0), col)


static func _add_pyramid(st: SurfaceTool, base_center: Vector3, n: Vector3,
		half_w: float, height: float, c_base: Color, c_tip: Color) -> void:
	var u := Vector3.RIGHT
	var v := Vector3.UP
	var p0 := base_center + (-u - v) * half_w
	var p1 := base_center + (u - v) * half_w
	var p2 := base_center + (u + v) * half_w
	var p3 := base_center + (-u + v) * half_w
	var tip := base_center + n * height
	_add_tri_cols(st, p0, p1, tip, n - v, c_base, c_base, c_tip)
	_add_tri_cols(st, p1, p2, tip, n + u, c_base, c_base, c_tip)
	_add_tri_cols(st, p2, p3, tip, n + v, c_base, c_base, c_tip)
	_add_tri_cols(st, p3, p0, tip, n - u, c_base, c_base, c_tip)


static func _add_bevel(st: SurfaceTool, b0: Vector3, b1: Vector3, f1: Vector3, f0: Vector3,
		out_hint: Vector3, c_base: Color, c_face: Color) -> void:
	_add_bevel_cols(st, b0, b1, f1, f0, out_hint, c_base, c_base, c_face, c_face)


static func _add_bevel_cols(st: SurfaceTool, b0: Vector3, b1: Vector3, f1: Vector3, f0: Vector3,
		out_hint: Vector3, cb0: Color, cb1: Color, cf1: Color, cf0: Color) -> void:
	_add_tri_cols(st, b0, b1, f1, out_hint, cb0, cb1, cf1)
	_add_tri_cols(st, b0, f1, f0, out_hint, cb0, cf1, cf0)


static func _add_quad(st: SurfaceTool, a: Vector3, b: Vector3, c: Vector3, d: Vector3,
		out_hint: Vector3, col: Color) -> void:
	_add_tri_cols(st, a, b, c, out_hint, col, col, col)
	_add_tri_cols(st, a, c, d, out_hint, col, col, col)


static func _add_tri_cols(st: SurfaceTool, a: Vector3, b: Vector3, c: Vector3,
		out_hint: Vector3, ca: Color, cb: Color, cc: Color) -> void:
	var n := (c - a).cross(b - a)
	if n.length_squared() < 1e-10:
		return
	if n.dot(out_hint) < 0.0:
		var tmp_v := b
		b = c
		c = tmp_v
		var tmp_c := cb
		cb = cc
		cc = tmp_c
		n = -n
	n = n.normalized()
	st.set_normal(n)
	st.set_color(ca)
	st.add_vertex(a)
	st.set_normal(n)
	st.set_color(cb)
	st.add_vertex(b)
	st.set_normal(n)
	st.set_color(cc)
	st.add_vertex(c)


static func _hash3(a: int, b: int, c: int) -> float:
	var h := posmod(a * 73856093 ^ b * 19349663 ^ c * 83492791, 10000)
	return float(h) / 10000.0
