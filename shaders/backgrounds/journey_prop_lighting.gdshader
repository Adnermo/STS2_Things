shader_type canvas_item;
render_mode blend_mix;

// Unified real-time per-pixel lighting shader for Act 3 "Journey" destructible architecture & props.
// Mode 0: Corridor (Tyndall window sunbeams, dynamic sun-moon ray rotation, sconces, stained glass, Van Gogh, eclipse)
// Mode 1: Coastal Train (window sunlight pools, synced passing telegraph-pole shadow sweep, sea rim bounce, brass sconces)
// Mode 2: Sun & Moon Boss (Moon/Frost/Blood/Dawn/Sun/Zenith/Scorch relighting, orb-facing rimlight, pole sweep, lone sconce)

uniform int light_mode = 0;

// Exact room-plate UV bounds (u_min, v_min, u_width, v_height) inside the 2764.8 x 1296.0 interior plate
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

void vertex() {
	v_modulate = COLOR;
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

float sample_soft_mask_5tap(vec2 uv, float rx, float ry, float lod) {
	float a = textureLod(window_mask, clamp(uv, vec2(0.002), vec2(0.998)), lod).r * 0.36;
	a += textureLod(window_mask, clamp(uv + vec2(-rx, 0.0), vec2(0.002), vec2(0.998)), lod).r * 0.16;
	a += textureLod(window_mask, clamp(uv + vec2( rx, 0.0), vec2(0.002), vec2(0.998)), lod).r * 0.16;
	a += textureLod(window_mask, clamp(uv + vec2(0.0, -ry), vec2(0.002), vec2(0.998)), lod).r * 0.16;
	a += textureLod(window_mask, clamp(uv + vec2(0.0,  ry), vec2(0.002), vec2(0.998)), lod).r * 0.16;
	return a;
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
		float t = (time_sec >= 0.0 ? time_sec : TIME);
		float ux = mix(UV.x, 1.0 - UV.x, flip_x);
		vec2 room_uv = prop_uv_rect.xy + vec2(ux, UV.y) * prop_uv_rect.zw;
		vec2 rel_body = vec2(ux * 2.0 - 1.0, UV.y * 2.0 - 1.0);

		float luma = dot(base.rgb, vec3(0.299, 0.587, 0.114));
		float spec_luma = luma * sqrt(max(luma, 0.0));
		float foot_ao = 1.0 - smoothstep(0.62, 1.0, rel_body.y) * 0.22;
		float top_catch = (1.0 - smoothstep(-0.92, 0.25, rel_body.y));

		vec3 lit = base.rgb;

		if (light_mode == 0) {
			// ==================== CORRIDOR REAL-TIME LIGHTING ====================
			float w_sum = max(mood_day + mood_dusk + mood_night, 0.0001);
			float wd = mood_day / w_sum;
			float wk = mood_dusk / w_sum;
			float wn = mood_night / w_sum;
			float dawn_k = dawn_cool_bias * dynamic_ray_active;

			vec2 static_ray = ray_vector * (wd * vec2(0.94, 0.98) + wk * vec2(1.18, 1.04) + wn * vec2(0.86, 0.96));
			vec2 mood_ray = mix(static_ray, ray_vector, dynamic_ray_active);

			float inv_ry = 1.0 / max(mood_ray.y, 0.01);
			float dist_min = max(0.0, (room_uv.y - 0.45) * inv_ry);
			float dist_max = min(1.0, room_uv.y * inv_ry);
			float span = dist_max - dist_min;

			float shaft = 0.0;
			vec3 glass_accum = vec3(0.0);
			bool use_stained = stained_glass_strength > 0.005;
			if (span > 0.001 && cycle_beam_scale > 0.004) {
				const int STEPS = 8;
				const float INV_STEPS = 1.0 / 8.0;
				const float DECAY = 1.55;
				for (int i = 0; i < STEPS; i++) {
					float dist = dist_min + (float(i) + 0.5) * INV_STEPS * span;
					vec2 suv = room_uv - mood_ray * dist;
					float lod = 2.4 + dist * 2.2;
					float m = sample_mask_lod(suv, lod);
					float w = exp(-dist * DECAY) * (1.0 - dist * 0.28);
					float mw = m * w;
					shaft += mw;
					if (use_stained && mw > 0.0005) {
						glass_accum += sample_glass_lod(suv, 1.8 + dist * 1.8) * mw;
					}
				}
				float norm_s = (span * INV_STEPS) / 0.4408;
				shaft *= norm_s;
				if (use_stained) {
					glass_accum *= norm_s;
				}
			}

			// Direct window embrasure proximity catches gentle sky bounce even just below window sills
			float direct_win = sample_soft_mask_5tap(vec2(room_uv.x, min(room_uv.y, 0.43)), 0.020, 0.032, 3.2);
			float beam = clamp(pow(clamp(shaft * 2.10 + direct_win * 0.22, 1e-4, 1.0), 0.78) * cycle_beam_scale, 0.0, 1.0);

			vec2 mood_ray_scaled = vec2(mood_ray.x * 2.1333, mood_ray.y);
			float mood_ray_len = length(mood_ray_scaled);
			vec2 screen_ray = (mood_ray_len > 0.0001) ? (mood_ray_scaled / mood_ray_len) : normalize(vec2(0.58, 0.81));
			vec2 light_from = mix(normalize(vec2(-0.58, -0.81)), -screen_ray, dynamic_ray_active);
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
				vec3 d_key    = mix(vec3(1.25, 0.88, 0.63), vec3(1.21, 1.02, 0.84), dawn_k);
				vec3 d_beam   = mix(vec3(0.18, 0.095, 0.042), vec3(0.15, 0.115, 0.078), dawn_k);
				vec3 d_rim    = mix(vec3(0.24, 0.125, 0.045), vec3(0.20, 0.15, 0.095), dawn_k);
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

			if (van_gogh_progress > 0.005) {
				float vg_k = smoothstep(0.05, 0.85, van_gogh_progress);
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

			float lantern_mood = wd * 0.10 + wk * 0.48 + wn * 0.90;
			if (cycle_beam_scale > 0.004 && lantern_mood > 0.01) {
				float flicker = 0.93 + 0.07 * sin(t * 2.3 + room_uv.x * TAU * 2.0);
				float l_acc = accumulate_sconces(room_uv, 2.1333, 4.3);
				if (l_acc > 0.001) {
					lit += vec3(1.00, 0.72, 0.36) * l_acc * lantern_mood * flicker * 0.24 * (0.45 + 0.55 * luma);
				}
			}

			lit *= foot_ao;
		} else if (light_mode == 1) {
			// ==================== COASTAL TRAIN REAL-TIME LIGHTING ====================
			float travel = travel_offset * motion_direction;
			float floor_depth = clamp((room_uv.y - horizon_y + 0.08) / max(1.0 - horizon_y, 0.01), 0.0, 1.0);

			// Synced passing telegraph-pole shadow sweep matching train_interior_lighting.gdshader!
			float pole_sweep = 1.0;
			if (pole_spacing > 0.08) {
				float proj_pole_x = (room_uv.x - floor_depth * floor_light_slope_x * 0.65) + travel * 0.85;
				float cell = fract(proj_pole_x / pole_spacing);
				float dist_pole = abs(cell - 0.5) * pole_spacing;
				float soft_shadow = exp(-(dist_pole * dist_pole) / 0.0024);
				pole_sweep = 1.0 - soft_shadow * 0.38;
			}

			// Sample window opening directly above/behind this prop pixel
			vec2 win_uv = vec2(clamp(room_uv.x - floor_depth * floor_light_slope_x * 0.45, 0.002, 0.998), clamp(min(room_uv.y - 0.06, horizon_y - 0.10), 0.06, horizon_y - 0.02));
			float win_open = sample_soft_mask_5tap(win_uv, 0.028, 0.042, 3.6);
			win_open = smoothstep(0.05, 0.88, win_open);

			float forest_dapple = 1.0;
			if (forest_theme > 0.01) {
				float proj_bx = room_uv.x - floor_depth * floor_light_slope_x * 0.55;
				float canopy_a = textureLod(forest_canopy_tex, vec2(proj_bx * 1.26 + travel * 0.78, 0.42), 3.4).a;
				float arch_a = textureLod(stone_arch_tex, vec2(proj_bx * 0.76 + travel * 0.58, 0.42), 3.4).a;
				float occ = clamp(max(canopy_a * 0.76, arch_a * 0.94), 0.0, 1.0);
				float gap_open = 1.0 - smoothstep(0.10, 0.78, occ);
				forest_dapple = mix(1.0, mix(0.44, 1.24, gap_open), forest_theme);
			}
			if (emerald_forest_theme > 0.01) {
				float proj_bx = room_uv.x - floor_depth * floor_light_slope_x * 0.55;
				float trunk_a = textureLod(forest_canopy_tex, vec2(proj_bx * 0.88 + travel * 0.72, 0.42), 3.4).a;
				float gap_open = 1.0 - smoothstep(0.12, 0.80, trunk_a);
				forest_dapple = mix(forest_dapple, mix(0.48, 1.22, gap_open), emerald_forest_theme);
			}

			float sun_beam = clamp(win_open * pole_sweep * forest_dapple, 0.0, 1.15);
			vec2 sun_from = normalize(vec2(-floor_light_slope_x * 1.4, -0.88));
			float body_lit = smoothstep(-0.92, 0.86, dot(clamp(rel_body, vec2(-1.1), vec2(1.1)), sun_from));
			float key_w = clamp(sun_beam * 0.68 + body_lit * (0.28 + 0.30 * sun_beam), 0.0, 1.0);

			// Warm vintage mahogany carriage interior vs bright open coastal/forest deck in Ruined preset
			vec3 sh_grade = mix(vec3(0.73, 0.68, 0.74), vec3(0.80, 0.84, 0.93), ruined_vista);
			vec3 hi_grade = mix(vec3(1.12, 1.04, 0.93), vec3(1.16, 1.11, 1.02), ruined_vista);
			lit = base.rgb * mix(sh_grade, hi_grade, key_w);

			// Sunlit window shaft + shimmering sea reflection (Bay) or woodland sunbeam (Snow / Emerald Forest)
			float any_forest = clamp(max(forest_theme, emerald_forest_theme), 0.0, 1.0);
			float sea_shimmer = mix(
				0.92 + 0.08 * sin(room_uv.x * 16.0 + travel * 3.8 + t * 1.5),
				0.96 + 0.04 * sin(room_uv.x * 9.0 + travel * 1.6 - t * 0.5),
				any_forest
			);
			vec3 sea_sun_add = mix(vec3(0.14, 0.125, 0.085), vec3(0.11, 0.13, 0.14), 0.25 + 0.20 * ruined_vista);
			vec3 winter_sun_add = mix(vec3(0.17, 0.115, 0.065), vec3(0.15, 0.105, 0.115), 0.22 * ruined_vista);
			vec3 emerald_sun_add = mix(vec3(0.15, 0.15, 0.085), vec3(0.11, 0.15, 0.10), 0.22 * ruined_vista);
			vec3 sun_add = mix(mix(sea_sun_add, winter_sun_add, forest_theme), emerald_sun_add, emerald_forest_theme);
			lit += sun_add * sun_beam * (0.35 + 0.65 * body_lit) * sea_shimmer;

			// Luminous azure sea-sky / Spire twilight rose-amethyst / emerald-gold rim bounce along top edge!
			vec3 top_rim_col = mix(mix(vec3(0.28, 0.58, 0.82), vec3(0.84, 0.56, 0.78), forest_theme), vec3(0.54, 0.84, 0.56), emerald_forest_theme);
			lit += top_rim_col * top_catch * sun_beam * (0.12 + 0.14 * ruined_vista) * (0.40 + 0.60 * spec_luma);

			// Warm flickering antique brass carriage sconces lighting nearby pillars, cabinets, and benches!
			if (sconce_glow_strength > 0.001) {
				float flicker = 0.93 + 0.07 * sin(t * 2.4 + room_uv.x * TAU * 1.5);
				float s_acc = accumulate_sconces(room_uv, 2.4, 4.6);
				if (s_acc > 0.001) {
					lit += vec3(1.00, 0.72, 0.34) * s_acc * sconce_glow_strength * flicker * 0.32 * (0.45 + 0.55 * luma);
				}
			}

			lit *= foot_ao;
		} else {
			// ==================== SUN & MOON BOSS CELESTIAL LIGHTING ====================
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
				vec3 sun_sh  = mix(mix(vec3(0.75, 0.66, 0.60), vec3(0.72, 0.48, 0.36), scorch * 0.55), vec3(0.86, 0.72, 0.52), zenith_b);
				vec3 sun_hi  = mix(mix(vec3(1.16, 1.05, 0.90), vec3(1.24, 0.86, 0.56), scorch * 0.55), vec3(1.30, 1.14, 0.86), zenith_b);
				sh_c = mix(sh_c, sun_sh, day);
				hi_c = mix(hi_c, sun_hi, day);
			}
			if (ecl > 0.002) {
				vec3 ecl_sh = vec3(0.28, 0.24, 0.42);
				vec3 ecl_hi = mix(vec3(0.80, 0.76, 0.96), vec3(1.10, 0.98, 0.82), cboost * 0.68);
				sh_c = mix(sh_c, ecl_sh, ecl);
				hi_c = mix(hi_c, ecl_hi, ecl);
			}

			float active_rise = max(rise, max(srise, dawn * 0.65));
			float sum_rs = rise + srise;
			float w_sun = sum_rs > 0.001 ? clamp(srise / sum_rs, 0.0, 1.0) : 0.0;
			float active_lum = mix(lum, slum, w_sun);
			float lum_scale = mix(1.0, clamp(0.82 + 0.26 * active_lum + 0.14 * strike_pulse, 0.86, 1.40), max(rise, srise));
			lum_scale = mix(lum_scale, clamp(0.86 + 0.26 * cboost + 0.14 * strike_pulse, 0.80, 1.38), ecl);

			// Passing telegraph-pole shadow sweep synced with the Boss train!
			float pole_sweep = 1.0;
			if (pole_spacing > 0.08) {
				float proj_pole_x = room_uv.x + travel * 0.85;
				float cell = fract(proj_pole_x / pole_spacing);
				float dist_pole = abs(cell - 0.5) * pole_spacing;
				pole_sweep = 1.0 - exp(-(dist_pole * dist_pole) / 0.0022) * 0.28 * active_rise;
			}

			// Directional key & rim pointing directly toward the central Moon/Sun/Eclipse orb at room_uv.x = 0.5!
			vec2 toward_orb = normalize(vec2(0.50 - room_uv.x, -0.55));
			float orb_facing = smoothstep(-0.85, 0.90, dot(clamp(rel_body, vec2(-1.1), vec2(1.1)), toward_orb));
			float key_w = clamp(orb_facing * 0.72 + top_catch * 0.28, 0.0, 1.0) * pole_sweep;

			lit = base.rgb * mix(sh_c, hi_c, key_w) * lum_scale;

			// Crisp celestial rim highlight facing the giant orb!
			vec3 m_rim = mix(mix(vec3(0.56, 0.80, 1.00), vec3(0.70, 0.97, 1.00), frost * 0.80), vec3(1.00, 0.30, 0.16), blood);
			vec3 s_rim = mix(vec3(1.00, 0.82, 0.44), vec3(1.00, 0.94, 0.74), zenith_b);
			s_rim = mix(s_rim, vec3(1.00, 0.62, 0.20), scorch * 0.55);
			vec3 rim_col = mix(m_rim, s_rim, clamp(max(dawn, max(day, srise)), 0.0, 1.0));
			if (ecl > 0.002) {
				vec3 ecl_rim = mix(vec3(0.84, 0.78, 1.00), vec3(1.00, 0.90, 0.66), 0.46 + 0.46 * cboost);
				rim_col = mix(rim_col, ecl_rim, ecl);
			}
			float rim_mask = smoothstep(0.32, 0.96, orb_facing) * active_rise * pole_sweep;
			lit += rim_col * rim_mask * (0.20 + 0.16 * max(blood, max(scorch, max(zenith_b, ecl * (0.65 + 0.55 * cboost)))) + 0.14 * strike_pulse) * (0.45 + 0.55 * spec_luma);

			// Surviving lone left brass wall sconce (relights warmly in Total Solar Eclipse!)
			float sconce_dim = max(1.0 - day * 0.74, ecl * 0.95);
			if (sconce_glow_strength * sconce_dim > 0.001) {
				float flicker = 0.92 + 0.08 * sin(t * 2.5 + 1.1);
				float s_acc = sconce_bounce(room_uv, sconce_xs_a.x, sconce_y, 2.4, 4.8);
				if (s_acc > 0.001) {
					lit += vec3(1.00, 0.72, 0.32) * s_acc * sconce_glow_strength * sconce_dim * flicker * 0.34 * (0.45 + 0.55 * luma);
				}
			}

			// Wetness / frost / heat micro-sheen
			if (frost > 0.02) {
				lit += vec3(0.45, 0.84, 1.00) * top_catch * frost * 0.18;
			}
			if (deck_wetness > 0.02) {
				lit += rim_col * top_catch * deck_wetness * 0.14 * active_rise;
			}
			if (deck_heat > 0.02) {
				lit += vec3(1.00, 0.72, 0.26) * top_catch * deck_heat * 0.16;
			}

			lit *= foot_ao;
		}

		// Targeting highlight lift (when player's single-target Attack arrow points at this prop)
		if (target_highlight > 0.001) {
			float edge_lift = 0.55 + 0.45 * top_catch;
			lit = mix(lit, lit * vec3(1.16, 1.20, 1.32) + vec3(0.06, 0.10, 0.16) * edge_lift, target_highlight);
		}

		// Crisp impact flash on hit
		if (hit_flash > 0.001) {
			lit = mix(lit, hit_flash_color * 1.35, hit_flash * 0.72);
		}

		COLOR = vec4(clamp(lit, vec3(0.0), vec3(1.30)), base.a);
	}
}
