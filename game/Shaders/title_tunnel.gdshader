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
	vec2 p = vec2((UV.x - 0.5) * SCREEN_PIXEL_SIZE.y / SCREEN_PIXEL_SIZE.x, 0.57 - UV.y);
	float d = max(-p.y, 0.0);
	vec2 reflected = vec2(p.x, abs(p.y));
	float wave = 0.0;
	if (d > 0.0) {
		// Foreshorten distant ripples and let two currents cross slowly.
		vec2 uv = vec2(p.x * 7.0, 55.0 * d) / (0.34 + d);
		wave = noise2d(uv + TIME * vec2(0.13, -0.34)) - 0.5;
		wave += 0.52 * (noise2d(uv * 2.6 + TIME * vec2(-0.22, 0.42)) - 0.5);
		reflected += vec2(0.046, 0.25) * wave * sqrt(d);
	}
	vec3 color = vault(reflected);
	if (d > 0.0) {
		color *= 0.68 - d;
		color += vec3(0.065, 0.105, 0.13) * smoothstep(0.14, 0.57, wave) * (1.0 - d)
			* (0.32 + 0.68 * smoothstep(0.06, 0.35, abs(p.x)));
		color += vec3(0.003, 0.012, 0.019);
	}
	float vignette = 1.0 - 0.78 * smoothstep(0.38, 0.82, length(UV - vec2(0.5, 0.45)));
	COLOR = vec4(color * vignette, COLOR.a);
}
