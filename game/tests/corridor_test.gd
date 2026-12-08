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


func kind(name: String, t: PackedByteArray, x: int, y: int, want: String) -> void:
	var got := LevelView.rock_kind(t, x, y)
	check(name, got == want, "%s at (%d, %d), want %s" % [got, x, y, want])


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
	view.apply(snap(t2, 1))
	check("coming back remembers the Level", view._known[i] == LevelView.T_CORRIDOR, str(view._known[i]))
	view.apply(snap(t2, 1, 4))
	check("dnum change alone resets known", view._known[i] == LevelView.T_NONE, str(view._known[i]))
	view.apply(snap(t1, 2))
	view.reset() # a new game in the same process: same (dnum, depth), different Level
	view.apply(snap(t2, 2))
	check("reset forgets the Level", view._known[i] == LevelView.T_NONE, str(view._known[i]))
	check("reset snaps the fog", view._fog_blend == 1.0, str(view._fog_blend))
	view.apply(snap(t2, 1))
	check("reset forgets other Levels", view._known[i] == LevelView.T_NONE, str(view._known[i]))
	# A teleport to the end of a corridor never seen: the Hero's Tile is known as stone.
	var tt := filled(LevelView.T_STONE)
	for x in range(10, 15):
		tt[5 * C + x] = LevelView.T_CORRIDOR
	var st := snap(tt, 5)
	st.hero = Vector2i(15, 5)
	view.apply(st)
	var hk: int = view._known[5 * C + 15]
	check("Hero Tile is never stone", hk == LevelView.T_NONE, str(hk))
	check("no rock on the Hero", LevelView.rock_kind(view._known, 15, 5) == "")
	check("rock south of the Hero is cut", LevelView.rock_kind(view._known, 15, 6) == "front_rock")
	var tg := filled(LevelView.T_STONE)
	for x in range(10, 15):
		tg[5 * C + x] = LevelView.T_CORRIDOR
	view.apply(snap(tg, 3))
	var rock_n: int = view._blocks.rock.multimesh.instance_count + view._blocks.front_rock.multimesh.instance_count
	var ground_n: int = view._blocks.corridor.multimesh.instance_count
	check("rock Tiles get ground under them", rock_n > 0 and ground_n == 5 + rock_n, "%d ground, %d rock" % [ground_n, rock_n])

	var t := filled(LevelView.T_STONE)
	for x in range(10, 15):
		t[5 * C + x] = LevelView.T_CORRIDOR
	kind("north of corridor is rock", t, 12, 4, "rock")
	kind("south of corridor is front_rock", t, 12, 6, "front_rock")
	kind("end of corridor is rock", t, 15, 5, "rock")
	kind("far stone is nothing", t, 12, 8, "")
	kind("non-stone is nothing", t, 12, 5, "")
	t = filled(LevelView.T_STONE)
	t[10 * C + 20] = LevelView.T_CORRIDOR
	t[11 * C + 21] = LevelView.T_CORRIDOR
	kind("diagonal step is cut (upper)", t, 21, 10, "front_rock")
	kind("diagonal step is cut (lower)", t, 20, 11, "front_rock")
	t = filled(LevelView.T_STONE)
	t[11 * C + 30] = LevelView.T_CORRIDOR
	t[11 * C + 31] = LevelView.T_CORRIDOR
	t[10 * C + 31] = LevelView.T_CORRIDOR
	kind("L-bend corner stays rock", t, 30, 10, "rock")
	t = filled(LevelView.T_STONE)
	t[6 * C + 13] = LevelView.T_CORRIDOR
	t[5 * C + 12] = LevelView.T_NONE # a glyph on ground never seen
	kind("stone south of a glyph is front_rock", t, 12, 6, "front_rock")
	t = filled(LevelView.T_STONE)
	for x in range(0, 4):
		t[x] = LevelView.T_CORRIDOR
	kind("border corridor", t, 0, 1, "front_rock")
	kind("border: out of bounds is nothing", t, -1, 0, "")
	kind("border: corridor end at the edge", t, 4, 0, "rock")

	# Unseen stone beside a corridor is unexplored, not a dead-end rock wall.
	var tu := filled(LevelView.T_STONE)
	var fu := filled(0)
	for x in range(10, 14):
		tu[5 * C + x] = LevelView.T_CORRIDOR
		fu[5 * C + x] = LevelView.F_SEEN | LevelView.F_CANSEE
	fu[4 * C + 12] = LevelView.F_SEEN # seen north rock wall
	fu[6 * C + 12] = LevelView.F_SEEN # seen south rock wall
	check("seen stone beside corridor is rock", LevelView.rock_kind(tu, 12, 4, fu) == "rock")
	check("seen stone south of corridor is front_rock", LevelView.rock_kind(tu, 12, 6, fu) == "front_rock")
	check("unseen stone ahead of corridor is nothing", LevelView.rock_kind(tu, 14, 5, fu) == "")
	fu[5 * C + 14] = LevelView.F_SEEN # hero steps closer and sees it really is solid rock
	check("seen stone at dead end is rock", LevelView.rock_kind(tu, 14, 5, fu) == "rock")

	print("all passed" if fails == 0 else "%d failed" % fails)
	quit(1 if fails else 0)
