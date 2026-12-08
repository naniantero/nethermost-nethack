extends SceneTree
## Darkness of a lit room (developer's pick "D1", 2026-12-08): half-strength torches,
## no fill lights, a faint self-glow and a faint cold fill.
## Run: godot --headless --path game -s res://tests/level_lights_test.gd

const C := LevelView.COLS

var fails := 0


func check(name: String, ok: bool, detail := "") -> void:
	print(("✅ " if ok else "❌ ") + name + ("" if detail == "" else " (" + detail + ")"))
	if not ok:
		fails += 1


## A big lit room, x 5..45, y 2..18: its middle is far from every torch.
func snap() -> Dictionary:
	var n := C * LevelView.ROWS
	var t := PackedByteArray(); t.resize(n); t.fill(LevelView.T_STONE)
	var f := PackedByteArray(); f.resize(n)
	for y in range(2, 19):
		for x in range(5, 46):
			var edge := y == 2 or y == 18 or x == 5 or x == 45
			t[y * C + x] = LevelView.T_WALL if edge else LevelView.T_FLOOR
			f[y * C + x] = LevelView.F_SEEN | LevelView.F_CANSEE | LevelView.F_LIT
	var g := PackedByteArray(); g.resize(n)
	var m := PackedInt32Array(); m.resize(n); m.fill(-1)
	var ch := PackedInt32Array(); ch.resize(n)
	return {"terrain": t, "flags": f, "hero": Vector2i(25, 10), "chars": ch, "gclass": g, "color": g,
		"monsters": m, "lights": [], "depth": 1, "dnum": 0}


func _initialize() -> void:
	var view := LevelView.new()
	root.add_child(view)
	await process_frame
	view.apply(snap())
	var on := view._lights.filter(func(l: OmniLight3D): return l.visible)
	var torches := view._torches.filter(func(t: Node3D): return t.visible).size()
	check("one light per torch, no fills", torches > 0 and on.size() == torches, "%d lights, %d torches" % [on.size(), torches])
	check("torches at half strength", on.all(func(l): return is_equal_approx(l.get_meta("energy"), 1.5)),
		str(on.map(func(l): return l.get_meta("energy"))))
	var mat: ShaderMaterial = view._blocks.floor.material_override
	check("self-glow in view 0.08", is_equal_approx(mat.get_shader_parameter("glow_in_view"), 0.08),
		str(mat.get_shader_parameter("glow_in_view")))
	var cold: Vector3 = mat.get_shader_parameter("cold_fill")
	check("cold fill 0.05", cold.is_equal_approx(Vector3(0.015, 0.02, 0.035)), str(cold))
	print("all passed" if fails == 0 else "%d failed" % fails)
	quit(1 if fails else 0)
