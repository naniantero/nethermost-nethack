extends SceneTree
## Darkness of a lit room (developer's pick "D1", 2026-12-08): half-strength torches,
## no fill lights, a faint self-glow and a faint cold fill. The Hero walks between
## Tiles; torches of a newly seen room fade in.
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

	# The Hero carries a faint light of reach 2, so a dark corridor around them reads.
	var s := snap()
	s.hero = Vector2i(60, 10) # out in the dark stone, away from the room
	view.apply(s)
	var near := func() -> Array:
		return view.find_children("*", "OmniLight3D", true, false).filter(func(l: OmniLight3D):
			return l.is_visible_in_tree() and Vector2(l.global_position.x, l.global_position.z).distance_to(Vector2(view._hero_tile)) < 0.3)
	var hl: Array = near.call()
	check("hero light on the Hero", hl.size() == 1, str(hl.size()))
	check("hero light reach 2, no shadow", hl.size() == 1 and is_equal_approx(hl[0].omni_range, 2.0) and not hl[0].shadow_enabled,
		str(hl.map(func(l): return [l.omni_range, l.shadow_enabled])))
	s.hero = Vector2i(62, 11)
	view.apply(s)
	check("hero light follows", near.call().size() == 1)

	# One step: the Hero walks over HERO_STEP seconds instead of jumping.
	s.hero = Vector2i(63, 11)
	view.apply(s)
	check("step starts at the old Tile", is_equal_approx(view._hero.position.x, 62.0), str(view._hero.position))
	# The Hero is the valkyrie model: it turns to the step and plays its walk loop.
	var anim: AnimationPlayer = view._hero.find_child("AnimationPlayer", true, false)
	check("hero is a model", anim != null)
	check("hero faces the step", view._hero_body.global_basis.z.is_equal_approx(Vector3.RIGHT), str(view._hero_body.global_basis.z))
	check("hero walks", anim != null and anim.current_animation == "walk", anim.current_animation if anim else "")
	await create_timer(LevelView.HERO_STEP * 2).timeout
	check("step ends on the new Tile", is_equal_approx(view._hero.position.x, 63.0), str(view._hero.position))
	await create_timer(LevelView.HERO_IDLE_AFTER).timeout
	check("hero idles after the step", anim != null and anim.current_animation == "idle", anim.current_animation if anim else "")
	s.hero = Vector2i(70, 11)
	view.apply(s)
	check("a long jump snaps", is_equal_approx(view._hero.position.x, 70.0), str(view._hero.position))

	# Torches of a room just seen come up instead of switching on; ones already on stay on.
	var fresh := snap()
	fresh.depth = 2
	view.apply(fresh)
	var lit := view._lights.filter(func(l: OmniLight3D): return l.visible)
	check("new torches start dark", lit.all(func(l): return l.get_meta("up") == 0.0))
	view._process(LevelView.LIGHT_FADE)
	check("and come up", lit.all(func(l): return l.get_meta("up") == 1.0 and l.light_energy > 1.0))
	view.apply(fresh)
	lit = view._lights.filter(func(l: OmniLight3D): return l.visible)
	check("torches already on stay on", lit.all(func(l): return l.get_meta("up") == 1.0))
	print("all passed" if fails == 0 else "%d failed" % fails)
	quit(1 if fails else 0)
