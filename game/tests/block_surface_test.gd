extends SceneTree
## Each block kind carries the right surface kind and keeps the fog-of-war glow.
## Run: godot --headless --path game -s res://tests/block_surface_test.gd

var fails := 0


func check(name: String, ok: bool, detail := "") -> void:
	print(("✅ " if ok else "❌ ") + name + ("" if detail == "" else " (" + detail + ")"))
	if not ok:
		fails += 1


func snap(depth: int) -> Dictionary:
	var n := LevelView.COLS * LevelView.ROWS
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
	return {"terrain": t, "flags": f, "hero": Vector2i(3, 5), "chars": ch, "gclass": g, "color": g,
		"monsters": m, "lights": [], "depth": depth}


func _initialize() -> void:
	var view := LevelView.new()
	root.add_child(view)
	await process_frame
	var want := {
		"floor": LevelView.SURF_FLOOR,
		"wall": LevelView.SURF_WALL, "front_wall": LevelView.SURF_WALL,
		"corridor": LevelView.SURF_CORRIDOR,
		"rock": LevelView.SURF_ROCK, "front_rock": LevelView.SURF_ROCK,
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

	# Fog mask (FogMask, tested in fog_mask_test) fades in time between Snapshots,
	# but snaps on the first Snapshot and on a Level change.
	view.apply(snap(1))
	check("first snapshot no fade", view._fog_blend == 1.0, str(view._fog_blend))
	view.apply(snap(1))
	check("same depth fades", view._fog_blend == 0.0, str(view._fog_blend))
	view._process(LevelView.FOG_FADE / 2)
	check("fade advances", view._fog_blend > 0.0 and view._fog_blend < 1.0, str(view._fog_blend))
	view.apply(snap(1))
	check("rapid snapshots restart fade", view._fog_blend == 0.0, str(view._fog_blend))
	view._process(1.0)
	check("fade ends at 1", view._fog_blend == 1.0, str(view._fog_blend))
	view.apply(snap(2))
	check("depth change snaps", view._fog_blend == 1.0, str(view._fog_blend))
	var sd := snap(2)
	sd["dnum"] = 3
	view.apply(sd)
	check("dnum change snaps", view._fog_blend == 1.0, str(view._fog_blend))
	view.apply(sd)
	check("same level fades", view._fog_blend == 0.0, str(view._fog_blend))
	var sn := snap(2)
	view.apply(sn)
	check("missing dnum ok", view._fog_blend == 1.0 and view._level == Vector2i(0, 2), "%s %s" % [view._fog_blend, view._level])
	var s := snap(2)
	s.erase("depth")
	view.apply(s)
	check("missing depth ok", true)
	check("no instance colours", not view._blocks.floor.multimesh.use_colors)

	print("all passed" if fails == 0 else "%d failed" % fails)
	quit(1 if fails else 0)
