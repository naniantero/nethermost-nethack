extends SceneTree
## The inventory column: which verbs an item gets, its tooltip, the column's groups and context list.
## Run: godot --headless --path game -s res://tests/inventory_test.gd

var fails := 0


func check(name: String, ok: bool, detail := "") -> void:
	print(("✅ " if ok else "❌ ") + name + ("" if detail == "" else " (" + detail + ")"))
	if not ok:
		fails += 1


func item(letter: String, cls: String, slot := "", buc := "", name := "a thing", quantity := 1) -> Dictionary:
	return {"letter": letter, "class": cls, "glyph": 0, "glyph_ch": cls, "glyph_color": 7, "quantity": quantity,
		"buc": buc, "slot": slot, "name": name}


## "Label:keys" per verb, keys as text, then "+" and the line picked in the Core's item Menu that
## the keys open (force_invmenu): ["Wear:W+c", "Drop:d+c"].
func verbs(it: Dictionary) -> Array:
	return ItemVerbs.for_item(it).map(func(e): return "%s:%s%s" % [e.label,
		"".join(Array(e["keys"]).map(func(k): return String.chr(k))), "+" + e.pick if e.has("pick") else ""])


## A Snapshot carrying `invent` (Core order: by letter) and the burden word.
func snap(cap := "") -> Dictionary:
	return {"status": {"cap": cap}, "invent": [
		item("a", ")", "weapon", "blessed", "a blessed +1 long sword (weapon in hand)"),
		item("b", ")", "", "", "a dagger"),
		item("c", "[", "body", "uncursed", "an uncursed +0 ring mail (being worn)"),
		item("d", "%", "", "", "3 food rations", 3),
		item("e", "!", "", "cursed", "a cursed murky potion"),
		item("$", "$", "", "", "12 gold pieces", 12),
	]}


func _column() -> void:
	root.size = Vector2i(1600, 900) # headless starts at 64x64
	var col := InventoryColumn.new()
	root.add_child(col)
	await process_frame
	col.apply(snap())
	check("groups in pack order with headings", col.groups() == [["Coins", ["$"]], ["Weapons", ["a", "b"]],
		["Armor", ["c"]], ["Comestibles", ["d"]], ["Potions", ["e"]]], str(col.groups()))
	check("no burden: empty", col.burden() == "", col.burden())
	col.apply(snap("Burdened"))
	check("burden word shown", col.burden() == "Burdened", col.burden())
	col.apply({"messages": []})
	check("a Snapshot without invent keeps the column", col.groups().size() == 5 and col.burden() == "Burdened")
	check("tile hover tip is the item tip", col.tile("a").tooltip_text == ItemVerbs.tip(snap().invent[0]),
		col.tile("a").tooltip_text)

	# A click on a tile opens its verbs; a pick sends the entry out and closes the list.
	await process_frame
	var got := []
	col.chosen.connect(func(e): got.append(e))
	var at: Vector2 = col.tile("e").get_global_rect().get_center()
	root.push_input(_mouse(at, true))
	root.push_input(_mouse(at, false))
	await process_frame
	check("click on a tile opens its verbs", col.verbs_open() and col.verb_labels() == ["Quaff", "Throw", "Drop"],
		str(col.verb_labels()))
	col.pick_verb(2)
	check("a pick sends the verb's keys", got.size() == 1 and got[0].label == "Drop"
		and Array(got[0]["keys"]) == ["d".unicode_at(0)] and got[0].pick == "e", str(got))
	check("a pick closes the list", not col.verbs_open())
	col.open_verbs("e")
	var gone := snap()
	gone.invent = gone.invent.filter(func(it): return it.letter != "e")
	col.apply(gone)
	check("the item gone: its list closes", not col.verbs_open() and col.tile("e") == null)

	# Touch: a long press shows the tip, lifting doesn't open the verbs; a tap does.
	await process_frame
	at = col.tile("a").get_global_rect().get_center()
	root.push_input(_touch(at, true))
	await create_timer(InventoryColumn.long_press() + 0.1).timeout
	check("long press shows the tip", col.shown_tip() == ItemVerbs.tip(snap().invent[0]), col.shown_tip())
	root.push_input(_touch(at, false))
	await process_frame
	check("lifting after a long press: tip gone, no verbs", col.shown_tip() == "" and not col.verbs_open())
	root.push_input(_touch(at, true))
	root.push_input(_touch(at, false))
	await process_frame
	check("a tap opens the verbs", col.verbs_open() and col.verb_labels()[0] == "Unwield", str(col.verb_labels()))

	col.toggle()
	check("Tab collapses: verbs closed, tiles hidden", col.is_collapsed() and not col.verbs_open()
		and not col.tile("a").is_visible_in_tree())
	col.toggle()
	check("Tab again shows it", not col.is_collapsed() and col.tile("a").is_visible_in_tree())
	root.size = Vector2i(900, 600)
	await process_frame
	check("a narrow screen collapses the column", col.is_collapsed())
	root.size = Vector2i(1600, 900)
	await process_frame
	check("a wide one shows it again", not col.is_collapsed())
	col.toggle()
	root.size = Vector2i(1500, 900)
	await process_frame
	check("a resize that stays wide keeps Tab's choice", col.is_collapsed())
	col.queue_free()


func _mouse(at: Vector2, pressed: bool) -> InputEventMouseButton:
	var e := InputEventMouseButton.new()
	e.button_index = MOUSE_BUTTON_LEFT
	e.pressed = pressed
	e.position = at
	e.global_position = at
	return e


func _touch(at: Vector2, pressed: bool) -> InputEventScreenTouch:
	var e := InputEventScreenTouch.new()
	e.index = 0
	e.pressed = pressed
	e.position = at
	return e


func _initialize() -> void:
	_run.call_deferred()


func _run() -> void:
	check("armour not worn: Wear, Drop", verbs(item("c", "[")) == ["Wear:W+c", "Drop:d+c"], str(verbs(item("c", "["))))
	check("armour worn: Take off, no Wear", verbs(item("c", "[", "body")) == ["Take off:T+c", "Drop:d+c"],
		str(verbs(item("c", "[", "body"))))
	check("weapon: Wield, Quiver, Throw, Drop", verbs(item("b", ")")) == ["Wield:w+b", "Quiver:Q+b", "Throw:t+b", "Drop:d+b"],
		str(verbs(item("b", ")"))))
	check("wielded weapon: Unwield (w-), no Wield", verbs(item("a", ")", "weapon")) == ["Unwield:w+-", "Quiver:Q+a",
		"Throw:t+a", "Drop:d+a"], str(verbs(item("a", ")", "weapon"))))
	check("quivered: Fire, no Quiver", verbs(item("k", ")", "quiver")) == ["Fire:f", "Wield:w+k", "Throw:t+k", "Drop:d+k"],
		str(verbs(item("k", ")", "quiver"))))
	check("alternate weapon: Swap (x)", verbs(item("b", ")", "alt_weapon"))[0] == "Swap:x",
		str(verbs(item("b", ")", "alt_weapon"))))
	var table := [
		[item("h", "="), ["Put on:P+h", "Drop:d+h"]],
		[item("h", "=", "ring_right"), ["Remove:R+h", "Drop:d+h"]],
		[item("i", "\"", "amulet"), ["Remove:R+i", "Drop:d+i"]],
		[item("e", "!"), ["Quaff:q+e", "Throw:t+e", "Drop:d+e"]],
		[item("f", "?"), ["Read:r+f", "Drop:d+f"]],
		[item("s", "+"), ["Read:r+s", "Drop:d+s"]],
		[item("d", "%"), ["Eat:e+d", "Drop:d+d"]],
		[item("g", "/"), ["Zap:z+g", "Drop:d+g"]],
		[item("j", "("), ["Apply:a+j", "Drop:d+j"]],
		[item("j", "(", "eyewear"), ["Remove:R+j", "Apply:a+j", "Drop:d+j"]],
		[item("v", "*"), ["Throw:t+v", "Drop:d+v"]],
		[item("$", "$"), ["Drop:d+$"]],
	]
	for row in table:
		var it: Dictionary = row[0]
		check("%s slot '%s': %s" % [it["class"], it.slot, row[1]], verbs(it) == row[1], str(verbs(it)))
	var sword := item("a", ")", "weapon", "blessed", "a blessed +1 long sword (weapon in hand)")
	check("tip: full name, BUC, verbs", ItemVerbs.tip(sword) == "a blessed +1 long sword (weapon in hand)\nBlessed\n"
		+ "Unwield · Quiver · Throw · Drop", ItemVerbs.tip(sword))
	check("tip: unknown BUC says so", ItemVerbs.tip(item("g", "/", "", "", "an oak wand")).get_slice("\n", 1) == "BUC unknown",
		ItemVerbs.tip(item("g", "/", "", "", "an oak wand")))
	await _column()
	print("all passed" if fails == 0 else "%d failed" % fails)
	quit()
