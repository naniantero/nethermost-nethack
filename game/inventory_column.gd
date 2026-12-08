class_name InventoryColumn
extends Control
## The Hero's pack down the right edge, always on: the Snapshot's `invent` as a 2-column grid of
## item tiles, grouped by class under headings in the Core's pack order. A tile shows the Glyph,
## a short name, the letter, the quantity, a BUC-coloured border when BUC is known and a badge
## when worn or wielded. Hovering (or a long press) shows the full name, BUC and verbs. A click
## or tap opens the context list of ItemVerbs; a pick goes out through `chosen` as keys. Tab
## collapses the column to a small tab; a narrow screen collapses it by itself. The burden word
## shows at the bottom.

signal chosen(entry: Dictionary)

const WIDTH := 2 * 140.0 + 6 + 16
const TILE := Vector2(140, 34)
const GAP := 6
const TOP := 92.0 # under LevelInfo
const NARROW := 1100.0 # a screen narrower than this (Steam Deck, phones) starts collapsed
const LONG_PRESS := 0.45 # seconds a finger rests on a tile before its tip shows
const ORDER := "$\")[%?+!=/(*`0_"
const HEADINGS := {"$": "Coins", "\"": "Amulets", ")": "Weapons", "[": "Armor", "%": "Comestibles",
	"?": "Scrolls", "+": "Spellbooks", "!": "Potions", "=": "Rings", "/": "Wands", "(": "Tools",
	"*": "Gems", "`": "Boulders/Statues", "0": "Iron Balls", "_": "Chains"}
const BUC := {"blessed": Color(0.45, 0.8, 1.0), "uncursed": Color(0.85, 0.82, 0.75), "cursed": Color(1.0, 0.3, 0.25)}
const NO_BUC := Color(0.3, 0.26, 0.2)
const BADGE := {"weapon": "⚔", "offhand": "⛨", "alt_weapon": "⚔", "quiver": "➶", "ring_left": "◯",
	"ring_right": "◯", "amulet": "◯", "eyewear": "◉"} # armour slots: ⛨

var _items := {} # letter -> invent entry
var _groups: Array = [] # [heading, [letters]]
var _tiles := {} # letter -> Control
var _burden := ""
var _collapsed := false
var _narrow := false
var _verbs_for := "" # the letter whose context list is open, or ""
var _verbs: Array = []
var _press := {} # a finger on a tile: {letter, msec}
var _panel: PanelContainer
var _list: VBoxContainer
var _scroll: ScrollContainer
var _burden_label: Label
var _tab: Button
var _menu: PanelContainer # the context list
var _menu_box: VBoxContainer
var _tip: Control # the long-press tip, or null


func _init() -> void:
	mouse_filter = MOUSE_FILTER_IGNORE
	set_anchors_and_offsets_preset(PRESET_FULL_RECT)
	_panel = PanelContainer.new()
	_panel.add_theme_stylebox_override("panel", Vitals.frame_box(Color(0.06, 0.05, 0.04, 0.82), 1))
	_panel.set_anchors_and_offsets_preset(PRESET_TOP_RIGHT)
	_panel.grow_horizontal = GROW_DIRECTION_BEGIN
	_panel.offset_left = -WIDTH - 12
	_panel.offset_right = -12
	_panel.offset_top = TOP
	_panel.mouse_filter = MOUSE_FILTER_STOP # no clicks through to the Level
	add_child(_panel)
	var col := VBoxContainer.new()
	_panel.add_child(col)
	_scroll = ScrollContainer.new()
	_scroll.horizontal_scroll_mode = ScrollContainer.SCROLL_MODE_DISABLED
	_scroll.vertical_scroll_mode = ScrollContainer.SCROLL_MODE_SHOW_NEVER
	col.add_child(_scroll)
	_list = VBoxContainer.new()
	_list.add_theme_constant_override("separation", 3)
	_list.size_flags_horizontal = SIZE_EXPAND_FILL
	_scroll.add_child(_list)
	_burden_label = Vitals.text_label(15, Vitals.kind_color().info)
	_burden_label.horizontal_alignment = HORIZONTAL_ALIGNMENT_CENTER
	_burden_label.hide()
	col.add_child(_burden_label)
	_tab = Button.new()
	_tab.text = "◂ Pack"
	_tab.tooltip_text = "Show the inventory (Tab)"
	style_button(_tab, 14)
	_tab.add_theme_stylebox_override("normal", Vitals.frame_box(Color(0.06, 0.05, 0.04, 0.82), 1))
	_tab.set_anchors_and_offsets_preset(PRESET_TOP_RIGHT)
	_tab.grow_horizontal = GROW_DIRECTION_BEGIN
	_tab.offset_right = -12
	_tab.offset_top = TOP
	_tab.pressed.connect(toggle)
	_tab.hide()
	add_child(_tab)
	_menu = PanelContainer.new()
	_menu.add_theme_stylebox_override("panel", Vitals.frame_box(Color(0.05, 0.04, 0.03, 0.95), 2))
	_menu.mouse_filter = MOUSE_FILTER_STOP
	_menu.hide()
	add_child(_menu)
	_menu_box = VBoxContainer.new()
	_menu_box.add_theme_constant_override("separation", 0)
	_menu.add_child(_menu_box)


func _ready() -> void:
	get_viewport().size_changed.connect(_fit)
	_fit()


## Collapses when the screen turns narrow, shows again when it turns wide; Tab in between wins.
func _fit() -> void:
	_fit_height()
	var narrow := get_viewport_rect().size.x < NARROW
	if narrow != _narrow:
		_narrow = narrow
		if narrow != _collapsed:
			toggle()


## Shows the Snapshot's inventory and burden; a Snapshot without them leaves the last shown.
func apply(s: Dictionary) -> void:
	if s.has("status"):
		_burden = String(s.status.get("cap", ""))
		_burden_label.text = "⚖ " + _burden
		_burden_label.visible = _burden != ""
		_fit_height.call_deferred()
		var kind: String = Vitals.icon_kind(_burden)
		_burden_label.add_theme_color_override("font_color", Vitals.kind_color()[kind])
	if not s.has("invent"):
		return
	_items.clear()
	for it: Dictionary in s.invent:
		_items[it.letter] = it
	_groups.clear()
	for c in ORDER:
		var letters := []
		for it: Dictionary in s.invent:
			if it["class"] == c:
				letters.append(it.letter)
		if not letters.is_empty():
			_groups.append([HEADINGS[c], letters])
	if _verbs_for != "" and not _items.has(_verbs_for):
		close_verbs()
	_build()


## [heading, [letters]] per class shown, in pack order.
func groups() -> Array:
	return _groups


## The Core's burden word ("Burdened"…), or "" when unburdened.
func burden() -> String:
	return _burden


## Tab: hide the column behind a small tab, or show it again.
func toggle() -> void:
	_collapsed = not _collapsed
	_panel.visible = not _collapsed
	_tab.visible = _collapsed
	if _collapsed:
		close_verbs()


func is_collapsed() -> bool:
	return _collapsed


## The tile for an item letter (for input and tests), or null.
func tile(letter: String) -> Control:
	return _tiles.get(letter)


## Opens the context list of the item's verbs beside its tile.
func open_verbs(letter: String) -> void:
	if not _items.has(letter):
		return
	_hide_tip()
	_verbs_for = letter
	_verbs = ItemVerbs.for_item(_items[letter])
	for c in _menu_box.get_children():
		c.queue_free()
	var head := Vitals.text_label(14, Color(0.85, 0.72, 0.45))
	head.text = _short(_items[letter].name)
	_menu_box.add_child(head)
	for i in _verbs.size():
		var b := Button.new()
		b.text = _verbs[i].label
		b.alignment = HORIZONTAL_ALIGNMENT_LEFT
		style_button(b, 16)
		b.pressed.connect(pick_verb.bind(i))
		_menu_box.add_child(b)
	_menu.reset_size()
	var t: Control = _tiles[letter]
	var at := t.get_global_rect()
	var sz := _menu.get_combined_minimum_size()
	var view := get_viewport_rect().size
	_menu.position = Vector2(at.position.x - sz.x - 8, clampf(at.position.y, 8, maxf(8, view.y - sz.y - 8)))
	_menu.show()


func verbs_open() -> bool:
	return _verbs_for != ""


## The open context list's verbs, in order.
func verb_labels() -> Array:
	return _verbs.map(func(e): return e.label) if verbs_open() else []


## Picks verb i of the open context list: closes it and sends its keys out.
func pick_verb(i: int) -> void:
	if not verbs_open() or i < 0 or i >= _verbs.size():
		return
	var e: Dictionary = _verbs[i]
	close_verbs()
	chosen.emit(e)


func close_verbs() -> void:
	_verbs_for = ""
	_verbs = []
	_menu.hide()


## The tip a long press shows now, or "".
func shown_tip() -> String:
	return _tip.get_meta("text") if _tip else ""


func _build() -> void:
	for c in _list.get_children():
		c.queue_free()
	_tiles.clear()
	for g in _groups:
		_list.add_child(_heading(g[0]))
		var grid := GridContainer.new()
		grid.columns = 2
		grid.add_theme_constant_override("h_separation", GAP)
		grid.add_theme_constant_override("v_separation", 4)
		_list.add_child(grid)
		for letter in g[1]:
			var t := _tile(_items[letter])
			grid.add_child(t)
			_tiles[letter] = t
	_fit_height.call_deferred() # the new tiles' sizes settle first


## As tall as the pack, at most down to the screen's bottom; longer packs scroll.
func _fit_height() -> void:
	var room := get_viewport_rect().size.y - TOP - 16 - 16 - (_burden_label.get_combined_minimum_size().y + 4
		if _burden_label.visible else 0.0)
	_scroll.custom_minimum_size.y = clampf(_list.get_combined_minimum_size().y, 0, maxf(room, TILE.y))
	_panel.reset_size()
	_panel.offset_left = -WIDTH - 12 # reset_size keeps the left edge; keep the right one
	_panel.offset_right = -12


func _heading(text: String) -> Control:
	var h := HBoxContainer.new()
	h.add_theme_constant_override("separation", 6)
	h.mouse_filter = MOUSE_FILTER_IGNORE
	var l := Vitals.text_label(13, Color(0.85, 0.72, 0.45))
	l.text = text
	h.add_child(l)
	var line := ColorRect.new()
	line.color = Color(Vitals.frame_color(), 0.6)
	line.custom_minimum_size = Vector2(0, 1)
	line.size_flags_horizontal = SIZE_EXPAND_FILL
	line.size_flags_vertical = SIZE_SHRINK_CENTER
	line.mouse_filter = MOUSE_FILTER_IGNORE
	h.add_child(line)
	return h


func _tile(it: Dictionary) -> Control:
	var t := ItemTile.new()
	t.tooltip_text = ItemVerbs.tip(it)
	t.item = it
	t.custom_minimum_size = TILE
	t.mouse_default_cursor_shape = CURSOR_POINTING_HAND
	var sb := Vitals.frame_box(Color(0.1, 0.08, 0.06, 0.95), 2)
	sb.border_color = BUC.get(it.buc, NO_BUC)
	t.add_theme_stylebox_override("panel", sb)
	t.gui_input.connect(_on_tile_input.bind(it.letter))
	var g := Vitals.text_label(20, LevelView.PALETTE[int(it.glyph_color) & 15])
	g.text = it.glyph_ch
	g.horizontal_alignment = HORIZONTAL_ALIGNMENT_CENTER
	g.vertical_alignment = VERTICAL_ALIGNMENT_CENTER
	g.position = Vector2(2, 3)
	g.size = Vector2(22, 28)
	t.add_child(g)
	var nm := Vitals.text_label(13, Vitals.text_color())
	nm.text = _short(it.name)
	nm.clip_text = true
	nm.text_overrun_behavior = TextServer.OVERRUN_TRIM_ELLIPSIS
	nm.position = Vector2(26, 7)
	nm.size = Vector2(TILE.x - 26 - (34 if it.slot != "" else 20), 20) # clear of the letter and badge
	t.add_child(nm)
	_corner(t, it.letter, Color(0.75, 0.68, 0.5), PRESET_TOP_RIGHT)
	if it.quantity > 1:
		_corner(t, str(it.quantity), Color(1, 1, 1), PRESET_BOTTOM_RIGHT)
	if it.slot != "":
		_corner(t, BADGE.get(it.slot, "⛨"), Color(1, 0.85, 0.45), PRESET_TOP_RIGHT, 14) # left of the letter
	return t


func _corner(t: Control, text: String, color: Color, preset: int, inset := 0) -> void:
	var l := Vitals.text_label(11, color)
	l.text = text
	t.add_child(l)
	l.set_anchors_and_offsets_preset(preset)
	if preset in [PRESET_TOP_RIGHT, PRESET_BOTTOM_RIGHT]:
		l.grow_horizontal = GROW_DIRECTION_BEGIN
		l.offset_right = -3 - inset
	else:
		l.offset_left = 3
	if preset in [PRESET_BOTTOM_LEFT, PRESET_BOTTOM_RIGHT]:
		l.grow_vertical = GROW_DIRECTION_BEGIN
		l.offset_bottom = 1
	else:
		l.offset_top = -1


func _on_tile_input(e: InputEvent, letter: String) -> void:
	if e.device == InputEvent.DEVICE_ID_EMULATION:
		return # a mouse event made from a touch: the touch itself counts
	if e is InputEventMouseButton and e.pressed and e.button_index == MOUSE_BUTTON_LEFT:
		accept_event()
		open_verbs(letter)
	elif e is InputEventScreenTouch and e.pressed:
		accept_event()
		_press = {"letter": letter, "msec": Time.get_ticks_msec()}
	elif e is InputEventScreenTouch and not _press.is_empty():
		accept_event()
		var tapped: bool = _tip == null
		_press = {}
		_hide_tip()
		if tapped:
			open_verbs(letter) # a tap; a long press only showed the tip


func _process(_delta: float) -> void:
	if not _press.is_empty() and _tip == null and Time.get_ticks_msec() - _press.msec >= LONG_PRESS * 1000:
		_show_tip(_press.letter)


func _show_tip(letter: String) -> void:
	_hide_tip()
	var it: Dictionary = _items.get(letter, {})
	if it.is_empty():
		return
	_tip = tip_panel(it)
	_tip.set_meta("text", ItemVerbs.tip(it))
	add_child(_tip)
	var at: Rect2 = _tiles[letter].get_global_rect()
	_tip.position = Vector2(at.position.x - _tip.get_combined_minimum_size().x - 8, at.position.y)


func _hide_tip() -> void:
	if _tip:
		_tip.queue_free()
		_tip = null


## The tip's look: the full name in gold, the BUC line in its colour, the verbs.
static func tip_panel(it: Dictionary) -> Control:
	var p := PanelContainer.new()
	p.add_theme_stylebox_override("panel", Vitals.frame_box(Color(0.05, 0.04, 0.03, 0.94), 2))
	p.mouse_filter = MOUSE_FILTER_IGNORE
	var v := VBoxContainer.new()
	v.add_theme_constant_override("separation", 2)
	p.add_child(v)
	var lines := ItemVerbs.tip(it).split("\n")
	var colors := [Color(1, 0.9, 0.65), BUC.get(it.buc, Color(0.6, 0.6, 0.6)), Vitals.text_color()]
	for i in lines.size():
		var l := Vitals.text_label(17 if i == 0 else 14, colors[mini(i, 2)])
		l.text = lines[i]
		v.add_child(l)
	return p


## "a blessed +1 long sword (weapon in hand)" -> "+1 long sword": the name without article,
## count, BUC or the worn note, for the tile.
static func _short(name: String) -> String:
	var n := name
	var p := n.find(" (")
	if p > 0:
		n = n.substr(0, p)
	var m := RegEx.create_from_string("^(an? |the |\\d+ )").search(n)
	if m:
		n = n.substr(m.get_end())
	for w in ["blessed ", "uncursed ", "cursed "]:
		if n.begins_with(w):
			n = n.substr(w.length())
	return n


## A list button in the HUD's look: serif, no frame, gold on hover. Shared with the Hotbar.
static func style_button(b: Button, px: int) -> void:
	var serif := SystemFont.new()
	serif.font_names = PackedStringArray(["Palatino", "Georgia", "DejaVu Serif", "serif"])
	b.add_theme_font_override("font", serif)
	b.add_theme_font_size_override("font_size", px)
	b.add_theme_color_override("font_color", Vitals.text_color())
	b.add_theme_color_override("font_hover_color", Color(1, 0.85, 0.4))
	var flat := StyleBoxFlat.new()
	flat.bg_color = Color(0, 0, 0, 0)
	flat.set_content_margin_all(4)
	flat.content_margin_left = 10
	flat.content_margin_right = 14
	var hover := flat.duplicate()
	hover.bg_color = RadialMenu.HOVER
	b.add_theme_stylebox_override("normal", flat)
	b.add_theme_stylebox_override("hover", hover)
	b.add_theme_stylebox_override("pressed", hover)
	b.add_theme_stylebox_override("focus", StyleBoxEmpty.new())


## An item tile whose hover tip is drawn in the HUD's look.
class ItemTile extends Panel:
	var item := {}

	func _make_custom_tooltip(_for_text: String) -> Object:
		return InventoryColumn.tip_panel(item)
