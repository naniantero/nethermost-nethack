shader_type canvas_item;

// Glass resource bar (HP / Pw): a pill-shaped glass tube holding a liquid.
// The rect is the tube plus `margin_px` on every side (room for antialiasing and the drop shadow).
// Glass: walls `wall_px` thick that the liquid sits inside, shaded as a cylinder, a crisp specular
// streak along the top, a faint reflected line along the bottom, a bright rim. With `refract` > 0
// the empty tube and the walls show what is behind them (the 3D view), bent and blurred.
// Also: the damage-lag bar, mirroring (Pw), the low-HP pulse and the heal flash.
uniform vec2 size_px = vec2(250.0, 20.0);       // the tube, without the margin
uniform float margin_px = 4.0;
uniform float fill_ratio : hint_range(0.0, 1.0) = 1.0;
uniform float lag_ratio : hint_range(0.0, 1.0) = 1.0;
uniform float mirror_x : hint_range(0.0, 1.0) = 0.0;
uniform vec4 fill_top : source_color = vec4(0.88, 0.22, 0.16, 1.0);
uniform vec4 fill_bottom : source_color = vec4(0.42, 0.05, 0.05, 1.0);
uniform vec4 glass_tint : source_color = vec4(0.70, 0.78, 0.95, 1.0); // the glass's own colour
uniform vec4 lag_color : source_color = vec4(0.98, 0.82, 0.45, 0.92);
uniform vec4 trough_color : source_color = vec4(0.05, 0.035, 0.03, 0.92);
uniform float wall_px : hint_range(0.0, 8.0) = 3.0;
uniform float glass_alpha : hint_range(0.0, 1.0) = 0.35;  // the empty tube's opacity (without refraction)
uniform float cylinder : hint_range(0.0, 1.0) = 0.6;      // round shading across the tube
uniform float spec_strength : hint_range(0.0, 2.0) = 1.0;
uniform float rim_strength : hint_range(0.0, 2.0) = 0.6;
uniform float refract : hint_range(0.0, 1.0) = 0.0;       // show the view behind, bent
uniform float blur : hint_range(0.0, 4.0) = 1.5;          // its blur (mip level)
uniform float shadow_strength : hint_range(0.0, 1.0) = 0.5;
uniform float pulse_strength : hint_range(0.0, 1.0) = 0.0;
uniform float heal_flash : hint_range(0.0, 1.0) = 0.0;
uniform sampler2D screen_tex : hint_screen_texture, filter_linear_mipmap;

// Signed distance to a capsule of half-size b (b.y is its radius), centred on the origin.
float sd_capsule(vec2 p, vec2 b) {
	vec2 q = vec2(max(abs(p.x) - (b.x - b.y), 0.0), p.y);
	return length(q) - b.y;
}

// Squaring explicitly keeps the falloff defined on both sides of the highlight.
float glow(float distance_px) {
	return exp(-distance_px * distance_px);
}

void fragment() {
	vec2 rect = size_px + vec2(2.0 * margin_px);
	vec2 px = UV * rect - vec2(margin_px);
	vec2 half_size = size_px * 0.5;
	float d = sd_capsule(px - half_size, half_size);        // < 0 inside the glass
	float d_in = sd_capsule(px - half_size, half_size - vec2(wall_px)); // < 0 inside the walls
	float bx = clamp(px.x / size_px.x, 0.0, 1.0);
	float x = mix(bx, 1.0 - bx, mirror_x);
	float y = clamp(px.y / size_px.y, 0.0, 1.0);
	float ny = (y - 0.5) * 2.0;                             // -1 top .. 1 bottom
	float round_n = sqrt(max(0.0, 1.0 - ny * ny));          // the cylinder's facing: 1 in the middle, 0 at the edge

	float inside = 1.0 - smoothstep(-0.7, 0.7, d);
	float core = 1.0 - smoothstep(-0.7, 0.7, d_in);         // the liquid's channel
	float aa = 1.0 / max(size_px.x, 1.0);
	float fill_mask = (1.0 - smoothstep(fill_ratio - aa, fill_ratio + aa, x)) * step(0.0001, fill_ratio) * core;
	float lag_mask = (1.0 - smoothstep(lag_ratio - aa, lag_ratio + aa, x)) * core;

	// What is behind the glass: the view, bent toward the middle like a lens, blurred, tinted; or a dark tint.
	vec2 bend = vec2(0.0, -ny * size_px.y * 0.35) * SCREEN_PIXEL_SIZE;
	vec3 behind = textureLod(screen_tex, SCREEN_UV + bend, blur).rgb;
	vec3 empty = mix(trough_color.rgb * mix(0.8, 1.3, y), behind * glass_tint.rgb * 1.15 + glass_tint.rgb * 0.05, refract);
	float alpha = mix(glass_alpha, 1.0, refract);
	vec3 col = empty;

	if (lag_ratio > fill_ratio + 0.002) {
		col = mix(col, lag_color.rgb * mix(1.1, 0.75, y), lag_mask * lag_color.a);
		alpha = mix(alpha, 1.0, lag_mask * lag_color.a);
	}

	// The liquid: its gradient, a slow shimmer, a meniscus at its end.
	float wave1 = sin(x * 16.0 - TIME * 2.1 + y * 3.5) * 0.5 + 0.5;
	float wave2 = sin(x * 29.0 + TIME * 1.4 - y * 5.0) * 0.5 + 0.5;
	vec3 liquid = mix(fill_top.rgb, fill_bottom.rgb, pow(y, 0.85));
	liquid += fill_top.rgb * (wave1 * 0.6 + wave2 * 0.4) * 0.08;
	// Light through the liquid gathers low down, as in a lit glass of wine.
	liquid += fill_top.rgb * glow((y - 0.76) / 0.11) * 0.72 * spec_strength;
	if (fill_ratio > 0.02 && fill_ratio < 0.995) {
		float meniscus = 1.0 - smoothstep(0.0, 3.0, abs(x - fill_ratio) * size_px.x);
		liquid += (fill_top.rgb + vec3(0.35)) * meniscus * 0.4;
	}
	if (pulse_strength > 0.001) {
		float beat = pow(max(0.0, sin(TIME * 4.8)), 4.0) * 0.65 + pow(max(0.0, sin(TIME * 4.8 - 0.9)), 6.0) * 0.35;
		liquid += vec3(0.45, 0.08, 0.05) * beat * pulse_strength;
	}
	liquid += vec3(0.55, 0.50, 0.38) * heal_flash;
	col = mix(col, liquid, fill_mask);
	alpha = mix(alpha, 1.0, fill_mask);

	// The glass over everything: round shading (darker toward the top and bottom edges).
	col *= mix(1.0, mix(0.45, 1.12, round_n), cylinder);
	// The walls: a little lighter and tinted, as glass seen edge-on.
	float wall = inside * (1.0 - core);
	col = mix(col, col * 0.7 + glass_tint.rgb * 0.18, wall);
	alpha = max(alpha, wall * 0.55);
	// A polished brass lip around the glass. The inner bevel catches light from below.
	float rim = glow((d + 0.85) / 0.85) * inside;
	vec3 brass = mix(vec3(1.0, 0.84, 0.51), vec3(0.48, 0.29, 0.14), y);
	col = mix(col, brass, clamp(rim * rim_strength * 1.65, 0.0, 1.0));
	col += brass * glow((d + 1.9) / 0.5) * y * rim_strength;
	alpha = max(alpha, rim * rim_strength);
	// Continuous reflection, tapered only at the two rounded ends.
	float band = smoothstep(0.10, 0.16, y) * (1.0 - smoothstep(0.17, 0.24, y));
	float along = smoothstep(0.03, 0.10, bx) * (1.0 - smoothstep(0.90, 0.97, bx));
	float streak = band * along;
	float sheen = (1.0 - smoothstep(0.05, 0.5, y)) * smoothstep(0.02, 0.08, bx) * (1.0 - smoothstep(0.92, 0.98, bx));
	col = mix(col, vec3(1.0), sheen * 0.12 * spec_strength);   // the soft reflection over the top half
	col = mix(col, vec3(1.0), streak * 0.62 * spec_strength);   // the crisp window of light in it
	alpha = max(alpha, max(streak * 0.62, sheen * 0.12) * spec_strength);
	// The reflection low down: thin, faint, cool.
	float low = glow((y - 0.84) / 0.035) * along;
	col += glass_tint.rgb * low * 0.22 * spec_strength;
	alpha *= inside;

	// A soft shadow under the tube, so it sits over the view.
	float sh = (1.0 - inside) * exp(-max(sd_capsule(px - half_size - vec2(0.0, 2.0), half_size), 0.0) / 1.6) * shadow_strength;
	vec3 rgb = col * alpha;
	float a = alpha + sh * (1.0 - alpha);
	COLOR = vec4(rgb / max(a, 0.0001), a);
}
