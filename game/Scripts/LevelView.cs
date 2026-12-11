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
    private static readonly Color DoorColor = new(0.45f, 0.28f, 0.12f);
    private static readonly Color WaterColor = new(0.1f, 0.25f, 0.6f);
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
    public const float FogFade = 0.4f;

    public const float HeroStep = 0.16f;
    public const float HeroWalkMax = 1.5f;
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
    public const float DyingReach = 3.0f;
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
varying float local_y;
varying flat vec2 tile_c; // the instance's Tile centre, for per-stone hashes

{{NoiseCode}}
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

// Corridor ground: continuous packed earth with exposed stone (shade, height, stone mask).
vec3 surf_corridor(vec2 wp_xz, float wall_d, float pixel_size) {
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

// Animated water: dual scrolling ripples, caustic interference, and fine height shimmer.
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
	vec2 flow = vec2(TIME * 0.08, TIME * 0.05);
	vec2 warp = vec2(noise(wp.xz * 1.35 + flow), noise(wp.xz * 1.35 - flow + vec2(4.3, 2.1))) - 0.5;
	float crust_n = noise((wp.xz + warp * 0.65) * 2.0 + flow * 0.5);
	float crack_n = abs(noise((wp.xz + warp * 0.85) * 2.8 - flow * 0.7) - 0.5) * 2.0;
	float vein = 1.0 - smoothstep(0.04, 0.24, crack_n);
	float pool = 1.0 - smoothstep(0.20, 0.50, crust_n);
	float pulse = 0.88 + 0.12 * sin(TIME * 1.8 + wp.x * 0.9 + wp.z * 1.3);
	float heat = clamp(max(vein, pool * 0.78) * pulse, 0.0, 1.0);
	float grain = noise(wp.xz * 9.0 + warp * 0.4);
	float h = (1.0 - heat) * 0.022 + 0.005 * grain;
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
		if (ly >= wall_height * 0.5 - 0.03 && n_base.y > 0.1) return true;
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

void vertex() {
	local_y = VERTEX.y;
	wpos = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xyz;
	wnrm = normalize((MODEL_MATRIX * vec4(NORMAL, 0.0)).xyz);
	tile_c = MODEL_MATRIX[3].xz;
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
	float pixel_size = surface == SURF_CORRIDOR ? max(length(dFdx(wpos.xz)), length(dFdy(wpos.xz))) : 0.0;
	if (is_hidden(wpos, wnrm, local_y)) {
		ALBEDO = vec3(0.0);
		EMISSION = vec3(0.0);
		SPECULAR = 0.0;
		METALLIC = 0.0;
		ROUGHNESS = 1.0;
	} else {
		vec3 n_world = wnrm;
		if (surface == SURF_ROCK) { // wobbled faces: rebuild the normal from the moved geometry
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
		float water_fine = 0.5;
		if (surface == SURF_FLOOR) fhg = surf_floor(wpos, COLOR, crack, mold, cell_h);
		else if (surface == SURF_WALL) fhg = surf_wall(top, wpos, COLOR, crack, mold, cell_h);
		else if (surface == SURF_CORRIDOR) fhg = surf_corridor(wpos.xz, rock_wall_dist(wpos.xz), pixel_size);
		else if (surface == SURF_DOOR) {
			fhg = surf_door(uv, wpos, COLOR, mold);
			iron = COLOR.b;
		}
		else if (surface == SURF_ROCK) fhg = vec3(surf_rock(wpos, n_world), 0.5);
		else if (surface == SURF_WATER) fhg = surf_water(wpos, water_fine);
		else if (surface == SURF_LAVA) fhg = surf_lava(wpos);
		if (surface >= SURF_FLOOR && surface <= SURF_LAVA) { // surfaces with height
			float h = fhg.y;
			vec3 dpdx = dFdx(VERTEX), dpdy = dFdy(VERTEX);
			float hx = dFdx(h), hy = dFdy(h);
			vec3 r1 = cross(dpdy, NORMAL), r2 = cross(NORMAL, dpdx);
			float det = dot(dpdx, r1);
			if (abs(det) > 1e-6) {
				NORMAL = normalize(abs(det) * NORMAL - sign(det) * (hx * r1 + hy * r2));
			}
		}
		vec2 fuv = clamp((wpos.xz + 0.5) / MAP_SIZE, vec2(0.001), vec2(0.999));
		vec2 fog = mix(texture(fog_was, fuv).rg, texture(fog_now, fuv).rg, fog_blend);
		float in_view = smoothstep(0.15, 0.85, fog.r);
		float lit = fog.g;
		if (surface == SURF_WATER) {
			float ripple = fhg.x;
			float caustic = fhg.z;
			float depth_n = noise(wpos.xz * 0.9 + vec2(3.7, 8.1));
			vec3 deep = base * vec3(0.45, 0.62, 0.88);
			vec3 shallow = base * vec3(0.85, 1.35, 1.48);
			vec3 c = mix(deep, shallow, clamp(ripple * 0.65 + depth_n * 0.25 + caustic * 0.45, 0.0, 1.0));
			c += vec3(0.24, 0.45, 0.62) * caustic * 0.55;
			float ndv = clamp(dot(normalize(NORMAL), normalize(VIEW)), 0.0, 1.0);
			float fresnel = pow(1.0 - ndv, 3.0);
			ALBEDO = c * mix(remembered_shade, 1.0, in_view);
			ROUGHNESS = mix(0.08, 0.22, 1.0 - water_fine);
			SPECULAR = 0.85;
			EMISSION = c * mix(glow_remembered, glow_in_view, in_view);
			EMISSION += (vec3(0.14, 0.30, 0.44) * caustic + vec3(0.10, 0.18, 0.28) * fresnel) * in_view;
			EMISSION += c * cold_fill * lit * mix(remembered_shade, 1.0, in_view);
		} else if (surface == SURF_LAVA) {
			float grain = fhg.x;
			float heat = fhg.z;
			vec3 crust = vec3(0.09, 0.06, 0.06) * (0.78 + 0.44 * grain);
			vec3 magma = mix(vec3(0.92, 0.18, 0.02), vec3(1.0, 0.72, 0.18), smoothstep(0.35, 0.95, heat));
			vec3 c = mix(crust, magma, heat);
			ALBEDO = c * mix(remembered_shade, 1.0, in_view);
			ROUGHNESS = mix(0.88, 0.28, heat);
			SPECULAR = mix(0.25, 0.60, heat);
			float hdr = mix(0.06, 2.7, heat * heat);
			EMISSION = magma * hdr * mix(0.22, 1.0, in_view);
			EMISSION += crust * mix(glow_remembered, glow_in_view, in_view) * (1.0 - heat);
		} else {
			vec3 tint = (surface == SURF_FLOOR || surface == SURF_WALL) ? stone_tint(base, cell_h) : base;
			if (surface == SURF_CORRIDOR) {
				vec3 stone = dot(base, vec3(0.2126, 0.7152, 0.0722)) * vec3(1.05, 1.08, 1.13);
				tint = mix(tint, stone, fhg.z);
			}
			int role = surface == SURF_FLAT ? (COLOR.r < 0.12 ? 1 : (COLOR.r < 0.5 ? 2 : 0)) : 0;
			if (role == 1) tint = accent;
			else if (role == 2) tint = accent2;
			tint = mix(tint, vec3(dot(base, vec3(0.333))), 0.75 * iron);
			vec3 c = tint * fhg.x;
			c = mix(c, vec3(0.16, 0.23, 0.12) * (0.65 + 0.5 * fhg.z), mold * 0.65);
			c = grime(c, wpos, top);
			ALBEDO = c * mix(remembered_shade, 1.0, in_view);
			if (surface == SURF_FLOOR || surface == SURF_WALL) {
				float stone_r = mix(0.58, 0.82, fhg.z);
				ROUGHNESS = mix(0.96, mix(stone_r, 0.94, max(crack, mold * 0.6)), COLOR.r);
				SPECULAR = mix(0.15, 0.45 * (1.0 - 0.5 * crack), COLOR.r);
			} else if (surface == SURF_CORRIDOR || surface == SURF_ROCK) {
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
			if (surface == SURF_FLOOR) ROUGHNESS = mix(ROUGHNESS, 0.32, wet_at(wpos));
			EMISSION = c * mix(glow_remembered, glow_in_view, in_view);
			EMISSION += c * cold_fill * lit * mix(remembered_shade, 1.0, in_view);
			EMISSION *= mix(unlit_glow_scale, 1.0, lit);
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
render_mode unshaded, blend_add, depth_draw_never, cull_disabled, shadows_disabled;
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
	vec3 c = mix(vec3(0.20, 0.42, 0.62), vec3(0.75, 0.90, 1.0), smoothstep(0.55, 0.95, strands * 0.6 + fine * 0.5));
	ALBEDO = c * mix(0.25, 1.0, vis);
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

    private struct LightState
    {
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
                    _hero.Position = HeroPosition();
                PlayAnim(_heroAnim, "idle");
            }
        }
    }

    public CombatFx Fx { get; private set; } = null!;

    public Dictionary<string, MultiMeshInstance3D> Blocks { get; } = new();
    public List<Label3D> Cards { get; } = new();
    public Dictionary<string, PackedScene?> ModelScenes { get; } = new();
    public Dictionary<string, List<Node3D>> Models { get; } = new();
    private readonly Dictionary<string, List<Node3D>> _corpses = new();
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
    public byte[] KnownTerrain => _known;
    public float GetLightBaseEnergy(int index) => _lightStates[index].BaseEnergy;
    public float GetLightUp(int index) => _lightStates[index].Up;

    /// <summary>For tests: what a block's material tells the block shader; null for a block with its own shader (stairs
    /// arrows, the fx_ streams and flames).</summary>
    public BlockLook? BlockLookOf(string block)
    {
        if (Blocks[block].MaterialOverride is not ShaderMaterial m || m.Shader != _blockShader)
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
    private Node3D _heroBody = null!;
    private PackedScene? _heroScene;
    private AnimationPlayer? _heroAnim;
    private Vector2I _heroTile = new(-1, -1);
    private Tween? _heroTween;
    private readonly Dictionary<Vector3, float> _previousLightFade = new();
    private ImageTexture? _fogNow;
    private ImageTexture? _fogWas;
    private Image? _fogImg;
    private float _fogBlend = 1.0f;
    private ImageTexture? _visMask;
    private Vector2I _level = new(-1, -1);
    private byte[] _known = Array.Empty<byte>();
    private readonly Dictionary<Vector2I, byte[]> _knownByLevel = new();
    private readonly Dictionary<Vector2I, Dictionary<int, int>> _featureCharsByLevel = new();
    private Dictionary<int, int> _featureChars = new();
    private bool _sameLevel;
    private readonly Dictionary<Vector2I, Node3D> _tileModels = new();
    private readonly HashSet<Vector2I> _corpseTiles = new();
    private int _lastHp = -1;

    // Reusable per-apply scratch collections
    private readonly Dictionary<string, List<Transform3D>> _blockTransforms = new();
    private readonly Dictionary<string, List<ItemSpot>> _itemSpots = new();
    private readonly List<ItemSpot> _orbSpots = new();
    private readonly Dictionary<string, int> _modelsUsed = new();
    private readonly Dictionary<string, int> _corpsesUsed = new();
    private readonly HashSet<Vector2I> _killedTiles = new();

    public override void _Ready()
    {
        _poolMist = new PoolMist(this);
        Fx = new CombatFx { Name = "CombatFx" };
        AddChild(Fx);

        AddBlock("wall", WallMesh.Build(WallH, WallCourses), WallColor, WallH / 2.0f, SurfWall);
        AddBlock("front_wall", WallMesh.Build(FrontWallH, 1), WallColor, FrontWallH / 2.0f, SurfWall);
        ((ShaderMaterial)Blocks["front_wall"].MaterialOverride).SetShaderParameter("wall_height", FrontWallH);
        AddBlock("floor", EnvMesh.Floor(), new Color(0.42f, 0.4f, 0.37f), -0.05f, SurfFloor);
        for (int i = 0; i < DebrisMeshes.Length; i++)
        {
            bool slab = i >= StoneVariants;
            var tint = slab ? new Color(0.47f, 0.44f, 0.39f) : new Color(0.35f, 0.33f, 0.30f);
            AddBlock(DebrisMeshes[i], EnvMesh.FloorFragment(i, slab), tint, 0);
            var material = (ShaderMaterial)Blocks[DebrisMeshes[i]].MaterialOverride;
            material.SetShaderParameter("unlit_glow_scale", 0.65f);
        }
        AddBlock("corridor", MakeBox(new Vector3(1, 0.08f, 1)), new Color(0.3f, 0.27f, 0.22f), -0.04f, SurfCorridor);
        AddBlock("rock", MakeBox(new Vector3(1, WallH, 1), new Vector3I(5, 2, 5)), RockColor, WallH / 2.0f, SurfRock);
        AddBlock("front_rock", MakeBox(new Vector3(1, FrontWallH, 1), new Vector3I(5, 1, 5)), RockColor, FrontWallH / 2.0f, SurfRock);
        ((ShaderMaterial)Blocks["front_rock"].MaterialOverride).SetShaderParameter("rock_top_wobble", 0.03f);
        ((ShaderMaterial)Blocks["rock"].MaterialOverride).SetShaderParameter("rock_height", WallH);
        ((ShaderMaterial)Blocks["front_rock"].MaterialOverride).SetShaderParameter("rock_height", FrontWallH);
        AddBlock("door", EnvMesh.Door(DoorH, 2), DoorColor, DoorH / 2.0f, SurfDoor);
        AddBlock("front_door", EnvMesh.Door(FrontDoorH, 1), DoorColor, FrontDoorH / 2.0f, SurfDoor);
        ((ShaderMaterial)Blocks["front_door"].MaterialOverride).SetShaderParameter("is_front_door", true);
        AddBlock("stairs_up", EnvMesh.StairsUp(), new Color(0.6f, 0.57f, 0.52f), -EnvMesh.StairsBase);
        AddBlock("stairs_down", EnvMesh.StairsDown(), new Color(0.56f, 0.53f, 0.49f), 0.01f);
        AddBlock("feature", EnvMesh.Altar(), new Color(0.66f, 0.64f, 0.62f), -EnvMesh.FeatureBase); // altar, and any unknown feature
        SetAccent("feature", new Color(0.42f, 0.05f, 0.07f), 0.0f, 0.9f, new Color(0.86f, 0.80f, 0.64f), 0.0f, 0.55f); // cloth, wax
        AddBlock("fountain", EnvMesh.Fountain(), new Color(0.56f, 0.57f, 0.60f), -EnvMesh.FeatureBase);
        AddBlock("fountain_water", EnvMesh.FountainWater(), WaterColor, 0.0f, SurfWater);
        SetWaterRings("fountain_water", 1.0f, Vector2.Zero, EnvMesh.FountainSpoutLanding); // where the spouts land
        AddBlock("throne", EnvMesh.Throne(), new Color(0.78f, 0.58f, 0.22f), -EnvMesh.FeatureBase);
        SetAccent("throne", new Color(0.45f, 0.04f, 0.06f), 0.0f, 0.85f, new Color(0.42f, 0.41f, 0.40f), 0.0f, 0.9f); // velvet, dais
        AddBlock("sink", EnvMesh.Sink(), new Color(0.62f, 0.64f, 0.66f), -EnvMesh.FeatureBase);
        SetAccent("sink", new Color(0.72f, 0.55f, 0.30f), 0.85f, 0.32f, new Color(0.1f, 0.1f, 0.1f), 0.0f, 0.9f); // brass tap
        AddBlock("sink_water", EnvMesh.SinkWater(), new Color(0.12f, 0.27f, 0.55f), 0.0f, SurfWater);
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
        AddBlock("water", MakeBox(new Vector3(1, WaterThickness, 1), new Vector3I(4, 0, 4)),
            WaterColor, WaterCenterY, SurfWater);
        AddBlock("lava", MakeBox(new Vector3(1, WaterThickness, 1), new Vector3I(4, 0, 4)), new Color(0.9f, 0.3f, 0.05f), WaterCenterY, SurfLava);

        foreach (var kv in FlatFinish)
        {
            var mat = (ShaderMaterial)Blocks[kv.Key].MaterialOverride;
            mat.SetShaderParameter("flat_roughness", kv.Value.X);
            mat.SetShaderParameter("flat_specular", kv.Value.Y);
        }
        ((ShaderMaterial)Blocks["throne"].MaterialOverride).SetShaderParameter("flat_metal", 0.75f); // gilt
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

    public Vector3 HeroPosition() => TileCentre(_heroTile);

    public Vector3 HeroDrawnPosition() => _hero.Position;

    /// <summary>The Tile under a screen point, on the ground plane; null off the map.</summary>
    public TilePos? TileAt(Camera3D cam, Vector2 screen)
    {
        var o = cam.ProjectRayOrigin(screen);
        var d = cam.ProjectRayNormal(screen);
        if (Mathf.Abs(d.Y) < 0.0001f)
            return null;
        var p = o + d * (-o.Y / d.Y);
        var t = new TilePos(Mathf.RoundToInt(p.X), Mathf.RoundToInt(p.Z));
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
        var terrain = s.Terrain;
        var flags = s.Flags;
        _heroTile = new Vector2I(s.Hero.X, s.Hero.Y);
        bool changed = LevelChanged(s);
        _sameLevel = !changed;

        var events = s.Events;
        if (changed)
        {
            ForgetEffects();
            _poolMist.Clear();
        }
        else
        {
            TakeDying(events, s.Monsters);
        }

        byte[] prevKnown = changed
            ? (_knownByLevel.TryGetValue(_level, out var saved) ? saved : Array.Empty<byte>())
            : _known;
        _known = MergeTerrain(prevKnown, terrain);
        ClearHeroTile();
        _knownByLevel[_level] = _known;

        RememberFeatures(s, changed);
        BuildBlocks(_known, flags);
        _poolMist.Rebuild(_known, flags, WaterCenterY + WaterThickness / 2f);
        ApplyFog(_known, flags, changed);
        BuildCards(s, events);
        BuildLights(_known, flags, s.Lights);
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
            Fx.Word(HeroPosition(), $"-{_lastHp - hp}", HpDropColor);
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
            var m = DyingModel(tile, e.Mon, monsters);
            if (m == null)
                continue;

            foreach (var pool in Models.Values)
                pool.Remove(m);

            Vector2I? foundKey = null;
            foreach (var kv in _tileModels)
            {
                if (kv.Value == m)
                {
                    foundKey = kv.Key;
                    break;
                }
            }
            if (foundKey.HasValue)
                _tileModels.Remove(foundKey.Value);

            CombatFx.KillMetaTween(m, CombatFx.WalkTweenMeta);

            m.Position = TileCentre(tile);
            if (Dying.TryGetValue(tile, out var old) && IsInstanceValid(old))
                old.QueueFree();
            Dying[tile] = m;
            var capturedTile = tile;
            var capturedM = m;
            m.TreeExiting += () => ForgetDying(capturedTile, capturedM);
        }
    }

    private Node3D? DyingModel(Vector2I tile, int mon, int[] monsters)
    {
        if (_tileModels.TryGetValue(tile, out var m) && (mon < 0 || m.GetMeta(MonMeta, -1).AsInt32() == mon))
            return m;
        Node3D? best = null;
        float bestD = DyingReach + 0.01f;
        var tileV = new Vector2(tile.X, tile.Y);
        foreach (var kv in _tileModels)
        {
            var t = kv.Key;
            var c = kv.Value;
            if (c.GetMeta(MonMeta, -1).AsInt32() != mon || monsters[t.Y * MapConstants.Cols + t.X] == mon)
                continue;
            float d = new Vector2(t.X, t.Y).DistanceTo(tileV);
            if (d < bestD)
            {
                best = c;
                bestD = d;
            }
        }
        return best;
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
        foreach (var pool in _corpses.Values)
        {
            foreach (var c in pool)
                HideCorpse(c);
        }
    }

    private static void HideCorpse(Node3D c)
    {
        if (CombatFx.KillMetaTween(c, RevealMeta))
            c.RemoveMeta(RevealMeta);
        c.Visible = false;
    }

    private void PlaceHero(bool changed, float stepTime)
    {
        var to = HeroPosition();
        var from = _hero.Position;
        StopHeroTween();
        if (!_animateMovement || changed || !_hero.Visible || from.DistanceTo(to) > HeroWalkMax)
        {
            bool teleported = !changed && _hero.Visible && from.DistanceTo(to) > HeroWalkMax;
            _hero.Position = to;
            if (from.DistanceTo(to) > 0.001f && !changed && _hero.Visible)
                _heroBody.LookAt(_heroBody.GlobalPosition + (to - from), Vector3.Up, true);
            if (teleported && _heroScene != null)
                Fx.SpawnDissolveEcho(_heroScene, from, to - from, VanishTrailColor);
            PlayAnim(_heroAnim, "idle");
        }
        else if (from.DistanceTo(to) > 0.001f)
        {
            _heroBody.LookAt(_heroBody.GlobalPosition + (to - from), Vector3.Up, true);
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

    private const int StoneVariants = 3;
    private static readonly string[] DebrisMeshes = { "loose_stones", "stone_chip", "stone_chunk", "fallen_tile", "slab_shard" };

    private void PlaceFloorDebris(byte[] terrain, int x, int y, long hash)
    {
        var wall = Vector2.Zero;
        foreach (var direction in WallDirections)
        {
            if (MapConstants.TerrainAt(terrain, x + direction.X, y + direction.Y) == TerrainKind.Wall)
                wall += new Vector2(direction.X, direction.Y);
        }
        if ((hash >> 6) % 100 >= (wall == Vector2.Zero ? 6 : 25))
            return;

        var rng = new System.Random(unchecked((int)(hash ^ (hash >> 32))));
        var edge = wall == Vector2.Zero ? Vector2.FromAngle(rng.NextSingle() * Mathf.Tau) : wall.Normalized();
        var anchor = edge * (0.18f + rng.NextSingle() * 0.13f);
        bool collapse = rng.Next(4) == 0;
        int count = collapse ? rng.Next(3, 8) : rng.Next(1, 4);
        for (int i = 0; i < count; i++)
        {
            bool slab = collapse && (i == 0 || rng.Next(4) == 0);
            int variant = slab ? rng.Next(StoneVariants, DebrisMeshes.Length) : rng.Next(StoneVariants);
            float scale = i == 0 ? 0.78f + rng.NextSingle() * 0.4f : 0.32f + rng.NextSingle() * 0.44f;
            var offset = anchor + Vector2.FromAngle(rng.NextSingle() * Mathf.Tau) * (i == 0 ? 0 : 0.09f + rng.NextSingle() * 0.15f);
            AddDebrisPiece(DebrisMeshes[variant], x, y, offset, Vector3.One * scale, slab ? EnvMesh.DebrisSlabReach : EnvMesh.DebrisStoneReach, rng);
        }
    }

    private void AddDebrisPiece(string mesh, int x, int y, Vector2 offset, Vector3 scale,
        float radius, System.Random rng)
    {
        float limit = 0.49f - radius * Mathf.Max(scale.X, scale.Z);
        offset = offset.Clamp(Vector2.One * -limit, Vector2.One * limit);
        var basis = new Basis(Vector3.Up, rng.NextSingle() * Mathf.Tau) * Basis.FromScale(scale);
        _blockTransforms[mesh].Add(new Transform3D(basis, new Vector3(x + offset.X, 0, y + offset.Y)));
    }

    private void PlaceCorridorDebris(byte[] terrain, int x, int y, long hash)
    {
        var rng = new System.Random(unchecked((int)(hash ^ (hash >> 32))));
        if (rng.Next(10) == 0)
            return;

        // A straight can have rock on both sides. Pick a bank instead of averaging them.
        var bank = WallDirections[rng.Next(WallDirections.Length)];
        int banks = 0;
        foreach (var direction in WallDirections)
        {
            var neighbour = MapConstants.TerrainAt(terrain, x + direction.X, y + direction.Y);
            if (neighbour is TerrainKind.Stone or TerrainKind.None or TerrainKind.Wall && rng.Next(++banks) == 0)
                bank = direction;
        }

        Vector2 normal = bank;
        var along = normal.Orthogonal();
        bool rockfall = rng.Next(4) == 0;
        int count = rockfall ? rng.Next(9, 17) : rng.Next(3, 9);
        float centre = rng.NextSingle() * 0.5f - 0.25f;
        for (int i = 0; i < count; i++)
        {
            bool large = rockfall && i < 2;
            bool slab = large || rng.Next(5) == 0;
            int variant = slab ? rng.Next(StoneVariants, DebrisMeshes.Length) : rng.Next(StoneVariants);
            float length = large ? 0.8f + rng.NextSingle() * 0.4f : 0.25f + rng.NextSingle() * 0.53f;
            // Gravel, narrow splinters and flat flakes have different silhouettes in torchlight.
            var scale = length * new Vector3(1f, 0.45f + rng.NextSingle() * 0.8f, 0.38f + rng.NextSingle() * 0.68f);
            float across = 0.13f + rng.NextSingle() * 0.31f;
            if (!rockfall && rng.Next(3) == 0)
                across = -across;
            float drift = rockfall ? centre + (rng.NextSingle() - 0.5f) * 0.50f : rng.NextSingle() - 0.5f;
            AddDebrisPiece(DebrisMeshes[variant], x, y, normal * across + along * drift, scale,
                slab ? EnvMesh.DebrisSlabReach : EnvMesh.DebrisStoneReach, rng);
        }
    }

    private static readonly Vector2I[] WallDirections = { Vector2I.Left, Vector2I.Right, Vector2I.Up, Vector2I.Down };

    private void BuildBlocks(byte[] terrain, byte[] flags)
    {
        foreach (var list in _blockTransforms.Values)
            list.Clear();

        for (int y = 0; y < MapConstants.Rows; y++)
        {
            for (int x = 0; x < MapConstants.Cols; x++)
            {
                var t = (TerrainKind)terrain[y * MapConstants.Cols + x];
                var at = new Transform3D(Basis.Identity, TileCentre(x, y));
                long h = ((long)x * 73856093L) ^ ((long)y * 19349663L);
                var tileRot = new Basis(Vector3.Up, (h & 3) * (Mathf.Pi * 0.5f));
                var rotated = new Transform3D(tileRot, at.Origin);

                switch (t)
                {
                    case TerrainKind.Wall:
                        _blockTransforms[IsFrontWall(terrain, x, y) ? "front_wall" : "wall"].Add(rotated);
                        break;
                    case TerrainKind.Floor:
                        PlaceFloorDebris(terrain, x, y, h);
                        goto case TerrainKind.Doorway;
                    case TerrainKind.Doorway:
                        _blockTransforms["floor"].Add(rotated);
                        break;
                    case TerrainKind.Corridor:
                        _blockTransforms["corridor"].Add(rotated);
                        PlaceCorridorDebris(terrain, x, y, h);
                        break;
                    case TerrainKind.DoorOpen:
                    case TerrainKind.DoorClosed:
                        _blockTransforms["floor"].Add(rotated);
                        string dk = IsFrontDoor(terrain, x, y) ? "front_door" : "door";
                        _blockTransforms[dk].Add(DoorTransform(terrain, x, y, t == TerrainKind.DoorOpen));
                        break;
                    case TerrainKind.StairsUp:
                        _blockTransforms["floor"].Add(rotated);
                        _blockTransforms["stairs_up"].Add(at);
                        _blockTransforms["arrow_up"].Add(new Transform3D(ArrowFacing, at.Origin));
                        break;
                    case TerrainKind.StairsDown: // the stairwell is its own floor: it opens downward
                        _blockTransforms["stairs_down"].Add(at);
                        _blockTransforms["arrow_down"].Add(new Transform3D(ArrowFacing * new Basis(Vector3.Back, Mathf.Pi), at.Origin));
                        break;
                    case TerrainKind.Feature:
                        _blockTransforms["floor"].Add(rotated);
                        var feature = FeatureAt(y * MapConstants.Cols + x);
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
                        string rk = RockKind(terrain, x, y, flags);
                        if (rk.Length > 0)
                        {
                            _blockTransforms[rk].Add(at);
                            _blockTransforms["corridor"].Add(at);
                        }
                        break;
                    case TerrainKind.Water:
                        _blockTransforms["water"].Add(at);
                        break;
                    case TerrainKind.Lava:
                        _blockTransforms["lava"].Add(at);
                        break;
                }
            }
        }

        foreach (var kv in Blocks)
        {
            var mm = kv.Value.Multimesh;
            var list = _blockTransforms[kv.Key];
            mm.InstanceCount = list.Count;
            for (int i = 0; i < list.Count; i++)
                mm.SetInstanceTransform(i, list[i]);
        }
    }

    private void ClearHeroTile()
    {
        var h = new TilePos(_heroTile.X, _heroTile.Y);
        if (h.InBounds && (TerrainKind)_known[h.Index] == TerrainKind.Stone)
            _known[h.Index] = (byte)TerrainKind.None;
    }

    public void Reset()
    {
        ForgetEffects();
        _poolMist.Clear();
        _lastHp = -1;
        var rot = _heroBody.Rotation;
        rot.Z = 0.0f;
        _heroBody.Rotation = rot;
        _level = new Vector2I(-1, -1);
        _known = Array.Empty<byte>();
        _heroLight.LightEnergy = HeroLightEnergy;
        _knownByLevel.Clear();
        _featureCharsByLevel.Clear();
        _featureChars = new Dictionary<int, int>();
    }

    /// <summary>
    /// Feature symbols (FeatureKinds.Of) per Tile of this Level, kept
    /// from when the Tile last showed its terrain, so an object dropped on an altar keeps it an altar.
    /// </summary>
    private void RememberFeatures(Snapshot s, bool changed)
    {
        if (changed || !_featureCharsByLevel.ContainsKey(_level))
        {
            if (!_featureCharsByLevel.TryGetValue(_level, out var d))
            {
                d = new Dictionary<int, int>();
                _featureCharsByLevel[_level] = d;
            }
            _featureChars = d;
        }
        var terrain = s.Terrain;
        var gclass = s.GClass;
        var chars = s.Chars;
        for (int i = 0; i < terrain.Length && i < chars.Length; i++)
        {
            if ((TerrainKind)terrain[i] == TerrainKind.Feature && (GlyphClass)gclass[i] == GlyphClass.Terrain)
                _featureChars[i] = chars[i];
        }
    }

    /// <summary>The feature remembered at a Tile; an altar until its symbol is known.</summary>
    private FeatureKind FeatureAt(int i) => _featureChars.TryGetValue(i, out int ch) ? FeatureKinds.Of(ch) : FeatureKind.Altar;

    private static string FeatureBlock(FeatureKind kind) => kind switch
    {
        FeatureKind.Fountain => "fountain",
        FeatureKind.Throne => "throne",
        FeatureKind.Sink => "sink",
        FeatureKind.Grave => "grave",
        _ => "feature",
    };

    public static byte[] MergeTerrain(byte[] known, byte[] terrain)
    {
        var outArr = (byte[])terrain.Clone();
        if (known.Length != terrain.Length)
            return outArr;
        for (int i = 0; i < outArr.Length; i++)
        {
            if (outArr[i] == (byte)TerrainKind.None)
                outArr[i] = known[i];
        }
        return outArr;
    }

    private bool LevelChanged(Snapshot s)
    {
        var key = new Vector2I(s.Dnum, s.Depth);
        bool changed = key != _level;
        _level = key;
        return changed;
    }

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

    public static bool IsFrontWall(byte[] terrain, int x, int y) => MapConstants.IsFrontWall(terrain, x, y);

    public static string RockKind(byte[] terrain, int x, int y, byte[]? flags = null)
    {
        if (MapConstants.TerrainAt(terrain, x, y) != TerrainKind.Stone)
            return "";
        if (flags != null && flags.Length == MapConstants.TileCount && !MapConstants.Known(flags, new TilePos(x, y).Index))
            return "";
        bool near = false;
        for (int dy = -1; dy <= 1; dy++)
        {
            for (int dx = -1; dx <= 1; dx++)
            {
                if (MapConstants.TerrainAt(terrain, x + dx, y + dy) == TerrainKind.Corridor)
                    near = true;
            }
        }
        if (!near)
            return "";
        if (IsFrontWall(terrain, x, y))
            return "front_rock";
        for (int dy = -1; dy <= 1; dy += 2)
        {
            for (int dx = -1; dx <= 1; dx += 2)
            {
                if (MapConstants.TerrainAt(terrain, x + dx, y) == TerrainKind.Corridor
                    && MapConstants.TerrainAt(terrain, x, y + dy) == TerrainKind.Corridor
                    && MapConstants.TerrainAt(terrain, x + dx, y + dy) != TerrainKind.Corridor)
                    return "front_rock";
            }
        }
        return "rock";
    }

    private static bool IsFrontDoor(byte[] terrain, int x, int y)
    {
        for (int dx = -1; dx <= 1; dx += 2)
        {
            if (MapConstants.TerrainAt(terrain, x + dx, y) == TerrainKind.Wall && IsFrontWall(terrain, x + dx, y))
                return true;
        }
        return false;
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
        _modelsUsed.Clear();
        _corpsesUsed.Clear();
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
                bool card = g is GlyphClass.Monster or GlyphClass.Object or GlyphClass.Effect
                    || (g == GlyphClass.Terrain && chars[i] == '^'); // stairs and features read as 3D; traps keep their Card
                var pos2 = new Vector2I(x, y);
                if (!card || pos2 == _heroTile)
                    continue;

                if (monsters[i] >= 0 && PlaceModel(monsters[i], x, y))
                    continue;

                bool isCorpse = false;
                if (g == GlyphClass.Object && i < glyphs.Length)
                {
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
                used++;
                l.Text = char.ConvertFromUtf32(chars[i]);
                var c = NetHackPalette.At(colors[i]);
                l.Modulate = MapConstants.CanSee(flags, i) ? c : c.Darkened(0.6f);
                l.Position = new Vector3(x, g != GlyphClass.Terrain ? 0.6f : 0.9f, y);
                l.Visible = true;
            }
        }

        for (int j = used; j < Cards.Count; j++)
            Cards[j].Visible = false;

        foreach (var kv in Models)
        {
            int count = _modelsUsed.GetValueOrDefault(kv.Key, 0);
            var pool = kv.Value;
            for (int j = count; j < pool.Count; j++)
                pool[j].Visible = false;
        }

        foreach (var kv in _corpses)
        {
            int count = _corpsesUsed.GetValueOrDefault(kv.Key, 0);
            var pool = kv.Value;
            for (int j = count; j < pool.Count; j++)
                HideCorpse(pool[j]);
        }

        FillItems();
    }

    private bool PlaceModel(int mon, int x, int y)
    {
        string id = SpeciesId(mon);
        var scene = ModelScenes[id];
        if (scene == null)
            return false;

        var pool = Models[id];
        int j = _modelsUsed.GetValueOrDefault(id, 0);
        _modelsUsed[id] = j + 1;
        var to = TileCentre(x, y);

        if (j >= pool.Count)
        {
            var m = scene.Instantiate<Node3D>();
            CombatFx.ApplyRim(m, isHero: false);
            AddChild(m);
            m.Position = to;
            m.Visible = false;
            pool.Add(m);
        }

        var model = pool[j];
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
                model.LookAt(hero, Vector3.Up, true);
            PlayAnim(anim, "idle");
        }

        model.Visible = true;
        model.SetMeta(MonMeta, mon);
        _tileModels[new Vector2I(x, y)] = model;
        return true;
    }

    /// <summary>
    /// A monster model walks (or, `dash`, darts) from where it is to `to`, facing its way, then idles; a walk still
    /// running on it stops first.
    /// </summary>
    private static void MoveModel(Node3D model, AnimationPlayer? anim, Vector3 to, bool dash)
    {
        var from = model.Position;
        model.LookAt(to, Vector3.Up, true);
        PlayAnim(anim, "walk");
        CombatFx.KillMetaTween(model, CombatFx.WalkTweenMeta);
        var tw = model.CreateTween();
        model.SetMeta(CombatFx.WalkTweenMeta, tw);
        var step = tw.TweenProperty(model, "position", to, dash ? MonsterDashTime : MonsterStepTime);
        if (dash)
            step.SetTrans(Tween.TransitionType.Expo).SetEase(Tween.EaseType.Out);
        tw.TweenCallback(Callable.From(() => PlayAnim(anim, "idle")));
    }

    /// <summary>A monster's key in <see cref="ModelScenes"/> and <see cref="Models"/>, and its model file's name.</summary>
    public static string ModelId(int mon) => NetHackBridgeClient.MonsterName(mon).Replace(' ', '_');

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
        if (!Models.ContainsKey(id))
            Models[id] = new List<Node3D>();
        return id;
    }

    private bool PlaceCorpse(int mon, int x, int y, bool seen, bool afterFall)
    {
        string id = SpeciesId(mon);
        var scene = ModelScenes[id];
        if (scene == null)
            return false;

        if (!_corpses.TryGetValue(id, out var pool))
        {
            pool = new List<Node3D>();
            _corpses[id] = pool;
        }
        int j = _corpsesUsed.GetValueOrDefault(id, 0);
        _corpsesUsed[id] = j + 1;
        if (j >= pool.Count)
            pool.Add(NewCorpse(scene));

        var c = pool[j];
        c.Position = TileCentre(x, y);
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
                    _previousLightFade[Lights[i].Position] = _lightStates[i].Up;

        int used = 0;
        foreach (var src in sources)
        {
            int idx = used++;
            EnsureLight(idx);
            SetLight(idx, new Vector3(src.X, 1.0f, src.Y), SourceColor, SourceEnergy, src.Radius + 2.0f, 0.8f, true, SourceVolumetricEnergy);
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
            _torchEmbers[k].Emitting = true;
            int idx = used++;
            EnsureLight(idx);
            bool litSideVisible = MapConstants.CanSee(flags, (w + d).Index);
            SetLight(idx, new Vector3(w.X, TorchFlameY + 0.1f, w.Y) + into * 0.8f,
                TorchColor, TorchEnergy, TorchRange, TorchAttenuation, shadowed.Contains(k), TorchVolumetricEnergy,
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
            if ((TerrainKind)terrain[i] != TerrainKind.Feature || FeatureAt(i) != FeatureKind.Altar)
                continue;
            int idx = used++;
            EnsureLight(idx);
            var p = TilePos.FromIndex(i);
            SetLight(idx, new Vector3(p.X, CandleLightY, p.Y - 0.1f), CandleColor, CandleEnergy, CandleRange, 1.4f, false, 0.0f);
        }
        for (int j = used; j < Lights.Count; j++)
        {
            Lights[j].Visible = false;
            _lightStates[j] = default;
        }
    }

    private void SetLight(int idx, Vector3 at, Color color, float energy, float reach, float attenuation,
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
            BaseColor = color,
            BaseEnergy = energy,
            Phase = Mathf.PosMod(at.X * 12.9898f + at.Z * 78.233f, Mathf.Tau),
            Up = _previousLightFade.GetValueOrDefault(at),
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

    public static float Flicker(float t, float phase) => LightLayout.Flicker(t, phase);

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
        if (_known.Length == 0)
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
            if (influence > strongest && HasTorchSight(hero, torch))
                strongest = influence;
        }
        return Mathf.Lerp(HeroLightEnergy, HeroLightNearTorch, strongest);
    }

    // Tiles are centered on integers. Walk the grid boundaries crossed by the light ray.
    private bool HasTorchSight(Vector2 from, Vector2 to)
    {
        int x = Mathf.FloorToInt(from.X + 0.5f), z = Mathf.FloorToInt(from.Y + 0.5f);
        int endX = Mathf.FloorToInt(to.X + 0.5f), endZ = Mathf.FloorToInt(to.Y + 0.5f);
        int stepX = Math.Sign(endX - x), stepZ = Math.Sign(endZ - z);
        var ray = to - from;
        while (x != endX || z != endZ)
        {
            float crossX = x == endX ? float.PositiveInfinity : (x + 0.5f * stepX - from.X) / ray.X;
            float crossZ = z == endZ ? float.PositiveInfinity : (z + 0.5f * stepZ - from.Y) / ray.Y;
            if (crossX == crossZ && (BlocksTorch(x + stepX, z) || BlocksTorch(x, z + stepZ)))
                return false;
            if (crossX <= crossZ)
                x += stepX;
            if (crossZ <= crossX)
                z += stepZ;
            if (BlocksTorch(x, z))
                return false;
        }
        return true;
    }

    private bool BlocksTorch(int x, int z) => MapConstants.TerrainAt(_known, x, z) is
        TerrainKind.None or TerrainKind.Stone or TerrainKind.Wall or TerrainKind.DoorClosed or TerrainKind.Tree;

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

    private Node3D GetTorch(int i)
    {
        while (Torches.Count <= i)
        {
            var t = new Node3D();
            var bracket = new MeshInstance3D
            {
                Mesh = MakeBox(new Vector3(0.08f, 0.28f, 0.14f)),
                Position = new Vector3(0, -0.12f, 0.07f),
                MaterialOverride = MakeMaterial(new Color(0.12f, 0.1f, 0.09f)),
            };
            t.AddChild(bracket);

            _torchFlameMesh ??= EnvMesh.TorchFlame();
            _torchFlameMaterial ??= new ShaderMaterial { Shader = new Shader { Code = TorchFlameShaderCode } };
            var flame = new MeshInstance3D
            {
                Name = "Flame",
                Mesh = _torchFlameMesh,
                Position = new Vector3(0, 0.02f, 0.1f),
                MaterialOverride = _torchFlameMaterial,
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
                Position = new Vector3(0, 0.16f, 0.1f),
                VisibilityAabb = new Aabb(new Vector3(-1.2f, -0.4f, -1.2f), new Vector3(2.4f, 2.6f, 2.4f)),
                ProcessMaterial = _emberProcessMat,
                DrawPass1 = _emberMesh,
            };
            t.AddChild(embers);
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

    /// <summary>A MultiMesh block of `mesh` drawn with `material`, or the block shader in `color` and `surface`.</summary>
    private void AddBlock(string blockName, Mesh mesh, Color color, float y, int surface = SurfFlat, Material? material = null)
    {
        Blocks[blockName] = NewInstances(mesh, material ?? MakeBlockMaterial(color, surface), y);
        _blockTransforms[blockName] = new List<Transform3D>();
    }

    /// <summary>A MultiMesh of `mesh` in `material`, `y` up, its instances placed later (`customData`: a colour each).</summary>
    private MultiMeshInstance3D NewInstances(Mesh mesh, Material material, float y, bool customData = false)
    {
        var mm = new MultiMesh { TransformFormat = MultiMesh.TransformFormatEnum.Transform3D, UseCustomData = customData, Mesh = mesh };
        var inst = new MultiMeshInstance3D { Multimesh = mm, MaterialOverride = material, Position = new Vector3(0, y, 0) };
        AddChild(inst);
        return inst;
    }

    private void SetAccent(string blockName, Color accent, float metal, float rough, Color accent2, float metal2, float rough2)
    {
        var m = (ShaderMaterial)Blocks[blockName].MaterialOverride;
        m.SetShaderParameter("accent", accent);
        m.SetShaderParameter("accent_metal", metal);
        m.SetShaderParameter("accent_rough", rough);
        m.SetShaderParameter("accent2", accent2);
        m.SetShaderParameter("accent2_metal", metal2);
        m.SetShaderParameter("accent2_rough", rough2);
    }

    private void SetWaterRings(string blockName, float strength, Vector2 origin, float radius)
    {
        var m = (ShaderMaterial)Blocks[blockName].MaterialOverride;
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
            Items[kind] = NewInstances(ItemMesh.Build(kind), itemMat, ItemY, customData: true);
        }

        var orbMesh = new PlaneMesh
        {
            Size = new Vector2(ItemOrbRadius * 3.0f, ItemOrbRadius * 3.0f),
            CenterOffset = new Vector3(0.0f, ItemY + 0.012f - ItemOrbY, 0.0f),
        };
        var orbMat = new ShaderMaterial { Shader = new Shader { Code = ItemOrbShaderCode } };
        ItemOrbs = NewInstances(orbMesh, orbMat, ItemOrbY, customData: true);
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
                mm.SetInstanceTransform(j, new Transform3D(Basis.FromEuler(new Vector3(0.0f, yaw, 0.0f)), TileCentre(sp.X, sp.Y)));
                mm.SetInstanceCustomData(j, ItemCustomData(sp.ColorIdx, sp.Seen));
            }
        }

        var omm = ItemOrbs.Multimesh;
        omm.InstanceCount = _orbSpots.Count;
        for (int j = 0; j < _orbSpots.Count; j++)
        {
            var sp = _orbSpots[j];
            omm.SetInstanceTransform(j, new Transform3D(Basis.Identity, TileCentre(sp.X, sp.Y)));
            omm.SetInstanceCustomData(j, ItemCustomData(sp.ColorIdx, sp.Seen));
        }
    }
}
