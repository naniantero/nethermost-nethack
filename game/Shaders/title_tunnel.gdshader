shader_type canvas_item;
render_mode unshaded;

float hash(vec2 p) {
	vec3 q = fract(p.xyx * vec3(0.1031, 0.1030, 0.0973));
	q += dot(q, q.yzx + 33.33);
	return fract((q.x + q.y) * q.z);
}

float noise2d(vec2 p) {
	vec2 i = floor(p);
	vec2 f = fract(p);
	f = f * f * (3.0 - 2.0 * f);
	return mix(mix(hash(i), hash(i + vec2(1, 0)), f.x),
		mix(hash(i + vec2(0, 1)), hash(i + vec2(1, 1)), f.x), f.y);
}

// Unroll the vault into staggered courses. Below the spring line the
// arc length continues straight down the two walls to the water.
vec3 vault(vec2 p) {
	float grit = noise2d(p * 132.0) + 0.55 * noise2d(p * 340.0);
	p += 0.004 * (grit - 0.75);
	float rise = max(p.y - 0.115, 0.0);
	float radius = length(vec2(p.x, rise));
	float angle = atan(p.x, rise + 0.0001);
	float course = 6.0 * log(max(radius, 0.13) / 0.32);
	float block = (angle - sign(p.x) * min(p.y - 0.115, 0.0) / max(radius, 0.13)) * 4.5;
	vec2 brick = vec2(block + 0.5 * floor(course), course);
	vec2 edge = 0.5 - abs(fract(brick) - 0.5);
	float joint = min(edge.x, edge.y);
	float stone = smoothstep(0.012, 0.060, joint) * (0.50 + 0.5 * hash(floor(brick)));
	stone += 0.32 * smoothstep(0.02, 0.06, joint) * (1.0 - smoothstep(0.06, 0.11, joint));
	stone *= 0.42 + 0.48 * grit + 0.36 * noise2d(p * 35.0);

	float depth = smoothstep(0.14, 0.35, radius);
	float light = exp(-5.0 * abs(radius - 0.43)) * exp(-3.4 * p.y);
	vec3 tint = mix(vec3(0.22, 0.15, 0.092), vec3(0.14, 0.245, 0.29), smoothstep(-0.45, 0.22, p.x));
	return vec3(0.016, 0.026, 0.038) + tint * light * depth * (0.19 + stone);
}

void fragment() {
	vec2 p = vec2((UV.x - 0.5) * SCREEN_PIXEL_SIZE.y / SCREEN_PIXEL_SIZE.x, 0.49 - UV.y);
	float d = max(-p.y, 0.0);
	vec2 reflected = vec2(p.x, abs(p.y));
	// Perspective compresses the waves towards the far wall. Warp the phase
	// across each crest so the highlights split and rejoin as the swell rolls.
	float slope = 0.0;
	float cross_wave = 0.0;
	if (d > 0.0) {
		vec2 q = vec2(p.x * 4.5, d * 26.0) / (0.32 + d);
		float swell = noise2d(q + vec2(0.12, -0.33) * TIME);
		cross_wave = noise2d(q * 2.3 + vec2(-0.21, 0.39) * TIME) - 0.5;
		float phase = q.y * 6.28 + 7.0 * swell + 2.8 * cross_wave - 2.1 * TIME;
		slope = 0.48 * sin(phase) + 0.26 * sin(phase * 1.73 + q.x * 3.0 + TIME)
			+ 0.55 * cross_wave + 0.24 * (noise2d(q * 6.2 - TIME * 0.31) - 0.5);
		// Keep the mortar lines connected at the waterline. The foreground
		// ripples pull their reflection farther apart with each crest.
		reflected += vec2(0.017 * slope + 0.032 * cross_wave, 0.047 * slope)
			* smoothstep(0.0, 0.48, sqrt(d));
	}
	vec3 color = vault(reflected);
	if (d > 0.0) {
		// Long, broken paths from the two pools of light on the masonry.
		float x = reflected.x + cross_wave * (0.16 + d * 0.6);
		float spread = 0.065 + 0.2 * d;
		float offset = (abs(x) - 0.43) / spread;
		float path = exp(-offset * offset);
		vec3 light = mix(vec3(0.86, 0.52, 0.23), vec3(0.43, 0.72, 0.89), step(0.0, x));
		float crest = smoothstep(0.22, 0.91, slope);
		float glint = smoothstep(0.68, 0.96, slope);
		color *= (0.97 - 0.74 * d) * (1.0 - 0.34 * abs(slope));
		color += vec3(0.004, 0.013, 0.024) * (1.0 + slope);
		color += (vec3(0.024, 0.05, 0.073) * crest + light * path * (0.19 * crest + 0.43 * glint))
			* smoothstep(0.0, 0.045, d) * (1.0 - d);
	}
	float vignette = 1.0 - 0.78 * smoothstep(0.38, 0.82, length(UV - vec2(0.5, 0.45)));
	COLOR = vec4(color * vignette, COLOR.a);
}
