extends SceneTree
## Headless smoke test of the Godot milestone, in a fresh runtime dir:
## the Core starts, a key moves the Hero, a click travels, lit areas get
## lights, messages reach the on-screen log, menus open and answer, the
## Command ring answers mouse, touch and gamepad, quitting does a Background
## save.
## Run: godot --headless --path game -s res://tests/smoke_test.gd

const RT := "user://test_runtime"
var fails := 0
var main: Node
var snap: Dictionary


func check(name: String, ok: bool, detail := "") -> void:
	print(("✅ " if ok else "❌ ") + name + ("" if detail == "" else " (" + detail + ")"))
	if not ok:
		fails += 1


var count := 0
var said := [] # every message the Core sent, oldest first
var asked := "" # the last Snapshot's prompt


func _on_snapshot(s: Dictionary) -> void:
	snap = s
	count += 1
	said.append_array(s.messages)
	asked = s.prompt


## Wait for the next final Snapshot (and any travel step playback); false on timeout.
func next_snapshot(timeout := 5.0) -> bool:
	var before := count
	var end := Time.get_ticks_msec() + int(timeout * 1000)
	while (count == before or snap.get("step", false) or main.is_stepping()) and Time.get_ticks_msec() < end:
		await process_frame
	return count != before and not snap.get("step", false) and not main.is_stepping()


## Waits for Snapshots until `cond` holds, at most `n` of them.
func _until(cond: Callable, n := 4) -> void:
	for i in n:
		if not await next_snapshot() or cond.call():
			return


func _key(unicode: int, keycode := KEY_NONE) -> InputEventKey:
	var e := InputEventKey.new()
	e.pressed = true
	e.unicode = unicode
	e.keycode = keycode
	return e


func _mouse(at: Vector2, button: int, pressed: bool) -> InputEventMouseButton:
	var e := InputEventMouseButton.new()
	e.position = at
	e.button_index = button
	e.pressed = pressed
	return e


func _touch(at: Vector2, pressed: bool) -> InputEventScreenTouch:
	var e := InputEventScreenTouch.new()
	e.position = at
	e.pressed = pressed
	return e


func _drag(at: Vector2) -> InputEventScreenDrag:
	var e := InputEventScreenDrag.new()
	e.position = at
	return e


func _pad_button(b: int, pressed: bool) -> void:
	var e := InputEventJoypadButton.new()
	e.button_index = b
	e.pressed = pressed
	Input.parse_input_event(e)
	await process_frame
	await process_frame


func _pad_stick(v: Vector2) -> void:
	for axis in [[JOY_AXIS_RIGHT_X, v.x], [JOY_AXIS_RIGHT_Y, v.y]]:
		var e := InputEventJoypadMotion.new()
		e.axis = axis[0]
		e.axis_value = axis[1]
		Input.parse_input_event(e)
	await process_frame
	await process_frame


func _left_stick(v: Vector2) -> void:
	for axis in [[JOY_AXIS_LEFT_X, v.x], [JOY_AXIS_LEFT_Y, v.y]]:
		var e := InputEventJoypadMotion.new()
		e.axis = axis[0]
		e.axis_value = axis[1]
		Input.parse_input_event(e)
	await process_frame
	await process_frame


## Push the right stick towards ring entry k.
func _pad_aim(ring: RadialMenu, k: int) -> void:
	await _pad_stick((ring.entry_point(k) - ring._center).normalized())


func _glyph_named(name: String) -> int:
	for g in 20000:
		if NetHackBridge.glyph_name(g) == name:
			return g
	return -1


func _motion(at: Vector2) -> InputEventMouseMotion:
	var e := InputEventMouseMotion.new()
	e.position = at
	return e


func _initialize() -> void:
	_run.call_deferred()


func _run() -> void:
	if DirAccess.dir_exists_absolute(RT): # fresh game every run
		OS.move_to_trash(ProjectSettings.globalize_path(RT))
	main = load("res://main.tscn").instantiate()
	main.runtime_dir = RT
	root.add_child(main)
	main.bridge.snapshot.connect(_on_snapshot)
	check("Core starts and publishes a Snapshot", await next_snapshot())
	# Skip any --More-- style waits until the map has the Hero.
	var start: Vector2i = snap.hero
	check("Hero is on the Level", start.x > 0, str(start))
	check("snapshot has dnum", snap.has("dnum") and snap.dnum is int, str(snap.get("dnum")))
	var names := []
	for i in snap.monsters.size():
		if snap.monsters[i] >= 0:
			names.append(NetHackBridge.monster_name(snap.monsters[i]))
	check("monsters carry their species", names.size() >= 2 and not "" in names, str(names))
	var tame := false
	for i in snap.glyphs.size():
		var nm := NetHackBridge.glyph_name(snap.glyphs[i])
		if snap.monsters[i] >= 0 and Vector2i(i % 80, i / 80) != snap.hero and nm.begins_with("tame "):
			tame = true
	check("pet is named tame", tame)
	check("odd glyphs are nameless", NetHackBridge.glyph_name(-1) == "" and NetHackBridge.glyph_name(999999) == "")
	check("snapshot has hero HP", snap.get("hp") is int and snap.hp > 0 and snap.hp_max >= snap.hp,
		"%s/%s" % [snap.get("hp"), snap.get("hp_max")])
	check("snapshot has events", snap.get("events") is Array, str(snap.get("events")))
	check("HP bar shows", main.hud_hp.visible)
	check("vitals show the Hero's HP", main.vitals.hp_text() == "%d / %d" % [snap.hp, snap.hp_max], main.vitals.hp_text())
	check("level info shows the Dlvl", main.level_info.values().dlvl == "Dlvl 1", str(main.level_info.values()))
	var st: Dictionary = snap.get("status", {})
	check("status line reaches the Snapshot", st.get("hp", "").begins_with("HP:") and st.get("str", "").begins_with("St:") and st.get("leveldesc", "").begins_with("Dlvl"), str(st))
	# HUD data (phase 1): the Valkyrie's wielded spear, spells, status details.
	var invent: Array = snap.get("invent", [])
	var spear: Dictionary = invent[0] if invent.size() > 0 and invent[0] is Dictionary else {}
	check("invent carries the wielded spear", spear.get("letter") == "a" and spear.get("class") == ")"
		and spear.get("slot") == "weapon" and spear.get("quantity") == 1 and spear.get("buc") in ["blessed", "uncursed"]
		and spear.get("glyph_ch") == ")" and spear.get("glyph") is int and spear.get("glyph_color") is int
		and String(spear.get("name", "")).contains("spear"), str(spear))
	check("spells is an Array (a Valkyrie knows none)", snap.get("spells") is Array and snap.spells.is_empty(), str(snap.get("spells")))
	var hp_info: Dictionary = snap.get("status_info", {}).get("hp", {})
	check("status_info keeps colour, percent, change", hp_info.get("color") is int and hp_info.get("percent") is int
		and hp_info.get("change") is int, str(hp_info))
	check("conditions is a list", snap.get("conditions") is PackedStringArray, str(snap.get("conditions")))
	# HUD phase 2: the XP bar needs the Core's progress percent, sent only with a percent rule.
	var exp_info: Dictionary = snap.get("status_info", {}).get("exp", {})
	check("experience shows with its progress percent", st.get("exp", "") != "" and exp_info.get("percent") is int
		and exp_info.percent >= 0 and exp_info.percent <= 100 and exp_info.get("color", -1) >= 0, "%s %s" % [st, exp_info])
	var corpses_ok := NetHackBridge.corpse_species(-1) == -1
	for g in snap.glyphs:
		if NetHackBridge.glyph_name(g).ends_with(" corpse") and NetHackBridge.corpse_species(g) < 0:
			corpses_ok = false
	var jc := _glyph_named("jackal corpse")
	corpses_ok = corpses_ok and jc >= 0 and NetHackBridge.monster_name(NetHackBridge.corpse_species(jc)) == "jackal"
	check("corpse glyphs name their species", corpses_ok)
	var dogs: Array = main.level._models.get("little_dog", [])
	check("the little dog is a model, not a Card", "little dog" not in names
		or dogs.any(func(m): return m.visible), "%d instances" % dogs.size())

	# Key: try each direction until the Hero moves.
	var moved := false
	for k in "hjklyubn":
		main.bridge.send_key(k.unicode_at(0))
		await next_snapshot()
		if snap.hero != start:
			moved = true
			break
	check("a key moves the Hero", moved, "%s -> %s" % [start, snap.hero])
	# Live scan: a visible stairs Tile, unless the pet has stepped onto it.
	# Glyph table: the stair glyphs exist even when the layout hides them.
	# Names are NetHack's S_upstair / S_dnstair explanations (defsym.h).
	var stairs := false
	for i in snap.glyphs.size():
		if (snap.terrain[i] == LevelView.T_STAIRS_UP or snap.terrain[i] == LevelView.T_STAIRS_DOWN) \
				and snap.gclass[i] == LevelView.G_TERRAIN \
				and "staircase" in NetHackBridge.glyph_name(snap.glyphs[i]):
			stairs = true
	stairs = stairs or (_glyph_named("staircase up") >= 0 and _glyph_named("staircase down") >= 0)
	check("stairs are named", stairs)

	# Click: travel to the farthest floor Tile in view.
	var here: Vector2i = snap.hero
	var target := Vector2i(-1, -1)
	var best := 0
	for i in snap.terrain.size():
		var p := Vector2i(i % 80, i / 80)
		var d := absi(p.x - here.x) + absi(p.y - here.y)
		if snap.terrain[i] == LevelView.T_FLOOR and snap.flags[i] & LevelView.F_CANSEE and d > best:
			best = d
			target = p
	if target.x < 0:
		check("click travels", false, "no floor in view")
	else:
		# The key move may have stepped onto a pile ("Things that are here"
		# menu), which would swallow the click.
		if main.menu.is_open():
			root.push_input(_key(0, KEY_ESCAPE))
			await next_snapshot()
		# A pet in the way or a monster attack stops travel before its first
		# step; click again then.
		for tries in 5:
			main.bridge.send_click(target.x, target.y)
			for i in 10:
				if not await next_snapshot(1.0) or snap.hero == target:
					break
			if snap.hero != here:
				break
		check("click travels toward the Tile", snap.hero != here,
			"%s -> %s, target %s" % [here, snap.hero, target])

	var lit := 0
	for i in snap.flags.size():
		if snap.flags[i] & LevelView.F_LIT and snap.flags[i] & LevelView.F_SEEN:
			lit += 1
	var lights := 0
	var casters := 0
	for l in main.level._lights:
		lights += 1 if l.visible else 0
		casters += 1 if l.visible and l.shadow_enabled else 0
	var want_torches := LightLayout.torches(main.level._known, snap.flags).size()
	check("lit area gets its torches", lights >= want_torches and (want_torches == 0 or lights > 0),
		"%d lit tiles, %d lights, %d torches" % [lit, lights, want_torches])
	var most: int = snap.lights.size() + LevelView.TORCH_SHADOWS
	check("shadow casters bounded", casters <= most,
		"%d casters, %d sources + torch shadows" % [casters, most])
	var off_wall := []
	var shown_torches := 0
	for tr in main.level._torches:
		if not tr.visible:
			continue
		shown_torches += 1
		# The torch hangs on the wall face, its +Z into the room: step back into the wall.
		var p: Vector3 = tr.position - tr.basis.z * 0.1
		var w := Vector2i(roundi(p.x), roundi(p.z))
		if snap.terrain[w.y * LevelView.COLS + w.x] != LevelView.T_WALL:
			off_wall.append(w)
	check("torches on lit walls", off_wall.is_empty(), "%d torches, off wall: %s" % [shown_torches, off_wall])

	var shown: Array = main.messages.lines()
	check("messages from the Core show in the log", said.size() > 0
		and shown == said.slice(-shown.size()) and shown.size() == mini(said.size(), MessageLog.max_lines()),
		"%d sent, log %s" % [said.size(), shown])
	check("the prompt shows until answered", main.messages.prompt_text() == asked, asked)

	# Menu: `i` lists the Hero's items; a letter picks one (the Core answers
	# with that item's actions, another menu); Esc closes it.
	main.bridge.send_key("i".unicode_at(0))
	await next_snapshot()
	var inv: Array = main.menu.lines()
	check("i opens a menu of the Hero's items", main.menu.is_open()
		and inv.any(func(t): return "dagger" in t), str(inv))
	var items: Array = snap.get("menu", {}).get("items", [])
	var has_glyph := items.any(func(it): return it.get("is_object", false) and it.get("glyph_ch", "") != "")
	var headings: Array = items.filter(func(it): return not it.selectable)
	check("item lines carry object glyphs", has_glyph
		and headings.all(func(it): return not it.get("is_object", true)), str(items))
	check("i shows the grid", main.menu.is_grid(), "")
	var first := ""
	for it in snap.get("menu", {}).get("items", []):
		if it.selectable:
			first = it.letter
			break
	root.push_input(_key(first.unicode_at(0) if first != "" else 0))
	await next_snapshot()
	var acts: Array = main.menu.lines()
	check("a letter picks the item", main.menu.is_open() and acts != inv, str(acts))
	check("a Menu without items stays a list", not main.menu.is_grid(), str(acts))
	root.push_input(_key(0, KEY_ESCAPE))
	await next_snapshot()
	check("Esc closes the menu", not main.menu.is_open() and snap.menu.is_empty(), str(snap.menu))
	main.bridge.send_key("d".unicode_at(0))
	await next_snapshot()
	check("d opens the item menu, no text prompt", main.menu.is_open() and asked == ""
		and main.menu.lines().any(func(t): return "dagger" in t), "%s %s" % [asked, main.menu.lines()])
	root.push_input(_key(0, KEY_ESCAPE))
	await next_snapshot()
	# `w` lists "- bare hands": a tile without a Glyph that still picks.
	main.bridge.send_key("w".unicode_at(0))
	await next_snapshot()
	var bare: Array = snap.get("menu", {}).get("items", []).filter(
		func(it): return it.selectable and it.glyph_ch == "")
	check("w: a line without a Glyph is a tile in the grid", main.menu.is_grid() and not bare.is_empty()
		and bare.all(func(it): return main.menu._rows[snap.menu.items.find(it)] is PanelContainer), str(main.menu.lines()))
	root.push_input(_key(0, KEY_ESCAPE))
	await next_snapshot()
	# `D`, All types: a many-pick item grid. One tap marks a tile once, even
	# with the mouse press Godot makes from the touch.
	main.bridge.send_key("D".unicode_at(0))
	await next_snapshot()
	root.push_input(_key("a".unicode_at(0)))
	root.push_input(_key(0, KEY_ENTER))
	await next_snapshot()
	var tile_i := -1
	for i in main.menu._items.size():
		if main.menu._items[i].selectable:
			tile_i = i
			break
	check("D, All types: a many-pick item grid", main.menu.is_grid() and main.menu._how == MenuOverlay.pick_any()
		and tile_i >= 0, str(main.menu.lines()))
	if tile_i >= 0:
		# Headless, the viewport is 64 px: the tile is off screen, so its own
		# input signal gets the events, as a real tap would deliver them.
		var tile: Control = main.menu._rows[tile_i]
		tile.gui_input.emit(_touch(Vector2(5, 5), true))
		var emu := _mouse(Vector2(5, 5), MOUSE_BUTTON_LEFT, true)
		emu.device = InputEvent.DEVICE_ID_EMULATION
		tile.gui_input.emit(emu)
		check("a tap marks a grid tile once", main.menu._selected[tile_i], str(main.menu.lines()[tile_i]))
	root.push_input(_key(0, KEY_ESCAPE))
	await next_snapshot()

	# Command ring on the Hero's own Tile: hold, drag to Inventory, release.
	for f in 60: # let the camera settle on the Hero
		await process_frame
	var me: Vector2 = main.cam.unproject_position(Vector3(snap.hero.x, 0, snap.hero.y))
	root.push_input(_mouse(me, MOUSE_BUTTON_RIGHT, true))
	var ring: RadialMenu = main.ring
	check("right button opens the Command ring", ring.is_open() and "Search" in ring.labels(), str(ring.labels()))
	var at := ring.entry_point(ring.labels().find("Inventory"))
	root.push_input(_motion(at))
	root.push_input(_mouse(at, MOUSE_BUTTON_RIGHT, false))
	await next_snapshot()
	check("drag and release picks: Inventory opens", not ring.is_open() and main.menu.is_open()
		and main.menu.lines().any(func(t): return "dagger" in t), str(main.menu.lines()))
	root.push_input(_key(0, KEY_ESCAPE))
	await next_snapshot()
	# Click mode: release in the middle keeps it open; More… opens a sub-ring.
	root.push_input(_mouse(me, MOUSE_BUTTON_RIGHT, true))
	root.push_input(_mouse(me, MOUSE_BUTTON_RIGHT, false))
	check("release in the middle keeps the ring open", ring.is_open())
	root.push_input(_mouse(ring.entry_point(ring.labels().find("More…")), MOUSE_BUTTON_LEFT, true))
	check("More… opens the kinds ring", ring.labels() == ["Items", "Wear", "Actions", "Info"], str(ring.labels()))
	root.push_input(_key(0, KEY_ESCAPE))
	check("Esc goes back one ring", "Search" in ring.labels(), str(ring.labels()))
	root.push_input(_mouse(ring.entry_point(ring.labels().find("Pray")), MOUSE_BUTTON_LEFT, true))
	await next_snapshot()
	check("Pray sends Meta-p: the Core asks to confirm", "pray" in asked, asked)
	check("a y/n prompt after a pointer Command gets a Yes/No ring", ring.is_open()
		and ring.labels().slice(0, 2) == ["Yes", "No"], str(ring.labels()))
	root.push_input(_mouse(ring.entry_point(ring.labels().find("No")), MOUSE_BUTTON_LEFT, true))
	await next_snapshot()
	check("No answers the prompt", asked == "" and not ring.is_open(), asked)
	root.push_input(_mouse(me, MOUSE_BUTTON_RIGHT, true))
	root.push_input(_mouse(me, MOUSE_BUTTON_RIGHT, false))
	root.push_input(_key(0, KEY_ESCAPE))
	check("Esc closes the ring", not ring.is_open())

	# Touch: a long press opens the ring, drag and lift picks.
	root.push_input(_touch(me, true))
	await create_timer(0.6).timeout
	check("long press opens the ring", ring.is_open() and "Search" in ring.labels(), str(ring.labels()))
	root.push_input(_drag(ring.entry_point(ring.labels().find("More…"))))
	await create_timer(0.5).timeout # resting on More… opens it
	check("resting on More… while held opens it", ring.labels() == ["Items", "Wear", "Actions", "Info"],
		str(ring.labels()))
	root.push_input(_drag(ring.entry_point(ring.labels().find("Actions"))))
	await create_timer(0.5).timeout
	at = ring.entry_point(ring.labels().find("Kick"))
	root.push_input(_drag(at))
	root.push_input(_touch(at, false))
	await next_snapshot()
	check("Kick asks for a direction: a compass ring", ring.is_open() and ring.labels() == ["N", "NE", "E",
		"SE", "S", "SW", "W", "NW"] and "direction" in asked, "%s %s" % [asked, ring.labels()])
	root.push_input(_key(0, KEY_ESCAPE))
	await next_snapshot()
	check("Esc on a prompt ring answers Esc", not ring.is_open() and asked == "", asked)
	# A tap moves like a left click: to a free floor Tile next to the Hero.
	var step := Vector2i(-1, -1)
	for d in TileCommands.DIRS:
		var p: Vector2i = snap.hero + d
		var i := p.y * 80 + p.x
		if snap.terrain[i] == LevelView.T_FLOOR and snap.monsters[i] < 0 and snap.gclass[i] == LevelView.G_TERRAIN:
			step = p
			break
	if step.x < 0:
		check("a tap moves the Hero", false, "no free floor next to the Hero")
	else:
		var tap: Vector2 = main.cam.unproject_position(Vector3(step.x, 0, step.y))
		root.push_input(_touch(tap, true))
		root.push_input(_touch(tap, false))
		await next_snapshot()
		check("a tap moves the Hero", snap.hero == step and not ring.is_open(), "%s -> %s" % [step, snap.hero])

	# Gamepad: A opens the ring on the Hero, the right stick aims, A picks.
	await _pad_button(JOY_BUTTON_A, true)
	await _pad_button(JOY_BUTTON_A, false)
	check("pad A opens the ring on the Hero", ring.is_open() and "Search" in ring.labels(), str(ring.labels()))
	await _pad_aim(ring, ring.labels().find("Inventory"))
	await _pad_button(JOY_BUTTON_A, true)
	await _pad_button(JOY_BUTTON_A, false)
	await _pad_stick(Vector2.ZERO)
	await next_snapshot()
	check("right stick aims, A picks: Inventory opens", not ring.is_open() and main.menu.is_open(),
		str(main.menu.lines()))
	await _pad_button(JOY_BUTTON_DPAD_DOWN, true)
	await _pad_button(JOY_BUTTON_DPAD_DOWN, false)
	check("d-pad moves the Menu cursor", main.menu._cursor >= 0, str(main.menu._cursor))
	var c0: int = main.menu._cursor
	await _pad_button(JOY_BUTTON_DPAD_RIGHT, true)
	await _pad_button(JOY_BUTTON_DPAD_RIGHT, false)
	check("d-pad right moves the grid cursor", main.menu.is_grid() and main.menu._cursor != c0,
		"%d -> %d" % [c0, main.menu._cursor])
	var c1: int = main.menu._cursor
	await _pad_button(JOY_BUTTON_DPAD_DOWN, true)
	await _pad_button(JOY_BUTTON_DPAD_DOWN, false)
	check("d-pad down moves a row on", main.menu._cursor > c1, "%d -> %d" % [c1, main.menu._cursor])
	# A stick pushed up, drifting 33° right, still moves up a row.
	var c2: int = main.menu._cursor
	await _left_stick(Vector2(0.55, -0.83))
	await _left_stick(Vector2.ZERO)
	check("a drifting stick moves along its main axis", main.menu._cursor < c2,
		"%d -> %d" % [c2, main.menu._cursor])
	await _pad_button(JOY_BUTTON_B, true)
	await _pad_button(JOY_BUTTON_B, false)
	await next_snapshot()
	check("pad B cancels the Menu", not main.menu.is_open())
	# RB held: aim at Pray, let go; the y/n prompt gets a ring, aim No, A.
	await _pad_button(JOY_BUTTON_RIGHT_SHOULDER, true)
	await _pad_aim(ring, ring.labels().find("Pray"))
	await _pad_button(JOY_BUTTON_RIGHT_SHOULDER, false)
	await _pad_stick(Vector2.ZERO)
	await next_snapshot()
	check("RB held, aim, let go: Pray asks", "pray" in asked and ring.labels().has("No"), asked)
	await _pad_aim(ring, ring.labels().find("No"))
	await _pad_button(JOY_BUTTON_A, true)
	await _pad_button(JOY_BUTTON_A, false)
	await _pad_stick(Vector2.ZERO)
	await next_snapshot()
	check("aim No, A: answered", asked == "" and not ring.is_open(), asked)
	# The d-pad walks.
	var from: Vector2i = snap.hero
	var free := Vector2i.ZERO
	for d in TileCommands.DIRS:
		var p: Vector2i = from + d
		var i := p.y * 80 + p.x
		if absi(d.x) + absi(d.y) == 1 and snap.terrain[i] == LevelView.T_FLOOR and snap.monsters[i] < 0 \
				and snap.gclass[i] == LevelView.G_TERRAIN:
			free = d
			break
	if free == Vector2i.ZERO:
		check("the d-pad walks", false, "no free floor beside the Hero")
	else:
		var b: int = {Vector2i(1, 0): JOY_BUTTON_DPAD_RIGHT, Vector2i(-1, 0): JOY_BUTTON_DPAD_LEFT,
			Vector2i(0, 1): JOY_BUTTON_DPAD_DOWN, Vector2i(0, -1): JOY_BUTTON_DPAD_UP}[free]
		await _pad_button(b, true)
		await next_snapshot()
		await _pad_button(b, false)
		check("the d-pad walks", snap.hero == from + free, "%s -> %s" % [from, snap.hero])

	# Tip: the name of the Tile under a resting mouse.
	await create_timer(1.5).timeout # the camera settles; a Tip follows it
	# Prefer the pet; it may have wandered off screen, so fall back to a named Tile near the Hero.
	var named := Vector2i(-1, -1)
	for i in snap.glyphs.size():
		var pt := Vector2i(i % 80, i / 80)
		if snap.monsters[i] >= 0 and pt != snap.hero and NetHackBridge.glyph_name(snap.glyphs[i]).begins_with("tame "):
			named = pt
	if named.x < 0:
		var near := []
		for i in snap.terrain.size():
			var pt := Vector2i(i % 80, i / 80)
			if pt != snap.hero and not TileCommands.is_plain(snap, pt) and TileCommands.describe(snap, pt) != "":
				near.append(pt)
		near.sort_custom(func(a: Vector2i, b: Vector2i) -> bool:
			return absi(a.x - snap.hero.x) + absi(a.y - snap.hero.y) < absi(b.x - snap.hero.x) + absi(b.y - snap.hero.y))
		for pt in near:
			var p: Vector2 = main.cam.unproject_position(Vector3(pt.x, 0, pt.y))
			if main.get_viewport().get_visible_rect().has_point(p) and main.level.tile_at(main.cam, p) == pt:
				named = pt
				break
	if named.x < 0:
		check("the Tip names a named Tile after a pause", false, "no named Tile in view")
	else:
		var pet_at: Vector2 = main.cam.unproject_position(Vector3(named.x, 0, named.y))
		var pet_name := TileCommands.describe(snap, named)
		main._unhandled_input(_motion(pet_at))
		check("the Tip waits before showing", main.tip.shown() == "")
		await create_timer(0.4).timeout
		var hint := TileCommands.hint(snap, named)
		var with_hint := pet_name + ("" if hint.is_empty() else "\n🖱 right: " + " · ".join(hint))
		check("the Tip names a named Tile after a pause, with the ring's first Commands", main.tip.shown() == with_hint,
			"'%s' vs '%s'" % [main.tip.shown(), with_hint])
		main._unhandled_input(_mouse(pet_at, MOUSE_BUTTON_LEFT, true))
		check("a click hides the Tip", main.tip.shown() == "")
		await next_snapshot()
		await create_timer(1.5).timeout # the click sends the Hero travelling; the camera eases
		# The pointer may now sit over a different Tile than the named Tile; name the one under it.
		main._unhandled_input(_motion(pet_at))
		await create_timer(0.4).timeout
		var shown_before: String = main.tip.shown().get_slice("\n", 0) # the name, not the hint
		main._unhandled_input(_key("s".unicode_at(0)))
		await next_snapshot()
		var under: Variant = main.level.tile_at(main.cam, pet_at)
		var now := "" if under == null or TileCommands.is_plain(snap, under) else TileCommands.describe(snap, under)
		var after: String = main.tip.shown().get_slice("\n", 0)
		# same name keeps the Tip; a changed name hides it for a new wait
		var want: String = shown_before if shown_before != "" and now == shown_before else ""
		check("a new Snapshot keeps the Tip for the same name, drops it for another",
			after == want, "'%s' -> '%s', now '%s'" % [shown_before, after, now])
		main.tip.hide_tip()
	var plain := Vector2i(-1, -1)
	for i in snap.glyphs.size():
		var pt := Vector2i(i % 80, i / 80)
		if snap.terrain[i] == LevelView.T_FLOOR and snap.monsters[i] < 0 and TileCommands.is_plain(snap, pt):
			plain = pt
			break
	if plain.x < 0:
		check("a plain floor Tile gets no Tip", false, "no floor")
	else:
		main._unhandled_input(_motion(main.cam.unproject_position(Vector3(plain.x, 0, plain.y))))
		await create_timer(0.4).timeout
		check("a plain floor Tile gets no Tip", main.tip.shown() == "", main.tip.shown())
	# Plainness comes from the name: traps and engravings share the floor/corridor/wall buckets.
	var ts := snap.duplicate()
	var tgc := PackedByteArray(snap.gclass); var tg := PackedInt32Array(snap.glyphs)
	var ti: int = (snap.hero.y + 1) * LevelView.COLS + snap.hero.x
	var tq := Vector2i(snap.hero.x, snap.hero.y + 1)
	tgc[ti] = LevelView.G_TERRAIN
	ts.gclass = tgc; ts.glyphs = tg
	for nm in ["stone", "wall", "floor of a room", "dark part of a room", "corridor", "lit corridor"]:
		tg[ti] = _glyph_named(nm)
		check("plain by name: " + nm, tg[ti] >= 0 and TileCommands.is_plain(ts, tq))
	for nm in ["arrow trap", "engraving", "ice", "raised drawbridge"]:
		tg[ti] = _glyph_named(nm)
		check("not plain by name: " + nm, tg[ti] >= 0 and not TileCommands.is_plain(ts, tq))
	var stale := 0
	for i in snap.glyphs.size():
		if snap.gclass[i] == LevelView.G_UNEXPLORED and snap.glyphs[i] != -1:
			stale += 1
	check("an unexplored Tile holds no Glyph", stale == 0, "%d stale" % stale)
	# A ring or Menu opened without the mouse ends hovering; so does the pointer leaving the window.
	main._hover_at = Vector2(5, 5)
	main.ring.open(Vector2(30, 30), TileCommands.for_tile(snap, snap.hero), "You", true, {})
	main._refresh_tip()
	check("an open ring forgets the hover point", main._hover_at == null)
	main.ring.close()
	main._hover_at = Vector2(5, 5)
	main.notification(Node.NOTIFICATION_WM_MOUSE_EXIT)
	check("the pointer leaving the window forgets the hover point", main._hover_at == null and main.tip.shown() == "")
	# Tip timing: the same name keeps the wait running; another restarts it.
	main._hover_at = null # main would re-evaluate the Tip every frame
	var tp: TileTip = main.tip
	var tl := Vector2i(3, 3)
	tp.hover(Vector2.ZERO, tl, "a")
	await create_timer(0.2).timeout
	tp.hover(Vector2.ZERO, tl, "a")
	await create_timer(0.15).timeout
	check("the same name keeps the Tip's timer", tp.shown() == "a", tp.shown())
	tp.hover(Vector2.ZERO, tl, "a")
	check("the same name keeps a shown Tip", tp.shown() == "a")
	tp.hover(Vector2.ZERO, tl, "b")
	check("a changed name hides the Tip", tp.shown() == "")
	await create_timer(0.2).timeout
	tp.hover(Vector2.ZERO, tl, "c")
	await create_timer(0.2).timeout
	check("a changed name restarts the timer", tp.shown() == "")
	await create_timer(0.2).timeout
	check("the new name shows after the wait", tp.shown() == "c", tp.shown())
	tp.hide_tip()
	main._hover_at = null
	main.tip.hover(Vector2(10000, 10000), Vector2i(1, 1), "x")
	await create_timer(0.4).timeout
	var tip_rect: Rect2 = main.tip._panel.get_global_rect()
	check("the Tip stays inside the viewport", main.tip.shown() == "x"
		and Rect2(Vector2.ZERO, root.get_visible_rect().size).encloses(tip_rect), str(tip_rect))
	main.tip.hide_tip()

	# HUD phase 3: the inventory column shows the pack; a verb from its context list is the Core's keys.
	var col: InventoryColumn = main.inventory
	var in_column := []
	for g in col.groups():
		in_column.append_array(g[1])
	var letters: Array = snap.invent.map(func(it): return it.letter)
	in_column.sort(); letters.sort()
	check("the inventory column shows every item", in_column == letters and not in_column.is_empty(), "%s vs %s" % [in_column, letters])
	var loose: Array = snap.invent.filter(func(it): return it.slot == "" and it["class"] != "$")
	if loose.is_empty():
		check("Drop from the context list drops the item", false, "nothing unworn to drop")
	else:
		var drop: String = loose[0].letter
		col.open_verbs(drop)
		col.pick_verb(col.verb_labels().find("Drop"))
		await _until(func(): return not snap.invent.any(func(it): return it.letter == drop))
		check("Drop from the context list drops the item", not snap.invent.any(func(it): return it.letter == drop),
			"%s still in %s; prompt '%s' menu %s" % [drop, snap.invent.map(func(it): return it.letter),
			snap.prompt, main.menu.lines() if main.menu.is_open() else []])
	col.open_verbs("a")
	col.pick_verb(col.verb_labels().find("Unwield"))
	await _until(func(): return snap.invent.any(func(it): return it.letter == "a" and it.slot == ""))
	var hand: Array = snap.invent.filter(func(it): return it.letter == "a")
	check("Unwield from the context list empties the hands", hand.size() == 1 and hand[0].slot == "",
		"%s; menu %s" % [hand, main.menu.lines() if main.menu.is_open() else []])
	col.open_verbs("a")
	col.pick_verb(col.verb_labels().find("Wield"))
	await _until(func(): return snap.invent.any(func(it): return it.letter == "a" and it.slot == "weapon"))
	hand = snap.invent.filter(func(it): return it.letter == "a")
	check("Wield from the context list wields it again", hand.size() == 1 and hand[0].slot == "weapon", str(hand))
	var was := col.is_collapsed() # a narrow window starts collapsed
	main._unhandled_input(_key(9, KEY_TAB))
	check("Tab collapses or shows the inventory column", col.is_collapsed() != was)
	main._unhandled_input(_key(9, KEY_TAB))
	check("Tab again flips it back", col.is_collapsed() == was)

	# HUD phase 4: the hotbar's slots are the Core's keys; F-keys press them.
	var hb: Hotbar = main.hotbar
	hb.set_tab("common")
	var turn_was := String(snap.status.get("time", ""))
	main._unhandled_input(_key(0, KEY_F1))
	await _until(func(): return String(snap.status.get("time", "")) != turn_was)
	check("F1 on Common searches: a turn passes", String(snap.status.get("time", "")) != turn_was,
		"%s -> %s" % [turn_was, snap.status.get("time", "")])
	var pickup: int = hb.slots().map(func(e): return e.get("label", "")).find("Pick up")
	var had: int = snap.invent.size()
	main._unhandled_input(_key(0, KEY_F1 + pickup))
	await _until(func(): return snap.invent.size() > had)
	check("the Pick up slot picks up what Drop left here", snap.invent.size() > had,
		"%d items; prompt '%s'" % [snap.invent.size(), snap.prompt])
	hb.set_tab("items")
	var food: int = hb.slots().map(func(e): return e.get("label", "")).find("Eat")
	if food < 0:
		check("an Items slot eats through the item Menu", false, "no Eat slot in %s" % [hb.slots()])
	else:
		var letter: String = hb.slots()[food].pick
		var gone := func(): return not snap.invent.any(func(it): return it.letter == letter and "partly" not in it.name)
		main._unhandled_input(_key(0, KEY_F1 + food))
		await _until(gone, 10)
		check("an Items slot eats through the item Menu", gone.call(),
			"%s; menu %s" % [snap.invent.map(func(it): return it.name), main.menu.lines() if main.menu.is_open() else []])
	hb.set_tab("spells")
	if snap.get("spells", []).is_empty():
		print("skipped: Spells slot casts (this Hero knows no spells)")
	else:
		check("Spells slots show the spells", hb.slots()[0].get("pick", "") == snap.spells[0].letter)

	# Go and pick up: travel to a far object, then `,` only if the Hero got there. Drop the
	# dagger and walk two steps away so there is one.
	var dagger: Array = snap.invent.filter(func(it): return it.letter == "b")
	if not dagger.is_empty():
		main._on_item_verb(ItemVerbs.for_item(dagger[0]).back()) # Drop
		await _until(func(): return not snap.invent.any(func(it): return it.letter == "b"))
		var drop_at: Vector2i = snap.hero
		for d in TileCommands.DIRS:
			for _n in 2:
				main._unhandled_input(_key(TileCommands.DIRS[d].unicode_at(0)))
				await next_snapshot()
			if maxi(absi(snap.hero.x - drop_at.x), absi(snap.hero.y - drop_at.y)) > 1:
				break
	var far_obj: Variant = null
	for i in snap.gclass.size():
		var t := Vector2i(i % LevelView.COLS, i / LevelView.COLS)
		if snap.gclass[i] == LevelView.G_OBJECT and maxi(absi(t.x - snap.hero.x), absi(t.y - snap.hero.y)) > 1:
			far_obj = t
			break
	if far_obj == null:
		print("skipped: Go and pick up (no object in sight)")
	else:
		var go: Array = TileCommands.for_tile(snap, far_obj).filter(func(e): return e.label == "Go and pick up")
		var had_items: int = snap.invent.size()
		main._on_ring_chosen(go[0])
		await _until(func(): return snap.invent.size() > had_items or (snap.hero != far_obj
			and main._then.is_empty()), 12)
		await _until(func(): return snap.invent.size() > had_items, 2)
		if snap.hero == far_obj:
			check("Go and pick up: there, it picks up", snap.invent.size() > had_items or main.menu.is_open(),
				"%d -> %d items; prompt '%s'" % [had_items, snap.invent.size(), snap.prompt])
		else:
			check("Go and pick up: stopped short, nothing picked up", snap.invent.size() == had_items,
				"hero %s, object %s" % [snap.hero, far_obj])
		if main.menu.is_open():
			main._unhandled_input(_key(27, KEY_ESCAPE))
			await next_snapshot()

	main.bridge.save_and_stop()
	var saves := DirAccess.get_files_at(RT + "/save")
	check("quit does a Background save", saves.size() > 0, str(saves))
	print("all passed" if fails == 0 else "%d failed" % fails)
	quit(fails)
