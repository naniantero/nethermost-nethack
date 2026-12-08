extends SceneTree
## Monster dash through the real LevelView: a monster model that moves 1 Tile walks,
## 2..DASH_MAX_DIST Tiles on the same Level dashes with a DashTrail, farther or onto
## another Level snaps without one.
## Run: godot --headless --path game -s res://tests/level_dash_test.gd

const C := LevelView.COLS
const R := LevelView.ROWS
const Y := 5

var fails := 0
var view: LevelView
var jackal := 0
var id := ""


func check(name: String, ok: bool, detail := "") -> void:
	print(("✅ " if ok else "❌ ") + name + ("" if detail == "" else " (" + detail + ")"))
	if not ok:
		fails += 1


func snap(mx: int, depth := 1) -> Dictionary:
	var n := C * R
	var t := PackedByteArray()
	t.resize(n)
	t.fill(LevelView.T_FLOOR)
	var f := PackedByteArray()
	f.resize(n)
	f.fill(LevelView.F_SEEN | LevelView.F_CANSEE)
	var g := PackedByteArray()
	g.resize(n)
	var m := PackedInt32Array()
	m.resize(n)
	m.fill(-1)
	var ch := PackedInt32Array()
	ch.resize(n)
	g[Y * C + mx] = LevelView.G_MONSTER
	m[Y * C + mx] = jackal
	ch[Y * C + mx] = 100 # 'd'
	return {"terrain": t, "flags": f, "hero": Vector2i(3, Y), "chars": ch, "gclass": g, "color": g,
		"monsters": m, "lights": [], "depth": depth, "dnum": 0}


func trails() -> int:
	var n := 0
	for c in view.get_children():
		if c is MeshInstance3D and c.material_override is ShaderMaterial \
				and c.material_override.shader == DashTrail.get_shader():
			n += 1
	return n


func model() -> Node3D:
	return view._models[id][0]


## Moves the jackal to (mx, Y), checks for a new trail and where the model is right
## after apply: still at its old Tile (tweening) or already at the new one (snapped).
func step(name: String, mx: int, want_trail: bool, want_snap: bool, depth := 1) -> void:
	var before := trails()
	var from := model().position
	view.apply(snap(mx, depth))
	var to := Vector3(mx, 0, Y)
	var got := trails() - before
	check(name + ": trail" if want_trail else name + ": no trail", got == (1 if want_trail else 0), "%d new" % got)
	var at := model().position
	if want_snap:
		check(name + ": snaps", at.is_equal_approx(to), str(at))
	else:
		check(name + ": tweens", at.is_equal_approx(from), str(at))
		await create_timer(0.35).timeout
		check(name + ": arrives", model().position.is_equal_approx(to), str(model().position))
	await create_timer(DashTrail.duration() + 0.1).timeout # old trails gone


func _initialize() -> void:
	_run.call_deferred()


func _run() -> void:
	view = LevelView.new()
	root.add_child(view)
	await process_frame
	# Species names (mons[]) are set when a game starts: without one, seed the model
	# cache under whatever id LevelView will look up for monster 0.
	id = NetHackBridge.monster_name(jackal).replace(" ", "_")
	view._model_scenes[id] = load("res://models/monsters/jackal.glb")
	view._models[id] = []

	view.apply(snap(10))
	check("first sight places the model", view._models[id].size() == 1 and model().visible \
		and model().position.is_equal_approx(Vector3(10, 0, Y)))
	check("first sight: no trail", trails() == 0)

	await step("1 Tile", 11, false, false)
	await step("2 Tiles", 13, true, false)
	await step("5 Tiles", 18, true, false)
	await step("14 Tiles", 32, true, false)
	await step("15 Tiles", 47, false, true)
	await step("Level change", 49, false, true, 2)

	# Vanish trails: monster moves out of sight on the same Level.
	var vs := snap(49, 2)
	vs["vanishes"] = [{"from_x": 10, "from_y": Y, "x": 14, "y": Y, "mon": jackal}]
	var before := trails()
	view.apply(vs)
	check("vanish: spawns trail", trails() - before == 1, "%d new" % (trails() - before))
	var vtrail: MeshInstance3D = null
	for c in view.get_children():
		if c is MeshInstance3D and c.material_override is ShaderMaterial \
				and c.material_override.shader == DashTrail.get_shader():
			vtrail = c
	check("vanish: trail clamped to VANISH_TRAIL_LEN",
		vtrail != null and is_equal_approx(vtrail.basis.z.length(), LevelView.VANISH_TRAIL_LEN),
		str(vtrail.basis.z.length() if vtrail else -1.0))
	await create_timer(DashTrail.duration() + 0.1).timeout

	# Teleport vanish (> DASH_MAX_DIST) and Level change vanish: no trail.
	vs["vanishes"] = [{"from_x": 10, "from_y": Y, "x": 30, "y": Y, "mon": jackal}]
	before = trails()
	view.apply(vs)
	check("vanish > DASH_MAX_DIST: no trail", trails() - before == 0, "%d new" % (trails() - before))

	var vs_lvl := snap(49, 3)
	vs_lvl["vanishes"] = [{"from_x": 10, "from_y": Y, "x": 11, "y": Y, "mon": jackal}]
	before = trails()
	view.apply(vs_lvl)
	check("vanish on Level change: no trail", trails() - before == 0, "%d new" % (trails() - before))

	print("all passed" if fails == 0 else "%d failed" % fails)
	quit(1 if fails else 0)
