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
	print("all passed" if fails == 0 else "%d failed" % fails)
	quit(1 if fails else 0)
