class_name LevelInfo
extends PanelContainer
## Where the Hero is and how it stands, in a small bronze-framed box in the top-right corner
## (the minimap goes above it later): Dlvl, gold, turn, AC from the Core's status fields.

var _values := {"dlvl": "", "gold": "", "turn": "", "ac": ""}
var _labels := {}


func _init() -> void:
	mouse_filter = MOUSE_FILTER_IGNORE
	add_theme_stylebox_override("panel", Vitals.frame_box(Color(0.06, 0.05, 0.04, 0.8)))
	var grid := GridContainer.new()
	grid.columns = 2
	grid.add_theme_constant_override("h_separation", 22)
	add_child(grid)
	for k in ["dlvl", "gold", "turn", "ac"]:
		var l := Vitals.text_label(15, Vitals.TEXT)
		grid.add_child(l)
		_labels[k] = l
	set_anchors_and_offsets_preset(PRESET_TOP_RIGHT)
	grow_horizontal = GROW_DIRECTION_BEGIN
	offset_right = -12
	offset_top = 12


## Shows the Snapshot's status; a Snapshot without one leaves the last shown.
func apply(s: Dictionary) -> void:
	if not s.has("status"):
		return
	var st: Dictionary = s.status
	_values = {"dlvl": String(st.get("leveldesc", "")).replace(":", " "), "gold": _after_colon(st.get("gold", "")),
		"turn": _after_colon(st.get("time", "")), "ac": _after_colon(st.get("ac", ""))}
	_labels.dlvl.text = _values.dlvl
	_labels.gold.text = "◆ " + _values.gold
	_labels.turn.text = "Turn " + _values.turn if _values.turn != "" else ""
	_labels.ac.text = "⛨ " + _values.ac


## The shown values, without their icons: {dlvl, gold, turn, ac}.
func values() -> Dictionary:
	return _values


## "AC:-3" -> "-3"; "" -> "".
static func _after_colon(text: String) -> String:
	return text.get_slice(":", 1) if ":" in text else text
