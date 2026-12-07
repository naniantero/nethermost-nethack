class_name MenuOverlay
extends CanvasLayer
## A Core menu over the 3D view: the Snapshot's "menu" as a list of lines.
## Letter keys or a click/tap pick an item (one-pick menus answer at once,
## many-pick menus toggle); Enter confirms, Esc cancels. A gamepad moves a
## cursor over the pickable lines (move_cursor, press_cursor). The answer
## goes back through `chosen` (line indexes) or `cancelled`.

signal chosen(picks: PackedInt32Array)
signal cancelled

const PICK_NONE := 0
const PICK_ONE := 1
const PICK_ANY := 2
const TEXT := Color(0.92, 0.92, 0.88)
const PICKED := Color(1, 0.85, 0.4)
const HEADING := Color(0.6, 0.75, 1.0)

var _how := -1 # PICK_*; -1 while closed
var _items: Array = []
var _selected: Array[bool] = []
var _rows: Array[Label] = []
var _cursor := -1 # the gamepad's line; -1 until the gamepad moves it
var _title: Label
var _list: VBoxContainer
var _scroll: ScrollContainer
var _hint: Label
var _root: Control


func _ready() -> void:
	layer = 2 # over the MessageLog
	_root = Control.new()
	_root.set_anchors_and_offsets_preset(Control.PRESET_FULL_RECT)
	_root.mouse_filter = Control.MOUSE_FILTER_STOP # no clicks through to the Level
	add_child(_root)
	var dim := ColorRect.new()
	dim.color = Color(0, 0, 0, 0.35)
	dim.set_anchors_and_offsets_preset(Control.PRESET_FULL_RECT)
	dim.mouse_filter = Control.MOUSE_FILTER_IGNORE
	_root.add_child(dim)
	var panel := PanelContainer.new()
	var box := StyleBoxFlat.new()
	box.bg_color = Color(0.04, 0.04, 0.06, 0.82)
	box.set_corner_radius_all(6)
	box.set_content_margin_all(16)
	panel.add_theme_stylebox_override("panel", box)
	panel.set_anchors_and_offsets_preset(Control.PRESET_CENTER)
	panel.grow_horizontal = Control.GROW_DIRECTION_BOTH
	panel.grow_vertical = Control.GROW_DIRECTION_BOTH
	_root.add_child(panel)
	var col := VBoxContainer.new()
	col.add_theme_constant_override("separation", 8)
	panel.add_child(col)
	_title = Label.new()
	_style(_title, 22, PICKED)
	col.add_child(_title)
	_scroll = ScrollContainer.new()
	_scroll.horizontal_scroll_mode = ScrollContainer.SCROLL_MODE_DISABLED
	col.add_child(_scroll)
	_list = VBoxContainer.new()
	_list.add_theme_constant_override("separation", 2)
	_scroll.add_child(_list)
	_hint = Label.new()
	_style(_hint, 14, Color(0.7, 0.7, 0.7))
	col.add_child(_hint)
	_root.hide()


## Show the Snapshot's menu, or close when it has none.
func apply(s: Dictionary) -> void:
	var m: Dictionary = s.get("menu", {})
	if m.is_empty():
		_close()
		return
	_how = m.how
	_items = m.items
	_selected.clear()
	for it in _items:
		_selected.append(it.selected)
	_title.text = m.prompt
	_title.visible = m.prompt != ""
	_hint.text = {
		PICK_NONE: "Esc or Enter: close",
		PICK_ONE: "letter or click: pick   Esc: cancel",
		PICK_ANY: "letter or click: mark   . all   - none   Enter: OK   Esc: cancel",
	}.get(_how, "")
	for r in _rows:
		r.queue_free()
	_rows.clear()
	_cursor = -1
	var width := 0.0
	var height := 0.0
	for i in _items.size():
		var l := Label.new()
		l.mouse_filter = Control.MOUSE_FILTER_STOP
		l.gui_input.connect(_on_row_input.bind(i))
		_list.add_child(l)
		_rows.append(l)
		_show_row(i)
		var sz := l.get_minimum_size()
		width = maxf(width, sz.x)
		height += sz.y + 2
	var view := get_viewport().get_visible_rect().size
	_scroll.custom_minimum_size = Vector2(
		minf(maxf(width + 16, 320), view.x * 0.9), minf(height, view.y * 0.7))
	_scroll.scroll_vertical = 0
	_root.show()


func is_open() -> bool:
	return _how >= 0


## The lines on screen, as shown (for tests).
func lines() -> Array:
	return _rows.map(func(l): return l.text)


## A key while the menu is open; every key is the menu's while it shows.
func handle_key(e: InputEventKey) -> void:
	match e.keycode:
		KEY_ESCAPE:
			_answer_cancel()
			return
		KEY_ENTER, KEY_KP_ENTER, KEY_SPACE:
			_confirm()
			return
		KEY_PAGEDOWN, KEY_DOWN:
			_scroll.scroll_vertical += int(_scroll.size.y * (0.8 if e.keycode == KEY_PAGEDOWN else 0.1))
			return
		KEY_PAGEUP, KEY_UP:
			_scroll.scroll_vertical -= int(_scroll.size.y * (0.8 if e.keycode == KEY_PAGEUP else 0.1))
			return
	if e.unicode <= 0:
		return
	var c := String.chr(e.unicode)
	if _how == PICK_NONE:
		_answer_cancel()
	elif _how == PICK_ANY and c in [".", "-"]:
		for i in _items.size():
			if _items[i].selectable:
				_selected[i] = c == "."
				_show_row(i)
	else:
		for i in _items.size():
			if _items[i].selectable and _items[i].letter == c:
				_press(i)
				return


## Gamepad: the cursor to the next pickable line `step` lines on (±1).
func move_cursor(step: int) -> void:
	var n := _items.size()
	var i := _cursor
	for k in n:
		i = posmod(i + step, n) if i >= 0 else (0 if step > 0 else n - 1)
		if _items[i].selectable:
			break
	if i < 0 or not _items[i].selectable:
		return
	var old := _cursor
	_cursor = i
	if old >= 0:
		_show_row(old)
	_show_row(i)
	_scroll.ensure_control_visible(_rows[i])


## Gamepad: pick or mark the cursor's line (a list to read just closes).
func press_cursor() -> void:
	if _how == PICK_NONE:
		_answer_cancel()
	elif _cursor >= 0:
		_press(_cursor)


func confirm() -> void:
	_confirm()


func cancel() -> void:
	_answer_cancel()


func _on_row_input(e: InputEvent, i: int) -> void:
	if (e is InputEventMouseButton and e.pressed and e.button_index == MOUSE_BUTTON_LEFT) \
			or (e is InputEventScreenTouch and e.pressed):
		get_viewport().set_input_as_handled()
		if _how == PICK_NONE:
			_answer_cancel()
		elif _items[i].selectable:
			_press(i)


func _press(i: int) -> void:
	if _how == PICK_ONE:
		_answer(PackedInt32Array([i]))
	elif _how == PICK_ANY:
		_selected[i] = not _selected[i]
		_show_row(i)


func _confirm() -> void:
	if _how == PICK_NONE:
		_answer_cancel()
		return
	var picks := PackedInt32Array()
	for i in _items.size():
		if _selected[i]:
			picks.append(i)
	_answer(picks)


func _answer(picks: PackedInt32Array) -> void:
	_close()
	chosen.emit(picks)


func _answer_cancel() -> void:
	_close()
	cancelled.emit()


func _close() -> void:
	_how = -1
	_root.hide()


func _show_row(i: int) -> void:
	var it: Dictionary = _items[i]
	var l := _rows[i]
	if it.selectable:
		l.text = "%s %s %s" % [it.letter if it.letter != "" else " ", "+" if _selected[i] else "-", it.text]
		_style(l, 18, PICKED if _selected[i] else TEXT)
		l.mouse_default_cursor_shape = Control.CURSOR_POINTING_HAND
		if i == _cursor:
			var hl := StyleBoxFlat.new()
			hl.bg_color = Color(0.35, 0.28, 0.1, 0.92) # RadialMenu.HOVER
			l.add_theme_stylebox_override("normal", hl)
		else:
			l.remove_theme_stylebox_override("normal")
	else:
		l.text = it.text
		_style(l, 18, HEADING if it.text != "" and _how != PICK_NONE else TEXT)


## Same look as the MessageLog: outlined labels.
func _style(l: Label, size: int, color: Color) -> void:
	l.add_theme_font_size_override("font_size", size)
	l.add_theme_color_override("font_color", color)
	l.add_theme_color_override("font_outline_color", Color.BLACK)
	l.add_theme_constant_override("outline_size", 6)
