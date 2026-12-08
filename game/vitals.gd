class_name Vitals
extends Control
## The Hero's vitals at the bottom centre, above the hotbar: HP bar on the left, Pw bar on the
## right, Lvl in a diamond with a thin XP bar under it, and a row of condition icons above, each
## with a tooltip. The numbers come from the Core's status fields ("HP:9", "(16)"); this only
## draws them. The look: bronze frames, gradient fills, a serif face.

const WIDTH := 640.0
const BAR := Vector2(250, 20)
const ICON := 34.0
const ABOVE_BOTTOM := 110.0 # pixels from the screen's bottom to the bars; the hotbar goes under
const FRAME := Color(0.62, 0.5, 0.3)
const TEXT := Color(0.92, 0.85, 0.7)
const KIND_COLOR := {"deadly": Color(1.0, 0.35, 0.28), "bad": Color(0.85, 0.4, 0.9), "info": Color(0.9, 0.75, 0.45)}
## A symbol per icon; the others show their first two letters.
const GLYPHS := {"Satiated": "◍", "Hungry": "◌", "Weak": "◌", "Fainting": "◌", "Fainted": "◌", "Burdened": "⚖",
	"Stressed": "⚖", "Strained": "⚖", "Overtaxed": "⚖", "Overloaded": "⚖", "Conf": "?", "Stun": "✶",
	"Blind": "◉", "Hallu": "✺", "Stone": "◆", "Slime": "≈", "Lev": "↑", "Fly": "↑", "Deaf": "♪", "Zzz": "z"}

var _hp := 0
var _hp_max := 0
var _pw := 0
var _pw_max := 0
var _level := 0
var _xp := 0.0 # progress to the next level, 0..1
## What each status word means and how to fix it, and how urgent it is: deadly ones kill soon,
## bad ones hurt, info ones only tell. Keys are the Core's texts: hunger, burden, conditions.
const ICONS := {
	"Satiated": ["info", "Satiated: eating more can choke you."],
	"Hungry": ["info", "Hungry: eat something soon."],
	"Weak": ["bad", "Weak: you are starving. Eat something now."],
	"Fainting": ["deadly", "Fainting: you are starving. Eat something or pray."],
	"Fainted": ["deadly", "Fainted: you are starving. Eat something or pray."],
	"Burdened": ["info", "Burdened: you carry too much and move slower. Drop something."],
	"Stressed": ["bad", "Stressed: you carry far too much. Drop something."],
	"Strained": ["bad", "Strained: you carry far too much. Drop something."],
	"Overtaxed": ["deadly", "Overtaxed: you can barely move. Drop something."],
	"Overloaded": ["deadly", "Overloaded: you can't move. Drop something."],
	"Stone": ["deadly", "Stoning: you are turning to stone. Eat a lizard corpse or something acidic, or pray."],
	"Slime": ["deadly", "Sliming: you are turning into green slime. Burn it off with fire, or pray."],
	"Strngl": ["deadly", "Strangled: take off the amulet, or pray."],
	"FoodPois": ["deadly", "Food poisoning: deadly soon. Pray, apply a unicorn horn, or drink healing."],
	"TermIll": ["deadly", "Terminally ill: deadly soon. Pray, apply a unicorn horn, or drink healing."],
	"InLava": ["deadly", "In lava: get out now."],
	"Grab": ["deadly", "Grabbed: it can drown you. Kill it or get away from the water."],
	"Submrg": ["bad", "Underwater: get out before you drown."],
	"Conf": ["bad", "Confused: you stumble and some spells and scrolls go wrong. Wait, or apply a unicorn horn."],
	"Stun": ["bad", "Stunned: you move at random. Wait, or apply a unicorn horn."],
	"Blind": ["bad", "Blind: you can't see. Wait, take off the blindfold, or apply a unicorn horn."],
	"Hallu": ["bad", "Hallucinating: what you see is wrong. Wait, or apply a unicorn horn."],
	"Parlyz": ["bad", "Paralyzed: you can't move."],
	"Zzz": ["bad", "Asleep: you can't move."],
	"Out": ["bad", "Unconscious: you can't move."],
	"Held": ["bad", "Held: a monster holds you. Kill it to get free."],
	"Trap": ["bad", "Trapped: keep moving to get free."],
	"Teth": ["bad", "Tethered to a buried ball: keep moving to get free."],
	"WLegs": ["bad", "Wounded legs: you can't kick or ride. Rest or heal."],
	"Iron": ["bad", "Iron burns you: let go of the iron."],
	"Deaf": ["info", "Deaf: you can't hear."],
	"Lev": ["info", "Levitating: you can't pick things up or go down stairs."],
	"Fly": ["info", "Flying."],
	"Ride": ["info", "Riding."],
	"Slip": ["info", "Slippery fingers: you will drop what you hold."],
	"Glow": ["info", "Glowing hands: your next hit confuses the monster."],
	"Icy": ["info", "On ice: you may slip."],
	"UHold": ["info", "You hold a monster."],
	"Bare": ["info", "Bare-handed."],
	"Busy": ["info", "Busy."],
}

var _icons: Array[Dictionary] = []
var _num := RegEx.create_from_string("-?\\d+")
var _hp_fill: TextureRect
var _hp_label: Label
var _pw_fill: TextureRect
var _pw_label: Label
var _level_label: Label
var _xp_fill: ColorRect
var _icon_row: HBoxContainer


func _init() -> void:
	mouse_filter = MOUSE_FILTER_IGNORE
	set_anchors_and_offsets_preset(PRESET_CENTER_BOTTOM)
	offset_left = -WIDTH / 2
	offset_right = WIDTH / 2
	offset_top = -ABOVE_BOTTOM - ICON - 16 # icons row, then the bars ABOVE_BOTTOM from the bottom
	offset_bottom = -ABOVE_BOTTOM + BAR.y + 20
	_icon_row = HBoxContainer.new()
	_icon_row.add_theme_constant_override("separation", 6)
	_icon_row.mouse_filter = MOUSE_FILTER_IGNORE
	add_child(_icon_row)
	var y := ICON + 16
	var hp := _bar(Vector2(0, y), Color(0.06, 0.03, 0.03, 0.85), Color(0.85, 0.2, 0.15), Color(0.45, 0.05, 0.05))
	_hp_fill = hp[0]; _hp_label = hp[1]
	var pw := _bar(Vector2(WIDTH - BAR.x, y), Color(0.03, 0.03, 0.08, 0.85), Color(0.35, 0.55, 1.0), Color(0.08, 0.15, 0.5))
	_pw_fill = pw[0]; _pw_label = pw[1]
	var diamond := Panel.new()
	diamond.add_theme_stylebox_override("panel", frame_box(Color(0.1, 0.08, 0.05, 0.95), 2))
	diamond.size = Vector2(30, 30)
	diamond.pivot_offset = Vector2(15, 15)
	diamond.rotation = PI / 4
	diamond.position = Vector2(WIDTH / 2 - 15, y - 8)
	diamond.mouse_filter = MOUSE_FILTER_IGNORE
	add_child(diamond)
	_level_label = text_label(18, Color(1, 0.88, 0.55))
	_level_label.horizontal_alignment = HORIZONTAL_ALIGNMENT_CENTER
	_level_label.position = Vector2(WIDTH / 2 - 15, y - 5)
	_level_label.size = Vector2(30, 24)
	add_child(_level_label)
	var xw := WIDTH - 2 * BAR.x - 30
	var xp_back := ColorRect.new()
	xp_back.color = Color(0.2, 0.17, 0.1)
	xp_back.position = Vector2((WIDTH - xw) / 2, y + 30)
	xp_back.size = Vector2(xw, 3)
	xp_back.mouse_filter = MOUSE_FILTER_IGNORE
	add_child(xp_back)
	_xp_fill = ColorRect.new()
	_xp_fill.color = Color(0.95, 0.78, 0.35)
	_xp_fill.position = xp_back.position
	_xp_fill.size = Vector2(0, 3)
	_xp_fill.mouse_filter = MOUSE_FILTER_IGNORE
	add_child(_xp_fill)


## A bronze-framed box, shared with LevelInfo.
static func frame_box(bg: Color, border := 1) -> StyleBoxFlat:
	var sb := StyleBoxFlat.new()
	sb.bg_color = bg
	sb.border_color = FRAME
	sb.set_border_width_all(border)
	sb.set_corner_radius_all(2)
	sb.set_content_margin_all(8)
	return sb


## A label in the HUD's serif face, outlined so it reads over the 3D view.
static func text_label(px: int, color: Color) -> Label:
	var serif := SystemFont.new()
	serif.font_names = PackedStringArray(["Palatino", "Georgia", "DejaVu Serif", "serif"])
	var l := Label.new()
	l.add_theme_font_override("font", serif)
	l.add_theme_font_size_override("font_size", px)
	l.add_theme_color_override("font_color", color)
	l.add_theme_constant_override("outline_size", 4)
	l.add_theme_color_override("font_outline_color", Color(0, 0, 0, 0.9))
	l.mouse_filter = MOUSE_FILTER_IGNORE
	return l


## A framed bar at pos: [the gradient fill, the "n / max" label].
func _bar(pos: Vector2, bg: Color, top: Color, bottom: Color) -> Array:
	var frame := Panel.new()
	frame.add_theme_stylebox_override("panel", frame_box(bg, 2))
	frame.position = pos - Vector2(3, 3)
	frame.size = BAR + Vector2(6, 6)
	frame.mouse_filter = MOUSE_FILTER_IGNORE
	add_child(frame)
	var g := Gradient.new()
	g.set_color(0, top)
	g.set_color(1, bottom)
	var gt := GradientTexture2D.new()
	gt.gradient = g
	gt.fill_to = Vector2(0, 1)
	gt.width = 4
	gt.height = 32
	var fill := TextureRect.new()
	fill.texture = gt
	fill.expand_mode = TextureRect.EXPAND_IGNORE_SIZE
	fill.stretch_mode = TextureRect.STRETCH_SCALE
	fill.position = pos
	fill.size = Vector2(0, BAR.y)
	fill.mouse_filter = MOUSE_FILTER_IGNORE
	add_child(fill)
	var l := text_label(15, Color(1, 0.95, 0.9))
	l.horizontal_alignment = HORIZONTAL_ALIGNMENT_CENTER
	l.position = pos + Vector2(0, -1)
	l.size = Vector2(BAR.x, BAR.y)
	add_child(l)
	return [fill, l]


## Shows the Snapshot's status; a Snapshot without one leaves the last shown.
func apply(s: Dictionary) -> void:
	if not s.has("status"):
		return
	var st: Dictionary = s.status
	_hp = _int(st.get("hp", ""))
	_hp_max = _int(st.get("hpmax", ""))
	_pw = _int(st.get("ene", ""))
	_pw_max = _int(st.get("enemax", ""))
	_level = _int(st.get("xp", ""))
	# The Core sends the percent only with a percent rule on experience (nethackrc).
	_xp = clampf(s.get("status_info", {}).get("exp", {}).get("percent", 0) / 100.0, 0.0, 1.0)
	_icons.clear()
	var words := [st.get("hunger", ""), st.get("cap", "")]
	words.append_array(s.get("conditions", PackedStringArray()))
	for w: String in words:
		if w == "" or w == "Not Hungry":
			continue
		var known: Array = ICONS.get(w, ["info", w])
		_icons.append({"name": w, "kind": known[0], "tip": known[1]})
	_draw_values()


func _draw_values() -> void:
	var left := BAR.x * hp_fraction()
	_hp_fill.size.x = left
	_hp_label.text = hp_text()
	var right := BAR.x * pw_fraction() # Pw fills from the right, mirroring HP
	_pw_fill.size.x = right
	_pw_fill.position.x = WIDTH - right
	_pw_label.text = pw_text()
	_level_label.text = str(_level)
	_xp_fill.size.x = (WIDTH - 2 * BAR.x - 30) * _xp
	for c in _icon_row.get_children():
		c.queue_free()
	for icon in _icons:
		_icon_row.add_child(_icon_tile(icon))


## A framed square with the icon's symbol, coloured by how urgent it is; hovering shows its tip.
func _icon_tile(icon: Dictionary) -> Control:
	var tile := Panel.new()
	tile.custom_minimum_size = Vector2(ICON, ICON)
	var c: Color = KIND_COLOR[icon.kind]
	var sb := frame_box(Color(c.r * 0.3, c.g * 0.3, c.b * 0.3, 0.9))
	sb.border_color = c if icon.kind == "deadly" else FRAME
	tile.add_theme_stylebox_override("panel", sb)
	tile.tooltip_text = icon.tip
	var l := text_label(18, c)
	l.text = GLYPHS.get(icon.name, icon.name.substr(0, 2))
	l.horizontal_alignment = HORIZONTAL_ALIGNMENT_CENTER
	l.vertical_alignment = VERTICAL_ALIGNMENT_CENTER
	l.size = Vector2(ICON, ICON)
	tile.add_child(l)
	return tile


func hp_fraction() -> float:
	return _fraction(_hp, _hp_max)


func hp_text() -> String:
	return "%d / %d" % [_hp, _hp_max]


func pw_fraction() -> float:
	return _fraction(_pw, _pw_max)


func pw_text() -> String:
	return "%d / %d" % [_pw, _pw_max]


func level() -> int:
	return _level


func xp_fraction() -> float:
	return _xp


## The condition icons, most pressing first as the Core orders them: {name, kind, tip}.
func icons() -> Array[Dictionary]:
	return _icons


func _fraction(n: int, most: int) -> float:
	return clampf(float(n) / most, 0.0, 1.0) if most > 0 else 0.0


## The number in a Core field: "HP:9" -> 9, "(16)" -> 16, "" -> 0.
func _int(text: String) -> int:
	var m := _num.search(text)
	return m.get_string().to_int() if m else 0
