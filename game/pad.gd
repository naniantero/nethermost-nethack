class_name Pad
## Gamepad state, read from Input so a stick let go while the Command ring
## had the events still reads as let go. Buttons are handled as events.
##   left stick, d-pad: move (Menus: cursor; item grids in 2D)    RB held: Command ring, right stick aims
##   A: pick / ring for the Hero's Tile          B: back, Esc
##   X: pick up (Menus: OK)                      Y: search
##   Start: inventory

const DEAD := 0.5 # stick deflection below this is centred
const REPEAT := 0.18 # seconds between steps while a direction is held


static func device() -> int:
	var pads := Input.get_connected_joypads()
	return pads[0] if not pads.is_empty() else 0


## A stick, or Vector2.ZERO while it is near the centre.
static func stick(left: bool) -> Vector2:
	var d := device()
	var v := Vector2(Input.get_joy_axis(d, JOY_AXIS_LEFT_X if left else JOY_AXIS_RIGHT_X),
		Input.get_joy_axis(d, JOY_AXIS_LEFT_Y if left else JOY_AXIS_RIGHT_Y))
	return v if v.length() >= DEAD else Vector2.ZERO


static func dpad() -> Vector2:
	var d := device()
	return Vector2(float(Input.is_joy_button_pressed(d, JOY_BUTTON_DPAD_RIGHT))
		- float(Input.is_joy_button_pressed(d, JOY_BUTTON_DPAD_LEFT)),
		float(Input.is_joy_button_pressed(d, JOY_BUTTON_DPAD_DOWN))
		- float(Input.is_joy_button_pressed(d, JOY_BUTTON_DPAD_UP)))


## The d-pad, else the left stick.
static func move() -> Vector2:
	var v := dpad()
	return v if v != Vector2.ZERO else stick(true)


## The NetHack direction key for a screen direction (up is north), or 0.
static func dir_key(v: Vector2) -> int:
	if v == Vector2.ZERO:
		return 0
	var k := posmod(roundi(v.angle() / (PI / 4)), 8) # 0 east, clockwise on screen
	return "lnjbhyku".unicode_at(k)
