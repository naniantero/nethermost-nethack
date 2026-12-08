extends SceneTree
## TileCommands from hand-made Snapshots; no Core needed.
## Run: godot --headless --path game -s res://tests/tile_commands_test.gd

const W := LevelView.COLS
var fails := 0


func check(name: String, ok: bool, detail := "") -> void:
	print(("✅ " if ok else "❌ ") + name + ("" if detail == "" else " (" + detail + ")"))
	if not ok:
		fails += 1


## A floor room with the Hero at (10, 5).
func snapshot() -> Dictionary:
	var n := W * LevelView.ROWS
	var terrain := PackedByteArray(); terrain.resize(n); terrain.fill(LevelView.T_FLOOR)
	var gclass := PackedByteArray(); gclass.resize(n)
	var mons := PackedInt32Array(); mons.resize(n); mons.fill(-1)
	var glyphs := PackedInt32Array(); glyphs.resize(n); glyphs.fill(-1)
	return {"terrain": terrain, "gclass": gclass, "monsters": mons, "glyphs": glyphs, "hero": Vector2i(10, 5)}


func labels(entries: Array) -> Array:
	return entries.map(func(e): return e.label)


func keys(entries: Array, label: String) -> String:
	for e in entries:
		if e.label == label:
			return "".join(Array(e.keys).map(func(k): return char(k)))
	return "<none>"


func _initialize() -> void:
	var s := snapshot()
	var me := TileCommands.for_tile(s, Vector2i(10, 5))
	check("own Tile: search, pick up, pray, more", ["Pick up", "Search", "Pray", "More…"].all(
		func(l): return l in labels(me)), str(labels(me)))
	check("pray is Meta-p", keys(me, "Pray") == char(0xF0), keys(me, "Pray"))
	check("no stairs, no Go down", "Go down" not in labels(me))
	s.terrain[5 * W + 10] = LevelView.T_STAIRS_DOWN
	check("on stairs down: Go down first", labels(TileCommands.for_tile(s, Vector2i(10, 5)))[0] == "Go down")

	s = snapshot()
	s.monsters[5 * W + 11] = 0
	var east := TileCommands.for_tile(s, Vector2i(11, 5))
	check("monster east: Attack is F l", keys(east, "Attack") == "Fl", keys(east, "Attack"))
	check("monster: no plain Step", "Step" not in labels(east), str(labels(east)))

	s = snapshot()
	s.terrain[4 * W + 9] = LevelView.T_DOOR_CLOSED
	var nw := TileCommands.for_tile(s, Vector2i(9, 4))
	check("closed door north-west: Open is o y", keys(nw, "Open") == "oy", str(labels(nw)))
	check("closed door: Kick is ^D y", keys(nw, "Kick") == char(4) + "y")
	s.terrain[4 * W + 9] = LevelView.T_DOOR_OPEN
	check("open door: Close is c y", keys(TileCommands.for_tile(s, Vector2i(9, 4)), "Close") == "cy")

	s = snapshot()
	s.gclass[6 * W + 10] = LevelView.G_OBJECT
	check("object south: step and pick up is j ,", keys(TileCommands.for_tile(s, Vector2i(10, 6)), "Step, pick up") == "j,")

	var far := TileCommands.for_tile(s, Vector2i(20, 5))
	check("far Tile: Travel to it", far[0].get("travel") == Vector2i(20, 5), str(far[0]))
	check("far Tile, nothing there: no Go and pick up", "Go and pick up" not in labels(far))
	s.gclass[5 * W + 20] = LevelView.G_OBJECT
	var far_obj := TileCommands.for_tile(s, Vector2i(20, 5))
	var go: Dictionary = far_obj.filter(func(e): return e.label == "Go and pick up").front() if "Go and pick up" in labels(far_obj) else {}
	check("far object: Go and pick up travels there, then picks up", go.get("travel") == Vector2i(20, 5)
		and "".join(Array(go.get("then", [])).map(func(k): return char(k))) == ",", str(labels(far_obj)))
	check("hint: a far object's two first Commands", TileCommands.hint(s, Vector2i(20, 5)) == ["Go and pick up"],
		str(TileCommands.hint(s, Vector2i(20, 5))))
	check("hint: next to the Hero, no Travel or More", TileCommands.hint(s, Vector2i(10, 6)) == ["Step", "Step, pick up"],
		str(TileCommands.hint(s, Vector2i(10, 6))))
	var more: Array = far[-1].more
	check("More holds Items, Wear, Actions, Info", labels(more) == ["Items", "Wear", "Actions", "Info"])
	check("every ring fits 8", more.all(func(c): return c.more.size() <= 8))
	s = snapshot()
	check("describe: Hero is You", TileCommands.describe(s, s.hero) == "You")
	check("is_plain: floor", TileCommands.is_plain(s, Vector2i(11, 5)))
	check("is_plain: never the Hero's Tile", not TileCommands.is_plain(s, s.hero))
	s.gclass[5 * W + 11] = LevelView.G_MONSTER
	check("is_plain: not a monster", not TileCommands.is_plain(s, Vector2i(11, 5)))
	s.gclass[5 * W + 11] = LevelView.G_TERRAIN
	s.terrain[5 * W + 11] = LevelView.T_WALL
	check("is_plain: wall", TileCommands.is_plain(s, Vector2i(11, 5)))
	s.gclass[5 * W + 11] = LevelView.G_UNEXPLORED
	s.terrain[5 * W + 11] = LevelView.T_DOOR_OPEN
	check("is_plain: unexplored", TileCommands.is_plain(s, Vector2i(11, 5)))
	# A stale Glyph on an unexplored Tile (left from the previous Level) names nothing.
	# 5000 is never looked up: the bridge's tables exist only once a game runs.
	s = snapshot()
	s.gclass[5 * W + 11] = LevelView.G_UNEXPLORED
	s.glyphs[5 * W + 11] = 5000
	check("describe: unexplored Tile is nameless even with a stale Glyph", TileCommands.describe(s, Vector2i(11, 5)) == "")
	print("all passed" if fails == 0 else "%d failed" % fails)
	quit(1 if fails else 0)
