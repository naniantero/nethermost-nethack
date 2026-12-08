extends SceneTree
## The hotbar: which slots each tab gets, pins and pages, input on the bar, saved settings.
## Run: godot --headless --path game -s res://tests/hotbar_test.gd

var fails := 0


func check(name: String, ok: bool, detail := "") -> void:
	print(("✅ " if ok else "❌ ") + name + ("" if detail == "" else " (" + detail + ")"))
	if not ok:
		fails += 1


func item(letter: String, cls: String, name := "a thing", quantity := 1, slot := "") -> Dictionary:
	return {"letter": letter, "class": cls, "glyph": 0, "glyph_ch": cls, "glyph_color": 7, "quantity": quantity,
		"buc": "", "slot": slot, "name": name}


## A slot as "label:keys+pick", "" for an empty slot.
func show(slot: Dictionary) -> String:
	if slot.is_empty():
		return ""
	return "%s:%s%s" % [slot.label, "".join(Array(slot["keys"]).map(func(k): return String.chr(k))),
		"+" + slot.pick if slot.get("pick", "") != "" else ""]


func shown(slots: Array) -> Array:
	return slots.map(show)


func _initialize() -> void:
	_run.call_deferred()


func _run() -> void:
	_slots()
	_store()
	await _bar()
	print("all passed" if fails == 0 else "%d failed" % fails)
	quit(1 if fails else 0)


## A pack in the Core's order (by letter).
func pack() -> Dictionary:
	return {"invent": [
		item("a", ")", "a long sword", 1, "weapon"),
		item("b", "[", "a ring mail", 1, "body"),
		item("c", "!", "2 potions of healing", 2),
		item("d", "%", "3 food rations", 3),
		item("e", "?", "a scroll labeled FOO"),
		item("f", "/", "a wand of striking"),
		item("g", "=", "a ruby ring (on left hand)", 1, "ring_left"),
		item("h", "(", "a bag"),
		item("i", "!", "a murky potion"),
		item("$", "$", "12 gold pieces", 12),
	]}


func _slots() -> void:
	var common := HotbarSlots.build({}, "common", HotbarSlots.DEFAULT_COMMON, {}, 0)
	check("Common: 12 slots, the defaults first", common.size() == 12 and shown(common) == ["Search:s",
		"Pray:" + String.chr(TileCommands.meta("p")), "Kick:" + String.chr(4), "Force:" + String.chr(TileCommands.meta("f")),
		"Loot:" + String.chr(TileCommands.meta("l")), "Enhance:" + String.chr(TileCommands.meta("e")), "Look here::",
		"Pick up:,", "Rest:20s", "Travel:_", "", ""], str(shown(common)))

	var items := HotbarSlots.build(pack(), "items", [], {}, 0)
	check("Items: the usable items in the column's class order, each with its first verb",
		shown(items) == ["Eat:e+d", "Read:r+e", "Quaff:q+c", "Quaff:q+i", "Remove:R+g", "Zap:z+f", "Apply:a+h",
		"", "", "", "", ""], str(shown(items)))
	check("an item slot carries the item for drawing", items[2].get("item", {}).get("quantity") == 2)

	var sp := {"spells": [{"letter": "a", "name": "force bolt", "level": 1, "school": "attack", "pw": 5, "fail": 3,
		"retention": "100%"}, {"letter": "b", "name": "healing", "level": 1, "school": "healing", "pw": 5, "fail": 12,
		"retention": "100%"}]}
	var spells := HotbarSlots.build(sp, "spells", [], {}, 0)
	check("Spells: each known spell is Z, then its letter in the spell Menu",
		shown(spells).slice(0, 3) == ["force bolt:Z+a", "healing:Z+b", ""], str(shown(spells)))
	check("a spell slot carries the spell for drawing", spells[1].get("spell", {}).get("school") == "healing")

	var pinned := HotbarSlots.build(pack(), "items", [], {2: "h", 4: "a"}, 0)
	check("pins keep their place; the rest fill around them once each", shown(pinned) == ["Eat:e+d", "Read:r+e",
		"Apply:a+h", "Quaff:q+c", "Unwield:w+-", "Quaff:q+i", "Remove:R+g", "Zap:z+f", "", "", "", ""], str(shown(pinned)))
	check("a pinned slot says so", pinned[2].get("pinned", false) and not pinned[0].get("pinned", false))
	check("a weapon shows only when pinned", "Unwield:w+-" not in shown(HotbarSlots.build(pack(), "items", [], {}, 0)))
	var gone := HotbarSlots.build(pack(), "items", [], {1: "z"}, 0)
	check("a pin whose item left the pack shows faded and does nothing",
		gone[1].get("faded", false) and gone[1].get("pinned", false) and gone[1]["keys"].is_empty()
		and shown(gone)[2] == "Read:r+e", str(gone[1]))
	var spin := HotbarSlots.build(sp, "spells", [], {3: "b"}, 0)
	check("spells pin the same way", shown(spin).slice(0, 4) == ["force bolt:Z+a", "", "", "healing:Z+b"], str(shown(spin)))

	var big := {"invent": []}
	for i in 15:
		big.invent.append(item(char(97 + i), "!", "potion %d" % i))
	check("over 12 entries: two pages", HotbarSlots.pages(big, "items", [], {}) == 2
		and HotbarSlots.pages(pack(), "items", [], {}) == 1)
	check("page 2 holds the rest", shown(HotbarSlots.build(big, "items", [], {}, 1)).slice(0, 4)
		== ["Quaff:q+m", "Quaff:q+n", "Quaff:q+o", ""])


func _store() -> void:
	var path := "user://hotbar_test.cfg"
	DirAccess.remove_absolute(ProjectSettings.globalize_path(path))
	var st := HotbarStore.new(path)
	check("a new store: default Common, no pins", st.common() == HotbarSlots.DEFAULT_COMMON
		and st.pins("Agnes", "items").is_empty())
	st.set_pin("Agnes", "items", 3, "h")
	st.set_pin("Agnes", "spells", 0, "b")
	st.set_pin("Bert", "items", 1, "c")
	st.set_common(10, "Cast")
	st.set_pin("Agnes", "items", 5, "h") # the same letter moves
	var again := HotbarStore.new(path)
	check("pins come back per character and tab", again.pins("Agnes", "items") == {5: "h"}
		and again.pins("Agnes", "spells") == {0: "b"} and again.pins("Bert", "items") == {1: "c"},
		str(again.pins("Agnes", "items")))
	check("Common edits come back, shared", again.common().size() == 11 and again.common()[10] == "Cast")
	again.unpin("Agnes", "items", 5)
	check("unpin", HotbarStore.new(path).pins("Agnes", "items").is_empty())
	DirAccess.remove_absolute(ProjectSettings.globalize_path(path))


func _fkey(n: int) -> InputEventKey:
	var e := InputEventKey.new()
	e.keycode = KEY_F1 + n - 1
	e.pressed = true
	return e


func _mouse(at: Vector2, pressed: bool, button := MOUSE_BUTTON_LEFT) -> InputEventMouseButton:
	var e := InputEventMouseButton.new()
	e.position = at
	e.global_position = at
	e.button_index = button
	e.pressed = pressed
	return e


func _bar() -> void:
	root.size = Vector2i(1600, 900) # headless starts at 64x64
	var path := "user://hotbar_test.cfg"
	DirAccess.remove_absolute(ProjectSettings.globalize_path(path))
	var hb := Hotbar.new()
	hb.store = HotbarStore.new(path)
	root.add_child(hb)
	await process_frame
	var s := pack()
	s.status = {"title": "Agnes the Stripling"}
	hb.apply(s)
	var got := []
	hb.chosen.connect(func(e): got.append(show(e)))
	check("starts on Common", hb.tab() == "common")
	check("F1 sends the first slot", hb.handle_key(_fkey(1)) and got == ["Search:s"], str(got))
	got.clear()
	check("F12 on an empty slot is taken but sends nothing", hb.handle_key(_fkey(12)) and got.is_empty())
	var other := InputEventKey.new()
	other.keycode = KEY_S
	other.pressed = true
	check("other keys go on to the game", not hb.handle_key(other))

	await process_frame
	var tab_at: Vector2 = hb.tab_node("items").get_global_rect().get_center()
	root.push_input(_mouse(tab_at, true))
	root.push_input(_mouse(tab_at, false))
	await process_frame
	check("a click on a tab switches to it", hb.tab() == "items" and show(hb.slots()[0]) == "Eat:e+d", hb.tab())
	check("an item slot's tip is the item tip", hb.slot_node(0).tooltip_text == ItemVerbs.tip(pack().invent[3]),
		hb.slot_node(0).tooltip_text)
	got.clear()
	var at: Vector2 = hb.slot_node(2).get_global_rect().get_center()
	root.push_input(_mouse(at, true))
	root.push_input(_mouse(at, false))
	await process_frame
	check("a click on a slot sends it", got == ["Quaff:q+c"], str(got))
	var touch := InputEventScreenTouch.new()
	touch.position = hb.slot_node(1).get_global_rect().get_center()
	touch.pressed = true
	got.clear()
	root.push_input(touch)
	var up: InputEventScreenTouch = touch.duplicate()
	up.pressed = false
	root.push_input(up)
	await process_frame
	check("a tap on a slot sends it", got == ["Read:r+e"], str(got))

	# Editing: right click (or a long press) opens the slot's list.
	at = hb.slot_node(2).get_global_rect().get_center()
	root.push_input(_mouse(at, true, MOUSE_BUTTON_RIGHT))
	root.push_input(_mouse(at, false, MOUSE_BUTTON_RIGHT))
	await process_frame
	check("right click on an item slot offers Pin", hb.edit_open() and hb.edit_labels() == ["Pin"], str(hb.edit_labels()))
	hb.pick_edit(0)
	check("Pin pins the item where it is, saved per character", not hb.edit_open()
		and hb.store.pins("Agnes", "items") == {2: "c"} and hb.slots()[2].get("pinned", false))
	hb.open_edit(2)
	check("a pinned slot offers Unpin", hb.edit_labels() == ["Unpin"], str(hb.edit_labels()))
	hb.pick_edit(0)
	check("Unpin", hb.store.pins("Agnes", "items").is_empty())
	hb.open_edit(11)
	check("an empty item slot has no list", not hb.edit_open())
	hb.set_tab("common")
	hb.open_edit(11)
	check("a Common slot offers Change to…", hb.edit_labels() == ["Change to…"], str(hb.edit_labels()))
	hb.pick_edit(0)
	var labels: Array = hb.edit_labels()
	check("Change to… lists every Command, and Empty", labels[0] == "Empty" and "Cast" in labels and "Search" in labels
		and labels.size() == HotbarSlots.catalogue().size() + 1, str(labels.size()))
	hb.pick_edit(labels.find("Cast"))
	check("the picked Command fills the slot and is saved", show(hb.slots()[11]) == "Cast:Z"
		and hb.store.common()[11] == "Cast" and not hb.edit_open(), str(hb.store.common()))
	hb.open_edit(11)
	hb.pick_edit(0)
	hb.pick_edit(0)
	check("Empty clears it", hb.slots()[11].is_empty())
	hb.set_tab("items")
	touch.position = hb.slot_node(0).get_global_rect().get_center()
	got.clear()
	root.push_input(touch)
	await create_timer(Hotbar.long_press() + 0.3).timeout
	check("a long press opens the list", hb.edit_open() and hb.edit_labels() == ["Pin"])
	up.position = touch.position
	root.push_input(up)
	await process_frame
	check("…and lifting the finger then sends nothing", got.is_empty() and hb.edit_open(), str(got))
	hb.close_edit()

	var big := {"invent": []}
	for i in 15:
		big.invent.append(item(char(97 + i), "!", "potion %d" % i))
	hb.apply(big)
	var pgdn := InputEventKey.new()
	pgdn.keycode = KEY_PAGEDOWN
	pgdn.pressed = true
	check("PgDn turns to page 2", hb.handle_key(pgdn) and hb.page() == 1 and show(hb.slots()[0]) == "Quaff:q+m")
	check("PgDn on the last page stays", hb.handle_key(pgdn) and hb.page() == 1)
	got.clear()
	hb.handle_key(_fkey(2))
	check("F-keys act on the page shown", got == ["Quaff:q+n"], str(got))
	var pgup := pgdn.duplicate()
	pgup.keycode = KEY_PAGEUP
	hb.handle_key(pgup)
	check("PgUp turns back", hb.page() == 0)
	check("the arrows show with two pages", hb.arrows_visible())
	await process_frame
	var nx: Vector2 = hb.next_arrow().get_global_rect().get_center()
	root.push_input(_mouse(nx, true))
	root.push_input(_mouse(nx, false))
	await process_frame
	check("a click on ▸ turns the page", hb.page() == 1)
	hb.set_tab("spells")
	hb.apply({"spells": [{"letter": "a", "name": "force bolt", "level": 1, "school": "attack", "pw": 5, "fail": 3,
		"retention": "100%"}]})
	check("a spell slot's tip: name, level and school, Pw and failure", hb.slot_node(0).tooltip_text
		== "force bolt\nLevel 1 attack\n5 Pw · 3% fail · F1", hb.slot_node(0).tooltip_text)
	hb.set_tab("common")
	check("a Command slot's tip: its name and key", hb.slot_node(0).tooltip_text == "Search\nF1")
	check("another tab starts on page 1, with no arrows", hb.page() == 0 and not hb.arrows_visible())
	DirAccess.remove_absolute(ProjectSettings.globalize_path(path))
	hb.queue_free()
