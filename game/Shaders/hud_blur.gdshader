shader_type canvas_item;

// The Hub's backdrop: the world and HUD behind it, blurred, darkened, warmed and vignetted.
// It reads the screen, so it replaces what is under it; `amount` 0 is the clear view (opening fades it in).

uniform sampler2D screen_tex : hint_screen_texture, filter_linear_mipmap;
uniform float amount : hint_range(0.0, 1.0) = 1.0;
uniform float lod = 3.2;          // mip level of the blur at full amount
uniform float dim = 0.25;         // how much darker at full amount
uniform float desaturate = 0.5;
uniform vec3 warm = vec3(1.06, 0.97, 0.84);

void fragment() {
	float l = lod * amount;
	vec2 texel = SCREEN_PIXEL_SIZE * exp2(l);
	vec3 acc = vec3(0.0);
	float wsum = 0.0;
	// A golden-angle disc of taps over the mip level: smooth, no mip blocks.
	for (int i = 0; i < 20; i++) {
		float fi = float(i) + 0.5;
		float r = sqrt(fi / 20.0);
		float a = fi * 2.39996;
		vec2 o = vec2(cos(a), sin(a)) * r * 2.2 * texel * amount; // amount 0: every tap on its own pixel, the view exact
		float w = exp(-r * r * 2.0);
		acc += textureLod(screen_tex, SCREEN_UV + o, l).rgb * w;
		wsum += w;
	}
	vec3 c = acc / wsum;
	float luma = dot(c, vec3(0.299, 0.587, 0.114));
	c = mix(c, vec3(luma) * warm, desaturate * amount);
	vec2 q = SCREEN_UV - 0.5;
	q.x *= SCREEN_PIXEL_SIZE.y / SCREEN_PIXEL_SIZE.x;
	float vig = smoothstep(0.2, 0.85, length(q));
	c *= 1.0 - dim * amount;
	c *= 1.0 - vig * 0.5 * amount;
	COLOR = vec4(c, 1.0);
}
