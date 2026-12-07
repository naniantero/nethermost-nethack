class_name LevelView
extends Node3D
## Draws one Snapshot: the Level as blocks, Cards for monsters and objects,
## the Hero, and light only where the Core has Light sources (carried or
## placed lights, and lit areas such as lit rooms).
## Tile (x, y) is centred at world (x, 0, y), one unit per Tile.

# NHB_T_* in bridge/nhbridge.h
enum { T_NONE, T_STONE, T_WALL, T_FLOOR, T_CORRIDOR, T_DOORWAY, T_DOOR_OPEN,
	T_DOOR_CLOSED, T_STAIRS_UP, T_STAIRS_DOWN, T_FEATURE, T_TREE, T_BARS, T_WATER, T_LAVA }
# NHB_G_*
enum { G_TERRAIN, G_MONSTER, G_OBJECT, G_EFFECT, G_UNEXPLORED }
# NHB_* tile flags
const F_CANSEE := 1
const F_SEEN := 8
const F_LIT := 4

const COLS := 80
const ROWS := 21
const WALL_H := 1.2
const FRONT_WALL_H := 0.25 # walls on the camera's side of open ground: cut away
const ROOM_LIGHT_SPACING := 4
const ROOM_LIGHT_HEIGHT := 2.4
## Fog of war: blocks glow a little by themselves, so the Tiles the Hero sees
## right now read clearly even in a dark corridor, and remembered ones stay
## visible but dimmer. A tint, not light: nothing else is lit by it.
const GLOW_IN_VIEW := 0.45
const GLOW_REMEMBERED := 0.12
const REMEMBERED_SHADE := 0.55
## Surface kinds of the block shader: procedural masonry from world position.
enum { SURF_FLAT, SURF_FLOOR, SURF_WALL, SURF_CORRIDOR, SURF_DOOR }
const BLOCK_SHADER := """
shader_type spatial;
uniform vec3 base : source_color;
uniform float glow_in_view;
uniform float glow_remembered;
uniform float remembered_shade;
uniform int surface = 0; // LevelView.SURF_*
uniform float wall_height = 1.2; // LevelView.WALL_H
const float JOINT_DEPTH = 0.015;
varying float in_view; // instance colour r: 1 in view, 0 remembered
varying vec3 wpos;
varying vec3 wnrm;

float hash(vec2 c) {
	vec3 p3 = fract(vec3(c.xyx) * 0.1031);
	p3 += dot(p3, p3.yzx + 33.33);
	return fract((p3.x + p3.y) * p3.z);
}

float noise(vec2 p) {
	vec2 i = floor(p);
	vec2 f = smoothstep(0.0, 1.0, fract(p));
	return mix(mix(hash(i), hash(i + vec2(1.0, 0.0)), f.x),
		mix(hash(i + vec2(0.0, 1.0)), hash(i + vec2(1.0, 1.0)), f.x), f.y);
}

// Stones of size (w, h), alternate rows offset by half; returns (factor, height).
vec2 stones(vec2 uv, vec2 size, float joint) {
	float row = floor(uv.y / size.y);
	float u = uv.x + 0.5 * size.x * mod(row, 2.0);
	vec2 cell = vec2(floor(u / size.x), row);
	vec2 f = vec2(u / size.x - cell.x, uv.y / size.y - row) * size;
	float edge = min(min(f.x, size.x - f.x), min(f.y, size.y - f.y));
	float stone = smoothstep(joint * 0.5, joint, edge);
	float shade = (0.82 + 0.3 * hash(cell)) * (0.88 + 0.24 * noise(uv * 5.0));
	return vec2(mix(0.3, shade, stone), JOINT_DEPTH * stone);
}

vec2 surf_floor(vec2 uv) { return stones(uv, vec2(0.5), 0.025); }

vec2 surf_wall(vec2 uv, bool top) {
	if (top) return stones(uv, vec2(0.5, 1.0), 0.03);
	vec2 s = stones(uv, vec2(0.5, 0.3), 0.03);
	s.x *= 0.66 + 0.34 * clamp(wpos.y / wall_height, 0.0, 1.0);
	return s;
}

vec2 surf_corridor(vec2 uv) {
	float f = 0.78 + 0.35 * noise(uv * 3.0);
	if (hash(floor(uv * 22.0)) > 0.93) f *= 1.55;
	return vec2(f, 0.0);
}

// (factor, height, iron): planks with soft gaps, two iron bands on the faces.
vec3 surf_door(vec2 uv, bool top) {
	float gap = smoothstep(0.035, 0.07, fract(uv.x * 4.0));
	float band = top ? 0.0 : 1.0 - smoothstep(0.03, 0.05, min(abs(wpos.y - 0.3), abs(wpos.y - 0.9)));
	float plank = floor(uv.x * 4.0);
	float wood = (0.8 + 0.25 * hash(vec2(plank, 0.0))) * (0.85 + 0.3 * noise(vec2(uv.x * 2.0, uv.y * 14.0)));
	float f = mix(0.35, mix(wood, 0.5, band), gap);
	return vec3(f, JOINT_DEPTH * gap, band * gap);
}

void vertex() {
	in_view = COLOR.r;
	wpos = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xyz;
	wnrm = normalize((MODEL_MATRIX * vec4(NORMAL, 0.0)).xyz);
}

void fragment() {
	bool top = abs(wnrm.y) > 0.5;
	vec2 uv = top ? wpos.xz + 0.5
		: vec2(abs(wnrm.x) > abs(wnrm.z) ? wpos.z : wpos.x, wpos.y) + vec2(0.5, 0.0);
	vec2 fh = vec2(1.0, 0.0);
	float iron = 0.0;
	if (surface == 1) fh = surf_floor(uv);
	else if (surface == 2) fh = surf_wall(uv, top);
	else if (surface == 3) fh = surf_corridor(uv);
	else if (surface == 4) {
		vec3 d = surf_door(uv, top);
		fh = d.xy;
		iron = d.z;
	}
	if (surface == 1 || surface == 2 || surface == 4) { // surfaces with height
		float h = fh.y;
		vec3 dpdx = dFdx(VERTEX), dpdy = dFdy(VERTEX);
		float hx = dFdx(h), hy = dFdy(h);
		vec3 r1 = cross(dpdy, NORMAL), r2 = cross(NORMAL, dpdx);
		float det = dot(dpdx, r1);
		NORMAL = normalize(abs(det) * NORMAL - sign(det) * (hx * r1 + hy * r2));
	}
	vec3 tint = mix(base, vec3(dot(base, vec3(0.333))), 0.7 * iron);
	vec3 c = tint * fh.x;
	ALBEDO = c * mix(remembered_shade, 1.0, in_view);
	ROUGHNESS = 0.9;
	EMISSION = c * mix(glow_remembered, glow_in_view, in_view);
}
"""

# NetHack CLR_* 0..15
const PALETTE := [
	Color(0.35, 0.35, 0.5), Color(0.8, 0.15, 0.15), Color(0.2, 0.7, 0.2), Color(0.6, 0.4, 0.15),
	Color(0.25, 0.35, 0.9), Color(0.7, 0.2, 0.7), Color(0.2, 0.7, 0.7), Color(0.75, 0.75, 0.75),
	Color(1, 1, 1), Color(1, 0.55, 0.1), Color(0.4, 1, 0.4), Color(1, 1, 0.3),
	Color(0.45, 0.6, 1), Color(1, 0.45, 1), Color(0.45, 1, 1), Color(1, 1, 1),
]

var _blocks := {} # name -> MultiMeshInstance3D
var _block_shader: Shader
var _cards: Array[Label3D] = []
var _model_scenes := {} # species id -> PackedScene, or null when it has no model
var _models := {} # species id -> Array[Node3D], pooled instances
var _lights: Array[OmniLight3D] = []
var _lit_areas := 0
var _hero: MeshInstance3D
var _hero_tile := Vector2i(-1, -1)


func _ready() -> void:
	_add_block("wall", _box(Vector3(1, WALL_H, 1)), Color(0.55, 0.52, 0.48), WALL_H / 2, SURF_WALL)
	_add_block("front_wall", _box(Vector3(1, FRONT_WALL_H, 1)), Color(0.55, 0.52, 0.48), FRONT_WALL_H / 2, SURF_WALL)
	_add_block("floor", _box(Vector3(1, 0.1, 1)), Color(0.42, 0.4, 0.37), -0.05, SURF_FLOOR)
	_add_block("corridor", _box(Vector3(0.9, 0.08, 0.9)), Color(0.3, 0.27, 0.22), -0.04, SURF_CORRIDOR)
	_add_block("door", _box(Vector3(1, 1.3, 0.15)), Color(0.45, 0.28, 0.12), 0.65, SURF_DOOR)
	_add_block("front_door", _box(Vector3(1, FRONT_WALL_H + 0.05, 0.15)), Color(0.45, 0.28, 0.12), (FRONT_WALL_H + 0.05) / 2, SURF_DOOR)
	_add_block("stairs_up", _box(Vector3(0.6, 0.35, 0.6)), Color(0.8, 0.78, 0.7), 0.175)
	_add_block("stairs_down", _box(Vector3(0.7, 0.02, 0.7)), Color(0.03, 0.03, 0.03), 0.01)
	_add_block("feature", _box(Vector3(0.5, 0.5, 0.5)), Color(0.7, 0.7, 0.8), 0.25)
	_add_block("tree", _cylinder(0.3, 1.4), Color(0.15, 0.45, 0.15), 0.7)
	_add_block("bars", _box(Vector3(0.1, WALL_H, 1)), Color(0.4, 0.4, 0.45), WALL_H / 2)
	_add_block("water", _box(Vector3(1, 0.05, 1)), Color(0.1, 0.25, 0.6), -0.15)
	_add_block("lava", _box(Vector3(1, 0.05, 1)), Color(0.9, 0.3, 0.05), -0.15)

	_hero = MeshInstance3D.new()
	var cap := CapsuleMesh.new()
	cap.radius = 0.25
	cap.height = 1.1
	_hero.mesh = cap
	_hero.material_override = _material(Color(0.85, 0.85, 0.95))
	_hero.visible = false
	add_child(_hero)


func hero_position() -> Vector3:
	return Vector3(_hero_tile.x, 0, _hero_tile.y)


## The Tile under a screen point, or null.
func tile_at(cam: Camera3D, screen: Vector2) -> Variant:
	var o := cam.project_ray_origin(screen)
	var d := cam.project_ray_normal(screen)
	if absf(d.y) < 0.0001:
		return null
	var p := o + d * (-o.y / d.y)
	var t := Vector2i(roundi(p.x), roundi(p.z))
	if t.x < 0 or t.x >= COLS or t.y < 0 or t.y >= ROWS:
		return null
	return t


func apply(s: Dictionary) -> void:
	var terrain: PackedByteArray = s.terrain
	var flags: PackedByteArray = s.flags
	_hero_tile = s.hero
	_build_blocks(terrain, flags)
	_build_cards(s)
	_build_lights(terrain, flags, s.lights)
	_hero.visible = true
	_hero.position = Vector3(_hero_tile.x, 0.55, _hero_tile.y)


func _build_blocks(terrain: PackedByteArray, flags: PackedByteArray) -> void:
	var xf := {}
	for k in _blocks:
		xf[k] = []
	for y in ROWS:
		for x in COLS:
			var t := terrain[y * COLS + x]
			var c := Color.WHITE if flags[y * COLS + x] & F_CANSEE else Color.BLACK
			var at := Transform3D(Basis(), Vector3(x, 0, y))
			match t:
				T_WALL:
					(xf.front_wall if _is_front_wall(terrain, x, y) else xf.wall).append([at, c])
				T_FLOOR:
					xf.floor.append([at, c])
				T_CORRIDOR:
					xf.corridor.append([at, c])
				T_DOORWAY:
					xf.floor.append([at, c])
				T_DOOR_OPEN, T_DOOR_CLOSED:
					xf.floor.append([at, c])
					var dk := "front_door" if _is_front_door(terrain, x, y) else "door"
					xf[dk].append([_door_transform(terrain, x, y, t == T_DOOR_OPEN), c])
				T_STAIRS_UP:
					xf.floor.append([at, c])
					xf.stairs_up.append([at, c])
				T_STAIRS_DOWN:
					xf.floor.append([at, c])
					xf.stairs_down.append([at, c])
				T_FEATURE:
					xf.floor.append([at, c])
					xf.feature.append([at, c])
				T_TREE:
					xf.floor.append([at, c])
					xf.tree.append([at, c])
				T_BARS:
					xf.floor.append([at, c])
					xf.bars.append([_door_transform(terrain, x, y, false), c])
				T_WATER:
					xf.water.append([at, c])
				T_LAVA:
					xf.lava.append([at, c])
	for k in _blocks:
		var mm: MultiMesh = _blocks[k].multimesh
		var list: Array = xf[k]
		mm.instance_count = list.size()
		for i in list.size():
			mm.set_instance_transform(i, list[i][0])
			mm.set_instance_color(i, list[i][1])


## A closed door fills the gap in its wall; an open one stands across it.
func _door_transform(terrain: PackedByteArray, x: int, y: int, open: bool) -> Transform3D:
	var in_row_wall := _is_wall(terrain, x - 1, y) or _is_wall(terrain, x + 1, y)
	var along_x := in_row_wall != open
	var b := Basis() if along_x else Basis(Vector3.UP, PI / 2)
	var pos := Vector3(x, 0, y)
	if open: # pushed to one side of the doorway
		pos += (Vector3(-0.42, 0, 0) if not along_x else Vector3(0, 0, -0.42))
	return Transform3D(b, pos)


## The camera looks north, so a wall south of open ground hides what stands
## behind it: it is cut down. A wall with ground straight north is one; so is
## a corner of such a wall run (ground only diagonally north, none beside it
## or south of it), which keeps side walls tall.
func _is_front_wall(terrain: PackedByteArray, x: int, y: int) -> bool:
	if _is_ground(terrain, x, y - 1):
		return true
	if not (_is_ground(terrain, x - 1, y - 1) or _is_ground(terrain, x + 1, y - 1)):
		return false
	for dy in [0, 1]:
		for dx in [-1, 0, 1]:
			if _is_ground(terrain, x + dx, y + dy):
				return false
	return true


## A door in a front wall run is cut down with it, open or closed.
func _is_front_door(terrain: PackedByteArray, x: int, y: int) -> bool:
	for dx in [-1, 1]:
		var t := _terrain_at(terrain, x + dx, y)
		if t == T_WALL and _is_front_wall(terrain, x + dx, y):
			return true
	return false


func _terrain_at(terrain: PackedByteArray, x: int, y: int) -> int:
	if x < 0 or x >= COLS or y < 0 or y >= ROWS:
		return T_NONE
	return terrain[y * COLS + x]


func _is_ground(terrain: PackedByteArray, x: int, y: int) -> bool:
	if x < 0 or x >= COLS or y < 0 or y >= ROWS:
		return false
	var t := terrain[y * COLS + x]
	return t != T_NONE and t != T_STONE and t != T_WALL


func _is_wall(terrain: PackedByteArray, x: int, y: int) -> bool:
	if x < 0 or x >= COLS or y < 0 or y >= ROWS:
		return false
	var t := terrain[y * COLS + x]
	return t == T_WALL or t == T_DOOR_CLOSED or t == T_DOOR_OPEN or t == T_DOORWAY


## Cards: flat standing letters for monsters, objects, stairs, features, traps.
func _build_cards(s: Dictionary) -> void:
	var chars: PackedInt32Array = s.chars
	var gclass: PackedByteArray = s.gclass
	var colors: PackedByteArray = s.color
	var flags: PackedByteArray = s.flags
	var terrain: PackedByteArray = s.terrain
	var monsters: PackedInt32Array = s.monsters
	var used := 0
	var models_used := {} # species id -> count
	for y in ROWS:
		for x in COLS:
			var i := y * COLS + x
			var g := gclass[i]
			var t := terrain[i]
			var card := g == G_MONSTER or g == G_OBJECT or g == G_EFFECT \
				or (g == G_TERRAIN and (t == T_STAIRS_UP or t == T_STAIRS_DOWN or t == T_FEATURE
					or chars[i] == 94)) # '^' trap
			if not card or Vector2i(x, y) == _hero_tile:
				continue
			if monsters[i] >= 0 and _place_model(monsters[i], x, y, models_used):
				continue
			var l := _card(used)
			used += 1
			l.text = char(chars[i])
			var c: Color = PALETTE[colors[i] & 15]
			l.modulate = c if flags[i] & F_CANSEE else c.darkened(0.6)
			l.position = Vector3(x, 0.6 if g != G_TERRAIN else 0.9, y)
			l.visible = true
	for j in range(used, _cards.size()):
		_cards[j].visible = false
	for id in _models:
		var pool: Array = _models[id]
		for j in range(models_used.get(id, 0), pool.size()):
			pool[j].visible = false


## A monster with a model in models/monsters/<species>.glb stands there instead
## of its Card. Instances of a species are reused in order, so a lone pet keeps
## its instance and walks from Tile to Tile. False when the species has no model.
func _place_model(mon: int, x: int, y: int, used: Dictionary) -> bool:
	var id := NetHackBridge.monster_name(mon).replace(" ", "_")
	if not _model_scenes.has(id):
		var path := "res://models/monsters/%s.glb" % id
		_model_scenes[id] = load(path) if ResourceLoader.exists(path) else null
		_models[id] = []
	if _model_scenes[id] == null:
		return false
	var pool: Array = _models[id]
	var j: int = used.get(id, 0)
	used[id] = j + 1
	var to := Vector3(x, 0, y)
	if j >= pool.size():
		var m: Node3D = _model_scenes[id].instantiate()
		add_child(m)
		m.position = to
		m.visible = false
		pool.append(m)
	var model: Node3D = pool[j]
	var anim: AnimationPlayer = model.find_child("AnimationPlayer", true, false)
	var hero := Vector3(_hero_tile.x, 0, _hero_tile.y)
	if model.visible and model.position.distance_to(to) > 0.01 and model.position.distance_to(to) < 2.0:
		model.look_at(model.position + (to - model.position), Vector3.UP, true)
		_play(anim, "walk")
		if model.has_meta("tween"):
			(model.get_meta("tween") as Tween).kill()
		var tw := model.create_tween()
		model.set_meta("tween", tw)
		tw.tween_property(model, "position", to, 0.25)
		tw.tween_callback(_play.bind(anim, "idle"))
	elif model.position.distance_to(to) > 0.01 or not model.visible:
		if model.has_meta("tween"):
			(model.get_meta("tween") as Tween).kill()
		model.position = to
		if hero.distance_to(to) > 0.01:
			model.look_at(hero, Vector3.UP, true)
		_play(anim, "idle")
	model.visible = true
	return true


func _play(anim: AnimationPlayer, name: String) -> void:
	if anim == null or not anim.has_animation(name):
		return
	anim.get_animation(name).loop_mode = Animation.LOOP_LINEAR
	if anim.current_animation != name:
		anim.play(name, 0.15)


func _card(i: int) -> Label3D:
	while _cards.size() <= i:
		var l := Label3D.new()
		l.billboard = BaseMaterial3D.BILLBOARD_ENABLED
		l.font_size = 96
		l.pixel_size = 0.008
		l.outline_size = 16
		l.outline_modulate = Color(0, 0, 0, 0.8)
		l.no_depth_test = false
		add_child(l)
		_cards.append(l)
	return _cards[i]


## Lights: one per Core Light source, plus a grid over each lit area the Hero
## has seen (a lit room is a Light source in the Core's terms). Only one grid
## point per area, the one nearest the Hero, casts shadows: with every point
## casting, each model got a fan of overlapping shadows.
func _build_lights(terrain: PackedByteArray, flags: PackedByteArray, sources: Array) -> void:
	var used := 0
	for src in sources:
		var l := _light(used)
		used += 1
		l.position = Vector3(src.x, 1.0, src.y)
		l.omni_range = src.z + 2.0
		l.light_energy = 3.0
		l.light_color = Color(1.0, 0.72, 0.42)
		l.shadow_enabled = true
	var hero := Vector2(_hero_tile)
	_lit_areas = 0
	for area in _lit_area_points(terrain, flags):
		_lit_areas += 1
		var nearest := 0
		for k in area.size():
			if hero.distance_squared_to(area[k]) < hero.distance_squared_to(area[nearest]):
				nearest = k
		for k in area.size():
			var l := _light(used)
			used += 1
			l.position = Vector3(area[k].x, ROOM_LIGHT_HEIGHT, area[k].y)
			l.omni_range = ROOM_LIGHT_SPACING * 2.0
			l.light_energy = 2.5
			l.light_color = Color(1.0, 0.88, 0.7)
			l.shadow_enabled = k == nearest
	for j in _lights.size():
		_lights[j].visible = j < used


## Light positions for the seen, lit ground, one list per connected area: a
## grid of points, and at least the area's centre.
func _lit_area_points(terrain: PackedByteArray, flags: PackedByteArray) -> Array:
	var areas := []
	var done := PackedByteArray()
	done.resize(COLS * ROWS)
	for start in COLS * ROWS:
		if done[start] or not _lit_ground(terrain, flags, start):
			continue
		var area: Array[int] = []
		var stack: Array[int] = [start]
		done[start] = 1
		while not stack.is_empty():
			var i: int = stack.pop_back()
			area.append(i)
			var x := i % COLS
			var y := i / COLS
			for dy in [-1, 0, 1]:
				for dx in [-1, 0, 1]:
					var nx: int = x + dx
					var ny: int = y + dy
					if nx < 0 or nx >= COLS or ny < 0 or ny >= ROWS:
						continue
					var n := ny * COLS + nx
					if not done[n] and _lit_ground(terrain, flags, n):
						done[n] = 1
						stack.append(n)
		var points: Array[Vector2] = []
		var sum := Vector2.ZERO
		for i in area:
			var x := i % COLS
			var y := i / COLS
			sum += Vector2(x, y)
			if x % ROOM_LIGHT_SPACING == 2 and y % 3 == 1:
				points.append(Vector2(x, y))
		if points.is_empty():
			points.append(sum / area.size())
		areas.append(points)
	return areas


func _lit_ground(terrain: PackedByteArray, flags: PackedByteArray, i: int) -> bool:
	var f := flags[i]
	var t := terrain[i]
	return (f & F_LIT) and (f & F_SEEN) and t != T_STONE and t != T_WALL


func _light(i: int) -> OmniLight3D:
	while _lights.size() <= i:
		var l := OmniLight3D.new()
		l.omni_attenuation = 0.8
		add_child(l)
		_lights.append(l)
	return _lights[i]


func _add_block(block_name: String, mesh: Mesh, color: Color, y: float, surface := SURF_FLAT) -> void:
	var mm := MultiMesh.new()
	mm.transform_format = MultiMesh.TRANSFORM_3D
	mm.use_colors = true
	mm.mesh = mesh
	var inst := MultiMeshInstance3D.new()
	inst.multimesh = mm
	inst.material_override = _block_material(color, surface)
	inst.position.y = y
	add_child(inst)
	_blocks[block_name] = inst


func _box(size: Vector3) -> BoxMesh:
	var m := BoxMesh.new()
	m.size = size
	return m


func _cylinder(r: float, h: float) -> CylinderMesh:
	var m := CylinderMesh.new()
	m.top_radius = r * 0.4
	m.bottom_radius = r
	m.height = h
	return m


func _block_material(color: Color, surface: int) -> ShaderMaterial:
	if _block_shader == null:
		_block_shader = Shader.new()
		_block_shader.code = BLOCK_SHADER
	var m := ShaderMaterial.new()
	m.shader = _block_shader
	m.set_shader_parameter("base", color)
	m.set_shader_parameter("surface", surface)
	m.set_shader_parameter("wall_height", WALL_H)
	m.set_shader_parameter("glow_in_view", GLOW_IN_VIEW)
	m.set_shader_parameter("glow_remembered", GLOW_REMEMBERED)
	m.set_shader_parameter("remembered_shade", REMEMBERED_SHADE)
	return m


func _material(color: Color) -> StandardMaterial3D:
	var m := StandardMaterial3D.new()
	m.albedo_color = color
	m.roughness = 0.9
	return m
