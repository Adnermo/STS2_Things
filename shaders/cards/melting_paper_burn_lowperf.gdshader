// Low-perf realistic burning-paper hole & progressive burn-to-ash shader for ThingsMelting ("燃蚀").
// Preserves true transparent hole, jagged organic contour, toasted parchment halo, charred soot band,
// silvery-grey ash lip, and living orange-gold ember rim using fast 2-octave noise + analytic harmonics.
shader_type canvas_item;
render_mode unshaded, blend_mix;

uniform vec2 burn_center = vec2(0.72, 0.34);
uniform float burn_radius : hint_range(0.0, 1.8) = 0.078;
uniform float ember_heat : hint_range(0.0, 1.5) = 1.0;
uniform float burn_seed = 1.73;
uniform float time_sec = -1.0;
uniform float aspect_ratio = 0.76;

varying vec4 v_color;

float hash21(vec2 p) {
	vec3 p3 = fract(vec3(p.xyx) * 0.1031);
	p3 += dot(p3, p3.yzx + 33.33);
	return fract((p3.x + p3.y) * p3.z);
}

float vnoise(vec2 p) {
	vec2 i = floor(p);
	vec2 f = fract(p);
	vec2 u = f * f * (3.0 - 2.0 * f);
	return mix(
		mix(hash21(i), hash21(i + vec2(1.0, 0.0)), u.x),
		mix(hash21(i + vec2(0.0, 1.0)), hash21(i + vec2(1.0, 1.0)), u.x),
		u.y
	);
}

float fbm2(vec2 p) {
	const mat2 rot = mat2(vec2(0.80, 0.60), vec2(-0.60, 0.80));
	return 0.64 * vnoise(p) + 0.36 * vnoise(rot * p * 2.04 + vec2(17.1, 31.7));
}

void vertex() {
	v_color = COLOR;
}

void fragment() {
	float t = time_sec >= 0.0 ? time_sec : TIME;
	float hole_presence = smoothstep(0.002, 0.030, burn_radius);

	if (hole_presence <= 0.0005) {
		vec4 untouched = texture(TEXTURE, UV);
		if (untouched.a < 0.004) {
			discard;
		}
		vec3 straight_rgb = clamp(untouched.rgb / max(untouched.a, 0.004), vec3(0.0), vec3(1.5));
		COLOR = vec4(straight_rgb * v_color.rgb, untouched.a * v_color.a);
	} else {
		vec2 iso_d = (UV - burn_center) * vec2(aspect_ratio, 1.0);
		float quick_r = length(iso_d);
		float collapse_phase = smoothstep(0.22, 0.52, burn_radius);

		float max_influence = burn_radius * 1.28 + 0.24 + collapse_phase * 0.16;
		bool in_upward_plume = (UV.y < burn_center.y)
			&& (abs(iso_d.x) < max(burn_radius * 1.45 + 0.12, 0.18))
			&& (quick_r < max_influence + 0.14);

		if (quick_r > max_influence && !in_upward_plume) {
			vec4 untouched = texture(TEXTURE, UV);
			if (untouched.a < 0.004) {
				discard;
			}
			vec3 straight_rgb = clamp(untouched.rgb / max(untouched.a, 0.004), vec3(0.0), vec3(1.5));
			COLOR = vec4(straight_rgb * v_color.rgb, untouched.a * v_color.a);
		} else {
			vec2 seed_off = vec2(burn_seed * 19.37, burn_seed * 41.83);
			float fiber_angle = burn_seed * 2.39996;
			float cs = cos(fiber_angle);
			float sn = sin(fiber_angle);
			vec2 elong_d = mat2(vec2(cs, sn), vec2(-sn, cs)) * iso_d;
			float base_dist = length(elong_d * vec2(0.84, 1.19));

			// Guarded atan(y, x) + multi-harmonic angular irregularity for jagged non-circular holes
			float ang = (length(elong_d) > 1e-4) ? atan(elong_d.y, elong_d.x) : 0.0;
			float ang_warp = (
				sin(ang * 2.0 + burn_seed * 1.37) * 0.46
				+ cos(ang * 3.0 - burn_seed * 2.19) * 0.30
				+ sin(ang * 5.0 + burn_seed * 0.71) * 0.15
				+ cos(ang * 8.0 - burn_seed * 3.11) * 0.09
			) * clamp(burn_radius * 0.28, 0.010, 0.048) * hole_presence;

			// Fast 2-octave erosion field + single anisotropic fiber serration (replaces 10 FBM calls)
			vec2 p_coord = iso_d + seed_off * 0.07;
			float n_macro = fbm2(p_coord * 6.4 + vec2(3.1, 7.4)) - 0.5;
			float n_med = vnoise(p_coord * 19.5 + vec2(n_macro * 1.4, -n_macro * 1.1) + vec2(4.2, 8.9)) - 0.5;
			float n_fiber = vnoise(elong_d * vec2(52.0, 102.0) + seed_off) - 0.5;

			float lobe_scale = mix(0.052, 0.182, smoothstep(0.04, 0.48, burn_radius)) * hole_presence;
			float med_scale = mix(0.024, 0.056, smoothstep(0.04, 0.40, burn_radius)) * hole_presence;
			float fib_scale = mix(0.007, 0.014, smoothstep(0.03, 0.25, burn_radius)) * hole_presence;

			float eroded_dist = base_dist + ang_warp + n_macro * lobe_scale + n_med * med_scale + n_fiber * fib_scale;

			// Secondary ember breakthrough during progressive burn-away collapse (reuses n_macro/n_med)
			if (collapse_phase > 0.001) {
				float pocket = clamp(0.5 + n_macro * 0.72 + n_med * 0.45 + 0.10 * sin(p_coord.y * 16.0 - t * 1.2), 0.0, 1.0);
				eroded_dist -= smoothstep(0.62, 0.85, pocket) * collapse_phase * 0.092;
			}

			float d_edge = eroded_dist - burn_radius;

			// Subtle heat-curl UV tug along active combustion rim
			float curl_band = (1.0 - smoothstep(0.0, 0.070, max(d_edge, 0.0))) * hole_presence;
			float curl_strength = (0.0012 + 0.0028 * collapse_phase) * curl_band;
			vec2 dir_out = iso_d / max(quick_r, 0.001);
			vec2 sample_uv = clamp(UV - dir_out * (curl_strength * (0.75 + 0.50 * n_med)), vec2(0.001), vec2(0.999));

			vec4 card = texture(TEXTURE, sample_uv);
			if (card.a < 0.004) {
				discard;
			}

			// Fragile perforated pale-grey ash lip & transient ash islands during collapse
			float ash_lace = clamp(0.5 + n_fiber * 0.85 + n_med * 0.42, 0.0, 1.0);
			float island_field = clamp(0.52 + n_med * 0.65 + n_fiber * 0.45, 0.0, 1.0);
			float island_mask = smoothstep(-0.032, -0.008, d_edge) * smoothstep(0.68, 0.84, island_field) * collapse_phase;

			float ash_cutoff = -0.0032 - 0.0074 * smoothstep(0.28, 0.78, ash_lace);
			float void_alpha = smoothstep(ash_cutoff - 0.0020, ash_cutoff + 0.0020, d_edge);
			float paper_alpha = mix(1.0, clamp(max(void_alpha, island_mask * 0.92), 0.0, 1.0), hole_presence);
			if (paper_alpha < 0.01) {
				discard;
			}

			vec3 paper_rgb = clamp(card.rgb / max(card.a, 0.004), vec3(0.0), vec3(1.5));
			float paper_luma = dot(paper_rgb, vec3(0.299, 0.587, 0.114));
			float rim_scale = mix(0.66, 1.06, smoothstep(0.055, 0.34, burn_radius));

			// 1. Toasted parchment heat-scorch halo + upward soot stain
			float plume_width = max(burn_radius * 1.15 + 0.075, 0.075);
			float ux = ((UV.x - burn_center.x) * aspect_ratio) / plume_width;
			float upward = clamp((burn_center.y - UV.y) * 2.9, 0.0, 1.0) * exp(-(ux * ux));

			float grain = clamp(0.5 + n_med * 0.70 + n_fiber * 0.35, 0.0, 1.0);
			float plume_n = upward > 0.004 ? vnoise(vec2(p_coord.x * 14.0, p_coord.y * 8.5 + t * 0.08)) : 0.0;

			float scorch_span = (0.074 + 0.038 * grain + 0.064 * upward * (0.45 + 0.55 * plume_n)) * rim_scale;
			float scorch_raw = (1.0 - smoothstep(0.010 * rim_scale, scorch_span, d_edge)) * hole_presence;
			float scorch_outer = smoothstep(0.0, 0.72, scorch_raw);
			float scorch_deep = smoothstep(0.32, 0.96, scorch_raw);

			vec3 toasted = paper_rgb * vec3(0.76, 0.48, 0.25);
			vec3 roasted = paper_rgb * vec3(0.26, 0.118, 0.044);
			float soot_stain = upward * (1.0 - smoothstep(0.012, 0.16 * rim_scale, d_edge)) * (0.35 + 0.65 * plume_n) * 0.44 * hole_presence;

			vec3 col = mix(paper_rgb, toasted, scorch_outer * 0.80);
			col = mix(col, roasted, scorch_deep * 0.90);
			col = mix(col, col * vec3(0.38, 0.32, 0.30), soot_stain);

			// 2. Matte carbonized dark-brown/soot char band + curled-paper crease shadow
			float char_jitter = ((grain - 0.5) * 0.011 + n_fiber * 0.008) * rim_scale;
			float char_mask = (1.0 - smoothstep(0.008 * rim_scale, 0.031 * rim_scale + char_jitter, d_edge)) * hole_presence;
			vec3 char_col = mix(vec3(0.036, 0.022, 0.018), vec3(0.125, 0.080, 0.062), ash_lace * 0.72 + paper_luma * 0.10);

			float curl_crease = smoothstep(0.014 * rim_scale, 0.024 * rim_scale, d_edge)
				* (1.0 - smoothstep(0.024 * rim_scale, 0.038 * rim_scale, d_edge))
				* hole_presence;
			col *= (1.0 - curl_crease * 0.30);
			col = mix(col, char_col, char_mask * 0.97);

			// 3. Fragile silvery-grey ash lip clinging to the inner edge of the void
			float ash_lip = (1.0 - smoothstep(-0.0025, 0.0058 * rim_scale, d_edge)) * hole_presence;
			vec3 ash_col = mix(vec3(0.22, 0.20, 0.19), vec3(0.62, 0.58, 0.54), smoothstep(0.22, 0.80, ash_lace));
			col = mix(col, ash_col, clamp(max(ash_lip * 0.90, island_mask * 0.78), 0.0, 0.94));

			// 4. Living glowing crimson -> molten orange -> gold -> white-hot ember rim
			float h_lin = clamp(ember_heat, 0.0, 1.35);
			float h_hot = h_lin * sqrt(max(h_lin, 0.0)) * smoothstep(0.0, 0.025, h_lin);

			float crawl_a = vnoise(p_coord * 15.0 + vec2(t * 0.30, -t * 0.44) + seed_off * 0.3);
			float pocket_arc = 0.50
				+ 0.28 * sin(ang * 2.0 + t * 0.85 + burn_seed * 1.9)
				+ 0.18 * cos(ang * 3.0 - t * 1.15 + burn_seed * 0.7)
				+ 0.10 * sin(ang * 7.0 + t * 2.10 - burn_seed * 1.3);
			float flicker = 0.48 * crawl_a + 0.18 * grain + 0.34 * clamp(pocket_arc, 0.0, 1.0);

			float min_ember = mix(0.06, 0.46, collapse_phase);
			float ember_activity = clamp(
				mix(min_ember, 1.28, smoothstep(0.32, 0.76, flicker)) + collapse_phase * 0.28,
				0.0,
				1.42
			);

			float coal_band = smoothstep(-0.0045 * rim_scale, 0.0022 * rim_scale, d_edge)
				* (1.0 - smoothstep(0.0055 * rim_scale, (0.019 + 0.007 * crawl_a) * rim_scale, d_edge));
			float flame_thread = smoothstep(-0.0022 * rim_scale, 0.0014 * rim_scale, d_edge)
				* (1.0 - smoothstep(0.0032 * rim_scale, 0.0092 * rim_scale, d_edge));
			float hot_pockets = smoothstep(0.56, 0.80, flicker + collapse_phase * 0.14) * flame_thread;
			float island_ember = island_mask * (1.0 - smoothstep(0.72, 0.85, island_field)) * 0.85;

			float e_mask = clamp((coal_band * 0.84 + flame_thread * 0.58 + island_ember) * ember_activity * hole_presence, 0.0, 1.42);

			vec3 col_cherry = vec3(0.62, 0.055, 0.010);
			vec3 col_orange = vec3(1.00, 0.34, 0.028) * 1.18;
			vec3 col_gold = vec3(1.00, 0.72, 0.15) * 1.30;
			vec3 col_white = vec3(1.00, 0.96, 0.76) * 1.48;

			vec3 ember_rgb = col_cherry * smoothstep(0.06, 0.44, e_mask) * h_lin;
			ember_rgb = mix(ember_rgb, col_orange, smoothstep(0.28, 0.72, e_mask) * clamp(h_lin, 0.0, 1.0));
			ember_rgb += col_gold * (flame_thread * ember_activity * 0.86 * h_hot * hole_presence);
			ember_rgb += col_white * (hot_pockets * 1.04 * h_hot * hole_presence);

			float ember_replace = clamp(e_mask * 0.86 * clamp(h_lin, 0.0, 1.0), 0.0, 1.0);
			col = mix(col, ember_rgb, ember_replace * 0.72) + ember_rgb * 0.50;

			float bounce = (1.0 - smoothstep(0.006 * rim_scale, 0.048 * rim_scale, max(d_edge, 0.0)))
				* smoothstep(-0.002, 0.010 * rim_scale, d_edge)
				* ember_activity * h_lin * hole_presence;
			col += vec3(0.95, 0.30, 0.035) * bounce * 0.20;

			float final_alpha = clamp(card.a * paper_alpha, 0.0, 1.0);
			COLOR = vec4(clamp(col * v_color.rgb, vec3(0.0), vec3(1.90)), final_alpha * v_color.a);
		}
	}
}
