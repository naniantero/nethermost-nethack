extends SceneTree
## Tests animated point-and-click travel: step-by-step Snapshots from the Core,
## smooth tile-by-tile Hero playback, flushing on interruption, and the
## animate_movement toggle.
## Run: godot --headless --path game -s res://tests/travel_anim_test.gd

const RT := "user://test_travel_anim"
var fails := 0
var main: Node
var snap: Dictionary
var batch: Array[Dictionary] = []
var count := 0


func check(label: String, ok: bool, detail := "") -> void:
	print(("✅ " if ok else "❌ ") + label + ("" if detail == "" else " (" + detail + ")"))
	if not ok:
		fails += 1


func _on_snapshot(s: Dictionary) -> void:
	snap = s
	batch.append(s)
	count += 1


func next_final_snapshot(timeout := 5.0) -> bool:
	var before := count
	var end := Time.get_ticks_msec() + int(timeout * 1000)
	while (count == before or snap.get("step", false)) and Time.get_ticks_msec() < end:
		await process_frame
	return count != before and not snap.get("step", false)


func _wipe(path: String) -> void:
	var d := DirAccess.open(path)
	if not d:
		return
	d.list_dir_begin()
	var name := d.get_next()
	while name != "":
		var full := path + "/" + name
		if d.current_is_dir():
			_wipe(full)
		DirAccess.remove_absolute(full)
		name = d.get_next()


func _farthest_floor(s: Dictionary, from: Vector2i) -> Vector2i:
	var best := 0
	var target := Vector2i(-1, -1)
	for i in s.terrain.size():
		var p := Vector2i(i % 80, i / 80)
		var d := maxi(absi(p.x - from.x), absi(p.y - from.y))
		if s.terrain[i] == LevelView.T_FLOOR and (s.flags[i] & LevelView.F_CANSEE) and s.monsters[i] < 0 and d > best:
			best = d
			target = p
	return target


func _init() -> void:
	call_deferred("_run")


func _run() -> void:
	_wipe(RT)
	main = (load("res://main.tscn") as PackedScene).instantiate()
	main.runtime_dir = RT
	root.add_child(main)
	main.bridge.snapshot.connect(_on_snapshot)

	var ok := await next_final_snapshot()
	check("Core starts", ok)
	if not ok:
		quit(1)
		return

	# 1. Animated multi-step travel via send_click.
	var start: Vector2i = snap.hero
	var target := _farthest_floor(snap, start)
	check("found distant floor tile", target.x >= 0 and maxi(absi(target.x - start.x), absi(target.y - start.y)) >= 3,
		"%s -> %s" % [start, target])

	batch.clear()
	main.bridge.send_click(target.x, target.y)
	await next_final_snapshot()
	# If interrupted on step 1 (e.g. pet in the way), try once more from new spot.
	if batch.size() < 2:
		start = snap.hero
		target = _farthest_floor(snap, start)
		batch.clear()
		main.bridge.send_click(target.x, target.y)
		await next_final_snapshot()

	var step_count := 0
	var prev := start
	var contiguous := true
	for s in batch:
		if s.get("step", false):
			step_count += 1
		var d := maxi(absi(s.hero.x - prev.x), absi(s.hero.y - prev.y))
		if d > 1:
			contiguous = false
		prev = s.hero
	check("travel emits intermediate step Snapshots", step_count >= 1,
		"batch=%d steps=%d %s->%s" % [batch.size(), step_count, start, snap.hero])
	check("final Snapshot is not marked step", not batch[batch.size() - 1].get("step", false))
	check("each step moves at most 1 Tile", contiguous, "batch=%d" % batch.size())
	check("main queues steps for playback", main.is_stepping())

	# Hero should be near start+1, not teleported to destination yet.
	var drawn_early: Vector3 = main.level.hero_drawn_position()
	var dest_v := Vector3(snap.hero.x, 0, snap.hero.y)
	check("Hero has not teleported to destination on frame 1",
		drawn_early.distance_to(dest_v) > 0.9,
		"drawn=%s dest=%s" % [drawn_early, dest_v])

	# Wait for step playback + final tween to finish.
	var deadline := Time.get_ticks_msec() + 5000
	while main.is_stepping() and Time.get_ticks_msec() < deadline:
		await process_frame
	check("step playback finishes", not main.is_stepping())
	await create_timer(main.TRAVEL_STEP + 0.08).timeout
	var drawn_end: Vector3 = main.level.hero_drawn_position()
	check("Hero reaches destination after animation",
		drawn_end.distance_to(dest_v) < 0.05,
		"drawn=%s dest=%s" % [drawn_end, dest_v])

	# 2. Interrupting mid-walk flushes immediately.
	var start2: Vector2i = snap.hero
	var target2 := _farthest_floor(snap, start2)
	batch.clear()
	main.bridge.send_click(target2.x, target2.y)
	await next_final_snapshot()
	if main.is_stepping():
		main.flush_steps()
		check("flush_steps stops stepping", not main.is_stepping())
		check("flush_steps moves level hero to final tile",
			main.level._hero_tile == snap.hero,
			"%s vs %s" % [main.level._hero_tile, snap.hero])

	# 3. animate_movement = false snaps immediately (no step queue, no walk tween).
	main.animate_movement = false
	var start3: Vector2i = snap.hero
	var target3 := _farthest_floor(snap, start3)
	batch.clear()
	main.bridge.send_click(target3.x, target3.y)
	await next_final_snapshot()
	check("animate_movement=false does not queue steps", not main.is_stepping())
	var dest3 := Vector3(snap.hero.x, 0, snap.hero.y)
	check("animate_movement=false snaps Hero immediately",
		main.level.hero_drawn_position().distance_to(dest3) < 0.01,
		"drawn=%s dest=%s" % [main.level.hero_drawn_position(), dest3])

	main.bridge.save_and_stop()
	print("all passed" if fails == 0 else "%d failed" % fails)
	quit(0 if fails == 0 else 1)
