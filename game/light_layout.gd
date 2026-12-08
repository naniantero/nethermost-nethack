class_name LightLayout
extends RefCounted
## Where the light of lit areas goes: torches on the walls of seen, lit rooms.
## Placement comes from Tile positions only, so a room keeps its torches as it
## is explored. Ground far from every torch stays dark (no fill lights).

const TORCH_PERIOD_X := 5 # about one torch per this many north wall Tiles
const TORCH_PERIOD_Y := 4 # same for west and east walls
const FACINGS: Array[Vector2i] = [Vector2i(0, 1), Vector2i(1, 0), Vector2i(-1, 0)]
const DOORS := [LevelView.T_DOORWAY, LevelView.T_DOOR_OPEN, LevelView.T_DOOR_CLOSED]


## Seen, lit ground: where the Core's lit areas are drawn.
static func lit_ground(terrain: PackedByteArray, flags: PackedByteArray, i: int) -> bool:
	var f := flags[i]
	var t := terrain[i]
	return (f & LevelView.F_LIT) and (f & LevelView.F_SEEN) and t != LevelView.T_STONE and t != LevelView.T_WALL


## Torches: [{"tile": wall Tile, "facing": unit step from the wall into the room}].
static func torches(terrain: PackedByteArray, flags: PackedByteArray) -> Array[Dictionary]:
	var out: Array[Dictionary] = []
	for y in LevelView.ROWS:
		for x in LevelView.COLS:
			var i := y * LevelView.COLS + x
			if terrain[i] != LevelView.T_WALL or not flags[i] & LevelView.F_SEEN:
				continue
			if LevelView.is_front_wall(terrain, x, y) or _beside_door(terrain, x, y):
				continue
			var facing := _facing(terrain, flags, x, y)
			if facing == Vector2i.ZERO:
				continue
			var keep: bool
			if facing.y == 1:
				keep = posmod(x + _h(y, 1), TORCH_PERIOD_X) == 0
			else:
				keep = posmod(y + _h(x, 2), TORCH_PERIOD_Y) == 0
			if keep:
				out.append({"tile": Vector2i(x, y), "facing": facing})
	return out


## The first room side (south, east, west) with seen, lit ground; zero if none.
static func _facing(terrain: PackedByteArray, flags: PackedByteArray, x: int, y: int) -> Vector2i:
	for d in FACINGS:
		var n := Vector2i(x, y) + d
		if n.x < 0 or n.x >= LevelView.COLS or n.y < 0 or n.y >= LevelView.ROWS:
			continue
		if lit_ground(terrain, flags, n.y * LevelView.COLS + n.x):
			return d
	return Vector2i.ZERO


static func _beside_door(terrain: PackedByteArray, x: int, y: int) -> bool:
	for dy in [-1, 0, 1]:
		for dx in [-1, 0, 1]:
			if LevelView.terrain_at(terrain, x + dx, y + dy) in DOORS:
				return true
	return false


static func _h(a: int, b: int) -> int:
	return posmod(a * 73856093 ^ b * 19349663, 1000)
