class_name ItemVerbs
## What the Hero can do with an inventory item, as context-list entries {label, keys, pick}: the
## Core's own key, then `pick`, the line to answer in the item Menu the key opens (force_invmenu
## in nethackrc), so the Core picks the item as if the player did (ADR 0003). Only the verbs that
## fit the item's class and whether it is worn; the Core still says no when it must.


## The verbs for an `invent` entry, most likely first; Drop last.
static func for_item(it: Dictionary) -> Array:
	var out := []
	var worn: bool = it.slot != ""
	match String(it["class"]):
		"[":
			out.append(_v("Take off", "T", it) if worn else _v("Wear", "W", it))
		")":
			match String(it.slot):
				"weapon": out.append(_v("Unwield", "w", {"letter": "-"})) # the Menu's empty-hands line
				"offhand": out.append(TileCommands._k("One weapon", ["X"])) # #twoweapon off
				"alt_weapon": out.append(TileCommands._k("Swap", ["x"]))
				"quiver": out.append(TileCommands._k("Fire", ["f"]))
			if it.slot not in ["weapon", "offhand"]:
				out.append(_v("Wield", "w", it))
			if it.slot != "quiver":
				out.append(_v("Quiver", "Q", it))
			out.append(_v("Throw", "t", it))
		"=", "\"":
			out.append(_v("Remove", "R", it) if worn else _v("Put on", "P", it))
		"!":
			out.append(_v("Quaff", "q", it))
			out.append(_v("Throw", "t", it))
		"?", "+":
			out.append(_v("Read", "r", it))
		"%":
			out.append(_v("Eat", "e", it))
		"/":
			out.append(_v("Zap", "z", it))
		"(":
			if worn: # a blindfold, towel or lenses
				out.append(_v("Remove", "R", it))
			out.append(_v("Apply", "a", it))
		"*", "`", "0":
			out.append(_v("Throw", "t", it))
	out.append(_v("Drop", "d", it))
	return out


## The tooltip: the full name, the BUC state (or that it is unknown), the verbs.
static func tip(it: Dictionary) -> String:
	var buc := String(it.buc).capitalize() if it.buc != "" else "BUC unknown"
	return "%s\n%s\n%s" % [it.name, buc, " · ".join(for_item(it).map(func(e): return e.label))]


static func _v(label: String, key: String, it: Dictionary) -> Dictionary:
	var e := TileCommands._k(label, [key])
	e.pick = String(it.letter)
	return e
