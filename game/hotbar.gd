class_name Hotbar
extends Control
## The hotbar at the bottom centre, under the vitals: one bronze-framed bar with the tabs Common,
## Items and Spells stacked inside its left end and 12 slots, F1–F12 (the digits stay NetHack's
## count prefix). HotbarSlots says what each slot holds; a slot goes out through `chosen` as the
## Core's keys, like a Command ring entry. Pins and Common edits live in a HotbarStore.

signal chosen(entry: Dictionary)

const SLOT := 52.0
const GAP := 4.0
const TABS_W := 100.0
const HEIGHT := SLOT + 20
const BELOW := 10.0 # pixels from the screen's bottom
const WIDTH := TABS_W + 8 + HotbarSlots.SLOTS * (SLOT + GAP) + 26 # the page arrows at the end
const TABS := ["common", "items", "spells"]
const TAB_NAMES := {"common": "Common", "items": "Items", "spells": "Spells"}
const DIM := Color(0.6, 0.55, 0.45)
const GOLD := Color(1, 0.88, 0.55)
const LONG_PRESS := 0.45 # seconds a finger rests on a slot before its list opens

var store := HotbarStore.new()
var _snap := {}
var _tab := "common"
var _page := 0
var _slots: Array = []
var _slot_nodes: Array[Control] = []
var _tab_nodes := {}
var _press := {} # a finger on a slot: {slot, msec, opened}
var _edit_slot := -1 # the slot whose edit list is open, or -1
var _edit: Array = [] # the list's lines: [label, Callable]
var _menu: PanelContainer
var _prev: Button
var _next: Button
var _page_label: Label
var _menu_box: GridContainer


func _init() -> void:
	mouse_filter = MOUSE_FILTER_IGNORE
	set_anchors_and_offsets_preset(PRESET_CENTER_BOTTOM)
	offset_left = -WIDTH / 2
	offset_right = WIDTH / 2
	offset_top = -BELOW - HEIGHT
	offset_bottom = -BELOW
	var frame := Panel.new()
	frame.add_theme_stylebox_override("panel", Vitals.frame_box(Color(0.1, 0.08, 0.05, 0.9), 2))
	frame.size = Vector2(WIDTH, HEIGHT)
	frame.mouse_filter = MOUSE_FILTER_STOP # no clicks through to the Level
	add_child(frame)
	for i in TABS.size():
		var t := Control.new()
		t.position = Vector2(8, 7 + i * 20)
		t.size = Vector2(TABS_W - 14, 18)
		t.mouse_default_cursor_shape = CURSOR_POINTING_HAND
		t.gui_input.connect(_on_tab_input.bind(TABS[i]))
		add_child(t)
		_tab_nodes[TABS[i]] = t
	var sep := ColorRect.new()
	sep.color = Color(Vitals.frame_color(), 0.6)
	sep.position = Vector2(TABS_W, 8)
	sep.size = Vector2(1, SLOT + 4)
	sep.mouse_filter = MOUSE_FILTER_IGNORE
	add_child(sep)
	for i in HotbarSlots.SLOTS:
		var s := SlotTile.new()
		s.position = Vector2(TABS_W + 8 + i * (SLOT + GAP), 10)
		s.size = Vector2(SLOT, SLOT)
		s.mouse_default_cursor_shape = CURSOR_POINTING_HAND
		s.gui_input.connect(_on_slot_input.bind(i))
		add_child(s)
		_slot_nodes.append(s)
	var ax := TABS_W + 8 + HotbarSlots.SLOTS * (SLOT + GAP)
	_prev = _arrow("▴", Vector2(ax, 8), -1)
	_next = _arrow("▾", Vector2(ax, 8 + SLOT - 20), 1)
	_page_label = _label("", 10, DIM, Rect2(ax, 8 + SLOT / 2 - 16, 22, 14))
	add_child(_page_label)
	_menu = PanelContainer.new()
	_menu.add_theme_stylebox_override("panel", Vitals.frame_box(Color(0.05, 0.04, 0.03, 0.95), 2))
	_menu.mouse_filter = MOUSE_FILTER_STOP
	_menu.hide()
	add_child(_menu)
	_menu_box = GridContainer.new()
	_menu_box.add_theme_constant_override("v_separation", 0)
	_menu.add_child(_menu_box)
	_draw_bar()


## Shows the Snapshot's items and spells; a Snapshot without them leaves the last shown.
func apply(s: Dictionary) -> void:
	for k in ["invent", "spells", "status"]:
		if s.has(k):
			_snap[k] = s[k]
	_draw_bar()


func _arrow(text: String, at: Vector2, step: int) -> Button:
	var b := Button.new()
	b.text = text
	b.position = at
	b.size = Vector2(22, 20)
	b.tooltip_text = "Next page (PgDn)" if step > 0 else "Previous page (PgUp)"
	InventoryColumn.style_button(b, 13)
	for k in ["normal", "hover", "pressed"]:
		var sb: StyleBoxFlat = b.get_theme_stylebox(k).duplicate()
		sb.set_content_margin_all(2)
		b.add_theme_stylebox_override(k, sb)
	b.pressed.connect(turn.bind(step))
	add_child(b)
	return b


## Turns `step` pages, within the tab's pages.
func turn(step: int) -> void:
	_page = clampi(_page + step, 0, _pages() - 1)
	close_edit()
	_draw_bar()


func page() -> int:
	return _page


func arrows_visible() -> bool:
	return _next.visible


## The ▸ button (for input and tests).
func next_arrow() -> Control:
	return _next


func _pages() -> int:
	return HotbarSlots.pages(_snap, _tab, store.common(), _pins())


func tab() -> String:
	return _tab


func set_tab(t: String) -> void:
	_tab = t
	_page = 0
	_draw_bar()


## The tab's clickable box (for input and tests).
func tab_node(t: String) -> Control:
	return _tab_nodes[t]


## Slot i's box (for input and tests).
func slot_node(i: int) -> Control:
	return _slot_nodes[i]


## The slots shown now, as HotbarSlots gives them.
func slots() -> Array:
	return _slots


## F1–F12 press their slot; true when the key was the hotbar's.
func handle_key(e: InputEventKey) -> bool:
	if not e.pressed or e.echo:
		return false
	if e.keycode >= KEY_F1 and e.keycode <= KEY_F12:
		press(e.keycode - KEY_F1)
		return true
	if e.keycode in [KEY_PAGEUP, KEY_PAGEDOWN]:
		turn(1 if e.keycode == KEY_PAGEDOWN else -1)
		return true
	return false


## Slot i sends its entry out, unless it is empty or faded.
func press(i: int) -> void:
	if i < 0 or i >= _slots.size():
		return
	var e: Dictionary = _slots[i]
	if e.is_empty() or e.get("faded", false):
		return
	chosen.emit(e)


## Opens slot i's edit list: Pin or Unpin for an item or spell, "Change to…" in Common.
func open_edit(i: int) -> void:
	close_edit()
	var e: Dictionary = _slots[i] if i >= 0 and i < _slots.size() else {}
	var lines := []
	var n := _page * HotbarSlots.SLOTS + i
	if _tab == "common":
		lines.append(["Change to…", _open_change.bind(i)])
	elif e.get("pinned", false):
		lines.append(["Unpin", func(): store.unpin(character(), _tab, n)])
	elif not e.is_empty():
		var letter: String = e.item.letter if e.has("item") else e.spell.letter
		lines.append(["Pin", func(): store.set_pin(character(), _tab, n, letter)])
	if lines.is_empty():
		return
	_show_edit(i, lines, 1)


func edit_open() -> bool:
	return _edit_slot >= 0


func edit_labels() -> Array:
	return _edit.map(func(l): return l[0])


## Picks line j of the open edit list.
func pick_edit(j: int) -> void:
	if j < 0 or j >= _edit.size():
		return
	var act: Callable = _edit[j][1]
	var keep := act.get_method() == "_open_change"
	if not keep:
		close_edit()
	act.call()
	_draw_bar()


func close_edit() -> void:
	_edit_slot = -1
	_edit = []
	_menu.hide()


## The Change to… list: Empty, then every Command.
func _open_change(i: int) -> void:
	var lines := [["Empty", _set_common.bind(i, "")]]
	for c in HotbarSlots.catalogue():
		lines.append([c.label, _set_common.bind(i, c.label)])
	_show_edit(i, lines, 4)


func _set_common(i: int, label: String) -> void:
	close_edit()
	store.set_common(_page * HotbarSlots.SLOTS + i, label)


func _show_edit(i: int, lines: Array, columns: int) -> void:
	_edit_slot = i
	_edit = lines
	for c in _menu_box.get_children():
		_menu_box.remove_child(c)
		c.queue_free()
	_menu_box.columns = columns
	for j in lines.size():
		var b := Button.new()
		b.text = lines[j][0]
		b.alignment = HORIZONTAL_ALIGNMENT_LEFT
		InventoryColumn.style_button(b, 15)
		b.pressed.connect(pick_edit.bind(j))
		_menu_box.add_child(b)
	_menu.reset_size()
	var sz := _menu.get_combined_minimum_size()
	var x := clampf(_slot_nodes[i].position.x, 0, WIDTH - sz.x)
	_menu.position = Vector2(x, -sz.y - 6)
	_menu.show()


func _process(_delta: float) -> void:
	if not _press.is_empty() and not _press.opened and Time.get_ticks_msec() - _press.msec >= LONG_PRESS * 1000:
		_press.opened = true
		open_edit(_press.slot)


func _on_tab_input(e: InputEvent, t: String) -> void:
	if e.device == InputEvent.DEVICE_ID_EMULATION:
		return # a mouse event made from a touch: the touch itself counts
	if (e is InputEventMouseButton and e.button_index == MOUSE_BUTTON_LEFT or e is InputEventScreenTouch) and e.pressed:
		accept_event()
		set_tab(t)


func _on_slot_input(e: InputEvent, i: int) -> void:
	if e.device == InputEvent.DEVICE_ID_EMULATION:
		return
	if e is InputEventMouseButton and e.pressed and e.button_index == MOUSE_BUTTON_LEFT:
		accept_event()
		close_edit()
		press(i)
	elif e is InputEventMouseButton and e.pressed and e.button_index == MOUSE_BUTTON_RIGHT:
		accept_event()
		open_edit(i)
	elif e is InputEventScreenTouch and e.pressed:
		accept_event()
		_press = {"slot": i, "msec": Time.get_ticks_msec(), "opened": false}
	elif e is InputEventScreenTouch and not _press.is_empty():
		accept_event()
		var tapped: bool = not _press.opened
		_press = {}
		if tapped:
			close_edit()
			press(i)


## The character's name, for the pins: the status title up to " the ".
func character() -> String:
	var title := String(_snap.get("status", {}).get("title", ""))
	var p := title.find(" the ")
	return title.substr(0, p) if p > 0 else title


func _pins() -> Dictionary:
	return {} if _tab == "common" else store.pins(character(), _tab)


func _draw_bar() -> void:
	var pages := _pages()
	_page = mini(_page, pages - 1) # the pack shrank
	_slots = HotbarSlots.build(_snap, _tab, store.common(), _pins(), _page)
	_prev.visible = pages > 1
	_next.visible = pages > 1
	_page_label.visible = pages > 1
	_page_label.text = "%d/%d" % [_page + 1, pages]
	for t: String in TABS:
		var n: Control = _tab_nodes[t]
		for c in n.get_children():
			c.queue_free()
		if t == _tab:
			n.add_child(_gradient(Rect2(Vector2.ZERO, n.size), Color(0.4, 0.3, 0.14), Color(0.16, 0.11, 0.05)))
		n.add_child(_label(TAB_NAMES[t], 13, GOLD if t == _tab else DIM, Rect2(Vector2.ZERO, n.size)))
	for i in _slot_nodes.size():
		_draw_slot(_slot_nodes[i], i, _slots[i])


func _draw_slot(node: Control, i: int, e: Dictionary) -> void:
	for c in node.get_children():
		c.queue_free()
	node.entry = e
	node.tooltip_text = _tip(e, i)
	var r := Rect2(Vector2.ZERO, node.size)
	var sb := Vitals.frame_box(Color(0.03, 0.025, 0.02, 0.95), 1)
	sb.border_color = Color(0.35, 0.28, 0.18)
	node.add_theme_stylebox_override("panel", sb)
	var faded: bool = e.get("faded", false)
	if not e.is_empty() and not faded:
		node.add_child(_gradient(r.grow(-2), Color(0.2, 0.15, 0.09), Color(0.06, 0.05, 0.03)))
	if e.has("item"):
		var it: Dictionary = e.item
		node.add_child(_label(it.glyph_ch, 26, LevelView.PALETTE[int(it.glyph_color) & 15], Rect2(0, -2, SLOT, SLOT - 10)))
		node.add_child(_label(e.label, 10, Vitals.text_color(), Rect2(2, SLOT - 16, SLOT - 4, 14)))
		node.add_child(_label(it.letter, 10, Color(0.75, 0.68, 0.5), Rect2(0, 1, SLOT - 4, 12), HORIZONTAL_ALIGNMENT_RIGHT))
		if int(it.quantity) > 1:
			node.add_child(_label("×%d" % it.quantity, 10, Color.WHITE, Rect2(0, 14, SLOT - 4, 12), HORIZONTAL_ALIGNMENT_RIGHT))
	elif e.has("spell"):
		var sp: Dictionary = e.spell
		node.add_child(_label("✦", 24, SCHOOL.get(sp.school, Vitals.text_color()), Rect2(0, -2, SLOT, SLOT - 10)))
		node.add_child(_label("%d Pw" % sp.pw, 10, Color(0.6, 0.75, 1), Rect2(2, SLOT - 16, SLOT - 4, 14)))
		node.add_child(_label(String(sp.letter), 10, Color(0.75, 0.68, 0.5), Rect2(0, 1, SLOT - 4, 12), HORIZONTAL_ALIGNMENT_RIGHT))
	elif faded:
		node.add_child(_label(e.label, 18, Color(0.4, 0.36, 0.3), Rect2(0, 0, SLOT, SLOT - 10)))
	elif not e.is_empty():
		node.add_child(_label(ICONS.get(e.label, e.label.substr(0, 1)), 22, GOLD, Rect2(0, -2, SLOT, SLOT - 10)))
		node.add_child(_label(SHORT.get(e.label, e.label), 10, Vitals.text_color(), Rect2(2, SLOT - 16, SLOT - 4, 14)))
	if e.get("pinned", false):
		node.add_child(_label("📌", 9, GOLD, Rect2(SLOT - 15, SLOT - 28, 14, 12)))
	node.add_child(_label("F%d" % (i + 1), 10, DIM, Rect2(3, 1, 22, 12), HORIZONTAL_ALIGNMENT_LEFT))


const SCHOOL := {"attack": Color(1, 0.45, 0.3), "healing": Color(0.4, 1, 0.5), "divination": Color(0.6, 0.7, 1),
	"enchantment": Color(1, 0.6, 1), "clerical": Color(1, 0.95, 0.6), "escape": Color(0.6, 1, 1),
	"matter": Color(0.9, 0.7, 0.4)}
## A symbol per Common Command; others show their first letter.
const ICONS := {"Search": "⌕", "Pray": "✟", "Kick": "↯", "Force": "⚒", "Loot": "⧈", "Enhance": "★",
	"Look here": "◎", "Pick up": "⇡", "Rest": "☾", "Travel": "➹", "Cast": "✦", "Fire": "➶", "Chat": "❝",
	"Offer": "♁", "Sit": "⑁", "Eat": "%", "Quaff": "!", "Read": "?", "Apply": "(", "Wield": ")",
	"Throw": "➚", "Drop": "⤓", "Drop many": "⤓", "Wear": "[", "Take off": "[", "Put on": "=", "Remove": "=",
	"Quiver": "➶", "Swap weapons": "⇄", "Discoveries": "✧", "Messages": "✉", "Attributes": "☉",
	"Overview": "▤", "Help": "?"}


## The slot's tip: an item's own tip, a spell's numbers, a Command's name; the F-key last.
func _tip(e: Dictionary, i: int) -> String:
	if e.is_empty():
		return ""
	if e.has("item"):
		return ItemVerbs.tip(e.item)
	var key := "F%d" % (i + 1)
	if e.has("spell"):
		var sp: Dictionary = e.spell
		return "%s\nLevel %d %s\n%d Pw · %d%% fail · %s" % [sp.name, sp.level, sp.school, sp.pw, sp.fail, key]
	if e.get("faded", false):
		return "%s: not in the pack\n%s" % [e.label, key]
	return "%s\n%s" % [e.label, key]


## Slot names for Commands too long for a slot; the tip has the full one.
const SHORT := {"Look here": "Look", "Drop many": "Drop+", "Swap weapons": "Swap", "Discoveries": "Known",
	"Attributes": "Attrib", "Overview": "Overvw"}


func _label(text: String, px: int, color: Color, rect: Rect2, align := HORIZONTAL_ALIGNMENT_CENTER) -> Label:
	var l := Vitals.text_label(px, color)
	l.text = text
	l.horizontal_alignment = align
	l.vertical_alignment = VERTICAL_ALIGNMENT_CENTER
	l.position = rect.position
	l.size = rect.size
	l.clip_text = true
	l.text_overrun_behavior = TextServer.OVERRUN_TRIM_ELLIPSIS
	return l


func _gradient(rect: Rect2, top: Color, bottom: Color) -> TextureRect:
	var g := Gradient.new()
	g.set_color(0, top)
	g.set_color(1, bottom)
	var gt := GradientTexture2D.new()
	gt.gradient = g
	gt.fill_to = Vector2(0, 1)
	gt.width = 4
	gt.height = 64
	var t := TextureRect.new()
	t.texture = gt
	t.expand_mode = TextureRect.EXPAND_IGNORE_SIZE
	t.stretch_mode = TextureRect.STRETCH_SCALE
	t.position = rect.position
	t.size = rect.size
	t.mouse_filter = MOUSE_FILTER_IGNORE
	return t


## A slot, holding its entry for the tip.
class SlotTile extends Panel:
	var entry := {}

	func _make_custom_tooltip(for_text: String) -> Object:
		if entry.has("item"):
			return InventoryColumn.tip_panel(entry.item)
		var p := PanelContainer.new()
		p.add_theme_stylebox_override("panel", Vitals.frame_box(Color(0.05, 0.04, 0.03, 0.94), 2))
		var v := VBoxContainer.new()
		v.add_theme_constant_override("separation", 2)
		p.add_child(v)
		var lines := for_text.split("\n")
		for i in lines.size():
			var l := Vitals.text_label(17 if i == 0 else 14, Color(1, 0.9, 0.65) if i == 0 else Vitals.text_color())
			l.text = lines[i]
			v.add_child(l)
		return p
