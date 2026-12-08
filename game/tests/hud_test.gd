extends SceneTree
## The Hero's HP bar, the status panel and the "-N" over the Hero when HP drops.
## Run: godot --headless --path game -s res://tests/hud_test.gd

const C := LevelView.COLS
const R := LevelView.ROWS

var fails := 0


func check(name: String, ok: bool, detail := "") -> void:
	print(("✅ " if ok else "❌ ") + name + ("" if detail == "" else " (" + detail + ")"))
	if not ok:
		fails += 1


func near(a: Color, b: Color) -> bool:
	return absf(a.r - b.r) < 0.02 and absf(a.g - b.g) < 0.02 and absf(a.b - b.b) < 0.02


func snap(hp: int) -> Dictionary:
	var n := C * R
	var t := PackedByteArray(); t.resize(n); t.fill(LevelView.T_FLOOR)
	var f := PackedByteArray(); f.resize(n); f.fill(LevelView.F_SEEN | LevelView.F_CANSEE)
	var g := PackedByteArray(); g.resize(n)
	var m := PackedInt32Array(); m.resize(n); m.fill(-1)
	var ch := PackedInt32Array(); ch.resize(n)
	return {"terrain": t, "flags": f, "hero": Vector2i(10, 10), "chars": ch, "gclass": g, "color": g,
		"monsters": m, "lights": [], "depth": 1, "dnum": 0, "events": [], "hp": hp, "hp_max": 16}


func _initialize() -> void:
	_run.call_deferred()


func _run() -> void:
	var green := Color(0.3, 0.85, 0.3)
	var yellow := Color(0.95, 0.85, 0.2)
	var red := Color(0.9, 0.2, 0.15)
	check("hp colour: full is green", near(HeroHpBar.hp_color(1.0), green), str(HeroHpBar.hp_color(1.0)))
	check("hp colour: half is yellow", near(HeroHpBar.hp_color(0.5), yellow), str(HeroHpBar.hp_color(0.5)))
	check("hp colour: empty is red", near(HeroHpBar.hp_color(0.0), red), str(HeroHpBar.hp_color(0.0)))
	var c3 := HeroHpBar.hp_color(0.3)
	check("hp colour: 0.3 between yellow and red", c3.r > 0.85 and c3.g < yellow.g and c3.g > red.g, str(c3))
	check("hp colour: out of range clamps", near(HeroHpBar.hp_color(2.0), green) and near(HeroHpBar.hp_color(-1.0), red))

	var bar := HeroHpBar.new()
	root.add_child(bar)
	await process_frame
	bar.set_hp(5, 20)
	check("bar follows hp", absf(bar.fill.size.x - 0.25 * HeroHpBar.WIDTH) < 0.5, str(bar.fill.size.x))
	check("bar colour follows hp", near(bar.fill.color, HeroHpBar.hp_color(0.25)))
	bar.set_hp(0, 0)
	check("no max: empty bar, no error", bar.fill.size.x == 0.0, str(bar.fill.size.x))
	bar.place(Vector2(200, 100))
	check("bar sits centred over the point", absf(bar.position.x + HeroHpBar.WIDTH / 2 - 200) < 0.5 and bar.position.y < 100,
		str(bar.position))

	var lines := StatusPanel.lines({"title": "Hero the Stripling", "str": "St:17", "dx": "Dx:12",
		"align": "Neutral", "leveldesc": "Dlvl:1", "gold": "$:0", "hp": "HP:14", "hpmax": "(16)",
		"ene": "Pw:2", "enemax": "(2)", "ac": "AC:6", "xp": "Xp:1", "exp": "", "time": "", "condition": "Stun"})
	check("status: two lines", lines.size() == 2, str(lines))
	check("status line 1 as tty", lines.size() == 2 and lines[0].begins_with("Hero the Stripling  St:17  Dx:12  Neutral"), lines[0] if lines.size() else "")
	check("status line 2 as tty", lines.size() == 2 and "Dlvl:1" in lines[1] and "HP:14(16)" in lines[1]
		and "Pw:2(2)" in lines[1] and "Stun" in lines[1] and not "   " in lines[1], lines[1] if lines.size() == 2 else "")
	var panel := StatusPanel.new()
	root.add_child(panel)
	await process_frame
	panel.apply({"status": {"title": "Hero", "hp": "HP:3", "hpmax": "(16)"}})
	check("panel shows the lines", panel.text().contains("HP:3(16)"), panel.text())
	panel.apply({})
	check("a Snapshot without status keeps the panel", panel.text().contains("HP:3(16)"))

	var view := LevelView.new()
	root.add_child(view)
	await process_frame
	view.apply(snap(16))
	view.apply(snap(12))
	var words := view.fx.find_children("*", "Label3D", true, false).map(func(l): return l.text)
	check("HP drop floats -N", words == ["-4"], str(words))
	view.apply(snap(14))
	words = view.fx.find_children("*", "Label3D", true, false).map(func(l): return l.text)
	check("HP gain floats nothing", words == ["-4"], str(words))
	var deeper := snap(5)
	deeper.depth = 2
	view.apply(deeper)
	await process_frame
	words = view.fx.find_children("*", "Label3D", true, false).filter(func(l): return not l.is_queued_for_deletion()).map(func(l): return l.text)
	check("no -N across a Level change", words.is_empty(), str(words))

	await _death()
	print("all passed" if fails == 0 else "%d failed" % fails)
	quit(1 if fails else 0)


## Main without a Core: the runtime dir can't be made, so no game starts and
## Snapshots are fed by hand.
func _death() -> void:
	var main: Node = load("res://main.tscn").instantiate()
	main.runtime_dir = "/nonexistent-hud-test/nethack"
	root.add_child(main)
	await process_frame
	var s := snap(0)
	s.merge({"messages": PackedStringArray(["You die..."]), "prompt": "Do you want your possessions identified?",
		"choices": "ynq", "menu": {}, "status": {}, "serial": 1,
		"events": [{"kind": "hero_die", "x": 10, "y": 10, "from_x": 10, "from_y": 10, "mon": -1}]}, true)
	main._on_snapshot(s)
	check("death stages first", main.staging())
	check("the questions wait", main.messages.prompt_text() == "" and main.messages.lines().is_empty(),
		main.messages.prompt_text())
	check("not black yet", main.fade.color.a < 0.05, str(main.fade.color.a))
	main._send_key(121) # 'y'
	check("keys wait while staging", not main._awaiting)
	await create_timer(DeathStage.DEATH_STAGE + 0.15).timeout
	check("staging ends", not main.staging())
	check("then the questions", main.messages.prompt_text() == "Do you want your possessions identified?")
	check("faded to black", main.fade.color.a > 0.95, str(main.fade.color.a))
	check("camera closed in", absf(main.cam.zoom - DeathStage.DEATH_ZOOM) < 0.02, str(main.cam.zoom))
	check("the Hero collapsed", absf(absf(main.level._hero_body.rotation.z) - PI / 2) < 0.1,
		str(rad_to_deg(main.level._hero_body.rotation.z)))
	main._send_key(121)
	check("keys go through after", main._awaiting)
	main._reset_for_new_game()
	check("new game clears the fade", main.fade.color.a == 0.0 and main.cam.zoom == 1.0)
	check("new game stands the Hero up", absf(main.level._hero_body.rotation.z) < 0.01)
	main.queue_free()
