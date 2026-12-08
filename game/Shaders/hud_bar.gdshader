shader_type canvas_item;

// Forged RPG Resource Bar (HP / Pw / XP)
// Supports animated liquid shimmer, specular glass ridge, trailing damage-lag bar,
// heal flash, right-to-left mirroring (for Pw), and low-HP heartbeat pulse.
uniform vec2 size_px = vec2(250.0, 20.0);
uniform float fill_ratio : hint_range(0.0, 1.0) = 1.0;
uniform float lag_ratio : hint_range(0.0, 1.0) = 1.0;
uniform float mirror_x : hint_range(0.0, 1.0) = 0.0;
uniform vec4 fill_top : source_color = vec4(0.88, 0.22, 0.16, 1.0);
uniform vec4 fill_bottom : source_color = vec4(0.42, 0.05, 0.05, 1.0);
uniform vec4 lag_color : source_color = vec4(0.98, 0.82, 0.45, 0.92);
uniform vec4 trough_color : source_color = vec4(0.05, 0.035, 0.03, 0.92);
uniform float pulse_strength : hint_range(0.0, 1.0) = 0.0;
uniform float heal_flash : hint_range(0.0, 1.0) = 0.0;

void fragment() {
	float x = mix(UV.x, 1.0 - UV.x, mirror_x);
	float y = UV.y;
	vec2 px = UV * size_px;

	// Recessed dark trough with vertical inner shadow
	float trough_shade = mix(0.68, 1.15, smoothstep(0.0, 0.85, y));
	vec3 col = trough_color.rgb * trough_shade;
	float alpha = trough_color.a;

	// Soft pixel-crisp edge transition at fill and lag boundaries
	float aa = max(1.0 / max(size_px.x, 1.0), 0.002);
	float lag_mask = 1.0 - smoothstep(lag_ratio - aa, lag_ratio + aa, x);
	float fill_mask = 1.0 - smoothstep(fill_ratio - aa, fill_ratio + aa, x);

	// Trailing damage-lag bar (visible when lag > fill)
	if (lag_mask > 0.001 && lag_ratio > fill_ratio + 0.002) {
		vec3 lag_col = lag_color.rgb * mix(1.15, 0.72, y);
		col = mix(col, lag_col, lag_mask * lag_color.a);
		alpha = max(alpha, lag_mask * lag_color.a);
	}

	// Main resource liquid fill
	if (fill_mask > 0.001) {
		// Gentle scrolling ember/arcane shimmer inside the fill
		float wave1 = sin(x * 16.0 - TIME * 2.1 + y * 3.5) * 0.5 + 0.5;
		float wave2 = sin(x * 29.0 + TIME * 1.4 - y * 5.0) * 0.5 + 0.5;
		float shimmer = (wave1 * 0.6 + wave2 * 0.4) * 0.14;

		vec3 liquid = mix(fill_top.rgb, fill_bottom.rgb, pow(y, 0.85));
		liquid += fill_top.rgb * shimmer;

		// Top specular glass ridge (upper 32% of bar)
		float spec = (1.0 - smoothstep(0.06, 0.34, y)) * smoothstep(0.0, 0.08, y);
		liquid += vec3(0.32, 0.28, 0.24) * spec;

		// Bottom recessed rim shadow
		float bot_shadow = smoothstep(0.76, 1.0, y);
		liquid *= mix(1.0, 0.62, bot_shadow);

		// Bright meniscus line at the active fill boundary (when not completely full or empty)
		if (fill_ratio > 0.02 && fill_ratio < 0.995) {
			float edge_dist = abs(x - fill_ratio) * size_px.x;
			float meniscus = 1.0 - smoothstep(0.0, 3.5, edge_dist);
			liquid += (fill_top.rgb + vec3(0.45)) * meniscus * 0.55;
		}

		// Low-HP heartbeat pulse
		if (pulse_strength > 0.001) {
			float beat = pow(max(0.0, sin(TIME * 4.8)), 4.0) * 0.65
				+ pow(max(0.0, sin(TIME * 4.8 - 0.9)), 6.0) * 0.35;
			liquid += vec3(0.45, 0.08, 0.05) * beat * pulse_strength;
		}

		// Heal / gain flash
		if (heal_flash > 0.001) {
			liquid += vec3(0.55, 0.50, 0.38) * heal_flash;
		}

		col = mix(col, liquid, fill_mask);
		alpha = max(alpha, fill_mask);
	}

	// Subtle 1px inner bevel around the trough
	float edge_x = min(px.x, size_px.x - px.x);
	float edge_y = min(px.y, size_px.y - px.y);
	float inset = 1.0 - smoothstep(0.0, 1.6, min(edge_x, edge_y));
	col *= mix(1.0, 0.65, inset);

	COLOR = vec4(col, alpha);
}
