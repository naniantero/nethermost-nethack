class_name FollowCamera
extends Camera3D
## Looks down at the Hero from the south, easing after them.

@export var offset := Vector3(0, 13, 6)
@export var stiffness := 6.0

var _focus := Vector3.ZERO
var _target := Vector3.ZERO
var _placed := false


func follow(target: Vector3) -> void:
	_target = target
	if not _placed: # first Snapshot: jump, don't fly in from the origin
		_placed = true
		_focus = target


func _process(delta: float) -> void:
	_focus = _focus.lerp(_target, 1.0 - exp(-stiffness * delta))
	position = _focus + offset
	look_at(_focus, Vector3.UP)
