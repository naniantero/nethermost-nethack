class_name RadialMenu
extends CanvasLayer
## The Command ring: entries in a circle round a point, picked by direction.
## Two ways to use it, both from the same press (right button, a long
## press on a touch screen, or RB on a gamepad, aimed with a stick):
##   hold, drag towards an entry, release: picks it (release in the middle,
##   or without moving, keeps the ring open);
##   open, then click or tap an entry; the middle or outside, or Esc, closes.
## Resting on a "more" entry while holding opens its ring; picking it does
## too. Esc in a sub-ring goes back one ring. A ring may have a `center`
## entry, picked in the middle instead of closing. Any other key closes the
## ring and goes on to the game: the keyboard always works.
## Entries are TileCommands' or PromptAnswers'.

signal chosen(entry: Dictionary)
signal cancelled # closed by the player without a pick

const INNER := 46.0
const OUTER := 150.0
const GAP := 0.03 # radians between segments
const DWELL := 0.35 # seconds resting on "more" while holding opens it
const STILL := 12.0 # a release this near the press counts as not moved
const FILL := Color(0.04, 0.04, 0.06, 0.82)
const HOVER := Color(0.35, 0.28, 0.1, 0.92)
const TEXT := Color(0.92, 0.92, 0.88)
const PICKED := Color(1, 0.85, 0.4)
const TITLE := Color(0.6, 0.75, 1.0)

var _canvas: Control
var _center := Vector2.ZERO
var _entries: Array = []
var _stack: Array = [] # parent rings: [entries, title]
var _title := ""
var _hover := -1
var _held := false # the right button is still down since the ring opened
var _dwell := 0.0
var _pressed_at := Vector2.ZERO # near the screen edge the ring opens away from it
var _center_entry := {}


func _ready() -> void:
	layer = 3 # over the MenuOverlay
	_canvas = Control.new()
	_canvas.set_anchors_and_offsets_preset(Control.PRESET_FULL_RECT)
	_canvas.mouse_filter = Control.MOUSE_FILTER_STOP
	_canvas.draw.connect(_paint)
	add_child(_canvas)
	_canvas.hide()


func is_open() -> bool:
	return _canvas.visible


## Open at a screen point; `held` when the button or finger is down now.
func open(at: Vector2, entries: Array, title := "", held := true, center := {}) -> void:
	var size := _canvas.get_viewport_rect().size
	_center = Vector2(clampf(at.x, OUTER, maxf(OUTER, size.x - OUTER)),
		clampf(at.y, OUTER, maxf(OUTER, size.y - OUTER)))
	_stack.clear()
	_show(entries, title)
	_held = held
	_pressed_at = at
	_center_entry = center
	_canvas.show()


func close() -> void:
	_canvas.hide()
	_stack.clear()
	_held = false


## The labels of the ring now shown, in order from the top, clockwise.
func labels() -> Array:
	return _entries.map(func(e): return e.label)


func hovered() -> String:
	return _entries[_hover].label if _hover >= 0 else ""


func _show(entries: Array, title: String) -> void:
	_entries = entries
	_title = title
	_hover = -1
	_dwell = 0.0
	_canvas.queue_redraw()


## Screen point in the middle of entry `k`: tests and gamepads aim there.
func entry_point(k: int) -> Vector2:
	return _center + Vector2.from_angle(_angle_of(k)) * (INNER + OUTER) / 2


func _angle_of(k: int) -> float:
	return -PI / 2 + TAU * k / _entries.size()


func _index_at(p: Vector2) -> int:
	var v := p - _center
	if v.length() < INNER or _entries.is_empty():
		return -1
	var step := TAU / _entries.size()
	return posmod(roundi((v.angle() + PI / 2) / step), _entries.size())


func _input(e: InputEvent) -> void:
	if not is_open():
		return
	if e is InputEventKey:
		if not e.pressed:
			return
		if e.keycode != KEY_ESCAPE:
			close() # not handled: the key goes on to the game
			return
		get_viewport().set_input_as_handled()
		if _stack.is_empty():
			_dismiss()
		else:
			_back()
		return
	get_viewport().set_input_as_handled()
	if e is InputEventJoypadMotion or e is InputEventJoypadButton:
		_pad(e)
		return
	if e.device == InputEvent.DEVICE_ID_EMULATION:
		return # a mouse event made from a touch: the touch itself counts
	if e is InputEventMouseMotion or e is InputEventScreenDrag:
		_aim(e.position)
	elif (e is InputEventMouseButton and e.button_index == MOUSE_BUTTON_RIGHT or e is InputEventScreenTouch) \
			and not e.pressed and _held:
		_held = false
		_hover = -1 if e.position.distance_to(_pressed_at) < STILL else _index_at(e.position)
		_canvas.queue_redraw()
		if _hover >= 0:
			_pick(_hover)
	elif (e is InputEventMouseButton or e is InputEventScreenTouch) and e.pressed and not _held:
		var left: bool = e is InputEventScreenTouch or e.button_index == MOUSE_BUTTON_LEFT
		var k := _index_at(e.position)
		var middle: bool = (e.position - _center).length() < INNER
		if left and k >= 0:
			_pick(k)
		elif left and middle and not _center_entry.is_empty() and _stack.is_empty():
			close()
			chosen.emit(_center_entry)
		elif left and middle and not _stack.is_empty():
			_back()
		else:
			_dismiss()


## Gamepad: a stick or the d-pad aims (the entry stays aimed when it is let
## go), A picks (or the middle entry), B goes back or closes, letting go of
## RB while held picks like releasing the right button.
func _pad(e: InputEvent) -> void:
	if e is InputEventJoypadButton and e.button_index == JOY_BUTTON_RIGHT_SHOULDER and not e.pressed and _held:
		_held = false
		if _hover >= 0:
			_pick(_hover)
		return
	if e is InputEventJoypadButton and e.pressed and e.button_index == JOY_BUTTON_A:
		if _hover >= 0:
			_pick(_hover)
		elif not _center_entry.is_empty() and _stack.is_empty():
			close()
			chosen.emit(_center_entry)
		return
	if e is InputEventJoypadButton and e.pressed and e.button_index == JOY_BUTTON_B:
		if _stack.is_empty():
			_dismiss()
		else:
			_back()
		return
	var v := Pad.stick(false)
	if v == Vector2.ZERO:
		v = Pad.move()
	if v != Vector2.ZERO:
		_aim(_center + v.normalized() * (INNER + OUTER) / 2)


func _aim(p: Vector2) -> void:
	var h := _index_at(p)
	if h != _hover:
		_hover = h
		_dwell = 0.0
		_canvas.queue_redraw()


func _dismiss() -> void:
	close()
	cancelled.emit()


func _process(delta: float) -> void:
	if not is_open() or not _held or _hover < 0 or not _entries[_hover].has("more"):
		return
	_dwell += delta
	if _dwell >= DWELL:
		_pick(_hover)


func _pick(k: int) -> void:
	var entry: Dictionary = _entries[k]
	if entry.has("more"):
		_stack.append([_entries, _title])
		_show(entry.more, entry.label.trim_suffix("…"))
		return
	close()
	chosen.emit(entry)


func _back() -> void:
	var top: Array = _stack.pop_back()
	_show(top[0], top[1])


func _paint() -> void:
	var font := ThemeDB.fallback_font
	var n := _entries.size()
	if n == 0:
		return
	var step := TAU / n
	for k in n:
		var a0 := _angle_of(k) - step / 2 + GAP
		var a1 := _angle_of(k) + step / 2 - GAP
		var pts := PackedVector2Array()
		var segs := maxi(4, int(step / 0.12))
		for j in segs + 1:
			pts.append(_center + Vector2.from_angle(lerpf(a0, a1, float(j) / segs)) * OUTER)
		for j in range(segs, -1, -1):
			pts.append(_center + Vector2.from_angle(lerpf(a0, a1, float(j) / segs)) * INNER)
		_canvas.draw_colored_polygon(pts, HOVER if k == _hover else FILL)
		var label: String = _entries[k].label
		var at := entry_point(k)
		var w := 112.0
		_canvas.draw_string(font, at + Vector2(-w / 2, 6), label, HORIZONTAL_ALIGNMENT_CENTER, w, 15,
			PICKED if k == _hover else TEXT)
	_canvas.draw_circle(_center, INNER - 4, FILL)
	var mid := _title if _stack.is_empty() else "‹ " + _title
	_canvas.draw_string(font, _center + Vector2(-INNER, 5), mid, HORIZONTAL_ALIGNMENT_CENTER, INNER * 2, 13, TITLE)
