extends SceneTree
## Renders a lit room with all 15 3D item meshes in multiple NetHack colors
## and saves a screenshot for visual inspection.
## Run: godot --path game -s res://tests/item_preview.gd -- /abs/items.png

const W := 80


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
	main.bridge.snapshot.disconnect(main._on_snapshot)

	var N := W * 21
	var terrain := PackedByteArray(); terrain.resize(N); terrain.fill(LevelView.T_STONE)
	var flags := PackedByteArray(); flags.resize(N)
	var gclass := PackedByteArray(); gclass.resize(N); gclass.fill(LevelView.G_TERRAIN)
	var color := PackedByteArray(); color.resize(N)
	var chars := PackedInt32Array(); chars.resize(N); chars.fill(46)
	var mons := PackedInt32Array(); mons.resize(N); mons.fill(-1)

	for y in range(3, 11):
		for x in range(4, 15):
			var edge := y == 3 or y == 10 or x == 4 or x == 14
			var idx := y * W + x
			terrain[idx] = LevelView.T_WALL if edge else LevelView.T_FLOOR
			flags[idx] = LevelView.F_CANSEE | LevelView.F_LIT | LevelView.F_SEEN

	var hero := Vector2i(6, 7)
	var hi := hero.y * W + hero.x
	gclass[hi] = LevelView.G_MONSTER; mons[hi] = pm("valkyrie"); chars[hi] = 64; color[hi] = 15

	# Row 1 (y=5): pilot 6 — potion, scroll, gold, gem, weapon, armor.
	# Row 2 (y=7): new 6 — wand, ring, amulet, food, tool, spellbook.
	# Row 3 (y=8): heavy 3 + remembered contrast — rock, ball, chain, remembered red potion.
	var showcase := [
		[6, 5, 33, 1, true],   # red potion
		[7, 5, 63, 7, true],   # white scroll
		[8, 5, 36, 11, true],  # gold pile
		[9, 5, 42, 10, true],  # emerald gem
		[10, 5, 41, 14, true], # cyan/silver weapon
		[11, 5, 91, 9, true],  # orange/bronze armor
		[7, 7, 47, 6, true],   # cyan wand
		[8, 7, 61, 11, true],  # gold ring
		[9, 7, 34, 13, true],  # magenta amulet
		[10, 7, 37, 3, true],  # brown food ration
		[11, 7, 40, 3, true],  # brown iron-banded chest (tool)
		[12, 7, 43, 5, true],  # purple spellbook
		[7, 8, 96, 7, true],   # grey boulder (rock)
		[9, 8, 48, 0, true],   # iron ball
		[11, 8, 95, 7, true],  # iron chain
		[12, 8, 33, 1, false], # remembered red potion (dim)
	]
	for it in showcase:
		var idx: int = it[1] * W + it[0]
		gclass[idx] = LevelView.G_OBJECT
		chars[idx] = it[2]
		color[idx] = it[3]
		if not it[4]:
			flags[idx] = LevelView.F_SEEN

	var level: LevelView = main.level
	level.apply({"terrain": terrain, "flags": flags, "gclass": gclass, "color": color, "chars": chars,
		"monsters": mons, "lights": [], "hero": hero, "depth": 1, "dnum": 0})

	var cam: FollowCamera = main.cam
	var argv := OS.get_cmdline_user_args()
	cam.offset = Vector3(0, 5.2, 4.4)
	cam.follow(Vector3(9.0, 0, 6.7))
	for f in 45:
		await process_frame
	if argv.size() >= 1:
		root.get_texture().get_image().save_png(argv[0])
		print("wrote ", argv[0])
	main.bridge.save_and_stop()
	quit(0)
