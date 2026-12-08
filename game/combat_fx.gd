class_name CombatFx
extends Node3D
## Plays the combat events of a Snapshot over the models LevelView drew: hits
## flash and knock the target back, attackers lunge, misses puff dust, words
## rise over the creatures. Events play in order, EVENT_STAGGER seconds apart;
## nothing here holds up a Command (ADR 0003: the view only shows).

const EVENT_STAGGER := 0.1
const WORD_TIME := 0.8
const WORD_RISE := 0.6
const WORD_Y := 1.3 # where a word starts, above the Tile
const FLASH_TIME := 0.25
const FLASH_COLOR := Color(1, 0.15, 0.1, 0.6)
const KNOCK := 0.15
const KNOCK_TIME := 0.2
const LUNGE := 0.3
const LUNGE_TIME := 0.25
const DUST_TIME := 0.4
const HIT_COLOR := Color(1, 0.95, 0.85)
const MISS_COLOR := Color(0.7, 0.7, 0.7)
const KILL_COLOR := Color(1, 0.4, 0.2)


## Schedules each event i * EVENT_STAGGER seconds from now. Returns at once.
func play(events: Array, view: LevelView) -> void:
	for i in events.size():
		if i == 0:
			_fire(events[i], view)
		else:
			get_tree().create_timer(i * EVENT_STAGGER).timeout.connect(_fire.bind(events[i], view))


func _fire(e: Dictionary, view: LevelView) -> void:
	if not is_instance_valid(view):
		return
	var at := Vector2i(e.x, e.y)
	var from := Vector2i(e.from_x, e.from_y)
	var target := view.model_at(at)
	var attacker := view.model_at(from) if from != at else null
	var at3 := Vector3(at.x, 0, at.y)
	var from3 := Vector3(from.x, 0, from.y)
	match e.kind:
		"hit", "hero_hit":
			if target:
				flash(target)
				knock(view.body_of(target), at3 - from3)
			if attacker:
				lunge(view.body_of(attacker), at3 - from3)
			if e.kind == "hit":
				word(at3, "Hit", HIT_COLOR)
		"miss", "hero_miss":
			if e.kind == "miss":
				dust(at3)
			if attacker:
				lunge(view.body_of(attacker), at3 - from3)
			word(at3, "Miss", MISS_COLOR)
		"kill":
			word(at3, "Killed", KILL_COLOR)


## A billboard word rising WORD_RISE and fading over WORD_TIME, then freed.
func word(at: Vector3, text: String, color: Color) -> Label3D:
	var l := Label3D.new()
	l.text = text
	l.billboard = BaseMaterial3D.BILLBOARD_ENABLED
	l.no_depth_test = true
	l.font_size = 64
	l.pixel_size = 0.006
	l.outline_size = 12
	l.outline_modulate = Color(0, 0, 0, 0.8)
	l.modulate = color
	add_child(l)
	l.global_position = at + Vector3(0, WORD_Y, 0)
	var tw := l.create_tween().set_parallel()
	tw.tween_property(l, "position:y", l.position.y + WORD_RISE, WORD_TIME).set_ease(Tween.EASE_OUT)
	tw.tween_property(l, "modulate:a", 0.0, WORD_TIME).set_ease(Tween.EASE_IN)
	tw.chain().tween_callback(l.queue_free)
	return l


## Every mesh under the model gets one shared red overlay that fades out.
func flash(model: Node3D) -> void:
	var mat := StandardMaterial3D.new()
	mat.shading_mode = BaseMaterial3D.SHADING_MODE_UNSHADED
	mat.transparency = BaseMaterial3D.TRANSPARENCY_ALPHA
	mat.albedo_color = FLASH_COLOR
	var meshes := _meshes(model)
	for mi in meshes:
		mi.material_overlay = mat
	var tw := model.create_tween()
	tw.tween_property(mat, "albedo_color:a", 0.0, FLASH_TIME)
	tw.tween_callback(func():
		for mi in meshes:
			if is_instance_valid(mi) and mi.material_overlay == mat:
				mi.material_overlay = null)


## The body jolts KNOCK away along `away` (world) and comes back.
func knock(body: Node3D, away: Vector3) -> void:
	_out_and_back(body, away, KNOCK, KNOCK_TIME)


## The body jumps LUNGE toward `toward` (world) and comes back.
func lunge(body: Node3D, toward: Vector3) -> void:
	_out_and_back(body, toward, LUNGE, LUNGE_TIME)


## A small grey puff on the floor, freed when done.
func dust(at: Vector3) -> void:
	var p := CPUParticles3D.new()
	p.one_shot = true
	p.amount = 8
	p.lifetime = DUST_TIME
	p.explosiveness = 1.0
	p.direction = Vector3.UP
	p.spread = 70.0
	p.initial_velocity_min = 0.6
	p.initial_velocity_max = 1.2
	p.gravity = Vector3(0, -2, 0)
	p.scale_amount_min = 0.6
	p.scale_amount_max = 1.0
	var s := SphereMesh.new()
	s.radius = 0.05
	s.height = 0.1
	s.radial_segments = 6
	s.rings = 3
	var m := StandardMaterial3D.new()
	m.albedo_color = Color(0.55, 0.52, 0.48)
	m.roughness = 1.0
	s.material = m
	p.mesh = s
	add_child(p)
	p.global_position = at + Vector3(0, 0.1, 0)
	p.emitting = true
	var tw := p.create_tween()
	tw.tween_interval(DUST_TIME + 0.2)
	tw.tween_callback(p.queue_free)


## Moves the body `dist` along the world direction `dir` and back to where it
## rests, over `secs`. A new move on the same body replaces the last one.
func _out_and_back(body: Node3D, dir: Vector3, dist: float, secs: float) -> void:
	if body == null or dir.length_squared() < 0.0001:
		return
	if not body.has_meta("rest"):
		body.set_meta("rest", body.position)
	var rest: Vector3 = body.get_meta("rest")
	if body.has_meta("fx_tween"):
		(body.get_meta("fx_tween") as Tween).kill()
	body.position = rest
	var parent := body.get_parent() as Node3D
	var local := dir.normalized() * dist
	if parent:
		local = parent.global_basis.inverse() * local
	var tw := body.create_tween()
	body.set_meta("fx_tween", tw)
	tw.tween_property(body, "position", rest + local, secs * 0.5).set_ease(Tween.EASE_OUT).set_trans(Tween.TRANS_QUAD)
	tw.tween_property(body, "position", rest, secs * 0.5).set_ease(Tween.EASE_IN).set_trans(Tween.TRANS_QUAD)


static func _meshes(model: Node3D) -> Array[MeshInstance3D]:
	var out: Array[MeshInstance3D] = []
	if model is MeshInstance3D:
		out.append(model)
	for n in model.find_children("*", "MeshInstance3D", true, false):
		out.append(n)
	return out
