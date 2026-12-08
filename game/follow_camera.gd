class_name FollowCamera
extends Camera3D
## Looks down at the Hero from the south, easing after them.

@export var offset := Vector3(0, 13, 6)
@export var stiffness := 6.0
## Scales the offset: below 1 the camera is closer (the Hero's death).
var zoom := 1.0
var _zoom_tween: Tween

var _focus := Vector3.ZERO
var _target := Vector3.ZERO
var _placed := false


func follow(target: Vector3) -> void:
	_target = target
	if not _placed: # first Snapshot: jump, don't fly in from the origin
		_placed = true
		_focus = target


## Eases the zoom to `to` over `secs`.
func close_in(to: float, secs: float) -> void:
	if _zoom_tween:
		_zoom_tween.kill()
	_zoom_tween = create_tween()
	_zoom_tween.tween_property(self, "zoom", to, secs).set_ease(Tween.EASE_IN_OUT).set_trans(Tween.TRANS_SINE)


func reset_zoom() -> void:
	if _zoom_tween:
		_zoom_tween.kill()
		_zoom_tween = null
	zoom = 1.0


func _process(delta: float) -> void:
	_focus = _focus.lerp(_target, 1.0 - exp(-stiffness * delta))
	position = _focus + offset * zoom
	look_at(_focus, Vector3.UP)
