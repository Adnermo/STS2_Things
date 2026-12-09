// Low-perf Silk border shader: early mask-erosion discard before polar math + branchless atan2 approx.
shader_type canvas_item;
render_mode blend_mix;

uniform vec4 main_st = vec4(1.0, 3.0, 0.25, 0.0);
uniform vec2 mask_erosion = vec2(0.4, 0.6);
uniform sampler2D mask : repeat_disable;
uniform float effect_amount : hint_range(0.0, 1.0) = 1.0;
uniform float uv_x_aspect = 1.0;

varying vec4 vertex_color;

float fast_atan2(float y, float x) {
	float ax = abs(x);
	float ay = abs(y);
	float mn = min(ax, ay);
	float mx = max(ax, ay);
	float a = mn / max(mx, 1e-6);
	float s = a * a;
	float r = ((-0.0464964749 * s + 0.15931422) * s - 0.327622764) * s * a + a;
	if (ay > ax) r = 1.57079637 - r;
	if (x < 0.0) r = 3.14159274 - r;
	if (y < 0.0) r = -r;
	return r;
}

void vertex() {
	vertex_color = COLOR;
}

void fragment() {
	vec4 mask_tex = texture(mask, UV);
	float alpha = smoothstep(mask_erosion.x, mask_erosion.x + mask_erosion.y, vertex_color.a * mask_tex.a) * effect_amount;
	if (alpha <= 0.004) {
		discard;
	}

	vec2 dir = vec2((UV.x - 0.5) * uv_x_aspect, UV.y - 0.5);
	float radius = length(dir) * 2.0;
	float angle = fast_atan2(dir.y, dir.x) * 0.15915494;
	vec2 polar_uv = fract(vec2(radius, angle)) * main_st.xy + main_st.zw * TIME;
	vec4 main_tex = texture(TEXTURE, polar_uv);
	COLOR = vec4(main_tex.rgb * vertex_color.rgb, alpha);
}
