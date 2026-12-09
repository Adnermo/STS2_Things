shader_type canvas_item;
render_mode unshaded;

// Lightweight steady-state shader for World 0 (normal Journey stone corridor & Starry Night T0..T3)
// when style_motion_mode <= 0.5, style_full_world < 0.5, and style_wave_active <= 0.001.
// Uses the exact uniform names and pixel math of journey_corridor_lighting.gdshader with:
//   - Zero wave SDFs and zero Worlds 1..7 code (tiny VGPR footprint!)
//   - Exact paint_order (flow.a) pre-test at T1-T2 (0.005 < progress < 0.995) so unpainted stone pixels
//     skip the Starry Night dual-phase oil shader completely, and pixels outside the active frontier band
//     skip the 3-tap vg_brush_ripple() noise completely!

uniform sampler2D window_mask : hint_default_black, repeat_enable, filter_linear_mipmap;
uniform sampler2D left_window_mask : hint_default_black, repeat_disable, filter_linear_mipmap;
uniform sampler2D right_window_mask : hint_default_black, repeat_disable, filter_linear_mipmap;
uniform float has_left_mask = 0.0;
uniform float has_right_neighbor = 0.0;
uniform float dynamic_ray_active = 0.0;
uniform float cycle_beam_scale : hint_range(0.0, 1.5) = 1.0;

uniform float mood_day : hint_range(0.0, 1.0) = 1.0;
uniform float mood_dusk : hint_range(0.0, 1.0) = 0.0;
uniform float mood_night : hint_range(0.0, 1.0) = 0.0;
uniform float dawn_cool_bias : hint_range(0.0, 1.0) = 0.0;
uniform float van_gogh_progress : hint_range(0.0, 1.0) = 0.0;
uniform float van_gogh_surge : hint_range(0.0, 1.0) = 0.0;
uniform sampler2D van_gogh_oil_corridor : hint_default_black, repeat_disable, filter_linear_mipmap;
uniform sampler2D van_gogh_corridor_flow : hint_default_black, repeat_disable, filter_linear;
uniform float van_gogh_has_tex = 0.0;
uniform vec3 style_target_tint = vec3(1.0, 1.0, 1.0);
uniform float style_flow_speed : hint_range(0.0, 4.0) = 1.0;
uniform vec3 style_wave_crest_color = vec3(1.00, 0.86, 0.42);
uniform vec3 style_wave_glow_color = vec3(0.26, 0.62, 1.00);
uniform sampler2D stained_glass_light : hint_default_white, repeat_disable, filter_linear_mipmap;
uniform float stained_glass_strength : hint_range(0.0, 1.0) = 0.0;
uniform float refract_pulse : hint_range(0.0, 1.0) = 0.0;

uniform float time_sec = -1.0;
uniform float time_offset = 0.0;
uniform float horizon_y : hint_range(0.35, 0.65) = 0.433;
uniform float floor_light_slope_x : hint_range(-0.6, 0.6) = 0.24;
uniform float floor_light_strength : hint_range(0.0, 0.8) = 0.24;

uniform float sconce_y : hint_range(0.15, 0.55) = 0.299;
uniform float sconce_glow_strength : hint_range(0.0, 0.9) = 0.44;
uniform int lantern_count = 6;
uniform vec4 sconce_xs_a = vec4(0.223, 0.277, 0.473, 0.527);
uniform vec4 sconce_xs_b = vec4(0.723, 0.777, -1.0, -1.0);

float periodic_cloud_pulse(float x, float t) {
	float w1 = sin(x * TAU - t * 0.65);
	float w2 = sin(x * TAU * 2.0 - t * 1.05 + 1.7);
	return 0.84 + 0.16 * (0.65 * w1 + 0.35 * w2);
}

float sample_floor_mask_chained_lod(vec2 p, float lod) {
	float py = clamp(p.y, 0.02, horizon_y);
	if (p.x >= 0.0 && p.x <= 1.0) {
		return textureLod(window_mask, vec2(clamp(p.x, 0.002, 0.998), py), lod).r;
	}
	if (p.x < 0.0 && p.x >= -1.0 && has_left_mask > 0.5) {
		return textureLod(left_window_mask, vec2(clamp(p.x + 1.0, 0.002, 0.998), py), lod).r;
	}
	if (p.x > 1.0 && p.x <= 2.0 && has_right_neighbor > 0.5) {
		return textureLod(right_window_mask, vec2(clamp(p.x - 1.0, 0.002, 0.998), py), lod).r;
	}
	return 0.0;
}

float lantern_halo(vec2 uv, float sx, float sy) {
	if (sx < -0.2) {
		return 0.0;
	}
	vec2 d = (uv - vec2(sx, sy)) * vec2(2.88, 0.92);
	float r2 = dot(d, d);
	if (r2 > 0.85) {
		return 0.0;
	}
	float r = sqrt(r2);
	return exp(-r * 11.2) * 0.68 + exp(-r * 4.5) * 0.32;
}

float vg_hash21(vec2 p) {
	p = fract(p * vec2(123.34, 456.21));
	p += dot(p, p + 45.32);
	return fract(p.x * p.y);
}

float vg_vnoise(vec2 p) {
	vec2 i = floor(p);
	vec2 f = fract(p);
	vec2 u = f * f * (3.0 - 2.0 * f);
	return mix(
		mix(vg_hash21(i), vg_hash21(i + vec2(1.0, 0.0)), u.x),
		mix(vg_hash21(i + vec2(0.0, 1.0)), vg_hash21(i + vec2(1.0, 1.0)), u.x),
		u.y);
}

float vg_brush_ripple(vec2 uv, vec2 dir, float t) {
	vec2 p = uv * vec2(2.1333, 1.0);
	vec2 d = normalize(dir + vec2(0.0001)) * 0.016;
	vec2 drift = dir * (t * 0.28);
	float s =
		vg_vnoise((p - d) * 24.0 - drift) * 0.30 +
		vg_vnoise( p      * 24.0 - drift) * 0.40 +
		vg_vnoise((p + d) * 24.0 - drift) * 0.30;
	return (s - 0.5);
}

vec3 sample_starry_oil_from_flow(
	vec2 uv,
	vec2 flow_dir,
	float coh,
	float paint_order,
	float t,
	float progress,
	float surge,
	float is_floor,
	float floor_depth
) {
	float phase_jitter = vg_vnoise(uv * vec2(13.0, 7.0)) * 0.40;
	float speed = (0.18 + 0.16 * progress + 0.38 * surge) * style_flow_speed;
	float ph = t * speed + phase_jitter;
	float p0 = fract(ph);
	float p1 = fract(ph + 0.5);
	float w0 = 1.0 - abs(2.0 * p0 - 1.0);

	vec2 aspect_inv = vec2(0.46875, 1.0);
	float amp = (0.0044 + 0.0048 * progress + 0.0085 * surge) * (0.35 + 0.72 * coh);
	vec2 uv0 = clamp(uv - flow_dir * aspect_inv * (p0 - 0.5) * amp, vec2(0.001), vec2(0.999));
	vec2 uv1 = clamp(uv - flow_dir * aspect_inv * (p1 - 0.5) * amp, vec2(0.001), vec2(0.999));

	vec3 c0 = texture(van_gogh_oil_corridor, uv0).rgb;
	vec3 c1 = texture(van_gogh_oil_corridor, uv1).rgb;
	vec3 col = mix(c1, c0, w0) * style_target_tint;

	float l0 = dot(c0, vec3(0.299, 0.587, 0.114));
	float l1 = dot(c1, vec3(0.299, 0.587, 0.114));
	float ridge = clamp((l0 - l1) * 2.8, -0.25, 0.25) * coh;

	float warm_glow = clamp((col.r * 0.58 + col.g * 0.42) - col.b * 0.56, 0.0, 1.0);
	float blue_rich = clamp(col.b - max(col.r, col.g) * 0.70, 0.0, 1.0);
	float breath = 0.92 + 0.10 * sin(t * 2.1 + uv.x * 16.0 - uv.y * 8.0)
	                    + 0.05 * cos(t * 3.4 - uv.x * 24.0);
	vec3 shoulder = max(vec3(1.0) - col * 0.72, vec3(0.08));

	float floor_glow_calm = 1.0 - is_floor * smoothstep(0.08, 0.58, floor_depth) * 0.46;
	col += vec3(0.20, 0.14, 0.025) * warm_glow * shoulder * (0.24 + 0.34 * progress + 0.54 * surge) * breath * floor_glow_calm;
	col += vec3(0.014, 0.048, 0.125) * blue_rich * shoulder * (0.20 + 0.28 * progress);

	if (abs(uv.y - 0.295) < 0.22 && is_floor < 0.65) {
		float l_acc = 0.0;
		l_acc += lantern_halo(uv, 0.208, 0.290) * (0.82 + 0.18 * sin(t * 2.6 + 0.0) + 0.08 * cos(t * 5.1 + 1.1));
		l_acc += lantern_halo(uv, 0.284, 0.294) * (0.82 + 0.18 * sin(t * 2.9 + 1.9) + 0.08 * cos(t * 4.7 + 2.4));
		l_acc += lantern_halo(uv, 0.464, 0.302) * (0.82 + 0.18 * sin(t * 2.4 + 3.8) + 0.08 * cos(t * 5.4 + 0.6));
		l_acc += lantern_halo(uv, 0.534, 0.292) * (0.82 + 0.18 * sin(t * 3.1 + 5.7) + 0.08 * cos(t * 4.4 + 3.9));
		l_acc += lantern_halo(uv, 0.714, 0.296) * (0.82 + 0.18 * sin(t * 2.7 + 7.6) + 0.08 * cos(t * 5.2 + 1.8));
		l_acc += lantern_halo(uv, 0.794, 0.295) * (0.82 + 0.18 * sin(t * 2.5 + 9.5) + 0.08 * cos(t * 4.9 + 4.7));
		col += vec3(0.24, 0.16, 0.032) * shoulder * min(l_acc, 1.35) * (1.0 - is_floor * 0.78) * (0.24 + 0.20 * progress + 0.28 * surge);
	}
	if (is_floor > 0.01 && floor_depth < 0.58) {
		float refl_band = is_floor * (1.0 - smoothstep(0.05, 0.55, floor_depth));
		float refl_rip = 0.5 + 0.5 * sin(uv.x * 42.0 + sin(t * 1.85 + uv.y * 28.0) * 1.6);
		col += vec3(0.22, 0.16, 0.04) * warm_glow * shoulder * refl_band * smoothstep(0.45, 0.95, refl_rip) * (0.18 + 0.22 * surge);
	}

	vec3 ridge_tint = mix(vec3(0.38, 0.70, 0.98), vec3(1.00, 0.85, 0.44), clamp(warm_glow * 2.0, 0.0, 1.0)) * style_target_tint;
	col += ridge_tint * ridge * (0.11 + 0.08 * surge) * (1.0 - is_floor * 0.32);

	float stage_band = is_floor * smoothstep(0.08, 0.42, floor_depth);
	float stage_luma = dot(col, vec3(0.299, 0.587, 0.114));
	float glare_tame = smoothstep(0.24, 0.72, stage_luma) * stage_band;
	col = mix(col, col * vec3(0.76, 0.81, 0.92), glare_tame * 0.36);
	col *= mix(1.0, 0.86, stage_band * (1.0 - smoothstep(0.75, 1.0, floor_depth) * 0.35));
	float edge_x = abs(uv.x - 0.5) * 2.0;
	col *= 1.0 - smoothstep(0.68, 1.0, edge_x) * 0.10;

	if (surge > 0.01) {
		float wave_pos = fract(t * 0.72);
		float wave_dist = abs(paint_order - wave_pos);
		float wave_band = exp(-wave_dist * wave_dist * 42.0) * surge;
		vec3 wave_tint = mix(style_wave_glow_color, style_wave_crest_color, clamp(warm_glow * 1.6 + 0.25, 0.0, 1.0));
		col += wave_tint * shoulder * wave_band * (0.20 + 0.22 * coh);
	}

	return clamp(col, vec3(0.0), vec3(1.0));
}

void fragment() {
	vec4 tex = texture(TEXTURE, UV);
	if (tex.a < 0.004) {
		discard;
	}

	float vg_p = clamp(van_gogh_progress, 0.0, 1.0);
	float vg_s = clamp(van_gogh_surge, 0.0, 1.0);
	bool vg_enabled = (vg_p > 0.005 && van_gogh_has_tex > 0.5);

	float t = (time_sec >= 0.0 ? time_sec : TIME) + time_offset;
	float is_floor = smoothstep(horizon_y - 0.020, horizon_y + 0.045, UV.y);
	float floor_depth = clamp((UV.y - horizon_y) / max(1.0 - horizon_y, 0.01), 0.0, 1.0);
	float ui_bottom_calm = 1.0 - smoothstep(0.84, 0.98, UV.y) * 0.24;

	float vg_coh = 0.5;
	vec3 vg_oil_wall = vec3(0.0);
	float oil_paint_mix = 0.0;
	float pre_wet_glaze = 0.0;
	float bristle_rim = 0.0;
	bool vg_full_oil = false;

	if (vg_enabled) {
		vec4 fs = texture(van_gogh_corridor_flow, UV);
		vec2 vg_flow_dir = fs.rg * 2.0 - 1.0;
		vg_coh = fs.b;
		float vg_paint_order = fs.a;

		if (vg_p >= 0.995) {
			vg_oil_wall = sample_starry_oil_from_flow(UV, vg_flow_dir, vg_coh, vg_paint_order, t, vg_p, vg_s, is_floor, floor_depth);
			vg_full_oil = true;
		} else {
			// Exact paint_order pre-test: ripple is strictly in [-0.5, +0.5], so |order_live - paint_order| <= max_shift.
			float front = vg_p * 1.02;
			float ripple_amp = 0.032 * (0.40 + 0.60 * vg_coh) + 0.016 * vg_s;
			float max_shift = 0.5 * ripple_amp + 0.001;

			if (vg_p >= 0.04 && vg_paint_order <= front - 0.017 - max_shift) {
				oil_paint_mix = 1.0;
				vg_oil_wall = sample_starry_oil_from_flow(UV, vg_flow_dir, vg_coh, vg_paint_order, t, vg_p, vg_s, is_floor, floor_depth);
				vg_full_oil = true;
			} else if (vg_p <= 0.955 && vg_paint_order >= front + 0.105 + max_shift) {
				// Pure stone region ahead of wet glaze: skip BOTH vg_brush_ripple and Starry oil shader!
			} else {
				float ripple = vg_brush_ripple(UV, vg_flow_dir, t);
				float active_mid = smoothstep(0.01, 0.07, vg_p) * (1.0 - smoothstep(0.94, 0.995, vg_p));
				float order_live = vg_paint_order + ripple * ripple_amp;

				if (vg_p <= 0.955 && vg_paint_order >= front + 0.017 + max_shift) {
					// Pre-wet glaze band ahead of oil paint: skip Starry oil shader!
					pre_wet_glaze = (1.0 - smoothstep(front, front + 0.105, order_live)) * active_mid;
				} else {
					oil_paint_mix = (1.0 - smoothstep(front - 0.017, front + 0.017, order_live)) * smoothstep(0.0, 0.04, vg_p);
					oil_paint_mix = mix(oil_paint_mix, 1.0, smoothstep(0.955, 0.995, vg_p));
					if (oil_paint_mix > 0.0001) {
						vg_oil_wall = sample_starry_oil_from_flow(UV, vg_flow_dir, vg_coh, vg_paint_order, t, vg_p, vg_s, is_floor, floor_depth);
					}
					if (oil_paint_mix >= 0.998) {
						vg_full_oil = true;
					} else {
						pre_wet_glaze = (1.0 - smoothstep(front, front + 0.105, order_live)) * (1.0 - oil_paint_mix) * active_mid;
						float edge_band = oil_paint_mix * (1.0 - oil_paint_mix) * 4.0;
						bristle_rim = edge_band * active_mid * clamp(0.45 + 0.95 * (ripple + 0.30), 0.0, 1.0) * (0.45 + 0.55 * vg_coh);
					}
				}
			}
		}
	}

	if (vg_full_oil) {
		COLOR = vec4(clamp(vg_oil_wall * ui_bottom_calm, vec3(0.0), vec3(1.0)), tex.a);
	} else {
		float w_sum = max(mood_day + mood_dusk + mood_night, 0.0001);
		float wd = mood_day / w_sum;
		float wk = mood_dusk / w_sum;
		float wn = mood_night / w_sum;
		float dawn_k = dawn_cool_bias * dynamic_ray_active;

		vec3 base = tex.rgb;
		float luma = dot(base, vec3(0.299, 0.587, 0.114));

		vec3 graded = vec3(0.0);
		float dusk_cloud = 1.0;

		if (wd > 0.001) {
			vec3 day_shadow = vec3(0.90, 0.97, 1.09);
			vec3 day_lit    = vec3(1.25, 1.23, 1.17);
			vec3 col_day = base * mix(day_shadow, day_lit, smoothstep(0.15, 0.52, luma));
			col_day += vec3(0.024, 0.028, 0.034) * (1.0 - floor_depth * 0.45);
			graded += col_day * wd;
		}
		if (wk > 0.001) {
			dusk_cloud = periodic_cloud_pulse(UV.x, t);
			vec3 dusk_shadow = mix(vec3(0.74, 0.60, 0.76), vec3(0.76, 0.74, 0.90), dawn_k);
			vec3 dusk_lit    = mix(vec3(1.38, 0.94, 0.68), vec3(1.28, 1.08, 0.92), dawn_k);
			vec3 col_dusk = base * mix(dusk_shadow, dusk_lit, smoothstep(0.14, 0.50, luma));
			col_dusk *= mix(0.93, 1.06, dusk_cloud);
			vec3 dusk_air = mix(vec3(0.022, 0.010, 0.014), vec3(0.018, 0.018, 0.028), dawn_k);
			col_dusk += dusk_air * (1.0 - floor_depth * 0.50);
			graded += col_dusk * wk;
		}
		if (wn > 0.001) {
			vec3 night_shadow = vec3(0.40, 0.50, 0.74);
			vec3 night_lit    = vec3(0.78, 0.91, 1.16);
			vec3 col_night = base * mix(night_shadow, night_lit, smoothstep(0.14, 0.50, luma));
			col_night += vec3(0.005, 0.013, 0.030) * (1.0 - floor_depth * 0.46);
			graded += col_night * wn;
		}

		if (is_floor > 0.001 && floor_light_strength > 0.001 && floor_depth < 0.92 && cycle_beam_scale > 0.004) {
			float static_slope = floor_light_slope_x * (wd * 0.94 + wk * 1.18 + wn * 0.88);
			float mood_slope = mix(static_slope, floor_light_slope_x, dynamic_ray_active);
			float zenith_soft = 1.0 - smoothstep(0.06, 0.30, abs(mood_slope));
			float proj_y = horizon_y - 0.05 - floor_depth * 0.40;
			float proj_x = UV.x - floor_depth * mood_slope;

			float pool_lod = 4.1 + floor_depth * 1.4 + zenith_soft * 0.55;
			float m_blur = sample_floor_mask_chained_lod(vec2(proj_x, proj_y), pool_lod);

			float seam_left = mix(smoothstep(0.0, 0.045, UV.x), 1.0, step(0.5, has_left_mask));
			float seam_right = mix((1.0 - smoothstep(0.955, 1.0, UV.x)), 1.0, step(0.5, has_right_neighbor));
			float seam_safe = seam_left * seam_right;
			float pool_fade = is_floor * smoothstep(0.03, 0.32, floor_depth) * (1.0 - smoothstep(0.56, 0.92, floor_depth)) * seam_safe;
			float cloud_mod = mix(1.0, dusk_cloud, wk);

			vec3 dusk_pool = mix(vec3(1.00, 0.66, 0.36), vec3(1.00, 0.82, 0.62), dawn_k);
			vec3 pool_col =
				vec3(0.98, 0.94, 0.82) * wd * 0.86 +
				dusk_pool * wk * 0.94 +
				vec3(0.58, 0.77, 1.00) * wn * 0.64;
			if (vg_p > 0.005) {
				float vg_swirl = 0.5 + 0.5 * sin(UV.x * TAU * 3.0 - t * 0.72);
				vec3 vg_pool = mix(style_wave_glow_color, style_wave_crest_color, 0.34 + 0.46 * vg_swirl);
				float stage1_boost = smoothstep(0.04, 0.36, vg_p);
				pool_col = mix(pool_col, vg_pool * (1.18 + 0.26 * vg_s), stage1_boost);
			}
			float stained_floor_boost = 1.0;
			if (stained_glass_strength > 0.005 && proj_x >= 0.0 && proj_x <= 1.0) {
				float color_lod = 3.2 + floor_depth * 1.5 + zenith_soft * 0.5;
				vec2 p_clamped = vec2(clamp(proj_x, 0.002, 0.998), clamp(proj_y, 0.02, horizon_y));
				vec3 g_col = textureLod(stained_glass_light, p_clamped, color_lod).rgb;
				float gl = dot(g_col, vec3(0.299, 0.587, 0.114));
				vec3 vivid_pool = clamp(mix(vec3(gl), g_col, 1.48) * 1.30, vec3(0.0), vec3(1.55));
				float mood_scale = wd * 0.94 + wk * 1.00 + wn * 0.76;
				pool_col = mix(pool_col, vivid_pool * mood_scale * (1.0 + 0.36 * refract_pulse), stained_glass_strength);
				float m_soft = sample_floor_mask_chained_lod(vec2(proj_x, proj_y), 4.6 + floor_depth * 1.6);
				m_blur = mix(m_blur, m_soft, stained_glass_strength * 0.65);
				pool_fade *= mix(1.0, 1.0 - smoothstep(0.46, 0.82, floor_depth), stained_glass_strength * 0.75);
				stained_floor_boost = mix(1.0, 1.32, stained_glass_strength);
			}

			float stone_grain = 0.64 + 0.82 * luma;
			float zenith_floor_calm = mix(1.0, 0.74, zenith_soft);
			graded += pool_col * m_blur * pool_fade * floor_light_strength * 0.82 * stained_floor_boost * zenith_floor_calm * cloud_mod * stone_grain * cycle_beam_scale;
		}

		if (stained_glass_strength > 0.005 && UV.y < horizon_y + 0.05 && cycle_beam_scale > 0.004) {
			float embrasure = textureLod(window_mask, clamp(UV, vec2(0.002), vec2(0.998)), 2.9).r;
			if (embrasure > 0.01) {
				vec3 spill_col = textureLod(stained_glass_light, clamp(UV, vec2(0.002), vec2(0.998)), 2.5).rgb;
				float sl = dot(spill_col, vec3(0.299, 0.587, 0.114));
				spill_col = clamp(mix(vec3(sl), spill_col, 1.45), vec3(0.0), vec3(1.4));
				float spill_mood = (wd * 0.30 + wk * 0.34 + wn * 0.24) * (1.0 + 0.45 * refract_pulse);
				graded += spill_col * embrasure * spill_mood * stained_glass_strength * (1.0 - is_floor * 0.65) * (0.65 + 0.55 * luma) * cycle_beam_scale;
			}
		}

		float sconce_mood = wd * 0.16 + wk * 0.64 + wn * 1.02;
		if (sconce_glow_strength > 0.001 && sconce_mood > 0.01 && abs(UV.y - sconce_y) < 0.32) {
			float flicker = 0.94 + 0.06 * sin(t * 2.3 + UV.x * TAU * 2.0) * (0.7 + 0.3 * sin(t * 5.7 + UV.x * TAU));
			float s_acc = 0.0;
			s_acc += lantern_halo(UV, sconce_xs_a.x, sconce_y);
			s_acc += lantern_halo(UV, sconce_xs_a.y, sconce_y);
			s_acc += lantern_halo(UV, sconce_xs_a.z, sconce_y);
			s_acc += lantern_halo(UV, sconce_xs_a.w, sconce_y);
			s_acc += lantern_halo(UV, sconce_xs_b.x, sconce_y);
			s_acc += lantern_halo(UV, sconce_xs_b.y, sconce_y);
			s_acc += lantern_halo(UV, sconce_xs_b.z, sconce_y);
			if (s_acc > 0.001) {
				float wall_weight = 1.0 - is_floor * 0.78;
				vec3 lantern_col = mix(vec3(1.00, 0.78, 0.44), vec3(1.00, 0.66, 0.28), wn);
				vec3 stone_shoulder = max(vec3(1.0) - graded * 0.46, vec3(0.20));
				graded += lantern_col * stone_shoulder * s_acc * sconce_mood * sconce_glow_strength * flicker * wall_weight;
			}
		}

		graded *= ui_bottom_calm;

		if (vg_enabled) {
			vec3 glaze_tint = vec3(0.64, 0.76, 1.04);
			vec3 glaze_add = style_wave_glow_color * 0.22;
			if (pre_wet_glaze > 0.0001) {
				graded = mix(graded, graded * glaze_tint + glaze_add, pre_wet_glaze * 0.55);
			}
			if (oil_paint_mix > 0.0001) {
				graded = mix(graded, vg_oil_wall * ui_bottom_calm, oil_paint_mix);
			}
			if (bristle_rim > 0.0001) {
				vec3 rim_tint = mix(style_wave_glow_color, style_wave_crest_color, vg_coh);
				vec3 rim_shoulder = max(vec3(1.0) - graded * 0.55, vec3(0.20));
				graded += rim_tint * rim_shoulder * bristle_rim * (0.16 + 0.11 * vg_s);
			}
		}

		COLOR = vec4(clamp(graded, vec3(0.0), vec3(1.0)), tex.a);
	}
}
