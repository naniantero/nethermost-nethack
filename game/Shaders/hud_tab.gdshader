shader_type canvas_item;

// The selected mark of a Row (the open tab, the selected list row, a picked menu line), the Hub's
// highlight carried into lists: a soft gold glow, a 1 px hairline that fades out, a ◆ pip on it.
// centred = 1: a tab in a row of tabs (glow round the middle, the line fading at both ends, the pip
// in the middle). centred = 0: a column or a list (glow and line from the left edge fading right,
// the pip at the left end). Drawn behind the button (show_behind_parent), so the text and a cursor
// frame stay on top.
uniform vec2 size_px = vec2(120.0, 32.0);
uniform float centred : hint_range(0.0, 1.0) = 1.0;
uniform vec4 glow_color : source_color = vec4(0.96, 0.82, 0.48, 1.0);
uniform vec4 line_color : source_color = vec4(0.96, 0.82, 0.48, 1.0);
uniform vec4 pip_color : source_color = vec4(1.0, 0.85, 0.4, 1.0);
uniform float glow_alpha = 0.20;
uniform float pip_px = 3.0;      // the pip's half diagonal
uniform float line_inset = 3.5;  // the line's centre above the bottom edge (room for the pip)
uniform float line_on = 1.0;     // 0 under the cursor frame: only the glow stays

void fragment() {
	vec2 p = UV * size_px;
	float w = size_px.x;
	float ly = size_px.y - line_inset;
	float glow;
	float along;
	vec2 pip_at;
	if (centred > 0.5) {
		vec2 q = (p - vec2(0.5 * w, 0.55 * size_px.y)) / vec2(0.6 * w, 0.9 * size_px.y);
		glow = glow_alpha * (1.0 - smoothstep(0.0, 0.75, length(q)));
		float x = p.x / w;
		along = smoothstep(0.08, 0.35, x) * (1.0 - smoothstep(0.65, 0.92, x));
		pip_at = vec2(0.5 * w, ly);
	} else {
		float x = p.x / w;
		glow = mix(glow_alpha * 0.9, glow_alpha * 0.3, smoothstep(0.0, 0.6, x)) * (1.0 - smoothstep(0.6, 1.0, x));
		along = mix(1.0, 0.5, smoothstep(0.0, 0.4, x)) * (1.0 - smoothstep(0.4, 0.85, x));
		pip_at = vec2(pip_px + 1.0, ly);
	}
	float line = along * (1.0 - smoothstep(0.5, 1.0, abs(p.y - ly)));
	vec2 d = abs(p - pip_at);
	float pip = 1.0 - smoothstep(pip_px - 0.6, pip_px + 0.6, d.x + d.y);

	vec4 c = vec4(glow_color.rgb, glow);
	c = mix(c, vec4(line_color.rgb, 1.0), line * line_color.a * line_on);
	c = mix(c, vec4(pip_color.rgb, 1.0), pip * pip_color.a * line_on);
	COLOR = c;
}
