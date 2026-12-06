shader_type canvas_item;
render_mode unshaded, blend_add;

// Faceted Cathedral Rose-Window Prism Burst & Anamorphic Optical Impact shader
// for ThingsPrismRefractionPower (used at BOTH the struck sparrow deflection node and the ally impact node).
// Produces crisp cut-crystal caustic rays, an octagonal/diamond Gothic cathedral lens ring with
// iridescent chromatic aberration, and a directional optical flare cross!

uniform float progress : hint_range(0.0, 1.0) = 0.0;
uniform float impact_angle = 0.0;
uniform float is_target_mode : hint_range(0.0, 1.0) = 0.0;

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

void fragment() {
	float fade = 1.0 - smoothstep(0.15, 1.0, progress);
	if (fade < 0.004) {
		discard;
	}

	vec2 p = UV * 2.0 - 1.0;
	float r = length(p);
	if (r > 1.0) {
		discard;
	}

	float ang = (dot(p, p) > 1e-8) ? atan(p.y, p.x) : 0.0;
	float ease_out = 1.0 - (1.0 - progress) * (1.0 - progress);

	// Rotate into impact beam frame for directional anamorphic crystal slash flare
	float cs = cos(-impact_angle);
	float sn = sin(-impact_angle);
	vec2 rp = vec2(p.x * cs - p.y * sn, p.x * sn + p.y * cs);

	// 1. Cut-crystal cathedral rose caustic rays (8 crisp tapered rays + 8 delicate sub-rays)
	float spin = mix(0.45, -0.55, is_target_mode) * progress;
	float ray8 = pow(abs(cos((ang + spin) * 4.0)), 14.0);
	float ray_sub = pow(abs(cos((ang - spin * 0.7 + 0.3927) * 4.0)), 22.0);
	float ray_len = mix(0.28, 0.92, ease_out);
	float ray_env = exp(-r * (3.6 - 1.4 * ease_out)) * (1.0 - smoothstep(ray_len * 0.2, ray_len + 0.14, r));
	vec3 ray_tint = rainbow_angle(ang + spin * 2.0 + is_target_mode * 1.2);

	// 2. Faceted Gothic octagonal prism shockwave ring with physical RGB chromatic aberration!
	float oct_ang = mod(ang + spin * 0.6 + PI / 8.0, PI / 4.0) - PI / 8.0;
	float oct_r = r * cos(oct_ang) / cos(PI / 8.0);
	float ring_rad = mix(0.16, 0.76, ease_out);
	float ring_w = mix(0.055, 0.022, progress);
	float ring_dr = (oct_r - (ring_rad + 0.026)) / ring_w;
	float ring_dg = (oct_r - ring_rad) / ring_w;
	float ring_db = (oct_r - (ring_rad - 0.026)) / ring_w;
	float ring_r = exp(-(ring_dr * ring_dr));
	float ring_g = exp(-(ring_dg * ring_dg));
	float ring_b = exp(-(ring_db * ring_db));
	vec3 chroma_ring = vec3(ring_r * 1.00, ring_g * 0.88, ring_b * 1.05);
	// Subtle petal modulation around the octagonal cathedral glass ring
	float petal_mod = 0.70 + 0.30 * cos((ang + spin * 0.6) * 8.0);
	chroma_ring *= petal_mod;

	// 3. Secondary inner diamond refraction facet (source deflection shield / target shatter star)
	float dia_r = abs(rp.x) + abs(rp.y);
	float dia_rad = mix(0.14, 0.48, ease_out);
	float dia_d = (dia_r - dia_rad) / 0.024;
	float dia_edge = exp(-(dia_d * dia_d));
	float dia_fill = (1.0 - smoothstep(0.0, dia_rad, dia_r)) * (1.0 - smoothstep(0.0, 0.45, progress));

	// 4. Directional anamorphic lens-flare cross aligned to incoming refraction angle!
	float flare_main = exp(-abs(rp.y) * 26.0) * exp(-abs(rp.x) * (2.6 + 1.8 * progress));
	float flare_cross = exp(-abs(rp.x) * 28.0) * exp(-abs(rp.y) * (3.8 + 2.2 * progress));
	float core_flash = exp(-r * r * 36.0) * (1.0 - smoothstep(0.0, 0.55, progress));

	vec3 col = vec3(0.0);
	col += mix(vec3(1.00, 0.94, 0.84), ray_tint, 0.78) * (ray8 * 1.05 + ray_sub * 0.62) * ray_env;
	col += chroma_ring * mix(0.84, 1.08, is_target_mode);
	col += mix(vec3(1.00, 0.78, 0.28), vec3(0.28, 0.88, 1.00), is_target_mode) * (dia_edge * 0.74 + dia_fill * 0.24);
	col += mix(vec3(1.00, 0.94, 0.78), vec3(0.68, 0.92, 1.00), is_target_mode) * (flare_main * 0.96 + flare_cross * 0.62);
	col += vec3(1.00, 0.98, 0.94) * core_flash * 0.76;

	// Clean outer radial edge fade so the square quad boundary is 100% invisible!
	float edge_fade = 1.0 - smoothstep(0.76, 0.99, r);
	col *= fade * edge_fade;

	float alpha = clamp(max(col.r, max(col.g, col.b)), 0.0, 1.0);
	if (alpha < 0.004) {
		discard;
	}
	COLOR = vec4(col, alpha);
}
