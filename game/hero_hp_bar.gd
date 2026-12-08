class_name HeroHpBar
extends Control
## A small bar floating over the Hero: hit points from the Snapshot, green when
## full through yellow to red when nearly gone. Main places it every frame.

const WIDTH := 48.0
const HEIGHT := 6.0
const GAP := 4.0 # pixels between the bar and the point it floats over
const GREEN := Color(0.3, 0.85, 0.3)
const YELLOW := Color(0.95, 0.85, 0.2)
const RED := Color(0.9, 0.2, 0.15)

var fill: ColorRect


func _init() -> void:
	mouse_filter = MOUSE_FILTER_IGNORE
	size = Vector2(WIDTH, HEIGHT)
	var back := ColorRect.new()
	back.color = Color(0, 0, 0, 0.7)
	back.size = Vector2(WIDTH + 2, HEIGHT + 2)
	back.position = Vector2(-1, -1)
	back.mouse_filter = MOUSE_FILTER_IGNORE
	add_child(back)
	fill = ColorRect.new()
	fill.size = Vector2(WIDTH, HEIGHT)
	fill.color = GREEN
	fill.mouse_filter = MOUSE_FILTER_IGNORE
	add_child(fill)


## Green at 1, yellow at 0.5, red at 0; straight between.
static func hp_color(frac: float) -> Color:
	var f := clampf(frac, 0.0, 1.0)
	return RED.lerp(YELLOW, f * 2.0) if f < 0.5 else YELLOW.lerp(GREEN, (f - 0.5) * 2.0)


func set_hp(hp: int, hp_max: int) -> void:
	var f := clampf(float(hp) / hp_max, 0.0, 1.0) if hp_max > 0 else 0.0
	fill.size.x = WIDTH * f
	fill.color = hp_color(f)


## Centres the bar just above a screen point.
func place(screen_pos: Vector2) -> void:
	position = screen_pos - Vector2(WIDTH / 2, HEIGHT + GAP)
