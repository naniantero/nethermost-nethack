class_name TileCommands
## What the Hero can do at a Tile, as Command ring entries. Each entry is
## {label, keys} (Command keys sent in order), {label, travel} (a click on
## the Tile; with `then`, keys sent once the Hero stands there) or {label, more} (a ring of further entries). Only existing
## NetHack Commands: the ring is a shortcut to keys, never a new rule.

const ESC := 27
const DIRS := {
	Vector2i(-1, -1): "y", Vector2i(0, -1): "k", Vector2i(1, -1): "u",
	Vector2i(-1, 0): "h", Vector2i(1, 0): "l",
	Vector2i(-1, 1): "b", Vector2i(0, 1): "j", Vector2i(1, 1): "n",
}


## Ctrl-<letter>.
static func ctrl(c: String) -> int:
	return c.unicode_at(0) - 96


## Meta-<letter>: NetHack's default keys for #pray, #chat and friends.
static func meta(c: String) -> int:
	return c.unicode_at(0) | 0x80


static func _k(label: String, keys: Array) -> Dictionary:
	var out := PackedInt32Array()
	for k in keys:
		if k is String:
			for ch in k:
				out.append(ch.unicode_at(0))
		else:
			out.append(k)
	return {"label": label, "keys": out}


## The first ring for `tile`, from the Snapshot `s`.
static func for_tile(s: Dictionary, tile: Vector2i) -> Array:
	var hero: Vector2i = s.hero
	var i := tile.y * LevelView.COLS + tile.x
	var terrain: int = s.terrain[i]
	var out := []
	if tile == hero:
		if terrain == LevelView.T_STAIRS_DOWN:
			out.append(_k("Go down", [">"]))
		elif terrain == LevelView.T_STAIRS_UP:
			out.append(_k("Go up", ["<"]))
		out.append(_k("Pick up", [","]))
		out.append(_k("Search", ["s"]))
		out.append(_k("Look here", [":"]))
		out.append(_k("Inventory", ["i"]))
		out.append(_k("Pray", [meta("p")]))
	else:
		var d := tile - hero
		var g: int = s.gclass[i]
		var monster: bool = s.monsters[i] >= 0 or g == LevelView.G_MONSTER
		if absi(d.x) <= 1 and absi(d.y) <= 1:
			var dir: String = DIRS[d]
			if monster:
				out.append(_k("Attack", ["F", dir]))
				out.append(_k("Chat", [meta("c"), dir]))
			if terrain == LevelView.T_DOOR_CLOSED:
				out.append(_k("Open", ["o", dir]))
			elif terrain == LevelView.T_DOOR_OPEN:
				out.append(_k("Close", ["c", dir]))
			if not monster and terrain != LevelView.T_DOOR_CLOSED:
				out.append(_k("Step", [dir]))
			if g == LevelView.G_OBJECT:
				out.append(_k("Step, pick up", [dir, ","]))
			out.append(_k("Kick", [ctrl("d"), dir]))
		else:
			out.append({"label": "Travel", "travel": tile})
			if g == LevelView.G_OBJECT:
				# `then` goes out only if the travel ends on the Tile (main checks)
				out.append({"label": "Go and pick up", "travel": tile, "then": _k("", [","]).keys})
	out.append({"label": "More…", "more": more()})
	return out


## The Tip's hint: the first two Commands of the Tile's ring, not Travel or More….
static func hint(s: Dictionary, tile: Vector2i) -> Array:
	var out := []
	for e in for_tile(s, tile):
		if out.size() < 2 and e.label not in ["Travel", "More…"]:
			out.append(e.label)
	return out


## The "More…" ring: every other Command by kind. Ones that need a direction
## or an item ask for it themselves.
static func more() -> Array:
	return [
		{"label": "Items", "more": [
			_k("Eat", ["e"]), _k("Quaff", ["q"]), _k("Read", ["r"]), _k("Apply", ["a"]),
			_k("Wield", ["w"]), _k("Throw", ["t"]), _k("Drop", ["d"]), _k("Drop many", ["D"])]},
		{"label": "Wear", "more": [
			_k("Wear", ["W"]), _k("Take off", ["T"]), _k("Put on", ["P"]), _k("Remove", ["R"]),
			_k("Quiver", ["Q"]), _k("Swap weapons", ["x"])]},
		{"label": "Actions", "more": [
			_k("Fire", ["f"]), _k("Cast", ["Z"]), _k("Kick", [ctrl("d")]), _k("Chat", [meta("c")]),
			_k("Loot", [meta("l")]), _k("Offer", [meta("o")]), _k("Sit", [meta("s")]),
			_k("Enhance", [meta("e")])]},
		{"label": "Info", "more": [
			_k("Look here", [":"]), _k("Discoveries", ["\\"]), _k("Messages", [ctrl("p")]),
			_k("Attributes", [ctrl("x")]), _k("Overview", [ctrl("o")]), _k("Help", ["?"])]},
	]


## The name of what the Tile holds, from its Glyph, for the middle of the ring.
## Nothing for an unexplored Tile: whatever Glyph it kept is not on this Level.
static func describe(s: Dictionary, tile: Vector2i) -> String:
	if tile == s.hero:
		return "You"
	var i := tile.y * LevelView.COLS + tile.x
	if s.gclass[i] == LevelView.G_UNEXPLORED:
		return ""
	return NetHackBridge.glyph_name(s.glyphs[i])


## What a Tile that deserves no name is called: the bare map, by the Glyph's own name
## (the terrain bucket also holds traps, engravings, ice, drawbridges...).
const PLAIN_NAMES := ["", "stone", "wall", "floor of a room", "dark part of a room",
	"corridor", "lit corridor"]


## True if the Tile is unexplored, bare stone, wall, floor or corridor: nothing
## worth a name. Never the Hero's Tile.
static func is_plain(s: Dictionary, tile: Vector2i) -> bool:
	if tile == s.hero:
		return false
	var i := tile.y * LevelView.COLS + tile.x
	var g: int = s.gclass[i]
	if g == LevelView.G_UNEXPLORED:
		return true
	return g == LevelView.G_TERRAIN and NetHackBridge.glyph_name(s.glyphs[i]) in PLAIN_NAMES
