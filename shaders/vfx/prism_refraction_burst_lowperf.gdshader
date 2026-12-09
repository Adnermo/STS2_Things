shader_type canvas_item;
render_mode unshaded, blend_add;

// Low-perf Faceted Cathedral Rose-Window Prism Burst & Anamorphic Optical Impact shader.
// 100% uniform-compatible with prism_refraction_burst.gdshader:
//   - Hoists per-burst fade/spin/radii/rotations/colors into vertex()
//   - Replaces pow(..., 14.0/22.0) and all fragment exp() with exact power squaring + algebraic falloffs

uniform float progress : hint_range(0.0, 1.0) = 0.0;
uniform float impact_angle = 0.0;
uniform float is_target_mode : hint_range(0.0, 1.0) = 0.0;

varying vec4 v_timing; // (fade, spin, ray_len, ray_decay)
varying vec4 v_rot;    // (cs, sn, ring_rad, ring_w_inv)
varying vec4 v_misc;   // (dia_rad, dia_fade, flare_k1, flare_k2)
varying vec4 v_tint;   // (core_fade, ring_tint_scale, 0, 0)
varying vec3 v_dia_col;
varying vec3 v_flare_col;

void vertex() {
	float p = progress;
	float ease_out = 1.0 - (1.0 - p) * (1.0 - p);
	float fade = 1.0 - smoothstep(0.15, 1.0, p);
	float spin = mix(0.45, -0.55, is_target_mode) * p;
	float ray_len = mix(0.28, 0.92, ease_out);

	v_timing = vec4(fade, spin, ray_len, 3.6 - 1.4 * ease_out);
	v_rot = vec4(
		cos(-impact_angle),
		sin(-impact_angle),
		mix(0.16, 0.76, ease_out),
		1.0 / mix(0.055, 0.022, p)
	);
	v_misc = vec4(
		mix(0.14, 0.48, ease_out),
		1.0 - smoothstep(0.0, 0.45, p),
		2.6 + 1.8 * p,
		3.8 + 2.2 * p
	);
	v_tint = vec4(
		1.0 - smoothstep(0.0, 0.55, p),
		mix(0.84, 1.08, is_target_mode),
		0.0,
		0.0
	);
	v_dia_col = mix(vec3(1.00, 0.78, 0.28), vec3(0.28, 0.88, 1.00), is_target_mode);
	v_flare_col = mix(vec3(1.00, 0.94, 0.78), vec3(0.68, 0.92, 1.00), is_target_mode);
}

vec3 rainbow_angle(float a) {
	vec3 ruby = vec3(1.00, 0.22, 0.34);
	vec3 gold = vec3(1.00, 0.80, 0.26);
	vec3 cyan = vec3(0.22, 0.86, 1.00);
	vec3 violet = vec3(0.62, 0.38, 1.00);
	float u = fract(a / TAU);
	if (u < 0.25) return mix(ruby, gold, u * 4.0);
	if (u < 0.50) return mix(gold, cyan, (u - 0.25) * 4.0);
	if (u < 0.75) return mix(cyan, violet, (u - 0.50) * 4.0);
	return mix(violet, ruby, (u - 0.75) * 4.0);
}

float fast_gauss(float d2_scaled) {
	if (d2_scaled > 9.0) {
		return 0.0;
	}
	float k = 1.0 / (1.0 + 0.56 * d2_scaled);
	return k * k;
}

float fast_exp_neg(float x) {
	if (x > 9.0) {
		return 0.0;
	}
	float k = 1.0 / (1.0 + 0.5 * x);
	return k * k;
}

void fragment() {
	float fade = v_timing.x;
	if (fade < 0.004) {
		discard;
	}

	vec2 p = UV * 2.0 - 1.0;
	float r2 = dot(p, p);
	if (r2 > 1.0) {
		discard;
	}
	float r = sqrt(r2);

	float ang = (r2 > 1e-8) ? atan(p.y, p.x) : 0.0;
	vec2 rp = vec2(p.x * v_rot.x - p.y * v_rot.y, p.x * v_rot.y + p.y * v_rot.x);

	float spin = v_timing.y;
	float c1 = abs(cos((ang + spin) * 4.0));
	float c1_2 = c1 * c1;
	float c1_4 = c1_2 * c1_2;
	float ray8 = (c1_4 * c1_4) * c1_4 * c1_2;

	float c2 = abs(cos((ang - spin * 0.7 + 0.3927) * 4.0));
	float c2_2 = c2 * c2;
	float c2_4 = c2_2 * c2_2;
	float c2_8 = c2_4 * c2_4;
	float ray_sub = (c2_8 * c2_8) * c2_4 * c2_2;

	float ray_len = v_timing.z;
	float ray_env = fast_exp_neg(r * v_timing.w) * (1.0 - smoothstep(ray_len * 0.2, ray_len + 0.14, r));
	vec3 ray_tint = rainbow_angle(ang + spin * 2.0 + is_target_mode * 1.2);

	float oct_ang = mod(ang + spin * 0.6 + PI / 8.0, PI / 4.0) - PI / 8.0;
	float oct_r = r * cos(oct_ang) / cos(PI / 8.0);
	float ring_rad = v_rot.z;
	float ring_w_inv = v_rot.w;
	float ring_dr = (oct_r - (ring_rad + 0.026)) * ring_w_inv;
	float ring_dg = (oct_r - ring_rad) * ring_w_inv;
	float ring_db = (oct_r - (ring_rad - 0.026)) * ring_w_inv;
	float ring_r = fast_gauss(ring_dr * ring_dr);
	float ring_g = fast_gauss(ring_dg * ring_dg);
	float ring_b = fast_gauss(ring_db * ring_db);
	float petal_mod = 0.70 + 0.30 * cos((ang + spin * 0.6) * 8.0);
	vec3 chroma_ring = vec3(ring_r * 1.00, ring_g * 0.88, ring_b * 1.05) * petal_mod;

	float dia_r = abs(rp.x) + abs(rp.y);
	float dia_rad = v_misc.x;
	float dia_d = (dia_r - dia_rad) / 0.024;
	float dia_edge = fast_gauss(dia_d * dia_d);
	float dia_fill = (1.0 - smoothstep(0.0, dia_rad, dia_r)) * v_misc.y;

	float ax = abs(rp.x);
	float ay = abs(rp.y);
	float flare_main = fast_exp_neg(ay * 26.0) * fast_exp_neg(ax * v_misc.z);
	float flare_cross = fast_exp_neg(ax * 28.0) * fast_exp_neg(ay * v_misc.w);
	float core_flash = fast_gauss(r2 * 36.0) * v_tint.x;

	vec3 col = vec3(0.0);
	col += mix(vec3(1.00, 0.94, 0.84), ray_tint, 0.78) * (ray8 * 1.05 + ray_sub * 0.62) * ray_env;
	col += chroma_ring * v_tint.y;
	col += v_dia_col * (dia_edge * 0.74 + dia_fill * 0.24);
	col += v_flare_col * (flare_main * 0.96 + flare_cross * 0.62);
	col += vec3(1.00, 0.98, 0.94) * core_flash * 0.76;

	float edge_fade = 1.0 - smoothstep(0.76, 0.99, r);
	col *= fade * edge_fade;

	float alpha = clamp(max(col.r, max(col.g, col.b)), 0.0, 1.0);
	if (alpha < 0.004) {
		discard;
	}
	COLOR = vec4(col, alpha);
}
