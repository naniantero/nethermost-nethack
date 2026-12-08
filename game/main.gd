extends Node3D
## Wires the Bridge to the view: Snapshots in, Commands out. Messages and
## prompts show in the MessageLog over the 3D view, menus in the MenuOverlay.
## The right button, or a long press, opens the Command ring for the Tile
## under the pointer; a tap moves like a left click. A prompt the Core asks
## after a pointer Command gets a ring of its answers (PromptAnswers); after
## a key, the keyboard answers it. Gamepad buttons and sticks: see Pad.

const DATA_FILES := ["nhdat", "symbols", "sysconf"]
const EMPTY_FILES := ["perm", "record", "logfile", "xlogfile", "livelog"]
const LONG_PRESS := 0.45 # seconds a finger rests before the ring opens
const TAP_SLOP := 16.0 # pixels a finger may drift and still tap
const HP_BAR_HEIGHT := 1.7 # world units above the Hero's feet where the HP bar floats
const TRAVEL_STEP := 0.12 # seconds per Tile while animating multi-step travel

@onready var bridge: NetHackBridge = $Bridge
@onready var level: LevelView = $Level
@onready var cam: FollowCamera = $Camera
@onready var messages: MessageLog = $Messages
@onready var menu: MenuOverlay = $Menu
@onready var ring: RadialMenu = $Ring
@onready var tip: TileTip = $Tip
@onready var hud_hp: HeroHpBar = $Hud/HpBar
@onready var vitals: Vitals = $Hud/Vitals
@onready var level_info: LevelInfo = $Hud/LevelInfo
@onready var inventory: InventoryColumn = $Hud/Inventory
@onready var hotbar: Hotbar = $Hud/Hotbar
## Black over the 3D view and the HUD, under the messages and menus: the
## Hero's death fades to it before the end-of-game questions.
@onready var fade: ColorRect = $Fade/Black
@onready var death: DeathStage = $Death

## Where the Core keeps its files and saves. Tests point it elsewhere.
var runtime_dir := "user://nethack"
## Animate Hero movement tile-by-tile (including point-and-click travel).
var animate_movement := true:
	set(v):
		animate_movement = v
		if is_node_ready():
			level.animate_movement = v
		if not v and is_stepping():
			flush_steps()
var _awaiting := false # a Command is sent and its Snapshot hasn't arrived
var _snap := {} # the last Snapshot, for the Command ring
var _pointer := false # the last Command came from a mouse, touch or gamepad, not a key
var _prompt_ring := false # the ring open now answers the Core's prompt
var _touch := {} # the finger down on the Level: {at, msec, moved}
var _hover_at: Variant = null # the last mouse point over the Level, or null
var _pad_next := 0 # msec when a held stick or d-pad steps again; 0: not held
var _pick := "" # an inventory verb's item letter: answers the item Menu its key opens next
var _then := {} # keys to send once a travel ends on its Tile: {tile, keys} ("Go and pick up")
var _step_queue: Array[Dictionary] = [] # queued intermediate + final Snapshots during travel
var _step_timer := 0.0 # seconds until the next queued Snapshot applies


func _ready() -> void:
	level.animate_movement = animate_movement
	bridge.snapshot.connect(_on_snapshot)
	bridge.game_ended.connect(_on_game_ended)
	menu.chosen.connect(_send_menu)
	menu.cancelled.connect(_send_key.bind(27))
	ring.chosen.connect(_on_ring_chosen)
	ring.cancelled.connect(_on_ring_cancelled)
	inventory.chosen.connect(_on_item_verb)
	hotbar.chosen.connect(_on_item_verb)
	_start()


func _start() -> void:
	if not bridge.start_game(_prepare_runtime()):
		push_error("NetHack did not start")


## The Core reads and writes plain files in one directory; on device only
## user:// is writable, so its data files are copied there.
func _prepare_runtime() -> String:
	DirAccess.make_dir_recursive_absolute(runtime_dir + "/save")
	for f in DATA_FILES:
		var err := DirAccess.copy_absolute("res://nethack_data/" + f, runtime_dir + "/" + f)
		if err != OK:
			push_error("copy %s failed: %s (run gdext/build.sh)" % [f, error_string(err)])
	DirAccess.copy_absolute("res://nethackrc", runtime_dir + "/nethackrc")
	for f in EMPTY_FILES:
		var path: String = runtime_dir + "/" + f
		if not FileAccess.file_exists(path):
			var fa := FileAccess.open(path, FileAccess.WRITE)
			if fa: # unwritable: start_game reports it
				fa.close()
	return ProjectSettings.globalize_path(runtime_dir)


func _on_snapshot(s: Dictionary) -> void:
	if not animate_movement:
		if s.get("step", false):
			messages.apply(s)
			return
		_apply_snapshot(s, false)
		return
	if s.get("step", false) or not _step_queue.is_empty() or _step_timer > 0.0:
		_step_queue.append(s)
		if _step_timer <= 0.0:
			_advance_step()
	else:
		_apply_snapshot(s, false)


func is_stepping() -> bool:
	return not _step_queue.is_empty() or _step_timer > 0.0


## Finish any queued travel animation immediately, preserving intermediate messages.
func flush_steps() -> void:
	if _step_queue.is_empty():
		_step_timer = 0.0
		return
	for i in _step_queue.size() - 1:
		messages.apply(_step_queue[i])
	var last: Dictionary = _step_queue[_step_queue.size() - 1]
	_step_queue.clear()
	_step_timer = 0.0
	_apply_snapshot(last, false)


func _advance_step() -> void:
	if _step_queue.is_empty():
		_step_timer = 0.0
		return
	var s: Dictionary = _step_queue.pop_front()
	_apply_snapshot(s, true)
	if s.get("step", false) or not _step_queue.is_empty():
		_step_timer = TRAVEL_STEP
	else:
		_step_timer = 0.0


func _apply_snapshot(s: Dictionary, travelling: bool) -> void:
	var is_step: bool = s.get("step", false)
	if not is_step:
		_awaiting = false
	_snap = s
	level.apply(s, TRAVEL_STEP if travelling else LevelView.HERO_STEP)
	cam.follow(level.hero_position())
	if s.has("hp"):
		hud_hp.set_hp(s.hp, s.hp_max)
		hud_hp.visible = true
	vitals.apply(s)
	level_info.apply(s)
	inventory.apply(s)
	hotbar.apply(s)
	if is_step:
		messages.apply(s)
		return
	if s.get("events", []).any(func(e): return e.kind == "hero_die"):
		death.start(cam, fade, _show_questions.bind(s)) # the Hero falls first
	else:
		_show_questions(s)


func staging() -> bool:
	return death.staging()


## The Snapshot's messages, menu and prompt.
func _show_questions(s: Dictionary) -> void:
	messages.apply(s)
	if _pick_item(s) or _after_travel(s):
		return
	menu.apply(s)
	var answers := PromptAnswers.for_prompt(s)
	if _pointer and not answers.is_empty():
		_prompt_ring = true
		ring.open(cam.unproject_position(level.hero_position()), answers.entries, answers.title, false,
			answers.center)
	elif _prompt_ring:
		_prompt_ring = false
		ring.close()
	_refresh_tip() # last: the ring and menu state is settled


## An inventory verb sent its key; the item Menu it opens is answered with the item's line, as if
## the player picked it. Only the next Snapshot: anything else the Core asks is the player's.
func _pick_item(s: Dictionary) -> bool:
	var letter := _pick
	_pick = ""
	if letter == "":
		return false
	var items: Array = s.get("menu", {}).get("items", [])
	for i in items.size():
		if items[i].selectable and items[i].letter == letter:
			_send_menu(PackedInt32Array([i]))
			return true
	return false


## A "Go and pick up" travel ended: its keys go out only if the Hero stands on its Tile and the
## Core asks nothing; an interrupted travel drops them.
func _after_travel(s: Dictionary) -> bool:
	var then := _then
	_then = {}
	if then.is_empty() or s.hero != then.tile or s.get("prompt", "") != "" or not s.get("menu", {}).is_empty():
		return false
	for k in then.keys:
		_send_key(k)
	return true


func _on_game_ended(status: int) -> void:
	print("game ended (status %d), starting a new one" % status)
	await get_tree().create_timer(1.0).timeout
	_reset_for_new_game()
	_start()


func _reset_for_new_game() -> void:
	_step_queue.clear()
	_step_timer = 0.0
	level.reset()
	death.reset(cam, fade)


func _notification(what: int) -> void:
	if what == NOTIFICATION_WM_MOUSE_EXIT:
		_hover_at = null
		tip.hide_tip()


func _unhandled_input(e: InputEvent) -> void:
	if e is InputEventMouseMotion:
		if e.device != InputEvent.DEVICE_ID_EMULATION:
			_hover_at = e.position
			_refresh_tip()
	elif e is InputEventKey and e.pressed and menu.is_open():
		if not e.echo:
			menu.handle_key(e)
		get_viewport().set_input_as_handled()
	elif e is InputEventKey and e.pressed and e.keycode == KEY_TAB and not e.echo:
		inventory.toggle()
		get_viewport().set_input_as_handled()
	elif e is InputEventKey and e.pressed and hotbar.edit_open():
		hotbar.close_edit() # Esc only closes it; any other key goes on to the game
		if e.keycode == KEY_ESCAPE:
			get_viewport().set_input_as_handled()
		else:
			_unhandled_input(e)
	elif e is InputEventKey and hotbar.handle_key(e):
		_pointer = false
		get_viewport().set_input_as_handled()
	elif e is InputEventKey and e.pressed and inventory.verbs_open():
		inventory.close_verbs() # Esc only closes it; any other key goes on to the game
		if e.keycode == KEY_ESCAPE:
			get_viewport().set_input_as_handled()
		else:
			_unhandled_input(e)
	elif e is InputEventKey and e.pressed:
		if e.echo and _awaiting:
			return # key repeat: don't queue moves faster than the Core answers
		var k := _key_to_command(e)
		if k > 0:
			_pointer = false
			_send_key(k)
			get_viewport().set_input_as_handled()
	elif e is InputEventJoypadButton and e.pressed:
		_pad_button(e.button_index)
		get_viewport().set_input_as_handled()
	elif e is InputEventMouseButton and e.device == InputEvent.DEVICE_ID_EMULATION:
		return # made from a touch, which is handled as itself
	elif e is InputEventMouseButton:
		_hover_at = null # no Tip until the mouse moves again
		tip.hide_tip()
		if e.pressed:
			inventory.close_verbs() # a click outside the context list
			hotbar.close_edit()
		if e.pressed and e.button_index == MOUSE_BUTTON_LEFT:
			if _click(e.position):
				get_viewport().set_input_as_handled()
		elif e.pressed and e.button_index == MOUSE_BUTTON_RIGHT:
			if _open_ring(e.position):
				get_viewport().set_input_as_handled()
	elif e is InputEventScreenTouch and e.index == 0 and not menu.is_open():
		if e.pressed:
			_touch = {"at": e.position, "msec": Time.get_ticks_msec(), "moved": false}
		elif not _touch.is_empty():
			if not _touch.moved:
				_click(e.position) # a tap
			_touch = {}
		get_viewport().set_input_as_handled()
	elif e is InputEventScreenDrag and e.index == 0 and not _touch.is_empty():
		if e.position.distance_to(_touch.at) > TAP_SLOP:
			_touch.moved = true


## Shows, moves or hides the Tip for the Tile under the last mouse point.
func _refresh_tip() -> void:
	if menu.is_open() or ring.is_open():
		_hover_at = null # no Tip until the mouse moves again, wherever it went meanwhile
	if _hover_at == null or _snap.is_empty() or get_viewport().gui_get_hovered_control() != null:
		tip.hide_tip()
		return
	var t: Variant = level.tile_at(cam, _hover_at)
	var text := ""
	if t != null and not TileCommands.is_plain(_snap, t):
		text = TileCommands.describe(_snap, t)
		var hint := TileCommands.hint(_snap, t)
		if not hint.is_empty(): # the Tip shows only under a mouse: its button opens the ring
			text += "\n🖱 right: " + " · ".join(hint)
	tip.hover(_hover_at, t, text)


func _pad_button(b: int) -> void:
	if menu.is_open():
		match b:
			JOY_BUTTON_A: menu.press_cursor()
			JOY_BUTTON_X, JOY_BUTTON_START: menu.confirm()
			JOY_BUTTON_B: menu.cancel()
		return
	_pointer = true
	match b:
		JOY_BUTTON_RIGHT_SHOULDER, JOY_BUTTON_A:
			if not _snap.is_empty():
				var t: Vector2i = _snap.hero
				_prompt_ring = false
				tip.hide_tip()
				ring.open(cam.unproject_position(level.hero_position()), TileCommands.for_tile(_snap, t),
					TileCommands.describe(_snap, t), b == JOY_BUTTON_RIGHT_SHOULDER, {})
		JOY_BUTTON_B: _send_key(27)
		JOY_BUTTON_X: _send_key(",".unicode_at(0))
		JOY_BUTTON_Y: _send_key("s".unicode_at(0))
		JOY_BUTTON_START: _send_key("i".unicode_at(0))


## A held stick or d-pad: steps the Hero (or a Menu's cursor), at once and
## then every Pad.REPEAT seconds after a longer first pause.
func _pad_step() -> void:
	var v := Pad.move()
	if v == Vector2.ZERO or ring.is_open():
		_pad_next = 0
		return
	var now := Time.get_ticks_msec()
	if _pad_next != 0 and now < _pad_next:
		return
	if menu.is_open():
		# the main axis only: a stick drifting off it still moves straight
		menu.move_cursor(Vector2i(int(signf(v.x)), 0) if absf(v.x) > absf(v.y)
			else Vector2i(0, int(signf(v.y))))
	elif _awaiting:
		return
	else:
		_pointer = true
		_send_key(Pad.dir_key(v))
	_pad_next = now + int(Pad.REPEAT * 1000 * (2.0 if _pad_next == 0 else 1.0))


func _process(delta: float) -> void:
	if _step_timer > 0.0:
		_step_timer -= delta
		if _step_timer <= 0.0:
			_advance_step()
	_pad_step()
	if hud_hp.visible:
		hud_hp.place(cam.unproject_position(level.hero_drawn_position() + Vector3(0, HP_BAR_HEIGHT, 0)))
	if _hover_at != null:
		_refresh_tip() # the camera eases under a still mouse
	if not _touch.is_empty() and not _touch.moved and Time.get_ticks_msec() - _touch.msec >= LONG_PRESS * 1000:
		var at: Vector2 = _touch.at
		_touch = {} # the ring takes the finger from here
		_open_ring(at)


## Move or travel to the Tile at a screen point; false when there is none.
func _click(at: Vector2) -> bool:
	var t: Variant = level.tile_at(cam, at)
	if t == null:
		return false
	if is_stepping():
		flush_steps()
	if staging() or menu.is_open() or _prompt_ring:
		return true
	_pointer = true
	_awaiting = true
	bridge.send_click(t.x, t.y)
	return true


## The Command ring for the Tile at a screen point, held open by the press.
func _open_ring(at: Vector2) -> bool:
	if is_stepping():
		flush_steps()
	var t: Variant = level.tile_at(cam, at)
	if t == null or _snap.is_empty():
		return false
	_prompt_ring = false
	ring.open(at, TileCommands.for_tile(_snap, t), TileCommands.describe(_snap, t), true, {})
	return true


func _on_ring_chosen(entry: Dictionary) -> void:
	if is_stepping():
		flush_steps()
	_pointer = true
	_prompt_ring = false
	if entry.has("travel"):
		if staging() or menu.is_open():
			return
		_awaiting = true
		if entry.has("then"):
			_then = {"tile": entry.travel, "keys": entry.then}
		bridge.send_click(entry.travel.x, entry.travel.y)
		return
	for k in entry.keys:
		_send_key(k)


## A verb from the inventory column's context list: its key, then its item picked in the Menu.
func _on_item_verb(entry: Dictionary) -> void:
	_pick = entry.get("pick", "")
	_on_ring_chosen(entry)


func _on_ring_cancelled() -> void:
	if _prompt_ring: # the Core still waits for an answer: Esc is "never mind"
		_prompt_ring = false
		_send_key(27)


## Commands wait while the Hero's death is staged.
func _send_menu(picks: PackedInt32Array) -> void:
	if is_stepping():
		flush_steps()
	if staging():
		return
	_awaiting = true
	bridge.send_menu(picks)


func _send_key(k: int) -> void:
	if is_stepping():
		flush_steps()
	if staging():
		return
	_awaiting = true
	bridge.send_key(k)


## A key press as a NetHack Command character, or 0.
func _key_to_command(e: InputEventKey) -> int:
	var dirs := {
		KEY_LEFT: "h", KEY_DOWN: "j", KEY_UP: "k", KEY_RIGHT: "l",
		KEY_HOME: "y", KEY_PAGEUP: "u", KEY_END: "b", KEY_PAGEDOWN: "n",
		KEY_KP_4: "h", KEY_KP_2: "j", KEY_KP_8: "k", KEY_KP_6: "l",
		KEY_KP_7: "y", KEY_KP_9: "u", KEY_KP_1: "b", KEY_KP_3: "n", KEY_KP_5: ".",
	}
	if dirs.has(e.keycode):
		var d: String = dirs[e.keycode]
		return (d.to_upper() if e.shift_pressed else d).unicode_at(0)
	match e.keycode:
		KEY_ESCAPE: return 27
		KEY_ENTER, KEY_KP_ENTER: return 13
		KEY_BACKSPACE: return 8
	if e.ctrl_pressed and e.keycode >= KEY_A and e.keycode <= KEY_Z:
		return e.keycode - KEY_A + 1
	if e.unicode > 0 and e.unicode < 128:
		return e.unicode
	return 0
