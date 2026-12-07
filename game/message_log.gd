class_name MessageLog
extends CanvasLayer
## The Core's messages over the 3D view: the newest at the bottom of a short
## list in the top-left corner, older ones fading out. A prompt waits on its
## own line at the bottom of the screen until the Core gets its answer.

const MAX_LINES := 6
const HOLD := 6.0 # seconds a message stays fully readable
const FADE := 3.0 # seconds it then takes to fade away

var _lines: VBoxContainer
var _prompt: Label
var _age := {} # Label -> seconds since it arrived


func _ready() -> void:
	_lines = VBoxContainer.new()
	_lines.position = Vector2(16, 12)
	_lines.add_theme_constant_override("separation", 2)
	add_child(_lines)
	_prompt = Label.new()
	_prompt.set_anchors_and_offsets_preset(Control.PRESET_CENTER_BOTTOM)
	_prompt.grow_horizontal = Control.GROW_DIRECTION_BOTH
	_prompt.grow_vertical = Control.GROW_DIRECTION_BEGIN
	_prompt.offset_bottom = -24
	_prompt.horizontal_alignment = HORIZONTAL_ALIGNMENT_CENTER
	_style(_prompt, 22, Color(1, 0.85, 0.4))
	_prompt.hide()
	add_child(_prompt)


## Show a Snapshot's new messages and its prompt, if any.
func apply(s: Dictionary) -> void:
	for m in s.messages:
		_add(m)
	_prompt.text = s.prompt
	_prompt.visible = s.prompt != ""


## The texts now in the log, oldest first.
func lines() -> Array:
	return _lines.get_children().map(func(l): return l.text)


func prompt_text() -> String:
	return _prompt.text if _prompt.visible else ""


func _add(text: String) -> void:
	var l := Label.new()
	l.text = text
	_style(l, 18, Color(0.92, 0.92, 0.88))
	_lines.add_child(l)
	_age[l] = 0.0
	while _lines.get_child_count() > MAX_LINES:
		var old := _lines.get_child(0)
		_age.erase(old)
		_lines.remove_child(old)
		old.queue_free()


func _process(delta: float) -> void:
	for l: Label in _age:
		_age[l] += delta
		l.modulate.a = clampf(1.0 - (_age[l] - HOLD) / FADE, 0.0, 1.0)


func _style(l: Label, size: int, color: Color) -> void:
	l.add_theme_font_size_override("font_size", size)
	l.add_theme_color_override("font_color", color)
	l.add_theme_color_override("font_outline_color", Color.BLACK)
	l.add_theme_constant_override("outline_size", 6)
