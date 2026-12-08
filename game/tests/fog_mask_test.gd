extends SceneTree
## FogMask: the blurred in-view / lit mask the block shader samples.
## Run: godot --headless --path game -s res://tests/fog_mask_test.gd

const C := LevelView.COLS
const R := LevelView.ROWS

var fails := 0


func check(name: String, ok: bool, detail := "") -> void:
	print(("✅ " if ok else "❌ ") + name + ("" if detail == "" else " (" + detail + ")"))
	if not ok:
		fails += 1


func level(t_fill: int, f_fill: int) -> Array:
	var t := PackedByteArray()
	t.resize(C * R)
	t.fill(t_fill)
	var f := PackedByteArray()
	f.resize(C * R)
	f.fill(f_fill)
	return [t, f]


## Whole Level seen floor; x 10..29, y 5..14 also in view; extra flags on all Tiles.
func room(extra := 0) -> Array:
	var l := level(LevelView.T_FLOOR, LevelView.F_SEEN | extra)
	for y in range(5, 15):
		for x in range(10, 30):
			l[1][y * C + x] |= LevelView.F_CANSEE
	return l


func _initialize() -> void:
	var l := room()
	var img := FogMask.build(l[0], l[1])
	check("size", img.get_width() == C * FogMask.res() and img.get_height() == R * FogMask.res()
		and img.get_format() == Image.FORMAT_RGBA8, "%dx%d" % [img.get_width(), img.get_height()])
	var inside := FogMask.at_tile(img, Vector2i(20, 10))
	check("deep in view", inside.r >= 0.99, str(inside.r))
	check("deep remembered", FogMask.at_tile(img, Vector2i(50, 10)).r <= 0.01)
	check("reserved channels", inside.b <= 0.01 and inside.a >= 0.99, str(inside))

	var y_px := 10 * FogMask.res() + FogMask.res() / 2
	var prev := 2.0
	var monotonic := true
	var max_step := 0.0
	var has_mid := false
	for x in range(25 * FogMask.res(), 35 * FogMask.res()):
		var v := img.get_pixel(x, y_px).r
		if v > prev + 0.005:
			monotonic = false
		if prev <= 1.0:
			max_step = maxf(max_step, absf(prev - v))
		if v > 0.2 and v < 0.8:
			has_mid = true
		prev = v
	check("edge soft and monotonic", monotonic and max_step <= 0.35 and has_mid,
		"monotonic %s, max step %.2f, mid %s" % [monotonic, max_step, has_mid])

	var lit := room(LevelView.F_LIT)
	var lit_img := FogMask.build(lit[0], lit[1])
	var unseen := level(LevelView.T_FLOOR, LevelView.F_LIT)
	var unseen_img := FogMask.build(unseen[0], unseen[1])
	check("lit needs seen", FogMask.at_tile(lit_img, Vector2i(20, 10)).g >= 0.99
		and FogMask.at_tile(unseen_img, Vector2i(20, 10)).g <= 0.01)

	var cor := level(LevelView.T_STONE, 0)
	for x in range(5, 41):
		cor[0][10 * C + x] = LevelView.T_CORRIDOR
		cor[1][10 * C + x] = LevelView.F_SEEN | LevelView.F_CANSEE
	var cor_v := FogMask.at_tile(FogMask.build(cor[0], cor[1]), Vector2i(20, 10)).r
	check("one-wide corridor stays bright", cor_v >= 0.9, str(cor_v))

	var all := level(LevelView.T_FLOOR, LevelView.F_SEEN | LevelView.F_CANSEE)
	var all_img := FogMask.build(all[0], all[1])
	check("border in view stays bright", FogMask.at_tile(all_img, Vector2i(0, 0)).r >= 0.99
		and FogMask.at_tile(all_img, Vector2i(79, 20)).r >= 0.99)

	check("deterministic", FogMask.build(l[0], l[1]).get_data() == img.get_data())

	var t0 := Time.get_ticks_usec()
	for i in 20:
		FogMask.build(l[0], l[1])
	var avg := (Time.get_ticks_usec() - t0) / 20.0
	check("fast enough", avg < 5000.0, "%.0f us" % avg)

	# Visibility mask: open seen ground vs opaque walls/stone/closed doors + door axis.
	var vt := level(LevelView.T_STONE, 0)
	for y in range(5, 10):
		for x in range(10, 16):
			var edge := y == 5 or y == 9 or x == 10 or x == 15
			vt[0][y * C + x] = LevelView.T_WALL if edge else LevelView.T_FLOOR
			vt[1][y * C + x] = LevelView.F_SEEN | LevelView.F_CANSEE
	vt[0][9 * C + 12] = LevelView.T_DOOR_CLOSED # south wall: along X
	vt[0][7 * C + 10] = LevelView.T_DOOR_CLOSED # west wall: along Z
	vt[0][7 * C + 15] = LevelView.T_DOOR_OPEN
	vt[0][2 * C + 2] = LevelView.T_NONE # never seen
	vt[0][2 * C + 3] = LevelView.T_NONE
	vt[1][2 * C + 3] = LevelView.F_CANSEE # seen glyph on ground
	vt[1][1 * C + 2] = LevelView.F_SEEN # seen solid stone
	var vimg := FogMask.build_visibility(vt[0], vt[1])
	check("vis size", vimg.get_width() == C and vimg.get_height() == R)
	check("vis floor open", FogMask.vis_at_tile(vimg, Vector2i(12, 7)).r >= 0.99)
	check("vis wall closed", FogMask.vis_at_tile(vimg, Vector2i(12, 5)).r <= 0.01)
	check("vis stone closed", FogMask.vis_at_tile(vimg, Vector2i(1, 1)).r <= 0.01)
	check("vis unseen stone is unexplored", FogMask.vis_at_tile(vimg, Vector2i(1, 1)).b >= 0.99)
	check("vis seen stone is not unexplored", FogMask.vis_at_tile(vimg, Vector2i(2, 1)).b <= 0.01)
	check("vis floor is not unexplored", FogMask.vis_at_tile(vimg, Vector2i(12, 7)).b <= 0.01)
	check("vis open door open", FogMask.vis_at_tile(vimg, Vector2i(15, 7)).r >= 0.99)
	var dx := FogMask.vis_at_tile(vimg, Vector2i(12, 9))
	check("vis closed door along X", dx.r <= 0.01 and dx.g > 0.4 and dx.g < 0.6, str(dx))
	var dz := FogMask.vis_at_tile(vimg, Vector2i(10, 7))
	check("vis closed door along Z", dz.r <= 0.01 and dz.g >= 0.99, str(dz))
	check("vis unseen T_NONE closed", FogMask.vis_at_tile(vimg, Vector2i(2, 2)).r <= 0.01)
	check("vis unseen T_NONE is unexplored", FogMask.vis_at_tile(vimg, Vector2i(2, 2)).b >= 0.99)
	check("vis seen T_NONE open", FogMask.vis_at_tile(vimg, Vector2i(3, 2)).r >= 0.99)

	print("all passed" if fails == 0 else "%d failed" % fails)
	quit(1 if fails else 0)
