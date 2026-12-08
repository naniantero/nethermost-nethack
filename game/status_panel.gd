class_name StatusPanel
extends PanelContainer
## NetHack's status line, as tty shows it, in two lines of small monospace in
## the top-right corner (the MessageLog has the top-left). The Core formats
## each field ("HP:14", "(16)", "St:17"); this only lays them out.

## tty's line 1 and line 2: each entry is one or more fields written together.
const LINE_1 := [["title"], ["str"], ["dx"], ["co"], ["in"], ["wi"], ["ch"], ["align"]]
const LINE_2 := [["leveldesc"], ["gold"], ["hp", "hpmax"], ["ene", "enemax"], ["ac"], ["xp", "exp"],
	["time"], ["hunger"], ["cap"], ["condition"]]

var _label: Label


func _init() -> void:
	mouse_filter = MOUSE_FILTER_IGNORE
	var box := StyleBoxFlat.new()
	box.bg_color = Color(0, 0, 0, 0.45)
	box.set_content_margin_all(6)
	box.set_corner_radius_all(3)
	add_theme_stylebox_override("panel", box)
	_label = Label.new()
	var mono := SystemFont.new()
	mono.font_names = PackedStringArray(["Menlo", "DejaVu Sans Mono", "Consolas", "monospace"])
	_label.add_theme_font_override("font", mono)
	_label.add_theme_font_size_override("font_size", 13)
	_label.add_theme_color_override("font_color", Color(0.9, 0.9, 0.85))
	_label.horizontal_alignment = HORIZONTAL_ALIGNMENT_RIGHT
	add_child(_label)
	set_anchors_and_offsets_preset(PRESET_TOP_RIGHT)
	grow_horizontal = GROW_DIRECTION_BEGIN
	offset_right = -12
	offset_top = 12


static func lines(status: Dictionary) -> PackedStringArray:
	return PackedStringArray([_line(status, LINE_1), _line(status, LINE_2)])


static func _line(status: Dictionary, entries: Array) -> String:
	var parts := PackedStringArray()
	for keys in entries:
		var s := ""
		for k in keys:
			s += str(status.get(k, ""))
		if s != "":
			parts.append(s)
	return "  ".join(parts)


## Shows the Snapshot's status; a Snapshot without one leaves the last shown.
func apply(s: Dictionary) -> void:
	if s.has("status"):
		_label.text = "\n".join(lines(s.status))


func text() -> String:
	return _label.text
