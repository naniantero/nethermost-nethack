class_name LightLayout
extends RefCounted
## Where the light of lit areas goes: torches on the walls of seen, lit rooms,
## and dim inner fills where ground is far from every torch. Placement comes
## from Tile positions only, so a room keeps its torches as it is explored.

const TORCH_PERIOD_X := 5 # about one torch per this many north wall Tiles
const TORCH_PERIOD_Y := 4 # same for west and east walls
## A torch's usable reach across the floor: ground farther than this from every
## torch of its area gets a fill.
const FILL_DISTANCE := LevelView.TORCH_RANGE - 1.0
const FILL_GRID := Vector2i(8, 5) # at most one fill per cell of this size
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


## Inner fills: Tile positions of dim lights over ground beyond the reach of
## every torch of its area. Ground is grouped in FILL_GRID cells; a cell with
## such ground gets one fill, on the area Tile nearest the middle of the area's
## Tiles in that cell. A lit area no torch faces into gets fills all over.
static func fills(terrain: PackedByteArray, flags: PackedByteArray, torch_list: Array[Dictionary]) -> Array[Vector2]:
	var out: Array[Vector2] = []
	for area in _areas(terrain, flags):
		var mine := {}
		for i in area:
			mine[i] = true
		var lit_at: Array[Vector2] = []
		for tr in torch_list:
			var p: Vector2i = tr.tile + tr.facing
			if mine.has(p.y * LevelView.COLS + p.x):
				lit_at.append(Vector2(p))
		var dark_cells := {}
		for i in area:
			var p := Vector2(i % LevelView.COLS, i / LevelView.COLS)
			if not lit_at.any(func(q): return q.distance_to(p) <= FILL_DISTANCE):
				dark_cells[_cell(p)] = true
		var sums := {} # cell -> [sum of its area Tiles, count]
		for i in area:
			var p := Vector2(i % LevelView.COLS, i / LevelView.COLS)
			var c := _cell(p)
			if dark_cells.has(c):
				var s: Array = sums.get(c, [Vector2.ZERO, 0])
				sums[c] = [s[0] + p, s[1] + 1]
		var best := {} # cell -> area Tile nearest the middle of its area Tiles
		for i in area:
			var p := Vector2(i % LevelView.COLS, i / LevelView.COLS)
			var c := _cell(p)
			if not sums.has(c):
				continue
			var mid: Vector2 = sums[c][0] / sums[c][1]
			if not best.has(c) or p.distance_squared_to(mid) < best[c].distance_squared_to(mid):
				best[c] = p
		var cells := best.keys()
		cells.sort()
		for c in cells:
			out.append(best[c])
	return out


static func _cell(p: Vector2) -> Vector2i:
	return Vector2i(int(p.x) / FILL_GRID.x, int(p.y) / FILL_GRID.y)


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


## Seen, lit ground in 8-connected areas, each a list of Tile indices.
static func _areas(terrain: PackedByteArray, flags: PackedByteArray) -> Array:
	var areas := []
	var done := PackedByteArray()
	done.resize(LevelView.COLS * LevelView.ROWS)
	for start in LevelView.COLS * LevelView.ROWS:
		if done[start] or not lit_ground(terrain, flags, start):
			continue
		var area: Array[int] = []
		var stack: Array[int] = [start]
		done[start] = 1
		while not stack.is_empty():
			var i: int = stack.pop_back()
			area.append(i)
			var x := i % LevelView.COLS
			var y := i / LevelView.COLS
			for dy in [-1, 0, 1]:
				for dx in [-1, 0, 1]:
					var nx: int = x + dx
					var ny: int = y + dy
					if nx < 0 or nx >= LevelView.COLS or ny < 0 or ny >= LevelView.ROWS:
						continue
					var n := ny * LevelView.COLS + nx
					if not done[n] and lit_ground(terrain, flags, n):
						done[n] = 1
						stack.append(n)
		area.sort() # positions decide, not flood order
		areas.append(area)
	return areas
