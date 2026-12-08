shader_type canvas_item;

// Forged Aged Bronze & Obsidian HUD Panel
uniform vec2 size_px = vec2(300.0, 80.0);
uniform vec4 bg_color : source_color = vec4(0.065, 0.052, 0.042, 0.92);
uniform vec4 frame_mid : source_color = vec4(0.56, 0.43, 0.24, 1.0);
uniform vec4 frame_bright : source_color = vec4(0.86, 0.71, 0.43, 1.0);
uniform vec4 frame_dark : source_color = vec4(0.22, 0.16, 0.09, 1.0);
uniform float border_px : hint_range(1.0, 6.0) = 2.0;
uniform float corner_radius : hint_range(0.0, 12.0) = 3.0;
uniform float corner_accent : hint_range(0.0, 1.0) = 0.85;
uniform float grain_strength : hint_range(0.0, 0.15) = 0.032;

float hash21(vec2 p) {
	p = fract(p * vec2(123.34, 456.21));
	p += dot(p, p + 45.32);
	return fract(p.x * p.y);
}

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

	// Interior dark obsidian-slate with warm top-down gradient & micro stone grain
	float grad_y = clamp(UV.y, 0.0, 1.0);
	vec3 bg = bg_color.rgb * mix(1.18, 0.78, grad_y);
	float n = hash21(floor(px * 0.5)) - 0.5;
	bg += vec3(n * grain_strength * 1.1, n * grain_strength * 0.95, n * grain_strength * 0.75);

	// Soft inner shadow just inside the bronze frame
	float inner_dist = -d - border_px;
	float inner_shadow = 1.0 - smoothstep(0.0, 9.0, inner_dist);
	bg *= mix(1.0, 0.58, inner_shadow * 0.85);

	// Subtle top warm candlelight rim inside the top edge
	float top_glow = (1.0 - smoothstep(0.0, 18.0, px.y - border_px)) * step(0.0, inner_dist);
	bg += frame_bright.rgb * top_glow * 0.055;

	// Metallic bronze border with top-left catchlight & bottom-right bevel shadow
	float border_mask = smoothstep(-border_px - 0.6, -border_px + 0.4, d);
	float bevel_dir = clamp((1.0 - UV.x) * 0.55 + (1.0 - UV.y) * 0.75 - 0.15, 0.0, 1.0);
	float brushed = (hash21(vec2(floor(px.x * 0.35), floor(px.y))) - 0.5) * 0.09;
	vec3 metal = mix(frame_dark.rgb, frame_mid.rgb, smoothstep(0.0, 0.55, bevel_dir));
	metal = mix(metal, frame_bright.rgb, smoothstep(0.55, 1.0, bevel_dir));
	metal += vec3(brushed);

	// Crisp 1px inner hairline highlight just inside the bevel
	float inner_rim = smoothstep(-border_px - 1.6, -border_px - 0.8, d) * (1.0 - border_mask);
	bg = mix(bg, frame_dark.rgb * 1.15, inner_rim * 0.65);

	// Subtle forged corner bracket accents
	if (corner_accent > 0.01) {
		vec2 from_corner = half_sz - abs(p);
		float corner_len = min(11.0, min(size_px.x, size_px.y) * 0.28);
		float in_corner = step(min(from_corner.x, from_corner.y), border_px + 1.4)
			* step(max(from_corner.x, from_corner.y), corner_len);
		metal = mix(metal, frame_bright.rgb * 1.15, in_corner * corner_accent * 0.65);
	}

	vec3 col = mix(bg, metal, border_mask);
	float alpha = mix(bg_color.a, 1.0, border_mask) * outer_alpha;
	COLOR = vec4(col, alpha);
}
