shader_type canvas_item;

// Label-local coordinates keep the metal's highlights continuous across glyphs.
uniform float top = 0.0;
uniform float bottom = 112.0;
uniform vec4 gold : source_color;
uniform bool icon = false; // Hub SVGs encode relief in grayscale.
varying vec2 pos;

void vertex() {
	pos = VERTEX;
}

void fragment() {
	vec2 p = icon ? UV : (pos - vec2(0.0, top)) / (bottom - top);
	float h = p.y + 0.026 * sin(3.2 * p.x);
	vec3 ivory = vec3(1.0, 0.97, 0.82);
	vec3 bronze = vec3(0.52, 0.29, 0.10);
	vec3 metal = mix(gold.rgb, ivory, smoothstep(0.12, 0.42, h));
	metal = mix(metal, bronze, smoothstep(0.36, 0.61, h));
	metal = mix(metal, gold.rgb, smoothstep(0.61, 0.88, h));

	// Catch light on the upper lip of each stroke using the font atlas coverage.
	vec2 step_uv = TEXTURE_PIXEL_SIZE * vec2(0.65, 1.15);
	float above = texture(TEXTURE, UV - step_uv).a;
	float below = texture(TEXTURE, UV + step_uv).a;
	metal = mix(metal, ivory, 1.0 - above);
	metal *= 0.62 + 0.38 * below;
	if (icon) {
		metal *= COLOR.r * (0.55 + 0.65 * gold.r);
	}
	COLOR = vec4(metal, COLOR.a);
}
