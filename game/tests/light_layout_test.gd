extends SceneTree
## Where torches and inner fills go in lit areas (LightLayout).
## Run: godot --headless --path game -s res://tests/light_layout_test.gd

const C := LevelView.COLS
const LIT_SEEN := LevelView.F_LIT | LevelView.F_SEEN

var fails := 0


func check(name: String, ok: bool, detail := "") -> void:
	print(("✅ " if ok else "❌ ") + name + ("" if detail == "" else " (" + detail + ")"))
	if not ok:
		fails += 1


func blank() -> Array:
	var t := PackedByteArray()
	t.resize(C * LevelView.ROWS)
	t.fill(LevelView.T_STONE)
	var f := PackedByteArray()
	f.resize(C * LevelView.ROWS)
	return [t, f]


## Walls on the border, floor inside, all lit and seen (flags given).
func room(t: PackedByteArray, f: PackedByteArray, x0: int, y0: int, x1: int, y1: int, flags := LIT_SEEN) -> void:
	for y in range(y0, y1 + 1):
		for x in range(x0, x1 + 1):
			var border := x == x0 or x == x1 or y == y0 or y == y1
			t[y * C + x] = LevelView.T_WALL if border else LevelView.T_FLOOR
			f[y * C + x] = flags


func lit_ground(t: PackedByteArray, f: PackedByteArray, p: Vector2i) -> bool:
	return LightLayout.lit_ground(t, f, p.y * C + p.x)


func _initialize() -> void:
	var m := blank()
	var t: PackedByteArray = m[0]
	var f: PackedByteArray = m[1]
	room(t, f, 10, 5, 30, 12)
	var torches := LightLayout.torches(t, f)
	var usable := torches.size() > 0
	var detail := ""
	for tr in torches:
		var w: Vector2i = tr.tile
		var d: Vector2i = tr.facing
		var ok: bool = t[w.y * C + w.x] == LevelView.T_WALL and not LevelView.is_front_wall(t, w.x, w.y) \
			and lit_ground(t, f, w + d) and d in [Vector2i(0, 1), Vector2i(1, 0), Vector2i(-1, 0)] and w.y != 12
		if not ok:
			usable = false
			detail = "%s facing %s" % [w, d]
	check("torches only on usable walls", usable, detail if detail else "%d torches" % torches.size())

	var north := torches.filter(func(tr): return tr.tile.y == 5).size()
	check("north wall gets 3–5 torches", north >= 3 and north <= 5, str(north))

	m = blank()
	t = m[0]
	f = m[1]
	room(t, f, 10, 5, 30, 12)
	t[5 * C + 20] = LevelView.T_DOOR_CLOSED
	var beside := LightLayout.torches(t, f).filter(func(tr): return tr.tile.y == 5 and absi(tr.tile.x - 20) <= 1)
	check("no torch beside a door", beside.is_empty(), str(beside))

	m = blank()
	t = m[0]
	f = m[1]
	room(t, f, 10, 5, 30, 12)
	for x in range(10, 31):
		f[5 * C + x] = LevelView.F_LIT
	var unseen := LightLayout.torches(t, f).filter(func(tr): return tr.tile.y == 5)
	check("unseen wall gets none", unseen.is_empty(), str(unseen))

	m = blank()
	t = m[0]
	f = m[1]
	room(t, f, 10, 5, 30, 12)
	var full := LightLayout.torches(t, f)
	for x in range(21, 31):
		f[5 * C + x] = LevelView.F_LIT
	var part := LightLayout.torches(t, f)
	var subset := part.all(func(tr): return tr in full)
	check("stable when more is seen", subset and part.size() > 0, "%d of %d" % [part.size(), full.size()])

	m = blank()
	t = m[0]
	f = m[1]
	room(t, f, 10, 5, 30, 12, LevelView.F_SEEN)
	var dark := LightLayout.torches(t, f)
	check("dark room gets none", dark.is_empty() and LightLayout.fills(t, f, dark).is_empty())

	m = blank()
	t = m[0]
	f = m[1]
	room(t, f, 10, 5, 30, 12)
	var small := LightLayout.fills(t, f, LightLayout.torches(t, f))
	check("small room has no fills", small.is_empty(), str(small))

	m = blank()
	t = m[0]
	f = m[1]
	room(t, f, 2, 1, 77, 19)
	var big_torches := LightLayout.torches(t, f)
	var big_fills := LightLayout.fills(t, f, big_torches)
	var points: Array[Vector2] = big_fills.duplicate()
	for tr in big_torches:
		points.append(Vector2(tr.tile + tr.facing))
	var far := []
	for y in LevelView.ROWS:
		for x in C:
			if not lit_ground(t, f, Vector2i(x, y)):
				continue
			if not points.any(func(p): return p.distance_to(Vector2(x, y)) <= 10.0):
				far.append(Vector2i(x, y))
	check("big area covered", not big_fills.is_empty() and far.is_empty(),
		"%d fills, far: %s" % [big_fills.size(), far.slice(0, 5)])

	m = blank()
	t = m[0]
	f = m[1]
	for x in range(40, 43):
		t[10 * C + x] = LevelView.T_CORRIDOR
		f[10 * C + x] = LIT_SEEN
	var bare := LightLayout.torches(t, f)
	var bare_fills := LightLayout.fills(t, f, bare)
	check("wall-less area gets one fill", bare.is_empty() and bare_fills.size() == 1 and bare_fills[0] == Vector2(41, 10),
		"%s, %s" % [bare, bare_fills])

	m = blank()
	t = m[0]
	f = m[1]
	room(t, f, 2, 1, 77, 19)
	var a := LightLayout.torches(t, f)
	var b := LightLayout.torches(t, f)
	check("same input, same output", a == b and LightLayout.fills(t, f, a) == LightLayout.fills(t, f, b))

	var in_range := true
	var differ := false
	for k in 200:
		var at := k * 0.1
		var p0 := LevelView.flicker(at, 0.0)
		var p1 := LevelView.flicker(at, 1.7)
		for v in [p0, p1]:
			if v < 1.0 - LevelView.FLICKER - 0.0001 or v > 1.0 + LevelView.FLICKER + 0.0001:
				in_range = false
		differ = differ or absf(p0 - p1) > 0.01
	check("flicker stays in range", in_range and differ)

	print("all passed" if fails == 0 else "%d failed" % fails)
	quit(1 if fails else 0)
