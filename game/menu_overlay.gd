class_name MenuOverlay
extends CanvasLayer
## A Core menu over the 3D view: the Snapshot's "menu" as a list of lines,
## or, when any line is an item (an item Menu), as a grid of item tiles
## grouped under the Core's headings, in the Command ring's look.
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
const FILL := Color(0.04, 0.04, 0.06, 0.82) # RadialMenu.FILL
const HOVER := Color(0.35, 0.28, 0.1, 0.92) # RadialMenu.HOVER
const TILE := Vector2(232, 66) # content: two 15 px lines + 8 px margins
const TILE_GAP := 6

var _how := -1 # PICK_*; -1 while closed
var _items: Array = []
var _selected: Array[bool] = []
var _rows: Array[Control] = [] # per line: a Label (list), a tile or heading (grid); null for skipped lines
var _names: Array[Label] = [] # grid: each tile's name label; null elsewhere
var _grid := false
var _cols := 1
var _groups: Array = [] # grid: the line indexes of each group's tiles, in order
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
	for c in _list.get_children():
		c.queue_free()
	_rows.clear()
	_names.clear()
	_groups.clear()
	_cursor = -1
	_grid = _items.any(func(it): return it.get("is_object", false))
	var view := get_viewport().get_visible_rect().size
	if _grid:
		_build_grid(view)
	else:
		_build_list(view)
	_scroll.scroll_vertical = 0
	_root.show()


func _build_list(view: Vector2) -> void:
	_cols = 1
	var width := 0.0
	var height := 0.0
	for i in _items.size():
		var l := Label.new()
		l.mouse_filter = Control.MOUSE_FILTER_STOP
		l.gui_input.connect(_on_row_input.bind(i))
		_list.add_child(l)
		_rows.append(l)
		_names.append(null)
		_show_row(i)
		var sz := l.get_minimum_size()
		width = maxf(width, sz.x)
		height += sz.y + 2
	_scroll.custom_minimum_size = Vector2(
		minf(maxf(width + 16, 320), view.x * 0.9), minf(height, view.y * 0.7))


## Headings become group titles; each group's lines wrap as tiles.
func _build_grid(view: Vector2) -> void:
	var avail := view.x * 0.9 - 32
	var widest := 1 # the most tiles in one group: no wider than that
	var run := 0
	for it in _items:
		run = run + 1 if it.selectable else (run if it.text.strip_edges() == "" else 0)
		widest = maxi(widest, run)
	_cols = clampi(int((avail + TILE_GAP) / (TILE.x + TILE_GAP)), 1, widest)
	var width := minf(avail, _cols * (TILE.x + TILE_GAP) - TILE_GAP)
	var height := 0.0
	var flow: HFlowContainer = null
	var in_flow := 0
	for i in _items.size():
		var it: Dictionary = _items[i]
		if not it.selectable:
			_names.append(null)
			if it.text.strip_edges() == "":
				_rows.append(null)
				continue
			if flow:
				height += ceili(float(in_flow) / _cols) * (TILE.y + TILE_GAP)
			flow = null
			var h := Label.new()
			_list.add_child(h)
			_rows.append(h)
			_show_row(i)
			height += h.get_minimum_size().y + 2
			continue
		if not flow:
			flow = HFlowContainer.new()
			flow.add_theme_constant_override("h_separation", TILE_GAP)
			flow.add_theme_constant_override("v_separation", TILE_GAP)
			flow.custom_minimum_size.x = width # else it shrinks to one tile per row
			_list.add_child(flow)
			in_flow = 0
			_groups.append([])
		flow.add_child(_tile(i))
		_groups[-1].append(i)
		in_flow += 1
	if flow:
		height += ceili(float(in_flow) / _cols) * (TILE.y + TILE_GAP)
	_scroll.custom_minimum_size = Vector2(width, minf(height, view.y * 0.7))


## One item tile: the Glyph in its colour, the item letter, the name on
## up to two lines; the full name as a tooltip.
func _tile(i: int) -> Control:
	var it: Dictionary = _items[i]
	var t := PanelContainer.new()
	t.custom_minimum_size = TILE
	t.mouse_filter = Control.MOUSE_FILTER_STOP
	t.mouse_default_cursor_shape = Control.CURSOR_POINTING_HAND
	t.tooltip_text = it.text
	t.gui_input.connect(_on_row_input.bind(i))
	var row := HBoxContainer.new()
	row.add_theme_constant_override("separation", 8)
	row.mouse_filter = Control.MOUSE_FILTER_IGNORE
	t.add_child(row)
	var side := VBoxContainer.new() # the Glyph over the item letter
	side.add_theme_constant_override("separation", -4)
	side.alignment = BoxContainer.ALIGNMENT_CENTER
	side.custom_minimum_size.x = 26
	row.add_child(side)
	var g := Label.new()
	g.text = it.get("glyph_ch", "")
	g.horizontal_alignment = HORIZONTAL_ALIGNMENT_CENTER
	_style(g, 26, LevelView.PALETTE[int(it.get("glyph_color", 7)) & 15])
	side.add_child(g)
	var letter := Label.new()
	letter.text = it.letter
	letter.horizontal_alignment = HORIZONTAL_ALIGNMENT_CENTER
	_style(letter, 13, HEADING)
	side.add_child(letter)
	var nm := Label.new()
	nm.text = it.text
	nm.autowrap_mode = TextServer.AUTOWRAP_WORD_SMART
	nm.max_lines_visible = 2
	nm.text_overrun_behavior = TextServer.OVERRUN_TRIM_ELLIPSIS
	nm.size_flags_horizontal = Control.SIZE_EXPAND_FILL
	nm.vertical_alignment = VERTICAL_ALIGNMENT_CENTER
	nm.custom_minimum_size = Vector2(TILE.x - 60, TILE.y - 18)
	nm.clip_text = true
	row.add_child(nm)
	for c in [side, g, letter, nm]:
		c.mouse_filter = Control.MOUSE_FILTER_IGNORE
	_rows.append(t)
	_names.append(nm)
	_show_row(i)
	return t


func is_open() -> bool:
	return _how >= 0


## True while an item Menu shows as tiles.
func is_grid() -> bool:
	return is_open() and _grid


## Tiles per grid row (1 for a list).
func columns() -> int:
	return _cols


## The lines on screen, as shown (for tests).
func lines() -> Array:
	var out := []
	for i in _items.size():
		out.append(_line_text(i))
	return out


func _line_text(i: int) -> String:
	var it: Dictionary = _items[i]
	if not it.selectable:
		return it.text
	return "%s %s %s" % [it.letter if it.letter != "" else " ", "+" if _selected[i] else "-", it.text]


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


## Gamepad: the cursor one step in `dir` (each axis -1, 0 or 1). A list
## moves up and down only; a grid moves one tile sideways or one row.
func move_cursor(dir: Vector2i) -> void:
	if _grid:
		var to := _grid_step(dir)
		if to >= 0:
			_set_cursor(to)
		return
	if dir.y == 0:
		return
	var step := dir.y
	var n := _items.size()
	var i := _cursor
	for k in n:
		i = posmod(i + step, n) if i >= 0 else (0 if step > 0 else n - 1)
		if _items[i].selectable:
			break
	if i < 0 or not _items[i].selectable:
		return
	_set_cursor(i)


func _set_cursor(i: int) -> void:
	var old := _cursor
	_cursor = i
	if old >= 0:
		_show_row(old)
	_show_row(i)
	_scroll.ensure_control_visible(_rows[i])


## The tile one step from the cursor in `dir`, or -1 to stay. Sideways
## follows reading order across groups; up and down keep the column,
## moving into the previous or next group past a group's edge.
func _grid_step(dir: Vector2i) -> int:
	if _groups.is_empty():
		return -1
	if _cursor < 0:
		return _groups[0][0]
	var gi := -1
	var pos := -1
	for g in _groups.size():
		pos = _groups[g].find(_cursor)
		if pos >= 0:
			gi = g
			break
	if gi < 0:
		return _groups[0][0]
	var group: Array = _groups[gi]
	if dir.x != 0:
		var flat: Array = []
		for g in _groups:
			flat.append_array(g)
		var k := flat.find(_cursor) + dir.x
		return flat[k] if k >= 0 and k < flat.size() else -1
	if dir.y > 0:
		if pos + _cols < group.size():
			return group[pos + _cols]
		if pos / _cols < (group.size() - 1) / _cols:
			return group[-1] # the last row is shorter
		if gi + 1 < _groups.size():
			var next: Array = _groups[gi + 1]
			return next[mini(pos % _cols, next.size() - 1)]
	elif dir.y < 0:
		if pos - _cols >= 0:
			return group[pos - _cols]
		if gi > 0:
			var prev: Array = _groups[gi - 1]
			var last_row := (prev.size() - 1) / _cols
			return prev[mini(last_row * _cols + pos % _cols, prev.size() - 1)]
	return -1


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
	if e.device == InputEvent.DEVICE_ID_EMULATION:
		return # a mouse event made from a touch: the touch itself counts (else a tap marks twice)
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
	if _rows[i] == null:
		return
	if _grid and it.selectable:
		var box := StyleBoxFlat.new()
		box.bg_color = HOVER if i == _cursor else FILL
		box.set_corner_radius_all(6)
		box.set_content_margin_all(8)
		if _selected[i]:
			box.set_border_width_all(2)
			box.border_color = PICKED
		_rows[i].add_theme_stylebox_override("panel", box)
		_style(_names[i], 15, PICKED if _selected[i] else TEXT)
		return
	var l: Label = _rows[i]
	if _grid:
		l.text = it.text
		_style(l, 16, HEADING)
		return
	if it.selectable:
		l.text = _line_text(i)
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
