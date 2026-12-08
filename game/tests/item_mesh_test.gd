extends SceneTree
## Unit tests for ItemMesh and LevelView item rendering:
## valid geometry, grounded on y = 0, unit normals, and MultiMesh + orb placement.
## Run: godot --headless --path game -s res://tests/item_mesh_test.gd

var fails := 0


func check(name: String, ok: bool, detail := "") -> void:
	print(("✅ " if ok else "❌ ") + name + ("" if detail == "" else " (" + detail + ")"))
	if not ok:
		fails += 1


func _check_item(kind: String) -> void:
	var mesh := ItemMesh.build(kind)
	check("%s has surface" % kind, mesh.get_surface_count() == 1)
	var arrays := mesh.surface_get_arrays(0)
	var verts: PackedVector3Array = arrays[Mesh.ARRAY_VERTEX]
	var norms: PackedVector3Array = arrays[Mesh.ARRAY_NORMAL]
	var cols: PackedColorArray = arrays[Mesh.ARRAY_COLOR]
	var tris := verts.size() / 3
	check("%s polygon count" % kind, tris >= 16 and tris < 400, "%d tris" % tris)
	check("%s arrays aligned" % kind, verts.size() == norms.size() and verts.size() == cols.size())
	var unit_ok := true
	var tinted := 0
	for i in verts.size():
		if not is_equal_approx(norms[i].length(), 1.0):
			unit_ok = false
		if cols[i].r > 0.5:
			tinted += 1
	check("%s unit normals" % kind, unit_ok)
	check("%s has tinted vertices" % kind, tinted > 0, "%d verts" % tinted)
	var aabb := mesh.get_aabb()
	check("%s grounded on y=0" % kind, absf(aabb.position.y) < 0.01, "min_y=%.3f" % aabb.position.y)
	check("%s fits readable tile scale" % kind,
		aabb.size.x <= 0.65 and aabb.size.z <= 0.65 and aabb.size.y >= 0.12 and aabb.size.y <= 0.60,
		str(aabb.size))


func _initialize() -> void:
	_run.call_deferred()


func _run() -> void:
	for kind: String in ItemMesh.PILOT_CHARS.values():
		_check_item(kind)

	# LevelView integration: pilot items become MultiMeshes + orbs, non-pilot stays Card.
	var v := LevelView.new()
	root.add_child(v)
	await process_frame
	var n := LevelView.COLS * LevelView.ROWS
	var terrain := PackedByteArray(); terrain.resize(n); terrain.fill(LevelView.T_FLOOR)
	var flags := PackedByteArray(); flags.resize(n); flags.fill(LevelView.F_CANSEE | LevelView.F_LIT | LevelView.F_SEEN)
	var gclass := PackedByteArray(); gclass.resize(n); gclass.fill(LevelView.G_TERRAIN)
	var color := PackedByteArray(); color.resize(n); color.fill(7)
	var chars := PackedInt32Array(); chars.resize(n); chars.fill(46)
	var mons := PackedInt32Array(); mons.resize(n); mons.fill(-1)

	# Place 2 potions (1 seen, 1 remembered), 1 scroll, 1 gold, 1 gem, 1 weapon, 1 armor, 1 wand ('/').
	var items := [
		[10, 5, 33, 1, LevelView.F_CANSEE | LevelView.F_LIT | LevelView.F_SEEN], # red '!' seen
		[11, 5, 33, 4, LevelView.F_SEEN],                                        # blue '!' remembered
		[12, 5, 63, 7, LevelView.F_CANSEE | LevelView.F_LIT | LevelView.F_SEEN], # '?'
		[13, 5, 36, 11, LevelView.F_CANSEE | LevelView.F_LIT | LevelView.F_SEEN],# '$'
		[14, 5, 42, 2, LevelView.F_CANSEE | LevelView.F_LIT | LevelView.F_SEEN], # '*'
		[15, 5, 41, 14, LevelView.F_CANSEE | LevelView.F_LIT | LevelView.F_SEEN],# ')'
		[16, 5, 91, 9, LevelView.F_CANSEE | LevelView.F_LIT | LevelView.F_SEEN], # '['
		[17, 5, 47, 6, LevelView.F_CANSEE | LevelView.F_LIT | LevelView.F_SEEN], # '/' non-pilot wand
	]
	for it in items:
		var idx: int = it[1] * LevelView.COLS + it[0]
		gclass[idx] = LevelView.G_OBJECT
		chars[idx] = it[2]
		color[idx] = it[3]
		flags[idx] = it[4]

	v.apply({"terrain": terrain, "flags": flags, "gclass": gclass, "color": color,
		"chars": chars, "monsters": mons, "lights": [], "hero": Vector2i(8, 5), "depth": 1, "dnum": 0})

	check("potion MultiMesh count == 2", v._items["potion"].multimesh.instance_count == 2)
	check("scroll MultiMesh count == 1", v._items["scroll"].multimesh.instance_count == 1)
	check("gold MultiMesh count == 1", v._items["gold"].multimesh.instance_count == 1)
	check("gem MultiMesh count == 1", v._items["gem"].multimesh.instance_count == 1)
	check("weapon MultiMesh count == 1", v._items["weapon"].multimesh.instance_count == 1)
	check("armor MultiMesh count == 1", v._items["armor"].multimesh.instance_count == 1)
	check("orb MultiMesh count == 7", v._item_orbs.multimesh.instance_count == 7)

	# Check custom data encoding for seen vs remembered items (headless MultiMesh doesn't retain GPU buffer).
	var cd_seen := LevelView.item_custom_data(1, true)
	var cd_rem := LevelView.item_custom_data(4, false)
	check("potion MultiMesh uses custom data", v._items["potion"].multimesh.use_custom_data)
	check("seen item custom_data.a == 1.0 and red > blue", is_equal_approx(cd_seen.a, 1.0) and cd_seen.r > cd_seen.b, str(cd_seen))
	check("remembered item custom_data.a == 0.0 and blue > red", is_equal_approx(cd_rem.a, 0.0) and cd_rem.b > cd_rem.r, str(cd_rem))

	# Only the non-pilot wand '/' should remain as a visible Card.
	var visible_cards := 0
	var card_text := ""
	for c in v._cards:
		if c.visible:
			visible_cards += 1
			card_text = c.text
	check("only non-pilot wand uses Card", visible_cards == 1 and card_text == "/",
		"%d cards (%s)" % [visible_cards, card_text])

	print("FAILS: %d" % fails)
	quit(0 if fails == 0 else 1)
