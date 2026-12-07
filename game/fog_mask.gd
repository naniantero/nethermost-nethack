class_name FogMask
extends RefCounted
## The fog-of-war mask the block shader samples by world position: R in view
## (F_CANSEE), G lit (F_LIT and F_SEEN), B and A reserved. Blurred so the values
## blend roundly across Tile edges instead of switching per Tile. Stone (no
## block) takes its brightest neighbour first, so it never dims a narrow view.
## Test: godot --headless --path game -s res://tests/fog_mask_test.gd

const RES := 4 # pixels per Tile
const C := LevelView.COLS
const R := LevelView.ROWS


static func build(terrain: PackedByteArray, flags: PackedByteArray) -> Image:
	var view := PackedFloat32Array()
	var lit := PackedFloat32Array()
	view.resize(C * R)
	lit.resize(C * R)
	for i in C * R:
		var f := flags[i]
		view[i] = 1.0 if f & LevelView.F_CANSEE else 0.0
		lit[i] = 1.0 if f & LevelView.F_LIT and f & LevelView.F_SEEN else 0.0
	view = _blur(_dilate(view, terrain))
	lit = _blur(_dilate(lit, terrain))
	var data := PackedByteArray()
	data.resize(C * R * 4)
	for i in C * R:
		data[i * 4] = roundi(view[i] * 255.0)
		data[i * 4 + 1] = roundi(lit[i] * 255.0)
		data[i * 4 + 3] = 255
	var img := Image.create_from_data(C, R, false, Image.FORMAT_RGBA8, data)
	img.resize(C * RES, R * RES, Image.INTERPOLATE_CUBIC)
	return img


## The mask value at a Tile's centre.
static func at_tile(img: Image, t: Vector2i) -> Color:
	return img.get_pixel(t.x * RES + RES / 2, t.y * RES + RES / 2)


## Blockless Tiles (no block drawn) take the max of their 8 neighbours.
static func _dilate(v: PackedFloat32Array, terrain: PackedByteArray) -> PackedFloat32Array:
	var out := v.duplicate()
	for y in R:
		for x in C:
			var t := terrain[y * C + x]
			if t != LevelView.T_NONE and t != LevelView.T_STONE:
				continue
			var m := 0.0
			for dy in range(-1, 2):
				for dx in range(-1, 2):
					var nx := x + dx
					var ny := y + dy
					if nx >= 0 and nx < C and ny >= 0 and ny < R:
						m = maxf(m, v[ny * C + nx])
			out[y * C + x] = m
	return out


## Separable [1, 2, 1] / 4 blur, x then y, indices clamped at the border.
static func _blur(v: PackedFloat32Array) -> PackedFloat32Array:
	var h := PackedFloat32Array()
	h.resize(C * R)
	for y in R:
		for x in C:
			h[y * C + x] = (v[y * C + maxi(x - 1, 0)] + 2.0 * v[y * C + x] + v[y * C + mini(x + 1, C - 1)]) * 0.25
	var out := PackedFloat32Array()
	out.resize(C * R)
	for y in R:
		for x in C:
			out[y * C + x] = (h[maxi(y - 1, 0) * C + x] + 2.0 * h[y * C + x] + h[mini(y + 1, R - 1) * C + x]) * 0.25
	return out
