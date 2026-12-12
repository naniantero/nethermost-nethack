shader_type canvas_item;
render_mode unshaded;

#include "res://Shaders/hud_common.gdshaderinc"

float cloud_noise(vec2 p) {
	vec2 cell = floor(p);
	vec2 blend = smoothstep(vec2(0.0), vec2(1.0), fract(p));
	return mix(mix(hash21(cell), hash21(cell + vec2(1, 0)), blend.x),
	           mix(hash21(cell + vec2(0, 1)), hash21(cell + vec2(1, 1)), blend.x), blend.y);
}

void fragment() {
	vec2 aspect = max(SCREEN_PIXEL_SIZE.x, SCREEN_PIXEL_SIZE.y) / SCREEN_PIXEL_SIZE;
	vec2 edges = min(UV, 1.0 - UV) * aspect;
	float inset = min(edges.x, edges.y);
	vec2 p = UV * aspect * 10.0 + vec2(0.0, TIME * 0.45);
	float cloud = 0.65 * cloud_noise(p) + 0.35 * cloud_noise(p * 2.8);
	float mist = 1.0 - smoothstep(0.0, 0.055 + 0.15 * cloud, inset);
	COLOR = vec4(0.35 + 0.4 * cloud, 0.014, 0.028, COLOR.a * mist * (0.32 + 0.62 * cloud));
}
