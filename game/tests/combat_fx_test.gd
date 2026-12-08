extends SceneTree
## Combat effects through the real LevelView: events in a Snapshot flash, knock,
## lunge, puff dust and float words over the creatures involved, staggered, and
## never hold up apply().
## Run: godot --headless --path game -s res://tests/combat_fx_test.gd

const C := LevelView.COLS
const R := LevelView.ROWS
const HERO := Vector2i(19, 10)
const JACKAL := 0 # a species id; names are empty without a Core, see _new_view

var fails := 0
var view: LevelView


func check(name: String, ok: bool, detail := "") -> void:
	print(("✅ " if ok else "❌ ") + name + ("" if detail == "" else " (" + detail + ")"))
	if not ok:
		fails += 1


## An open lit floor, the Hero at HERO, a jackal on each Tile of `jackals`.
func snap(jackals: Array, events := [], depth := 1) -> Dictionary:
	var n := C * R
	var t := PackedByteArray(); t.resize(n); t.fill(LevelView.T_FLOOR)
	var f := PackedByteArray(); f.resize(n); f.fill(LevelView.F_SEEN | LevelView.F_CANSEE | LevelView.F_LIT)
	var g := PackedByteArray(); g.resize(n)
	var m := PackedInt32Array(); m.resize(n); m.fill(-1)
	var ch := PackedInt32Array(); ch.resize(n)
	var gl := PackedInt32Array(); gl.resize(n); gl.fill(-1)
	for p: Vector2i in jackals:
		var i := p.y * C + p.x
		g[i] = LevelView.G_MONSTER
		m[i] = JACKAL
		ch[i] = 100 # 'd'
	return {"terrain": t, "flags": f, "hero": HERO, "chars": ch, "gclass": g, "color": g,
		"monsters": m, "glyphs": gl, "lights": [], "depth": depth, "dnum": 0,
		"events": events, "hp": 16, "hp_max": 16}


func ev(kind: String, at: Vector2i, from: Vector2i) -> Dictionary:
	return {"kind": kind, "x": at.x, "y": at.y, "from_x": from.x, "from_y": from.y, "mon": JACKAL}


## Species names (mons[]) are set when a game starts: without one, seed the model
## cache under whatever id LevelView will look up for JACKAL.
func _new_view() -> LevelView:
	if view:
		view.queue_free()
	view = LevelView.new()
	root.add_child(view)
	var id := NetHackBridge.monster_name(JACKAL).replace(" ", "_")
	view._model_scenes[id] = load("res://models/monsters/jackal.glb")
	view._models[id] = []
	return view


func words() -> Array:
	return view.fx.find_children("*", "Label3D", true, false).filter(func(l: Label3D): return l.visible)


func overlay_of(model: Node3D) -> Material:
	var mi: MeshInstance3D = model.find_children("*", "MeshInstance3D", true, false)[0]
	return mi.material_overlay


func wait(secs: float) -> void:
	await create_timer(secs).timeout


func _initialize() -> void:
	_run.call_deferred()


func _run() -> void:
	var jt := Vector2i(20, 10)
	_new_view()
	await process_frame
	view.apply(snap([jt]))
	var jackal := view.model_at(jt)
	check("model_at finds the jackal", jackal != null and jackal.position.is_equal_approx(Vector3(20, 0, 10)))
	check("model_at finds the Hero", view.model_at(HERO) == view._hero)

	view.apply(snap([jt], [ev("hit", jt, HERO)]))
	await wait(0.05)
	var w := words()
	check("hit shows a word over the target", w.size() == 1 and w[0].text == "Hit" and absf(w[0].global_position.x - 20.0) < 0.3,
		str(w.map(func(l): return [l.text, l.global_position])))
	check("hit flashes the target", overlay_of(jackal) != null)
	await wait(CombatFx.FLASH_TIME + 0.1)
	check("flash clears", overlay_of(jackal) == null)
	await wait(CombatFx.WORD_TIME)
	check("word goes away", words().is_empty(), str(words().size()))

	view.apply(snap([jt], [ev("miss", jt, HERO), ev("hit", jt, HERO)]))
	await wait(0.05)
	var n1 := words().size()
	await wait(CombatFx.EVENT_STAGGER)
	var n2 := words().size()
	check("events are staggered", n1 == 1 and n2 == 2, "%d then %d" % [n1, n2])
	await wait(CombatFx.WORD_TIME + 0.2)

	# The jackal bites at the Hero and misses: it lunges, its body moves, not its root.
	var root_at := jackal.position
	var body := view.body_of(jackal)
	check("body_of is under the model", body != null and body != jackal and jackal.is_ancestor_of(body))
	var rest := body.global_position
	view.apply(snap([jt], [ev("hero_miss", HERO, jt)]))
	await wait(CombatFx.LUNGE_TIME / 2)
	var moved := body.global_position - rest
	check("miss lunges the attacker, not its root", jackal.position.is_equal_approx(root_at) and moved.x < -0.05,
		"root %s, body moved %s" % [jackal.position, moved])
	check("hero_miss floats Miss over the Hero", words().any(func(l): return l.text == "Miss" and absf(l.global_position.x - HERO.x) < 0.3))
	await wait(CombatFx.LUNGE_TIME)
	check("lunge comes back", body.global_position.is_equal_approx(rest), str(body.global_position - rest))
	await wait(CombatFx.WORD_TIME)

	# A miss on the jackal puffs dust there.
	view.apply(snap([jt], [ev("miss", jt, HERO)]))
	await wait(0.05)
	var dust := view.fx.find_children("*", "CPUParticles3D", true, false)
	check("miss puffs dust at the target", dust.size() == 1 and absf(dust[0].global_position.x - 20.0) < 0.3)
	await wait(CombatFx.WORD_TIME + 0.2)
	check("dust goes away", view.fx.find_children("*", "CPUParticles3D", true, false).is_empty())

	# The jackal hits the Hero: the Hero flashes.
	view.apply(snap([jt], [ev("hero_hit", HERO, jt)]))
	await wait(0.05)
	check("hero_hit flashes the Hero", overlay_of(view._hero_body) != null)
	await wait(CombatFx.WORD_TIME + 0.2)

	var many := []
	for k in 10:
		many.append(ev("hit", jt, HERO))
	var t0 := Time.get_ticks_usec()
	view.fx.play(many, view)
	var dt := (Time.get_ticks_usec() - t0) / 1000.0
	check("play never waits", dt < 50.0, "%.1f ms" % dt)
	await wait(10 * CombatFx.EVENT_STAGGER + CombatFx.WORD_TIME + 0.2)
	check("all ten words came and went", words().is_empty())

	print("all passed" if fails == 0 else "%d failed" % fails)
	quit(1 if fails else 0)
