extends Node3D
## Wires the Bridge to the view: Snapshots in, Commands out. Messages and
## prompts show in the MessageLog over the 3D view, menus in the MenuOverlay.
## The right button opens the Command ring for the Tile under the cursor.

const DATA_FILES := ["nhdat", "symbols", "sysconf"]
const EMPTY_FILES := ["perm", "record", "logfile", "xlogfile", "livelog"]

@onready var bridge: NetHackBridge = $Bridge
@onready var level: LevelView = $Level
@onready var cam: FollowCamera = $Camera
@onready var messages: MessageLog = $Messages
@onready var menu: MenuOverlay = $Menu
@onready var ring: RadialMenu = $Ring

## Where the Core keeps its files and saves. Tests point it elsewhere.
var runtime_dir := "user://nethack"
var _awaiting := false # a Command is sent and its Snapshot hasn't arrived
var _snap := {} # the last Snapshot, for the Command ring


func _ready() -> void:
	bridge.snapshot.connect(_on_snapshot)
	bridge.game_ended.connect(_on_game_ended)
	menu.chosen.connect(_send_menu)
	menu.cancelled.connect(_send_key.bind(27))
	ring.chosen.connect(_on_ring_chosen)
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
			FileAccess.open(path, FileAccess.WRITE).close()
	return ProjectSettings.globalize_path(runtime_dir)


func _on_snapshot(s: Dictionary) -> void:
	_awaiting = false
	_snap = s
	messages.apply(s)
	menu.apply(s)
	level.apply(s)
	cam.follow(level.hero_position())


func _on_game_ended(status: int) -> void:
	print("game ended (status %d), starting a new one" % status)
	await get_tree().create_timer(1.0).timeout
	_start()


func _unhandled_input(e: InputEvent) -> void:
	if e is InputEventKey and e.pressed and menu.is_open():
		if not e.echo:
			menu.handle_key(e)
		get_viewport().set_input_as_handled()
	elif e is InputEventKey and e.pressed:
		if e.echo and _awaiting:
			return # key repeat: don't queue moves faster than the Core answers
		var k := _key_to_command(e)
		if k > 0:
			_send_key(k)
			get_viewport().set_input_as_handled()
	elif e is InputEventMouseButton and e.pressed and e.button_index == MOUSE_BUTTON_LEFT:
		var t: Variant = level.tile_at(cam, e.position)
		if t != null:
			_awaiting = true
			bridge.send_click(t.x, t.y)
			get_viewport().set_input_as_handled()
	elif e is InputEventMouseButton and e.pressed and e.button_index == MOUSE_BUTTON_RIGHT and not _snap.is_empty():
		var t: Variant = level.tile_at(cam, e.position)
		if t != null:
			ring.open(e.position, TileCommands.for_tile(_snap, t), TileCommands.describe(_snap, t))
			get_viewport().set_input_as_handled()


func _on_ring_chosen(entry: Dictionary) -> void:
	if entry.has("travel"):
		_awaiting = true
		bridge.send_click(entry.travel.x, entry.travel.y)
		return
	for k in entry.keys:
		_send_key(k)


func _send_menu(picks: PackedInt32Array) -> void:
	_awaiting = true
	bridge.send_menu(picks)


func _send_key(k: int) -> void:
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
