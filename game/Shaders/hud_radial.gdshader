shader_type canvas_item;

// Forged Bronze & Obsidian Command Ring Shader
uniform float radius_px = 174.0;
uniform float inner_r = 46.0;
uniform float outer_r = 150.0;
uniform int count = 6;
uniform int hover_idx = -1;
uniform float gap_rad = 0.032;
uniform float dwell_ratio : hint_range(0.0, 1.0) = 0.0;
uniform float center_active : hint_range(0.0, 1.0) = 0.0;
uniform float split_half = 0.0; // > 0: the middle holds three bands (Up, Self, Down), split this far above and below centre
uniform int center_band = -1; // the band under the pointer: 0 Up, 1 Self, 2 Down

uniform vec4 bg_outer : source_color = vec4(0.075, 0.058, 0.044, 0.91);
uniform vec4 bg_inner : source_color = vec4(0.045, 0.035, 0.026, 0.94);
uniform vec4 hover_top : source_color = vec4(0.38, 0.27, 0.12, 0.95);
uniform vec4 hover_bot : source_color = vec4(0.18, 0.12, 0.05, 0.95);
uniform vec4 bronze_bright : source_color = vec4(0.88, 0.72, 0.44, 1.0);
uniform vec4 bronze_mid : source_color = vec4(0.56, 0.43, 0.24, 1.0);
uniform vec4 bronze_dark : source_color = vec4(0.22, 0.16, 0.09, 1.0);
uniform vec4 gold_accent : source_color = vec4(1.0, 0.86, 0.48, 1.0);

#include "res://Shaders/hud_common.gdshaderinc"

void fragment() {
	vec2 p = (UV - vec2(0.5)) * (radius_px * 2.0);
	float r = length(p);

	// Soft drop shadow halo behind the ring
	float shadow_ring = (1.0 - smoothstep(outer_r - 4.0, outer_r + 22.0, r)) * 0.55;
	vec4 out_col = vec4(0.0, 0.0, 0.0, shadow_ring);

	if (count <= 0) {
		COLOR = out_col;
	} else {
		float step_a = TAU / float(count);
		// Angle measured clockwise from top (-PI/2)
		float ang = atan(p.y, p.x) + PI * 0.5;
		ang = mod(ang + step_a * 0.5, TAU);
		int idx = int(floor(ang / step_a));
		float local_a = ang - (float(idx) + 0.5) * step_a; // -step/2 .. +step/2

		bool is_hover = (idx == hover_idx);
		float r_out = outer_r + (is_hover ? 5.0 : 0.0);
		float r_in = inner_r;

		// Top-left directional bevel lighting
		float bevel = clamp((-p.x * 0.45 - p.y * 0.75) / max(outer_r, 1.0) * 0.5 + 0.55, 0.0, 1.0);
		vec3 metal = mix(bronze_dark.rgb, bronze_mid.rgb, smoothstep(0.0, 0.55, bevel));
		metal = mix(metal, bronze_bright.rgb, smoothstep(0.55, 1.0, bevel));

		// Distance inside wedge (in pixels)
		float half_span = step_a * 0.5 - gap_rad * 0.5;
		float ang_dist_px = (half_span - abs(local_a)) * max(r, 1.0);
		float rad_in_px = r - r_in;
		float rad_out_px = r_out - r;
		float wedge_d = min(ang_dist_px, min(rad_in_px, rad_out_px));

		if (wedge_d > -1.0) {
			float w_alpha = smoothstep(-0.75, 0.75, wedge_d);
			float radial_t = clamp((r - r_in) / max(r_out - r_in, 1.0), 0.0, 1.0);

			// Stone/obsidian fill or warm hovered bronze-gold fill
			vec3 base_fill = mix(bg_inner.rgb, bg_outer.rgb, radial_t);
			vec3 hov_fill = mix(hover_bot.rgb, hover_top.rgb, radial_t);
			vec3 fill_rgb = is_hover ? hov_fill : base_fill;
			float fill_a = is_hover ? hover_top.a : mix(bg_inner.a, bg_outer.a, radial_t);

			// Subtle micro-grain
			float n = (hash21(floor(p * 0.5)) - 0.5) * 0.028;
			fill_rgb += vec3(n * 1.1, n * 0.95, n * 0.75);

			// Soft inner shadow near borders
			float inner_sh = 1.0 - smoothstep(2.0, 10.0, wedge_d);
			fill_rgb *= mix(1.0, 0.72, inner_sh * (is_hover ? 0.45 : 0.75));

			// Forged bronze rim (2.2px outer/inner, 1.5px radial separators)
			float rim_w = is_hover ? 2.4 : 1.9;
			float on_rim = 1.0 - smoothstep(rim_w - 0.7, rim_w + 0.5, wedge_d);
			vec3 rim_col = is_hover ? mix(bronze_bright.rgb, gold_accent.rgb, 0.75) : metal;

			vec3 w_rgb = mix(fill_rgb, rim_col, on_rim);
			float w_final_a = mix(fill_a, 1.0, on_rim) * w_alpha;
			out_col.rgb = mix(out_col.rgb, w_rgb, w_final_a);
			out_col.a = max(out_col.a, w_final_a);
		}

		// Golden dwell progress arc outside hovered "more" wedge
		if (is_hover && dwell_ratio > 0.01) {
			float arc_d = abs(r - (r_out + 4.5));
			float arc_band = 1.0 - smoothstep(1.2, 2.3, arc_d);
			float progress = (local_a + half_span) / max(half_span * 2.0, 0.001);
			float arc_fill = step(0.0, progress) * (1.0 - smoothstep(dwell_ratio - 0.02, dwell_ratio + 0.02, progress));
			float arc_a = arc_band * arc_fill;
			out_col.rgb = mix(out_col.rgb, gold_accent.rgb, arc_a);
			out_col.a = max(out_col.a, arc_a);
		}

		// Center medallion
		float c_r = inner_r - 4.0;
		float c_d = c_r - r;
		if (c_d > -1.0) {
			float c_alpha = smoothstep(-0.75, 0.75, c_d);
			float c_t = clamp(r / max(c_r, 1.0), 0.0, 1.0);
			vec3 c_fill = mix(bg_outer.rgb * 1.15, bg_inner.rgb * 0.85, c_t);
			c_fill += gold_accent.rgb * center_active * 0.08;
			if (split_half > 0.0) {
				int band = p.y < -split_half ? 0 : (p.y > split_half ? 2 : 1);
				if (band == center_band)
					c_fill = mix(c_fill, hover_top.rgb, 0.85);
				float line_d = abs(abs(p.y) - split_half);
				c_fill = mix(c_fill, metal, (1.0 - smoothstep(0.6, 1.4, line_d)) * 0.8);
			}
			float c_rim = 1.0 - smoothstep(1.5, 2.5, c_d);
			vec3 c_rim_col = mix(metal, gold_accent.rgb, center_active * 0.5);
			vec3 c_rgb = mix(c_fill, c_rim_col, c_rim);
			float c_final_a = mix(0.94, 1.0, c_rim) * c_alpha;
			out_col.rgb = mix(out_col.rgb, c_rgb, c_final_a);
			out_col.a = max(out_col.a, c_final_a);
		}

		COLOR = out_col;
	}
}
