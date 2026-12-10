extends SceneTree
# STATE env picks what to open; SHOT is the output png; RT a unique runtime dir suffix.
var main
func _initialize(): _run.call_deferred()

func key(code, uni := 0, ctrl := false, shift := false):
	var e = InputEventKey.new()
	e.keycode = code; e.physical_keycode = code; e.unicode = uni
	e.ctrl_pressed = ctrl; e.shift_pressed = shift; e.pressed = true
	Input.parse_input_event(e)
	var u = e.duplicate(); u.pressed = false
	Input.parse_input_event(u)

func mouse_move(p: Vector2):
	var m = InputEventMouseMotion.new()
	m.position = p; m.global_position = p
	Input.parse_input_event(m)
	root.get_viewport().warp_mouse(p)

func click(p: Vector2, btn := MOUSE_BUTTON_RIGHT, release := true):
	mouse_move(p)
	var e = InputEventMouseButton.new()
	e.position = p; e.global_position = p; e.button_index = btn; e.pressed = true
	Input.parse_input_event(e)
	if release:
		var u = e.duplicate(); u.pressed = false
		Input.parse_input_event(u)

func wait(n):
	for i in n: await process_frame

func _run():
	root.size = Vector2i(int(OS.get_environment("W")), int(OS.get_environment("H")))
	var st = OS.get_environment("STATE")
	main = load("res://main.tscn").instantiate()
	main.set("RuntimeDir", "user://inv_rt_" + OS.get_environment("RT"))
	if st == "hint":
		main.set("HintsPath", "user://inv_hints_on_" + OS.get_environment("RT") + ".cfg")
	else:
		main.set("HintsPath", "user://inv_hints_off.cfg")
	root.add_child(main)
	await wait(180)
	if st == "nohud":
		for n in main.find_children("*", "CanvasLayer", true, false): n.visible = false
		for n in main.find_children("*", "Control", true, false):
			if n.get_parent() == main: n.visible = false
		await wait(10)
	match st:
		"settings": main.call("OpenSettings")
		"menu":
			main.get("Menu").call("Apply", {"menu": {"how": 2, "prompt": "Pick up what?", "items": [
				{"text": "Weapons", "selectable": false, "selected": false},
				{"text": "an uncursed +1 long sword", "selectable": true, "is_object": true, "glyph_ch": ")", "glyph_color": 6, "letter": "a", "selected": true},
				{"text": "2 daggers", "selectable": true, "is_object": true, "glyph_ch": ")", "glyph_color": 6, "letter": "b", "selected": false},
				{"text": "Potions", "selectable": false, "selected": false},
				{"text": "a sky blue potion", "selectable": true, "is_object": true, "glyph_ch": "!", "glyph_color": 14, "letter": "c", "selected": false},
				{"text": "3 murky potions", "selectable": true, "is_object": true, "glyph_ch": "!", "glyph_color": 2, "letter": "d", "selected": false}]}})
		"menu1":
			main.get("Menu").call("Apply", {"menu": {"how": 1, "prompt": "What do you want to do?", "items": [
				{"text": "Things that are here", "selectable": false, "selected": false},
				{"text": "Look at the floor", "selectable": true, "letter": "a", "selected": false},
				{"text": "Kick something", "selectable": true, "letter": "b", "selected": false},
				{"text": "Pray to your god", "selectable": true, "letter": "c", "selected": false}]}})
		"menu1c", "menu1h":
			main.get("Menu").call("Apply", {"menu": {"how": 1, "prompt": "What do you want to do?", "items": [
				{"text": "Things that are here", "selectable": false, "selected": false},
				{"text": "Look at the floor", "selectable": true, "letter": "a", "selected": false},
				{"text": "Kick something", "selectable": true, "letter": "b", "selected": false},
				{"text": "Pray to your god", "selectable": true, "letter": "c", "selected": false}]}})
			await wait(5)
			if st == "menu1c":
				main.get("Menu").call("MoveCursor", Vector2i(0, 1))
				main.get("Menu").call("MoveCursor", Vector2i(0, 1))
			else:
				var rows = main.get("Menu").get("_rows")
				mouse_move(rows[2].get_global_rect().get_center())
		"menuany":
			main.get("Menu").call("Apply", {"menu": {"how": 2, "prompt": "Which options?", "items": [
				{"text": "Booleans", "selectable": false, "selected": false},
				{"text": "autopickup", "selectable": true, "letter": "a", "selected": true},
				{"text": "autodig", "selectable": true, "letter": "b", "selected": true},
				{"text": "confirm", "selectable": true, "letter": "c", "selected": false},
				{"text": "past the letters", "selectable": true, "letter": "", "selected": true}]}})
			await wait(5)
			main.get("Menu").call("MoveCursor", Vector2i(0, 1))
			main.get("Menu").call("MoveCursor", Vector2i(0, 1))
			var rows2 = main.get("Menu").get("_rows")
			mouse_move(rows2[int(OS.get_environment("HROW")) if OS.get_environment("HROW") != "" else 3].get_global_rect().get_center())
		"history": key(KEY_P, 0, true)
		"map": key(KEY_M, 0, true)
		"verbs": main.get("Inventory").call("OpenVerbs", "a")
		"ring": click(Vector2(860, 430), MOUSE_BUTTON_RIGHT, false)
		"sheet": key(KEY_X, 0, true)
		"getpos": key(KEY_MINUS, 95, false, true)
		"text": key(KEY_NUMBERSIGN, 35)
		"hbedit": main.get("Hotbar").call("OpenEdit", 2)
		"packoff": main.get("Inventory").call("Toggle")
		"tippack": mouse_move(Vector2(1330, 252))
		"tipmap": mouse_move(Vector2(800, 445))
		"hover": mouse_move(Vector2(545, 845))
	await wait(int(OS.get_environment("WAIT")) if OS.get_environment("WAIT") != "" else 40)
	root.get_viewport().get_texture().get_image().save_png(OS.get_environment("SHOT"))
	quit()
