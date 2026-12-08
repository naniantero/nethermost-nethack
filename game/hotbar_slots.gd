class_name HotbarSlots
## What the hotbar's slots hold, per tab: Common is the player's list of Commands, Items fills
## itself from the usable items in the pack, Spells from the spell list. Each slot is a Command
## entry {label, keys} like TileCommands', with `pick` when the keys open a Menu the slot answers
## (an item letter, a spell letter), or {} when empty. Only the Core's own keys (ADR 0003).

const SLOTS := 12
const DEFAULT_COMMON := ["Search", "Pray", "Kick", "Force", "Loot", "Enhance", "Look here", "Pick up",
	"Rest", "Travel"]


## Every Command a Common slot can hold: the defaults' own, then the Command ring's "More…" ones.
static func catalogue() -> Array:
	var out := [TileCommands._k("Search", ["s"]), TileCommands._k("Pray", [TileCommands.meta("p")]),
		TileCommands._k("Kick", [TileCommands.ctrl("d")]), TileCommands._k("Force", [TileCommands.meta("f")]),
		TileCommands._k("Loot", [TileCommands.meta("l")]), TileCommands._k("Enhance", [TileCommands.meta("e")]),
		TileCommands._k("Look here", [":"]), TileCommands._k("Pick up", [","]), TileCommands._k("Rest", ["20s"]),
		TileCommands._k("Travel", ["_"])]
	var seen := out.map(func(e): return e.label)
	for group in TileCommands.more():
		for e in group.more:
			if e.label not in seen:
				seen.append(e.label)
				out.append(e)
	return out


## The item classes Items fills itself with: food, scrolls, spellbooks, potions, rings, amulets,
## wands, tools. Weapons and armour only by pinning.
const USABLE := "%?+!=\"/("


## The 12 slots of `tab` ("common", "items", "spells") on `page`, from the Snapshot `s`.
## `common` is the Common tab's Command labels; `pins` maps a slot number (page * 12 + i) to the
## item or spell letter pinned there.
static func build(s: Dictionary, tab: String, common: Array, pins: Dictionary, page: int) -> Array:
	var all := _layout(s, tab, common, pins)
	var out := []
	for i in SLOTS:
		var n := page * SLOTS + i
		out.append(all[n] if n < all.size() else {})
	return out


## How many pages `tab` fills: at least 1.
static func pages(s: Dictionary, tab: String, common: Array, pins: Dictionary) -> int:
	return maxi(1, ceili(_layout(s, tab, common, pins).size() / float(SLOTS)))


## Every slot of the tab in order, past the first page too.
static func _layout(s: Dictionary, tab: String, common: Array, pins: Dictionary) -> Array:
	if tab == "common":
		var cat := catalogue()
		var out := []
		for label in common:
			var found := {}
			for c in cat:
				if c.label == label:
					found = c.duplicate()
			out.append(found)
		return out
	var by_letter := {} # every item or spell by letter, for pins
	var auto := []
	if tab == "items":
		for it: Dictionary in s.get("invent", []):
			by_letter[it.letter] = _item_slot(it)
		for c in InventoryColumn.order():
			if c in USABLE:
				for it: Dictionary in s.get("invent", []):
					if it["class"] == c:
						auto.append(it.letter)
	else:
		for sp: Dictionary in s.get("spells", []):
			by_letter[sp.letter] = _spell_slot(sp)
			auto.append(sp.letter)
	auto = auto.filter(func(l): return l not in pins.values())
	var out := []
	var last_pin: int = pins.keys().max() if not pins.is_empty() else -1
	var n := 0
	while not auto.is_empty() or n <= last_pin:
		if pins.has(n):
			var e: Dictionary = by_letter.get(pins[n], {"label": pins[n], "keys": PackedInt32Array(), "faded": true})
			e.pinned = true
			out.append(e)
		elif not auto.is_empty():
			out.append(by_letter[auto.pop_front()])
		else:
			out.append({})
		n += 1
	return out


static func _item_slot(it: Dictionary) -> Dictionary:
	var e: Dictionary = ItemVerbs.for_item(it)[0].duplicate()
	e.item = it
	return e


static func _spell_slot(sp: Dictionary) -> Dictionary:
	var e := TileCommands._k(String(sp.name), ["Z"])
	e.pick = String(sp.letter)
	e.spell = sp
	return e
