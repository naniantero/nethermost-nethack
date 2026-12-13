using System;
using System.Collections.Generic;
using System.Globalization;
using Godot;
using NetHack3D.Bridge;
using NetHack3D.Core;

namespace NetHack3D;

/// <summary>
/// Draws one Snapshot: the Level as blocks, Cards/3D meshes for monsters and objects,
/// the Hero, and light only where the Core has Light sources (carried or placed lights,
/// and lit areas such as lit rooms).
/// Tile (x, y) is centred at world (x, 0, y), one unit per Tile.
/// </summary>
[GlobalClass]
public partial class LevelView : Node3D
{
    public const float WallH = 1.6f;
    public const int WallCourses = 5;
    public const float FrontWallH = 0.25f;
    private const float DoorH = 1.3f; // a door in a full wall
    private const float FrontDoorH = FrontWallH + 0.05f; // a door in a front wall, a little over it
    private const float OpenDoorShift = 0.42f; // an open door stands this far off its Tile's centre, against the jamb
    private const float WaterCenterY = -0.15f;
    private const float WaterThickness = 0.05f;

    public static readonly Color RockColor = new(0.24f, 0.22f, 0.2f);
    private static readonly Color WallColor = new(0.55f, 0.52f, 0.48f);
    private static readonly Color FloorColor = new(0.42f, 0.4f, 0.37f);
    private static readonly Color CorridorColor = new(0.3f, 0.27f, 0.22f);
    private static readonly Color DoorColor = new(0.45f, 0.28f, 0.12f);
    private static readonly Color WaterColor = new(0.24f, 0.24f, 0.24f);
    private static readonly Color TrapStoneColor = new(0.36f, 0.34f, 0.31f); // a trap block's stone (plate, vent collar)
    /// <summary>The dark outline of text standing in the world: combat words and Cards.</summary>
    public static readonly Color WordOutline = new(0, 0, 0, 0.8f);
    public static readonly Color TorchColor = new(1.0f, 0.62f, 0.3f);
    public const float TorchEnergy = 1.5f;
    public const float TorchRange = 4.5f;
    public const float TorchAttenuation = 1.6f;
    public static readonly Color CandleColor = new(1.0f, 0.7f, 0.38f);
    public const float CandleEnergy = 0.55f;
    public const float CandleRange = 2.2f;
    public const float CandleLightY = 1.0f; // a little over the altar's candle flames
    public const float TorchFlameY = 0.9f;
    public const int TorchShadows = 2;
    public const float TorchShadowBlur = 1.5f;
    public const float TorchVolumetricEnergy = 2.4f;
    public const float TorchEnergyFlicker = 0.4f;
    private static readonly StringName TorchMotionParameter = "flicker_motion";
    private static readonly StringName TorchFadeParameter = "discovery_fade";
    private static readonly StringName SurfaceParameter = "surface";
    private static readonly StringName GlowInViewParameter = "glow_in_view";
    private static readonly StringName GlowRememberedParameter = "glow_remembered";
    private static readonly StringName RememberedShadeParameter = "remembered_shade";
    private static readonly StringName ColdFillParameter = "cold_fill";
    private static readonly StringName UnlitGlowScaleParameter = "unlit_glow_scale";
    // Global shader parameters, set per Snapshot and per frame.
    private static readonly StringName FogNowParameter = "fog_now";
    private static readonly StringName FogWasParameter = "fog_was";
    private static readonly StringName FogBlendParameter = "fog_blend";
    private static readonly StringName VisMaskParameter = "vis_mask";
    // Node meta keys.
    private static readonly StringName MonMeta = "mon";       // a model's or corpse's monster index
    private static readonly StringName ShadeMeta = "shade";   // a corpse's own material
    private static readonly StringName RevealMeta = "reveal"; // a corpse's pending show-up tween
    private static readonly StringName AnimMeta = "anim";     // a model's AnimationPlayer, found once

    public static readonly Color HeroLightColor = new(1.0f, 0.85f, 0.7f);
    public const float HeroLightEnergy = 0.8f;
    public const float HeroLightNearTorch = 0.25f;
    public const float HeroLightResponse = 0.12f;
    public const float HeroLightRange = 2.0f;
    public const float HeroLightVolumetricEnergy = 0.35f;
    public const float HeroLightY = 1.4f;
    public const float HeroLightTowardCamera = 0.25f;
    public static readonly Color SourceColor = new(1.0f, 0.72f, 0.42f);
    public const float SourceEnergy = 3.0f;
    public const float SourceVolumetricEnergy = 1.8f;

    public const float GlowInView = 0.08f;
    public const float GlowRemembered = 0.12f;
    private const float CorridorGlowRemembered = 0.65f;
    private const float FloorGlowRemembered = 0.45f; // room and cave floor out of sight: it reads as known ground (issue 07)
    private const float UnlitGlowScale = 0.65f; // debris, pit earth and trap blocks: their glow where no light reaches
    public const float MonsterCardY = 0.6f; // a monster or object Card's centre above the floor
    public const float FogFade = 0.4f;

    public const float HeroStep = 0.16f;
    public const float HeroWalkMax = 1.5f;
    private const float FacingMin = 1e-6f; // squared: closer than this a model keeps its facing
    public const float HeroIdleAfter = 0.15f;
    private const float MonsterStepTime = 0.25f; // a monster walking to a next Tile
    private const float MonsterDashFrom = 2.0f;  // from this far a monster's move is a dash (up to DashMaxDist)
    private const float MonsterDashTime = 0.12f;
    public const string HeroModel = "res://models/monsters/valkyrie.glb";

    public const float LightFade = 0.5f;
    public const float RememberedShade = 0.55f;
    public static readonly Color ColdFill = new(0.3f, 0.4f, 0.7f);
    public const float ColdFillStrength = 0.05f;

    public const int SurfFlat = 0;
    public const int SurfFloor = 1;
    public const int SurfWall = 2;
    public const int SurfCorridor = 3;
    public const int SurfDoor = 4;
    public const int SurfRock = 5;
    public const int SurfWater = 6;
    public const int SurfLava = 7;

    public static readonly Color HpDropColor = new(1, 0.25f, 0.2f);
    public const float ItemY = 0.03f;
    public const float ItemOrbY = 0.23f;
    public const float ItemOrbRadius = 0.30f;

    public const float DashMaxDist = 14.0f;
    public const float VanishTrailLen = 1.4f;
    public static readonly Color VanishTrailColor = new(0.62f, 0.80f, 1.0f);

    private static readonly Dictionary<string, Vector2> FlatFinish = new()
    {
        ["tree"] = new Vector2(0.92f, 0.2f),
        ["throne"] = new Vector2(0.38f, 0.6f),
    };

    /// <summary>A C# float as a GLSL float literal, to 4 decimals ("1.6" in any culture).</summary>
    private static string Glsl(float v) => v.ToString("0.0###", CultureInfo.InvariantCulture);

    /// <summary>GLSL constants from the C# ones: the map size (MapConstants) and the Surf* ids. A property, not a
    /// field: the shader fields read it while the class initialises, whatever their order in the file.</summary>
    private static string GlslConstants => $"""
const vec2 MAP_SIZE = vec2({MapConstants.Cols}.0, {MapConstants.Rows}.0);
const int SURF_FLAT = {SurfFlat};
const int SURF_FLOOR = {SurfFloor};
const int SURF_WALL = {SurfWall};
const int SURF_CORRIDOR = {SurfCorridor};
const int SURF_DOOR = {SurfDoor};
const int SURF_ROCK = {SurfRock};
const int SURF_WATER = {SurfWater};
const int SURF_LAVA = {SurfLava};
""";

    /// <summary>Value noise over a hash: the block shader's and the effects' (<see cref="FxCommonCode"/>).</summary>
    private const string NoiseCode = """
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
""";

    private static readonly string BlockShaderCode = $$"""
shader_type spatial;
{{GlslConstants}}
uniform vec3 base : source_color;
uniform float glow_in_view;
uniform float unlit_glow_scale = 1.0;
uniform float glow_remembered;
uniform float remembered_shade;
uniform vec3 cold_fill; // LevelView.ColdFill * ColdFillStrength
uniform int surface = 0; // LevelView.Surf* (a uniform default takes a literal only)
uniform float wall_height = {{Glsl(WallH)}}; // LevelView.WallH
uniform bool timber = false;
uniform bool mine_stone = false;
uniform bool volcanic = false;
uniform int architecture = 0;
const int WORKSHOP = {{(int)Architecture.Workshop}};
const int FORT = {{(int)Architecture.Fort}};
const int GOTHIC = {{(int)Architecture.Gothic}};
const int QUEST = {{(int)Architecture.Quest}};
uniform vec3 quest_trim : source_color;
uniform bool quest_wood = false;
uniform bool quest_strata = false;
uniform int realm = 0;
const int EARTH = {{(int)Realm.Earth}};
const int AIR = {{(int)Realm.Air}};
const int FIRE = {{(int)Realm.Fire}};
const int WATER = {{(int)Realm.Water}};
const int ASTRAL = {{(int)Realm.Astral}};
uniform float rock_wobble = 0.12; // rock: sideways vertex offset, world units
uniform float rock_top_wobble = 0.08; // rock: up/down offset at the top
uniform float rock_height = {{Glsl(WallH)}}; // rock: the box height; the top wobble fades to 0 at y = 0
uniform float rock_round_max = 0.7; // rock: furthest a corner moves onto the rounded contour
uniform float rock_blur = 0.7; // rock: Gaussian blur of open ground, in Tiles; wider rounds bolder
uniform float rock_level = 0.4; // rock: its face sits where the blurred ground falls to this
uniform float flat_roughness = 0.78; // SurfFlat blocks: stairs, features, bars, water...
uniform float flat_specular = 0.35;
uniform float flat_metal = 0.0;
// SurfFlat features: vertex COLOR.r 0 marks accent material, 0.25 the second accent (EnvMesh).
uniform vec3 accent : source_color = vec3(1.0);
uniform float accent_metal = 0.0;
uniform float accent_rough = 0.8;
uniform vec3 accent2 : source_color = vec3(1.0);
uniform float accent2_metal = 0.0;
uniform float accent2_rough = 0.8;
uniform bool pool_surface = false;
uniform bool bank = false;
uniform vec2 floor_split;
uniform vec3 corridor_tint : source_color;
// SurfWater: rings spreading from where falling water lands (strength 0: none).
uniform float ring_strength = 0.0;
uniform vec2 ring_origin = vec2(0.0); // from the Tile centre
uniform float ring_radius = 0.0; // a ring of impact (the fountain's falling sheet), 0 a point
uniform bool is_front_door = false;
global uniform sampler2D fog_now; // FogMask: r in view, g seen and lit
global uniform sampler2D fog_was; // the previous Snapshot's mask
global uniform float fog_blend; // 0 shows fog_was, 1 fog_now
global uniform sampler2D vis_mask : filter_nearest; // per-Tile: r open seen ground, g closed door axis
varying vec3 wpos;
varying vec3 wnrm;
varying vec2 bank_coord;
varying float bank_depth;
varying float corridor_weight;
varying float local_y;
varying flat vec2 tile_c; // the instance's Tile centre, for per-stone hashes

{{NoiseCode}}
// The alpha byte is remembered terrain. In each quadrant only the two near
// sides and their common corner can reach the bank (less than half a tile).
int terrain_at(vec2 t) {
	if (any(lessThan(t, vec2(0.0))) || any(greaterThanEqual(t, MAP_SIZE))) return 0;
	return int(round(texelFetch(vis_mask, ivec2(t), 0).a * 255.0));
}

float corridor_ground(int t) {
	return (t == {{(int)TerrainKind.Corridor}} || t == {{(int)TerrainKind.Stone}}) ? 1.0 : 0.0;
}

vec2 shore_profile(vec2 pos, vec2 tile) {
	vec2 p = pos - tile;
	vec2 dir = step(vec2(0.0), p) * 2.0 - 1.0;
	vec2 edge = max(vec2(0.0), 0.5 - abs(p));
	int liquid = terrain_at(tile);
	int nx = terrain_at(tile + vec2(dir.x, 0.0));
	int nz = terrain_at(tile + vec2(0.0, dir.y));
	int corner = terrain_at(tile + dir);
	float dx = nx == liquid ? 1.0 : edge.x;
	float dz = nz == liquid ? 1.0 : edge.y;
	float dc = corner == liquid ? 1.0 : length(edge);
	float d = min(dc, min(dx, dz));
	// Blend adjoining dry materials at a corner. Smooth the intersection of two banks.
	vec3 weights = 1.0 - smoothstep(vec3(d), vec3(d + 0.09), vec3(dx, dz, dc));
	float stone = dot(weights, vec3(corridor_ground(nx), corridor_ground(nz), corridor_ground(corner))) /
		max(dot(weights, vec3(1.0)), 0.001);
	float bend = max(0.0, 0.36 - abs(dx - dz));
	d = min(dc, min(dx, dz) - bend * bend / 1.44);
	float width = 0.14 + 0.15 * noise(pos * 2.7) + 0.045 * noise(pos * 9.0);
	return vec2(max(0.0, d) / width, stone);
}

// Same four slabs and mortar widths as EnvMesh.Floor, in the tile's rotated frame.
void bank_stone(vec2 p, out vec2 stone_uv, out float face, out float id) {
	vec2 side = step(floor_split, p);
	vec2 lo = mix(vec2(-0.5), floor_split, side);
	vec2 hi = mix(floor_split, vec2(0.5), side);
	vec2 edge = min(p - lo, hi - p);
	face = smoothstep(0.02, 0.052, min(edge.x, edge.y));
	stone_uv = p - (lo + hi) * 0.5;
	const vec4 ids = vec4({{Glsl(MeshKit.Hash3(1, 151, 71))}}, {{Glsl(MeshKit.Hash3(2, 151, 71))}},
		{{Glsl(MeshKit.Hash3(3, 151, 71))}}, {{Glsl(MeshKit.Hash3(4, 151, 71))}});
	id = ids[int(side.x * 2.0 + side.y)];
}

// A displaced fracture plane in the stone face. Linear spans leave sharp changes of
// direction; one shorter fissure opens at a bend and tapers into the stone.
float crack_mask(vec2 p, float seed) {
	if (seed > 0.38) return 0.0;
	vec2 key = vec2(seed * 83.0, 7.1);
	float angle = hash(key) * 6.283185;
	vec2 along = vec2(cos(angle), sin(angle));
	float x = dot(p, along);
	float y = dot(p, vec2(-along.y, along.x));
	float bend = (hash(key + 1.0) - 0.5) * 0.14;
	float kink = (hash(key + 2.0) - 0.5) * 0.09;
	float offset = (hash(key + 3.0) - 0.5) * 0.15;
	float path = offset + kink * clamp((x - bend + 0.10) / 0.10, 0.0, 1.0)
		- kink * clamp((x - bend) / 0.16, 0.0, 1.0);
	float width = mix(0.011, 0.002, smoothstep(bend - 0.08, bend + 0.19, x));
	float main_cut = (1.0 - smoothstep(width * 0.3, width, abs(y - path)))
		* (1.0 - smoothstep(bend + 0.14, bend + 0.23, x));
	float branch_t = clamp((x - bend) / 0.12, 0.0, 1.0);
	float branch_y = offset + kink + sign(kink) * branch_t * 0.072;
	float branch = (1.0 - smoothstep(0.0, mix(0.007, 0.001, branch_t), abs(y - branch_y)))
		* step(bend, x) * (1.0 - branch_t);
	return max(main_cut, branch);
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
	return hash(tile_c * vec2(1.31, 2.17) + (round(vc.a * 255.0) / 255.0) * vec2(97.0, 53.0));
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
vec3 surf_timber(vec2 p, out float board) {
	// Stagger the joints across Tile boundaries, three rows per Tile.
	vec2 q = (p + 0.5) * vec2(0.5, 3.0);
	q.x += hash(vec2(floor(q.y), 7.3));
	board = hash(floor(q));
	vec2 local = abs(fract(q) - 0.5) * vec2(2.0, 1.0 / 3.0);
	vec2 edge = vec2(1.0, 1.0 / 6.0) - local;
	float grain = noise(p * vec2(2.5, 38.0) + board * 11.0);
	float face = smoothstep(0.005, 0.026, min(edge.x, edge.y) + 0.009 * (grain - 0.5));
	float nail = 1.0 - smoothstep(0.012, 0.029, length(edge - vec2(0.085, 0.063)));
	float shade = mix(0.66, 1.22, board) * (0.66 + 0.62 * grain);
	return vec3(mix(0.13, shade, face) * (1.0 - 0.84 * nail),
		0.011 * face + 0.004 * grain + 0.004 * nail, grain);
}

vec3 surf_floor(vec3 wp, vec2 stone_uv, vec4 vc, out float crack, out float mold, out float cell_h) {
	float grain = noise(wp.xz * 9.5) * 0.6 + noise(wp.xz * 23.0 + vec2(4.1, 1.7)) * 0.4;
	cell_h = stone_hash(vc);
	crack = crack_mask(stone_uv, cell_h) * vc.r;
	mold = mold_mask(wp, vc.g, false);
	float stone_shade = mix(vc.b, 0.8 + 0.36 * cell_h, 0.45) * vc.g * (0.86 + 0.28 * grain);
	float mortar_shade = 0.28 * (0.85 + 0.3 * grain);
	float f = mix(mortar_shade, stone_shade, vc.r);
	f *= 1.0 - 0.55 * crack;
	float h = 0.008 * grain - 0.016 * crack;
	// Broad, shallow relief with a different noise phase on each slab.
	h += 0.005 * (noise(wp.xz * 2.8 + vec2(cell_h * 13.0, cell_h * 19.0)) - 0.5) * vc.r;
	// Wear: about one stone in ten is gone, packed dirt shows in its place.
	float missing = step(0.9, hash(vec2(cell_h * 91.7, 3.3))) * vc.r;
	f = mix(f, 0.42 * (0.8 + 0.35 * noise(wp.xz * 3.0)), missing);
	h = mix(h, -0.02 + 0.006 * noise(wp.xz * 20.0), missing);
	float wet = wet_at(wp);
	f *= 1.0 - 0.35 * wet;
	h *= 1.0 - 0.8 * wet;
	return vec3(f, h, grain);
}

vec3 surf_wall(bool top, vec3 wp, vec2 stone_uv, vec4 vc, out float crack, out float mold, out float cell_h) {
	float grain = noise(wp.xz * 10.0 + wp.y * 6.3) * 0.6 + noise(wp.xy * 21.0 + wp.z * 13.7) * 0.4;
	cell_h = stone_hash(vc);
	crack = crack_mask(stone_uv, cell_h) * vc.r;
	mold = mold_mask(wp, vc.g, !top);
	float stone_shade = mix(vc.b, 0.78 + 0.4 * cell_h, 0.45) * vc.g * (0.85 + 0.3 * grain);
	float mortar_shade = 0.30 * (0.85 + 0.3 * grain);
	float f = mix(mortar_shade, stone_shade, vc.r);
	f *= 1.0 - 0.55 * crack;
	if (!top) f *= 0.68 + 0.32 * clamp(wp.y / wall_height, 0.0, 1.0);
	float h = 0.008 * grain - 0.016 * crack;
	return vec3(f, h, grain);
}

// Corridor ground: continuous packed earth with exposed stone (shade, height, stone mask).
vec3 surf_corridor(vec2 wp_xz, float wall_d, float pixel_size, bool damp_ground, out float damp) {
	float broad = noise(wp_xz * 1.4 + vec2(2.3, 5.1));
	float mid = noise(wp_xz * 4.5 + vec2(7.7, 1.9));
	float grain = noise(wp_xz * 14.0 + vec2(3.1, 8.4));
	float f = 0.76 + 0.18 * broad + 0.14 * mid + 0.08 * grain;
	float edge_n = (noise(wp_xz * 3.2 + vec2(4.1, 9.3)) - 0.5) * 0.22
		+ (noise(wp_xz * 8.5 + vec2(1.7, 6.2)) - 0.5) * 0.08;
	float edge = 1.0 - smoothstep(0.0, 0.34, wall_d + edge_n);
	f *= mix(1.0, 0.74 + 0.12 * mid, edge);
	float exposure = mix(mid, broad, 0.30) + 0.19 * edge;
	float stone = smoothstep(0.57, 0.72, exposure);
	damp = 0.0;
	if (damp_ground) {
		// Broad noise leaves dry stretches. The rock margin and exposed stone favor damp pockets.
		float pocket = mix(broad, mid, 0.28) + 0.06 * edge;
		damp = smoothstep(0.71, 0.86, pocket) * mix(0.35, 1.0, stone);
	}
	vec2 g = wp_xz * 20.0;
	float footprint = pixel_size * 20.0;
	vec2 cell = floor(g);
	float peb_h = hash(cell);
	float thresh = mix(0.94, 0.80, edge);
	float presence = smoothstep(thresh, thresh + 0.03, peb_h);
	float peb_height = 0.0;
	if (presence > 0.0) {
		vec2 at = vec2(hash(cell + 3.7), hash(cell + 9.1)) * 0.4 + 0.3;
		float r = mix(0.16, 0.24, hash(cell + 13.3));
		float peb = 1.0 - smoothstep(r * 0.4, r, length(fract(g) - at));
		peb *= 1.0 - smoothstep(r * 0.65, r * 2.0, footprint);
		float contrast = mix(0.18, 0.36, hash(cell + 5.1));
		float peb_shade = contrast * peb;
		peb_height = 0.012 * peb;
		if (peb_h > 0.95 && edge > 0.35) {
			// A skewed diamond, with room for its softened edges inside the cell.
			vec2 q = fract(g) - mix(vec2(0.5), at, 0.15);
			q.x += q.y * (at.x - 0.5) * 2.0;
			float dist = abs(q.x) + 1.25 * abs(q.y);
			float chip_r = 1.75 * r;
			float chip = 1.0 - smoothstep(chip_r * 0.4, chip_r, dist);
			chip *= 1.0 - smoothstep(chip_r * 0.65, chip_r * 2.0, footprint);
			float at_margin = smoothstep(0.35, 0.65, edge);
			peb_shade = mix(peb_shade, 0.19 * chip, at_margin);
			peb_height = mix(peb_height, 0.007 * chip, at_margin);
		}
		f *= 1.0 + peb_shade * presence;
	}
	float h = 0.006 * mid + 0.004 * grain + peb_height * presence - 0.008 * edge * (1.0 - mid);
	h += 0.008 * stone;
	return vec3(f, h, stone);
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

// Continuous world-space slopes keep the reflection smooth across tiles and pixel quads.
vec3 pool_normal(vec2 p) {
	vec2 swell = cos(vec2(dot(p, vec2(3.1, 2.7)), dot(p, vec2(3.1, -2.7)))
		+ TIME * vec2(0.4, 3.2));
	vec2 slope = 0.006 * vec2(3.1 * (swell.x + swell.y), 2.7 * (swell.x - swell.y));
	vec2 q = p + 0.065 * swell;
	slope += vec2(0.016, 0.043) * cos(dot(q, vec2(5.3, 14.2)) - TIME * 1.7);
	slope += vec2(-0.027, 0.019) * cos(dot(q, vec2(-17.5, 12.3)) + TIME * 2.1);
	slope += vec2(0.008, 0.024) * cos(dot(q, vec2(11.1, 33.3)) + TIME * 2.8);
	return normalize(vec3(-slope.x, 1.0, -slope.y));
}

// Fountain and sink water: caustic interference and splash rings.
// Returns (ripple_shade, height, caustic).
vec3 surf_water(vec3 wp, out float fine) {
	vec2 uv1 = wp.xz * 2.1 + vec2(TIME * 0.22, TIME * 0.14);
	vec2 uv2 = wp.xz * 3.4 + vec2(-TIME * 0.17, TIME * 0.25);
	float n1 = noise(uv1);
	float n2 = noise(uv2);
	float ripple = n1 * 0.55 + n2 * 0.45;
	fine = noise(wp.xz * 8.2 + vec2(TIME * 0.42, -TIME * 0.30));
	float c1 = 1.0 - abs(n1 * 2.0 - 1.0);
	float c2 = 1.0 - abs(n2 * 2.0 - 1.0);
	float caustic = pow(clamp(c1 * c2, 0.0, 1.0), 2.1);
	float h = 0.015 * ripple + 0.005 * fine;
	if (ring_strength > 0.0) {
		float d = abs(length(wp.xz - tile_c - ring_origin) - ring_radius);
		float w = sin(d * 85.0 - TIME * 6.0) * exp(-d * 11.0) * ring_strength;
		h += 0.006 * w;
		ripple = clamp(ripple + 0.22 * w, 0.0, 1.0);
		caustic += 0.35 * max(w, 0.0) * exp(-d * 6.0);
	}
	return vec3(ripple, h, caustic);
}

// Animated lava: slow domain-warped basalt crust over incandescent magma veins.
// Returns (crust_var, height, heat).
vec3 surf_lava(vec3 wp) {
	// The nearest two basalt plates meet along a fissure. Distort their edges
	// in world space so the crust continues across tile boundaries.
	vec2 p = wp.xz * 2.4;
	vec2 warp = vec2(noise(p * 1.4), noise(p * 1.4 + 8.7)) - 0.5;
	p += 0.52 * warp + 0.10 * (vec2(noise(p * 4.1), noise(p * 4.1 + 3.8)) - 0.5);
	vec2 cell = floor(p);
	vec2 local = fract(p);
	float first = 8.0, second = 8.0;
	for (int z = -1; z <= 1; z++) {
		for (int x = -1; x <= 1; x++) {
			vec2 offset = vec2(float(x), float(z));
			vec2 key = cell + offset;
			vec2 seed = 0.18 + 0.64 * vec2(hash(key), hash(key + 17.3));
			vec2 delta = offset + seed - local;
			float d = dot(delta, delta);
			second = min(second, max(first, d));
			first = min(first, d);
		}
	}
	float edge = sqrt(second) - sqrt(first);
	float ember = noise(wp.xz * 4.2 + vec2(TIME * 0.14, -TIME * 0.09));
	float width = 0.06 + 0.18 * noise(wp.xz * 2.8 + 4.7);
	float heat = (1.0 - smoothstep(0.16 * width, width, edge)) * (0.50 + 0.50 * ember);
	float grain = noise(wp.xz * 11.0) * 0.65 + noise(wp.xz * 26.0) * 0.35;
	float h = 0.025 * smoothstep(0.02, 0.24, edge) + 0.014 * grain;
	return vec3(grain, h, heat);
}

vec3 vis_at(vec2 t) {
	vec2 ti = floor(t + 0.5);
	if (ti.x < 0.0 || ti.x >= MAP_SIZE.x || ti.y < 0.0 || ti.y >= MAP_SIZE.y) return vec3(0.0);
	return texture(vis_mask, (ti + 0.5) / MAP_SIZE).rgb;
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
	if (surface == SURF_WALL) {
		if (ly >= wall_height * 0.5 - 0.03 && n_base.y > 0.1) {
			// Keep the cut black except for a narrow lip facing known ground.
			vec2 edge = abs(wp.xz - tile_c);
			if (architecture != QUEST || max(edge.x, edge.y) < 0.34) return true;
			vec2 side = sign(wp.xz - tile_c);
			return !(edge.x >= 0.34 && face_visible(tile_c + vec2(side.x, 0.0), wp))
				&& !(edge.y >= 0.34 && face_visible(tile_c + vec2(0.0, side.y), wp));
		}
		vec2 p = (wp.xz - tile_c) + n_base.xz * 0.05;
		vec2 dir = abs(p.x) > abs(p.y) ? vec2(sign(p.x), 0.0) : vec2(0.0, sign(p.y));
		return !face_visible(tile_c + dir, wp);
	}
	if (surface == SURF_ROCK) {
		if (n_base.y > 0.5) return true;
		vec2 dir = abs(n_base.x) > abs(n_base.z) ? vec2(sign(n_base.x), 0.0) : vec2(0.0, sign(n_base.z));
		return !face_visible(tile_c + dir, wp);
	}
	if (surface == SURF_FLOOR) {
		return !face_visible(tile_c, wp);
	}
	if (surface == SURF_CORRIDOR) {
		if (tile_open(tile_c)) return false;
		vec2 d = wp.xz - tile_c;
		vec2 sd = vec2(abs(d.x) > 0.3 ? sign(d.x) : 0.0, abs(d.y) > 0.3 ? sign(d.y) : 0.0);
		if (sd.x != 0.0 && tile_open(tile_c + vec2(sd.x, 0.0))) return false;
		if (sd.y != 0.0 && tile_open(tile_c + vec2(0.0, sd.y))) return false;
		if (sd.x != 0.0 && sd.y != 0.0 && tile_open(tile_c + sd)) return false;
		return ground_field(wp.xz).x < rock_level - 0.1; // where rounded rock pulls back
	}
	if (surface == SURF_DOOR && !is_front_door) {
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

// Continuous world-space distance from p to the front cutaway Tiles' strips (exact for d < 0.5).
float cutaway_dist(vec2 p) {
	vec2 base_t = floor(p);
	float d = 1.0;
	for (int dy = 0; dy <= 1; dy++) {
		for (int dx = 0; dx <= 1; dx++) {
			vec2 q = base_t + vec2(float(dx), float(dy));
			if (is_front_cutaway(q)) {
				float dx_q = max(abs(p.x - q.x) - 0.5, 0.0);
				float dy_q = max(abs(p.y - (q.y - 0.35)) - 0.15, 0.0);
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
	if (surface == SURF_WALL || surface == SURF_ROCK || (surface == SURF_DOOR && !is_front_door)) {
		float h = (surface == SURF_ROCK) ? rock_height : wall_height;
		float n = (noise(wp.xz * 1.8) - 0.5) * 0.14;
		if (architecture == QUEST)
			fade *= 1.0 - 0.5 * smoothstep(h * 0.64 + n, h, wp.y);
		else
			fade *= smoothstep(h - 0.03, h * 0.52 + n, wp.y);
	}
	if (surface == SURF_FLOOR || surface == SURF_CORRIDOR) {
		float d = cutaway_dist(wp.xz);
		if (surface == SURF_CORRIDOR && d < 0.55) d = max(d, rock_wall_dist(wp.xz)); // where rounded rock pulled back
		if (d < 0.55) {
			float n = (noise(wp.xz * 2.4) - 0.5) * 0.14 + (noise(wp.xz * 6.5) - 0.5) * 0.05;
			fade *= smoothstep(0.0, 0.40 + n, d);
		}
	}
	if (surface == SURF_FLOOR || surface == SURF_CORRIDOR || surface == SURF_ROCK || surface == SURF_WATER || surface == SURF_LAVA) {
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
	if (surface == SURF_FLOOR || surface == SURF_CORRIDOR) {
		float near = 0.0;
		if (surface == SURF_CORRIDOR) { // against the rounded rock, not the Tile grid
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
	if (surface == SURF_WALL && !top) {
		float streak = noise(vec2((wp.x + wp.z) * 6.0, wp.y * 0.6));
		float upper = smoothstep(wall_height * 0.45, wall_height, wp.y);
		c *= 1.0 - 0.6 * upper * smoothstep(0.3, 0.75, streak);
		float lower = 1.0 - smoothstep(0.0, 0.35, wp.y);
		c = mix(c, vec3(0.14, 0.12, 0.1), lower * 0.5);
	}
	return c;
}

// World coordinates keep veins, cloud shadow and underwater light continuous
// across rotated pavers. Local coordinates register the inlay to each tile.
vec3 plane_stone(vec2 uv, vec3 wp, vec2 tile, float relief, out vec3 tint) {
	vec2 p = wp.xz;
	vec2 q = abs(p - tile);
	float edge = max(q.x, q.y);
	float seed = hash(tile);
	float grain = noise(uv * 24.0);
	float broad = noise(uv * 1.8);
	float value = 0.79 + 0.22 * seed + 0.18 * grain;
	float h = grain * 0.004;
	if (realm == EARTH) {
		float layer = dot(wp, vec3(0.52, 4.0, -0.25)) + broad * 0.42 + grain * 0.045;
		float bed = abs(fract(layer) - 0.5);
		float quartz = (1.0 - smoothstep(0.01, 0.055, bed)) * smoothstep(0.3, 0.65, grain);
		float groove = 1.0 - smoothstep(0.01, 0.04, abs(edge - 0.365));
		tint = mix(vec3(0.24, 0.083, 0.032), vec3(0.66, 0.37, 0.14), bed + 0.27 * broad);
		tint = mix(tint, vec3(0.95, 0.8, 0.55), quartz);
		value *= 1.0 - 0.42 * groove;
		h += 0.02 * bed - groove * 0.012;
	} else if (realm == AIR) {
		// Silver stringers over a drifting cloud deck.
		vec2 wind = p * vec2(0.38, 0.68) - TIME * vec2(0.09, 0.02);
		float cloud = smoothstep(0.22, 0.86, noise(wind) * 0.7 + noise(wind * 2.8 + TIME * 0.045) * 0.3);
		float span = abs(fract((p.y + 0.5) / 3.0) - 0.5);
		float rail = smoothstep(0.45, 0.48, span);
		// Tapered ribs join the rails at two-tile intervals.
		float arch = abs(fract((p.x + 0.5) * 0.5) - 0.5);
		float rib = 1.0 - smoothstep(0.008, 0.028, abs(span - 0.28 - 0.8 * arch * arch));
		tint = mix(vec3(0.055, 0.19, 0.39), vec3(0.60, 0.82, 0.96), cloud);
		tint = mix(tint, vec3(0.78, 0.89, 1.0), max(rail * 0.75, rib * 0.31));
		h += rail * 0.012 + rib * 0.005;
	} else if (realm == FIRE) {
		// Dry, pale clinker. Only the liquid shader carries incandescent fissures.
		float ash = noise(vec2(p.x + p.y * 0.65, p.y * 6.0 + broad));
		float soot = smoothstep(0.46, 0.84, ash * 0.6 + seed * 0.4);
		tint = mix(vec3(0.40, 0.29, 0.19), vec3(0.083, 0.063, 0.068), soot);
		h += ash * 0.015;
		value *= 0.78 + 0.32 * grain;
	} else if (realm == WATER) {
		float t = TIME * 0.65;
		vec2 ripple = p * 3.8 + sin(p.yx * 2.6 + t);
		float net = abs(sin(ripple.x + t) + cos(ripple.y - t));
		float light = 1.0 - smoothstep(0.0, 0.24, net);
		// Worn quarter circles leave the centre clear for portal and trap markers.
		float arc = abs(length(vec2(0.5) - q) - 0.31);
		float carving = (1.0 - smoothstep(0.012, 0.04, arc)) * smoothstep(0.23, 0.7, broad);
		tint = mix(vec3(0.036, 0.18, 0.21), vec3(0.22, 0.54, 0.47), broad);
		tint += vec3(0.11, 0.23, 0.25) * light + vec3(0.17, 0.15, 0.065) * carving;
		h -= carving * 0.009;
	} else {
		float vein = abs(sin(dot(uv, vec2(1.7, -2.6)) + broad * 3.0 + grain * 0.22));
		float line = surface == SURF_WALL ? abs(wp.y / wall_height - 0.14)
			: abs(edge - 0.43);
		float gilt = 1.0 - smoothstep(0.005, 0.022, line);
		tint = mix(vec3(0.33, 0.31, 0.48), vec3(0.62, 0.61, 0.73), smoothstep(0.01, 0.26, vein));
		tint = mix(tint, vec3(0.98, 0.54, 0.12), gilt);
		h = h * 0.2 + gilt * 0.005;
	}
	return vec3(value * relief, h, grain);
}

void vertex() {
	local_y = VERTEX.y;
	// Mesh UV stores the stone centre, UV2 the side tangent (zero for a top face).
	if (surface == SURF_FLOOR || surface == SURF_WALL) {
		vec2 face = surface == SURF_WALL && dot(UV2, UV2) > 0.5
			? vec2(dot(VERTEX.xz, UV2), VERTEX.y) : VERTEX.xz;
		UV = face - UV;
	}
	wpos = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xyz;
	wnrm = normalize((MODEL_MATRIX * vec4(NORMAL, 0.0)).xyz);
	tile_c = MODEL_MATRIX[3].xz;
	if (bank || pool_surface) {
		vec2 profile = shore_profile(wpos.xz, tile_c);
		bank_depth = min(profile.x, 3.0);
		corridor_weight = profile.y;
		if (bank) {
			bank_coord = VERTEX.xz;
			vec2 stone_uv;
			float face, id;
			bank_stone(bank_coord, stone_uv, face, id);
			float lip = mix(-0.018 + face * 0.023, 0.0, corridor_weight);
			float drop = smoothstep(0.04, 1.45, bank_depth);
			VERTEX.y = lip - 0.205 * drop;
			wpos.y += VERTEX.y;
		}
	}
	if (surface == SURF_ROCK) {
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
	} else if (surface == SURF_WATER && local_y > 0.0) {
		float wave = sin(wpos.x * 3.1 + TIME * 1.8) * cos(wpos.z * 2.7 - TIME * 1.4) * 0.012;
		VERTEX.y += wave;
		wpos.y += wave;
	} else if (surface == SURF_LAVA && local_y > 0.0) {
		float heave = sin(wpos.x * 1.9 + wpos.z * 1.5 + TIME * 0.9) * 0.014;
		VERTEX.y += heave;
		wpos.y += heave;
	}
}

void fragment() {
	float pixel_size = (surface == SURF_CORRIDOR || bank) ? max(length(dFdx(wpos.xz)), length(dFdy(wpos.xz))) : 0.0;
	if (is_hidden(wpos, wnrm, local_y)) {
		ALBEDO = vec3(0.0);
		EMISSION = vec3(0.0);
		SPECULAR = 0.0;
		METALLIC = 0.0;
		ROUGHNESS = 1.0;
	} else {
		vec3 n_world = wnrm;
		if (surface == SURF_ROCK || bank) { // displaced faces: rebuild the normal from the moved geometry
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
		bool pool_water = surface == SURF_WATER && pool_surface;
		float water_fine = 0.5;
		float damp = 0.0;
		vec2 fuv = clamp((wpos.xz + 0.5) / MAP_SIZE, vec2(0.001), vec2(0.999));
		vec2 fog = mix(texture(fog_was, fuv).rg, texture(fog_now, fuv).rg, fog_blend);
		float in_view = smoothstep(0.15, 0.85, fog.r);
		float lit = fog.g;
		bool glass = volcanic && (surface == SURF_WALL || surface == SURF_ROCK);
		float embers = 0.0;
		vec3 plane_tint = vec3(0.0);
		if (architecture != 0) {
			float grain = noise(uv * 22.0) * 0.4 + noise(uv * 5.0) * 0.6;
			if (quest_strata && surface == SURF_WALL)
				grain = noise(vec2(uv.x * 2.0, uv.y * 19.0 + grain * 2.0 + 2.2 * noise(uv * 1.8)));
			else if (quest_strata && surface == SURF_FLOOR) {
				// Packed earth crosses Tile boundaries. A shallow groove still marks the grid.
				vec2 d = abs(wpos.xz - tile_c);
				float groove = smoothstep(0.46, 0.5, max(d.x, d.y));
				grain += 0.85 * (noise(uv * 1.7 + grain) - 0.5) - 0.38 * groove;
			}
			else if ((architecture == WORKSHOP || quest_wood) && surface == SURF_WALL)
				grain = noise(uv * vec2(36.0, 3.0) + grain);
			fhg = vec3(COLOR.g * (0.82 + 0.36 * grain), 0.005 * grain, grain);
		} else if (realm != 0 && !pool_water) {
			float relief = surface == SURF_FLOOR && !bank ? COLOR.g : 1.0;
			fhg = plane_stone(uv, wpos, tile_c, relief, plane_tint);
		} else if (glass) {
			// A narrow sheen on the fracture planes, with streaks of trapped ash.
			float streak = noise(vec2(uv.x * 32.0 + uv.y * 3.0, uv.y * 2.0));
			float facet = dot(n_world, normalize(vec3(-0.65, 0.25, 0.72)));
			fhg = vec3(0.52 + 1.4 * abs(facet) + 0.45 * streak, 0.001 * streak, streak);
		} else if (volcanic) {
			vec2 p = wpos.xz;
			float ash = noise(p * 4.3) * 0.65 + noise(p * 29.0) * 0.35;
			cell_h = hash(tile_c);
			vec2 local = p - tile_c;
			float edge = max(abs(local.x), abs(local.y));
			float seam = smoothstep(0.46, 0.50, edge);
			// Offset the fracture at two scales and let only pockets of coal shine through.
			vec2 fracture = local * 0.46 + vec2(ash - 0.5, noise(p * 8.0) - 0.5) * 0.068;
			crack = crack_mask(fracture, cell_h * 0.38);
			float heat = smoothstep(0.33, 0.69, noise(p * 2.2));
			embers = crack * heat * smoothstep(0.18, 0.72, noise(p * 18.0)) * (1.0 - seam);
			if (surface == SURF_CORRIDOR && terrain_at(tile_c) != {{(int)TerrainKind.Corridor}})
				embers = 0.0;
			fhg = vec3((0.55 + ash) * (1.0 - 0.6 * seam - 0.35 * crack),
				0.011 * ash - 0.014 * seam - 0.01 * crack, ash);
		} else if (bank) {
			vec2 stone_uv;
			float face, id;
			bank_stone(bank_coord, stone_uv, face, id);
			vec4 slab = vec4(face, mix(0.55, 1.0, face), 0.96, id);
			fhg = surf_floor(wpos, stone_uv, slab, crack, mold, cell_h);
			if (corridor_weight > 0.0) {
				float unused_damp;
				vec3 corridor = surf_corridor(wpos.xz, rock_wall_dist(wpos.xz), pixel_size, false, unused_damp);
				fhg = mix(fhg, corridor, corridor_weight);
			}
		} else if (timber) fhg = surf_timber(wpos.xz, cell_h);
		else if (surface == SURF_FLOOR) fhg = surf_floor(wpos, UV, COLOR, crack, mold, cell_h);
		else if (surface == SURF_WALL) fhg = surf_wall(top, wpos, UV, COLOR, crack, mold, cell_h);
		else if (surface == SURF_CORRIDOR) {
			fhg = surf_corridor(wpos.xz, rock_wall_dist(wpos.xz), pixel_size, true, damp);
			// Smooth the underlying grit. Keep the patch fixed and vary its normal over six seconds.
			float detail = 1.0 - smoothstep(0.035, 0.11, pixel_size);
			float phase = dot(wpos.xz, vec2(5.3, 5.9)) + TAU * TIME / 6.0;
			// Carried lights can reach corridors with no permanent light in the fog mask.
			float motion = detail * smoothstep(0.18, 0.85, in_view) * mix(0.35, 1.0, lit);
			fhg.y = mix(fhg.y, 0.0, 0.65 * damp) + 0.0065 * damp * motion * sin(phase);
		} else if (surface == SURF_DOOR) {
			fhg = surf_door(uv, wpos, COLOR, mold);
			iron = COLOR.b;
		}
		else if (surface == SURF_ROCK) fhg = vec3(surf_rock(wpos, n_world), 0.5);
		else if (surface == SURF_WATER && !pool_surface) fhg = surf_water(wpos, water_fine);
		else if (surface == SURF_LAVA) fhg = surf_lava(wpos);
		if (pool_water) {
			if (n_world.y > 0.5) NORMAL = mat3(VIEW_MATRIX) * pool_normal(wpos.xz);
		} else if (surface >= SURF_FLOOR && surface <= SURF_LAVA) { // surfaces with height
			float h = fhg.y;
			vec3 dpdx = dFdx(VERTEX), dpdy = dFdy(VERTEX);
			float hx = dFdx(h), hy = dFdy(h);
			vec3 r1 = cross(dpdy, NORMAL), r2 = cross(NORMAL, dpdx);
			float det = dot(dpdx, r1);
			if (abs(det) > 1e-6) {
				NORMAL = normalize(abs(det) * NORMAL - sign(det) * (hx * r1 + hy * r2));
			}
		}
		if (pool_water) {
			ALBEDO = vec3(0.002, 0.004, 0.006) * mix(remembered_shade, 1.0, in_view);
			ROUGHNESS = 0.17;
			SPECULAR = 0.72 * in_view;
			// A faint reflection of the cool ambient light between torch highlights.
			float grazing = 1.0 - clamp(dot(NORMAL, VIEW), 0.0, 1.0);
			EMISSION = cold_fill * (0.16 + 0.30 * smoothstep(0.10, 0.36, grazing)) * in_view;
			if (realm == WATER)
				EMISSION += vec3(0.005, 0.086, 0.14) * mix(0.24, 1.0, in_view);
		} else if (surface == SURF_WATER) {
			float ripple = fhg.x;
			float caustic = fhg.z;
			float depth_n = noise(wpos.xz * 0.9 + vec2(3.7, 8.1));
			float variation = clamp(ripple * 0.65 + depth_n * 0.25 + caustic * 0.45, 0.0, 1.0);
			vec3 c = base * mix(0.5, 1.35, variation) + vec3(0.12 * caustic);
			ALBEDO = c * mix(remembered_shade, 1.0, in_view);
			ROUGHNESS = mix(0.08, 0.22, 1.0 - water_fine);
			SPECULAR = 0.85;
			EMISSION = c * mix(glow_remembered, glow_in_view, in_view);
			EMISSION += c * cold_fill * lit * mix(remembered_shade, 1.0, in_view);
		} else if (surface == SURF_LAVA) {
			float grain = fhg.x;
			float heat = fhg.z * smoothstep(0.76, 1.28, bank_depth);
			vec3 crust = vec3(0.085, 0.094, 0.10) * (0.50 + 1.10 * grain);
			vec3 magma = mix(vec3(0.50, 0.048, 0.006), vec3(1.0, 0.36, 0.026), smoothstep(0.38, 0.85, heat));
			vec3 c = mix(crust, magma, heat);
			ALBEDO = c * mix(remembered_shade, 1.0, in_view);
			ROUGHNESS = mix(0.90, 0.98, grain);
			SPECULAR = 0.14;
			EMISSION = magma * (1.12 * heat * heat) * mix(0.22, 1.0, in_view);
			EMISSION += crust * mix(glow_remembered, glow_in_view, in_view) * (1.0 - heat);
		} else {
			vec3 tint = (surface == SURF_FLOOR || surface == SURF_WALL) ? stone_tint(base, cell_h) : base;
			if (surface == SURF_CORRIDOR) {
				vec3 stone = dot(base, vec3(0.2126, 0.7152, 0.0722)) * vec3(1.05, 1.08, 1.13);
				tint = mix(tint, stone, fhg.z);
			}
			int role = surface == SURF_FLAT ? (COLOR.r < 0.12 ? 1 : (COLOR.r < 0.5 ? 2 : 0)) : 0;
			if (bank) tint = mix(tint, corridor_tint, corridor_weight);
			if (role == 1) tint = accent;
			else if (role == 2) tint = accent2;
			tint = mix(tint, vec3(dot(base, vec3(0.333))), 0.75 * iron);
			vec3 c = tint * fhg.x;
			c = mix(c, vec3(0.16, 0.23, 0.12) * (0.65 + 0.5 * fhg.z), mold * 0.65);
			if (mine_stone) {
				// Sloping beds run across block boundaries. Break the copper seam into flecks.
				float bed = dot(wpos, vec3(0.31, 1.65, -0.24)) + 0.48 * noise(wpos.xz * 1.7);
				float grain = noise(wpos.xz * 16.0 + wpos.y * vec2(9.0, -13.0));
				float edge = abs(fract(bed + grain * 0.12) - 0.5);
				float ore = (1.0 - smoothstep(0.015, 0.075, edge)) * smoothstep(0.32, 0.68, grain);
				c *= mix(0.72, 1.18, smoothstep(0.0, 0.35, edge));
				c = mix(c, vec3(0.78, 0.31, 0.085) * fhg.x, ore);
			}
			if (architecture == QUEST && surface == SURF_WALL && COLOR.b < 0.75) {
				bool brass = COLOR.b > 0.25;
				c = (brass ? vec3(0.68, 0.35, 0.085) : quest_trim) * fhg.x;
				METALLIC = brass ? 0.48 : 0.04;
			} else if (architecture == FORT && surface == SURF_WALL && COLOR.b < 0.75) {
				c = (COLOR.b < 0.25 ? vec3(0.055, 0.062, 0.075) : vec3(0.54, 0.29, 0.09)) * fhg.x;
				METALLIC = 0.58;
			} else if (architecture == 0) {
				c = realm != 0 ? plane_tint * fhg.x : grime(c, wpos, top);
			}
			c *= 1.0 - 0.20 * damp;
			if (bank) {
				float wet = smoothstep(0.10, 0.95, bank_depth);
				c *= mix(1.0, 0.63 + 0.2 * fhg.z, wet);
				if (terrain_at(tile_c) == {{(int)TerrainKind.Lava}})
					c = mix(c, vec3(0.066, 0.052, 0.05) * (0.65 + 0.7 * fhg.z), wet);
			}
			ALBEDO = c * mix(remembered_shade, 1.0, in_view);
			if (surface == SURF_FLOOR || surface == SURF_WALL) {
				float stone_r = mix(0.58, 0.82, fhg.z);
				ROUGHNESS = mix(0.96, mix(stone_r, 0.94, max(crack, mold * 0.6)), COLOR.r);
				SPECULAR = mix(0.15, 0.45 * (1.0 - 0.5 * crack), COLOR.r);
			} else if (surface == SURF_CORRIDOR) {
				ROUGHNESS = mix(0.9, 0.4, damp);
			} else if (surface == SURF_ROCK) {
				ROUGHNESS = 0.9;
			} else if (surface == SURF_DOOR) {
				METALLIC = 0.65 * iron;
				ROUGHNESS = mix(mix(0.72, 0.88, fhg.z), 0.38, iron);
				SPECULAR = mix(0.35, 0.55, iron);
			} else if (role == 1) {
				METALLIC = accent_metal;
				ROUGHNESS = accent_rough;
				SPECULAR = mix(flat_specular, 0.7, accent_metal);
			} else if (role == 2) {
				METALLIC = accent2_metal;
				ROUGHNESS = accent2_rough;
				SPECULAR = mix(flat_specular, 0.7, accent2_metal);
			} else {
				METALLIC = flat_metal;
				ROUGHNESS = flat_roughness;
				SPECULAR = flat_specular;
			}
			if (realm == ASTRAL || realm == WATER || realm == AIR) ROUGHNESS = 0.32;
			else if (glass) {
				ROUGHNESS = 0.17 + fhg.z * 0.14;
				SPECULAR = 0.76;
			} else if (volcanic) ROUGHNESS = 0.92;
			else if (bank) {
				float wet = terrain_at(tile_c) == {{(int)TerrainKind.Water}} ? smoothstep(0.2, 0.92, bank_depth) : 0.0;
				ROUGHNESS = mix(0.88, 0.32, wet);
			} else if (surface == SURF_FLOOR) ROUGHNESS = mix(ROUGHNESS, 0.32, wet_at(wpos));
			// Rock also has a corridor block underneath it. Brighten only known passage tops, and known ground (issue 07).
			float memory_glow = glow_remembered;
			if (surface == SURF_CORRIDOR && top && terrain_at(tile_c) == {{(int)TerrainKind.Corridor}})
				memory_glow = {{Glsl(CorridorGlowRemembered)}};
			else if (surface == SURF_FLOOR) // room and cave ground: floor, a pool's bank, a pit's rim
				memory_glow = {{Glsl(FloorGlowRemembered)}};
			EMISSION = c * mix(memory_glow, glow_in_view, in_view);
			EMISSION += c * cold_fill * lit * mix(remembered_shade, 1.0, in_view);
			EMISSION *= mix(unlit_glow_scale, 1.0, lit);
			if (glass) {
				float rim = 1.0 - clamp(dot(NORMAL, VIEW), 0.0, 1.0);
				EMISSION += vec3(0.038, 0.033, 0.034) * rim * rim * fhg.x;
			}
			if (architecture == GOTHIC && surface == SURF_FLOOR) {
				// Wisps drift across visible paving only. Keep the seams and unseen tiles dark.
				float mist = smoothstep(0.45, 0.85, noise(wpos.xz * vec2(0.65, 1.8) + vec2(TIME * 0.10, 0.0)));
				EMISSION += vec3(0.019, 0.015, 0.036) * mist * in_view * COLOR.g;
			}
			if (embers > 0.0)
				EMISSION += vec3(1.65, 0.13, 0.012) * embers * mix(0.20, 1.0, in_view);
		}
		float fade = cutaway_fade(wpos);
		ALBEDO *= fade;
		EMISSION *= fade;
		SPECULAR *= fade;
	}
}
""";

    private const string ItemShaderCode = """
shader_type spatial;
// Vertex COLOR roles: see ItemMesh. INSTANCE_CUSTOM: rgb NetHack colour (linear), a 1 in view.
varying flat vec4 icust;
varying vec4 vcol;
varying vec3 lpos;
float hash3(vec3 p) {
	p = fract(p * 0.3183099 + 0.1);
	p *= 17.0;
	return fract(p.x * p.y * p.z * (p.x + p.y + p.z));
}
float vnoise(vec3 p) {
	vec3 i = floor(p);
	vec3 f = fract(p);
	f = f * f * (3.0 - 2.0 * f);
	return mix(mix(mix(hash3(i), hash3(i + vec3(1, 0, 0)), f.x),
			mix(hash3(i + vec3(0, 1, 0)), hash3(i + vec3(1, 1, 0)), f.x), f.y),
		mix(mix(hash3(i + vec3(0, 0, 1)), hash3(i + vec3(1, 0, 1)), f.x),
			mix(hash3(i + vec3(0, 1, 1)), hash3(i + vec3(1, 1, 1)), f.x), f.y), f.z);
}
void vertex() {
	icust = INSTANCE_CUSTOM;
	vcol = COLOR;
	lpos = VERTEX;
}
void fragment() {
	float seen = icust.a;
	float vis = mix(0.45, 1.0, seen);
	float ndv = clamp(dot(normalize(NORMAL), normalize(VIEW)), 0.0, 1.0);
	float fres = pow(1.0 - ndv, 3.0);
	float b = vcol.b;
	if (b > 0.15 && b < 0.32) {
		vec3 t = icust.rgb;
		if (vcol.r > 0.5) {
			// liquid seen through glass: glows from within, brightest through the middle
			vec3 liq = t * vcol.g;
			ALBEDO = liq * 0.45 * vis;
			ROUGHNESS = 0.06;
			SPECULAR = 0.9;
			EMISSION = liq * mix(0.12, 0.75, ndv * ndv) * vis + vec3(0.85, 0.92, 1.0) * fres * 0.35 * vis;
		} else {
			// empty clear glass: dark body, bright rim
			ALBEDO = (vec3(0.07, 0.09, 0.10) + t * 0.04) * vis;
			ROUGHNESS = 0.03;
			SPECULAR = 1.0;
			EMISSION = (vec3(0.70, 0.82, 0.90) * fres * 0.6 + t * 0.05) * vis;
		}
	} else {
	vec3 cork = vec3(0.44, 0.27, 0.14);
	vec3 wax = vec3(0.62, 0.07, 0.06);
	vec3 paper = vec3(0.90, 0.82, 0.62);
	vec3 steel = vec3(0.78, 0.80, 0.85);
	vec3 neutral = b < 0.15 ? cork : (b < 0.44 ? wax : (b < 0.75 ? paper : steel));
	float grain = vnoise(lpos * 38.0) * 0.6 + vnoise(lpos * 95.0) * 0.4;
	if (b < 0.15) neutral *= 0.82 + 0.3 * vnoise(vec3(lpos.x * 30.0, lpos.y * 160.0, lpos.z * 30.0));
	else if (b < 0.75 && b >= 0.44) neutral *= 0.86 + 0.2 * grain; // parchment mottling
	vec3 base = mix(neutral, icust.rgb, vcol.r) * vcol.g;
	ALBEDO = base * vis;
	METALLIC = vcol.a * 0.72;
	ROUGHNESS = mix(0.78, 0.16, vcol.a) + (grain - 0.5) * 0.1;
	SPECULAR = mix(0.35, 0.85, vcol.a);
	EMISSION = base * mix(0.10, 0.22, seen) + base * fres * 0.35 * vis;
	}
}
""";

    private const string ItemOrbShaderCode = """
shader_type spatial;
render_mode unshaded, blend_add, depth_draw_never, cull_disabled, shadows_disabled;
// A soft pool of the item's colour on the floor under it, slowly breathing.
varying flat vec4 icust;
varying flat float phase;
void vertex() {
	icust = INSTANCE_CUSTOM;
	vec3 w = (MODEL_MATRIX * vec4(0.0, 0.0, 0.0, 1.0)).xyz;
	phase = w.x * 1.7 + w.z * 2.3;
}
void fragment() {
	float r = length(UV - 0.5) * 2.0;
	float pool = pow(clamp(1.0 - r, 0.0, 1.0), 2.2);
	float pulse = 0.85 + 0.15 * sin(TIME * 1.6 + phase);
	float seen = icust.a;
	ALBEDO = mix(vec3(1.0), icust.rgb, 0.7);
	ALPHA = pool * 0.30 * pulse * mix(0.35, 1.0, seen);
}
""";

    /// <summary>Stairs arrows lean back to face the follow camera, so they read at its steep angle.</summary>
    private static readonly Basis ArrowFacing = new(Vector3.Right, -1.0f);

    private static readonly string ArrowShaderCode = """
shader_type spatial;
render_mode shadows_disabled;
// Stairs marker: a red arrow that sways and bobs; dim where the stairs are only remembered.
""" + FxCommonCode + """
void vertex() {
	vec3 o = (MODEL_MATRIX * vec4(0.0, 0.0, 0.0, 1.0)).xyz;
	float ph = o.x * 1.3 + o.z * 0.7;
	float a = sin(TIME * 1.3 + ph) * 0.35;
	mat2 r = mat2(vec2(cos(a), -sin(a)), vec2(sin(a), cos(a)));
	VERTEX.xz = r * VERTEX.xz;
	NORMAL.xz = r * NORMAL.xz;
	VERTEX += (inverse(mat3(MODEL_MATRIX)) * vec3(0.0, 1.0, 0.0)) * sin(TIME * 2.0 + ph) * 0.035; // world-up bob
	vis = fx_vis(o);
}
void fragment() {
	vec3 red = vec3(0.78, 0.025, 0.02) * COLOR.g;
	ALBEDO = red * mix(0.35, 1.0, vis);
	ROUGHNESS = 0.3;
	SPECULAR = 0.6;
	EMISSION = red * mix(0.15, 0.7, vis);
}
""";

    /// <summary>Shared by the falling-water, flame and stairs-arrow materials: the constants, value noise and the fog
    /// visibility. It starts on a line of its own: the source it is appended to may end in a comment. A property, not a
    /// field: <see cref="ArrowShaderCode"/>, above it, reads it while the class initialises.</summary>
    private static string FxCommonCode => "\n" + $$"""
{{GlslConstants}}
global uniform sampler2D fog_now;
global uniform sampler2D fog_was;
global uniform float fog_blend;
varying float vis;
{{NoiseCode}}
float fx_vis(vec3 o) {
	vec2 fuv = clamp((o.xz + 0.5) / MAP_SIZE, vec2(0.001), vec2(0.999));
	vec2 fog = mix(textureLod(fog_was, fuv, 0.0).rg, textureLod(fog_now, fuv, 0.0).rg, fog_blend);
	return smoothstep(0.15, 0.85, fog.r);
}
""";

    /// <summary>
    /// Falling water (EnvMesh.FountainStream/SinkStream): additive strands that run down the
    /// sheet. COLOR.g is 0 where the water leaves and 1 where it lands; COLOR.r tells sheets apart.
    /// </summary>
    private static readonly string StreamShaderCode = """
shader_type spatial;
render_mode blend_add, depth_draw_never, cull_disabled, shadows_disabled;
""" + FxCommonCode + """
varying vec3 lp;
void vertex() {
	lp = VERTEX;
	vis = fx_vis((MODEL_MATRIX * vec4(0.0, 0.0, 0.0, 1.0)).xyz);
}
void fragment() {
	float t = COLOR.g;
	float ang = atan(lp.z, lp.x) / 6.2831853 + 0.5;
	float flow = t * 4.0 - TIME * 1.9;
	float strands = noise(vec2(ang * 38.0 + COLOR.r * 17.0, flow));
	float fine = noise(vec2(ang * 95.0, flow * 2.6 + 3.0));
	float a = 0.03 + 0.6 * smoothstep(0.55, 0.9, strands) + 0.3 * smoothstep(0.72, 0.97, fine) * strands;
	if (COLOR.r > 0.2) a = 0.45 + 0.5 * noise(vec2(COLOR.r * 40.0, flow * 1.6)); // thin jets and trickles: solid, pulsing
	a *= smoothstep(0.0, 0.06, t) * (1.0 - smoothstep(0.82, 1.0, t) * 0.6);
	float ndv = abs(dot(normalize(NORMAL), normalize(VIEW)));
	a *= 0.55 + 0.45 * (1.0 - ndv); // thicker-looking at the sheet's edges
	float brightness = mix(0.25, 0.85, smoothstep(0.55, 0.95, strands * 0.6 + fine * 0.5));
	ALBEDO = vec3(brightness * mix(0.25, 1.0, vis));
	ROUGHNESS = 0.15;
	ALPHA = clamp(a, 0.0, 1.0) * 0.6;
}
""";

    /// <summary>Candle flames (EnvMesh.AltarFlames): additive, flickering teardrops.</summary>
    private static readonly string FlameShaderCode = """
shader_type spatial;
render_mode unshaded, blend_add, depth_draw_never, cull_disabled, shadows_disabled;
""" + FxCommonCode + """
varying float flick;
void vertex() {
	vec3 o = (MODEL_MATRIX * vec4(0.0, 0.0, 0.0, 1.0)).xyz;
	vis = fx_vis(o);
	float ph = COLOR.r * 6.2831853 + o.x * 1.7 + o.z * 2.3;
	float t = COLOR.g;
	flick = 0.82 + 0.18 * sin(TIME * 13.0 + ph) * sin(TIME * 7.3 + ph * 1.7);
	VERTEX.x += t * t * 0.012 * sin(TIME * 5.1 + ph);
	VERTEX.z += t * t * 0.008 * sin(TIME * 6.7 + ph * 1.3);
	VERTEX.y += t * 0.012 * (flick - 0.9);
}
void fragment() {
	float t = COLOR.g;
	float ndv = abs(dot(normalize(NORMAL), normalize(VIEW)));
	float core = pow(ndv, 1.5) * (1.0 - t * 0.7);
	vec3 c = mix(vec3(1.0, 0.32, 0.05), vec3(1.0, 0.85, 0.45), core);
	c = mix(c, vec3(0.25, 0.35, 1.0), (1.0 - smoothstep(0.0, 0.18, t)) * 0.5); // blue at the wick
	ALBEDO = c * 2.2 * flick * mix(0.2, 1.0, vis);
	ALPHA = clamp(ndv * 1.4, 0.0, 1.0) * (1.0 - smoothstep(0.75, 1.0, t) * 0.5);
}
""";

    private const string LanternShaderCode = """
shader_type spatial;
render_mode unshaded, blend_add, depth_draw_never, shadows_disabled;
instance uniform float flicker_motion = 0.0;
instance uniform float discovery_fade = 0.0;

void fragment() {
	float core = 1.0 - smoothstep(0.0, 0.58, abs(UV.y - 0.5));
	ALBEDO = mix(vec3(1.0, 0.38, 0.055), vec3(1.0, 0.88, 0.42), core) * (2.4 + 0.18 * flicker_motion);
	ALPHA = discovery_fade;
}
""";

    private const string TorchFlameShaderCode = """
shader_type spatial;
render_mode unshaded, blend_add, depth_draw_never, shadows_disabled;

instance uniform float flicker_motion = 0.0;
instance uniform float discovery_fade = 0.0;

void vertex() {
	float h = COLOR.g;
	VERTEX.x += h * h * 0.03 * flicker_motion;
	VERTEX.y *= 1.0 + 0.15 * flicker_motion;
}

void fragment() {
	float h = COLOR.g;
	float facing = max(dot(normalize(NORMAL), normalize(VIEW)), 0.0);
	float core = pow(facing, 1.5) * (1.0 - smoothstep(0.25, 0.76, h));
	ALBEDO = mix(vec3(1.0, 0.34, 0.045), vec3(1.0, 0.9, 0.55), core) * 1.75;
	ALPHA = clamp(facing * 1.5, 0.0, 1.0) * (1.0 - 0.55 * smoothstep(0.6, 1.0, h)) * discovery_fade;
}
""";

    private enum LightKind { Source, Torch, Candle }

    /// <summary>Which light this is from one Snapshot to the next: its kind, its Tile and (a torch) the way it faces.</summary>
    private readonly record struct LightKey(LightKind Kind, TilePos Tile, TilePos Facing);

    private struct LightState
    {
        public LightKey Key;
        public Color BaseColor;
        public float BaseEnergy;
        public float Phase;
        public float Up;
        public MeshInstance3D? Flame;
        public bool AffectsHero;
    }

    private readonly record struct ItemSpot(int X, int Y, int ColorIdx, bool Seen);

    private bool _animateMovement = true;
    public bool AnimateMovement
    {
        get => _animateMovement;
        set
        {
            _animateMovement = value;
            if (!value && _heroTween != null)
            {
                StopHeroTween();
                if (_hero != null)
                    _hero.Position = StandAt(_heroTile);
                PlayAnim(_heroAnim, "idle");
            }
        }
    }

    public CombatFx Fx { get; private set; } = null!;

    public Dictionary<string, BlockLayer> Blocks { get; } = new();
    public List<Label3D> Cards { get; } = new();

    /// <summary>When set (agent testers), every glyph drawn as a Card is counted here, with its Snapshot's depth and turn: a missing model.</summary>
    public NetHack3D.Core.Testers.LetterCardTally? CardTally { get; set; }

    public Dictionary<string, PackedScene?> ModelScenes { get; } = new();
    public NodePool Models { get; } = new();
    private readonly NodePool _corpses = new(HideCorpse);
    /// <summary>For tests: the statues drawn, per model id.</summary>
    public NodePool Statues { get; } = new();
    public Dictionary<Vector2I, Node3D> Dying { get; } = new();
    public Dictionary<string, MultiMeshInstance3D> Items { get; } = new();
    public MultiMeshInstance3D ItemOrbs { get; private set; } = null!;
    public List<OmniLight3D> Lights { get; } = new();
    public List<Node3D> Torches { get; } = new();
    public GpuParticles3D AmbientDust { get; private set; } = null!;
    public Node3D Hero => _hero;
    public Node3D HeroBody => _heroBody;
    public AnimationPlayer? HeroAnim => _heroAnim;
    public Vector2I HeroTile => _heroTile;
    public float FogBlend => _fogBlend;
    public byte[] KnownTerrain => _memory.Known;
    public float GetLightBaseEnergy(int index) => _lightStates[index].BaseEnergy;
    public float GetLightUp(int index) => _lightStates[index].Up;

    /// <summary>For tests: what a block's material tells the block shader; null for a block with its own shader (stairs
    /// arrows, the fx_ streams and flames).</summary>
    public BlockLook? BlockLookOf(string block)
    {
        if (Blocks[block].Material is not ShaderMaterial m || m.Shader != _blockShader)
            return null;
        return new BlockLook(m.GetShaderParameter(SurfaceParameter).AsInt32(), m.GetShaderParameter(GlowInViewParameter).AsSingle(),
            m.GetShaderParameter(GlowRememberedParameter).AsSingle(), m.GetShaderParameter(RememberedShadeParameter).AsSingle(),
            m.GetShaderParameter(ColdFillParameter).AsVector3());
    }

    /// <summary>A block material's surface kind (<see cref="SurfFloor"/>…) and fog look, as <see cref="BlockLookOf"/> reads it.</summary>
    public readonly record struct BlockLook(int Surface, float GlowInView, float GlowRemembered, float RememberedShade, Vector3 ColdFill);

    /// <summary>The flame mesh of wall torch <paramref name="torch"/>.</summary>
    public MeshInstance3D TorchFlame(int torch) => Torches[torch].GetNode<MeshInstance3D>("Flame");

    /// <summary>For tests: how far wall torch <paramref name="torch"/>'s flame has faded in since it was discovered, 0..1.</summary>
    public float TorchFlameFade(int torch) => TorchFlame(torch).GetInstanceShaderParameter(TorchFadeParameter).AsSingle();

    /// <summary>For tests: the flicker phase wall torch <paramref name="torch"/>'s flame and light share this frame.</summary>
    public float TorchFlameMotion(int torch) => TorchFlame(torch).GetInstanceShaderParameter(TorchMotionParameter).AsSingle();

    /// <summary>For tests: whether wall torch <paramref name="torch"/>'s embers are emitting.</summary>
    public bool TorchEmbersOn(int torch) => _torchEmbers[torch].Emitting;

    /// <summary>For tests: the light of wall torch <paramref name="torch"/> (after the light sources' lights).</summary>
    public OmniLight3D TorchLight(int torch) => Lights[_firstTorchLight + torch];

    /// <summary>For tests: the energy of the fill light the hero carries.</summary>
    public float HeroFillEnergy() => _heroLight.LightEnergy;

    /// <summary>For tests: every pool mist volume made so far, shown or hidden, in the order they were made.</summary>
    public IReadOnlyList<FogVolume> MistVolumes() => _poolMist.Volumes;

    /// <summary>For tests: every unseen-creature mist quad made so far, shown or hidden.</summary>
    public IEnumerable<MeshInstance3D> UnseenMists() => _unseenMist.Quads;

    /// <summary>For tests: the flare of the unseen-creature mist on <paramref name="tile"/>, or null if none is shown there.</summary>
    public float? UnseenMistFlare(TilePos tile) => _unseenMist.FlareAt(tile);

    /// <summary>For tests: dash and vanish trails still on screen.</summary>
    public int TrailCount()
    {
        int n = 0;
        foreach (var c in GetChildren())
            if (c is MeshInstance3D { MaterialOverride: ShaderMaterial sm } && sm.Shader == DashTrail.GetShader())
                n++;
        return n;
    }

    /// <summary>For tests: the text of every Card on screen.</summary>
    public List<string> CardsShown()
    {
        var shown = new List<string>();
        foreach (var c in Cards)
            if (c.Visible)
                shown.Add(c.Text);
        return shown;
    }

    private Shader? _blockShader;
    private ImageTexture? _softDotTex;
    private ParticleProcessMaterial? _emberProcessMat;
    private QuadMesh? _emberMesh;
    private ArrayMesh? _torchFlameMesh;
    private ShaderMaterial? _torchFlameMaterial;
    private readonly List<GpuParticles3D> _torchEmbers = new();
    private readonly List<LightState> _lightStates = new();
    private int _firstTorchLight;
    private double _time;
    private Node3D _hero = null!;
    private OmniLight3D _heroLight = null!;
    private PoolMist _poolMist = null!;
    private UnseenMist _unseenMist = null!;
    private Node3D _heroBody = null!;
    private PackedScene? _heroScene;
    private AnimationPlayer? _heroAnim;
    private Vector2I _heroTile = new(-1, -1);
    private Tween? _heroTween;
    private readonly Dictionary<LightKey, float> _previousLightFade = new();
    private ImageTexture? _fogNow;
    private ImageTexture? _fogWas;
    private Image? _fogImg;
    private float _fogBlend = 1.0f;
    private ImageTexture? _visMask;
    private readonly LevelMemory _memory = new(); // each Level's known terrain, features and traps
    private byte[] _flags = Array.Empty<byte>(); // the last Snapshot's tile flags
    private bool _sameLevel;
    private readonly Dictionary<Vector2I, Node3D> _tileModels = new();
    private readonly HashSet<Vector2I> _corpseTiles = new();
    private int _lastHp = -1;

    // Reusable per-apply scratch collections
    private readonly Dictionary<string, List<Transform3D>> _blockTransforms = new();
    private readonly List<(TilePos Tile, int Mon)> _dyingTiles = new(); // scratch for DyingTile: each model's Tile and monster
    private readonly Dictionary<string, List<ItemSpot>> _itemSpots = new();
    private readonly List<ItemSpot> _orbSpots = new();
    private readonly HashSet<Vector2I> _killedTiles = new();

    public override void _Ready()
    {
        _poolMist = new PoolMist(this);
        _unseenMist = new UnseenMist(this);
        Fx =new CombatFx { Name = "CombatFx" };
        AddChild(Fx);

        AddBlock("wall", WallMesh.Build(WallH, WallCourses), WallColor, WallH / 2.0f, SurfWall);
        AddBlock("front_wall", WallMesh.Build(FrontWallH, 1), WallColor, FrontWallH / 2.0f, SurfWall);
        ((ShaderMaterial)Blocks["front_wall"].Material).SetShaderParameter("wall_height", FrontWallH);
        AddBlock("floor", EnvMesh.Floor(), FloorColor, -0.05f, SurfFloor);
        for (int i = 0; i < DebrisMeshes.Length; i++)
        {
            bool slab = i >= StoneVariants;
            var tint = slab ? new Color(0.47f, 0.44f, 0.39f) : new Color(0.35f, 0.33f, 0.30f);
            AddBlock(DebrisMeshes[i], EnvMesh.FloorFragment(i, slab), tint, 0);
            var material = (ShaderMaterial)Blocks[DebrisMeshes[i]].Material;
            material.SetShaderParameter(UnlitGlowScaleParameter, UnlitGlowScale);
        }
        AddBlock("corridor", MakeBox(new Vector3(1, 0.08f, 1)), CorridorColor, -0.04f, SurfCorridor);
        AddBlock("rock", MakeBox(new Vector3(1, WallH, 1), new Vector3I(5, 2, 5)), RockColor, WallH / 2.0f, SurfRock);
        AddBlock("front_rock", MakeBox(new Vector3(1, FrontWallH, 1), new Vector3I(5, 1, 5)), RockColor, FrontWallH / 2.0f, SurfRock);
        ((ShaderMaterial)Blocks["front_rock"].Material).SetShaderParameter("rock_top_wobble", 0.03f);
        ((ShaderMaterial)Blocks["rock"].Material).SetShaderParameter("rock_height", WallH);
        ((ShaderMaterial)Blocks["front_rock"].Material).SetShaderParameter("rock_height", FrontWallH);
        AddBlock("door", EnvMesh.Door(DoorH, 2), DoorColor, DoorH / 2.0f, SurfDoor);
        AddBlock("front_door", EnvMesh.Door(FrontDoorH, 1), DoorColor, FrontDoorH / 2.0f, SurfDoor);
        ((ShaderMaterial)Blocks["front_door"].Material).SetShaderParameter("is_front_door", true);
        AddBlock("stairs_up", EnvMesh.StairsUp(), new Color(0.6f, 0.57f, 0.52f), -EnvMesh.StairsBase);
        AddBlock("stairs_down", EnvMesh.StairsDown(), new Color(0.56f, 0.53f, 0.49f), 0.01f);
        AddBlock("pit_rim", EnvMesh.PitRim(), FloorColor, -0.05f, SurfFloor);
        AddBlock("pit", EnvMesh.Pit(), new Color(0.44f, 0.35f, 0.26f), 0.0f); // earth
        AddBlock(TrapBlocks[TrapKind.RollingBoulder], EnvMesh.PressurePlate(), TrapStoneColor, 0.0f);
        AddBlock(TrapBlocks[TrapKind.SleepingGas], EnvMesh.GasVent(), TrapStoneColor, 0.0f);
        ((ShaderMaterial)Blocks["pit"].Material).SetShaderParameter(UnlitGlowScaleParameter, UnlitGlowScale);
        foreach (var trap in TrapBlocks.Values)
        {
            ((ShaderMaterial)Blocks[trap].Material).SetShaderParameter(UnlitGlowScaleParameter, UnlitGlowScale);
            SetAccent(trap, new Color(0.26f, 0.25f, 0.24f), 0.7f, 0.5f, Colors.Black, 0.0f, 0.9f); // iron
        }
        AddBlock("feature", EnvMesh.Altar(), new Color(0.66f, 0.64f, 0.62f), -EnvMesh.FeatureBase); // altar, and any unknown feature
        SetAccent("feature", new Color(0.42f, 0.05f, 0.07f), 0.0f, 0.9f, new Color(0.86f, 0.80f, 0.64f), 0.0f, 0.55f); // cloth, wax
        AddBlock("fountain", EnvMesh.Fountain(), new Color(0.56f, 0.57f, 0.60f), -EnvMesh.FeatureBase);
        AddBlock("fountain_water", EnvMesh.FountainWater(), WaterColor, 0.0f, SurfWater);
        SetWaterRings("fountain_water", 1.0f, Vector2.Zero, EnvMesh.FountainSpoutLanding); // where the spouts land
        AddBlock("throne", EnvMesh.Throne(), new Color(0.78f, 0.58f, 0.22f), -EnvMesh.FeatureBase);
        SetAccent("throne", new Color(0.45f, 0.04f, 0.06f), 0.0f, 0.85f, new Color(0.42f, 0.41f, 0.40f), 0.0f, 0.9f); // velvet, dais
        AddBlock("sink", EnvMesh.Sink(), new Color(0.62f, 0.64f, 0.66f), -EnvMesh.FeatureBase);
        SetAccent("sink", new Color(0.72f, 0.55f, 0.30f), 0.85f, 0.32f, new Color(0.1f, 0.1f, 0.1f), 0.0f, 0.9f); // brass tap
        AddBlock("sink_water", EnvMesh.SinkWater(), WaterColor, 0.0f, SurfWater);
        SetWaterRings("sink_water", 1.0f, new Vector2(EnvMesh.SinkNozzle.X, EnvMesh.SinkNozzle.Z), 0.0f);
        AddBlock("grave", EnvMesh.Grave(), new Color(0.52f, 0.52f, 0.50f), -EnvMesh.FeatureBase);
        SetAccent("grave", new Color(0.40f, 0.31f, 0.22f), 0.0f, 0.95f, new Color(0.30f, 0.44f, 0.16f), 0.0f, 0.85f); // earth, grass
        var stream = new Shader { Code = StreamShaderCode }; // the fountain's and the sink's: one compile
        AddFxBlock("fx_fountain_stream", EnvMesh.FountainStream(), stream, 0.0f);
        AddFxBlock("fx_sink_stream", EnvMesh.SinkStream(), stream, 0.0f);
        AddFxBlock("fx_altar_flame", EnvMesh.AltarFlames(), new Shader { Code = FlameShaderCode }, -EnvMesh.FeatureBase);
        var arrowMat = new ShaderMaterial { Shader = new Shader { Code = ArrowShaderCode } };
        AddBlock("arrow_up", EnvMesh.Arrow(), Colors.White, 1.08f, material: arrowMat);
        AddBlock("arrow_down", EnvMesh.Arrow(), Colors.White, 0.42f, material: arrowMat);
        foreach (var k in new[] { "arrow_up", "arrow_down" })
            Blocks[k].CastShadow = GeometryInstance3D.ShadowCastingSetting.Off;
        AddBlock("tree", MakeCylinder(0.3f, 1.4f), new Color(0.15f, 0.45f, 0.15f), 0.7f);
        AddBlock("bars", EnvMesh.Bars(WallH), new Color(0.4f, 0.4f, 0.45f), WallH / 2.0f);
        AddBlock("bank", new PlaneMesh { Size = Vector2.One, SubdivideWidth = 15, SubdivideDepth = 15 },
            FloorColor, 0, SurfFloor);
        var bank = (ShaderMaterial)Blocks["bank"].Material;
        bank.SetShaderParameter("bank", true);
        bank.SetShaderParameter("floor_split", EnvMesh.FloorSplit);
        bank.SetShaderParameter("corridor_tint", CorridorColor);
        AddBlock("water", MakeBox(new Vector3(1, WaterThickness, 1), new Vector3I(4, 0, 4)),
            WaterColor, WaterCenterY, SurfWater);
        AddBlock("lava", MakeBox(new Vector3(1, WaterThickness, 1), new Vector3I(4, 0, 4)), new Color(0.9f, 0.3f, 0.05f), WaterCenterY, SurfLava);
        foreach (var liquid in new[] { "water", "lava" })
            ((ShaderMaterial)Blocks[liquid].Material).SetShaderParameter("pool_surface", true);

        foreach (var kv in FlatFinish)
        {
            var mat = (ShaderMaterial)Blocks[kv.Key].Material;
            mat.SetShaderParameter("flat_roughness", kv.Value.X);
            mat.SetShaderParameter("flat_specular", kv.Value.Y);
        }
        ((ShaderMaterial)Blocks["throne"].Material).SetShaderParameter("flat_metal", 0.75f); // gilt
        InitItems();

        _hero = new Node3D { Visible = false };
        AddChild(_hero);
        DebugA4f2($"hero exists={ResourceLoader.Exists(HeroModel)} dog='{NetHackBridgeClient.MonsterName(16)}'");
        if (ResourceLoader.Exists(HeroModel))
        {
            _heroScene = GD.Load<PackedScene>(HeroModel);
            _heroBody = _heroScene.Instantiate<Node3D>();
            _heroAnim = FindAnim(_heroBody);
            PlayAnim(_heroAnim, "idle");
        }
        else
        {
            var mi = new MeshInstance3D
            {
                Mesh = new CapsuleMesh { Radius = 0.25f, Height = 1.1f },
                MaterialOverride = MakeMaterial(new Color(0.85f, 0.85f, 0.95f)),
                Position = new Vector3(0, 0.55f, 0),
            };
            _heroBody = mi;
        }
        CombatFx.ApplyRim(_heroBody, isHero: true);
        _hero.AddChild(_heroBody);

        _heroLight = new OmniLight3D
        {
            LightColor = HeroLightColor,
            LightEnergy = HeroLightEnergy,
            LightVolumetricFogEnergy = HeroLightVolumetricEnergy,
            OmniRange = HeroLightRange,
            OmniAttenuation = 1.0f,
            ShadowEnabled = false,
            Position = new Vector3(0, HeroLightY, HeroLightTowardCamera),
        };
        _hero.AddChild(_heroLight);

        AmbientDust = BuildAmbientDust();
        _hero.AddChild(AmbientDust);
    }

    /// <summary>Where Tile (x, y) is centred in the world: (x, 0, y), one unit per Tile.</summary>
    public static Vector3 TileCentre(int x, int y) => new(x, 0, y);

    /// <inheritdoc cref="TileCentre(int,int)"/>
    public static Vector3 TileCentre(Vector2I t) => TileCentre(t.X, t.Y);

    /// <inheritdoc cref="TileCentre(int,int)"/>
    public static Vector3 TileCentre(TilePos t) => TileCentre(t.X, t.Y);

    /// <summary>The Tile whose centre is nearest world point <paramref name="p"/> (the inverse of <see cref="TileCentre(int,int)"/>); may be off the map.</summary>
    public static TilePos TileOf(Vector3 p) => new(Mathf.RoundToInt(p.X), Mathf.RoundToInt(p.Z));

    public Vector3 HeroPosition() => TileCentre(_heroTile);

    /// <summary>
    /// How far a creature down in a pit stands below the floor (head and shoulders show above the rim), and how far an
    /// object in a pit lies; public for tests.
    /// </summary>
    public const float PitSink = 0.42f;
    private static readonly Vector3 PitDrop = Vector3.Down * PitSink;

    /// <summary>
    /// Where a creature on Tile <paramref name="t"/> stands: its centre, or down in the pit there while the Core has it
    /// in the pit (<see cref="TileFlags.InPit"/>: not one flying over it, nor one that has climbed out).
    /// </summary>
    private Vector3 StandAt(Vector2I t)
    {
        var p = new TilePos(t.X, t.Y);
        bool inPit = p.InBounds && p.Index < _flags.Length && MapConstants.InPit(_flags, p.Index);
        return TileCentre(t) + (inPit ? PitDrop : Vector3.Zero);
    }

    /// <summary>Where an object on Tile (<paramref name="x"/>, <paramref name="y"/>) lies: its centre, or down in the pit there.</summary>
    private Vector3 GroundAt(int x, int y) => TileCentre(x, y) + (PitAt(x, y) ? PitDrop : Vector3.Zero);

    /// <summary>The Hero knows of a pit on Tile (<paramref name="x"/>, <paramref name="y"/>).</summary>
    private bool PitAt(int x, int y) => _memory.Known.Length > 0 && MapConstants.TerrainAt(_memory.Known, x, y) == TerrainKind.Pit;

    /// <summary>Turns a model to face <paramref name="target"/> level, whatever their heights (one may stand in a pit).</summary>
    private static void FaceLevel(Node3D model, Vector3 target)
    {
        var at = model.GlobalPosition;
        target.Y = at.Y;
        if (at.DistanceSquaredTo(target) > FacingMin)
            model.LookAt(target, Vector3.Up, true);
    }

    /// <summary>The distance from <paramref name="a"/> to <paramref name="b"/> across the floor, heights aside.</summary>
    private static float Across(Vector3 a, Vector3 b) => new Vector2(a.X - b.X, a.Z - b.Z).Length();

    public Vector3 HeroDrawnPosition() => _hero.Position;

    /// <summary>The Tile under a screen point, on the ground plane; null off the map.</summary>
    public TilePos? TileAt(Camera3D cam, Vector2 screen)
    {
        var o = cam.ProjectRayOrigin(screen);
        var d = cam.ProjectRayNormal(screen);
        if (Mathf.Abs(d.Y) < 0.0001f)
            return null;
        var t = TileOf(o + d * (-o.Y / d.Y));
        return t.InBounds ? t : null;
    }

    /// <summary>Stops the Hero's walk tween, if one runs; the Hero stays where it got to.</summary>
    private void StopHeroTween()
    {
        if (_heroTween != null && IsInstanceValid(_heroTween))
            _heroTween.Kill();
        _heroTween = null;
    }

    public void Apply(Snapshot s, float stepTime = HeroStep)
    {
        var flags = s.Flags;
        _flags = flags;
        _heroTile = new Vector2I(s.Hero.X, s.Hero.Y);
        bool changed = _memory.Note(s);
        _sameLevel = !changed;
        var known = _memory.Known;

        var events = s.Events;
        if (changed)
        {
            ApplyBranchLook(s.Dnum, s.Depth, s.QuestRole);
            ForgetEffects();
            _poolMist.Clear();
        }
        else
        {
            TakeDying(events, s.Monsters);
        }

        BuildBlocks(known, flags);
        _poolMist.Rebuild(known, flags, WaterCenterY + WaterThickness / 2f);
        ApplyFog(known, flags, changed);
        BuildCards(s, events);
        BuildLights(known, flags, s.Lights);
        PlaceHero(changed, stepTime);
        if (changed)
            _heroLight.LightEnergy = HeroLightEnergy;

        if (_sameLevel)
            PlayVanishes(s.Vanishes);

        Fx.Play(events, this);
        ShowHpDrop(s);
    }

    private void ShowHpDrop(Snapshot s)
    {
        int hp = s.Hp;
        if (_sameLevel && _lastHp >= 0 && hp < _lastHp)
        {
            int lostHp = _lastHp - hp;
            Fx.Word(HeroPosition(), $"-{lostHp}", HpDropColor);
            Fx.FlashBloodMist((float)lostHp / Mathf.Max(1, s.HpMax));
        }
        _lastHp = hp;
    }

    public void CollapseHero()
    {
        StopHeroTween();
        var tw = _heroBody.CreateTween();
        tw.TweenProperty(_heroBody, "rotation:z", Mathf.Pi / 2.0f, CombatFx.FallTime)
            .SetEase(Tween.EaseType.In)
            .SetTrans(Tween.TransitionType.Quad);
    }

    private void PlayVanishes(IReadOnlyList<MonsterVanish> vanishes)
    {
        foreach (var v in vanishes)
        {
            var from = new Vector3(v.FromX, 0, v.FromY);
            var delta = new Vector3(v.X - v.FromX, 0, v.Y - v.FromY);
            float dist = delta.Length();
            if (dist < 0.05f || dist > DashMaxDist)
                continue;
            var tip = from + delta * (Mathf.Min(dist, VanishTrailLen) / dist);
            DashTrail.Spawn(this, from, tip, VanishTrailColor);
            if (v.Mon >= 0)
            {
                string id = SpeciesId(v.Mon);
                if (ModelScenes.TryGetValue(id, out var scene) && scene != null)
                    Fx.SpawnDissolveEcho(scene, from, delta, VanishTrailColor);
            }
        }
    }

    public Node3D? ModelAt(Vector2I tile)
    {
        if (tile == _heroTile)
            return _hero;
        if (_tileModels.TryGetValue(tile, out var m))
            return m;
        return Dying.TryGetValue(tile, out var d) ? d : null;
    }

    public Node3D BodyOf(Node3D model) => model == _hero ? _heroBody : CombatFx.RigOf(model);

    public bool CorpseFollows(Vector2I tile) => _corpseTiles.Contains(tile);

    private void TakeDying(IReadOnlyList<CombatEvent> events, int[] monsters)
    {
        foreach (var e in events)
        {
            if (e.Kind != CombatEvent.Kill)
                continue;
            var tile = new Vector2I(e.X, e.Y);
            if (DyingTile(tile, e.Mon, monsters) is not { } at)
                continue;
            var m = _tileModels[at];
            _tileModels.Remove(at);
            Models.Remove(m);

            CombatFx.KillMetaTween(m, CombatFx.WalkTweenMeta);

            m.Position = GroundAt(tile.X, tile.Y); // one killed in a pit dies down in it, where its corpse lies
            if (Dying.TryGetValue(tile, out var old) && IsInstanceValid(old))
                old.QueueFree();
            Dying[tile] = m;
            var capturedTile = tile;
            var capturedM = m;
            m.TreeExiting += () => ForgetDying(capturedTile, capturedM);
        }
    }

    /// <summary>The Tile (a key of _tileModels) of the model a kill on `tile` takes, or null.</summary>
    private Vector2I? DyingTile(Vector2I tile, int mon, int[] monsters)
    {
        _dyingTiles.Clear();
        foreach (var kv in _tileModels)
            _dyingTiles.Add((new TilePos(kv.Key.X, kv.Key.Y), kv.Value.GetMeta(MonMeta, -1).AsInt32()));
        return Kills.DyingModel(new TilePos(tile.X, tile.Y), mon, _dyingTiles, monsters) is { } t ? new Vector2I(t.X, t.Y) : null;
    }

    private void ForgetDying(Vector2I tile, Node3D m)
    {
        if (Dying.TryGetValue(tile, out var cur) && cur == m)
            Dying.Remove(tile);
    }

    private void ForgetEffects()
    {
        Fx.Clear();
        foreach (var m in Dying.Values)
        {
            if (IsInstanceValid(m))
                m.QueueFree();
        }
        Dying.Clear();
        _corpses.HideAll();
    }

    private static void HideCorpse(Node3D c)
    {
        if (CombatFx.KillMetaTween(c, RevealMeta))
            c.RemoveMeta(RevealMeta);
        c.Visible = false;
    }

    private void PlaceHero(bool changed, float stepTime)
    {
        var to = StandAt(_heroTile);
        var from = _hero.Position;
        StopHeroTween();
        bool farAway = Across(from, to) > HeroWalkMax; // heights aside: how far the Hero went over the floor
        if (!_animateMovement || changed || !_hero.Visible || farAway)
        {
            bool teleported = !changed && _hero.Visible && farAway;
            _hero.Position = to;
            if (from.DistanceTo(to) > 0.001f && !changed && _hero.Visible)
                FaceLevel(_heroBody, _heroBody.GlobalPosition + (to - from));
            if (teleported && _heroScene != null)
                Fx.SpawnDissolveEcho(_heroScene, from, to - from, VanishTrailColor);
            PlayAnim(_heroAnim, "idle");
        }
        else if (from.DistanceTo(to) > 0.001f)
        {
            FaceLevel(_heroBody, _heroBody.GlobalPosition + (to - from));
            PlayAnim(_heroAnim, "walk");
            _heroTween = CreateTween();
            _heroTween.TweenProperty(_hero, "position", to, stepTime);
            _heroTween.TweenInterval(HeroIdleAfter);
            _heroTween.TweenCallback(Callable.From(() => PlayAnim(_heroAnim, "idle")));
        }
        _hero.Visible = true;
        if (!AmbientDust.Emitting)
            AmbientDust.Emitting = true;
        else if (changed)
            AmbientDust.Restart();
    }

    /// <summary>The traps drawn as a block on the floor instead of a Card (a pit is its own terrain, <see cref="TerrainKind.Pit"/>).</summary>
    private static readonly Dictionary<TrapKind, string> TrapBlocks = new()
    {
        [TrapKind.RollingBoulder] = "trap_plate",
        [TrapKind.SleepingGas] = "trap_gas_vent",
    };

    /// <summary>The trap shown on Tile index <paramref name="i"/> is drawn in 3D (a pit, or one of <see cref="TrapBlocks"/>): no Card.</summary>
    private bool TrapIsModelled(int i, int glyph)
    {
        var t = TilePos.FromIndex(i);
        return PitAt(t.X, t.Y) || TrapBlocks.ContainsKey(NetHackBridgeClient.TrapType(glyph));
    }

    private const int StoneVariants = 3;
    private static readonly string[] DebrisMeshes = { "loose_stones", "stone_chip", "stone_chunk", "fallen_tile", "slab_shard" };
    private static readonly DebrisKinds DebrisKind =
        new(StoneVariants, DebrisMeshes.Length, EnvMesh.DebrisStoneReach, EnvMesh.DebrisSlabReach);
    private readonly List<DebrisPiece> _debris = new();

    private void BuildBlocks(byte[] terrain, byte[] flags)
    {
        foreach (var list in _blockTransforms.Values)
            list.Clear();
        _debris.Clear();

        for (int y = 0; y < MapConstants.Rows; y++)
        {
            for (int x = 0; x < MapConstants.Cols; x++)
            {
                var t = (TerrainKind)terrain[y * MapConstants.Cols + x];
                var at = new Transform3D(Basis.Identity, TileCentre(x, y));
                long h = Debris.TileHash(x, y);
                var tileRot = new Basis(Vector3.Up, (h & 3) * (Mathf.Pi * 0.5f));
                var rotated = new Transform3D(tileRot, at.Origin);

                switch (t)
                {
                    case TerrainKind.Wall:
                        _blockTransforms[MapConstants.IsFrontWall(terrain, x, y) ? "front_wall" : "wall"].Add(rotated);
                        break;
                    case TerrainKind.Floor:
                        if (_plane == Realm.None && _architecture != Architecture.Workshop) Debris.OnFloor(terrain, x, y, DebrisKind, _debris);
                        goto case TerrainKind.Doorway;
                    case TerrainKind.Doorway:
                        _blockTransforms["floor"].Add(rotated);
                        break;
                    case TerrainKind.Corridor:
                        _blockTransforms["corridor"].Add(rotated);
                        if (_plane == Realm.None && _architecture != Architecture.Workshop) Debris.InCorridor(terrain, x, y, DebrisKind, _debris);
                        break;
                    case TerrainKind.DoorOpen:
                    case TerrainKind.DoorClosed:
                        _blockTransforms["floor"].Add(rotated);
                        string dk = TerrainShapes.IsFrontDoor(terrain, x, y) ? "front_door" : "door";
                        _blockTransforms[dk].Add(DoorTransform(terrain, x, y, t == TerrainKind.DoorOpen));
                        break;
                    case TerrainKind.StairsUp:
                        _blockTransforms["floor"].Add(rotated);
                        _blockTransforms["stairs_up"].Add(at);
                        _blockTransforms["arrow_up"].Add(new Transform3D(ArrowFacing, at.Origin));
                        break;
                    case TerrainKind.Pit: // the pit is its own floor: it opens downward
                        _blockTransforms["pit_rim"].Add(rotated);
                        _blockTransforms["pit"].Add(rotated);
                        break;
                    case TerrainKind.StairsDown: // the stairwell is its own floor: it opens downward
                        _blockTransforms["stairs_down"].Add(at);
                        _blockTransforms["arrow_down"].Add(new Transform3D(ArrowFacing * new Basis(Vector3.Back, Mathf.Pi), at.Origin));
                        break;
                    case TerrainKind.Feature:
                        _blockTransforms["floor"].Add(rotated);
                        var feature = _memory.FeatureAt(y * MapConstants.Cols + x);
                        _blockTransforms[FeatureBlock(feature)].Add(at);
                        if (feature == FeatureKind.Fountain)
                        {
                            _blockTransforms["fountain_water"].Add(at);
                            _blockTransforms["fx_fountain_stream"].Add(at);
                        }
                        else if (feature == FeatureKind.Sink)
                        {
                            _blockTransforms["sink_water"].Add(at);
                            _blockTransforms["fx_sink_stream"].Add(at);
                        }
                        else if (feature == FeatureKind.Altar)
                            _blockTransforms["fx_altar_flame"].Add(at);
                        break;
                    case TerrainKind.Tree:
                        _blockTransforms["floor"].Add(rotated);
                        _blockTransforms["tree"].Add(at);
                        break;
                    case TerrainKind.Bars:
                        _blockTransforms["floor"].Add(rotated);
                        _blockTransforms["bars"].Add(DoorTransform(terrain, x, y, false));
                        break;
                    case TerrainKind.Stone:
                        var rock = TerrainShapes.RockAt(terrain, flags, x, y);
                        if (rock != RockKind.None)
                        {
                            _blockTransforms[rock == RockKind.FrontRock ? "front_rock" : "rock"].Add(at);
                            _blockTransforms["corridor"].Add(at);
                        }
                        break;
                    case TerrainKind.Water:
                    case TerrainKind.Lava:
                        if (MapConstants.Known(flags, y * MapConstants.Cols + x))
                        {
                            _blockTransforms[t == TerrainKind.Water ? "water" : "lava"].Add(at);
                            if (HasBank(terrain, flags, x, y, t))
                                _blockTransforms["bank"].Add(rotated);
                        }
                        break;
                }
            }
        }

        foreach (var (i, glyph) in _memory.Traps) // remembered: a trap block stays under whoever stands on it
        {
            if (TrapBlocks.TryGetValue(NetHackBridgeClient.TrapType(glyph), out var trapBlock))
                _blockTransforms[trapBlock].Add(new Transform3D(Basis.Identity, TileCentre(TilePos.FromIndex(i))));
        }

        foreach (var p in _debris)
        {
            var basis = new Basis(Vector3.Up, p.Yaw) * Basis.FromScale(new Vector3(p.ScaleX, p.ScaleY, p.ScaleZ));
            _blockTransforms[DebrisMeshes[p.Variant]].Add(new Transform3D(basis, new Vector3(p.X, 0, p.Z)));
        }

        foreach (var kv in Blocks)
            kv.Value.Fill(_blockTransforms[kv.Key]);
    }

    private static bool HasBank(byte[] terrain, byte[] flags, int x, int y, TerrainKind liquid)
    {
        for (int dy = -1; dy <= 1; dy++)
            for (int dx = -1; dx <= 1; dx++)
            {
                var tile = new TilePos(x + dx, y + dy);
                if (!tile.InBounds || !MapConstants.Known(flags, tile.Index) || terrain[tile.Index] != (byte)liquid)
                    return true;
            }
        return false;
    }

    internal Godot.Environment? Atmosphere { get; set; }
    private (Color Ambient, float Energy, Color Fog, Color Emission, float Density) _normalAir;
    private bool _inGehennom;
    private Mesh? _brickWall, _frontBrickWall, _obsidianWall, _frontObsidianWall;
    private bool _inMines;
    private Mesh? _stoneFloor;
    private BoxMesh? _solidFloor;

    private enum Architecture { Default, Workshop, Fort, Gothic, Quest }
    private QuestLook? _quest;
    private readonly Dictionary<QuestBuilding, (Mesh Wall, Mesh Front, Mesh Floor)> _questBuildings = new();

    private (Mesh Wall, Mesh Front, Mesh Floor) QuestMeshes(QuestBuilding building)
    {
        if (!_questBuildings.TryGetValue(building, out var meshes))
            _questBuildings[building] = meshes = (EnvMesh.QuestWall(building, WallH),
                EnvMesh.QuestWall(building, FrontWallH), EnvMesh.QuestFloor(building));
        return meshes;
    }
    private Architecture _architecture;
    private readonly Dictionary<Architecture, (Mesh Wall, Mesh Front, Mesh Floor)> _buildings = new();

    private (Mesh Wall, Mesh Front, Mesh Floor) Building(Architecture style)
    {
        if (_buildings.TryGetValue(style, out var meshes)) return meshes;
        Func<float, ArrayMesh> wall = style switch
        {
            Architecture.Workshop => EnvMesh.WorkshopWall,
            Architecture.Fort => EnvMesh.FortWall,
            Architecture.Gothic => EnvMesh.GothicWall,
            _ => throw new ArgumentOutOfRangeException(nameof(style))
        };
        var floor = style switch
        {
            Architecture.Workshop => EnvMesh.PlanePaver(0.025f, 0.012f, 0.025f),
            Architecture.Fort => EnvMesh.PlanePaver(0.07f, 0.008f, 0.045f),
            _ => EnvMesh.PlanePaver(0.14f, 0.006f, 0.028f)
        };
        return _buildings[style] = (wall(WallH), wall(FrontWallH), floor);
    }

    // Absolute depths in the endgame branch (dat/dungeon.lua).
    private enum Realm { None, Earth, Air, Fire, Water, Astral }
    private Realm _plane;
    private readonly Dictionary<Realm, Mesh> _pavers = new();
    private Mesh? _templeWall, _frontTempleWall;

    private Mesh Paving(Realm plane)
    {
        if (!_pavers.TryGetValue(plane, out var mesh))
            _pavers[plane] = mesh = plane switch
            {
                Realm.Earth => EnvMesh.PlanePaver(0.10f, 0.036f, 0.09f),
                Realm.Air => EnvMesh.PlanePaver(0.15f, 0.012f, 0.04f),
                Realm.Fire => EnvMesh.PlanePaver(0.26f, 0.015f, 0.065f),
                Realm.Water => EnvMesh.PlanePaver(0.18f, 0.025f, 0.055f),
                _ => EnvMesh.PlanePaver(0.055f, 0.005f, 0.025f)
            };
        return mesh;
    }

    private void ApplyBranchLook(int dnum, int depth = 0, string role = "")
    {
        var numbers = Core.Bench.DungeonBranches.Numbers;
        bool mines = dnum == numbers["Gnomish Mines"];
        bool hell = dnum == numbers["Gehennom"];
        var plane = dnum == numbers["The Elemental Planes"] && depth is >= -5 and <= -1
            ? (Realm)(-depth) : Realm.None;
        var quest = dnum == numbers["The Quest"] ? QuestLook.For(role) : null;
        var style = quest != null ? Architecture.Quest
            : dnum == numbers["Sokoban"] ? Architecture.Workshop
            : dnum == numbers["Fort Ludios"] ? Architecture.Fort
            : dnum == numbers["Vlad's Tower"] ? Architecture.Gothic : Architecture.Default;
        if (_inMines == mines && _inGehennom == hell && _plane == plane && _architecture == style && _quest == quest) return;

        bool customAir = hell || plane != Realm.None || style != Architecture.Default;
        bool hadCustomAir = _inGehennom || _plane != Realm.None || _architecture != Architecture.Default;
        if (Atmosphere is { } air && (customAir || hadCustomAir))
        {
            // Save once, even when crossing directly between two custom atmospheres.
            if (!hadCustomAir)
                _normalAir = (air.AmbientLightColor, air.AmbientLightEnergy, air.VolumetricFogAlbedo,
                    air.VolumetricFogEmission, air.VolumetricFogDensity);
            (air.AmbientLightColor, air.AmbientLightEnergy, air.VolumetricFogAlbedo,
                air.VolumetricFogEmission, air.VolumetricFogDensity) = plane switch
            {
                Realm.Earth => (new Color("eab478"), 0.25f, new Color("deb584"), new Color("190e05"), 0.014f),
                Realm.Air => (new Color("aedaff"), 0.32f, new Color("c3eaff"), new Color("0a1626"), 0.009f),
                Realm.Fire => (new Color("ff993f"), 0.24f, new Color("ffc169"), new Color("301205"), 0.015f),
                Realm.Water => (new Color("57c5e0"), 0.29f, new Color("359ebf"), new Color("021a25"), 0.018f),
                Realm.Astral => (new Color("c4bfff"), 0.27f, new Color("d2c7ff"), new Color("100c21"), 0.012f),
                _ when hell => (new Color(0.95f, 0.14f, 0.08f), 0.22f, new Color(0.93f, 0.17f, 0.09f),
                    new Color(0.22f, 0.014f, 0.007f), 0.016f),
                _ when style == Architecture.Workshop => (new Color("c4fff2"), 0.24f, new Color("fff0d6"), Colors.Black, 0.005f),
                _ when style == Architecture.Fort => (new Color("b1caff"), 0.23f, new Color("edc583"), Colors.Black, 0.011f),
                _ when style == Architecture.Gothic => (new Color("a7a5ff"), 0.26f, new Color("987dd4"), new Color("130925"), 0.014f),
                _ when quest != null => (quest.Sky, 0.31f, quest.Sky, quest.Sky * 0.08f, 0.012f),
                _ => _normalAir
            };
        }
        _brickWall ??= Blocks["wall"].Mesh;
        _frontBrickWall ??= Blocks["front_wall"].Mesh;
        _stoneFloor ??= Blocks["floor"].Mesh;
        _solidFloor ??= MakeBox(new Vector3(1, 0.11f, 1));
        var (tall, front, paving) = quest != null ? QuestMeshes(quest.Building)
            : style != Architecture.Default ? Building(style) : (
            hell ? _obsidianWall ??= EnvMesh.ObsidianWall(WallH)
                : plane == Realm.Astral ? _templeWall ??= EnvMesh.TempleWall(WallH) : _brickWall,
            hell ? _frontObsidianWall ??= EnvMesh.ObsidianWall(FrontWallH)
                : plane == Realm.Astral ? _frontTempleWall ??= EnvMesh.TempleWall(FrontWallH) : _frontBrickWall,
            plane != Realm.None ? Paving(plane) : mines || hell ? _solidFloor : _stoneFloor);
        Blocks["wall"].SetMesh(tall);
        Blocks["front_wall"].SetMesh(front);
        Blocks["floor"].SetMesh(paving);
        _architecture = style;
        _quest = quest;
        _plane = plane;
        _inGehennom = hell;
        _inMines = mines;

        ShaderMaterial MaterialOf(string name) => (ShaderMaterial)Blocks[name].Material;
        var floor = mines ? new Color(0.31f, 0.46f, 0.49f) : hell ? new Color(0.34f, 0.30f, 0.29f) : FloorColor;
        var corridor = mines ? new Color(0.27f, 0.37f, 0.39f) : hell ? new Color(0.30f, 0.24f, 0.23f) : CorridorColor;
        var wall = mines ? new Color(0.36f, 0.50f, 0.55f) : hell ? new Color(0.115f, 0.112f, 0.12f) : WallColor;
        var rock = mines ? new Color(0.22f, 0.36f, 0.39f) : hell ? new Color(0.10f, 0.09f, 0.13f) : RockColor;
        (wall, floor) = style switch
        {
            Architecture.Workshop => (new Color("488d81"), new Color("c4aa7e")),
            Architecture.Fort => (new Color("b3a68e"), new Color("585663")),
            Architecture.Gothic => (new Color("a39ac4"), new Color("693e50")),
            _ when quest != null => (quest.Wall, quest.Ground),
            _ => (wall, floor)
        };
        if (quest != null)
        {
            rock = quest.Wall.Darkened(0.42f);
            corridor = quest.Ground.Darkened(0.19f);
        }
        foreach (string name in new[] { "wall", "front_wall" })
        {
            var material = MaterialOf(name);
            material.SetShaderParameter("quest_trim", quest?.Trim ?? Colors.Black);
            material.SetShaderParameter("quest_wood", quest?.Building is QuestBuilding.Hall or QuestBuilding.Grove);
        }
        foreach (string name in new[] { "wall", "front_wall", "floor", "pit_rim" })
        {
            MaterialOf(name).SetShaderParameter("quest_strata", quest?.Building == QuestBuilding.Cavern);
            MaterialOf(name).SetShaderParameter("architecture", (int)style);
        }
        foreach (string name in new[] { "wall", "front_wall", "rock", "front_rock" })
        {
            var material = MaterialOf(name);
            material.SetShaderParameter("base", name is "rock" or "front_rock" ? rock : wall);
            material.SetShaderParameter("mine_stone", mines);
            material.SetShaderParameter("volcanic", hell);
        }
        foreach (string name in new[] { "floor", "corridor", "wall", "front_wall", "rock", "front_rock", "bank", "pit_rim", "water" })
            MaterialOf(name).SetShaderParameter("realm", (int)plane);
        MaterialOf("floor").SetShaderParameter("volcanic", hell);
        MaterialOf("corridor").SetShaderParameter("volcanic", hell);
        MaterialOf("floor").SetShaderParameter("timber", mines);
        MaterialOf("floor").SetShaderParameter("base", mines ? new Color(0.51f, 0.39f, 0.28f) : floor);
        foreach (var torch in Torches)
            DressTorch(torch);
        MaterialOf("pit_rim").SetShaderParameter("base", floor);
        MaterialOf("bank").SetShaderParameter("base", floor);
        MaterialOf("bank").SetShaderParameter("corridor_tint", corridor);
        MaterialOf("corridor").SetShaderParameter("base", corridor);
        _heroLight.LightColor = plane switch
        {
            _ when mines => new Color(1f, 0.72f, 0.44f),
            _ when hell => new Color(1f, 0.65f, 0.45f),
            Realm.Air => new Color("e5f6ff"),
            Realm.Water => new Color("9bfff2"),
            Realm.Fire => new Color("ffce81"),
            Realm.Astral => new Color("fff3cf"),
            _ when style == Architecture.Workshop => new Color("ffe5b8"),
            _ when style == Architecture.Fort => new Color("ffcc7b"),
            _ when style == Architecture.Gothic => new Color("e2dfff"),
            _ when quest != null => quest.Lamp,
            _ => HeroLightColor
        };
    }

    public void Reset()
    {
        ApplyBranchLook(0);
        ForgetEffects();
        _poolMist.Clear();
        _unseenMist.Clear();
        _lastHp = -1;
        var rot = _heroBody.Rotation;
        rot.Z = 0.0f;
        _heroBody.Rotation = rot;
        _memory.Clear();
        _flags = Array.Empty<byte>();
        _heroLight.LightEnergy = HeroLightEnergy;
    }

    private static string FeatureBlock(FeatureKind kind) => kind switch
    {
        FeatureKind.Fountain => "fountain",
        FeatureKind.Throne => "throne",
        FeatureKind.Sink => "sink",
        FeatureKind.Grave => "grave",
        _ => "feature",
    };

    private void ApplyFog(byte[] terrain, byte[] flags, bool changed)
    {
        var img = FogMask.Build(terrain, flags);
        if (_fogNow == null)
        {
            _fogNow = ImageTexture.CreateFromImage(img);
            _fogWas = ImageTexture.CreateFromImage(img);
            _fogBlend = 1.0f;
        }
        else if (changed)
        {
            _fogNow.Update(img);
            _fogWas!.Update(img);
            _fogBlend = 1.0f;
        }
        else
        {
            _fogWas!.Update(_fogImg!);
            _fogNow.Update(img);
            _fogBlend = 0.0f;
        }
        _fogImg = img;

        var visImg = FogMask.BuildVisibility(terrain, flags);
        if (_visMask == null)
            _visMask = ImageTexture.CreateFromImage(visImg);
        else
            _visMask.Update(visImg);

        RenderingServer.GlobalShaderParameterSet(FogNowParameter, _fogNow);
        RenderingServer.GlobalShaderParameterSet(FogWasParameter, _fogWas!);
        RenderingServer.GlobalShaderParameterSet(FogBlendParameter, _fogBlend);
        RenderingServer.GlobalShaderParameterSet(VisMaskParameter, _visMask);
    }

    private static Transform3D DoorTransform(byte[] terrain, int x, int y, bool open)
    {
        bool alongX = MapConstants.DoorInRow(terrain, x, y) != open;
        var b = alongX ? Basis.Identity : new Basis(Vector3.Up, Mathf.Pi / 2.0f);
        var pos = TileCentre(x, y);
        if (open)
            pos += !alongX ? new Vector3(-OpenDoorShift, 0, 0) : new Vector3(0, 0, -OpenDoorShift);
        return new Transform3D(b, pos);
    }

    private void BuildCards(Snapshot s, IReadOnlyList<CombatEvent> events)
    {
        var chars = s.Chars;
        var gclass = s.GClass;
        var colors = s.Color;
        var flags = s.Flags;
        var monsters = s.Monsters;
        var glyphs = s.Glyphs;

        int used = 0;
        _unseenMist.Begin();
        Models.Begin();
        _corpses.Begin();
        Statues.Begin();
        foreach (var list in _itemSpots.Values)
            list.Clear();
        _orbSpots.Clear();
        _killedTiles.Clear();

        foreach (var e in events)
        {
            if (e.Kind == CombatEvent.Kill)
                _killedTiles.Add(new Vector2I(e.X, e.Y));
        }

        _tileModels.Clear();
        _corpseTiles.Clear();

        for (int y = 0; y < MapConstants.Rows; y++)
        {
            for (int x = 0; x < MapConstants.Cols; x++)
            {
                int i = y * MapConstants.Cols + x;
                var g = (GlyphClass)gclass[i];
                bool card = TerrainShapes.GetsCard(g, chars[i]);
                var pos2 = new Vector2I(x, y);
                if (!card || pos2 == _heroTile)
                    continue;

                if (monsters[i] >= 0 && PlaceModel(monsters[i], x, y, i < glyphs.Length && NetHackBridgeClient.IsPet(glyphs[i])))
                    continue;

                if (TerrainShapes.IsTrap(g, chars[i]) && i < glyphs.Length && TrapIsModelled(i, glyphs[i]))
                    continue;

                if (TerrainShapes.IsUnseenMarker(g, monsters[i], chars[i]))
                {
                    _unseenMist.Place(x, y, MapConstants.CanSee(flags, i));
                    continue;
                }

                bool isCorpse = false;
                if (g == GlyphClass.Object && i < glyphs.Length)
                {
                    int statue = NetHackBridgeClient.StatueSpecies(glyphs[i]);
                    if (statue >= 0 && PlaceStatue(statue, x, y, MapConstants.CanSee(flags, i)))
                        continue;
                    int sp = NetHackBridgeClient.CorpseSpecies(glyphs[i]);
                    isCorpse = sp >= 0;
                    if (isCorpse && PlaceCorpse(sp, x, y, MapConstants.CanSee(flags, i), _killedTiles.Contains(pos2)))
                        continue;
                }

                if (g == GlyphClass.Object && !isCorpse)
                {
                    if (ItemMesh.ItemChars.TryGetValue(chars[i], out var kind))
                    {
                        var spot = new ItemSpot(x, y, colors[i], MapConstants.CanSee(flags, i));
                        if (!_itemSpots.TryGetValue(kind, out var list))
                        {
                            list = new List<ItemSpot>();
                            _itemSpots[kind] = list;
                        }
                        list.Add(spot);
                        _orbSpots.Add(spot);
                        continue;
                    }
                }

                var l = GetCard(used);
                if (i < glyphs.Length) CardTally?.Saw(glyphs[i], chars[i], s.Depth, StatusLine.Turn(s));
                used++;
                l.Text = char.ConvertFromUtf32(chars[i]);
                var c = NetHackPalette.At(colors[i]);
                l.Modulate = MapConstants.CanSee(flags, i) ? c : c.Darkened(0.6f);
                l.Position = new Vector3(x, g != GlyphClass.Terrain ? MonsterCardY : 0.9f, y);
                l.Visible = true;
            }
        }

        for (int j = used; j < Cards.Count; j++)
            Cards[j].Visible = false;
        _unseenMist.End(events);

        Models.End();
        _corpses.End();
        Statues.End();

        FillItems();
    }

    private bool PlaceModel(int mon, int x, int y, bool pet)
    {
        string id = SpeciesId(mon);
        var scene = ModelScenes[id];
        if (scene == null)
            return false;

        var to = StandAt(new Vector2I(x, y));
        var model = Models.Next(id) ?? Models.Add(id, NewModel(scene, to));
        var anim = FindAnim(model);
        var hero = HeroPosition();
        var from = model.Position;
        float dist = from.DistanceTo(to);

        if (model.Visible && _sameLevel && dist > 0.01f && dist < MonsterDashFrom)
            MoveModel(model, anim, to, dash: false);
        else if (model.Visible && _sameLevel && dist >= MonsterDashFrom && dist <= DashMaxDist)
        {
            MoveModel(model, anim, to, dash: true);
            DashTrail.Spawn(this, from, to, DashTrail.DefaultColor);
        }
        else if (dist > 0.01f || !model.Visible)
        {
            CombatFx.KillMetaTween(model, CombatFx.WalkTweenMeta);
            model.Position = to;
            if (hero.DistanceTo(to) > 0.01f)
                FaceLevel(model, hero);
            PlayAnim(anim, "idle");
        }

        model.Visible = true;
        model.SetMeta(MonMeta, mon);
        MarkPet(model, pet);
        _tileModels[new Vector2I(x, y)] = model;
        return true;
    }

    private static readonly StringName PetMarkName = "PetMark";
    private static readonly NodePath PetMarkPath = "PetMark";
    private const float PetMarkRadius = 0.36f; // the ring's outer edge, in Tiles: round the feet, inside the Tile
    private const float PetMarkWidth = 0.05f;
    private const float PetMarkLift = 0.02f; // over the floor, clear of its bumps
    private const float PetMarkAlpha = 0.85f;
    private const int PetMarkRings = 48; // round enough at the closest zoom
    private const int PetMarkSegments = 4; // across the band: it is flattened anyway
    private const float PetMarkFlatten = 0.25f; // the torus's height, of its width
    private static Mesh? _petMarkMesh;

    /// <summary>
    /// The Hero's pet stands on a thin gold ring (agent-tester issue 41: a veteran killed their dog, taking it for a
    /// hostile): the Core's Glyph says it is tame, the mark only shows it. A child of the model, so it walks with it.
    /// </summary>
    private static void MarkPet(Node3D model, bool pet)
    {
        var mark = model.GetNodeOrNull<MeshInstance3D>(PetMarkPath);
        if (mark == null)
        {
            if (!pet)
                return;
            mark = new MeshInstance3D
            {
                Name = PetMarkName,
                Mesh = _petMarkMesh ??= new TorusMesh
                {
                    InnerRadius = PetMarkRadius - PetMarkWidth,
                    OuterRadius = PetMarkRadius,
                    Rings = PetMarkRings,
                    RingSegments = PetMarkSegments,
                    Material = new StandardMaterial3D
                    {
                        ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded,
                        AlbedoColor = HudTheme.GoldAccent with { A = PetMarkAlpha },
                        Transparency = BaseMaterial3D.TransparencyEnum.Alpha,
                    },
                },
                CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
            };
            model.AddChild(mark);
        }
        mark.Visible = pet;
        var s = model.Scale;
        mark.Scale = new Vector3(1 / s.X, PetMarkFlatten / s.Y, 1 / s.Z); // a Tile's size, flat, whatever the model's scale
        mark.Position = new Vector3(0, PetMarkLift / s.Y, 0);
    }

    /// <summary>Whether the monster model on `tile` stands on the pet ring; null when no model stands there. For tests.</summary>
    public bool? PetMarked(Vector2I tile) =>
        _tileModels.TryGetValue(tile, out var m) ? m.GetNodeOrNull<MeshInstance3D>(PetMarkPath)?.Visible == true : null;

    private Node3D NewModel(PackedScene scene, Vector3 at)
    {
        var m = scene.Instantiate<Node3D>();
        CombatFx.ApplyRim(m, isHero: false);
        AddChild(m);
        m.Position = at;
        m.Visible = false;
        return m;
    }

    /// <summary>
    /// A monster model walks (or, `dash`, darts) from where it is to `to`, facing its way, then idles; a walk still
    /// running on it stops first.
    /// </summary>
    private static void MoveModel(Node3D model, AnimationPlayer? anim, Vector3 to, bool dash)
    {
        FaceLevel(model, to);
        PlayAnim(anim, "walk");
        CombatFx.KillMetaTween(model, CombatFx.WalkTweenMeta);
        var tw = model.CreateTween();
        model.SetMeta(CombatFx.WalkTweenMeta, tw);
        var step = tw.TweenProperty(model, "position", to, dash ? MonsterDashTime : MonsterStepTime);
        if (dash)
            step.SetTrans(Tween.TransitionType.Expo).SetEase(Tween.EaseType.Out);
        tw.TweenCallback(Callable.From(() => PlayAnim(anim, "idle")));
    }

    // mons[] is constant. Were-creatures share a neutral name, animal first, human second.
    private static readonly Lazy<string[]> ModelIds = new(() =>
    {
        var ids = new List<string>();
        var seen = new HashSet<string>();
        for (int mon = 0; ; mon++)
        {
            string name = NetHackBridgeClient.MonsterName(mon);
            if (name.Length == 0)
                return ids.ToArray();
            string id = name.Replace(' ', '_');
            ids.Add(seen.Add(id) ? id : id + "_human");
        }
    });

    /// <summary>A monster's key in <see cref="ModelScenes"/> and <see cref="Models"/>, and its model file's name.</summary>
    public static string ModelId(int mon) => (uint)mon < ModelIds.Value.Length ? ModelIds.Value[mon] : "";

    /// <summary>The model file of the monster whose <see cref="ModelId"/> is <paramref name="id"/>.</summary>
    public static string ModelPath(string id) => $"res://models/monsters/{id}.glb";

    // [DEBUG-a4f2]
    private static void DebugA4f2(string line)
    {
        using var f = Godot.FileAccess.FileExists("user://debug-a4f2.txt")
            ? Godot.FileAccess.Open("user://debug-a4f2.txt", Godot.FileAccess.ModeFlags.ReadWrite)
            : Godot.FileAccess.Open("user://debug-a4f2.txt", Godot.FileAccess.ModeFlags.Write);
        if (f == null) return;
        f.SeekEnd();
        f.StoreLine("[DEBUG-a4f2] " + line);
    }

    private string SpeciesId(int mon)
    {
        string id = ModelId(mon);
        if (!ModelScenes.ContainsKey(id))
        {
            string path = ModelPath(id);
            ModelScenes[id] = ResourceLoader.Exists(path) ? GD.Load<PackedScene>(path) : null;
            DebugA4f2($"mon={mon} id='{id}' exists={ResourceLoader.Exists(path)} loaded={ModelScenes[id] != null}");
        }
        return id;
    }

    private bool PlaceCorpse(int mon, int x, int y, bool seen, bool afterFall)
    {
        string id = SpeciesId(mon);
        var scene = ModelScenes[id];
        if (scene == null)
            return false;

        var c = _corpses.Next(id) ?? _corpses.Add(id, NewCorpse(scene));
        c.Position = GroundAt(x, y);
        var rot = c.Rotation;
        rot.Y = Mathf.PosMod(x * 2.3f + y * 1.1f, Mathf.Tau);
        c.Rotation = rot;
        var shade = (StandardMaterial3D)c.GetMeta(ShadeMeta).AsGodotObject();
        shade.AlbedoColor = seen ? CombatFx.CorpseShade : new Color(0, 0, 0, 0.65f);
        _corpseTiles.Add(new Vector2I(x, y));

        if (afterFall && !c.Visible)
        {
            if (!c.HasMeta(RevealMeta))
            {
                var tw = c.CreateTween();
                tw.TweenInterval(CombatFx.FallTime);
                tw.TweenCallback(Callable.From(() =>
                {
                    c.RemoveMeta(RevealMeta);
                    c.Show();
                }));
                c.SetMeta(RevealMeta, tw);
            }
        }
        else
        {
            if (CombatFx.KillMetaTween(c, RevealMeta))
                c.RemoveMeta(RevealMeta);
            c.Visible = true;
        }
        return true;
    }

    /// <summary>Statue stone, in view and remembered (as dark as remembered blocks).</summary>
    private readonly StandardMaterial3D _statueStone = NewStatueStone(1.0f);
    private readonly StandardMaterial3D _statueStoneRemembered = NewStatueStone(RememberedShade);
    private static readonly Color StatueStoneColor = new(0.64f, 0.62f, 0.58f);
    private readonly HashSet<Node3D> _rememberedStatues = new(); // statues in the remembered stone
    private const float PlinthHeight = 0.08f;

    private static StandardMaterial3D NewStatueStone(float shade) => new()
    {
        AlbedoColor = StatueStoneColor * shade,
        AlbedoTexture = new NoiseTexture2D
        {
            Seamless = true,
            Noise = new FastNoiseLite { Frequency = 0.08f, FractalOctaves = 4 },
            ColorRamp = new Gradient { Colors = new[] { new Color(0.72f, 0.72f, 0.72f), Colors.White } },
        },
        Uv1Triplanar = true,
        Uv1Scale = new Vector3(4, 4, 4),
        Roughness = 0.93f,
        EmissionEnabled = true, // the blocks' own glow (glow_in_view), so stone reads as bright as the floor beside it
        Emission = StatueStoneColor * shade,
        EmissionEnergyMultiplier = GlowInView,
    };

    /// <summary>A statue: the monster's model in stone on a low plinth, still in its idle pose; false without a model.</summary>
    private bool PlaceStatue(int mon, int x, int y, bool seen)
    {
        string id = SpeciesId(mon);
        var scene = ModelScenes[id];
        if (scene == null)
            return false;

        var statue = Statues.Next(id) ?? Statues.Add(id, NewStatue(scene));
        statue.Position = GroundAt(x, y);
        statue.Rotation = new Vector3(0, Mathf.PosMod(x * 1.7f + y * 2.9f, Mathf.Tau), 0);
        if (_rememberedStatues.Contains(statue) == seen)
            SetStone(statue, seen);
        statue.Visible = true;
        return true;
    }

    private Node3D NewStatue(PackedScene scene)
    {
        var statue = scene.Instantiate<Node3D>();
        AddChild(statue);
        statue.Visible = false;
        if (FindAnim(statue) is AnimationPlayer anim && anim.HasAnimation("idle"))
        {
            anim.Play("idle");
            anim.Seek(0.0, true);
            anim.Pause();
        }

        // the plinth under the model's footprint, a little wider all round
        var b = CombatFx.BoundsOf(statue) ?? new Aabb(new Vector3(-0.2f, 0, -0.2f), new Vector3(0.4f, 0.5f, 0.4f));
        var centre = b.GetCenter();
        CombatFx.RigOf(statue).Position += Vector3.Up * PlinthHeight;
        statue.AddChild(new MeshInstance3D
        {
            Mesh = new BoxMesh
            {
                Size = new Vector3(Mathf.Clamp(b.Size.X + 0.08f, 0.2f, 0.95f), PlinthHeight, Mathf.Clamp(b.Size.Z + 0.08f, 0.2f, 0.95f)),
            },
            Position = new Vector3(centre.X, PlinthHeight / 2, centre.Z),
        });
        SetStone(statue, seen: true);
        return statue;
    }

    /// <summary>Every mesh of <paramref name="statue"/>, its plinth included, in the In view or remembered stone.</summary>
    private void SetStone(Node3D statue, bool seen)
    {
        var stone = seen ? _statueStone : _statueStoneRemembered;
        foreach (var mi in CombatFx.Meshes(statue))
            mi.MaterialOverride = stone;
        if (seen)
            _rememberedStatues.Remove(statue);
        else
            _rememberedStatues.Add(statue);
    }

    private Node3D NewCorpse(PackedScene scene)
    {
        var c = scene.Instantiate<Node3D>();
        c.Visible = false;
        AddChild(c);
        FindAnim(c)?.Stop();

        var body = CombatFx.RigOf(c);
        var rot = body.Rotation;
        rot.Z = Mathf.Pi / 2.0f;
        body.Rotation = rot;

        var meshes = CombatFx.Meshes(c);
        if (CombatFx.BoundsOf(c) is Aabb bounds)
        {
            var pos = body.Position;
            pos.Y -= bounds.Position.Y;
            body.Position = pos;
        }

        var shade = new StandardMaterial3D
        {
            ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded,
            Transparency = BaseMaterial3D.TransparencyEnum.Alpha,
            AlbedoColor = CombatFx.CorpseShade,
        };
        foreach (var mi in meshes)
            mi.MaterialOverlay = shade;
        c.SetMeta(ShadeMeta, shade);
        return c;
    }

    public AnimationPlayer? AnimOf(Node3D model) => model == _hero ? _heroAnim : FindAnim(model);

    /// <summary>A model's AnimationPlayer, searched for once and kept in its meta (a pooled model is searched every Snapshot).</summary>
    public static AnimationPlayer? FindAnim(Node model)
    {
        if (model.HasMeta(AnimMeta) && model.GetMeta(AnimMeta).AsGodotObject() is AnimationPlayer kept && IsInstanceValid(kept))
            return kept;
        var anim = model.FindChild("AnimationPlayer", true, false) as AnimationPlayer;
        if (anim != null)
            model.SetMeta(AnimMeta, anim);
        return anim;
    }

    private static void PlayAnim(AnimationPlayer? anim, string name)
    {
        if (anim == null || !anim.HasAnimation(name))
            return;
        anim.GetAnimation(name).LoopMode = Animation.LoopModeEnum.Linear;
        if (anim.CurrentAnimation != name)
            anim.Play(name, 0.15);
    }

    private Label3D GetCard(int i)
    {
        while (Cards.Count <= i)
        {
            var l = new Label3D
            {
                Billboard = BaseMaterial3D.BillboardModeEnum.Enabled,
                FontSize = 96,
                PixelSize = 0.008f,
                OutlineSize = 16,
                OutlineModulate = WordOutline,
                NoDepthTest = false,
            };
            AddChild(l);
            Cards.Add(l);
        }
        return Cards[i];
    }

    private void BuildLights(byte[] terrain, byte[] flags, IReadOnlyList<LightSource> sources)
    {
        _previousLightFade.Clear();
        if (_sameLevel)
            for (int i = 0; i < Lights.Count; i++)
                if (Lights[i].Visible)
                    _previousLightFade[_lightStates[i].Key] = _lightStates[i].Up;

        int used = 0;
        foreach (var src in sources)
        {
            int idx = used++;
            EnsureLight(idx);
            SetLight(idx, new LightKey(LightKind.Source, new TilePos(src.X, src.Y), TilePos.Zero), new Vector3(src.X, 1.0f, src.Y),
                SourceColor, SourceEnergy, src.Radius + 2.0f, 0.8f, true, SourceVolumetricEnergy);
        }
        _firstTorchLight = used;

        var torches = LightLayout.Torches(terrain, flags);
        var hero = new Vector2(_heroTile.X, _heroTile.Y);
        var order = new int[torches.Count];
        for (int k = 0; k < torches.Count; k++)
            order[k] = k;
        Array.Sort(order, (a, b) =>
        {
            var ta = torches[a];
            var tb = torches[b];
            float da = hero.DistanceSquaredTo(new Vector2(ta.Tile.X + ta.Facing.X * 0.8f, ta.Tile.Y + ta.Facing.Y * 0.8f));
            float db = hero.DistanceSquaredTo(new Vector2(tb.Tile.X + tb.Facing.X * 0.8f, tb.Tile.Y + tb.Facing.Y * 0.8f));
            return da.CompareTo(db);
        });

        var shadowed = new HashSet<int>();
        for (int k = 0; k < Math.Min(TorchShadows, order.Length); k++)
            shadowed.Add(order[k]);

        for (int k = 0; k < torches.Count; k++)
        {
            var w = torches[k].Tile;
            var d = torches[k].Facing;
            var t = GetTorch(k);
            var into = new Vector3(d.X, 0, d.Y);
            t.Transform = new Transform3D(new Basis(Vector3.Up.Cross(into), Vector3.Up, into),
                new Vector3(w.X, TorchFlameY, w.Y) + into * 0.5f);
            t.Visible = true;
            _torchEmbers[k].Emitting = !_inMines;
            int idx = used++;
            EnsureLight(idx);
            bool litSideVisible = MapConstants.CanSee(flags, (w + d).Index);
            SetLight(idx, new LightKey(LightKind.Torch, w, d), new Vector3(w.X, TorchFlameY + 0.1f, w.Y) + into * 0.8f,
                _inMines ? new Color(1f, 0.78f, 0.47f) : _inGehennom ? new Color(1f, 0.32f, 0.09f) : TorchColor, TorchEnergy, TorchRange, TorchAttenuation, shadowed.Contains(k), TorchVolumetricEnergy,
                TorchFlame(k), litSideVisible);
        }

        for (int j = torches.Count; j < Torches.Count; j++)
        {
            Torches[j].Visible = false;
            _torchEmbers[j].Emitting = false;
        }

        // altar candles: a small warm light over each known altar, no shadows
        for (int i = 0; i < terrain.Length; i++)
        {
            if ((TerrainKind)terrain[i] != TerrainKind.Feature || _memory.FeatureAt(i) != FeatureKind.Altar)
                continue;
            int idx = used++;
            EnsureLight(idx);
            var p = TilePos.FromIndex(i);
            SetLight(idx, new LightKey(LightKind.Candle, p, TilePos.Zero), new Vector3(p.X, CandleLightY, p.Y - 0.1f),
                CandleColor, CandleEnergy, CandleRange, 1.4f, false, 0.0f);
        }
        for (int j = used; j < Lights.Count; j++)
        {
            Lights[j].Visible = false;
            _lightStates[j] = default;
        }
    }

    private void SetLight(int idx, LightKey key, Vector3 at, Color color, float energy, float reach, float attenuation,
        bool shadows, float volumetricEnergy, MeshInstance3D? flame = null, bool affectsHero = false)
    {
        var l = Lights[idx];
        l.Position = at;
        l.Visible = true;
        l.LightVolumetricFogEnergy = volumetricEnergy;
        l.OmniRange = reach;
        l.OmniAttenuation = attenuation;
        l.ShadowEnabled = shadows;
        l.ShadowBias = 0.05f;
        l.ShadowNormalBias = 1.2f;
        l.ShadowBlur = TorchShadowBlur;
        _lightStates[idx] = new LightState
        {
            Key = key,
            BaseColor = color,
            BaseEnergy = energy,
            Phase = Mathf.PosMod(at.X * 12.9898f + at.Z * 78.233f, Mathf.Tau),
            Up = _previousLightFade.GetValueOrDefault(key),
            Flame = flame,
            AffectsHero = affectsHero,
        };
        UpdateLight(l, _lightStates[idx], (float)_time);
    }

    private static void UpdateLight(OmniLight3D light, LightState state, float time)
    {
        float m = LightLayout.Flicker(time, state.Phase);
        float fade = Mathf.SmoothStep(0.0f, 1.0f, state.Up);
        float variation = 1.0f + TorchEnergyFlicker * (m - 1.0f);
        if (state.Flame is { } flame)
        {
            flame.SetInstanceShaderParameter(TorchMotionParameter, (m - 1.0f) / LightLayout.FlickerAmplitude);
            flame.SetInstanceShaderParameter(TorchFadeParameter, fade);
        }
        light.LightEnergy = state.BaseEnergy * fade * (state.Flame != null ? variation : m);
        var color = state.BaseColor;
        color.G *= variation;
        light.LightColor = color;
    }

    public override void _Process(double delta)
    {
        _time += delta;
        float dt = (float)delta;
        if (_fogBlend < 1.0f)
        {
            _fogBlend = Mathf.Min(1.0f, _fogBlend + dt / FogFade);
            RenderingServer.GlobalShaderParameterSet(FogBlendParameter, Mathf.SmoothStep(0.0f, 1.0f, _fogBlend));
        }
        float timeF = (float)_time;
        _unseenMist.Tick(dt);
        for (int i = 0; i < Lights.Count; i++)
        {
            var l = Lights[i];
            if (!l.Visible)
                continue;
            var st = _lightStates[i];
            st.Up = Mathf.Min(1.0f, st.Up + dt / LightFade);
            _lightStates[i] = st;
            UpdateLight(l, st, timeF);
        }
        float target = HeroLightTarget();
        _heroLight.LightEnergy = Mathf.Lerp(_heroLight.LightEnergy, target, 1.0f - Mathf.Exp(-dt / HeroLightResponse));
    }

    private float HeroLightTarget()
    {
        if (_memory.Known.Length == 0)
            return HeroLightEnergy;

        var drawn = _hero.Position;
        var hero = new Vector2(drawn.X, drawn.Z);
        float strongest = 0.0f;
        for (int i = 0; i < Lights.Count; i++)
        {
            var state = _lightStates[i];
            if (!state.AffectsHero || state.Up <= 0.0f)
                continue;

            var origin = Lights[i].Position;
            var torch = new Vector2(origin.X, origin.Z);
            float distance = hero.DistanceTo(torch);
            float falloff = 1.0f - Mathf.SmoothStep(1.0f, TorchRange, distance);
            float influence = falloff * Mathf.SmoothStep(0.0f, 1.0f, state.Up);
            if (influence > strongest && LightLayout.HasSight(_memory.Known, hero.X, hero.Y, torch.X, torch.Y))
                strongest = influence;
        }
        return Mathf.Lerp(HeroLightEnergy, HeroLightNearTorch, strongest);
    }

    private void EnsureLight(int i)
    {
        while (Lights.Count <= i)
        {
            var l = new OmniLight3D();
            AddChild(l);
            Lights.Add(l);
            _lightStates.Add(default);
        }
    }

    private BoxMesh? _bracketMesh;
    private ArrayMesh? _brazierMesh;
    private StandardMaterial3D? _ironMaterial, _bracketMaterial;
    private ArrayMesh? _cageMesh;
    private BoxMesh? _glassMesh;
    private ShaderMaterial? _glassMaterial;

    private void DressTorch(Node3D torch)
    {
        var bracket = torch.GetNode<MeshInstance3D>("Bracket");
        var flame = torch.GetNode<MeshInstance3D>("Flame");
        bracket.MaterialOverride = _inGehennom
            ? _ironMaterial ??= new StandardMaterial3D { AlbedoColor = new Color(0.26f, 0.23f, 0.21f), Metallic = 0.82f, Roughness = 0.38f }
            : _bracketMaterial ??= MakeMaterial(new Color(0.12f, 0.1f, 0.09f));
        flame.Scale = _inGehennom ? new Vector3(2.35f, 1.55f, 2.35f) : Vector3.One;
        torch.GetNode<GpuParticles3D>("Embers").Position = _inGehennom
            ? new Vector3(0, 0.22f, 0.30f) : new Vector3(0, 0.16f, 0.1f);
        if (_inMines)
        {
            bracket.Mesh = _cageMesh ??= EnvMesh.LanternCage();
            bracket.Position = Vector3.Zero;
            bracket.CastShadow = GeometryInstance3D.ShadowCastingSetting.Off;
            flame.Mesh = _glassMesh ??= MakeBox(new Vector3(0.22f, 0.30f, 0.22f));
            flame.Position = new Vector3(0, 0, 0.26f);
            flame.MaterialOverride = _glassMaterial ??= new ShaderMaterial { Shader = new Shader { Code = LanternShaderCode } };
        }
        else
        {
            bracket.Mesh = _inGehennom ? _brazierMesh ??= EnvMesh.Brazier() : _bracketMesh ??= MakeBox(new Vector3(0.08f, 0.28f, 0.14f));
            bracket.Position = _inGehennom ? Vector3.Zero : new Vector3(0, -0.12f, 0.07f);
            bracket.CastShadow = _inGehennom ? GeometryInstance3D.ShadowCastingSetting.Off : GeometryInstance3D.ShadowCastingSetting.On;
            flame.Mesh = _torchFlameMesh ??= EnvMesh.TorchFlame();
            flame.Position = _inGehennom ? new Vector3(0, -0.04f, 0.30f) : new Vector3(0, 0.02f, 0.1f);
            flame.MaterialOverride = _torchFlameMaterial ??= new ShaderMaterial { Shader = new Shader { Code = TorchFlameShaderCode } };
        }
    }

    private Node3D GetTorch(int i)
    {
        while (Torches.Count <= i)
        {
            var t = new Node3D();
            var bracket = new MeshInstance3D
            {
                Name = "Bracket",
            };
            t.AddChild(bracket);

            var flame = new MeshInstance3D
            {
                Name = "Flame",
                ExtraCullMargin = 0.04f,
                CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
            };
            t.AddChild(flame);

            EnsureEmberResources();
            var embers = new GpuParticles3D
            {
                Name = "Embers",
                Amount = 8,
                Lifetime = 1.4f,
                Randomness = 0.4f,
                LocalCoords = false,
                Emitting = false,
                CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
                VisibilityAabb = new Aabb(new Vector3(-1.2f, -0.4f, -1.2f), new Vector3(2.4f, 2.6f, 2.4f)),
                ProcessMaterial = _emberProcessMat,
                DrawPass1 = _emberMesh,
            };
            t.AddChild(embers);
            DressTorch(t);
            _torchEmbers.Add(embers);

            AddChild(t);
            Torches.Add(t);
        }
        return Torches[i];
    }

    private ImageTexture SoftDotTexture()
    {
        if (_softDotTex != null)
            return _softDotTex;
        const int n = 16;
        var img = Image.CreateEmpty(n, n, false, Image.Format.Rgba8);
        for (int y = 0; y < n; y++)
        {
            for (int x = 0; x < n; x++)
            {
                var p = new Vector2(x + 0.5f, y + 0.5f) / n * 2.0f - Vector2.One;
                float r = p.Length();
                float a = 1.0f - Mathf.SmoothStep(0.15f, 1.0f, r);
                img.SetPixel(x, y, new Color(1, 1, 1, a * a));
            }
        }
        _softDotTex = ImageTexture.CreateFromImage(img);
        return _softDotTex;
    }

    private void EnsureEmberResources()
    {
        if (_emberProcessMat != null)
            return;

        var grad = new Gradient
        {
            Offsets = new[] { 0.0f, 0.25f, 0.7f, 1.0f },
            Colors = new[]
            {
                new Color(1.0f, 0.92f, 0.55f, 1.0f),
                new Color(1.0f, 0.55f, 0.15f, 0.95f),
                new Color(0.85f, 0.22f, 0.04f, 0.55f),
                new Color(0.4f, 0.06f, 0.01f, 0.0f),
            },
        };
        var curve = new Curve();
        curve.AddPoint(new Vector2(0.0f, 1.0f));
        curve.AddPoint(new Vector2(0.6f, 0.75f));
        curve.AddPoint(new Vector2(1.0f, 0.0f));

        _emberProcessMat = new ParticleProcessMaterial
        {
            EmissionShape = ParticleProcessMaterial.EmissionShapeEnum.Box,
            EmissionBoxExtents = new Vector3(0.05f, 0.03f, 0.05f),
            Direction = Vector3.Up,
            Spread = 28.0f,
            InitialVelocityMin = 0.25f,
            InitialVelocityMax = 0.62f,
            Gravity = new Vector3(0.0f, 0.22f, 0.0f),
            DampingMin = 0.1f,
            DampingMax = 0.3f,
            TurbulenceEnabled = true,
            TurbulenceNoiseStrength = 0.45f,
            TurbulenceNoiseScale = 3.5f,
            TurbulenceNoiseSpeedRandom = 0.4f,
            TurbulenceInfluenceMin = 0.08f,
            TurbulenceInfluenceMax = 0.22f,
            ScaleMin = 0.45f,
            ScaleMax = 1.0f,
            ScaleCurve = new CurveTexture { Curve = curve },
            ColorRamp = new GradientTexture1D { Gradient = grad },
        };

        var mat = new StandardMaterial3D
        {
            ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded,
            Transparency = BaseMaterial3D.TransparencyEnum.Alpha,
            BlendMode = BaseMaterial3D.BlendModeEnum.Add,
            DepthDrawMode = BaseMaterial3D.DepthDrawModeEnum.Disabled,
            BillboardMode = BaseMaterial3D.BillboardModeEnum.Enabled,
            BillboardKeepScale = true,
            VertexColorUseAsAlbedo = true,
            AlbedoColor = new Color(2.4f, 1.8f, 1.0f, 1.0f),
            AlbedoTexture = SoftDotTexture(),
        };
        _emberMesh = new QuadMesh
        {
            Size = new Vector2(0.045f, 0.045f),
            Material = mat,
        };
    }

    private GpuParticles3D BuildAmbientDust()
    {
        var grad = new Gradient
        {
            Offsets = new[] { 0.0f, 0.2f, 0.78f, 1.0f },
            Colors = new[]
            {
                new Color(0.84f, 0.86f, 0.90f, 0.0f),
                new Color(0.84f, 0.86f, 0.90f, 0.32f),
                new Color(0.82f, 0.84f, 0.88f, 0.26f),
                new Color(0.80f, 0.82f, 0.86f, 0.0f),
            },
        };
        var proc = new ParticleProcessMaterial
        {
            EmissionShape = ParticleProcessMaterial.EmissionShapeEnum.Box,
            EmissionBoxExtents = new Vector3(7.5f, 0.85f, 7.5f),
            Direction = Vector3.Up,
            Spread = 180.0f,
            InitialVelocityMin = 0.02f,
            InitialVelocityMax = 0.06f,
            Gravity = new Vector3(0.0f, -0.015f, 0.0f),
            TurbulenceEnabled = true,
            TurbulenceNoiseStrength = 0.18f,
            TurbulenceNoiseScale = 2.2f,
            TurbulenceNoiseSpeedRandom = 0.25f,
            TurbulenceInfluenceMin = 0.05f,
            TurbulenceInfluenceMax = 0.15f,
            ScaleMin = 0.55f,
            ScaleMax = 1.2f,
            ColorRamp = new GradientTexture1D { Gradient = grad },
        };
        var mat = new StandardMaterial3D
        {
            ShadingMode = BaseMaterial3D.ShadingModeEnum.PerPixel,
            Transparency = BaseMaterial3D.TransparencyEnum.Alpha,
            DepthDrawMode = BaseMaterial3D.DepthDrawModeEnum.Disabled,
            BillboardMode = BaseMaterial3D.BillboardModeEnum.Enabled,
            BillboardKeepScale = true,
            VertexColorUseAsAlbedo = true,
            Roughness = 1.0f,
            SpecularMode = BaseMaterial3D.SpecularModeEnum.Disabled,
            AlbedoColor = new Color(0.92f, 0.90f, 0.86f, 0.55f),
            AlbedoTexture = SoftDotTexture(),
        };
        var mesh = new QuadMesh
        {
            Size = new Vector2(0.035f, 0.035f),
            Material = mat,
        };
        return new GpuParticles3D
        {
            Name = "AmbientDust",
            Amount = 72,
            Lifetime = 5.5f,
            Preprocess = 2.5f,
            Randomness = 0.5f,
            LocalCoords = false,
            Emitting = false,
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
            Position = new Vector3(0.0f, 0.9f, 0.0f),
            VisibilityAabb = new Aabb(new Vector3(-12.0f, -2.0f, -12.0f), new Vector3(24.0f, 6.0f, 24.0f)),
            ProcessMaterial = proc,
            DrawPass1 = mesh,
        };
    }

    /// <summary>A block of `mesh` drawn with `material`, or the block shader in `color` and `surface`.</summary>
    private void AddBlock(string blockName, Mesh mesh, Color color, float y, int surface = SurfFlat, Material? material = null)
    {
        Blocks[blockName] = new BlockLayer(this, blockName, mesh, material ?? MakeBlockMaterial(color, surface), y);
        _blockTransforms[blockName] = new List<Transform3D>();
    }

    /// <summary>A MultiMesh of `mesh` in `material`, `y` up, a colour per instance, its instances placed later.</summary>
    private MultiMeshInstance3D NewColouredInstances(Mesh mesh, Material material, float y)
    {
        var inst = BlockLayer.NewInstances(mesh, material, customData: true);
        inst.Position = new Vector3(0, y, 0);
        AddChild(inst);
        return inst;
    }

    private void SetAccent(string blockName, Color accent, float metal, float rough, Color accent2, float metal2, float rough2)
    {
        var m = (ShaderMaterial)Blocks[blockName].Material;
        m.SetShaderParameter("accent", accent);
        m.SetShaderParameter("accent_metal", metal);
        m.SetShaderParameter("accent_rough", rough);
        m.SetShaderParameter("accent2", accent2);
        m.SetShaderParameter("accent2_metal", metal2);
        m.SetShaderParameter("accent2_rough", rough2);
    }

    private void SetWaterRings(string blockName, float strength, Vector2 origin, float radius)
    {
        var m = (ShaderMaterial)Blocks[blockName].Material;
        m.SetShaderParameter("ring_strength", strength);
        m.SetShaderParameter("ring_origin", origin);
        m.SetShaderParameter("ring_radius", radius);
    }

    /// <summary>A block drawn with its own effect shader (falling water, flames): no shadows.</summary>
    private void AddFxBlock(string blockName, Mesh mesh, Shader shader, float y)
    {
        AddBlock(blockName, mesh, Colors.White, y, material: new ShaderMaterial { Shader = shader });
        Blocks[blockName].CastShadow = GeometryInstance3D.ShadowCastingSetting.Off;
    }

    private static BoxMesh MakeBox(Vector3 size, Vector3I subdiv = default) => new()
    {
        Size = size,
        SubdivideWidth = subdiv.X,
        SubdivideHeight = subdiv.Y,
        SubdivideDepth = subdiv.Z,
    };

    private static CylinderMesh MakeCylinder(float r, float h) => new()
    {
        TopRadius = r * 0.4f,
        BottomRadius = r,
        Height = h,
        RadialSegments = 12,
        Rings = 0,
    };

    private ShaderMaterial MakeBlockMaterial(Color color, int surface)
    {
        _blockShader ??= new Shader { Code = BlockShaderCode };
        var m = new ShaderMaterial { Shader = _blockShader };
        m.SetShaderParameter("base", color);
        m.SetShaderParameter(SurfaceParameter, surface);
        m.SetShaderParameter("wall_height", WallH);
        m.SetShaderParameter(GlowInViewParameter, GlowInView);
        m.SetShaderParameter(GlowRememberedParameter, GlowRemembered);
        m.SetShaderParameter(RememberedShadeParameter, RememberedShade);
        var fill = ColdFill * ColdFillStrength;
        m.SetShaderParameter(ColdFillParameter, new Vector3(fill.R, fill.G, fill.B));
        return m;
    }

    private static StandardMaterial3D MakeMaterial(Color color) => new()
    {
        AlbedoColor = color,
        Roughness = 0.9f,
    };

    private void InitItems()
    {
        var itemMat = new ShaderMaterial { Shader = new Shader { Code = ItemShaderCode } };
        foreach (var kind in ItemMesh.ItemChars.Values)
        {
            Items[kind] = NewColouredInstances(ItemMesh.Build(kind), itemMat, ItemY);
        }

        var orbMesh = new PlaneMesh
        {
            Size = new Vector2(ItemOrbRadius * 3.0f, ItemOrbRadius * 3.0f),
            CenterOffset = new Vector3(0.0f, ItemY + 0.012f - ItemOrbY, 0.0f),
        };
        var orbMat = new ShaderMaterial { Shader = new Shader { Code = ItemOrbShaderCode } };
        ItemOrbs = NewColouredInstances(orbMesh, orbMat, ItemOrbY);
        ItemOrbs.CastShadow = GeometryInstance3D.ShadowCastingSetting.Off;
    }

    public static Color ItemCustomData(int colorIdx, bool seen)
    {
        var c = NetHackPalette.At(colorIdx).SrgbToLinear();
        return new Color(c.R, c.G, c.B, seen ? 1.0f : 0.0f);
    }

    private void FillItems()
    {
        foreach (var kv in Items)
        {
            var mm = kv.Value.Multimesh;
            if (!_itemSpots.TryGetValue(kv.Key, out var spots) || spots.Count == 0)
            {
                mm.InstanceCount = 0;
                continue;
            }
            mm.InstanceCount = spots.Count;
            for (int j = 0; j < spots.Count; j++)
            {
                var sp = spots[j];
                float yaw = Mathf.Lerp(-0.55f, 0.55f, Mathf.PosMod(sp.X * 0.37f + sp.Y * 0.61f, 1.0f));
                mm.SetInstanceTransform(j, new Transform3D(Basis.FromEuler(new Vector3(0.0f, yaw, 0.0f)), GroundAt(sp.X, sp.Y)));
                mm.SetInstanceCustomData(j, ItemCustomData(sp.ColorIdx, sp.Seen));
            }
        }

        var omm = ItemOrbs.Multimesh;
        omm.InstanceCount = _orbSpots.Count;
        for (int j = 0; j < _orbSpots.Count; j++)
        {
            var sp = _orbSpots[j];
            omm.SetInstanceTransform(j, new Transform3D(Basis.Identity, GroundAt(sp.X, sp.Y)));
            omm.SetInstanceCustomData(j, ItemCustomData(sp.ColorIdx, sp.Seen));
        }
    }
}
