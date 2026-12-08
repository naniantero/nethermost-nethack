extends SceneTree
## Corridors through rock, through the real LevelView, from a fake Snapshot: a lit room,
## a doorway, an east–west corridor with the Hero in it, a diagonal step and an L-bend.
## Saves a screenshot. Needs a window (not --headless):
##   godot --path game -s res://tests/corridor_preview.gd -- /abs/shot.png [height back focus_x]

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
	main.bridge.snapshot.disconnect(main._on_snapshot) # later Core Snapshots would redraw the real Level

	var N := W * 21
	var terrain := PackedByteArray(); terrain.resize(N); terrain.fill(LevelView.T_STONE)
	var flags := PackedByteArray(); flags.resize(N)
	var gclass := PackedByteArray(); gclass.resize(N); gclass.fill(LevelView.G_TERRAIN)
	var color := PackedByteArray(); color.resize(N)
	var chars := PackedInt32Array(); chars.resize(N); chars.fill(46)
	var mons := PackedInt32Array(); mons.resize(N); mons.fill(-1)
	var set_t := func(x: int, y: int, t: int, f: int) -> void:
		terrain[y * W + x] = t
		flags[y * W + x] = f
	# Lit room x 4..16, y 3..10, doorway on the east wall.
	for y in range(3, 11):
		for x in range(4, 17):
			var edge := y == 3 or y == 10 or x == 4 or x == 16
			set_t.call(x, y, LevelView.T_WALL if edge else LevelView.T_FLOOR,
				LevelView.F_CANSEE | LevelView.F_LIT | LevelView.F_SEEN)
	set_t.call(16, 7, LevelView.T_DOORWAY, LevelView.F_CANSEE | LevelView.F_LIT | LevelView.F_SEEN)
	var corridor := []
	for x in range(17, 31):
		corridor.append(Vector2i(x, 7))
	corridor.append(Vector2i(31, 8)) # diagonal step
	for x in range(32, 39):
		corridor.append(Vector2i(x, 9))
	for y in range(5, 9):
		corridor.append(Vector2i(38, y)) # L-bend north
	for x in range(39, 45):
		corridor.append(Vector2i(x, 5))
	var hero := Vector2i(24, 7)
	for c in corridor:
		var near: bool = absi(c.x - hero.x) <= 1 and absi(c.y - hero.y) <= 1
		set_t.call(c.x, c.y, LevelView.T_CORRIDOR, LevelView.F_SEEN | (LevelView.F_CANSEE if near else 0))
		# Mark surrounding stone as seen, except past the unexplored eastern tip (44, 5).
		for dy in range(-1, 2):
			for dx in range(-1, 2):
				var nx: int = c.x + dx
				var ny: int = c.y + dy
				if terrain[ny * W + nx] == LevelView.T_STONE and not (nx == 45 and ny >= 4 and ny <= 6):
					flags[ny * W + nx] |= LevelView.F_SEEN | (LevelView.F_CANSEE if near else 0)
	var i := hero.y * W + hero.x
	gclass[i] = LevelView.G_MONSTER; mons[i] = pm("valkyrie"); chars[i] = 64; color[i] = 15

	var level: LevelView = main.level
	level.apply({"terrain": terrain, "flags": flags, "gclass": gclass, "color": color, "chars": chars,
		"monsters": mons, "lights": [], "hero": hero, "depth": 1, "dnum": 0})
	var rocks: int = level._blocks.rock.multimesh.instance_count
	var front: int = level._blocks.front_rock.multimesh.instance_count
	print("rock %d, front_rock %d" % [rocks, front])
	var cam: FollowCamera = main.cam
	var argv := OS.get_cmdline_user_args()
	cam.offset = Vector3(0, float(argv[1]), float(argv[2])) if argv.size() >= 3 else Vector3(0, 9, 7)
	var fx := float(argv[3]) if argv.size() >= 4 else 27.0
	cam.follow(Vector3(fx, 0, 7))
	for f in 90:
		await process_frame
	if argv.size() >= 1:
		root.get_texture().get_image().save_png(argv[0])
		print("wrote ", argv[0])
	main.bridge.save_and_stop()
	quit(0)
