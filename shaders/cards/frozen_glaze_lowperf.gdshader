// Low-perf stylized 2D translucent ice glaze & angular Voronoi fractures for ThingsFrozen ("冻结").
// Replaces 36-cell procedural Voronoi loops with 2 seamless toroidal Voronoi LUT taps.
shader_type canvas_item;
render_mode blend_mix;

uniform sampler2D frost_tex : repeat_enable, filter_linear;
uniform sampler2D voronoi_lut : hint_default_white, repeat_enable, filter_linear;
uniform float effect_amount : hint_range(0.0, 1.0) = 1.0;
uniform float crack_stage : hint_range(0.0, 1.0) = 0.0;
uniform float crack_flash : hint_range(0.0, 1.0) = 0.0;
uniform float shatter_progress : hint_range(0.0, 1.0) = 0.0;
uniform float phase_offset = 0.0;
uniform float time_sec = -1.0;

varying vec4 vertex_color;

void vertex() {
	vertex_color = COLOR;
}

void fragment() {
	float t = (time_sec >= 0.0 ? time_sec : TIME) + phase_offset;
	vec2 uv = UV;
	float card_mask = texture(TEXTURE, uv).a;
	if (card_mask <= 0.004) {
		discard;
	}
	vec2 asp = vec2(uv.x, uv.y * 1.406);

	vec4 fn1 = texture(frost_tex, asp * 0.78);

	// 1. Ice-slab chamfer & translucent frost rim
	float edge_x = min(uv.x, 1.0 - uv.x);
	float edge_y = min(uv.y, 1.0 - uv.y);
	float border_d = min(edge_x, edge_y * 1.38);

	float rim_bevel = 1.0 - smoothstep(0.0, 0.024, border_d);
	float frost_band = 1.0 - smoothstep(0.0, 0.088, border_d);
	float ice_thin = mix(1.0, 0.88, crack_stage);

	// 2. Balanced angular frost rime across all 4 corners
	float fn_off = (fn1.g - 0.5) * 0.11;
	float d_tr = length((uv - vec2(0.97, 0.04)) * vec2(1.26, 1.44));
	float d_bl = length((uv - vec2(0.03, 0.96)) * vec2(1.24, 1.34));
	float d_br = length((uv - vec2(0.97, 0.96)) * vec2(1.24, 1.34));
	float d_tl = length((uv - vec2(0.05, 0.05)) * vec2(1.42, 1.54));

	float corner_reach = max(
		max(1.0 - smoothstep(0.05, 0.34, d_tr + fn_off),
			1.0 - smoothstep(0.05, 0.34, d_bl + fn_off)),
		max(1.0 - smoothstep(0.05, 0.34, d_br + fn_off),
			1.0 - smoothstep(0.04, 0.28, d_tl + (fn1.g - 0.5) * 0.09))
	);
	float frost_shape = smoothstep(0.34, 0.60, corner_reach * 0.82 + fn1.g * 0.32)
		* smoothstep(0.08, 0.34, corner_reach + frost_band * 0.44);

	// 3. Crisp stylized 2D diagonal ice-slab specular stripe
	float diag = uv.x * 1.10 + uv.y * 0.72;
	float sweep = fract(t * 0.16) * 2.5 - 0.42;
	float sheen_main = 1.0 - smoothstep(0.012, 0.055, abs(diag - sweep));
	float sheen_sub = (1.0 - smoothstep(0.008, 0.026, abs(diag - (sweep - 0.095)))) * 0.65;

	float static_diag = uv.x * 0.82 - uv.y * 0.64;
	float static_facet = (1.0 - smoothstep(0.04, 0.14, abs(static_diag + 0.18))) * 0.15
		+ (1.0 - smoothstep(0.015, 0.045, abs(static_diag - 0.18))) * 0.14;

	// 4. LUT-based angular Voronoi fracture panes (2 taps replacing 2x 3x3 hash loops)
	vec2 c_warp = (fn1.rg - vec2(0.5)) * 0.045;
	vec2 vor_uv = (asp * 3.15 + c_warp + vec2(1.4, 0.8)) * 0.16666667;
	vec4 v1 = texture(voronoi_lut, vor_uv);
	vec4 v2 = texture(voronoi_lut, vor_uv * 0.68 + vec2(0.41, 0.29));

	// G = 6x6 primary (f2 - f1), B = 6x6 cell id, A = 11x11 fine (f2 - f1)
	float edge_d = min(v1.g, mix(1.0, v2.a * 1.45, 0.40 * crack_stage));
	float cell_id = v1.b;

	float main_crack = 1.0 - smoothstep(0.010, 0.036, edge_d);
	float crack_shadow = (1.0 - smoothstep(0.028, 0.070, edge_d)) * (1.0 - main_crack);
	float pane_tilt = (cell_id - 0.5) * 0.24 * crack_stage;

	// Keep description text band clean and readable
	float in_text_x = smoothstep(0.14, 0.22, uv.x) * (1.0 - smoothstep(0.78, 0.86, uv.x));
	float in_text_y = smoothstep(0.59, 0.67, uv.y) * (1.0 - smoothstep(0.86, 0.92, uv.y));
	float text_clarity = 1.0 - 0.52 * (in_text_x * in_text_y);

	float crack_vis = clamp(crack_stage * 1.05 + shatter_progress * 1.25 + crack_flash * 0.82, 0.0, 1.0);
	float idle_corner_crack = main_crack * smoothstep(0.45, 0.85, corner_reach) * 0.26;
	float crack_hi = clamp(max(idle_corner_crack, main_crack * 0.96 * crack_vis * text_clarity), 0.0, 1.0);
	float crack_sh = crack_shadow * crack_vis * text_clarity * 0.56;

	// 5. Compose stylized glacier glass
	vec3 col_deep_ice = vec3(0.16, 0.46, 0.70);
	vec3 col_clear_ice = vec3(0.50, 0.84, 0.96);
	vec3 col_frost = mix(vec3(0.68, 0.92, 0.98), vec3(0.92, 0.98, 1.00), smoothstep(0.35, 0.72, mix(fn1.g, v1.r, 0.35)));
	vec3 col_bevel = vec3(0.88, 0.97, 1.00) * 1.14;

	float base_a = (0.11 + frost_band * 0.20 + max(0.0, pane_tilt) * 0.14) * ice_thin;
	vec3 col = mix(col_clear_ice, col_deep_ice, frost_band * 0.44 - pane_tilt * 0.45);
	col = mix(col, col_bevel, rim_bevel * 0.80);
	float alpha = clamp(base_a + rim_bevel * 0.40, 0.0, 0.72);

	float rime_a = frost_shape * 0.48 * ice_thin;
	col = mix(col, col_frost, clamp(rime_a * 1.35, 0.0, 1.0));
	alpha = clamp(alpha + rime_a * 0.62, 0.0, 0.78);

	float sheen_tot = clamp(sheen_main * 0.56 + sheen_sub * 0.34, 0.0, 0.80);
	col += vec3(0.84, 0.96, 1.00) * sheen_tot * ice_thin + vec3(0.76, 0.95, 1.00) * static_facet * ice_thin;
	alpha = clamp(alpha + (sheen_tot * 0.36 + static_facet * 0.26) * ice_thin, 0.0, 0.86);

	col = mix(col, vec3(0.08, 0.25, 0.44), crack_sh * 0.84);
	alpha = max(alpha, crack_sh * 0.46);
	col = mix(col, vec3(0.95, 0.99, 1.00) * (1.20 + 0.50 * crack_flash), crack_hi);
	alpha = max(alpha, crack_hi * 0.94);

	col = mix(col, vec3(0.84, 0.98, 1.00) * 1.40, crack_flash * 0.46);
	alpha = clamp(alpha + crack_flash * 0.18, 0.0, 0.95);

	// 6. Polygonal Voronoi pane shatter & corner-inward freeze
	float dissolve = 1.0;
	if (shatter_progress > 0.001) {
		float cell_order = clamp(cell_id * 0.66 + (1.0 - length(uv - vec2(0.5))) * 0.34, 0.0, 1.0);
		float cut = shatter_progress * 1.18;
		float alive = smoothstep(cut - 0.12, cut + 0.05, cell_order);
		float edge_flash = alive * (1.0 - alive) * 4.0;
		col += vec3(0.86, 0.99, 1.00) * edge_flash * 0.92;
		dissolve *= alive;
	} else if (effect_amount < 0.998) {
		float key = clamp(corner_reach * 0.44 + frost_band * 0.30 + fn1.g * 0.26, 0.0, 1.0);
		float cut = (1.0 - effect_amount) * 1.16;
		dissolve = smoothstep(cut - 0.16, cut + 0.08, key) * smoothstep(0.0, 0.06, effect_amount);
	}

	COLOR = vec4(clamp(col * vertex_color.rgb, vec3(0.0), vec3(1.75)), alpha * vertex_color.a * dissolve * card_mask);
}
