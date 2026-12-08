extends SceneTree
## The Hero's HP bar, the vitals, the level info and the "-N" over the Hero when HP drops.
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
	check("bar follows hp", absf(bar.fill.size.x - 0.25 * HeroHpBar.width()) < 0.5, str(bar.fill.size.x))
	check("bar colour follows hp", near(bar.fill.color, HeroHpBar.hp_color(0.25)))
	bar.set_hp(0, 0)
	check("no max: empty bar, no error", bar.fill.size.x == 0.0, str(bar.fill.size.x))
	bar.place(Vector2(200, 100))
	check("bar sits centred over the point", absf(bar.position.x + HeroHpBar.width() / 2 - 200) < 0.5 and bar.position.y < 100,
		str(bar.position))

	await _vitals()
	await _level_info()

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


## The Core's status fields as it formats them, for a level 3 Valkyrie.
func status(over := {}) -> Dictionary:
	var st := {"hp": "HP:9", "hpmax": "(16)", "ene": "Pw:3", "enemax": "(7)", "xp": "Xp:3", "exp": "/45",
		"gold": "$:12", "ac": "AC:6", "time": "T:812", "leveldesc": "Dlvl:2", "hunger": "", "cap": ""}
	st.merge(over, true)
	return st


func _vitals() -> void:
	var v := Vitals.new()
	root.add_child(v)
	await process_frame
	v.apply({"status": status()})
	check("vitals: HP fill from the Core's text", absf(v.hp_fraction() - 9.0 / 16) < 0.001, str(v.hp_fraction()))
	check("vitals: HP text", v.hp_text() == "9 / 16", v.hp_text())
	check("vitals: Pw fill and text", absf(v.pw_fraction() - 3.0 / 7) < 0.001 and v.pw_text() == "3 / 7",
		"%s %s" % [v.pw_fraction(), v.pw_text()])
	check("vitals: Lvl", v.level() == 3, str(v.level()))
	check("vitals: no percent sent, XP bar empty", v.xp_fraction() == 0.0, str(v.xp_fraction()))
	v.apply({"status": status(), "status_info": {"exp": {"color": 11, "percent": 60, "change": 0}}})
	check("vitals: XP fill from the Core's percent", absf(v.xp_fraction() - 0.6) < 0.001, str(v.xp_fraction()))
	v.apply({})
	check("vitals: a Snapshot without status keeps them", v.hp_text() == "9 / 16" and absf(v.xp_fraction() - 0.6) < 0.001)
	v.apply({"status": status({"hp": "HP:0", "hpmax": "(0)", "ene": "", "enemax": ""})})
	check("vitals: zero or missing max, empty bars", v.hp_fraction() == 0.0 and v.pw_fraction() == 0.0)

	v.apply({"status": status({"hunger": "Weak", "cap": "Burdened"}),
		"conditions": PackedStringArray(["Stone", "Conf", "Glorp"])})
	var names: Array = v.icons().map(func(i): return i.name)
	check("icons: hunger, burden, then the Core's conditions", names == ["Weak", "Burdened", "Stone", "Conf", "Glorp"], str(names))
	var tips: Array = v.icons().map(func(i): return i.tip)
	check("icons: tooltip says what it is and how to fix it", tips[0].begins_with("Weak") and "Eat" in tips[0]
		and "Stoning" in tips[2] and "lizard" in tips[2], str(tips))
	check("icons: an unknown condition still gets a tooltip", tips[4] == "Glorp", str(tips))
	check("icons: deadly ones stand out", v.icons()[2].kind == "deadly" and v.icons()[3].kind == "bad"
		and v.icons()[1].kind == "info", str(v.icons()))
	v.apply({"status": status({"hunger": "Not Hungry"}), "conditions": PackedStringArray()})
	check("icons: nothing to show, no icons", v.icons().is_empty(), str(v.icons()))
	v.apply({"status": status({"hunger": "Hungry"})})
	check("icons: a Snapshot without conditions keeps none", v.icons().map(func(i): return i.name) == ["Hungry"], str(v.icons()))
	v.queue_free()


func _level_info() -> void:
	var info := LevelInfo.new()
	root.add_child(info)
	await process_frame
	info.apply({"status": status()})
	check("level info: Dlvl, gold, turn, AC", info.values() == {"dlvl": "Dlvl 2", "gold": "12", "turn": "812", "ac": "6"},
		str(info.values()))
	info.apply({"status": status({"leveldesc": "Home 1", "ac": "AC:-3", "time": ""})})
	check("level info: other places, negative AC, no turn", info.values() == {"dlvl": "Home 1", "gold": "12", "turn": "",
		"ac": "-3"}, str(info.values()))
	info.apply({})
	check("level info: a Snapshot without status keeps it", info.values().dlvl == "Home 1")
	info.queue_free()


## Main without a Core: the runtime dir can't be made, so no game starts and
## Snapshots are fed by hand.
func _death() -> void:
	var main: Node = load("res://main.tscn").instantiate()
	main.runtime_dir = "/nonexistent-hud-test/nethack"
	root.add_child(main)
	await process_frame
	var alive := snap(9)
	alive.merge({"status": status(), "conditions": PackedStringArray(["Conf"]), "messages": PackedStringArray(),
		"prompt": "", "choices": "", "menu": {}}, true)
	main._on_snapshot(alive)
	check("main: the Snapshot reaches the vitals", main.vitals.hp_text() == "9 / 16"
		and main.vitals.icons().size() == 1, main.vitals.hp_text())
	check("main: the Snapshot reaches the level info", main.level_info.values().dlvl == "Dlvl 2", str(main.level_info.values()))
	check("main: the status text is gone", main.get_node_or_null("Hud/Status") == null)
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
	await create_timer(DeathStage.death_stage() + 0.15).timeout
	check("staging ends", not main.staging())
	check("then the questions", main.messages.prompt_text() == "Do you want your possessions identified?")
	check("faded to black", main.fade.color.a > 0.95, str(main.fade.color.a))
	check("camera closed in", absf(main.cam.zoom - DeathStage.death_zoom()) < 0.02, str(main.cam.zoom))
	check("the Hero collapsed", absf(absf(main.level._hero_body.rotation.z) - PI / 2) < 0.1,
		str(rad_to_deg(main.level._hero_body.rotation.z)))
	main._send_key(121)
	check("keys go through after", main._awaiting)
	main._reset_for_new_game()
	check("new game clears the fade", main.fade.color.a == 0.0 and main.cam.zoom == 1.0)
	check("new game stands the Hero up", absf(main.level._hero_body.rotation.z) < 0.01)
	main.queue_free()
