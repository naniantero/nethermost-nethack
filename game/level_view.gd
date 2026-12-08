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
const WALL_H := 1.6
const WALL_COURSES := 5
const FRONT_WALL_H := 0.25 # walls on the camera's side of open ground: cut away
## Lit rooms are lit by wall torches (LightLayout places them): warm pools that
## fall off fast, a visible flame, a gentle flicker. Dark between the pools, on
## purpose (developer's pick "D1"): no fill lights, half-strength torches.
const ROCK_COLOR := Color(0.24, 0.22, 0.2)
const TORCH_COLOR := Color(1.0, 0.62, 0.3)
const TORCH_ENERGY := 1.5
const TORCH_RANGE := 4.5
const TORCH_ATTENUATION := 1.6
const TORCH_FLAME_Y := 0.9
const TORCH_SHADOWS := 2 # only the torches nearest the Hero cast shadows
const FLICKER := 0.15 # energy wanders within ±this
## The Hero's own faint light: NetHack lets the Hero see adjacent Tiles even in
## the dark, and with dark rooms (D1) a corridor around the Hero went black.
const HERO_LIGHT_COLOR := Color(1.0, 0.85, 0.7)
const HERO_LIGHT_ENERGY := 0.8
const HERO_LIGHT_RANGE := 2.0
const HERO_LIGHT_Y := 1.4 # above the Hero's head, a little toward the camera
const HERO_LIGHT_TOWARD_CAMERA := 0.25
const SOURCE_COLOR := Color(1.0, 0.72, 0.42)
const SOURCE_ENERGY := 3.0
## Fog of war: blocks glow a little by themselves, so the Tiles the Hero sees
## right now read clearly even in a dark corridor, and remembered ones stay
## visible but dimmer. A tint, not light: nothing else is lit by it. In view and
## lit come from the FogMask texture, blended across Tile edges, and fade over
## FOG_FADE seconds between Snapshots, eased, so newly seen ground comes up
## while the Hero is still walking in rather than switching on per step.
const GLOW_IN_VIEW := 0.08
const GLOW_REMEMBERED := 0.12
const FOG_FADE := 0.4
## The Hero walks from Tile to Tile over HERO_STEP seconds instead of jumping;
## further than HERO_WALK_MAX Tiles (teleport, level change) it snaps.
const HERO_STEP := 0.16
const HERO_WALK_MAX := 1.5
const HERO_IDLE_AFTER := 0.15
## When false, the Hero snaps between Tiles instead of tweening.
var animate_movement := true:
	set(v):
		animate_movement = v
		if not v and _hero_tween:
			_hero_tween.kill()
			_hero_tween = null
			_hero.position = Vector3(_hero_tile.x, 0, _hero_tile.y)
			_play(_hero_anim, "idle")
## The Hero's model: the role's species from game/nethackrc (Valkyrie).
const HERO_MODEL := "res://models/monsters/valkyrie.glb"
## A light that wasn't on at its spot in the last Snapshot (a torch of a room
## just seen) comes up over LIGHT_FADE seconds.
const LIGHT_FADE := 0.5
const REMEMBERED_SHADE := 0.55
## Seen, lit Tiles get a cold blue fill in the block shader, so the shadow
## between torch pools reads blue, not black. Dark areas stay as they are.
const COLD_FILL := Color(0.3, 0.4, 0.7)
const COLD_FILL_STRENGTH := 0.05
## Surface kinds of the block shader: procedural masonry from world position.
enum { SURF_FLAT, SURF_FLOOR, SURF_WALL, SURF_CORRIDOR, SURF_DOOR, SURF_ROCK }
const BLOCK_SHADER := """
shader_type spatial;
uniform vec3 base : source_color;
uniform float glow_in_view;
uniform float glow_remembered;
uniform float remembered_shade;
uniform vec3 cold_fill; // LevelView.COLD_FILL * COLD_FILL_STRENGTH
uniform int surface = 0; // LevelView.SURF_*
uniform float wall_height = 1.6; // LevelView.WALL_H
uniform float rock_wobble = 0.12; // rock: sideways vertex offset, world units
uniform float rock_top_wobble = 0.08; // rock: up/down offset at the top
uniform float rock_height = 1.6; // rock: the box height; the top wobble fades to 0 at y = 0
uniform float rock_round_max = 0.7; // rock: furthest a corner moves onto the rounded contour
uniform float rock_blur = 0.7; // rock: Gaussian blur of open ground, in Tiles; wider rounds bolder
uniform float rock_level = 0.4; // rock: its face sits where the blurred ground falls to this
uniform float flat_roughness = 0.78; // SURF_FLAT blocks: stairs, features, bars, water...
uniform float flat_specular = 0.35;
uniform bool is_front_door = false;
global uniform sampler2D fog_now; // FogMask: r in view, g seen and lit
global uniform sampler2D fog_was; // the previous Snapshot's mask
global uniform float fog_blend; // 0 shows fog_was, 1 fog_now
global uniform sampler2D vis_mask : filter_nearest; // per-Tile: r open seen ground, g closed door axis
varying vec3 wpos;
varying vec3 wnrm;
varying float local_y;
varying flat vec2 tile_c; // the instance's Tile centre, for per-stone hashes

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

// Sporadic hairline cracks from domain-warped ridged noise.
float crack_mask(vec3 wp) {
	vec2 p = wp.xz + vec2(wp.y * 1.13, -wp.y * 0.87);
	float region = noise(p * 0.85 + vec2(3.1, 7.4));
	if (region < 0.52) return 0.0;
	vec2 warp = vec2(noise(p * 4.5), noise(p * 4.5 + vec2(5.2, 1.3))) * 0.45;
	float ridge = abs(noise((p + warp) * 2.8) - 0.5) * 2.0;
	float line = 1.0 - smoothstep(0.012, 0.055, ridge);
	return line * smoothstep(0.52, 0.72, region);
}

// Patchy damp moss/mold in crevices, lower walls, and occasional floor spots.
float mold_mask(vec3 wp, float ao, bool is_wall) {
	vec2 p = wp.xz + vec2(wp.y * 0.6, wp.y * 0.4);
	float patch_n = noise(p * 0.9 + vec2(11.3, 4.7)) * noise(p * 2.7 + vec2(2.1, 8.9));
	float crevice = clamp(1.15 - ao, 0.0, 1.0);
	float damp = is_wall ? (1.0 - smoothstep(0.0, wall_height * 0.65, wp.y)) * 0.55 + 0.25 : 0.45;
	return smoothstep(0.24, 0.52, patch_n + crevice * 0.22) * damp;
}

// Wet patches on room floors: puddles that darken the stone and turn glossy.
float wet_at(vec3 wp) {
	return smoothstep(0.64, 0.7, noise(wp.xz * 0.7 + 11.0));
}

// 0..1 per stone: the mesh's stone id (vertex alpha) on this Tile.
float stone_hash(vec4 vc) {
	return hash(tile_c * vec2(1.31, 2.17) + vec2(vc.a * 97.0, vc.a * 53.0));
}

// Subtle warm/cool mineral tint per stone.
vec3 stone_tint(vec3 base_c, float cell_h) {
	vec3 warm = vec3(1.07, 1.01, 0.92);
	vec3 cool = vec3(0.92, 0.96, 1.06);
	return base_c * mix(cool, warm, cell_h);
}

// One plane of rock: lumpy stone with dark cracks; (factor, height).
vec2 rock_plane(vec2 q) {
	float n = noise(q * 2.3) * 0.55 + noise(q * 5.7 + 3.1) * 0.3 + noise(q * 13.0 + 9.4) * 0.15;
	vec2 warp = vec2(noise(q * 3.1 + 1.7), noise(q * 3.1 + 5.3)) - 0.5;
	float crack = 1.0 - smoothstep(0.0, 0.03, abs(noise(q * 1.4 + warp * 0.9 + 7.0) - 0.5));
	crack *= smoothstep(0.35, 0.6, noise(q * 0.8 + 2.0)); // cracks break off
	float f = (0.62 + 0.55 * n) * (1.0 - 0.65 * crack);
	return vec2(f, 0.03 * n - 0.02 * crack);
}

// Rock has no Tile-aligned uv: its faces wobble, so blend three world planes by the normal.
vec2 surf_rock(vec3 p, vec3 n) {
	vec3 w = pow(abs(n), vec3(4.0));
	w /= w.x + w.y + w.z;
	return rock_plane(p.zy) * w.x + rock_plane(p.xz) * w.y + rock_plane(p.xy) * w.z;
}

// Returns (shade, bump_height, grain).
vec3 surf_floor(vec3 wp, vec4 vc, out float crack, out float mold, out float cell_h) {
	float grain = noise(wp.xz * 9.5) * 0.6 + noise(wp.xz * 23.0 + vec2(4.1, 1.7)) * 0.4;
	cell_h = stone_hash(vc);
	crack = crack_mask(wp) * vc.r;
	mold = mold_mask(wp, vc.g, false);
	float stone_shade = mix(vc.b, 0.8 + 0.36 * cell_h, 0.45) * vc.g * (0.86 + 0.28 * grain);
	float mortar_shade = 0.28 * (0.85 + 0.3 * grain);
	float f = mix(mortar_shade, stone_shade, vc.r);
	f *= 1.0 - 0.55 * crack;
	float h = 0.008 * grain - 0.016 * crack;
	// Wear: about one stone in ten is gone, packed dirt shows in its place.
	float missing = step(0.9, hash(vec2(cell_h * 91.7, 3.3))) * vc.r;
	f = mix(f, 0.42 * (0.8 + 0.35 * noise(wp.xz * 3.0)), missing);
	h = mix(h, -0.02 + 0.006 * noise(wp.xz * 20.0), missing);
	float wet = wet_at(wp);
	f *= 1.0 - 0.35 * wet;
	h *= 1.0 - 0.8 * wet;
	return vec3(f, h, grain);
}

vec3 surf_wall(bool top, vec3 wp, vec4 vc, out float crack, out float mold, out float cell_h) {
	float grain = noise(wp.xz * 10.0 + wp.y * 6.3) * 0.6 + noise(wp.xy * 21.0 + wp.z * 13.7) * 0.4;
	cell_h = stone_hash(vc);
	crack = crack_mask(wp) * vc.r;
	mold = mold_mask(wp, vc.g, !top);
	float stone_shade = mix(vc.b, 0.78 + 0.4 * cell_h, 0.45) * vc.g * (0.85 + 0.3 * grain);
	float mortar_shade = 0.30 * (0.85 + 0.3 * grain);
	float f = mix(mortar_shade, stone_shade, vc.r);
	f *= 1.0 - 0.55 * crack;
	if (!top) f *= 0.68 + 0.32 * clamp(wp.y / wall_height, 0.0, 1.0);
	float h = 0.008 * grain - 0.016 * crack;
	return vec3(f, h, grain);
}

// Corridor ground: continuous packed earth with uneven, gravelly rock margins.
vec2 surf_corridor(vec2 wp_xz, float wall_d) {
	float broad = noise(wp_xz * 1.4 + vec2(2.3, 5.1));
	float mid = noise(wp_xz * 4.5 + vec2(7.7, 1.9));
	float grain = noise(wp_xz * 14.0 + vec2(3.1, 8.4));
	float f = 0.76 + 0.18 * broad + 0.14 * mid + 0.08 * grain;
	float edge_n = (noise(wp_xz * 3.2 + vec2(4.1, 9.3)) - 0.5) * 0.22
		+ (noise(wp_xz * 8.5 + vec2(1.7, 6.2)) - 0.5) * 0.08;
	float edge = 1.0 - smoothstep(0.0, 0.34, wall_d + edge_n);
	f *= mix(1.0, 0.74 + 0.12 * mid, edge);
	vec2 g = wp_xz * 20.0;
	vec2 cell = floor(g);
	float peb_h = hash(cell);
	float thresh = mix(0.94, 0.80, edge);
	float peb = 0.0;
	if (peb_h > thresh) { // a round pebble, off-centre in its cell
		vec2 at = vec2(hash(cell + 3.7), hash(cell + 9.1)) * 0.4 + 0.3;
		float r = mix(0.16, 0.24, hash(cell + 13.3));
		peb = 1.0 - smoothstep(r * 0.65, r, length(fract(g) - at));
		f *= mix(1.0, mix(1.18, 1.48, hash(cell + 5.1)), peb);
	}
	float h = 0.006 * mid + 0.004 * grain + 0.012 * peb - 0.008 * edge * (1.0 - mid);
	return vec2(f, h);
}

// 3D planked door: vc.r = plank, vc.g = cavity AO, vc.b = iron band/rivet.
vec3 surf_door(vec2 uv, vec3 wp, vec4 vc, out float mold) {
	float plank = floor(uv.x * 4.0);
	float wood = (0.8 + 0.25 * hash(vec2(plank, floor(wp.x + wp.z))))
		* (0.84 + 0.32 * noise(vec2(uv.x * 2.5, uv.y * 16.0)));
	float iron_grain = 0.85 + 0.3 * noise(wp.xz * 18.0 + wp.y * 14.0);
	mold = mold_mask(wp, vc.g, true) * (1.0 - vc.b) * 0.6;
	float body = mix(wood * vc.g, 0.48 * iron_grain * vc.g, vc.b);
	float f = mix(0.32, body, vc.r);
	float h = mix(0.006 * wood, 0.004 * iron_grain, vc.b);
	return vec3(f, h, wood);
}

vec3 vis_at(vec2 t) {
	vec2 ti = floor(t + 0.5);
	if (ti.x < 0.0 || ti.x >= 80.0 || ti.y < 0.0 || ti.y >= 21.0) return vec3(0.0);
	return texture(vis_mask, (ti + 0.5) / vec2(80.0, 21.0)).rgb;
}

bool tile_open(vec2 t) {
	return vis_at(t).r > 0.5;
}

bool tile_unexplored(vec2 t) {
	return vis_at(t).b > 0.5;
}

// Open ground (and doors) blurred by a Gaussian over Tile squares: (value, d/dx, d/dz).
// Its rock_level contour follows straight Tile edges a little inside the rock and turns
// every corner and zigzag in a wide curve, so rock moved onto it rounds corridors.
float phi(float x) { return 0.5 + 0.5 * tanh(0.7978846 * (x + 0.044715 * x * x * x)); }
float gpdf(float x) { return 0.3989423 * exp(-0.5 * x * x); }
vec2 tile_weight(float u) { // weight of a Tile at offset u, and its d/du
	float a = (u + 0.5) / rock_blur, b = (u - 0.5) / rock_blur;
	return vec2(phi(a) - phi(b), (gpdf(a) - gpdf(b)) / rock_blur);
}
bool field_open(vec2 t) {
	vec3 v = vis_at(t);
	return v.r > 0.5 || v.g > 0.25;
}
// 1 open (or unexplored orthogonally beside open, so tunnels don't curve shut into fog);
// 0.5 a closed corner of a diagonal step, so the blur keeps the step a channel.
float field_w(vec2 t) {
	if (field_open(t)) return 1.0;
	if (tile_unexplored(t)) {
		if (tile_open(t + vec2(1.0, 0.0)) || tile_open(t + vec2(-1.0, 0.0))
				|| tile_open(t + vec2(0.0, 1.0)) || tile_open(t + vec2(0.0, -1.0))) {
			return 1.0;
		}
		return 0.0;
	}
	for (int k = 0; k < 4; k++) {
		vec2 d = vec2(k < 2 ? 1.0 : -1.0, (k & 1) == 0 ? 1.0 : -1.0);
		if (field_open(t + vec2(d.x, 0.0)) && field_open(t + vec2(0.0, d.y)) && !field_open(t + d)) return 0.5;
	}
	return 0.0;
}
vec3 ground_field(vec2 p) {
	vec2 c = floor(p + 0.5);
	vec2 wx[5], wz[5];
	for (int i = 0; i < 5; i++) {
		wx[i] = tile_weight(p.x - (c.x + float(i - 2)));
		wz[i] = tile_weight(p.y - (c.y + float(i - 2)));
	}
	vec3 f = vec3(0.0);
	for (int j = 0; j < 5; j++) {
		for (int i = 0; i < 5; i++) {
			float w = field_w(c + vec2(float(i - 2), float(j - 2)));
			f += w * vec3(wx[i].x * wz[j].x, wx[i].y * wz[j].x, wx[i].x * wz[j].y);
		}
	}
	return f;
}

// How far p is from the nearest open Tile square (2.0 when none is near).
float open_dist(vec2 p) {
	vec2 c = floor(p + 0.5);
	float d = 2.0;
	for (int j = -1; j <= 1; j++) {
		for (int i = -1; i <= 1; i++) {
			vec2 t = c + vec2(float(i), float(j));
			if (field_open(t)) d = min(d, length(max(abs(p - t) - 0.5, 0.0)));
		}
	}
	return d;
}

// Moves a rock point so the blocky rock face lands on the field's rock_level contour:
// a point on the Tile edge goes onto the curve, a point deeper in keeps its depth
// behind it, and from a Tile in the rock stays put, so faces never fold.
vec2 round_rock(vec2 p) {
	float depth = open_dist(p);
	float keep = smoothstep(0.5, 1.1, depth);
	if (keep >= 1.0) return p;
	vec2 q = p;
	vec2 n = vec2(0.0);
	for (int k = 0; k < 4; k++) {
		vec3 g = ground_field(q);
		float gl2 = dot(g.yz, g.yz);
		if (gl2 < 1e-5) return p;
		n = -g.yz * inversesqrt(gl2); // into the rock
		vec2 s = -(g.x - rock_level) * g.yz / gl2;
		float sl = length(s);
		if (sl > 0.3) s *= 0.3 / sl;
		q += s;
	}
	vec2 m = q + n * depth - p;
	float ml = length(m);
	if (ml > rock_round_max) m *= rock_round_max / ml;
	return p + m * (1.0 - keep);
}

// Corridor ground: about how far p is from the rounded rock face, 0 under rock.
float rock_wall_dist(vec2 p) {
	vec3 g = ground_field(p);
	return max(g.x - rock_level, 0.0) * inversesqrt(max(dot(g.yz, g.yz), 0.04));
}

// True when a point belongs to an open seen Tile or the seen half of a closed door Tile.
bool face_visible(vec2 t, vec3 wp) {
	vec3 v = vis_at(t);
	if (v.r > 0.5) return true;
	if (v.g > 0.25) {
		vec2 ti = floor(t + 0.5);
		if (v.g < 0.75) {
			return tile_open(ti + vec2(0.0, wp.z < ti.y ? -1.0 : 1.0));
		}
		return tile_open(ti + vec2(wp.x < ti.x ? -1.0 : 1.0, 0.0));
	}
	return false;
}

bool is_hidden(vec3 wp, vec3 n_base, float ly) {
	if (surface == 2) {
		if (ly >= wall_height * 0.5 - 0.03 && n_base.y > 0.1) return true;
		vec2 p = (wp.xz - tile_c) + n_base.xz * 0.05;
		vec2 dir = abs(p.x) > abs(p.y) ? vec2(sign(p.x), 0.0) : vec2(0.0, sign(p.y));
		return !face_visible(tile_c + dir, wp);
	}
	if (surface == 5) {
		if (n_base.y > 0.5) return true;
		vec2 dir = abs(n_base.x) > abs(n_base.z) ? vec2(sign(n_base.x), 0.0) : vec2(0.0, sign(n_base.z));
		return !face_visible(tile_c + dir, wp);
	}
	if (surface == 1) {
		return !face_visible(tile_c, wp);
	}
	if (surface == 3) {
		if (tile_open(tile_c)) return false;
		vec2 d = wp.xz - tile_c;
		vec2 sd = vec2(abs(d.x) > 0.3 ? sign(d.x) : 0.0, abs(d.y) > 0.3 ? sign(d.y) : 0.0);
		if (sd.x != 0.0 && tile_open(tile_c + vec2(sd.x, 0.0))) return false;
		if (sd.y != 0.0 && tile_open(tile_c + vec2(0.0, sd.y))) return false;
		if (sd.x != 0.0 && sd.y != 0.0 && tile_open(tile_c + sd)) return false;
		return ground_field(wp.xz).x < rock_level - 0.1; // where rounded rock pulls back
	}
	if (surface == 4 && !is_front_door) {
		vec3 tv = vis_at(tile_c);
		if (tv.r > 0.5) return false;
		if (tv.g > 0.25) {
			if (n_base.y > 0.5) return true;
			if (tv.g < 0.75 && abs(n_base.z) > 0.3) return !tile_open(tile_c + vec2(0.0, sign(n_base.z)));
			if (tv.g >= 0.75 && abs(n_base.x) > 0.3) return !tile_open(tile_c + vec2(sign(n_base.x), 0.0));
		}
	}
	return false;
}

bool is_solid_cutaway(vec2 t) {
	vec3 v = vis_at(t);
	return v.r < 0.5 && v.g < 0.25;
}

bool is_front_cutaway(vec2 t) {
	return is_solid_cutaway(t) && !is_solid_cutaway(t - vec2(0.0, 1.0));
}

// Continuous world-space distance from p to matching Tile squares (exact for d < 0.5).
float cutaway_dist(vec2 p, bool front_only) {
	vec2 base_t = floor(p);
	float d = 1.0;
	for (int dy = 0; dy <= 1; dy++) {
		for (int dx = 0; dx <= 1; dx++) {
			vec2 q = base_t + vec2(float(dx), float(dy));
			bool hit = front_only ? is_front_cutaway(q) : is_solid_cutaway(q);
			if (hit) {
				float dx_q = max(abs(p.x - q.x) - 0.5, 0.0);
				float dy_q = front_only
					? max(abs(p.y - (q.y - 0.35)) - 0.15, 0.0)
					: max(abs(p.y - q.y) - 0.5, 0.0);
				d = min(d, length(vec2(dx_q, dy_q)));
			}
		}
	}
	return d;
}

// Continuous world-space distance from p to unexplored Tile squares (exact for d < 0.5).
float unexplored_dist(vec2 p) {
	vec2 base_t = floor(p);
	float d = 1.0;
	for (int dy = 0; dy <= 1; dy++) {
		for (int dx = 0; dx <= 1; dx++) {
			vec2 q = base_t + vec2(float(dx), float(dy));
			if (tile_unexplored(q)) {
				vec2 dq = max(abs(p - q) - 0.5, 0.0);
				d = min(d, length(dq));
			}
		}
	}
	return d;
}

// Soft fade-to-black near cutaway boundaries (top of walls/rock, south cutaway edge of ground,
// and edges meeting unexplored Tiles).
float cutaway_fade(vec3 wp) {
	float fade = 1.0;
	if (surface == 2 || surface == 5 || (surface == 4 && !is_front_door)) {
		float h = (surface == 5) ? rock_height : wall_height;
		float n = (noise(wp.xz * 1.8) - 0.5) * 0.14;
		fade *= smoothstep(h - 0.03, h * 0.52 + n, wp.y);
	}
	if (surface == 1 || surface == 3) {
		float d = cutaway_dist(wp.xz, true);
		if (surface == 3 && d < 0.55) d = max(d, rock_wall_dist(wp.xz)); // where rounded rock pulled back
		if (d < 0.55) {
			float n = (noise(wp.xz * 2.4) - 0.5) * 0.14 + (noise(wp.xz * 6.5) - 0.5) * 0.05;
			fade *= smoothstep(0.0, 0.40 + n, d);
		}
	}
	if (surface == 1 || surface == 3 || surface == 5) {
		float ud = unexplored_dist(wp.xz);
		if (ud < 0.6) {
			float n = (noise(wp.xz * 2.4) - 0.5) * 0.14 + (noise(wp.xz * 6.5) - 0.5) * 0.05;
			fade *= smoothstep(0.0, 0.45 + n, ud);
		}
	}
	return fade;
}

// Grime over the finished colour: broad tone drift; on ground, dirt drifts against
// closed Tiles and rubble specks gather there; on wall faces, soot streaks up top
// and a dark base.
vec3 grime(vec3 c, vec3 wp, bool top) {
	float tone = noise(wp.xz * 0.35 + 2.0);
	c *= mix(vec3(0.85, 0.88, 0.92), vec3(1.08, 1.0, 0.9), tone);
	if (surface == 1 || surface == 3) {
		float near = 0.0;
		if (surface == 3) { // against the rounded rock, not the Tile grid
			near = 1.0 - smoothstep(0.0, 0.45, rock_wall_dist(wp.xz));
		} else {
			vec2 d = fract(wp.xz + 0.5) - 0.5;
			vec2 t = floor(wp.xz + 0.5);
			if (!tile_open(t + vec2(1.0, 0.0))) near = max(near, smoothstep(0.05, 0.5, d.x));
			if (!tile_open(t + vec2(-1.0, 0.0))) near = max(near, smoothstep(0.05, 0.5, -d.x));
			if (!tile_open(t + vec2(0.0, 1.0))) near = max(near, smoothstep(0.05, 0.5, d.y));
			if (!tile_open(t + vec2(0.0, -1.0))) near = max(near, smoothstep(0.05, 0.5, -d.y));
		}
		near *= 0.55 + 0.45 * noise(wp.xz * 4.0);
		c = mix(c, vec3(0.16, 0.13, 0.1), near * 0.75);
		vec2 g = wp.xz * 14.0;
		vec2 cell = floor(g);
		if (hash(cell + 31.0) > 0.975 - 0.12 * near) {
			vec2 at = vec2(hash(cell + 3.7), hash(cell + 9.1)) * 0.5 + 0.25;
			float pb = 1.0 - smoothstep(0.1, 0.25, length(fract(g) - at));
			c = mix(c, c * (0.45 + 0.2 * hash(cell)), pb); // dark pebbles, never brighter than the ground
		}
	}
	if (surface == 2 && !top) {
		float streak = noise(vec2((wp.x + wp.z) * 6.0, wp.y * 0.6));
		float upper = smoothstep(wall_height * 0.45, wall_height, wp.y);
		c *= 1.0 - 0.6 * upper * smoothstep(0.3, 0.75, streak);
		float lower = 1.0 - smoothstep(0.0, 0.35, wp.y);
		c = mix(c, vec3(0.14, 0.12, 0.1), lower * 0.5);
	}
	return c;
}

void vertex() {
	local_y = VERTEX.y;
	wpos = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xyz;
	wnrm = normalize((MODEL_MATRIX * vec4(NORMAL, 0.0)).xyz);
	tile_c = MODEL_MATRIX[3].xz;
	if (surface == 5) {
		// A world-space field: the offset depends on where a vertex is, never on its
		// face, so shared corners and neighbouring blocks move together. Blocks sit
		// on y = 0, so the top wobble scales with height above the ground.
		vec3 w = wpos;
		vec3 d = vec3(0.0);
		// Nudged toward its own block first: a corner two blocks share across a diagonal
		// step then goes to its own side instead of stretching rock across the step.
		// Only where the field is flat (the saddle mid-step); elsewhere shared corners
		// must move as one.
		vec3 g = ground_field(w.xz);
		vec2 own = dot(g.yz, g.yz) < 0.01 ? w.xz + (tile_c - w.xz) * 0.15 : w.xz;
		w.xz = round_rock(own) + (w.xz - own);
		d.xz = w.xz - wpos.xz;
		d.xz += rock_wobble * (vec2(noise(w.xz * 1.7 + w.y * 0.9), noise(w.zx * 1.7 - w.y * 0.9 + 17.0)) * 2.0 - 1.0);
		float up = clamp(w.y / max(rock_height, 0.001), 0.0, 1.0);
		d.y = up * rock_top_wobble * (noise(w.xz * 2.3) * 2.0 - 1.0);
		VERTEX += d;
		wpos += d;
	}
}

void fragment() {
	if (is_hidden(wpos, wnrm, local_y)) {
		ALBEDO = vec3(0.0);
		EMISSION = vec3(0.0);
		SPECULAR = 0.0;
		METALLIC = 0.0;
		ROUGHNESS = 1.0;
	} else {
		vec3 n_world = wnrm;
		if (surface == 5) { // wobbled faces: rebuild the normal from the moved geometry
			vec3 n = normalize(cross(dFdx(VERTEX), dFdy(VERTEX)));
			if (dot(n, NORMAL) < 0.0) n = -n;
			NORMAL = n;
			n_world = normalize((INV_VIEW_MATRIX * vec4(n, 0.0)).xyz);
		}
		bool top = abs(n_world.y) > 0.5;
		vec2 uv = top ? wpos.xz + 0.5
			: vec2(abs(wnrm.x) > abs(wnrm.z) ? wpos.z : wpos.x, wpos.y) + vec2(0.5, 0.0);
		vec3 fhg = vec3(COLOR.g, 0.0, 0.5);
		float iron = 0.0;
		float crack = 0.0;
		float mold = 0.0;
		float cell_h = 0.5;
		if (surface == 1) fhg = surf_floor(wpos, COLOR, crack, mold, cell_h);
		else if (surface == 2) fhg = surf_wall(top, wpos, COLOR, crack, mold, cell_h);
		else if (surface == 3) fhg = vec3(surf_corridor(wpos.xz, rock_wall_dist(wpos.xz)), 0.5);
		else if (surface == 4) {
			fhg = surf_door(uv, wpos, COLOR, mold);
			iron = COLOR.b;
		}
		else if (surface == 5) fhg = vec3(surf_rock(wpos, n_world), 0.5);
		if (surface >= 1 && surface <= 5) { // surfaces with height
			float h = fhg.y;
			vec3 dpdx = dFdx(VERTEX), dpdy = dFdy(VERTEX);
			float hx = dFdx(h), hy = dFdy(h);
			vec3 r1 = cross(dpdy, NORMAL), r2 = cross(NORMAL, dpdx);
			float det = dot(dpdx, r1);
			if (abs(det) > 1e-6) {
				NORMAL = normalize(abs(det) * NORMAL - sign(det) * (hx * r1 + hy * r2));
			}
		}
		vec2 fuv = clamp((wpos.xz + 0.5) / vec2(80.0, 21.0), vec2(0.001), vec2(0.999));
		vec2 fog = mix(texture(fog_was, fuv).rg, texture(fog_now, fuv).rg, fog_blend);
		float in_view = smoothstep(0.15, 0.85, fog.r);
		float lit = fog.g;
		vec3 tint = (surface == 1 || surface == 2) ? stone_tint(base, cell_h) : base;
		tint = mix(tint, vec3(dot(base, vec3(0.333))), 0.75 * iron);
		vec3 c = tint * fhg.x;
		c = mix(c, vec3(0.16, 0.23, 0.12) * (0.65 + 0.5 * fhg.z), mold * 0.65);
		c = grime(c, wpos, top);
		ALBEDO = c * mix(remembered_shade, 1.0, in_view);
		if (surface == 1 || surface == 2) {
			float stone_r = mix(0.58, 0.82, fhg.z);
			ROUGHNESS = mix(0.96, mix(stone_r, 0.94, max(crack, mold * 0.6)), COLOR.r);
			SPECULAR = mix(0.15, 0.45 * (1.0 - 0.5 * crack), COLOR.r);
		} else if (surface == 3 || surface == 5) {
			ROUGHNESS = 0.9;
		} else if (surface == 4) {
			METALLIC = 0.65 * iron;
			ROUGHNESS = mix(mix(0.72, 0.88, fhg.z), 0.38, iron);
			SPECULAR = mix(0.35, 0.55, iron);
		} else {
			ROUGHNESS = flat_roughness;
			SPECULAR = flat_specular;
		}
		if (surface == 1) ROUGHNESS = mix(ROUGHNESS, 0.12, wet_at(wpos));
		EMISSION = c * mix(glow_remembered, glow_in_view, in_view);
		EMISSION += c * cold_fill * lit * mix(remembered_shade, 1.0, in_view);
		float fade = cutaway_fade(wpos);
		ALBEDO *= fade;
		EMISSION *= fade;
		SPECULAR *= fade;
	}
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
var _torches: Array[Node3D] = []
var _time := 0.0
var _hero: Node3D # on the Hero's Tile, at ground level; carries the light
var _hero_body: Node3D # the model (or a capsule), turned to face the step
var _hero_anim: AnimationPlayer # null for the capsule
var _hero_tile := Vector2i(-1, -1)
var _hero_tween: Tween
var _lit_spots := {} # Vector3 -> true: where lights were on after the last Snapshot
var _now_lit := {}
var _fog_now: ImageTexture
var _fog_was: ImageTexture
var _fog_img: Image # the mask in _fog_now
var _fog_blend := 1.0
var _vis_mask: ImageTexture
var _level := Vector2i(-1, -1)
## Each Tile's last known terrain on this Level: a glyph on top (monster, object,
## effect) gives T_NONE, and the ground under it must not vanish.
var _known := PackedByteArray()
var _known_by_level := {} # Level key (dnum, depth) -> its _known, for coming back
var _same_level := false # this Snapshot is on the same Level as the last one
## Combat effects over the models drawn here (CombatFx).
var fx: CombatFx
var _tile_models := {} # Vector2i -> Node3D: the monster model drawn on each Tile
var _dying := {} # Vector2i -> Node3D: killed monsters' models, still falling
var _corpses := {} # species id -> Array[Node3D], pooled corpse models
var _corpse_tiles := {} # Vector2i -> true: Tiles with a corpse model this Snapshot
var _last_hp := -1 # the Hero's HP in the last Snapshot; -1: none yet
const HP_DROP_COLOR := Color(1, 0.25, 0.2)
## (roughness, specular) of flat-shaded blocks that differ from the default 0.78, 0.35.
const FLAT_FINISH := {
	"tree": Vector2(0.92, 0.2),
	"water": Vector2(0.12, 0.6),
	"lava": Vector2(0.5, 0.4),
}
const ITEM_Y := 0.03
const ITEM_ORB_Y := 0.23
const ITEM_ORB_RADIUS := 0.30
const ITEM_SHADER := """
shader_type spatial;
varying flat vec4 icust;
varying vec4 vcol;
void vertex() {
	icust = INSTANCE_CUSTOM;
	vcol = COLOR;
}
void fragment() {
	vec3 cork = vec3(0.46, 0.29, 0.15);
	vec3 paper = vec3(0.87, 0.81, 0.66);
	vec3 steel = vec3(0.78, 0.80, 0.85);
	vec3 neutral = vcol.b < 0.25 ? cork : (vcol.b < 0.75 ? paper : steel);
	vec3 base = mix(neutral, icust.rgb, vcol.r) * vcol.g;
	float seen = icust.a;
	ALBEDO = base * mix(0.45, 1.0, seen);
	METALLIC = vcol.a * 0.72;
	ROUGHNESS = mix(0.76, 0.18, vcol.a);
	SPECULAR = mix(0.35, 0.85, vcol.a);
	EMISSION = base * mix(0.10, 0.22, seen);
}
"""
const ITEM_ORB_SHADER := """
shader_type spatial;
render_mode unshaded, blend_add, depth_draw_never, cull_back;
varying flat vec4 icust;
varying flat float phase;
void vertex() {
	icust = INSTANCE_CUSTOM;
	vec3 w = (MODEL_MATRIX * vec4(0.0, 0.0, 0.0, 1.0)).xyz;
	phase = w.x * 1.7 + w.z * 2.3;
}
void fragment() {
	float ndv = clamp(abs(dot(normalize(NORMAL), normalize(VIEW))), 0.0, 1.0);
	float rim = pow(1.0 - ndv, 2.0);
	float pulse = 0.88 + 0.12 * sin(TIME * 2.2 + phase);
	float seen = icust.a;
	ALBEDO = mix(vec3(1.0), icust.rgb, 0.80);
	ALPHA = (0.04 + 0.22 * rim) * pulse * mix(0.32, 1.0, seen);
}
"""
var _items := {} # item kind -> MultiMeshInstance3D
var _item_shader: Shader
var _item_orbs: MultiMeshInstance3D
## A monster that moves 2..DASH_MAX_DIST Tiles in one turn dashes with a light trail.
const DASH_MAX_DIST := 14.0
## A monster can move and die in one turn: its kill finds it this many Tiles
## from where it was drawn.
const DYING_REACH := 3.0
## A monster that moves out of sight leaves a short fading streak into the dark.
const VANISH_TRAIL_LEN := 1.4
const VANISH_TRAIL_COLOR := Color(0.62, 0.80, 1.0)


func _ready() -> void:
	fx = CombatFx.new()
	fx.name = "CombatFx"
	add_child(fx)
	_add_block("wall", WallMesh.build(WALL_H, WALL_COURSES), Color(0.55, 0.52, 0.48), WALL_H / 2, SURF_WALL)
	_add_block("front_wall", WallMesh.build(FRONT_WALL_H, 1), Color(0.55, 0.52, 0.48), FRONT_WALL_H / 2, SURF_WALL)
	_blocks.front_wall.material_override.set_shader_parameter("wall_height", FRONT_WALL_H)
	_add_block("floor", EnvMesh.floor(), Color(0.42, 0.4, 0.37), -0.05, SURF_FLOOR)
	_add_block("corridor", _box(Vector3(1, 0.08, 1)), Color(0.3, 0.27, 0.22), -0.04, SURF_CORRIDOR)
	_add_block("rock", _box(Vector3(1, WALL_H, 1), Vector3i(5, 2, 5)), ROCK_COLOR, WALL_H / 2, SURF_ROCK)
	_add_block("front_rock", _box(Vector3(1, FRONT_WALL_H, 1), Vector3i(5, 1, 5)), ROCK_COLOR, FRONT_WALL_H / 2, SURF_ROCK)
	_blocks.front_rock.material_override.set_shader_parameter("rock_top_wobble", 0.03)
	_blocks.rock.material_override.set_shader_parameter("rock_height", WALL_H)
	_blocks.front_rock.material_override.set_shader_parameter("rock_height", FRONT_WALL_H)
	_add_block("door", EnvMesh.door(1.3, 2), Color(0.45, 0.28, 0.12), 0.65, SURF_DOOR)
	_add_block("front_door", EnvMesh.door(FRONT_WALL_H + 0.05, 1), Color(0.45, 0.28, 0.12), (FRONT_WALL_H + 0.05) / 2, SURF_DOOR)
	_blocks.front_door.material_override.set_shader_parameter("is_front_door", true)
	_add_block("stairs_up", EnvMesh.stairs_up(), Color(0.8, 0.78, 0.7), 0.21)
	_add_block("stairs_down", EnvMesh.stairs_down(), Color(0.42, 0.4, 0.38), 0.01)
	_add_block("feature", EnvMesh.feature(), Color(0.7, 0.7, 0.8), 0.27)
	_add_block("tree", _cylinder(0.3, 1.4), Color(0.15, 0.45, 0.15), 0.7)
	_add_block("bars", EnvMesh.bars(WALL_H), Color(0.4, 0.4, 0.45), WALL_H / 2)
	_add_block("water", _box(Vector3(1, 0.05, 1)), Color(0.1, 0.25, 0.6), -0.15)
	_add_block("lava", _box(Vector3(1, 0.05, 1)), Color(0.9, 0.3, 0.05), -0.15)
	for k in FLAT_FINISH:
		_blocks[k].material_override.set_shader_parameter("flat_roughness", FLAT_FINISH[k].x)
		_blocks[k].material_override.set_shader_parameter("flat_specular", FLAT_FINISH[k].y)
	_init_items()

	_hero = Node3D.new()
	_hero.visible = false
	add_child(_hero)
	if ResourceLoader.exists(HERO_MODEL):
		_hero_body = (load(HERO_MODEL) as PackedScene).instantiate()
		_hero_anim = _hero_body.find_child("AnimationPlayer", true, false)
		_play(_hero_anim, "idle")
	else: # no model built: a capsule standing on the Tile
		var mi := MeshInstance3D.new()
		var cap := CapsuleMesh.new()
		cap.radius = 0.25
		cap.height = 1.1
		mi.mesh = cap
		mi.material_override = _material(Color(0.85, 0.85, 0.95))
		mi.position.y = 0.55
		_hero_body = mi
	_hero.add_child(_hero_body)
	var hl := OmniLight3D.new()
	hl.light_color = HERO_LIGHT_COLOR
	hl.light_energy = HERO_LIGHT_ENERGY
	hl.omni_range = HERO_LIGHT_RANGE
	hl.omni_attenuation = 1.0
	hl.shadow_enabled = false
	hl.position = Vector3(0, HERO_LIGHT_Y, HERO_LIGHT_TOWARD_CAMERA)
	_hero.add_child(hl) # the body turns, the light stays toward the camera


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


func apply(s: Dictionary, step_time := HERO_STEP) -> void:
	var terrain: PackedByteArray = s.terrain
	var flags: PackedByteArray = s.flags
	_hero_tile = s.hero
	var changed := _level_changed(s)
	_same_level = not changed
	if changed:
		_forget_effects() # blood, falling models, words of the old Level
	else:
		_take_dying(s.get("events", []), s.monsters)
	_known = merge_terrain(_known_by_level.get(_level, PackedByteArray()) if changed else _known, terrain)
	_clear_hero_tile()
	_known_by_level[_level] = _known
	_build_blocks(_known, flags)
	_apply_fog(_known, flags, changed)
	_build_cards(s)
	_build_lights(_known, flags, s.lights)
	_place_hero(changed, step_time)
	if _same_level:
		_play_vanishes(s.get("vanishes", []))
	fx.play(s.get("events", []), self)
	_show_hp_drop(s)


## The Hero lost HP since the last Snapshot on this Level: "-N" rises over the
## Hero, whatever the cause (a bite, poison, a trap): the bar dropped, this says by how much.
func _show_hp_drop(s: Dictionary) -> void:
	if not s.has("hp"):
		return
	var hp: int = s.hp
	if _same_level and _last_hp >= 0 and hp < _last_hp:
		fx.word(Vector3(_hero_tile.x, 0, _hero_tile.y), "-%d" % (_last_hp - hp), HP_DROP_COLOR)
	_last_hp = hp


## The Hero falls onto their side (death), and stays down until reset().
func collapse_hero() -> void:
	if _hero_tween:
		_hero_tween.kill()
		_hero_tween = null
	var tw := _hero_body.create_tween()
	tw.tween_property(_hero_body, "rotation:z", PI / 2, CombatFx.fall_time()).set_ease(Tween.EASE_IN).set_trans(Tween.TRANS_QUAD)


## Where the Hero is drawn now (between Tiles while walking).
func hero_drawn_position() -> Vector3:
	return _hero.position


## Short fading streak from each vanished monster's last seen Tile toward where
## it moved in the dark, clamped to VANISH_TRAIL_LEN so far tiles aren't revealed.
func _play_vanishes(vanishes: Array) -> void:
	for v: Dictionary in vanishes:
		var from := Vector3(v.from_x, 0, v.from_y)
		var delta := Vector3(v.x - v.from_x, 0, v.y - v.from_y)
		var dist := delta.length()
		if dist < 0.05 or dist > DASH_MAX_DIST:
			continue
		var tip := from + delta * (minf(dist, VANISH_TRAIL_LEN) / dist)
		DashTrail.spawn(self, from, tip, VANISH_TRAIL_COLOR)


## The model drawn on a Tile: the Hero's on the Hero's Tile, else a monster's,
## else one still falling there; null when nothing is drawn as a model.
func model_at(tile: Vector2i) -> Node3D:
	if tile == _hero_tile:
		return _hero
	if _tile_models.has(tile):
		return _tile_models[tile]
	return _dying.get(tile)


## The part of a model that effects move: the Hero's body, or a monster model's
## first child (its rig), so walk tweens on the model itself aren't disturbed.
func body_of(model: Node3D) -> Node3D:
	if model == _hero:
		return _hero_body
	return CombatFx.rig_of(model)


## True when a corpse model lies on the Tile in this Snapshot.
func corpse_follows(tile: Vector2i) -> bool:
	return _corpse_tiles.has(tile)


## A killed monster is gone from the Snapshot that says so: its model leaves its
## species' pool for _dying, to fall there, so the pool never hands it to a
## survivor of the same species.
func _take_dying(events: Array, monsters: PackedInt32Array) -> void:
	for e in events:
		if e.kind != "kill":
			continue
		var tile := Vector2i(e.x, e.y)
		var m := _dying_model(tile, e.mon, monsters)
		if m == null:
			continue
		for id in _models:
			_models[id].erase(m)
		for t in _tile_models.keys():
			if _tile_models[t] == m:
				_tile_models.erase(t)
		if m.has_meta("tween"): # a walk under way: it dies where the Core says
			(m.get_meta("tween") as Tween).kill()
		m.position = Vector3(tile.x, 0, tile.y)
		var old: Node3D = _dying.get(tile)
		if old and is_instance_valid(old):
			old.queue_free()
		_dying[tile] = m
		m.tree_exiting.connect(_forget_dying.bind(tile, m), CONNECT_ONE_SHOT)


## Which model of the last Snapshot died at a Tile. The one drawn there, if it
## is of the dead species; else (it moved, then died, in one turn) the nearest
## of that species, within DYING_REACH Tiles, whose Tile no longer shows it.
## Null when none is: the death shows without a fall.
func _dying_model(tile: Vector2i, mon: int, monsters: PackedInt32Array) -> Node3D:
	var m: Node3D = _tile_models.get(tile)
	if m and (mon < 0 or m.get_meta("mon", -1) == mon):
		return m
	var best: Node3D = null
	var best_d := DYING_REACH + 0.01
	for t: Vector2i in _tile_models:
		var c: Node3D = _tile_models[t]
		if c.get_meta("mon", -1) != mon or monsters[t.y * COLS + t.x] == mon:
			continue
		var d := Vector2(t).distance_to(Vector2(tile))
		if d < best_d:
			best = c
			best_d = d
	return best


func _forget_dying(tile: Vector2i, m: Node3D) -> void:
	if _dying.get(tile) == m:
		_dying.erase(tile)


func _forget_effects() -> void:
	fx.clear()
	for m in _dying.values():
		if is_instance_valid(m):
			m.queue_free()
	_dying.clear()
	for pool in _corpses.values():
		for c: Node3D in pool:
			_hide_corpse(c)


## Hides a corpse model, and cancels its pending reveal after a fall.
func _hide_corpse(c: Node3D) -> void:
	if c.has_meta("reveal"):
		(c.get_meta("reveal") as Tween).kill()
		c.remove_meta("reveal")
	c.visible = false


## Walks the Hero to its Tile from wherever it is drawn now; snaps on a Level
## change, the first Snapshot, or a jump longer than a step.
## While walking the body faces the step and plays its walk loop, back to idle
## HERO_IDLE_AFTER seconds after the last step, so held keys keep one stride.
func _place_hero(changed: bool, step_time := HERO_STEP) -> void:
	var to := Vector3(_hero_tile.x, 0, _hero_tile.y)
	var from := _hero.position
	if _hero_tween:
		_hero_tween.kill()
		_hero_tween = null
	if not animate_movement or changed or not _hero.visible or from.distance_to(to) > HERO_WALK_MAX:
		_hero.position = to
		if from.distance_to(to) > 0.001 and not changed and _hero.visible:
			_hero_body.look_at(_hero_body.global_position + (to - from), Vector3.UP, true)
		_play(_hero_anim, "idle")
	elif from.distance_to(to) > 0.001:
		_hero_body.look_at(_hero_body.global_position + (to - from), Vector3.UP, true)
		_play(_hero_anim, "walk")
		_hero_tween = create_tween()
		_hero_tween.tween_property(_hero, "position", to, step_time)
		_hero_tween.tween_interval(HERO_IDLE_AFTER)
		_hero_tween.tween_callback(_play.bind(_hero_anim, "idle"))
	_hero.visible = true


func _build_blocks(terrain: PackedByteArray, flags := PackedByteArray()) -> void:
	var xf := {}
	for k in _blocks:
		xf[k] = []
	for y in ROWS:
		for x in COLS:
			var t := terrain[y * COLS + x]
			var at := Transform3D(Basis(), Vector3(x, 0, y))
			var tile_rot := Basis(Vector3.UP, ((x * 73856093 ^ y * 19349663) & 3) * (PI * 0.5))
			var rotated := Transform3D(tile_rot, at.origin)
			match t:
				T_WALL:
					(xf.front_wall if is_front_wall(terrain, x, y) else xf.wall).append(rotated)
				T_FLOOR:
					xf.floor.append(rotated)
				T_CORRIDOR:
					xf.corridor.append(rotated)
				T_DOORWAY:
					xf.floor.append(rotated)
				T_DOOR_OPEN, T_DOOR_CLOSED:
					xf.floor.append(rotated)
					var dk := "front_door" if _is_front_door(terrain, x, y) else "door"
					xf[dk].append(_door_transform(terrain, x, y, t == T_DOOR_OPEN))
				T_STAIRS_UP:
					xf.floor.append(rotated)
					xf.stairs_up.append(at)
				T_STAIRS_DOWN:
					xf.floor.append(rotated)
					xf.stairs_down.append(at)
				T_FEATURE:
					xf.floor.append(rotated)
					xf.feature.append(at)
				T_TREE:
					xf.floor.append(rotated)
					xf.tree.append(at)
				T_BARS:
					xf.floor.append(rotated)
					xf.bars.append(_door_transform(terrain, x, y, false))
				T_STONE:
					var rk := rock_kind(terrain, x, y, flags)
					if rk != "":
						xf[rk].append(at)
						xf.corridor.append(at) # ground where the wobble pulls the rock back
				T_WATER:
					xf.water.append(at)
				T_LAVA:
					xf.lava.append(at)
	for k in _blocks:
		var mm: MultiMesh = _blocks[k].multimesh
		var list: Array = xf[k]
		mm.instance_count = list.size()
		for i in list.size():
			mm.set_instance_transform(i, list[i])


## The Hero stands on ground. Arriving somewhere never seen (a teleport) leaves
## the Tile known as stone, which would build rock over the Hero: it becomes T_NONE.
func _clear_hero_tile() -> void:
	var h := _hero_tile
	if h.x >= 0 and h.x < COLS and h.y >= 0 and h.y < ROWS and _known[h.y * COLS + h.x] == T_STONE:
		_known[h.y * COLS + h.x] = T_NONE


## Forget every Level: the next Snapshot counts as a new Level (a new game in the
## same process can start on the same dungeon number and depth).
func reset() -> void:
	_forget_effects()
	_last_hp = -1
	_hero_body.rotation.z = 0.0 # stands up after a death
	_level = Vector2i(-1, -1)
	_known = PackedByteArray()
	_known_by_level.clear()


## The Snapshot's terrain, with each T_NONE Tile taking its known terrain instead.
## Sizes differ (nothing known yet): the Snapshot's terrain alone.
static func merge_terrain(known: PackedByteArray, terrain: PackedByteArray) -> PackedByteArray:
	if known.size() != terrain.size():
		return terrain.duplicate()
	var out := terrain.duplicate()
	for i in out.size():
		if out[i] == T_NONE:
			out[i] = known[i]
	return out


## True on the first Snapshot and when the Level, keyed by (dungeon number, depth),
## changes; a Snapshot without "dnum" counts as dungeon 0. Remembers the key.
func _level_changed(s: Dictionary) -> bool:
	var key := Vector2i(s.get("dnum", 0), s.get("depth", 0))
	var changed := key != _level
	_level = key
	return changed


## A new fog mask: fades from the last one, or snaps on the first Snapshot and
## on a Level change (it would light the new Level in the old one's shape).
func _apply_fog(terrain: PackedByteArray, flags: PackedByteArray, changed: bool) -> void:
	var img := FogMask.build(terrain, flags)
	if _fog_now == null:
		_fog_now = ImageTexture.create_from_image(img)
		_fog_was = ImageTexture.create_from_image(img)
		_fog_blend = 1.0
	elif changed:
		_fog_now.update(img)
		_fog_was.update(img)
		_fog_blend = 1.0
	else:
		_fog_was.update(_fog_img)
		_fog_now.update(img)
		_fog_blend = 0.0
	_fog_img = img
	var vis_img := FogMask.build_visibility(terrain, flags)
	if _vis_mask == null:
		_vis_mask = ImageTexture.create_from_image(vis_img)
	else:
		_vis_mask.update(vis_img)
	RenderingServer.global_shader_parameter_set("fog_now", _fog_now)
	RenderingServer.global_shader_parameter_set("fog_was", _fog_was)
	RenderingServer.global_shader_parameter_set("fog_blend", _fog_blend)
	RenderingServer.global_shader_parameter_set("vis_mask", _vis_mask)


## A closed door fills the gap in its wall; an open one stands across it.
func _door_transform(terrain: PackedByteArray, x: int, y: int, open: bool) -> Transform3D:
	var in_row_wall := is_wall(terrain, x - 1, y) or is_wall(terrain, x + 1, y)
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
static func is_front_wall(terrain: PackedByteArray, x: int, y: int) -> bool:
	if is_ground(terrain, x, y - 1):
		return true
	if not (is_ground(terrain, x - 1, y - 1) or is_ground(terrain, x + 1, y - 1)):
		return false
	for dy in [0, 1]:
		for dx in [-1, 0, 1]:
			if is_ground(terrain, x + dx, y + dy):
				return false
	return true


## Rock around a corridor: "" unless the Tile is seen stone with a corridor among
## its 8 neighbours. Unexplored stone stays empty so corridors don't look like dead ends.
## Cut low ("front_rock") by the front wall rule, and inside a diagonal corridor step,
## so the step stays open to the eye; else "rock".
static func rock_kind(terrain: PackedByteArray, x: int, y: int, flags := PackedByteArray()) -> String:
	if terrain_at(terrain, x, y) != T_STONE:
		return ""
	if flags.size() == COLS * ROWS and (flags[y * COLS + x] & (F_SEEN | F_CANSEE)) == 0:
		return ""
	var near := false
	for dy in [-1, 0, 1]:
		for dx in [-1, 0, 1]:
			if terrain_at(terrain, x + dx, y + dy) == T_CORRIDOR:
				near = true
	if not near:
		return ""
	if is_front_wall(terrain, x, y):
		return "front_rock"
	for dy in [-1, 1]:
		for dx in [-1, 1]:
			if terrain_at(terrain, x + dx, y) == T_CORRIDOR and terrain_at(terrain, x, y + dy) == T_CORRIDOR \
					and terrain_at(terrain, x + dx, y + dy) != T_CORRIDOR:
				return "front_rock"
	return "rock"


## A door in a front wall run is cut down with it, open or closed.
func _is_front_door(terrain: PackedByteArray, x: int, y: int) -> bool:
	for dx in [-1, 1]:
		var t := terrain_at(terrain, x + dx, y)
		if t == T_WALL and is_front_wall(terrain, x + dx, y):
			return true
	return false


static func terrain_at(terrain: PackedByteArray, x: int, y: int) -> int:
	if x < 0 or x >= COLS or y < 0 or y >= ROWS:
		return T_NONE
	return terrain[y * COLS + x]


## Walkable: a T_NONE Tile counts, since a glyph (the Hero, a monster, an object)
## stands on ground; outside the map does not.
static func is_ground(terrain: PackedByteArray, x: int, y: int) -> bool:
	if x < 0 or x >= COLS or y < 0 or y >= ROWS:
		return false
	var t := terrain[y * COLS + x]
	return t != T_STONE and t != T_WALL


static func is_wall(terrain: PackedByteArray, x: int, y: int) -> bool:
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
	var glyphs: PackedInt32Array = s.get("glyphs", PackedInt32Array())
	var used := 0
	var models_used := {} # species id -> count
	var corpses_used := {} # species id -> count
	var item_spots := {} # item kind -> Array of [x, y, Color, seen_float]
	var orb_spots := []
	var killed := {} # Tiles of this Snapshot's kills: their corpses wait for the fall
	for e in s.get("events", []):
		if e.kind == "kill":
			killed[Vector2i(e.x, e.y)] = true
	_tile_models.clear()
	_corpse_tiles.clear()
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
			var is_corpse := false
			if g == G_OBJECT and i < glyphs.size():
				var sp := NetHackBridge.corpse_species(glyphs[i])
				is_corpse = sp >= 0
				if is_corpse and _place_corpse(sp, x, y, flags[i] & F_CANSEE != 0, killed.has(Vector2i(x, y)), corpses_used):
					continue
			if g == G_OBJECT and not is_corpse:
				var kind: String = ItemMesh.item_chars().get(chars[i], "")
				if kind != "":
					var spot := [x, y, colors[i], flags[i] & F_CANSEE != 0]
					item_spots.get_or_add(kind, []).append(spot)
					orb_spots.append(spot)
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
	for id in _corpses:
		var pool: Array = _corpses[id]
		for j in range(corpses_used.get(id, 0), pool.size()):
			_hide_corpse(pool[j])
	_fill_items(item_spots, orb_spots)


## A monster with a model in models/monsters/<species>.glb stands there instead
## of its Card. Instances of a species are reused in order, so a lone pet keeps
## its instance and walks from Tile to Tile. False when the species has no model.
func _place_model(mon: int, x: int, y: int, used: Dictionary) -> bool:
	var id := _species_id(mon)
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
	var from := model.position
	var dist := from.distance_to(to)
	if model.visible and _same_level and dist > 0.01 and dist < 2.0:
		model.look_at(from + (to - from), Vector3.UP, true)
		_play(anim, "walk")
		if model.has_meta("tween"):
			(model.get_meta("tween") as Tween).kill()
		var tw := model.create_tween()
		model.set_meta("tween", tw)
		tw.tween_property(model, "position", to, 0.25)
		tw.tween_callback(_play.bind(anim, "idle"))
	elif model.visible and _same_level and dist >= 2.0 and dist <= DASH_MAX_DIST:
		model.look_at(from + (to - from), Vector3.UP, true)
		_play(anim, "walk")
		if model.has_meta("tween"):
			(model.get_meta("tween") as Tween).kill()
		var tw := model.create_tween()
		model.set_meta("tween", tw)
		tw.tween_property(model, "position", to, 0.12).set_trans(Tween.TRANS_EXPO).set_ease(Tween.EASE_OUT)
		tw.tween_callback(_play.bind(anim, "idle"))
		DashTrail.spawn(self, from, to, DashTrail.default_color())
	elif dist > 0.01 or not model.visible:
		if model.has_meta("tween"):
			(model.get_meta("tween") as Tween).kill()
		model.position = to
		if hero.distance_to(to) > 0.01:
			model.look_at(hero, Vector3.UP, true)
		_play(anim, "idle")
	model.visible = true
	model.set_meta("mon", mon)
	_tile_models[Vector2i(x, y)] = model
	return true


## The species' model id (models/monsters/<id>.glb), its scene loaded or
## marked missing (null) in _model_scenes.
func _species_id(mon: int) -> String:
	var id := NetHackBridge.monster_name(mon).replace(" ", "_")
	if not _model_scenes.has(id):
		var path := "res://models/monsters/%s.glb" % id
		_model_scenes[id] = load(path) if ResourceLoader.exists(path) else null
	if not _models.has(id):
		_models[id] = []
	return id


## A corpse whose species has a model: that model lies on its side, still and
## darkened (darker out of sight, as Cards are), instead of the % Card. On the
## Tile of a kill this Snapshot it shows once the falling model has fallen.
## False when the species has no model.
func _place_corpse(mon: int, x: int, y: int, seen: bool, after_fall: bool, used: Dictionary) -> bool:
	var id := _species_id(mon)
	if _model_scenes[id] == null:
		return false
	var pool: Array = _corpses.get_or_add(id, [])
	var j: int = used.get(id, 0)
	used[id] = j + 1
	if j >= pool.size():
		pool.append(_new_corpse(_model_scenes[id]))
	var c: Node3D = pool[j]
	c.position = Vector3(x, 0, y)
	c.rotation.y = fposmod(x * 2.3 + y * 1.1, TAU) # corpses don't all lie alike
	var shade: StandardMaterial3D = c.get_meta("shade")
	shade.albedo_color = CombatFx.corpse_shade() if seen else Color(0, 0, 0, 0.65)
	_corpse_tiles[Vector2i(x, y)] = true
	if after_fall and not c.visible:
		if not c.has_meta("reveal"):
			var tw := c.create_tween()
			tw.tween_interval(CombatFx.fall_time())
			tw.tween_callback(func():
				c.remove_meta("reveal")
				c.show())
			c.set_meta("reveal", tw)
	else:
		if c.has_meta("reveal"):
			(c.get_meta("reveal") as Tween).kill()
			c.remove_meta("reveal")
		c.visible = true
	return true


func _new_corpse(scene: PackedScene) -> Node3D:
	var c: Node3D = scene.instantiate()
	c.visible = false
	add_child(c)
	var anim: AnimationPlayer = c.find_child("AnimationPlayer", true, false)
	if anim:
		anim.stop()
	var body := CombatFx.rig_of(c)
	body.rotation.z = PI / 2
	# Lift it so its lowest point, lying down, is on the floor.
	var low := INF
	var inv := c.global_transform.affine_inverse()
	for mi in CombatFx._meshes(c):
		var box: AABB = (inv * mi.global_transform) * mi.get_aabb()
		low = minf(low, box.position.y)
	if low != INF:
		body.position.y -= low
	var shade := StandardMaterial3D.new()
	shade.shading_mode = BaseMaterial3D.SHADING_MODE_UNSHADED
	shade.transparency = BaseMaterial3D.TRANSPARENCY_ALPHA
	shade.albedo_color = CombatFx.corpse_shade()
	for mi in CombatFx._meshes(c):
		mi.material_overlay = shade
	c.set_meta("shade", shade)
	return c


## Plays a one-shot clip (attack, hurt, die) once, then idle again (not after
## die: the model lies where it fell). False when the model has no such clip,
## so the caller tweens instead.
static func _play_once(anim: AnimationPlayer, name: String) -> bool:
	if anim == null or not anim.has_animation(name):
		return false
	anim.get_animation(name).loop_mode = Animation.LOOP_NONE
	anim.clear_queue()
	anim.play(name, 0.05)
	anim.seek(0.0, true)
	if name != "die" and anim.has_animation("idle"):
		anim.get_animation("idle").loop_mode = Animation.LOOP_LINEAR
		anim.queue("idle")
	return true


## The AnimationPlayer of a model drawn here (the Hero's, or a monster's); null without one.
func anim_of(model: Node3D) -> AnimationPlayer:
	if model == _hero:
		return _hero_anim
	return model.find_child("AnimationPlayer", true, false)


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


## Lights: one per Core Light source, plus torches on the walls of the lit
## areas the Hero has seen (a lit room is a Light source in the Core's terms). Only the TORCH_SHADOWS
## torches nearest the Hero cast shadows: with every light casting, each model
## got a fan of overlapping shadows, and shadowed lights are costly.
func _build_lights(terrain: PackedByteArray, flags: PackedByteArray, sources: Array) -> void:
	if not _same_level:
		_lit_spots.clear() # a new Level's lights come up with it, a fresh fade
	_now_lit = {}
	var used := 0
	for src in sources:
		var l := _light(used)
		used += 1
		_set_light(l, Vector3(src.x, 1.0, src.y), SOURCE_COLOR, SOURCE_ENERGY, src.z + 2.0, 0.8, true)
	var torches := LightLayout.torches(terrain, flags)
	var hero := Vector2(_hero_tile)
	var order := range(torches.size())
	var dist := func(k: int) -> float:
		var tr: Dictionary = torches[k]
		return hero.distance_squared_to(Vector2(tr.tile) + Vector2(tr.facing) * 0.8)
	order.sort_custom(func(a, b): return dist.call(a) < dist.call(b))
	var shadowed := {}
	for k in mini(TORCH_SHADOWS, order.size()):
		shadowed[order[k]] = true
	for k in torches.size():
		var w: Vector2i = torches[k].tile
		var d: Vector2i = torches[k].facing
		var t := _torch(k)
		var into := Vector3(d.x, 0, d.y)
		t.transform = Transform3D(Basis(Vector3.UP.cross(into), Vector3.UP, into),
			Vector3(w.x, TORCH_FLAME_Y, w.y) + into * 0.5)
		t.visible = true
		var l := _light(used)
		used += 1
		_set_light(l, Vector3(w.x, TORCH_FLAME_Y + 0.1, w.y) + into * 0.8, TORCH_COLOR, TORCH_ENERGY,
			TORCH_RANGE, TORCH_ATTENUATION, shadowed.has(k))
	for j in range(torches.size(), _torches.size()):
		_torches[j].visible = false
	for j in _lights.size():
		_lights[j].visible = j < used
	_lit_spots = _now_lit


func _set_light(l: OmniLight3D, at: Vector3, color: Color, energy: float, reach: float,
		attenuation: float, shadows: bool) -> void:
	l.position = at
	l.light_color = color
	l.light_energy = energy
	l.omni_range = reach
	l.omni_attenuation = attenuation
	l.shadow_enabled = shadows
	l.set_meta("color", color)
	l.set_meta("energy", energy)
	l.set_meta("phase", fposmod(at.x * 12.9898 + at.z * 78.233, TAU))
	l.set_meta("flicker", true)
	l.set_meta("up", 1.0 if _lit_spots.has(at) else 0.0)
	_now_lit[at] = true


## The fade's linear progress (0..1) as the shader's blend: smooth at both ends.
static func ease_fog(t: float) -> float:
	return smoothstep(0.0, 1.0, t)


## Energy multiplier of a flickering light at time t: smooth, within
## [1 - FLICKER, 1 + FLICKER], out of step with other phases.
static func flicker(t: float, phase: float) -> float:
	var n := 0.5 * sin(t * 7.3 + phase) + 0.3 * sin(t * 13.1 + phase * 2.3) \
		+ 0.2 * sin(t * 3.7 + phase * 0.7)
	return 1.0 + FLICKER * n


func _process(delta: float) -> void:
	_time += delta
	if _fog_blend < 1.0:
		_fog_blend = minf(1.0, _fog_blend + delta / FOG_FADE)
		RenderingServer.global_shader_parameter_set("fog_blend", ease_fog(_fog_blend))
	for l in _lights:
		if not l.visible or not l.get_meta("flicker", false):
			continue
		var up: float = minf(1.0, l.get_meta("up", 1.0) + delta / LIGHT_FADE)
		l.set_meta("up", up)
		var m := flicker(_time, l.get_meta("phase"))
		l.light_energy = l.get_meta("energy") * m * smoothstep(0.0, 1.0, up)
		var c: Color = l.get_meta("color")
		c.g *= 1.0 + (m - 1.0) * 0.4 # a dimmer flame is a redder flame
		l.light_color = c


func _light(i: int) -> OmniLight3D:
	while _lights.size() <= i:
		var l := OmniLight3D.new()
		add_child(l)
		_lights.append(l)
	return _lights[i]


## A torch: a dark iron bracket on the wall face and an unshaded flame. Its
## +Z points into the room.
func _torch(i: int) -> Node3D:
	while _torches.size() <= i:
		var t := Node3D.new()
		var bracket := MeshInstance3D.new()
		bracket.mesh = _box(Vector3(0.08, 0.28, 0.14))
		bracket.position = Vector3(0, -0.12, 0.07)
		bracket.material_override = _material(Color(0.12, 0.1, 0.09))
		t.add_child(bracket)
		var flame := MeshInstance3D.new()
		var cone := _cylinder(0.07, 0.2)
		cone.top_radius = 0.0
		flame.mesh = cone
		flame.position = Vector3(0, 0.1, 0.1)
		var fm := StandardMaterial3D.new()
		fm.shading_mode = BaseMaterial3D.SHADING_MODE_UNSHADED
		fm.albedo_color = TORCH_COLOR
		fm.emission_enabled = true
		fm.emission = TORCH_COLOR
		fm.emission_energy_multiplier = 2.0
		flame.material_override = fm
		flame.cast_shadow = GeometryInstance3D.SHADOW_CASTING_SETTING_OFF
		t.add_child(flame)
		add_child(t)
		_torches.append(t)
	return _torches[i]


func _add_block(block_name: String, mesh: Mesh, color: Color, y: float, surface := SURF_FLAT) -> void:
	var mm := MultiMesh.new()
	mm.transform_format = MultiMesh.TRANSFORM_3D
	mm.mesh = mesh
	var inst := MultiMeshInstance3D.new()
	inst.multimesh = mm
	inst.material_override = _block_material(color, surface)
	inst.position.y = y
	add_child(inst)
	_blocks[block_name] = inst


func _box(size: Vector3, subdiv := Vector3i.ZERO) -> BoxMesh:
	var m := BoxMesh.new()
	m.size = size
	m.subdivide_width = subdiv.x
	m.subdivide_height = subdiv.y
	m.subdivide_depth = subdiv.z
	return m


func _cylinder(r: float, h: float) -> CylinderMesh:
	var m := CylinderMesh.new()
	m.top_radius = r * 0.4
	m.bottom_radius = r
	m.height = h
	m.radial_segments = 12 # default 64 x 4 rings is 768 triangles
	m.rings = 0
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
	var fill := COLD_FILL * COLD_FILL_STRENGTH
	m.set_shader_parameter("cold_fill", Vector3(fill.r, fill.g, fill.b))
	return m


func _material(color: Color) -> StandardMaterial3D:
	var m := StandardMaterial3D.new()
	m.albedo_color = color
	m.roughness = 0.9
	return m


func _init_items() -> void:
	_item_shader = Shader.new()
	_item_shader.code = ITEM_SHADER
	var item_mat := ShaderMaterial.new()
	item_mat.shader = _item_shader
	for kind: String in ItemMesh.item_chars().values():
		var mm := MultiMesh.new()
		mm.transform_format = MultiMesh.TRANSFORM_3D
		mm.use_custom_data = true
		mm.mesh = ItemMesh.build(kind)
		var inst := MultiMeshInstance3D.new()
		inst.multimesh = mm
		inst.material_override = item_mat
		inst.position.y = ITEM_Y
		add_child(inst)
		_items[kind] = inst

	var orb_mm := MultiMesh.new()
	orb_mm.transform_format = MultiMesh.TRANSFORM_3D
	orb_mm.use_custom_data = true
	var sph := SphereMesh.new()
	sph.radius = ITEM_ORB_RADIUS
	sph.height = ITEM_ORB_RADIUS * 2.0
	sph.radial_segments = 16
	sph.rings = 8
	orb_mm.mesh = sph
	var orb_shader := Shader.new()
	orb_shader.code = ITEM_ORB_SHADER
	var orb_mat := ShaderMaterial.new()
	orb_mat.shader = orb_shader
	_item_orbs = MultiMeshInstance3D.new()
	_item_orbs.multimesh = orb_mm
	_item_orbs.material_override = orb_mat
	_item_orbs.cast_shadow = GeometryInstance3D.SHADOW_CASTING_SETTING_OFF
	_item_orbs.position.y = ITEM_ORB_Y
	add_child(_item_orbs)


static func item_custom_data(color_idx: int, seen: bool) -> Color:
	var c: Color = (PALETTE[color_idx & 15] as Color).srgb_to_linear()
	return Color(c.r, c.g, c.b, 1.0 if seen else 0.0)


func _fill_items(item_spots: Dictionary, orb_spots: Array) -> void:
	for kind: String in _items:
		var mm: MultiMesh = _items[kind].multimesh
		var spots: Array = item_spots.get(kind, [])
		mm.instance_count = spots.size()
		for j in spots.size():
			var sp: Array = spots[j]
			var x: int = sp[0]
			var y: int = sp[1]
			var yaw := lerpf(-0.55, 0.55, fposmod(x * 0.37 + y * 0.61, 1.0))
			mm.set_instance_transform(j, Transform3D(Basis.from_euler(Vector3(0.0, yaw, 0.0)), Vector3(x, 0.0, y)))
			mm.set_instance_custom_data(j, item_custom_data(sp[2], sp[3]))
	var omm: MultiMesh = _item_orbs.multimesh
	omm.instance_count = orb_spots.size()
	for j in orb_spots.size():
		var sp: Array = orb_spots[j]
		omm.set_instance_transform(j, Transform3D(Basis.IDENTITY, Vector3(sp[0], 0.0, sp[1])))
		omm.set_instance_custom_data(j, item_custom_data(sp[2], sp[3]))
