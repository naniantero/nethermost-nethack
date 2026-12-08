class_name WallMesh
extends RefCounted
## Procedural 3D masonry mesh for wall tiles: a solid mortar core wrapped in
## bevelled, chiseled stone blocks on all four sides and coping stones on top.
## Vertex COLOR encodes (stone_mask, cavity_ao, shade, stone_id) for the block shader.

const CORE_HALF := 0.5
const MORTAR_HALF := 0.018
const BEVEL := 0.042
const SEAM_DEPTH := 0.048
const CAP_RECESS := 0.025


## Builds a 1xheightx1 wall mesh centred at the origin, with `courses` rows of
## running-bond stones on each side and 2x2 coping stones on top.
static func build(height: float, courses: int) -> ArrayMesh:
	var st := SurfaceTool.new()
	st.begin(Mesh.PRIMITIVE_TRIANGLES)

	var half_h := height * 0.5
	var core_top := half_h - CAP_RECESS
	_add_core(st, -half_h, core_top)

	# Four vertical sides: outward normal and horizontal tangent (right along face).
	var sides := [
		[Vector3(0, 0, 1), Vector3(1, 0, 0)],   # +Z (south)
		[Vector3(0, 0, -1), Vector3(-1, 0, 0)], # -Z (north)
		[Vector3(1, 0, 0), Vector3(0, 0, -1)],  # +X (east)
		[Vector3(-1, 0, 0), Vector3(0, 0, 1)],  # -X (west)
	]
	var row_h := (core_top - (-half_h)) / float(courses)
	for side_idx in sides.size():
		var n: Vector3 = sides[side_idx][0]
		var t: Vector3 = sides[side_idx][1]
		for row in courses:
			var y0 := -half_h + row * row_h
			var y1 := y0 + row_h
			if row % 2 == 0:
				# Two stones with varied split so bricks aren't uniform 50/50.
				var split := lerpf(-0.08, 0.08, _hash3(side_idx + 3, row, 91))
				_add_side_stone(st, n, t, -0.5, split, y0, y1, false, false, side_idx, row, 0)
				_add_side_stone(st, n, t, split, 0.5, y0, y1, false, false, side_idx, row, 1)
			else:
				# Running bond: half-stone, varied centre stone, half-stone.
				var s_l := -0.25 + lerpf(-0.05, 0.05, _hash3(side_idx + 7, row, 61))
				var s_r := 0.25 + lerpf(-0.05, 0.05, _hash3(side_idx + 11, row, 67))
				_add_side_stone(st, n, t, -0.5, s_l, y0, y1, true, false, side_idx, row, 0)
				_add_side_stone(st, n, t, s_l, s_r, y0, y1, false, false, side_idx, row, 1)
				_add_side_stone(st, n, t, s_r, 0.5, y0, y1, false, true, side_idx, row, 2)

	# Top cap: 2x2 irregular coping stones with varied heights, bevels, and chips.
	var cap_sx := lerpf(-0.06, 0.06, _hash3(211, courses, 1))
	var cap_sz := lerpf(-0.06, 0.06, _hash3(223, courses, 2))
	var xs := [-0.5, cap_sx, 0.5]
	var zs := [-0.5, cap_sz, 0.5]
	for iz in 2:
		for ix in 2:
			_add_cap_stone(st, xs[ix], xs[ix + 1], zs[iz], zs[iz + 1], core_top, ix, iz)

	return st.commit()


static func _add_core(st: SurfaceTool, y0: float, y1: float) -> void:
	var h := CORE_HALF
	var col := Color(0.0, 0.35, 0.5, 1.0) # mortar: mask=0, dark cavity AO
	# Four sides + top (bottom is on the floor and never seen).
	_add_quad(st, Vector3(-h, y0, h), Vector3(h, y0, h), Vector3(h, y1, h), Vector3(-h, y1, h), Vector3(0, 0, 1), col)
	_add_quad(st, Vector3(h, y0, -h), Vector3(-h, y0, -h), Vector3(-h, y1, -h), Vector3(h, y1, -h), Vector3(0, 0, -1), col)
	_add_quad(st, Vector3(h, y0, h), Vector3(h, y0, -h), Vector3(h, y1, -h), Vector3(h, y1, h), Vector3(1, 0, 0), col)
	_add_quad(st, Vector3(-h, y0, -h), Vector3(-h, y0, h), Vector3(-h, y1, h), Vector3(-h, y1, -h), Vector3(-1, 0, 0), col)
	_add_quad(st, Vector3(-h, y1, h), Vector3(h, y1, h), Vector3(h, y1, -h), Vector3(-h, y1, -h), Vector3(0, 1, 0), col)


## Adds one bevelled, chiseled stone block protruding from a vertical wall face.
## `flush_left` / `flush_right` keep the tile-boundary seam flush at SEAM_DEPTH
## so odd-row half-stones fuse cleanly with adjacent wall tiles.
static func _add_side_stone(st: SurfaceTool, n: Vector3, t: Vector3, u0: float, u1: float,
		y0: float, y1: float, flush_left: bool, flush_right: bool,
		side_idx: int, row: int, col_idx: int) -> void:
	var h0 := _hash3(side_idx, row, col_idx)
	var h1 := _hash3(side_idx + 17, row + 31, col_idx + 7)
	var h2 := _hash3(side_idx + 53, row + 11, col_idx + 29)
	var h3 := _hash3(side_idx + 89, row + 43, col_idx + 13)
	var h_chip := _hash3(side_idx + 101, row + 71, col_idx + 37)

	var bu0 := u0 if flush_left else u0 + MORTAR_HALF
	var bu1 := u1 if flush_right else u1 - MORTAR_HALF
	var jitter_y := 0.0 if (flush_left or flush_right) else lerpf(-0.005, 0.005, h3)
	var by0 := y0 + MORTAR_HALF + jitter_y
	var by1 := y1 - MORTAR_HALF + jitter_y

	var bv_l := 0.0 if flush_left else minf(BEVEL, (bu1 - bu0) * 0.28)
	var bv_r := 0.0 if flush_right else minf(BEVEL, (bu1 - bu0) * 0.28)
	var bv_y := minf(BEVEL * 0.85, (by1 - by0) * 0.28)

	var fu0 := bu0 + bv_l
	var fu1 := bu1 - bv_r
	var fy0 := by0 + bv_y
	var fy1 := by1 - bv_y

	# Protrusion depth per corner: slight tilt makes each stone reflect light differently.
	var base_d := SEAM_DEPTH if (flush_left or flush_right) else lerpf(0.03, 0.072, h0)
	var tilt_u := 0.0 if (flush_left or flush_right) else lerpf(-0.014, 0.014, h1)
	var tilt_y := lerpf(-0.012, 0.012, h2)

	var d_bl := SEAM_DEPTH if flush_left else maxf(0.02, base_d - tilt_u - tilt_y)
	var d_br := SEAM_DEPTH if flush_right else maxf(0.02, base_d + tilt_u - tilt_y)
	var d_tr := SEAM_DEPTH if flush_right else maxf(0.02, base_d + tilt_u + tilt_y)
	var d_tl := SEAM_DEPTH if flush_left else maxf(0.02, base_d - tilt_u + tilt_y)

	# Base corners on the mortar core (at CORE_HALF along n).
	var b_bl := _side_pt(n, t, bu0, by0, 0.0)
	var b_br := _side_pt(n, t, bu1, by0, 0.0)
	var b_tr := _side_pt(n, t, bu1, by1, 0.0)
	var b_tl := _side_pt(n, t, bu0, by1, 0.0)

	# Front face corners, with occasional chipped corner on non-seam corners.
	var cu_bl := fu0; var cy_bl := fy0
	var cu_br := fu1; var cy_br := fy0
	var cu_tr := fu1; var cy_tr := fy1
	var cu_tl := fu0; var cy_tl := fy1
	var chip_corner := -1
	if h_chip < 0.36 and not flush_left and not flush_right:
		chip_corner = int(h_chip * 100.0) % 4
		var du := (fu1 - fu0) * 0.22
		var dy := (fy1 - fy0) * 0.26
		match chip_corner:
			0: cu_bl += du; cy_bl += dy; d_bl *= 0.45
			1: cu_br -= du; cy_br += dy; d_br *= 0.45
			2: cu_tr -= du; cy_tr -= dy; d_tr *= 0.45
			3: cu_tl += du; cy_tl -= dy; d_tl *= 0.45

	var f_bl := _side_pt(n, t, cu_bl, cy_bl, d_bl)
	var f_br := _side_pt(n, t, cu_br, cy_br, d_br)
	var f_tr := _side_pt(n, t, cu_tr, cy_tr, d_tr)
	var f_tl := _side_pt(n, t, cu_tl, cy_tl, d_tl)

	# Chiseled off-centre apex on the front face (4 facets per stone).
	var au := lerpf(fu0, fu1, lerpf(0.32, 0.68, h1))
	var ay := lerpf(fy0, fy1, lerpf(0.32, 0.68, h2))
	var ad := (d_bl + d_br + d_tr + d_tl) * 0.25 + lerpf(0.008, 0.022, h3)
	var apex := _side_pt(n, t, au, ay, ad)

	var shade := 0.82 + 0.36 * h0
	var id := _hash3(side_idx + 149, row + 7, col_idx + 83) # stone id for the shader's tint
	var c_base := Color(1.0, 0.55, shade, id)
	var c_face := Color(1.0, 1.0, shade, id)
	var c_chip := Color(1.0, 0.72, shade * 0.9, id)
	var cf_bl := c_chip if chip_corner == 0 else c_face
	var cf_br := c_chip if chip_corner == 1 else c_face
	var cf_tr := c_chip if chip_corner == 2 else c_face
	var cf_tl := c_chip if chip_corner == 3 else c_face

	# Bevel skirts (bottom, top, left, right).
	_add_bevel_cols(st, b_bl, b_br, f_br, f_bl, n - Vector3.UP, c_base, c_base, cf_br, cf_bl)
	_add_bevel_cols(st, b_tr, b_tl, f_tl, f_tr, n + Vector3.UP, c_base, c_base, cf_tl, cf_tr)
	_add_bevel_cols(st, b_tl, b_bl, f_bl, f_tl, n - t, c_base, c_base, cf_bl, cf_tl)
	_add_bevel_cols(st, b_br, b_tr, f_tr, f_br, n + t, c_base, c_base, cf_tr, cf_br)

	# Four chiseled front facets.
	_add_tri_cols(st, f_bl, f_br, apex, n, cf_bl, cf_br, c_face)
	_add_tri_cols(st, f_br, f_tr, apex, n, cf_br, cf_tr, c_face)
	_add_tri_cols(st, f_tr, f_tl, apex, n, cf_tr, cf_tl, c_face)
	_add_tri_cols(st, f_tl, f_bl, apex, n, cf_tl, cf_bl, c_face)


## Adds one bevelled, chiseled coping stone on the top face of the wall.
static func _add_cap_stone(st: SurfaceTool, x0: float, x1: float, z0: float, z1: float,
		base_y: float, ix: int, iz: int) -> void:
	var h0 := _hash3(99, ix, iz)
	var h1 := _hash3(131, ix + 5, iz + 19)
	var h2 := _hash3(173, ix + 13, iz + 3)

	var bx0 := x0 + MORTAR_HALF
	var bx1 := x1 - MORTAR_HALF
	var bz0 := z0 + MORTAR_HALF
	var bz1 := z1 - MORTAR_HALF

	var bv := BEVEL
	var fx0 := bx0 + bv
	var fx1 := bx1 - bv
	var fz0 := bz0 + bv
	var fz1 := bz1 - bv

	var lift := lerpf(0.03, 0.055, h0)
	var tx := lerpf(-0.01, 0.01, h1)
	var tz := lerpf(-0.01, 0.01, h2)

	var b00 := Vector3(bx0, base_y, bz0)
	var b10 := Vector3(bx1, base_y, bz0)
	var b11 := Vector3(bx1, base_y, bz1)
	var b01 := Vector3(bx0, base_y, bz1)

	var f00 := Vector3(fx0, base_y + lift - tx - tz, fz0)
	var f10 := Vector3(fx1, base_y + lift + tx - tz, fz0)
	var f11 := Vector3(fx1, base_y + lift + tx + tz, fz1)
	var f01 := Vector3(fx0, base_y + lift - tx + tz, fz1)

	var ax := lerpf(fx0, fx1, lerpf(0.35, 0.65, h1))
	var az := lerpf(fz0, fz1, lerpf(0.35, 0.65, h2))
	var ay := base_y + lift + lerpf(0.008, 0.018, h0)
	var apex := Vector3(ax, ay, az)

	var shade := 0.85 + 0.3 * h0
	var id := _hash3(239, ix + 3, iz + 11)
	var c_base := Color(1.0, 0.6, shade, id)
	var c_face := Color(1.0, 1.0, shade, id)

	_add_bevel(st, b00, b10, f10, f00, Vector3(0, 1, -1), c_base, c_face)
	_add_bevel(st, b10, b11, f11, f10, Vector3(1, 1, 0), c_base, c_face)
	_add_bevel(st, b11, b01, f01, f11, Vector3(0, 1, 1), c_base, c_face)
	_add_bevel(st, b01, b00, f00, f01, Vector3(-1, 1, 0), c_base, c_face)

	_add_tri(st, f00, f10, apex, Vector3.UP, c_face)
	_add_tri(st, f10, f11, apex, Vector3.UP, c_face)
	_add_tri(st, f11, f01, apex, Vector3.UP, c_face)
	_add_tri(st, f01, f00, apex, Vector3.UP, c_face)


static func _side_pt(n: Vector3, t: Vector3, u: float, y: float, depth: float) -> Vector3:
	return n * (CORE_HALF + depth) + t * u + Vector3(0.0, y, 0.0)


static func _add_bevel(st: SurfaceTool, b0: Vector3, b1: Vector3, f1: Vector3, f0: Vector3,
		out_hint: Vector3, c_base: Color, c_face: Color) -> void:
	_add_bevel_cols(st, b0, b1, f1, f0, out_hint, c_base, c_base, c_face, c_face)


static func _add_bevel_cols(st: SurfaceTool, b0: Vector3, b1: Vector3, f1: Vector3, f0: Vector3,
		out_hint: Vector3, cb0: Color, cb1: Color, cf1: Color, cf0: Color) -> void:
	_add_tri_cols(st, b0, b1, f1, out_hint, cb0, cb1, cf1)
	_add_tri_cols(st, b0, f1, f0, out_hint, cb0, cf1, cf0)


static func _add_quad(st: SurfaceTool, a: Vector3, b: Vector3, c: Vector3, d: Vector3,
		out_hint: Vector3, col: Color) -> void:
	_add_tri(st, a, b, c, out_hint, col)
	_add_tri(st, a, c, d, out_hint, col)


static func _add_tri(st: SurfaceTool, a: Vector3, b: Vector3, c: Vector3,
		out_hint: Vector3, col: Color) -> void:
	_add_tri_cols(st, a, b, c, out_hint, col, col, col)


## Emits one flat-shaded triangle oriented clockwise when viewed from `out_hint`
## (Godot's front-face winding), with its exact geometric face normal.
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
