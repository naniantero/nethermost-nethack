class_name TileTip
extends CanvasLayer
## The name of the Tile under a resting mouse, in a small panel by the
## pointer. It shows DELAY seconds after the pointer settles on a Tile; a
## different Tile or a different name hides it and starts the wait again.

const DELAY := 0.3
const OFFSET := Vector2(16, 16) # right of and below the pointer

var _panel: PanelContainer
var _label: Label
var _at := Vector2.ZERO
var _tile: Variant = null
var _text := ""
var _wait := 0.0


func _ready() -> void:
	layer = 1 # over the MessageLog (added before it), under the MenuOverlay
	_panel = PanelContainer.new()
	_panel.mouse_filter = Control.MOUSE_FILTER_IGNORE
	var style := StyleBoxFlat.new()
	style.bg_color = RadialMenu.FILL
	style.set_corner_radius_all(4)
	style.set_content_margin_all(6)
	_panel.add_theme_stylebox_override("panel", style)
	_label = Label.new()
	_label.mouse_filter = Control.MOUSE_FILTER_IGNORE
	_label.add_theme_color_override("font_color", RadialMenu.TEXT)
	_panel.add_child(_label)
	add_child(_panel)
	_panel.hide()
	set_process(false)


## The pointer rests at `at` over `tile` (null: over nothing) whose name is
## `text` (""; nothing to say). The same tile and text keep the running wait.
func hover(at: Vector2, tile: Variant, text: String) -> void:
	_at = at
	if tile == null or text == "":
		hide_tip()
		return
	if tile == _tile and text == _text:
		if _panel.visible:
			_place()
		return
	hide_tip()
	_tile = tile
	_text = text
	_wait = DELAY
	set_process(true)


func hide_tip() -> void:
	_tile = null
	_text = ""
	_panel.hide()
	set_process(false)


## The text on show now, or "".
func shown() -> String:
	return _label.text if _panel.visible else ""


func _process(delta: float) -> void:
	_wait -= delta
	if _wait <= 0.0:
		set_process(false)
		_label.text = _text
		_panel.reset_size()
		_panel.show()
		_place()


func _place() -> void:
	var size := _panel.get_combined_minimum_size()
	var view := _panel.get_viewport().get_visible_rect().size
	_panel.size = size
	_panel.position = Vector2(
		clampf(_at.x + OFFSET.x, 0.0, maxf(0.0, view.x - size.x)),
		clampf(_at.y + OFFSET.y, 0.0, maxf(0.0, view.y - size.y)))
