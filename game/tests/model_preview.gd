extends SceneTree
## Every monster model side by side in a lit room, through the real LevelView,
## from a fake Snapshot; saves a screenshot. Needs a window (not --headless):
##   OUT=/abs/shot.png godot --path game -s res://tests/model_preview.gd [-- height back]
## Waits for the Core's first Snapshot, since monster names come from the Core.

const W := 80
const PER_ROW := 11


func pm(name: String) -> int:
	for i in 400:
		if NetHackBridge.monster_name(i) == name:
			return i
	return -1


func _initialize() -> void:
	_run.call_deferred()


func _run() -> void:
	var main: Node = load("res://main.tscn").instantiate()
	main.runtime_dir = "user://preview_runtime"
	root.add_child(main)
	var got := [false]
	main.bridge.snapshot.connect(func(_s): got[0] = true)
	while not got[0]:
		await process_frame
	await process_frame
	main.bridge.snapshot.disconnect(main._on_snapshot) # later Core Snapshots would redraw the real Level

	var ids := []
	for f in DirAccess.get_files_at("res://models/monsters"):
		if f.ends_with(".glb"):
			ids.append(f.get_basename())
	ids.sort()
	var rows := ceili(ids.size() / float(PER_ROW))
	var x0 := 30
	var y0 := 2
	var x1 := x0 + PER_ROW * 2 + 1
	var y1 := y0 + rows * 2 + 3
	var N := W * 21
	var terrain := PackedByteArray(); terrain.resize(N); terrain.fill(LevelView.T_STONE)
	var flags := PackedByteArray(); flags.resize(N)
	var gclass := PackedByteArray(); gclass.resize(N); gclass.fill(LevelView.G_TERRAIN)
	var color := PackedByteArray(); color.resize(N)
	var chars := PackedInt32Array(); chars.resize(N); chars.fill(46)
	var mons := PackedInt32Array(); mons.resize(N); mons.fill(-1)
	for y in range(y0, y1 + 1):
		for x in range(x0, x1 + 1):
			var i := y * W + x
			var edge := y == y0 or y == y1 or x == x0 or x == x1
			terrain[i] = LevelView.T_WALL if edge else LevelView.T_FLOOR
			flags[i] = LevelView.F_CANSEE | LevelView.F_LIT | LevelView.F_SEEN
	var hero := Vector2i((x0 + x1) / 2, y1 - 1)
	var put := func(at: Vector2i, mon: int, ch: int) -> void:
		var i := at.y * W + at.x
		gclass[i] = LevelView.G_MONSTER; mons[i] = mon; chars[i] = ch; color[i] = 15
	put.call(hero, pm("valkyrie"), 64)
	var missing := []
	for k in ids.size():
		var mon := pm(ids[k].replace("_", " "))
		if mon < 0:
			missing.append(ids[k])
			continue
		put.call(Vector2i(x0 + 2 + (k % PER_ROW) * 2, y0 + 2 + (k / PER_ROW) * 2), mon, 63)
	if missing:
		print("❌ no species named ", missing)
	var level: LevelView = main.level
	level.apply({"terrain": terrain, "flags": flags, "gclass": gclass, "color": color, "chars": chars,
		"monsters": mons, "lights": [], "hero": hero, "depth": 1})
	var shown := 0
	for id in level._models:
		shown += level._models[id].filter(func(m): return m.visible).size()
	print("%s %d of %d models shown" % ["✅" if shown == ids.size() else "❌", shown, ids.size()])
	var cam: FollowCamera = main.cam
	var argv := OS.get_cmdline_user_args()
	cam.offset = Vector3(0, float(argv[0]), float(argv[1])) if argv.size() >= 2 else Vector3(0, 9, 7)
	cam.follow(Vector3((x0 + x1) / 2.0, 0, (y0 + y1) / 2.0))
	for f in 90:
		await process_frame
	var out := OS.get_environment("OUT")
	if out != "":
		root.get_texture().get_image().save_png(out)
		print("wrote ", out)
	main.bridge.save_and_stop()
	quit(0)
