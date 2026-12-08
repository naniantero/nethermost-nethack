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


## Puts an object glyph (a corpse: chars '%') on a Tile of a Snapshot.
func with_object(s: Dictionary, at: Vector2i, glyph: int) -> Dictionary:
	var i := at.y * C + at.x
	s.gclass[i] = LevelView.G_OBJECT
	s.chars[i] = 37 # '%'
	s.glyphs[i] = glyph
	s.monsters[i] = -1
	return s


## A corpse glyph of the JACKAL species (glyph arithmetic needs no Core).
func corpse_glyph() -> int:
	for g in 20000:
		if NetHackBridge.corpse_species(g) == JACKAL:
			return g
	return -1


func decals() -> Array:
	return view.fx.find_children("*", "Decal", true, false).filter(func(d: Decal): return d.visible)


func corpses() -> Array:
	var id := NetHackBridge.monster_name(JACKAL).replace(" ", "_")
	return view._corpses.get(id, []).filter(func(m: Node3D): return m.visible)


func cards_at(tile: Vector2i) -> Array:
	return view._cards.filter(func(l: Label3D):
		return l.visible and absf(l.position.x - tile.x) < 0.1 and absf(l.position.z - tile.y) < 0.1)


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
	await wait(CombatFx.flash_time() + 0.1)
	check("flash clears", overlay_of(jackal) == null)
	await wait(CombatFx.word_time())
	check("word goes away", words().is_empty(), str(words().size()))

	view.apply(snap([jt], [ev("miss", jt, HERO), ev("hit", jt, HERO)]))
	await wait(0.05)
	var n1 := words().size()
	await wait(CombatFx.event_stagger())
	var n2 := words().size()
	check("events are staggered", n1 == 1 and n2 == 2, "%d then %d" % [n1, n2])
	await wait(CombatFx.word_time() + 0.2)

	# The jackal bites at the Hero and misses: it lunges, its body moves, not its root.
	var root_at := jackal.position
	var body := view.body_of(jackal)
	check("body_of is under the model", body != null and body != jackal and jackal.is_ancestor_of(body))
	var rest := body.global_position
	view.apply(snap([jt], [ev("hero_miss", HERO, jt)]))
	await wait(CombatFx.lunge_time() / 2)
	var moved := body.global_position - rest
	check("miss lunges the attacker, not its root", jackal.position.is_equal_approx(root_at) and moved.x < -0.05,
		"root %s, body moved %s" % [jackal.position, moved])
	check("hero_miss floats Miss over the Hero", words().any(func(l): return l.text == "Miss" and absf(l.global_position.x - HERO.x) < 0.3))
	await wait(CombatFx.lunge_time())
	check("lunge comes back", body.global_position.is_equal_approx(rest), str(body.global_position - rest))
	await wait(CombatFx.word_time())

	# A miss on the jackal puffs dust there.
	view.apply(snap([jt], [ev("miss", jt, HERO)]))
	await wait(0.05)
	var dust := view.fx.find_children("*", "CPUParticles3D", true, false)
	check("miss puffs dust at the target", dust.size() == 1 and absf(dust[0].global_position.x - 20.0) < 0.3)
	await wait(CombatFx.word_time() + 0.2)
	check("dust goes away", view.fx.find_children("*", "CPUParticles3D", true, false).is_empty())

	# The jackal hits the Hero: the Hero flashes.
	view.apply(snap([jt], [ev("hero_hit", HERO, jt)]))
	await wait(0.05)
	check("hero_hit flashes the Hero", overlay_of(view._hero_body) != null)
	await wait(CombatFx.word_time() + 0.2)

	var many := []
	for k in 10:
		many.append(ev("hit", jt, HERO))
	var t0 := Time.get_ticks_usec()
	view.fx.play(many, view)
	var dt := (Time.get_ticks_usec() - t0) / 1000.0
	check("play never waits", dt < 50.0, "%.1f ms" % dt)
	await wait(10 * CombatFx.event_stagger() + CombatFx.word_time() + 0.2)
	check("all ten words came and went", words().is_empty())

	await _deaths()
	await _review_fixes()
	await _clips()
	print("all passed" if fails == 0 else "%d failed" % fails)
	quit(1 if fails else 0)


func _deaths() -> void:
	var jt := Vector2i(20, 10)
	var other := Vector2i(22, 10)
	_new_view()
	await process_frame
	view.apply(snap([jt]))
	var jackal := view.model_at(jt)
	view.apply(snap([], [ev("kill", jt, jt)]))
	check("killed monster falls: still drawn at its Tile", is_instance_valid(jackal) and jackal.visible
		and jackal.position.is_equal_approx(Vector3(20, 0, 10)))
	check("the falling model is no longer in the pool", not view._models.values().any(func(p): return p.has(jackal)))
	await wait(CombatFx.fall_time() + CombatFx.sink_time() + 0.2)
	check("killed monster is freed after falling and sinking", not is_instance_valid(jackal))
	check("kill leaves blood", decals().size() == 1 and Vector2(decals()[0].global_position.x, decals()[0].global_position.z).distance_to(Vector2(20, 10)) < 0.3)

	# One blow: hit then kill on a monster already gone from the Snapshot.
	view.apply(snap([jt]))
	jackal = view.model_at(jt)
	view.apply(snap([], [ev("hit", jt, HERO), ev("kill", jt, jt)]))
	check("hit then kill on a vanished monster flashes the dying one", is_instance_valid(jackal) and overlay_of(jackal) != null)
	await wait(CombatFx.fall_time() + CombatFx.sink_time() + 0.2)

	# Two jackals, the first dies: the survivor keeps its own instance and stays put.
	view.apply(snap([jt, other]))
	var dead := view.model_at(jt)
	var survivor := view.model_at(other)
	view.apply(snap([other], [ev("kill", jt, jt)]))
	check("survivor keeps its instance", view.model_at(other) == survivor and survivor.position.is_equal_approx(Vector3(22, 0, 10)),
		str(survivor.position))
	check("the dying one is a different object", view._dying.get(jt) == dead and dead != survivor)
	await wait(CombatFx.fall_time() + CombatFx.sink_time() + 0.2)

	# The Core leaves a corpse: the species' model lies there instead of the % Card.
	var cg := corpse_glyph()
	check("a jackal corpse glyph exists", cg >= 0)
	view.apply(snap([jt]))
	jackal = view.model_at(jt)
	view.apply(with_object(snap([], [ev("kill", jt, jt)]), jt, cg))
	check("corpse waits for the fall", corpses().is_empty())
	await wait(CombatFx.fall_time() + 0.1)
	var lying := corpses()
	check("corpse model replaces the % Card", lying.size() == 1 and lying[0].position.is_equal_approx(Vector3(20, 0, 10))
		and cards_at(jt).is_empty(), "%d corpses, %d cards" % [lying.size(), cards_at(jt).size()])
	if lying.size() == 1:
		var tilt := absf(view.body_of(lying[0]).rotation.z)
		check("corpse lies on its side", absf(tilt - PI / 2) < 0.1, str(rad_to_deg(tilt)))
	check("the fallen model hands over to the corpse", not is_instance_valid(jackal) or not jackal.visible)
	view.apply(with_object(snap([]), jt, cg))
	check("corpse stays while the object does", corpses().size() == 1)
	view.apply(snap([]))
	check("corpse goes with the object", corpses().is_empty())

	# Level change mid-effect: nothing from the old Level stays.
	view.apply(snap([jt]))
	jackal = view.model_at(jt)
	view.apply(snap([], [ev("hit", jt, HERO), ev("kill", jt, jt)]))
	view.apply(snap([], [], 2))
	await process_frame
	check("level change clears blood", decals().is_empty(), str(decals().size()))
	check("level change clears dying models", view._dying.is_empty() and not is_instance_valid(jackal))
	check("level change clears words", words().is_empty())
	await wait(CombatFx.event_stagger() * 2)
	check("old Level's staggered events don't play on the new one", words().is_empty())

	# A corpse of a species with no model keeps its Card.
	_new_view()
	view._model_scenes[NetHackBridge.monster_name(JACKAL).replace(" ", "_")] = null
	await process_frame
	view.apply(with_object(snap([]), jt, cg))
	var cs := cards_at(jt)
	check("corpse without a model keeps its Card", cs.size() == 1 and cs[0].text == "%")


func anim_of(model: Node3D) -> AnimationPlayer:
	return model.find_child("AnimationPlayer", true, false)


## Monster models carry one-shot attack, hurt and die clips; the effects play them.
func _clips() -> void:
	for path in ["res://models/monsters/jackal.glb", "res://models/monsters/valkyrie.glb"]:
		var m: Node3D = (load(path) as PackedScene).instantiate()
		var names := anim_of(m).get_animation_list()
		check("%s carries combat clips" % path.get_file(),
			["idle", "walk", "attack", "hurt", "die"].all(func(n): return n in names), str(names))
		m.free()
	var jt := Vector2i(20, 10)
	_new_view()
	await process_frame
	view.apply(snap([jt]))
	var jackal := view.model_at(jt)
	view.apply(snap([jt], [ev("hero_miss", HERO, jt)]))
	check("the attacker plays attack", anim_of(jackal).current_animation == "attack", anim_of(jackal).current_animation)
	check("attack plays once", anim_of(jackal).get_animation("attack").loop_mode == Animation.LOOP_NONE)
	await wait(anim_of(jackal).get_animation("attack").length + 0.3)
	check("then back to idle", anim_of(jackal).current_animation == "idle", anim_of(jackal).current_animation)
	view.apply(snap([jt], [ev("hit", jt, HERO)]))
	check("the target plays hurt", anim_of(jackal).current_animation == "hurt", anim_of(jackal).current_animation)
	view.apply(snap([], [ev("kill", jt, jt)]))
	check("the killed one plays die", anim_of(jackal).current_animation == "die", anim_of(jackal).current_animation)
	await wait(CombatFx.fall_time())
	check("die doesn't also tip the rig", is_instance_valid(jackal) and absf(view.body_of(jackal).rotation.z) < 0.01)


## Like snap(), with a species per Tile: {Vector2i: mon}.
func snap_mons(mons: Dictionary, events := [], depth := 1) -> Dictionary:
	var s := snap([], events, depth)
	for p: Vector2i in mons:
		var i := p.y * C + p.x
		s.gclass[i] = LevelView.G_MONSTER
		s.monsters[i] = mons[p]
		s.chars[i] = 100
	return s


func kill_of(at: Vector2i, mon: int) -> Dictionary:
	return {"kind": "kill", "x": at.x, "y": at.y, "from_x": at.x, "from_y": at.y, "mon": mon}


## Final review findings: corpses revealed after they are gone; kills of monsters
## that moved before dying.
func _review_fixes() -> void:
	var jt := Vector2i(20, 10)
	var cg := corpse_glyph()
	_new_view()
	await process_frame
	view.apply(snap([jt]))
	view.apply(with_object(snap([], [ev("kill", jt, jt)]), jt, cg))
	view.apply(snap([])) # eaten at once, before the fall ends
	await wait(CombatFx.fall_time() + 0.1)
	check("a corpse eaten during the fall doesn't come back", corpses().is_empty(), str(corpses().size()))

	view.apply(snap([jt]))
	view.apply(with_object(snap([], [ev("kill", jt, jt)]), jt, cg))
	view.apply(snap([], [], 2)) # down the stairs at once
	await wait(CombatFx.fall_time() + 0.1)
	check("no corpse from the old Level after a Level change", corpses().is_empty(), str(corpses().size()))

	# The jackal steps onto an empty Tile and dies there in the same turn.
	_new_view()
	await process_frame
	view.apply(snap_mons({Vector2i(20, 10): JACKAL}))
	var jackal := view.model_at(Vector2i(20, 10))
	view.apply(snap_mons({}, [kill_of(Vector2i(21, 10), JACKAL)]))
	check("a monster that moved and died still falls", view._dying.get(Vector2i(21, 10)) == jackal
		and jackal.position.is_equal_approx(Vector3(21, 0, 10)), str(jackal.position))
	await wait(CombatFx.fall_time() + CombatFx.sink_time() + 0.2)

	# The pet stood where the jackal dies; the pet moved off, the jackal moved in and died.
	const PET := JACKAL + 1
	view.apply(snap_mons({Vector2i(30, 10): PET, Vector2i(32, 10): JACKAL}))
	var pet := view.model_at(Vector2i(30, 10))
	jackal = view.model_at(Vector2i(32, 10))
	view.apply(snap_mons({Vector2i(31, 11): PET}, [kill_of(Vector2i(30, 10), JACKAL)]))
	check("the survivor that stood on the kill Tile is not taken as dying", view.model_at(Vector2i(31, 11)) == pet
		and view._dying.get(Vector2i(30, 10)) == jackal)
