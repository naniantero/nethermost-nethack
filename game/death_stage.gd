class_name DeathStage
extends Node
## The Hero's death, staged before NetHack's end-of-game questions: the camera
## eases in on the fallen Hero and the screen fades to black over DEATH_STAGE
## seconds, then `then` runs (the questions, the tombstone). The game is over,
## so Commands wait meanwhile (spec 4a).

const DEATH_STAGE := 2.0
const DEATH_ZOOM := 0.55
const DEATH_FADE := 0.8

var _on := false
var _tween: Tween


func start(cam: FollowCamera, fade: ColorRect, then: Callable) -> void:
	_on = true
	cam.close_in(DEATH_ZOOM, DEATH_STAGE)
	fade.color.a = 0.0
	if _tween:
		_tween.kill()
	_tween = create_tween()
	_tween.tween_interval(DEATH_STAGE - DEATH_FADE)
	_tween.tween_property(fade, "color:a", 1.0, DEATH_FADE)
	_tween.tween_callback(func():
		_on = false
		then.call())


func staging() -> bool:
	return _on


## A new game: no black, no zoom.
func reset(cam: FollowCamera, fade: ColorRect) -> void:
	if _tween:
		_tween.kill()
		_tween = null
	_on = false
	fade.color.a = 0.0
	cam.reset_zoom()
