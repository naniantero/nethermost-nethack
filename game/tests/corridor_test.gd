extends SceneTree
## Corridors: remembered terrain under glyphs, rock beside corridors.
## Run: godot --headless --path game -s res://tests/corridor_test.gd

const C := LevelView.COLS
const R := LevelView.ROWS

var fails := 0


func check(name: String, ok: bool, detail := "") -> void:
	print(("✅ " if ok else "❌ ") + name + ("" if detail == "" else " (" + detail + ")"))
	if not ok:
		fails += 1


func filled(v: int) -> PackedByteArray:
	var t := PackedByteArray()
	t.resize(C * R)
	t.fill(v)
	return t


func snap(terrain: PackedByteArray, depth := 1, dnum := 0) -> Dictionary:
	var n := C * R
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
	return {"terrain": terrain, "flags": f, "hero": Vector2i(3, 5), "chars": ch, "gclass": g, "color": g,
		"monsters": m, "lights": [], "depth": depth, "dnum": dnum}


func _initialize() -> void:
	var known := filled(LevelView.T_NONE)
	var terrain := filled(LevelView.T_NONE)
	known[5] = LevelView.T_CORRIDOR
	check("merge keeps known under none", LevelView.merge_terrain(known, terrain)[5] == LevelView.T_CORRIDOR)
	terrain[5] = LevelView.T_DOORWAY
	check("merge takes new terrain", LevelView.merge_terrain(known, terrain)[5] == LevelView.T_DOORWAY)
	check("merge size mismatch", LevelView.merge_terrain(PackedByteArray(), terrain) == terrain)
	check("never seen stays none", LevelView.merge_terrain(known, terrain)[6] == LevelView.T_NONE)

	var view := LevelView.new()
	root.add_child(view)
	await process_frame
	var i := 5 * C + 10
	var t1 := filled(LevelView.T_STONE)
	t1[i] = LevelView.T_CORRIDOR
	view.apply(snap(t1))
	var t2 := filled(LevelView.T_STONE)
	t2[i] = LevelView.T_NONE
	view.apply(snap(t2))
	check("apply remembers", view._known[i] == LevelView.T_CORRIDOR, str(view._known[i]))
	view.apply(snap(t2, 2))
	check("level change resets known", view._known[i] == LevelView.T_NONE, str(view._known[i]))

	print("all passed" if fails == 0 else "%d failed" % fails)
	quit(1 if fails else 0)
