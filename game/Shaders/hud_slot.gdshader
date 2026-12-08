shader_type canvas_item;

// Interactive Forged Slot / Inventory Tile Shader
// Recessed dark well with metallic bevel, hover diagonal sheen, active gold glow, and press feedback.
uniform vec2 size_px = vec2(52.0, 52.0);
uniform vec4 bg_top : source_color = vec4(0.14, 0.105, 0.072, 0.94);
uniform vec4 bg_bottom : source_color = vec4(0.055, 0.042, 0.032, 0.96);
uniform vec4 border_color : source_color = vec4(0.42, 0.33, 0.20, 1.0);
uniform vec4 hover_gold : source_color = vec4(0.95, 0.80, 0.44, 1.0);
uniform float border_px : hint_range(1.0, 4.0) = 1.5;
uniform float corner_radius : hint_range(0.0, 8.0) = 2.5;
uniform float filled : hint_range(0.0, 1.0) = 1.0;
uniform float hover_t : hint_range(0.0, 1.0) = 0.0;
uniform float press_t : hint_range(0.0, 1.0) = 0.0;
uniform float active_t : hint_range(0.0, 1.0) = 0.0;

float sd_rounded_box(vec2 p, vec2 b, float r) {
	vec2 q = abs(p) - b + vec2(r);
	return length(max(q, 0.0)) + min(max(q.x, q.y), 0.0) - r;
}

void fragment() {
	vec2 px = UV * size_px;
	vec2 half_sz = size_px * 0.5;
	vec2 p = px - half_sz;

	float d = sd_rounded_box(p, half_sz - vec2(0.5), corner_radius);
	float outer_alpha = 1.0 - smoothstep(-0.5, 0.75, d);
	if (outer_alpha <= 0.001) {
		discard;
	}

	// Empty slots sit deeper and dimmer than filled slots
	vec3 top_c = mix(bg_bottom.rgb * 0.72, bg_top.rgb, filled);
	vec3 bot_c = mix(bg_bottom.rgb * 0.55, bg_bottom.rgb, filled);
	vec3 bg = mix(top_c, bot_c, UV.y);

	// Recessed inner shadow (stronger at top-left to read as an inset socket)
	float inner_top = 1.0 - smoothstep(0.0, 6.0, px.y - border_px);
	bg *= mix(1.0, 0.72, inner_top * 0.8);

	// Hover warm candlelift + subtle diagonal metallic sheen
	float sheen_band = 1.0 - smoothstep(0.0, 0.28, abs((UV.x * 0.7 + UV.y * 0.5) - 0.58));
	bg += hover_gold.rgb * (hover_t * 0.11 + sheen_band * hover_t * 0.12);
	bg += hover_gold.rgb * active_t * 0.14;

	// Press darkening + bright center feedback
	bg *= mix(1.0, 0.78, press_t);

	// Beveled metallic border
	float border_mask = smoothstep(-border_px - 0.5, -border_px + 0.4, d);
	float bevel = clamp((1.0 - UV.x) * 0.45 + (1.0 - UV.y) * 0.75 - 0.1, 0.0, 1.0);
	vec3 base_border = mix(border_color.rgb * 0.62, border_color.rgb * 1.22, bevel);
	vec3 lit_border = mix(base_border, hover_gold.rgb, clamp(hover_t * 0.75 + active_t * 0.85, 0.0, 1.0));
	lit_border = mix(lit_border, vec3(1.0, 0.94, 0.72), press_t * 0.6);

	vec3 col = mix(bg, lit_border, border_mask);
	float alpha = mix(bg_bottom.a, 1.0, border_mask) * outer_alpha;
	COLOR = vec4(col, alpha);
}
