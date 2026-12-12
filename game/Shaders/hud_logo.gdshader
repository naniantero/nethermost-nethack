shader_type canvas_item;

// The title screen's logo (TitleLogo): its glyphs filled with a vertical gold gradient, light at the top,
// dark bronze at the foot. `top` and `bottom` are where the gradient starts and ends in the Label's own pixels
// (the em box, as CSS's background-clip: text with line-height 1 spans it).

uniform float top = 0.0;
uniform float bottom = 96.0;
uniform vec4 light : source_color = vec4(1.0, 0.945, 0.769, 1.0);  // #fff1c4
uniform vec4 gold : source_color = vec4(0.96, 0.82, 0.48, 1.0); // HudTheme.GoldAccent (TitleLogo sets it), at 38 %
uniform vec4 bronze : source_color = vec4(0.722, 0.537, 0.247, 1.0); // #b8893f, at 62 %
uniform vec4 dark : source_color = vec4(0.420, 0.290, 0.133, 1.0); // #6b4a22

const float GOLD_AT = 0.38;
const float BRONZE_AT = 0.62;

varying float y;

void vertex() {
	y = VERTEX.y;
}

void fragment() {
	float t = clamp((y - top) / (bottom - top), 0.0, 1.0);
	vec3 c = t < GOLD_AT ? mix(light.rgb, gold.rgb, t / GOLD_AT)
		: t < BRONZE_AT ? mix(gold.rgb, bronze.rgb, (t - GOLD_AT) / (BRONZE_AT - GOLD_AT))
		: mix(bronze.rgb, dark.rgb, (t - BRONZE_AT) / (1.0 - BRONZE_AT));
	COLOR = vec4(c, COLOR.a);
}
