shader_type canvas_item;
#include "res://Shaders/hud_common.gdshaderinc"

// The Hub's compass rose, drawn from distance fields so it stays crisp at any size: a forged ring with
// tick marks, four short diagonal points, four long cardinal points (each half lit, half in shade), a
// polished pivot. `lit` (N, E, S, W, 0..1, tweened) lights a cardinal point and glows behind its label.
// Pixel space: the rect is `size` px, the rose centred in it, `rose_r` the cardinal tip's radius.

uniform vec2 size = vec2(700.0, 500.0);
uniform float rose_r = 160.0;
uniform vec4 lit = vec4(0.0);
uniform float spin = 0.0;         // radians: the opening turn settles to 0
uniform float pool = 0.5;         // the dark pool under the rose; 0 on the Hub button, inside its own frame
uniform vec2 lab_n = vec2(0.0, -220.0);
uniform vec2 lab_e = vec2(260.0, 0.0);
uniform vec2 lab_s = vec2(0.0, 220.0);
uniform vec2 lab_w = vec2(-260.0, 0.0);
uniform vec2 lab_glow = vec2(110.0, 60.0);
uniform float rule_dy = 44.0;     // the rule under a lit name, below the name's centre
uniform float rule_w = 64.0;      // its half length

uniform vec4 bronze_bright : source_color = vec4(0.86, 0.71, 0.43, 1.0);
uniform vec4 bronze_mid : source_color = vec4(0.56, 0.43, 0.24, 1.0);
uniform vec4 bronze_dark : source_color = vec4(0.22, 0.16, 0.09, 1.0);
uniform vec4 gold : source_color = vec4(0.96, 0.82, 0.48, 1.0);
uniform vec4 hover_gold : source_color = vec4(1.0, 0.85, 0.4, 1.0);
uniform vec4 obsidian : source_color = vec4(0.045, 0.036, 0.028, 1.0);

const vec2 LIGHT_DIR = vec2(-0.6, -0.8); // from the top left

float sd_tri(vec2 p, vec2 p0, vec2 p1, vec2 p2) {
	vec2 e0 = p1 - p0, e1 = p2 - p1, e2 = p0 - p2;
	vec2 v0 = p - p0, v1 = p - p1, v2 = p - p2;
	vec2 pq0 = v0 - e0 * clamp(dot(v0, e0) / dot(e0, e0), 0.0, 1.0);
	vec2 pq1 = v1 - e1 * clamp(dot(v1, e1) / dot(e1, e1), 0.0, 1.0);
	vec2 pq2 = v2 - e2 * clamp(dot(v2, e2) / dot(e2, e2), 0.0, 1.0);
	float s = sign(e0.x * e2.y - e0.y * e2.x);
	vec2 d = min(min(vec2(dot(pq0, pq0), s * (v0.x * e0.y - v0.y * e0.x)),
					 vec2(dot(pq1, pq1), s * (v1.x * e1.y - v1.y * e1.x))),
					 vec2(dot(pq2, pq2), s * (v2.x * e2.y - v2.y * e2.x)));
	return -sqrt(d.x) * sign(d.y);
}

float sd_segment(vec2 p, vec2 a, vec2 b) {
	vec2 pa = p - a, ba = b - a;
	float h = clamp(dot(pa, ba) / dot(ba, ba), 0.0, 1.0);
	return length(pa - ba * h);
}

// Premultiplied "over".
void over(inout vec4 acc, vec3 rgb, float a) {
	acc.rgb = rgb * a + acc.rgb * (1.0 - a);
	acc.a = a + acc.a * (1.0 - a);
}

float fill(float d) { return clamp(0.5 - d, 0.0, 1.0); }

vec2 dir_of(int k) { // 0 N, 1 E, 2 S, 3 W (screen y down)
	return k == 0 ? vec2(0.0, -1.0) : k == 1 ? vec2(1.0, 0.0) : k == 2 ? vec2(0.0, 1.0) : vec2(-1.0, 0.0);
}

float lit_of(int k) { return k == 0 ? lit.x : k == 1 ? lit.y : k == 2 ? lit.z : lit.w; }

// One half of a point: centre, tip, and the side corner `b` out between this point and the next.
float half_point(vec2 p, vec2 dir, float len, float b, float side) {
	vec2 n = vec2(-dir.y, dir.x);
	return sd_tri(p, vec2(0.0), dir * len, (dir + side * n) * 0.70710678 * b);
}

// A half's metal: lit when it faces the light, in shade when not; brighter toward the tip.
vec3 metal(vec2 dir, float side, vec2 p, float len, float glow) {
	vec2 n = vec2(-dir.y, dir.x);
	float face = dot(normalize(dir * 0.35 + side * n), -LIGHT_DIR);
	float t = 0.5 + 0.5 * face;
	float along = clamp(dot(p, dir) / len, 0.0, 1.0);
	vec3 shade = mix(bronze_dark.rgb, bronze_mid.rgb, 0.55 + 0.25 * along);
	vec3 light = mix(bronze_bright.rgb, gold.rgb, 0.4 + 0.6 * along);
	vec3 c = mix(shade, light, smoothstep(0.35, 0.65, t));
	vec3 hot = mix(mix(bronze_mid.rgb, hover_gold.rgb, 0.45), mix(gold.rgb, vec3(1.0, 0.95, 0.8), 0.35 * along), smoothstep(0.35, 0.65, t));
	// A band of reflected sky across the facets, like the title lettering.
	float reflection = 1.0 - smoothstep(0.0, 0.24, abs(along - 0.44 + face * 0.16));
	return mix(mix(c * 0.86, hot, glow), vec3(1.0, 0.97, 0.82), reflection * (0.12 + 0.34 * t));
}

void fragment() {
	vec2 q = (UV - 0.5) * size;      // stage px, not turned
	float cs = cos(spin), sn = sin(spin);
	vec2 p = mat2(vec2(cs, sn), vec2(-sn, cs)) * q;
	float r = length(p);
	float R = rose_r;
	vec4 acc = vec4(0.0);

	// A dark pool under the rose lifts it off the blurred view.
	over(acc, vec3(0.0), pool * (1.0 - smoothstep(0.35 * R, 1.05 * R, r)));

	// Warm glow behind the lit label.
	vec2 labs[4] = vec2[4](lab_n, lab_e, lab_s, lab_w);
	for (int k = 0; k < 4; k++) {
		vec2 d = (q - labs[k]) / lab_glow;
		float g = pow(max(1.0 - dot(d, d), 0.0), 2.0) * lit_of(k); // reaches 0 at the ellipse's edge
		over(acc, hover_gold.rgb * 0.5, 0.42 * g);
		// A gold rule under the lit name, fading to its ends, a small lozenge in its middle.
		vec2 u = q - labs[k] - vec2(0.0, rule_dy);
		float fade = 1.0 - smoothstep(0.0, rule_w, abs(u.x));
		float d_rule = max(abs(u.y) - 0.6, abs(u.x) - rule_w);
		float d_loz = (abs(u.x) + abs(u.y) * 1.6) - 4.5;
		over(acc, hover_gold.rgb, lit_of(k) * fade * fill(d_rule));
		over(acc, hover_gold.rgb, lit_of(k) * fill(d_loz));
	}

	// Ring: a broad forged band, a fine inner line with tick marks, and diagonal ticks outside.
	float ring_c = 0.62 * R, ring_w = 0.035 * R;
	float d_ring = abs(r - ring_c) - ring_w;
	float d_inner = abs(r - 0.53 * R) - 0.5;
	float ang = atan(p.y, p.x);
	float step16 = TAU / 32.0;
	float a_tick = abs(mod(ang + step16 * 0.5, step16) - step16 * 0.5) * r; // px from the nearest tick line
	float d_ticks = max(a_tick - 0.6, abs(r - 0.555 * R) - 0.022 * R);
	float d_diag = 1e5;
	for (int k = 0; k < 4; k++) {
		vec2 dd = normalize(dir_of(k) + dir_of((k + 1) % 4));
		d_diag = min(d_diag, sd_segment(p, dd * 0.74 * R, dd * 0.86 * R) - 1.1);
	}
	// shadow under ring and points
	vec2 sh = p - vec2(2.0, 3.0);
	float r_sh = length(sh);
	over(acc, vec3(0.0), 0.45 * fill(abs(r_sh - ring_c) - ring_w - 1.0));

	// The small HUD button keeps the open silhouette. The Hub gets a recessed,
	// brushed dial with minute divisions and a rolled brass rim.
	vec2 radial = p / max(r, 0.001);
	float facing = dot(radial, LIGHT_DIR);
	float grain = hash21(floor(p)) - 0.5;
	vec3 ring_col = mix(bronze_dark.rgb, bronze_bright.rgb, 0.5 + 0.5 * facing);
	if (pool > 0.0 && r < ring_c + ring_w + 2.0) {
		float rho = r / R;
		float brush = 0.025 * sin(r * 2.4) + 0.07 * grain;
		vec3 dial = mix(obsidian.rgb, bronze_dark.rgb, 0.4 + 0.3 * facing);
		dial *= 1.0 - 0.7 * smoothstep(0.46, 0.59, rho);
		over(acc, dial + brush, fill(r - ring_c));
		float ticks = R > 110.0 ? 128.0 : 64.0;
		float tick = abs(fract(ang * ticks / TAU + 0.5) - 0.5) * TAU * r / ticks;
		over(acc, bronze_bright.rgb, 0.62 * fill(max(tick - 0.4, abs(r - R * 0.569) - R * 0.012)));
		float bevel = (r - ring_c) / ring_w;
		float shine = 0.5 + 0.5 * facing * bevel;
		ring_col = mix(bronze_dark.rgb, gold.rgb, shine) + brush;
		ring_col += vec3(0.42, 0.37, 0.29) * pow(abs(facing), 8.0) * (1.0 - abs(bevel));
		ring_col *= 1.0 - 0.72 * fill(abs(r - ring_c) - 0.55);
		over(acc, obsidian.rgb, fill(d_ring - 1.0));
	}
	over(acc, ring_col, fill(d_ring));
	over(acc, bronze_mid.rgb, 0.7 * fill(d_inner));
	over(acc, gold.rgb, fill(d_ticks));
	over(acc, bronze_bright.rgb, 0.85 * fill(d_diag));

	// Diagonal points, under the cardinal ones.
	float dlen = 0.66 * R, db = 0.12 * R;
	float d_all_diag = 1e5;
	for (int k = 0; k < 4; k++) {
		vec2 dd = normalize(dir_of(k) + dir_of((k + 1) % 4));
		d_all_diag = min(d_all_diag, min(half_point(sh, dd, dlen, db, 1.0), half_point(sh, dd, dlen, db, -1.0)));
	}
	over(acc, vec3(0.0), 0.5 * fill(d_all_diag - 1.0));
	for (int k = 0; k < 4; k++) {
		vec2 dd = normalize(dir_of(k) + dir_of((k + 1) % 4));
		for (int s = 0; s < 2; s++) {
			float side = s == 0 ? 1.0 : -1.0;
			float d = half_point(p, dd, dlen, db, side);
			vec3 c = metal(dd, side, p, dlen, 0.0) * 0.82;
			c = mix(c, bronze_dark.rgb * 0.55, smoothstep(-1.6, -0.4, d));
			over(acc, c, fill(d));
		}
	}

	// Cardinal points: the lit one reaches a little further and glows.
	float cb = 0.16 * R;
	float d_all_card = 1e5;
	for (int k = 0; k < 4; k++) {
		vec2 dd = dir_of(k);
		float len = R * (1.0 + 0.06 * lit_of(k));
		d_all_card = min(d_all_card, min(half_point(sh, dd, len, cb, 1.0), half_point(sh, dd, len, cb, -1.0)));
	}
	over(acc, vec3(0.0), 0.5 * fill(d_all_card - 1.0));
	for (int k = 0; k < 4; k++) {
		vec2 dd = dir_of(k);
		float l = lit_of(k);
		float len = R * (1.0 + 0.06 * l);
		float d_pt = min(half_point(p, dd, len, cb, 1.0), half_point(p, dd, len, cb, -1.0));
		over(acc, hover_gold.rgb, l * 0.55 * exp(-max(d_pt, 0.0) / (0.06 * R)) * step(0.0, d_pt));
		for (int s = 0; s < 2; s++) {
			float side = s == 0 ? 1.0 : -1.0;
			float d = half_point(p, dd, len, cb, side);
			vec3 c = metal(dd, side, p, len, l);
			if (pool > 0.0) {
				c += 0.09 * grain;
				c = mix(c, gold.rgb, 0.6 * fill(abs(d + 1.7) - 0.45));
			}
			c = mix(c, bronze_dark.rgb * 0.5, smoothstep(-1.35, -0.35, d));
			over(acc, c, fill(d));
		}
	}

	// The hub: a gold collar round a domed obsidian pivot.
	float d_collar = r - 0.095 * R;
	float d_hole = r - 0.055 * R;
	over(acc, vec3(0.0), 0.5 * fill(r_sh - 0.095 * R - 1.0));
	vec3 collar = mix(bronze_mid.rgb, gold.rgb, 0.5 + 0.5 * facing);
	collar = mix(collar, bronze_dark.rgb * 0.6, smoothstep(-1.6, -0.4, d_collar));
	over(acc, collar, fill(d_collar));
	float gloss = 1.0 - smoothstep(0.0, 0.042 * R, length(p - LIGHT_DIR * 0.026 * R));
	over(acc, mix(obsidian.rgb, bronze_bright.rgb, 0.62 * gloss), fill(d_hole));
	over(acc, gold.rgb, 0.5 * fill(length(p - vec2(-0.018, -0.018) * R) - 0.012 * R)); // a glint

	COLOR = vec4(acc.rgb / max(acc.a, 1e-4), acc.a);
}
