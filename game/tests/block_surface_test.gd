extends SceneTree
## Each block kind carries the right surface kind and keeps the fog-of-war glow.
## Run: godot --headless --path game -s res://tests/block_surface_test.gd

var fails := 0


func check(name: String, ok: bool, detail := "") -> void:
	print(("✅ " if ok else "❌ ") + name + ("" if detail == "" else " (" + detail + ")"))
	if not ok:
		fails += 1


func _initialize() -> void:
	var view := LevelView.new()
	root.add_child(view)
	await process_frame
	var want := {
		"floor": LevelView.SURF_FLOOR,
		"wall": LevelView.SURF_WALL, "front_wall": LevelView.SURF_WALL,
		"corridor": LevelView.SURF_CORRIDOR,
		"door": LevelView.SURF_DOOR, "front_door": LevelView.SURF_DOOR,
		"stairs_up": LevelView.SURF_FLAT, "stairs_down": LevelView.SURF_FLAT,
		"feature": LevelView.SURF_FLAT, "tree": LevelView.SURF_FLAT, "bars": LevelView.SURF_FLAT,
		"water": LevelView.SURF_FLAT, "lava": LevelView.SURF_FLAT,
	}
	for k in want:
		var m: ShaderMaterial = view._blocks[k].material_override
		check("%s surface" % k, m.get_shader_parameter("surface") == want[k], str(m.get_shader_parameter("surface")))
	for k in view._blocks:
		var m: ShaderMaterial = view._blocks[k].material_override
		check("%s keeps fog glow" % k, is_equal_approx(m.get_shader_parameter("glow_in_view"), 0.45)
			and is_equal_approx(m.get_shader_parameter("glow_remembered"), 0.12)
			and is_equal_approx(m.get_shader_parameter("remembered_shade"), 0.55))
	var want_fill := Vector3(0.3, 0.4, 0.7) * 0.15
	for k in view._blocks:
		var m: ShaderMaterial = view._blocks[k].material_override
		var got = m.get_shader_parameter("cold_fill")
		check("%s has cold fill" % k, got is Vector3 and got.is_equal_approx(want_fill), str(got))

	# Instance colour: r in view, g lit (seen lit Tile). Headless MultiMeshes keep
	# no instance data, so the colour rule itself is checked.
	var lit := LevelView.block_color(LevelView.F_LIT | LevelView.F_SEEN | LevelView.F_CANSEE)
	var dark := LevelView.block_color(LevelView.F_SEEN | LevelView.F_CANSEE)
	var unseen_lit := LevelView.block_color(LevelView.F_LIT)
	check("lit Tile marked lit, dark Tile not", lit.g == 1.0 and dark.g == 0.0 and unseen_lit.g == 0.0
		and lit.r == 1.0 and dark.r == 1.0 and unseen_lit.r == 0.0,
		"lit %s, dark %s, unseen lit %s" % [lit, dark, unseen_lit])

	print("all passed" if fails == 0 else "%d failed" % fails)
	quit(1 if fails else 0)
