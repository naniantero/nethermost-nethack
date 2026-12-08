extends SceneTree
## Unit tests for DashTrail: ribbon mesh, transform orientation/length,
## shader material, zero-distance guard, and auto-cleanup after DURATION.
## Run: godot --headless --path game -s res://tests/dash_trail_test.gd

var fails := 0


func check(name: String, ok: bool, detail := "") -> void:
	print(("✅ " if ok else "❌ ") + name + ("" if detail == "" else " (" + detail + ")"))
	if not ok:
		fails += 1


func _initialize() -> void:
	var host := Node3D.new()
	root.add_child(host)
	await process_frame

	check("tiny jump skipped", DashTrail.spawn(host, Vector3(1, 0, 1), Vector3(1, 0, 1), DashTrail.default_color()) == null)

	var from := Vector3(2, 0, 3)
	var to := Vector3(5, 0, 7) # distance = 5.0
	var mi := DashTrail.spawn(host, from, to, DashTrail.default_color())
	check("spawns MeshInstance3D", mi != null and mi.get_parent() == host)
	check("ribbon mesh valid", mi.mesh is ArrayMesh and mi.mesh.get_surface_count() == 1)
	check("no shadow casting", mi.cast_shadow == GeometryInstance3D.SHADOW_CASTING_SETTING_OFF)
	check("shader material set", mi.material_override is ShaderMaterial)
	check("starts at from", mi.position.is_equal_approx(Vector3(2, DashTrail.trail_y(), 3)), str(mi.position))
	var tip := mi.transform * Vector3(0, 0, 1)
	check("reaches to", tip.is_equal_approx(Vector3(5, DashTrail.trail_y(), 7)), str(tip))

	await create_timer(DashTrail.duration() + 0.1).timeout
	check("auto-freed after duration", not is_instance_valid(mi))

	print("all passed" if fails == 0 else "%d failed" % fails)
	quit(1 if fails else 0)
