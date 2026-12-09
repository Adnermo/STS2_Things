shader_type canvas_item;
render_mode blend_mix;

// Low-perf unified per-pixel lighting shader for Act 3 "Journey" destructible props.
// Reduces Corridor raymarch STEPS from 8 to 4 (IGN-dithered) and replaces 5-tap soft window
// mask blurs with a single high-LOD textureLod(..., 4.5) tap.

uniform int light_mode = 0;

uniform vec4 prop_uv_rect = vec4(0.45, 0.35, 0.10, 0.15);
uniform float flip_x = 0.0;

uniform sampler2D window_mask : hint_default_black, repeat_disable, filter_linear_mipmap;
uniform sampler2D stained_glass_light : hint_default_white, repeat_disable, filter_linear_mipmap;

uniform float time_sec = -1.0;

// --- Corridor uniforms (Mode 0) ---
uniform float mood_day : hint_range(0.0, 1.0) = 1.0;
uniform float mood_dusk : hint_range(0.0, 1.0) = 0.0;
uniform float mood_night : hint_range(0.0, 1.0) = 0.0;
uniform float dawn_cool_bias : hint_range(0.0, 1.0) = 0.0;
uniform float eclipse_progress : hint_range(0.0, 1.0) = 0.0;
uniform float van_gogh_progress : hint_range(0.0, 1.0) = 0.0;
uniform float van_gogh_surge : hint_range(0.0, 1.0) = 0.0;
uniform float stained_glass_strength : hint_range(0.0, 1.0) = 0.0;
uniform float refract_pulse : hint_range(0.0, 1.0) = 0.0;
uniform vec2 ray_vector = vec2(0.24, 0.56);
uniform float dynamic_ray_active = 0.0;
uniform float cycle_beam_scale : hint_range(0.0, 1.5) = 1.0;

// --- Shared Sconce / Train uniforms (Modes 0, 1, 2) ---
uniform float sconce_y = 0.299;
uniform float sconce_glow_strength = 0.44;
uniform vec4 sconce_xs_a = vec4(0.223, 0.277, 0.473, 0.527);
uniform vec4 sconce_xs_b = vec4(0.723, 0.777, -1.0, -1.0);

uniform float travel_offset = 0.0;
uniform float motion_direction = 1.0;
uniform float pole_spacing = 0.62;
uniform float horizon_y = 0.472;
uniform float floor_light_slope_x = 0.22;
uniform float ruined_vista : hint_range(0.0, 1.0) = 0.0;
uniform float forest_theme : hint_range(0.0, 1.0) = 0.0;
uniform float emerald_forest_theme : hint_range(0.0, 1.0) = 0.0;
uniform sampler2D forest_canopy_tex : hint_default_black, repeat_enable, filter_linear_mipmap;
uniform sampler2D stone_arch_tex : hint_default_black, repeat_enable, filter_linear_mipmap;

// --- Sun & Moon Boss uniforms (Mode 2) ---
uniform float moon_rise_progress : hint_range(0.0, 1.0) = 1.0;
uniform float moon_luminance : hint_range(0.5, 3.4) = 1.0;
uniform float blood_moon_mix : hint_range(0.0, 1.0) = 0.0;
uniform float frost_chill_mix : hint_range(0.0, 1.0) = 0.0;
uniform float deck_wetness : hint_range(0.0, 1.0) = 0.0;
uniform float strike_pulse : hint_range(0.0, 1.0) = 0.0;
uniform float dawn_progress : hint_range(0.0, 1.0) = 0.0;
uniform float sun_daylight_mix : hint_range(0.0, 1.0) = 0.0;
uniform float sun_rise_progress : hint_range(0.0, 1.0) = 0.0;
uniform float sun_luminance : hint_range(0.6, 3.6) = 1.0;
uniform float zenith_blaze_mix : hint_range(0.0, 1.0) = 0.0;
uniform float solar_scorch_mix : hint_range(0.0, 1.0) = 0.0;
uniform float deck_heat : hint_range(0.0, 1.0) = 0.0;
uniform float eclipse_mix : hint_range(0.0, 1.0) = 0.0;
uniform float eclipse_corona_boost : hint_range(0.0, 1.0) = 0.0;

// --- Interactive feedback ---
uniform float hit_flash : hint_range(0.0, 1.0) = 0.0;
uniform vec3 hit_flash_color = vec3(1.0, 0.95, 0.85);
uniform float target_highlight : hint_range(0.0, 1.0) = 0.0;

varying vec4 v_modulate;
varying vec4 v_a;
varying vec4 v_b;
varying vec4 v_c;
varying vec4 v_d;
varying vec4 v_e;

void vertex() {
	v_modulate = COLOR;
	float t = (time_sec >= 0.0 ? time_sec : TIME);

	if (light_mode == 0) {
		float w_sum = max(mood_day + mood_dusk + mood_night, 0.0001);
		float wd = mood_day / w_sum;
		float wk = mood_dusk / w_sum;
		float wn = mood_night / w_sum;
		float dawn_k = dawn_cool_bias * dynamic_ray_active;

		vec2 static_ray = ray_vector * (wd * vec2(0.94, 0.98) + wk * vec2(1.18, 1.04) + wn * vec2(0.86, 0.96));
		vec2 mood_ray = mix(static_ray, ray_vector, dynamic_ray_active);
		float inv_ry = 1.0 / max(mood_ray.y, 0.01);

		vec2 raw_screen_ray = vec2(mood_ray.x * 2.1333, mood_ray.y);
		vec2 screen_ray = (dot(raw_screen_ray, raw_screen_ray) > 1e-8) ? normalize(raw_screen_ray) : vec2(0.0, 1.0);
		vec2 light_from = mix(normalize(vec2(-0.58, -0.81)), -screen_ray, dynamic_ray_active);
		float lantern_mood = wd * 0.10 + wk * 0.48 + wn * 0.90;
		float vg_k = van_gogh_progress > 0.005 ? smoothstep(0.05, 0.85, van_gogh_progress) : 0.0;

		v_a = vec4(t, inv_ry, mood_ray.x, mood_ray.y);
		v_b = vec4(wd, wk, wn, dawn_k);
		v_c = vec4(light_from.x, light_from.y, lantern_mood, vg_k);
		v_d = vec4(0.0);
		v_e = vec4(0.0);
	} else if (light_mode == 1) {
		float travel = travel_offset * motion_direction;
		vec2 sun_from = normalize(vec2(-floor_light_slope_x * 1.4, -0.88));
		vec3 sh_grade = mix(vec3(0.73, 0.68, 0.74), vec3(0.80, 0.84, 0.93), ruined_vista);
		vec3 hi_grade = mix(vec3(1.12, 1.04, 0.93), vec3(1.16, 1.11, 1.02), ruined_vista);
		float any_forest = clamp(max(forest_theme, emerald_forest_theme), 0.0, 1.0);

		vec3 sea_sun_add = mix(vec3(0.14, 0.125, 0.085), vec3(0.11, 0.13, 0.14), 0.25 + 0.20 * ruined_vista);
		vec3 winter_sun_add = mix(vec3(0.17, 0.115, 0.065), vec3(0.15, 0.105, 0.115), 0.22 * ruined_vista);
		vec3 emerald_sun_add = mix(vec3(0.15, 0.15, 0.085), vec3(0.11, 0.15, 0.10), 0.22 * ruined_vista);
		vec3 sun_add = mix(mix(sea_sun_add, winter_sun_add, forest_theme), emerald_sun_add, emerald_forest_theme);
		vec3 top_rim_col = mix(mix(vec3(0.28, 0.58, 0.82), vec3(0.84, 0.56, 0.78), forest_theme), vec3(0.54, 0.84, 0.56), emerald_forest_theme);

		v_a = vec4(t, travel, sun_from.x, sun_from.y);
		v_b = vec4(sh_grade, any_forest);
		v_c = vec4(hi_grade, 0.0);
		v_d = vec4(sun_add, 0.0);
		v_e = vec4(top_rim_col, 0.0);
	} else {
		float travel = travel_offset * motion_direction;
		float rise = clamp(moon_rise_progress, 0.0, 1.0);
		float lum = clamp(moon_luminance, 0.5, 3.4);
		float blood = clamp(blood_moon_mix, 0.0, 1.0);
		float frost = clamp(frost_chill_mix, 0.0, 1.0);
		float dawn = clamp(dawn_progress, 0.0, 1.0);
		float day = clamp(sun_daylight_mix, 0.0, 1.0);
		float srise = clamp(sun_rise_progress, 0.0, 1.0);
		float slum = clamp(sun_luminance, 0.6, 3.6);
		float zenith_b = clamp(zenith_blaze_mix, 0.0, 1.0);
		float scorch = clamp(solar_scorch_mix, 0.0, 1.0);
		float ecl = clamp(eclipse_mix, 0.0, 1.0);
		float cboost = clamp(eclipse_corona_boost, 0.0, 1.0);

		vec3 sh_c = mix(mix(mix(vec3(0.40, 0.48, 0.68), vec3(0.58, 0.68, 0.88), rise), vec3(0.54, 0.80, 0.98), frost * 0.74), vec3(0.52, 0.20, 0.24), blood);
		vec3 hi_c = mix(mix(mix(vec3(0.64, 0.74, 0.92), vec3(0.98, 1.02, 1.14), rise), vec3(0.94, 1.08, 1.18), frost * 0.74), vec3(1.14, 0.48, 0.38), blood);
		if (dawn > 0.002) {
			float dw = smoothstep(0.0, 0.60, dawn);
			sh_c = mix(sh_c, vec3(0.66, 0.52, 0.56), dw);
			hi_c = mix(hi_c, vec3(1.08, 0.86, 0.68), dw);
		}
		if (day > 0.002) {
			vec3 sun_sh = mix(mix(vec3(0.75, 0.66, 0.60), vec3(0.72, 0.48, 0.36), scorch * 0.55), vec3(0.86, 0.72, 0.52), zenith_b);
			vec3 sun_hi = mix(mix(vec3(1.16, 1.05, 0.90), vec3(1.24, 0.86, 0.56), scorch * 0.55), vec3(1.30, 1.14, 0.86), zenith_b);
			sh_c = mix(sh_c, sun_sh, day);
			hi_c = mix(hi_c, sun_hi, day);
		}
		if (ecl > 0.002) {
			sh_c = mix(sh_c, vec3(0.28, 0.24, 0.42), ecl);
			hi_c = mix(hi_c, mix(vec3(0.80, 0.76, 0.96), vec3(1.10, 0.98, 0.82), cboost * 0.68), ecl);
		}

		float active_rise = max(rise, max(srise, dawn * 0.65));
		float sum_rs = rise + srise;
		float w_sun = sum_rs > 0.001 ? clamp(srise / sum_rs, 0.0, 1.0) : 0.0;
		float active_lum = mix(lum, slum, w_sun);
		float lum_scale = mix(1.0, clamp(0.82 + 0.26 * active_lum + 0.14 * strike_pulse, 0.86, 1.40), max(rise, srise));
		lum_scale = mix(lum_scale, clamp(0.86 + 0.26 * cboost + 0.14 * strike_pulse, 0.80, 1.38), ecl);

		vec3 m_rim = mix(mix(vec3(0.56, 0.80, 1.00), vec3(0.70, 0.97, 1.00), frost * 0.80), vec3(1.00, 0.30, 0.16), blood);
		vec3 s_rim = mix(mix(vec3(1.00, 0.82, 0.44), vec3(1.00, 0.94, 0.74), zenith_b), vec3(1.00, 0.62, 0.20), scorch * 0.55);
		vec3 rim_col = mix(m_rim, s_rim, clamp(max(dawn, max(day, srise)), 0.0, 1.0));
		if (ecl > 0.002) {
			rim_col = mix(rim_col, mix(vec3(0.84, 0.78, 1.00), vec3(1.00, 0.90, 0.66), 0.46 + 0.46 * cboost), ecl);
		}
		float rim_amp = 0.20 + 0.16 * max(blood, max(scorch, max(zenith_b, ecl * (0.65 + 0.55 * cboost)))) + 0.14 * strike_pulse;
		float sconce_dim = max(1.0 - day * 0.74, ecl * 0.95);
		vec3 top_fx = vec3(0.45, 0.84, 1.00) * frost * 0.18 + rim_col * deck_wetness * 0.14 * active_rise + vec3(1.00, 0.72, 0.26) * deck_heat * 0.16;

		v_a = vec4(t, travel, active_rise, lum_scale);
		v_b = vec4(sh_c, sconce_dim);
		v_c = vec4(hi_c, 0.0);
		v_d = vec4(rim_col, rim_amp);
		v_e = vec4(top_fx, 0.0);
	}
}

float ign(vec2 px) {
	return fract(52.9829189 * fract(dot(px, vec2(0.06711056, 0.00583715))));
}

float sample_mask_lod(vec2 cuv, float lod) {
	if (cuv.x < 0.0 || cuv.x > 1.0 || cuv.y < 0.0 || cuv.y > 0.46) {
		return 0.0;
	}
	return textureLod(window_mask, clamp(cuv, vec2(0.002), vec2(0.998)), lod).r;
}

vec3 sample_glass_lod(vec2 cuv, float lod) {
	if (cuv.x < 0.0 || cuv.x > 1.0 || cuv.y < 0.0 || cuv.y > 0.46) {
		return vec3(1.0);
	}
	return textureLod(stained_glass_light, clamp(cuv, vec2(0.002), vec2(0.998)), lod).rgb;
}

// Single hardware-mipmapped soft mask tap replacing 5-tap manual blur
float sample_soft_mask_1tap(vec2 uv) {
	return textureLod(window_mask, clamp(uv, vec2(0.002), vec2(0.998)), 4.5).r;
}

float sconce_bounce(vec2 cuv, float sx, float sy, float aspect_x, float falloff) {
	if (sx < -0.2) {
		return 0.0;
	}
	vec2 d = (cuv - vec2(sx, sy)) * vec2(aspect_x, 1.0);
	float r2 = dot(d, d);
	return r2 < 1.15 ? exp(-sqrt(r2) * falloff) : 0.0;
}

float accumulate_sconces(vec2 cuv, float aspect_x, float falloff) {
	float acc = 0.0;
	acc += sconce_bounce(cuv, sconce_xs_a.x, sconce_y, aspect_x, falloff);
	acc += sconce_bounce(cuv, sconce_xs_a.y, sconce_y, aspect_x, falloff);
	acc += sconce_bounce(cuv, sconce_xs_a.z, sconce_y, aspect_x, falloff);
	acc += sconce_bounce(cuv, sconce_xs_a.w, sconce_y, aspect_x, falloff);
	acc += sconce_bounce(cuv, sconce_xs_b.x, sconce_y, aspect_x, falloff);
	acc += sconce_bounce(cuv, sconce_xs_b.y, sconce_y, aspect_x, falloff);
	return clamp(acc, 0.0, 1.0);
}

void fragment() {
	vec4 tex = texture(TEXTURE, UV);
	vec4 base = tex * v_modulate;

	if (base.a < 0.004) {
		discard;
	} else {
		float t = v_a.x;
		float ux = mix(UV.x, 1.0 - UV.x, flip_x);
		vec2 room_uv = prop_uv_rect.xy + vec2(ux, UV.y) * prop_uv_rect.zw;
		vec2 rel_body = vec2(ux * 2.0 - 1.0, UV.y * 2.0 - 1.0);

		float luma = dot(base.rgb, vec3(0.299, 0.587, 0.114));
		float spec_luma = luma * sqrt(max(luma, 0.0));
		float foot_ao = 1.0 - smoothstep(0.62, 1.0, rel_body.y) * 0.22;
		float top_catch = 1.0 - smoothstep(-0.92, 0.25, rel_body.y);

		vec3 lit = base.rgb;

		if (light_mode == 0) {
			float wd = v_b.x;
			float wk = v_b.y;
			float wn = v_b.z;
			float dawn_k = v_b.w;

			vec2 mood_ray = v_a.zw;
			float inv_ry = v_a.y;
			float dist_min = max(0.0, (room_uv.y - 0.45) * inv_ry);
			float dist_max = min(1.0, room_uv.y * inv_ry);
			float span = dist_max - dist_min;

			float shaft = 0.0;
			vec3 glass_accum = vec3(0.0);
			bool use_stained = stained_glass_strength > 0.005;
			if (span > 0.001 && cycle_beam_scale > 0.004) {
				const int STEPS = 4;
				const float INV_STEPS = 0.25;
				const float DECAY = 1.55;
				float jitter = ign(FRAGCOORD.xy) * INV_STEPS;
				float dist_step = span * INV_STEPS;
				float dist = dist_min + jitter * span;
				float w_exp = exp(-dist * DECAY);
				float w_step_mul = exp(-dist_step * DECAY);
				vec2 ray_step = mood_ray * dist_step;
				vec2 suv = room_uv - mood_ray * dist;
				for (int i = 0; i < STEPS; i++) {
					float lod = 2.9 + dist * 2.2;
					float m = sample_mask_lod(suv, lod);
					float w = w_exp * (1.0 - dist * 0.28);
					float mw = m * w;
					shaft += mw;
					if (use_stained && mw > 0.0005) {
						glass_accum += sample_glass_lod(suv, 2.3 + dist * 1.8) * mw;
					}
					dist += dist_step;
					suv -= ray_step;
					w_exp *= w_step_mul;
				}
				float norm_s = dist_step / 0.4408;
				shaft *= norm_s;
				if (use_stained) {
					glass_accum *= norm_s;
				}
			}

			float direct_win = sample_soft_mask_1tap(vec2(room_uv.x, min(room_uv.y, 0.43)));
			float b_raw = clamp(shaft * 2.10 + direct_win * 0.22, 0.0, 1.0);
			float beam = clamp(mix(b_raw, sqrt(b_raw), 0.44) * cycle_beam_scale, 0.0, 1.0);

			vec2 light_from = v_c.xy;
			float dir_dot = dot(clamp(rel_body, vec2(-1.2), vec2(1.2)), light_from);
			float body_lit = smoothstep(-0.95, 0.85, dir_dot);
			float rim_dir = smoothstep(0.18, 0.92, body_lit) * (0.35 + 0.65 * beam);
			float key_weight = clamp(beam * 0.72 + body_lit * (0.24 + 0.34 * beam), 0.0, 1.0);

			lit = vec3(0.0);
			if (wd > 0.001) {
				vec3 day_lit = base.rgb * mix(vec3(0.76, 0.81, 0.88), vec3(1.16, 1.12, 0.99), key_weight);
				day_lit += vec3(0.12, 0.11, 0.075) * beam * (0.35 + 0.65 * body_lit);
				day_lit += vec3(0.13, 0.12, 0.085) * rim_dir * spec_luma * 0.55;
				lit += day_lit * wd;
			}
			if (wk > 0.001) {
				vec3 d_shadow = mix(vec3(0.56, 0.46, 0.64), vec3(0.60, 0.58, 0.76), dawn_k);
				vec3 d_key = mix(vec3(1.25, 0.88, 0.63), vec3(1.21, 1.02, 0.84), dawn_k);
				vec3 d_beam = mix(vec3(0.18, 0.095, 0.042), vec3(0.15, 0.115, 0.078), dawn_k);
				vec3 d_rim = mix(vec3(0.24, 0.125, 0.045), vec3(0.20, 0.15, 0.095), dawn_k);
				vec3 dusk_lit = base.rgb * mix(d_shadow, d_key, key_weight);
				dusk_lit += d_beam * beam * (0.32 + 0.68 * body_lit);
				dusk_lit += d_rim * rim_dir * spec_luma * 0.62;
				dusk_lit += vec3(0.018, 0.013, 0.030) * (1.0 - key_weight);
				lit += dusk_lit * wk;
			}
			if (wn > 0.001) {
				vec3 night_lit = base.rgb * mix(vec3(0.42, 0.51, 0.73), vec3(0.85, 0.97, 1.24), key_weight);
				night_lit += vec3(0.065, 0.115, 0.210) * beam * (0.35 + 0.65 * body_lit);
				night_lit += vec3(0.105, 0.165, 0.275) * rim_dir * spec_luma * 0.60;
				night_lit += vec3(0.012, 0.020, 0.040) * (1.0 - key_weight);
				lit += night_lit * wn;
			}

			if (eclipse_progress > 0.005) {
				vec3 ecl = base.rgb * mix(vec3(0.38, 0.36, 0.52), vec3(0.76, 0.64, 0.72), key_weight);
				lit = mix(lit, ecl, eclipse_progress * 0.62);
			}
			float vg_k = v_c.w;
			if (vg_k > 0.001) {
				vec3 vg_body = base.rgb * mix(vec3(0.48, 0.60, 0.88), vec3(1.10, 1.04, 0.86), key_weight);
				float star_pulse = 0.92 + 0.08 * sin(t * 2.4 + room_uv.x * 12.0);
				vg_body += vec3(0.22, 0.17, 0.05) * (rim_dir * 0.65 + beam * 0.28) * (0.40 + 0.60 * spec_luma) * (1.0 + 0.45 * van_gogh_surge) * star_pulse;
				vg_body += vec3(0.02, 0.05, 0.14) * (1.0 - key_weight);
				lit = mix(lit, vg_body, vg_k * 0.76);
			}
			if (use_stained && beam > 0.01 && shaft > 0.002) {
				vec3 g_col = glass_accum / max(shaft, 0.002);
				float gl = dot(g_col, vec3(0.299, 0.587, 0.114));
				vec3 vivid = clamp(mix(vec3(gl), g_col, 1.42), vec3(0.0), vec3(1.35));
				float stain_k = stained_glass_strength * beam * (0.20 + 0.24 * body_lit) * (1.0 + 0.35 * refract_pulse);
				lit += vivid * stain_k * (0.28 + 0.42 * spec_luma);
			}

			float lantern_mood = v_c.z;
			if (cycle_beam_scale > 0.004 && lantern_mood > 0.01) {
				float flicker = 0.93 + 0.07 * sin(t * 2.3 + room_uv.x * TAU * 2.0);
				float l_acc = accumulate_sconces(room_uv, 2.1333, 4.3);
				if (l_acc > 0.001) {
					lit += vec3(1.00, 0.72, 0.36) * l_acc * lantern_mood * flicker * 0.24 * (0.45 + 0.55 * luma);
				}
			}
			lit *= foot_ao;
		} else if (light_mode == 1) {
			float travel = v_a.y;
			float floor_depth = clamp((room_uv.y - horizon_y + 0.08) / max(1.0 - horizon_y, 0.01), 0.0, 1.0);

			float pole_sweep = 1.0;
			if (pole_spacing > 0.08) {
				float proj_pole_x = (room_uv.x - floor_depth * floor_light_slope_x * 0.65) + travel * 0.85;
				float cell = fract(proj_pole_x / pole_spacing);
				float dist_pole = abs(cell - 0.5) * pole_spacing;
				pole_sweep = 1.0 - exp(-(dist_pole * dist_pole) / 0.0024) * 0.38;
			}

			vec2 win_uv = vec2(
				clamp(room_uv.x - floor_depth * floor_light_slope_x * 0.45, 0.002, 0.998),
				clamp(min(room_uv.y - 0.06, horizon_y - 0.10), 0.06, horizon_y - 0.02)
			);
			float win_open = smoothstep(0.05, 0.88, sample_soft_mask_1tap(win_uv));

			float forest_dapple = 1.0;
			if (forest_theme > 0.01) {
				float proj_bx = room_uv.x - floor_depth * floor_light_slope_x * 0.55;
				float canopy_a = textureLod(forest_canopy_tex, vec2(proj_bx * 1.26 + travel * 0.78, 0.42), 4.0).a;
				float arch_a = textureLod(stone_arch_tex, vec2(proj_bx * 0.76 + travel * 0.58, 0.42), 4.0).a;
				float gap_open = 1.0 - smoothstep(0.10, 0.78, clamp(max(canopy_a * 0.76, arch_a * 0.94), 0.0, 1.0));
				forest_dapple = mix(1.0, mix(0.44, 1.24, gap_open), forest_theme);
			}
			if (emerald_forest_theme > 0.01) {
				float proj_bx = room_uv.x - floor_depth * floor_light_slope_x * 0.55;
				float trunk_a = textureLod(forest_canopy_tex, vec2(proj_bx * 0.88 + travel * 0.72, 0.42), 4.0).a;
				float gap_open = 1.0 - smoothstep(0.12, 0.80, trunk_a);
				forest_dapple = mix(forest_dapple, mix(0.48, 1.22, gap_open), emerald_forest_theme);
			}

			float sun_beam = clamp(win_open * pole_sweep * forest_dapple, 0.0, 1.15);
			vec2 sun_from = v_a.zw;
			float body_lit = smoothstep(-0.92, 0.86, dot(clamp(rel_body, vec2(-1.1), vec2(1.1)), sun_from));
			float key_w = clamp(sun_beam * 0.68 + body_lit * (0.28 + 0.30 * sun_beam), 0.0, 1.0);

			lit = base.rgb * mix(v_b.rgb, v_c.rgb, key_w);

			float any_forest = v_b.w;
			float sea_shimmer = mix(
				0.92 + 0.08 * sin(room_uv.x * 16.0 + travel * 3.8 + t * 1.5),
				0.96 + 0.04 * sin(room_uv.x * 9.0 + travel * 1.6 - t * 0.5),
				any_forest
			);
			lit += v_d.rgb * sun_beam * (0.35 + 0.65 * body_lit) * sea_shimmer;
			lit += v_e.rgb * top_catch * sun_beam * (0.12 + 0.14 * ruined_vista) * (0.40 + 0.60 * spec_luma);

			if (sconce_glow_strength > 0.001) {
				float flicker = 0.93 + 0.07 * sin(t * 2.4 + room_uv.x * TAU * 1.5);
				float s_acc = accumulate_sconces(room_uv, 2.4, 4.6);
				if (s_acc > 0.001) {
					lit += vec3(1.00, 0.72, 0.34) * s_acc * sconce_glow_strength * flicker * 0.32 * (0.45 + 0.55 * luma);
				}
			}
			lit *= foot_ao;
		} else {
			float travel = v_a.y;
			float active_rise = v_a.z;
			float lum_scale = v_a.w;

			float pole_sweep = 1.0;
			if (pole_spacing > 0.08) {
				float cell = fract((room_uv.x + travel * 0.85) / pole_spacing);
				float dist_pole = abs(cell - 0.5) * pole_spacing;
				pole_sweep = 1.0 - exp(-(dist_pole * dist_pole) / 0.0022) * 0.28 * active_rise;
			}

			vec2 toward_orb = normalize(vec2(0.50 - room_uv.x, -0.55));
			float orb_facing = smoothstep(-0.85, 0.90, dot(clamp(rel_body, vec2(-1.1), vec2(1.1)), toward_orb));
			float key_w = clamp(orb_facing * 0.72 + top_catch * 0.28, 0.0, 1.0) * pole_sweep;

			lit = base.rgb * mix(v_b.rgb, v_c.rgb, key_w) * lum_scale;

			float rim_mask = smoothstep(0.32, 0.96, orb_facing) * active_rise * pole_sweep;
			lit += v_d.rgb * rim_mask * v_d.w * (0.45 + 0.55 * spec_luma);

			float sconce_dim = v_b.w;
			if (sconce_glow_strength * sconce_dim > 0.001) {
				float flicker = 0.92 + 0.08 * sin(t * 2.5 + 1.1);
				float s_acc = sconce_bounce(room_uv, sconce_xs_a.x, sconce_y, 2.4, 4.8);
				if (s_acc > 0.001) {
					lit += vec3(1.00, 0.72, 0.32) * s_acc * sconce_glow_strength * sconce_dim * flicker * 0.34 * (0.45 + 0.55 * luma);
				}
			}

			lit += v_e.rgb * top_catch;
			lit *= foot_ao;
		}

		if (target_highlight > 0.001) {
			float edge_lift = 0.55 + 0.45 * top_catch;
			lit = mix(lit, lit * vec3(1.16, 1.20, 1.32) + vec3(0.06, 0.10, 0.16) * edge_lift, target_highlight);
		}
		if (hit_flash > 0.001) {
			lit = mix(lit, hit_flash_color * 1.35, hit_flash * 0.72);
		}

		COLOR = vec4(clamp(lit, vec3(0.0), vec3(1.30)), base.a);
	}
}
