shader_type canvas_item;
render_mode unshaded;

// Low-perf Vintage Coastal Train dynamic outdoor scrolling ocean backdrop — Rare Solo-Wonder Voyage.
// Uses 2-octave fbm2, single crisp sparkle grid, zero ternary texture sampling, and exact 11-wonder schedule.

uniform float time_sec = -1.0;
uniform float travel_offset = 0.0;
uniform float motion_direction = 1.0;
uniform float sea_horizon_y : hint_range(0.14, 0.36) = 0.224;
uniform float cutoff_y : hint_range(0.42, 0.68) = 0.56;
uniform vec2 sun_pos = vec2(0.30, 0.125);
uniform float pole_spacing = 0.62;
uniform float pole_opacity : hint_range(0.0, 1.0) = 0.88;
uniform float viaduct_y : hint_range(0.38, 0.56) = 0.455;
uniform float viaduct_strength : hint_range(0.0, 1.0) = 0.85;
uniform float sparkle_intensity : hint_range(0.0, 1.5) = 1.0;
uniform float ruined_vista : hint_range(0.0, 1.0) = 0.0;
uniform float coastal_scenery_strength : hint_range(0.0, 1.5) = 1.0;
uniform float coastal_voyage_offset = 0.0;

uniform sampler2D coastal_horizon_tex : source_color, hint_default_transparent, repeat_enable, filter_linear_mipmap;
uniform sampler2D coastal_mid_tex : source_color, hint_default_transparent, repeat_enable, filter_linear_mipmap;
uniform sampler2D coastal_near_tex : source_color, hint_default_transparent, repeat_enable, filter_linear_mipmap;

uniform sampler2D sky_occluder_mask : hint_default_white, repeat_disable, filter_linear_mipmap;
uniform float has_sky_occluder_mask = 0.0;
uniform vec2 rect_uv_y_range = vec2(0.0, 1.0);
uniform float mobile_mode : hint_range(0.0, 1.0) = 0.0;

const float STRIP_WATERLINE_V = 0.94;
const float VOYAGE_TOTAL_TRAVEL = 179.6;

float hash21(vec2 p) {
	p = fract(p * vec2(127.1, 311.7));
	p += dot(p, p + 34.53);
	return fract(p.x * p.y);
}

vec2 hash22(vec2 p) {
	vec3 p3 = fract(vec3(p.xyx) * vec3(0.1031, 0.1030, 0.0973));
	p3 += dot(p3, p3.yzx + 33.33);
	return fract((p3.xx + p3.yz) * p3.zy);
}

float value_noise(vec2 p) {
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
	const mat2 rot = mat2(vec2(0.80, -0.60), vec2(0.60, 0.80));
	return 0.64 * value_noise(p) + 0.36 * value_noise(rot * p * 2.03 + vec2(11.3, 7.1));
}

void detect_arcane_emissives(vec3 c, out float is_cyan, out float is_violet, out float is_astral) {
	float luma = dot(c, vec3(0.299, 0.587, 0.114));
	float max_c = max(c.r, max(c.g, c.b));
	float min_c = min(c.r, min(c.g, c.b));
	float sat = (max_c - min_c) / max(max_c, 0.001);

	is_cyan = smoothstep(0.14, 0.36, min(c.g, c.b) - c.r * 0.72) * smoothstep(0.32, 0.68, luma) * smoothstep(0.24, 0.55, sat);
	is_violet = smoothstep(0.12, 0.34, min(c.r * 1.15, c.b) - c.g) * smoothstep(0.22, 0.58, c.b) * smoothstep(0.28, 0.62, sat);
	is_astral = smoothstep(0.74, 0.92, luma) * (1.0 - smoothstep(0.22, 0.52, sat));
}

// Isolated upright sampler with zero ternary texture sampling
vec4 sample_isolated_upright(
	sampler2D tex,
	float u_sample,
	float u_center,
	float half_u,
	float y_uv,
	float y_top,
	float y_water
) {
	if (y_uv < y_top || y_uv > y_water || abs(u_sample - u_center) > half_u) {
		return vec4(0.0);
	}
	float v_norm = (y_uv - y_top) / max(y_water - y_top, 0.02);
	float v = clamp(v_norm * STRIP_WATERLINE_V, 0.004, STRIP_WATERLINE_V - 0.002);
	float top_fade = smoothstep(0.0, 0.018, v_norm);
	float side_fade = 1.0 - smoothstep(half_u - 0.0025, half_u, abs(u_sample - u_center));
	vec4 s = texture(tex, vec2(u_sample, v));
	s.a *= top_fade * side_fade;
	return s;
}

vec3 composite_solo_monument(
	vec3 bg_col,
	sampler2D tex,
	vec2 uv,
	float travel,
	float t,
	float center_x,
	float strip_u_center,
	float strip_half_u,
	float u_scale,
	float y_top,
	float y_water,
	float refl_depth,
	float refl_strength,
	float foam_half_h,
	float foam_strength,
	float haze_top,
	float haze_bot,
	float base_mist_dissolve,
	float rim_strength,
	float sun_prox
) {
	float du = (uv.x - center_x) * u_scale;
	if (abs(du) > strip_half_u + 0.008) {
		return bg_col;
	}
	float u_sample = strip_u_center + du;
	vec3 col = bg_col;

	float lap_wave = sin(u_sample * 48.0 + t * 1.75) * 0.65 + sin(u_sample * 98.0 - t * 2.45 + 1.4) * 0.35;
	float wave_lap_amp = foam_half_h * 0.34;
	float y_water_local = y_water + lap_wave * wave_lap_amp;

	// 1) Shimmering mirrored water reflection
	if (refl_strength > 0.005 && uv.y >= y_water_local && uv.y < y_water + refl_depth) {
		float refl_t = clamp((uv.y - y_water_local) / max(refl_depth, 0.01), 0.0, 1.0);
		float refl_v = STRIP_WATERLINE_V - 0.010 - refl_t * (STRIP_WATERLINE_V * 0.78);
		if (refl_v > 0.015) {
			float ripple_phase = uv.y * 210.0 - t * 2.6 + sin(uv.x * 22.0 + travel * 1.4);
			float r_u = u_sample + sin(ripple_phase) * mix(0.0008, 0.0046, refl_t) * u_scale;
			if (abs(r_u - strip_u_center) <= strip_half_u) {
				vec4 rs = textureLod(tex, vec2(r_u, refl_v), 1.2 + refl_t * 1.35);
				rs.a *= 1.0 - smoothstep(strip_half_u - 0.0025, strip_half_u, abs(r_u - strip_u_center));
				if (rs.a > 0.01) {
					float r_cyan, r_violet, r_astral;
					detect_arcane_emissives(rs.rgb, r_cyan, r_violet, r_astral);
					float r_glow = clamp(max(max(r_cyan, r_violet), r_astral * 0.70), 0.0, 1.0);
					vec3 stone_refl = rs.rgb * mix(vec3(0.54, 0.74, 0.90), vec3(0.32, 0.54, 0.76), refl_t);
					vec3 glow_refl = rs.rgb * mix(vec3(0.96, 1.02, 1.08), vec3(0.76, 0.88, 1.04), refl_t);
					vec3 refl_rgb = mix(stone_refl, glow_refl, r_glow * 0.82);
					refl_rgb *= mix(1.0, 0.68, exp(-refl_t * 11.5) * (1.0 - r_glow * 0.75));
					float inv_r = 1.0 - refl_t;
					float fade = inv_r * sqrt(max(inv_r, 0.0));
					float wave_break = 0.68 + 0.32 * (0.5 + 0.5 * sin(ripple_phase * 1.15 + 0.9));
					col = mix(col, refl_rgb, clamp(rs.a * fade * refl_strength * wave_break * mix(1.0, 1.28, r_glow), 0.0, 0.76));
				}
			}
		}
	}

	// 2) Upright monument (analytic edge rim replaces extra rim texture tap)
	if (uv.y >= y_top && uv.y <= y_water_local + 0.0025 && abs(du) <= strip_half_u) {
		vec4 s = sample_isolated_upright(tex, u_sample, strip_u_center, strip_half_u, min(uv.y, y_water), y_top, y_water);
		s.a *= 1.0 - smoothstep(y_water_local - 0.0018, y_water_local + 0.0014, uv.y);
		if (s.a > 0.004) {
			float h_frac = clamp((uv.y - y_top) / max(y_water - y_top, 0.02), 0.0, 1.0);
			vec3 base_rgb = s.rgb;
			float luma = dot(base_rgb, vec3(0.299, 0.587, 0.114));

			float is_cyan, is_violet, is_astral;
			detect_arcane_emissives(base_rgb, is_cyan, is_violet, is_astral);
			float arcane_mask = clamp(max(max(is_cyan, is_violet), is_astral * 0.65), 0.0, 1.0);

			float rim = (1.0 - smoothstep(0.25, 0.94, s.a)) * (0.48 + 0.52 * sun_prox) * (1.0 - smoothstep(0.84, 1.0, h_frac));
			base_rgb += vec3(0.76, 0.90, 0.96) * rim * rim_strength * (0.30 + 0.45 * luma);

			float wet_band = smoothstep(0.87, 1.0, h_frac) * (1.0 - arcane_mask * 0.85);
			base_rgb *= mix(vec3(1.0), vec3(0.58, 0.72, 0.86), wet_band * 0.52);

			vec3 air_haze = mix(vec3(0.36, 0.58, 0.73), vec3(0.64, 0.80, 0.86), sun_prox * 0.42 + h_frac * 0.44);
			float haze_t = clamp(mix(haze_top, haze_bot, smoothstep(0.06, 1.0, h_frac)) + smoothstep(0.72, 1.0, h_frac) * base_mist_dissolve, 0.0, 0.82);
			vec3 shaded = mix(base_rgb, air_haze, haze_t * (1.0 - arcane_mask * 0.62));

			if (arcane_mask > 0.01) {
				float pulse = 0.88 + 0.12 * sin(t * 2.1 + u_sample * 11.0);
				shaded += vec3(0.12, 0.34, 0.32) * is_cyan * pulse * (1.0 - haze_t * 0.42);
				shaded += vec3(0.24, 0.08, 0.34) * is_violet * pulse * (1.0 - haze_t * 0.38);
				shaded += vec3(0.14, 0.16, 0.20) * is_astral * (0.94 + 0.06 * pulse) * (1.0 - haze_t * 0.50);
			}

			col = mix(col, shaded, s.a);
		}
	}

	// 3) Single-tap waterline surf-crest foam seam
	if (foam_strength > 0.005 && abs(uv.y - y_water_local) < foam_half_h * 1.35 && abs(du) <= strip_half_u) {
		float base_a = textureLod(tex, vec2(u_sample, STRIP_WATERLINE_V - 0.028), 0.9).a;
		float side_f = 1.0 - smoothstep(strip_half_u - 0.0025, strip_half_u, abs(du));
		float contact = smoothstep(0.28, 0.78, base_a) * side_f;
		if (contact > 0.02) {
			float y_off = uv.y - y_water_local;
			float breakup = smoothstep(0.25, 0.85, 0.5 + 0.32 * sin(u_sample * 210.0 - t * 2.1) + 0.18 * cos(u_sample * 115.0 + t * 1.4));
			float seam_d = y_off / max(foam_half_h * 0.34, 0.0007);
			float thin_seam = exp(-(seam_d * seam_d));
			float foam_core = thin_seam * (0.36 + 0.64 * breakup) * contact;
			vec3 foam_col = mix(vec3(0.46, 0.76, 0.86), vec3(0.84, 0.94, 0.97), smoothstep(0.38, 0.82, foam_core));
			col = mix(col, foam_col, clamp(foam_core * foam_strength, 0.0, 0.64));
		}
	}

	return col;
}

vec3 composite_rare_coastal_wonder(vec3 bg_col, vec2 uv, float travel, float t, float sun_prox) {
	float v = mod(travel + coastal_voyage_offset, VOYAGE_TOTAL_TRAVEL);
	int layer_id = -1;
	float strip_u_center = 0.0;
	float strip_half_u = 0.0;
	float local_t = 0.0;
	float active_dur = 1.0;

	if (v < 15.4) {
		layer_id = 1; strip_u_center = 0.86589; strip_half_u = 0.03011; local_t = v; active_dur = 11.8;
	} else if (v < 35.6) {
		layer_id = 0; strip_u_center = 0.37760; strip_half_u = 0.04069; local_t = v - 15.4; active_dur = 17.0;
	} else if (v < 48.0) {
		layer_id = 2; strip_u_center = 0.83333; strip_half_u = 0.02083; local_t = v - 35.6; active_dur = 8.4;
	} else if (v < 63.4) {
		layer_id = 1; strip_u_center = 0.36458; strip_half_u = 0.03743; local_t = v - 48.0; active_dur = 11.8;
	} else if (v < 83.6) {
		layer_id = 0; strip_u_center = 0.12378; strip_half_u = 0.03906; local_t = v - 63.4; active_dur = 17.0;
	} else if (v < 96.0) {
		layer_id = 2; strip_u_center = 0.16602; strip_half_u = 0.02035; local_t = v - 83.6; active_dur = 8.4;
	} else if (v < 111.4) {
		layer_id = 1; strip_u_center = 0.11068; strip_half_u = 0.03255; local_t = v - 96.0; active_dur = 11.8;
	} else if (v < 131.6) {
		layer_id = 0; strip_u_center = 0.62826; strip_half_u = 0.04150; local_t = v - 111.4; active_dur = 17.0;
	} else if (v < 144.0) {
		layer_id = 2; strip_u_center = 0.49976; strip_half_u = 0.02441; local_t = v - 131.6; active_dur = 8.4;
	} else if (v < 159.4) {
		layer_id = 1; strip_u_center = 0.61523; strip_half_u = 0.03743; local_t = v - 144.0; active_dur = 11.8;
	} else {
		layer_id = 0; strip_u_center = 0.87565; strip_half_u = 0.04232; local_t = v - 159.4; active_dur = 17.0;
	}

	if (local_t >= active_dur) {
		return bg_col;
	}

	float center_x = 1.08 - (local_t / active_dur) * 1.16;
	if (layer_id == 0) {
		return composite_solo_monument(bg_col, coastal_horizon_tex, uv, travel, t, center_x, strip_u_center, strip_half_u, 0.7287, 0.056, sea_horizon_y + 0.004, 0.042, 0.28, 0.0028, 0.26, 0.36, 0.68, 0.18, 0.22, sun_prox);
	} else if (layer_id == 1) {
		return composite_solo_monument(bg_col, coastal_mid_tex, uv, travel, t, center_x, strip_u_center, strip_half_u, 0.7041, 0.114, sea_horizon_y + 0.068, 0.072, 0.46, 0.0044, 0.48, 0.18, 0.38, 0.06, 0.28, sun_prox);
	}
	return composite_solo_monument(bg_col, coastal_near_tex, uv, travel, t, center_x, strip_u_center, strip_half_u, 0.7642, 0.184, sea_horizon_y + 0.124, 0.060, 0.48, 0.0048, 0.50, 0.08, 0.20, 0.02, 0.32, sun_prox);
}

vec3 render_coastal_sky(vec2 uv, float h_norm, float travel, float t, float sdist) {
	vec3 col = mix(vec3(0.065, 0.175, 0.365), vec3(0.145, 0.345, 0.560), smoothstep(0.0, 0.44, h_norm));
	col = mix(col, vec3(0.320, 0.575, 0.725), smoothstep(0.36, 0.78, h_norm));
	col = mix(col, vec3(0.640, 0.800, 0.860), smoothstep(0.70, 1.0, h_norm));

	if (h_norm < 0.40) {
		vec2 sp = vec2(uv.x * 28.0 + travel * 0.008, uv.y * 22.0);
		vec2 sc = floor(sp);
		float pres = hash21(sc + vec2(17.3, 41.9));
		if (pres > 0.80) {
			vec2 rnd = hash22(sc);
			float d = length((fract(sp) - 0.5) - (rnd - 0.5) * 0.46);
			float star = (1.0 - smoothstep(0.0, 0.09, d)) * smoothstep(0.80, 0.99, pres);
			float tw = 0.65 + 0.35 * sin(t * mix(1.4, 3.2, rnd.x) + rnd.y * 19.0);
			col += vec3(0.76, 0.90, 1.00) * star * tw * (1.0 - smoothstep(0.06, 0.40, h_norm)) * 0.42;
		}
	}

	col += vec3(0.92, 0.95, 0.86) * exp(-sdist * 4.2) * 0.22;
	col += vec3(0.78, 0.92, 0.98) * exp(-sdist * 1.45) * 0.10;

	float ring_d = (sdist - 0.135) / 0.0045;
	float astral_ring = exp(-(ring_d * ring_d)) * 0.085 * smoothstep(0.02, 0.16, h_norm) * (1.0 - smoothstep(0.78, 0.98, h_norm));
	col += vec3(0.76, 0.94, 1.00) * astral_ring;

	float sdisc = 1.0 - smoothstep(0.020, 0.044, sdist);
	col = mix(col, vec3(0.95, 0.97, 0.92), sdisc * 0.72);

	// Shared 2-octave fbm2 cirrus & 2-tone matte-gouache mist-cloud banks
	float c2 = fbm2(vec2(uv.x * 3.5 + travel * 0.020 + t * 0.008 + 3.7, h_norm * 2.5));
	float wisp = smoothstep(0.45, 0.74, c2) * smoothstep(0.04, 0.22, h_norm) * (1.0 - smoothstep(0.55, 0.78, h_norm));
	col = mix(col, vec3(0.80, 0.90, 0.95), wisp * 0.26);

	float c_body = smoothstep(0.47, 0.71, c2) * smoothstep(0.18, 0.48, h_norm) * (1.0 - smoothstep(0.82, 1.0, h_norm));
	if (c_body > 0.004) {
		float lit_plane = smoothstep(0.46, 0.72, c2 + (1.0 - h_norm) * 0.14);
		float silver_rim = smoothstep(0.42, 0.68, c2) * exp(-sdist * 1.4) * 0.30;
		vec3 c_col = mix(vec3(0.30, 0.48, 0.64), vec3(0.82, 0.90, 0.93), lit_plane) + vec3(0.06, 0.07, 0.04) * silver_rim;
		col = mix(col, c_col, c_body * 0.78);
	}

	if (coastal_scenery_strength < 0.05 && h_norm > 0.70) {
		float island_x = uv.x * 2.65 + travel * 0.04 + 1.9;
		float ridge_base = value_noise(vec2(island_x * 1.8, 2.3));
		float island_h = smoothstep(0.36, 0.72, value_noise(vec2(island_x * 0.58, 1.1))) * max(ridge_base - 0.30, 0.0) * 0.30;
		if (island_h > 0.002) {
			float mask = 1.0 - smoothstep(island_h - 0.008, island_h + 0.010, 1.0 - h_norm);
			col = mix(col, mix(vec3(0.24, 0.44, 0.62), vec3(0.46, 0.66, 0.78), smoothstep(0.70, 1.0, h_norm)), mask * 0.80);
		}
	}

	col = mix(col, vec3(0.68, 0.83, 0.89), smoothstep(0.84, 1.0, h_norm) * 0.38);
	return clamp(col, vec3(0.0), vec3(0.96));
}

vec3 render_sparkling_ocean(vec2 uv, float sea_t_raw, float travel, float t) {
	float sea_t = clamp(sea_t_raw, 0.0, 1.0);
	float st_pos = max(sea_t_raw, 0.0);
	float persp = mix(st_pos, sqrt(st_pos), 0.48);
	float depth_z = max(0.45, mix(9.2, 1.45, persp));
	float row_speed = mix(0.08, 0.76, min(persp, 1.35));

	vec3 col = mix(vec3(0.14, 0.45, 0.66), vec3(0.06, 0.28, 0.52), smoothstep(0.0, 0.42, sea_t));
	col = mix(col, vec3(0.03, 0.15, 0.34), smoothstep(0.36, 1.0, sea_t));

	float wx = uv.x * (3.6 + depth_z * 1.15) + travel * row_speed * 1.65;
	float wy = depth_z * 3.0 - t * 0.36;

	// Lightweight 2-octave ocean swell (1 value_noise + 1 analytic harmonic)
	float swell1 = value_noise(vec2(wx * 1.35, wy * 1.85));
	float swell2 = 0.5 + 0.5 * sin(wx * 4.4 - t * 0.85 + cos(wy * 4.8 + 1.2) * 1.1);
	float swell = swell1 * 0.68 + swell2 * 0.32;

	vec3 trough_col = mix(vec3(0.04, 0.20, 0.42), vec3(0.02, 0.10, 0.25), sea_t);
	vec3 crest_col = mix(vec3(0.26, 0.64, 0.80), vec3(0.12, 0.44, 0.68), sea_t);
	col = mix(col, trough_col, (1.0 - smoothstep(0.22, 0.48, swell)) * 0.46);
	col = mix(col, crest_col, smoothstep(0.46, 0.73, swell) * 0.50);

	float dx_sun = uv.x - sun_pos.x;
	float fan_width = mix(0.17, 0.52, sea_t);
	float sun_path = exp(-(dx_sun * dx_sun) / max(fan_width * fan_width * 0.58, 0.008));

	float path_ripple = 0.5 + 0.5 * sin(wy * 7.6 + wx * 1.8);
	float sheen = sun_path * smoothstep(0.36, 0.82, swell * 0.62 + path_ripple * 0.38);
	col = mix(col, vec3(0.68, 0.89, 0.94), sheen * (0.42 + 0.18 * (1.0 - sea_t)));

	// Single crisp sparkle layer + horizon glitter (replaces dual heavy sparkle grids)
	if (sparkle_intensity > 0.01) {
		float sp_y = depth_z * 11.2 - t * 0.50;
		float sp_shift = hash21(vec2(floor(sp_y), 11.7)) * 17.3;
		vec2 sp_uv = vec2(uv.x * (17.0 + depth_z * 2.5) + travel * row_speed * 4.8 + sp_shift, sp_y);
		vec2 sp_id = floor(sp_uv);
		vec2 sp_f = fract(sp_uv) - 0.5;
		vec2 sp_rnd = hash22(sp_id + vec2(3.1, 7.9));
		vec2 sp_d = sp_f - (sp_rnd - 0.5) * vec2(0.22, 0.18);
		float sp_win = (1.0 - smoothstep(0.14, 0.50, abs(sp_f.x))) * (1.0 - smoothstep(0.18, 0.50, abs(sp_f.y)));
		float sp_shape = exp(-abs(sp_d.x) * 4.8 - abs(sp_d.y) * 10.2) * sp_win;
		float tw = 0.5 + 0.5 * sin(t * mix(2.0, 4.2, sp_rnd.x) + sp_rnd.y * 19.0 + sp_id.x * 1.7);
		float sp_gate = smoothstep(0.36, 0.80, sp_rnd.x) * smoothstep(0.28, 0.70, swell);
		float sp = sp_shape * (tw * tw) * sp_gate * (0.56 + 1.48 * sun_path);

		float horizon_glitter = exp(-sea_t * 11.0) * (0.30 + 0.74 * sun_path)
			* (0.62 + 0.38 * sin(uv.x * 42.0 + travel * 2.2 + t * 1.5));

		vec3 glint_col = mix(vec3(0.64, 0.94, 0.98), vec3(0.95, 0.96, 0.84), clamp(sun_path * 0.76 + 0.12, 0.0, 1.0));
		vec3 shoulder = max(vec3(1.0) - col * 0.40, vec3(0.24));
		if (mobile_mode < 0.5) {
			float sp2_y = depth_z * 16.0 - t * 0.64;
			float sp2_row = floor(sp2_y);
			float sp2_shift = hash21(vec2(sp2_row, 29.3)) * 19.7;
			vec2 sp2_uv = vec2(uv.x * (24.0 + depth_z * 3.2) + travel * row_speed * 6.2 + 7.1 + sp2_shift, sp2_y);
			vec2 sp2_id = floor(sp2_uv);
			vec2 sp2_f = fract(sp2_uv) - 0.5;
			vec2 sp2_rnd = hash22(sp2_id + vec2(19.3, 41.7));
			float sp2 = 0.0;
			if (sp2_rnd.x > 0.54 && swell > 0.34) {
				vec2 sp2_d = sp2_f - (sp2_rnd - 0.5) * vec2(0.22, 0.18);
				float sp2_win = (1.0 - smoothstep(0.14, 0.50, abs(sp2_f.x))) * (1.0 - smoothstep(0.18, 0.50, abs(sp2_f.y)));
				float sp2_bar = exp(-abs(sp2_d.x) * 5.2 - abs(sp2_d.y) * 11.8);
				float sp2_cross = exp(-abs(sp2_d.x) * 9.5 - abs(sp2_d.y) * 6.0) * 0.62;
				float sp2_star = exp(-length(sp2_d * vec2(1.1, 2.2)) * 9.2);
				float tw2 = 0.5 + 0.5 * sin(t * mix(2.2, 4.6, sp2_rnd.x) + sp2_rnd.y * 25.0);
				float sp2_mask = smoothstep(0.54, 0.90, sp2_rnd.x) * smoothstep(0.34, 0.74, swell);
				sp2 = (sp2_bar * 0.85 + sp2_star * 0.92 + sp2_cross) * sp2_win * (tw2 * tw2) * sp2_mask * (0.48 + 1.30 * sun_path);
			}
			col += glint_col * shoulder * (sp * 0.98 + sp2 * 1.24 + horizon_glitter * 0.44) * sparkle_intensity;
		} else {
			col += glint_col * shoulder * (sp * 1.38 + horizon_glitter * 0.44) * sparkle_intensity;
		}
	}

	if (mobile_mode < 0.5 && sea_t > 0.22 && swell > 0.52) {
		float foam_n = value_noise(vec2(wx * 2.2 + 2.1, wy * 4.4));
		float foam_streak = smoothstep(0.72, 0.89, foam_n) * smoothstep(0.52, 0.78, swell) * smoothstep(0.22, 0.62, sea_t);
		col = mix(col, vec3(0.62, 0.84, 0.90), foam_streak * 0.28);
	}

	col = mix(col, vec3(0.62, 0.79, 0.86), exp(-sea_t * 15.0) * 0.60);
	return clamp(col, vec3(0.0), vec3(0.98));
}

vec3 composite_trackside_motion(vec3 bg_col, vec2 uv, float travel) {
	vec3 col = bg_col;

	if (viaduct_strength > 0.01 && uv.y > viaduct_y - 0.035) {
		float vx = uv.x + travel * 1.05;
		float pillar_phase = fract(vx / 0.145);
		float is_pillar = 1.0 - smoothstep(0.07, 0.11, abs(pillar_phase - 0.5));
		float coping_top = viaduct_y - is_pillar * 0.011;
		float rail_mask = smoothstep(coping_top - 0.005, coping_top + 0.004, uv.y);

		if (rail_mask > 0.002) {
			float top_edge = exp(-abs(uv.y - coping_top) * 95.0);
			float stone_var = 0.5 + 0.5 * sin(vx * 92.0 + uv.y * 64.0);
			vec3 wall_col = mix(vec3(0.11, 0.16, 0.24), vec3(0.25, 0.34, 0.43), top_edge * 0.80 + stone_var * 0.10);
			float arch_x = abs(pillar_phase - 0.5) * 2.0;
			float arch_open = smoothstep(0.18, 0.28, arch_x)
				* smoothstep(viaduct_y + 0.012, viaduct_y + 0.022, uv.y)
				* (1.0 - smoothstep(viaduct_y + 0.055, viaduct_y + 0.068, uv.y));
			col = mix(col, wall_col, rail_mask * (1.0 - arch_open * 0.72) * viaduct_strength * 0.90);
		}
	}

	if (pole_opacity > 0.01 && pole_spacing > 0.08) {
		float px_world = uv.x + travel * 0.85;
		float cell = fract(px_world / pole_spacing);
		float dist_pole = abs(cell - 0.5) * pole_spacing;

		float wire_span = fract(px_world / pole_spacing + 0.5);
		float wire_sag = 4.0 * wire_span * (1.0 - wire_span);
		float w1 = 1.0 - smoothstep(0.0005, 0.0017, abs(uv.y - (0.095 + wire_sag * 0.042)));
		float w2 = 1.0 - smoothstep(0.0005, 0.0015, abs(uv.y - (0.132 + wire_sag * 0.048)));
		col = mix(col, vec3(0.11, 0.16, 0.25), max(w1, w2 * 0.78) * pole_opacity * mix(0.38, 0.30, ruined_vista));

		float pole_half_w = mix(0.0030, 0.0046, smoothstep(0.02, 0.48, uv.y));
		float mast = (1.0 - smoothstep(pole_half_w - 0.0005, pole_half_w + 0.0009, dist_pole)) * smoothstep(0.015, 0.035, uv.y);
		float arm1 = (1.0 - smoothstep(0.016, 0.019, dist_pole)) * (1.0 - smoothstep(0.0015, 0.0032, abs(uv.y - 0.095)));
		float arm2 = (1.0 - smoothstep(0.012, 0.015, dist_pole)) * (1.0 - smoothstep(0.0014, 0.0030, abs(uv.y - 0.132)));
		float brace = (1.0 - smoothstep(0.0095, 0.012, dist_pole)) * (1.0 - smoothstep(0.0008, 0.0019, abs(uv.y - (0.095 + dist_pole * 1.15))));

		float pole_mask = clamp(max(max(mast, arm1), max(arm2, brace * 0.85)), 0.0, 1.0);
		if (pole_mask > 0.002) {
			float signed_d = (cell - 0.5) * pole_spacing;
			float sun_rim = (1.0 - smoothstep(-pole_half_w, 0.001, signed_d)) * 0.46;
			vec3 pole_col = mix(vec3(0.10, 0.14, 0.21), vec3(0.30, 0.40, 0.50), sun_rim);
			col = mix(col, pole_col, pole_mask * pole_opacity * mix(0.60, 0.46, ruined_vista));
		}
	}

	return col;
}

void fragment() {
	vec2 uv = vec2(UV.x, mix(rect_uv_y_range.x, rect_uv_y_range.y, UV.y));
	if (uv.y > cutoff_y) {
		discard;
	}
	if (has_sky_occluder_mask > 0.5) {
		if (textureLod(sky_occluder_mask, uv, 2.5).r < 0.002) {
			discard;
		}
	}

	float t = (time_sec >= 0.0 ? time_sec : TIME);
	float travel = travel_offset * motion_direction;
	float sdist = length((uv - sun_pos) * vec2(2.1333, 1.0));
	float sun_prox = exp(-sdist * 1.18);

	vec3 col;
	if (uv.y <= sea_horizon_y) {
		float h_norm = clamp(uv.y / max(sea_horizon_y, 0.01), 0.0, 1.0);
		col = render_coastal_sky(uv, h_norm, travel, t, sdist);
	} else {
		float sea_t_raw = max(0.0, uv.y - sea_horizon_y) / max(0.50 - sea_horizon_y, 0.05);
		col = render_sparkling_ocean(uv, sea_t_raw, travel, t);
	}

	if (coastal_scenery_strength > 0.01) {
		vec3 with_scenery = composite_rare_coastal_wonder(col, uv, travel, t, sun_prox);
		col = mix(col, with_scenery, clamp(coastal_scenery_strength, 0.0, 1.0));
	}

	col = composite_trackside_motion(col, uv, travel);
	col *= mix(0.88, 1.0, smoothstep(0.0, 0.06, uv.y));

	COLOR = vec4(clamp(col, vec3(0.0), vec3(1.0)), 1.0);
}
