shader_type canvas_item;
render_mode unshaded;

// Lightweight mobile/GLES3.0 (Adreno/Mali/PowerVR) Act 3 "Journey" outdoor sky + 8-style Imagination Beast shader.
// Preserves the exact uniform contract of journey_sky_backdrop.gdshader, early-discards behind full-bleed worlds,
// renders Van Gogh's Starry Night panorama & radial wave crossfades with direct unrolled sampling (ZERO dynamic loops,
// ZERO ternary sampler selectors, ZERO inverted smoothstep(), filter_linear on non-mipmapped style textures).

uniform float mood_day : hint_range(0.0, 1.0) = 1.0;
uniform float mood_dusk : hint_range(0.0, 1.0) = 0.0;
uniform float mood_night : hint_range(0.0, 1.0) = 0.0;
uniform float dawn_cool_bias : hint_range(0.0, 1.0) = 0.0;

uniform float time_sec = -1.0;
uniform float time_offset = 0.0;
uniform float scroll_x = 0.0;
uniform float parallax_factor : hint_range(0.0, 1.0) = 0.22;
uniform float sky_horizon_y : hint_range(0.30, 0.70) = 0.40;
uniform vec2 uv_y_range = vec2(0.0, 1.0);

varying vec2 v_corridor_uv;

void vertex() {
	v_corridor_uv = vec2(UV.x, mix(uv_y_range.x, uv_y_range.y, UV.y));
}

uniform sampler2D sky_occluder_mask : hint_default_white, repeat_disable, filter_linear_mipmap;
uniform float has_sky_occluder_mask = 0.0;

uniform float celestial_cycle_active : hint_range(0.0, 1.0) = 0.0;
uniform float celestial_phase : hint_range(0.0, 1.0) = 0.25;
uniform vec2 sun_sky_pos = vec2(0.18, 0.24);
uniform float sun_visibility : hint_range(0.0, 1.0) = 0.0;
uniform vec2 moon_sky_pos = vec2(0.18, 0.24);
uniform float moon_visibility : hint_range(0.0, 1.0) = 0.0;

uniform float solar_eclipse_active : hint_range(0.0, 1.0) = 0.0;
uniform float solar_eclipse_progress : hint_range(0.0, 1.0) = 0.0;
uniform vec2 eclipse_sun_pos = vec2(0.375, 0.48);

uniform float van_gogh_active : hint_range(0.0, 1.0) = 0.0;
uniform float van_gogh_progress : hint_range(0.0, 1.0) = 0.0;
uniform float van_gogh_surge : hint_range(0.0, 1.0) = 0.0;
uniform sampler2D van_gogh_tex : hint_default_black, repeat_enable, filter_linear_mipmap;
uniform sampler2D van_gogh_flow : hint_default_black, repeat_enable, filter_linear;
uniform float van_gogh_has_tex = 0.0;
uniform sampler2D prev_style_sky_tex : hint_default_black, repeat_enable, filter_linear_mipmap;
uniform sampler2D prev_style_sky_flow : hint_default_black, repeat_enable, filter_linear;
uniform float prev_style_has_tex = 0.0;
uniform vec3 style_target_tint = vec3(1.0, 1.0, 1.0);
uniform vec3 style_prev_tint = vec3(1.0, 1.0, 1.0);
uniform float style_flow_speed : hint_range(0.0, 4.0) = 1.0;
uniform float style_prev_flow_speed : hint_range(0.0, 4.0) = 1.0;
uniform float style_motion_mode : hint_range(0.0, 8.0) = 0.0;
uniform float style_prev_motion_mode : hint_range(0.0, 8.0) = 0.0;
uniform float style_full_world : hint_range(0.0, 1.0) = 0.0;
uniform float style_prev_full_world : hint_range(0.0, 1.0) = 0.0;
uniform float style_wave_active : hint_range(0.0, 1.0) = 0.0;
uniform float style_wave_progress : hint_range(0.0, 1.0) = 0.0;
uniform float style_wave_sdf_mode : hint_range(0.0, 2.0) = 0.0;
uniform vec2 style_wave_origin = vec2(0.65, 0.50);
uniform vec3 style_wave_crest_color = vec3(1.00, 0.86, 0.42);
uniform vec3 style_wave_glow_color = vec3(0.26, 0.62, 1.00);

float hash21(vec2 p) {
	p = fract(p * vec2(123.34, 456.21));
	p += dot(p, p + 45.32);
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
	float a = hash21(i);
	float b = hash21(i + vec2(1.0, 0.0));
	float c = hash21(i + vec2(0.0, 1.0));
	float d = hash21(i + vec2(1.0, 1.0));
	return mix(mix(a, b, u.x), mix(c, d, u.x), u.y);
}

float fbm2(vec2 p) {
	float v = 0.62 * value_noise(p);
	const mat2 rot = mat2(vec2(0.80, -0.60), vec2(0.60, 0.80));
	p = rot * p * 2.04 + vec2(13.7, 7.3);
	v += 0.38 * value_noise(p);
	return v;
}

vec3 star_dust_layer(vec2 uv, float aspect_x, float scale, float t, float drift_speed, float density_thresh) {
	vec2 p = uv * vec2(scale * aspect_x, scale);
	p.x += t * drift_speed;
	p.y += t * drift_speed * 0.08;
	vec2 cell = floor(p);
	float presence = hash21(cell + vec2(37.1, 83.7));
	if (presence <= density_thresh) {
		return vec3(0.0);
	}
	vec2 f = fract(p) - 0.5;
	vec2 rnd = hash22(cell);
	vec2 diff = f - (rnd - 0.5) * 0.56;
	float d2 = dot(diff, diff);
	if (d2 > 0.0625) {
		return vec3(0.0);
	}
	float d = sqrt(d2);
	float size = mix(0.055, 0.135, fract(presence * 17.31));
	float core = 1.0 - smoothstep(0.0, size, d);
	float halo = exp(-d * 18.0) * 0.34;
	float twinkle = 0.66 + 0.34 * sin(t * mix(1.4, 3.2, rnd.y) + rnd.x * 6.28318);
	vec3 col = mix(vec3(0.72, 0.86, 1.00), vec3(1.00, 0.94, 0.80), fract(rnd.x * 9.7));
	return col * (core * 1.15 + halo) * twinkle;
}

vec3 render_day_sky(vec2 sky_uv, vec2 sun_p, vec2 sky_aspect, float t) {
	float h = clamp(sky_uv.y, 0.0, 1.0);
	vec3 col = mix(vec3(0.15, 0.40, 0.76), vec3(0.32, 0.61, 0.87), smoothstep(0.0, 0.42, h));
	col = mix(col, vec3(0.58, 0.78, 0.90), smoothstep(0.34, 0.76, h));
	col = mix(col, vec3(0.84, 0.89, 0.86), smoothstep(0.68, 1.0, h));

	float sun_dist = length((sky_uv - sun_p) * sky_aspect);
	col += vec3(1.00, 0.93, 0.76) * exp(-sun_dist * 1.45) * 0.14;

	vec2 c2_uv = vec2(sky_uv.x * 4.2 - t * 0.040 + 4.1, sky_uv.y * 2.8);
	float c2 = fbm2(c2_uv);
	float cloud_body = smoothstep(0.46, 0.72, c2) * smoothstep(0.14, 0.42, h) * (1.0 - smoothstep(0.84, 1.0, h));
	vec3 cloud_col = mix(vec3(0.58, 0.74, 0.88), vec3(0.98, 0.97, 0.92), smoothstep(0.42, 0.74, c2));
	col = mix(col, cloud_col, cloud_body * 0.78);
	col = mix(col, vec3(0.91, 0.90, 0.83), smoothstep(0.80, 1.0, h) * 0.30);
	return clamp(col, vec3(0.0), vec3(0.95));
}

vec3 render_dusk_sky(vec2 sky_uv, vec2 sun_p, vec2 sky_aspect, float t, float dawn_k, float blue_hour) {
	vec3 zenith    = mix(mix(vec3(0.11, 0.10, 0.27), vec3(0.16, 0.24, 0.48), dawn_k), vec3(0.05, 0.07, 0.20), blue_hour * 0.72);
	vec3 upper_mid = mix(mix(vec3(0.43, 0.19, 0.39), vec3(0.46, 0.42, 0.64), dawn_k), vec3(0.18, 0.18, 0.40), blue_hour * 0.72);
	vec3 lower_mid = mix(mix(vec3(0.86, 0.37, 0.27), vec3(0.88, 0.60, 0.56), dawn_k), vec3(0.42, 0.28, 0.48), blue_hour * 0.70);
	vec3 horizon   = mix(mix(vec3(1.00, 0.74, 0.38), vec3(0.99, 0.85, 0.62), dawn_k), vec3(0.68, 0.46, 0.52), blue_hour * 0.65);

	float h = clamp(sky_uv.y, 0.0, 1.0);
	vec3 col = mix(zenith, upper_mid, smoothstep(0.0, 0.35, h));
	col = mix(col, lower_mid, smoothstep(0.28, 0.70, h));
	col = mix(col, horizon, smoothstep(0.62, 1.0, h));

	float sdist = length((sky_uv - sun_p) * sky_aspect);
	vec3 glow_tint = mix(vec3(1.00, 0.68, 0.32), vec3(1.00, 0.80, 0.58), dawn_k);
	col += glow_tint * (exp(-sdist * 1.15) * 0.34 + exp(-sdist * 0.45) * 0.14) * (1.0 - blue_hour * 0.78);

	vec2 m_uv = vec2(sky_uv.x * 4.2 - t * 0.062 + 7.2, sky_uv.y * 2.9);
	float m_n = fbm2(m_uv);
	float m_mask = smoothstep(0.45, 0.71, m_n) * smoothstep(0.16, 0.42, h) * (1.0 - smoothstep(0.84, 1.0, h));
	vec3 cloud_col = mix(vec3(0.32, 0.18, 0.32), glow_tint, smoothstep(0.45, 0.75, m_n) * 0.72);
	col = mix(col, cloud_col, m_mask * 0.68);
	return clamp(col, vec3(0.0), vec3(0.98));
}

vec3 render_night_sky(vec2 sky_uv, vec2 moon_p, vec2 sky_aspect, float t) {
	float h = clamp(sky_uv.y, 0.0, 1.0);
	vec3 col = mix(vec3(0.012, 0.022, 0.072), vec3(0.032, 0.058, 0.158), smoothstep(0.0, 0.56, h));
	col = mix(col, vec3(0.082, 0.136, 0.270), smoothstep(0.48, 1.0, h));

	float mdist = length((sky_uv - moon_p) * sky_aspect);
	col += vec3(0.34, 0.54, 0.90) * exp(-mdist * 1.45) * 0.22;

	vec2 mw_uv = sky_uv + vec2(-t * 0.016, 0.0);
	float band_coord = (mw_uv.y - 0.42) + sin(mw_uv.x * TAU * 0.5 + 0.4) * 0.17;
	float mw_band = exp(-band_coord * band_coord * 13.5);
	if (mw_band > 0.03 && h < 0.94) {
		float mw_cloud = fbm2(vec2(mw_uv.x * 6.4, mw_uv.y * 4.0 + 2.3));
		col += mix(vec3(0.18, 0.36, 0.68), vec3(0.58, 0.72, 0.96), mw_cloud) * mw_band * smoothstep(0.30, 0.75, mw_cloud) * 0.38 * (1.0 - smoothstep(0.76, 1.0, h));
	}

	float horizon_fade = 1.0 - smoothstep(0.82, 1.0, h) * 0.68;
	vec3 stars = star_dust_layer(sky_uv, sky_aspect.x, 13.5, t, 0.16, 0.68) * 0.85
	           + star_dust_layer(sky_uv + vec2(0.37, 0.19), sky_aspect.x, 7.2, t, 0.24, 0.80) * 1.25;
	col += stars * horizon_fade;
	return clamp(col, vec3(0.0), vec3(1.0));
}

vec2 compute_mobile_sky_pano_uv(vec2 vg_uv, float mode) {
	if (mode < 0.5) {
		// Frame Van Gogh Starry Night panorama so golden crescent moon centers cleanly inside Gothic Arch 3
		return vec2(
			mix(0.055, 0.945, fract(vg_uv.x + 0.032)),
			clamp(vg_uv.y * 1.16 + 0.012, 0.004, 0.475)
		);
	}
	return clamp(vg_uv, vec2(0.002), vec2(0.998));
}

vec3 grade_mobile_sky_sample(vec2 pano_uv, vec3 raw, vec3 flow_rgb, float mode, vec3 tint, float t, float progress, float surge) {
	vec3 col = raw * tint;
	if (mode < 0.5) {
		float coh = flow_rgb.b;
		float warm_star = clamp((col.r * 0.56 + col.g * 0.44) - col.b * 0.62, 0.0, 1.0);
		float blue_rich = clamp(col.b - max(col.r, col.g) * 0.70, 0.0, 1.0);
		float twinkle = 0.88 + 0.12 * sin(t * 2.0 + pano_uv.x * 19.0 + pano_uv.y * 12.0)
		                     + 0.06 * cos(t * 3.3 - pano_uv.x * 29.0);
		vec3 sh = max(vec3(1.0) - col * 0.68, vec3(0.14));
		col += vec3(0.24, 0.18, 0.04) * warm_star * sh * twinkle * (0.28 + 0.30 * progress + 0.42 * surge);
		col += vec3(0.02, 0.07, 0.16) * blue_rich * sh * (0.22 + 0.24 * coh);
	}
	return clamp(col, vec3(0.0), vec3(1.0));
}

void fragment() {
	vec2 uv = v_corridor_uv;
	if (uv.y > sky_horizon_y + 0.08) {
		discard;
	}
	if (has_sky_occluder_mask > 0.5) {
		if (textureLod(sky_occluder_mask, uv, 2.5).r < 0.002) {
			discard;
		}
	}

	float t = (time_sec >= 0.0 ? time_sec : TIME) + time_offset;

	bool target_full_w = style_full_world > 0.5;
	bool prev_full_w = style_prev_full_world > 0.5;
	bool wave_on = (style_wave_active > 0.005 && prev_style_has_tex > 0.5);
	bool vg_ready = (van_gogh_active > 0.005 && van_gogh_progress > 0.002 && van_gogh_has_tex > 0.5);
	if (vg_ready && target_full_w && van_gogh_progress >= 0.995 && (!wave_on || prev_full_w)) {
		discard;
	}

	float vg_blend = 0.0;
	vec3 vg_col = vec3(0.0);
	if (vg_ready && !(target_full_w && !wave_on)) {
		float progress = clamp(van_gogh_progress, 0.0, 1.0);
		float surge = clamp(van_gogh_surge, 0.0, 1.0);
		vec2 vg_uv = vec2(uv.x + scroll_x * parallax_factor, uv.y);
		int sky_sample_mode = (target_full_w && wave_on && !prev_full_w)
			? 1
			: ((!target_full_w && wave_on && prev_full_w) ? 0 : 2);
		bool wave_blend = (sky_sample_mode == 2 && wave_on);
		bool calc_sdf = wave_on && (wave_blend || progress >= 0.995);

		float sdf_mask = (sky_sample_mode == 1) ? 0.0 : 1.0;
		float target_mask = (sky_sample_mode == 1) ? 0.0 : 1.0;
		float wave_env = 0.0;
		float sd = 0.0;
		float ang = 0.0;
		float wp = clamp(style_wave_progress, 0.0, 1.0);
		bool use_realism_wave = false;
		vec2 sample_vg_uv = vg_uv;

		if (calc_sdf) {
			vec2 rel = (uv - style_wave_origin) * vec2(2.133333, 1.0);
			float r = length(rel);
			ang = (r > 0.0001) ? atan(rel.y, rel.x) : 0.0;
			vec2 radial_dir = (r > 0.0001) ? (rel / r) : vec2(1.0, 0.0);

			float max_dx = max(style_wave_origin.x, 1.0 - style_wave_origin.x) * 2.133333;
			float max_dy = max(style_wave_origin.y, 1.0 - style_wave_origin.y);
			float max_front = sqrt(max_dx * max_dx + max_dy * max_dy) + 0.24;

			bool target_is_realism = style_motion_mode > 6.5;
			bool prev_is_realism = style_prev_motion_mode > 6.5;
			bool sdf_use_prev = (style_wave_sdf_mode >= 0.5 && style_wave_sdf_mode < 1.5);
			bool sdf_force_starry = (style_wave_sdf_mode >= 1.5);
			use_realism_wave = !sdf_force_starry && (sdf_use_prev ? prev_is_realism : (target_is_realism || (style_motion_mode < 0.5 && prev_is_realism)));
			wave_env = smoothstep(0.0, 0.04, wp) * (1.0 - smoothstep(0.93, 1.0, wp)) * style_wave_active;

			if (use_realism_wave) {
				sd = r - (wp * max_front + cos((ang + wp * 0.52) * 6.0) * 0.018);
				sdf_mask = 1.0 - smoothstep(-0.010, 0.010, sd);
			} else {
				float undul = sin(ang * 5.0 + wp * 4.5) * 0.044 + cos(ang * 9.0 - wp * 6.0) * 0.022;
				sd = r - (wp * max_front + undul);
				float feather = 0.036 + 0.020 * (1.0 - wp);
				sdf_mask = 1.0 - smoothstep(-feather, feather, sd);
				if (wave_blend) {
					float crest_push = exp(-(sd * sd) * 84.0) * wave_env * 0.012;
					sample_vg_uv = vg_uv - radial_dir * vec2(0.46875, 1.0) * crest_push;
				}
			}
			if (wave_blend) {
				target_mask = sdf_mask;
			} else if ((sky_sample_mode == 1 && sdf_mask >= 0.998) || (sky_sample_mode == 0 && sdf_mask <= 0.002)) {
				discard;
			}
		}

		vec3 next_col = vec3(0.0);
		vec3 prev_col = vec3(0.0);
		float paint_mask = 1.0;

		if (sky_sample_mode != 1 && target_mask > 0.002) {
			vec2 pano_n = compute_mobile_sky_pano_uv(sample_vg_uv, style_motion_mode);
			vec3 flow_n = texture(van_gogh_flow, pano_n).rgb;
			vec2 dir_n = flow_n.rg * 2.0 - 1.0;
			float osc_n = sin(t * (1.2 + 0.5 * surge) * max(style_flow_speed, 0.0) + pano_n.x * 12.0 + pano_n.y * 9.0);
			float amp_n = (style_motion_mode < 0.5 ? (0.006 + 0.004 * surge) : 0.001) * (0.4 + 0.6 * flow_n.b);
			vec2 uv_n = clamp(pano_n - dir_n * vec2(0.46875, 1.0) * (osc_n * amp_n), vec2(0.003), vec2(0.997));
			vec3 raw_n = texture(van_gogh_tex, uv_n).rgb;
			next_col = grade_mobile_sky_sample(pano_n, raw_n, flow_n, style_motion_mode, style_target_tint, t, progress, surge);

			float sky_prog = clamp(progress * 2.4, 0.0, 1.0);
			if (sky_prog < 0.995) {
				float n_brush = 0.5 + 0.35 * sin(pano_n.x * 24.0 - t * 0.6) * cos(pano_n.y * 16.0 + t * 0.5);
				float reveal = (1.0 - clamp(uv.y / max(sky_horizon_y, 0.01), 0.0, 1.0)) * 0.42 + flow_n.b * 0.24 + n_brush * 0.38;
				float thresh = mix(1.18, -0.22, sky_prog);
				paint_mask = smoothstep(thresh - 0.16, thresh + 0.14, reveal) * smoothstep(0.0, 0.03, progress);
			}
		}
		if ((sky_sample_mode == 1 || wave_blend) && target_mask < 0.998) {
			vec2 pano_p = compute_mobile_sky_pano_uv(sample_vg_uv, style_prev_motion_mode);
			vec3 flow_p = texture(prev_style_sky_flow, pano_p).rgb;
			vec2 dir_p = flow_p.rg * 2.0 - 1.0;
			float osc_p = sin(t * (1.2 + 0.5 * surge) * max(style_prev_flow_speed, 0.0) + pano_p.x * 12.0 + pano_p.y * 9.0);
			float amp_p = (style_prev_motion_mode < 0.5 ? (0.006 + 0.004 * surge) : 0.001) * (0.4 + 0.6 * flow_p.b);
			vec2 uv_p = clamp(pano_p - dir_p * vec2(0.46875, 1.0) * (osc_p * amp_p), vec2(0.003), vec2(0.997));
			vec3 raw_p = texture(prev_style_sky_tex, uv_p).rgb;
			prev_col = grade_mobile_sky_sample(pano_p, raw_p, flow_p, style_prev_motion_mode, style_prev_tint, t, progress, surge);
		}

		vg_col = (target_mask >= 0.998)
			? next_col
			: ((target_mask <= 0.002) ? prev_col : mix(prev_col, next_col, target_mask));

		if (wave_blend && wave_env > 0.002) {
			vec3 sh = max(vec3(1.0) - vg_col * 0.62, vec3(0.16));
			if (use_realism_wave) {
				float rim_u = sd / 0.010;
				vg_col = mix(vg_col, vec3(0.92, 0.96, 0.99), exp(-(rim_u * rim_u)) * wave_env * 0.78);
			} else {
				float crest = exp(-(sd * sd) * 90.0) * wave_env;
				float wake = exp(-(sd * sd) * 16.0) * (1.0 - smoothstep(-0.02, 0.06, sd)) * wave_env;
				vg_col += (style_wave_crest_color * crest * 0.56 + style_wave_glow_color * wake * 0.24) * sh;
			}
			vg_col = clamp(vg_col, vec3(0.0), vec3(1.0));
		}

		vg_blend = clamp(paint_mask * van_gogh_active, 0.0, 1.0);
	}

	if (vg_blend >= 0.998) {
		COLOR = vec4(vg_col, 1.0);
	} else {
		vec2 sky_uv = vec2(uv.x + scroll_x * parallax_factor, clamp(uv.y / max(sky_horizon_y, 0.01), 0.0, 1.0));
		vec2 body_uv = vec2(uv.x, sky_uv.y);
		vec2 sky_aspect = vec2(2.133333 / max(sky_horizon_y, 0.01), 1.0);

		float w_sum = max(mood_day + mood_dusk + mood_night, 0.0001);
		float wd = mood_day / w_sum;
		float wk = mood_dusk / w_sum;
		float wn = mood_night / w_sum;

		vec2 eff_sun_pos = mix(vec2(0.16, 0.22), sun_sky_pos, celestial_cycle_active);
		vec2 eff_dusk_sun_pos = mix(vec2(0.20, 0.66), sun_sky_pos, celestial_cycle_active);
		vec2 eff_moon_pos = mix(vec2(0.16, 0.24), moon_sky_pos, celestial_cycle_active);
		if (solar_eclipse_active > 0.01) {
			eff_sun_pos = mix(eff_sun_pos, eclipse_sun_pos, solar_eclipse_active);
			eff_dusk_sun_pos = mix(eff_dusk_sun_pos, eclipse_sun_pos, solar_eclipse_active);
		}

		float blue_hour = celestial_cycle_active * smoothstep(0.05, 0.65, moon_visibility);

		vec3 col = vec3(0.0);
		if (wd > 0.001) {
			col += render_day_sky(sky_uv, eff_sun_pos, sky_aspect, t) * wd;
		}
		if (wk > 0.001) {
			col += render_dusk_sky(sky_uv, eff_dusk_sun_pos, sky_aspect, t, dawn_cool_bias * celestial_cycle_active, blue_hour) * wk;
		}
		if (wn > 0.001) {
			col += render_night_sky(sky_uv, eff_moon_pos, sky_aspect, t) * wn;
		}

		if (celestial_cycle_active > 0.01) {
			if (sun_visibility > 0.01) {
				vec2 sd = (body_uv - sun_sky_pos) * sky_aspect;
				float sr = length(sd);
				float horizon_warmth = smoothstep(0.32, 0.92, sun_sky_pos.y);
				vec3 halo_col = mix(vec3(1.00, 0.92, 0.74), vec3(1.00, 0.58, 0.26), horizon_warmth);
				col += halo_col * (exp(-sr * 6.8) * 0.40 + exp(-sr * 2.1) * 0.19) * max(vec3(1.0) - col * 0.42, vec3(0.25)) * sun_visibility * celestial_cycle_active;
				if (sr < 0.13) {
					float sun_disc = 1.0 - smoothstep(0.088, 0.118, sr);
					vec3 disc_col = mix(vec3(1.00, 0.99, 0.90), vec3(1.00, 0.84, 0.48), horizon_warmth);
					col = mix(col, disc_col, sun_disc * sun_visibility * celestial_cycle_active * 0.96);
				}
			}
			if (moon_visibility > 0.01) {
				vec2 md = (body_uv - moon_sky_pos) * sky_aspect;
				float mr = length(md);
				col += vec3(0.54, 0.74, 1.00) * (exp(-mr * 4.8) * 0.42 + exp(-mr * 1.65) * 0.20) * moon_visibility * celestial_cycle_active;
				if (mr < 0.108) {
					float moon_disc = 1.0 - smoothstep(0.078, 0.096, mr);
					col = mix(col, vec3(0.90, 0.93, 0.97), moon_disc * moon_visibility * celestial_cycle_active * 0.96);
				}
			}
		}

		if (solar_eclipse_active > 0.01) {
			float ep = clamp(solar_eclipse_progress, 0.0, 1.0);
			vec2 sd = (body_uv - eclipse_sun_pos) * sky_aspect;
			float sr = length(sd);
			float sun_disc = 1.0 - smoothstep(0.138, 0.148, sr);
			float mr = length(sd - vec2((1.0 - ep) * 0.29, (1.0 - ep) * -0.05));
			float occ = 1.0 - smoothstep(0.118, 0.142, mr);
			float crimson_shift = smoothstep(0.25, 0.85, ep);
			float totality = smoothstep(0.84, 1.0, ep);
			vec3 disc_col = mix(vec3(1.00, 0.96, 0.80), vec3(0.96, 0.30, 0.14), crimson_shift);
			vec3 glow_col = mix(vec3(1.00, 0.90, 0.62), vec3(0.94, 0.34, 0.16), crimson_shift);
			col += glow_col * (exp(-sr * 5.2) * 0.44 + exp(-sr * 1.9) * 0.20) * (1.0 - totality * 0.68) * solar_eclipse_active;
			col = mix(col, mix(vec3(0.055, 0.032, 0.068), vec3(0.012, 0.010, 0.024), totality), sun_disc * occ * solar_eclipse_active * 0.98);
			col = mix(col, disc_col, sun_disc * (1.0 - occ) * solar_eclipse_active * 0.98);
			if (totality > 0.005) {
				float ang_e = (sr > 0.0001) ? atan(sd.y, sd.x) : 0.0;
				float ray_w = 0.5 + 0.5 * sin(ang_e * 6.0 + t * 0.85);
				float rays = (ray_w * ray_w) * exp(-max(sr - 0.142, 0.0) * 6.8) * smoothstep(0.118, 0.148, sr);
				col += (vec3(1.00, 0.82, 0.34) * exp(-abs(sr - 0.144) * 34.0) * 1.25 + vec3(1.00, 0.54, 0.16) * rays * 0.62) * totality * solar_eclipse_active;
				col = mix(col, vec3(0.012, 0.010, 0.024), (1.0 - smoothstep(0.124, 0.138, sr)) * totality * solar_eclipse_active);
			}
		}

		if (vg_blend > 0.001) {
			col = mix(col, vg_col, vg_blend);
		}
		COLOR = vec4(clamp(col, vec3(0.0), vec3(1.0)), 1.0);
	}
}
