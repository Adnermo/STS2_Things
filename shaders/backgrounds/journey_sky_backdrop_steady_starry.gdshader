shader_type canvas_item;
render_mode unshaded;

// Lightweight steady-state World 0 (Van Gogh Starry Night) sky shader.
// Keeps the exact uniform contract of journey_sky_backdrop.gdshader + Act 3 Day/Dusk/Night &
// Sun/Moon/Eclipse procedural sky fallback for progressive reveal (0%..100%) and Act IV sunrise fadeout,
// while stripping Worlds 1..7 and radial wave SDFs completely!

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

float safe_atan(float y, float x) {
	return (max(abs(x), abs(y)) > 0.0001) ? atan(y, x) : 0.0;
}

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

float fbm3(vec2 p) {
	float v = 0.0;
	float amp = 0.54;
	const mat2 rot = mat2(vec2(0.80, -0.60), vec2(0.60, 0.80));
	for (int i = 0; i < 3; i++) {
		v += amp * value_noise(p);
		p = rot * p * 2.04 + vec2(13.7, 7.3);
		amp *= 0.5;
	}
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
	float core = (1.0 - smoothstep(0.0, size, d));
	float halo = exp(-d * 18.0) * 0.34;
	float twinkle = 0.66 + 0.34 * sin(t * mix(1.4, 3.2, rnd.y) + rnd.x * 6.28318);
	vec3 col = mix(vec3(0.72, 0.86, 1.00), vec3(1.00, 0.94, 0.80), fract(rnd.x * 9.7));
	return col * (core * 1.15 + halo) * twinkle;
}

vec3 star_layer_2x2(vec2 uv, float aspect_x, float scale, float t, float drift_speed, float density_thresh, float sparkle_boost) {
	vec2 p = uv * vec2(scale * aspect_x, scale);
	p.x += t * drift_speed;
	p.y += t * drift_speed * 0.09;
	vec2 cell = floor(p);
	vec2 f = fract(p) - 0.5;

	float sx = f.x >= 0.0 ? 1.0 : -1.0;
	float sy = f.y >= 0.0 ? 1.0 : -1.0;

	vec3 acc = vec3(0.0);
	for (int iy = 0; iy < 2; iy++) {
		float dy = iy == 0 ? 0.0 : sy;
		for (int ix = 0; ix < 2; ix++) {
			float dx = ix == 0 ? 0.0 : sx;
			vec2 nb = cell + vec2(dx, dy);
			float presence = hash21(nb + vec2(71.3, 19.7));
			if (presence <= density_thresh) {
				continue;
			}
			vec2 rnd = hash22(nb);
			vec2 star_pos = vec2(dx, dy) + (rnd - 0.5) * 0.62;
			vec2 diff = f - star_pos;
			float d2 = dot(diff, diff);
			if (d2 > 0.22) {
				continue;
			}
			float d = sqrt(d2);
			float mag = smoothstep(density_thresh, 0.996, presence);
			float size = mix(0.048, 0.112, mag);
			float core = (1.0 - smoothstep(0.0, size, d));
			float halo = exp(-d * 13.5) * (0.28 + 0.32 * mag);

			float flare = 0.0;
			if (sparkle_boost > 0.01 && mag > 0.32) {
				float cross_h = exp(-abs(diff.y) * 52.0) * exp(-abs(diff.x) * 9.5);
				float cross_v = exp(-abs(diff.x) * 52.0) * exp(-abs(diff.y) * 9.5);
				vec2 diag = vec2(diff.x + diff.y, diff.x - diff.y) * 0.7071;
				float diag_glint = (exp(-abs(diag.y) * 62.0) * exp(-abs(diag.x) * 16.0)
				                  + exp(-abs(diag.x) * 62.0) * exp(-abs(diag.y) * 16.0)) * 0.36;
				flare = (cross_h + cross_v + diag_glint) * sparkle_boost * smoothstep(0.32, 0.98, mag);
			}

			float phase = rnd.x * 6.28318 + rnd.y * 17.0;
			float speed = mix(1.5, 3.6, rnd.y);
			float twinkle = 0.64 + 0.36 * sin(t * speed + phase);

			float temp = fract(rnd.x * 11.3);
			vec3 col = temp < 0.45
				? mix(vec3(0.68, 0.85, 1.00), vec3(0.92, 0.96, 1.00), temp / 0.45)
				: mix(vec3(0.98, 0.96, 0.90), vec3(1.00, 0.86, 0.64), (temp - 0.45) / 0.55);

			acc += col * (core * 1.38 + halo + flare) * twinkle;
		}
	}
	return acc;
}

vec3 render_day_sky(vec2 sky_uv, vec2 sun_p, vec2 sky_aspect, float t) {
	vec3 zenith = vec3(0.15, 0.40, 0.76);
	vec3 upper_mid = vec3(0.32, 0.61, 0.87);
	vec3 lower_mid = vec3(0.58, 0.78, 0.90);
	vec3 horizon = vec3(0.84, 0.89, 0.86);

	float h = clamp(sky_uv.y, 0.0, 1.0);
	vec3 col = mix(zenith, upper_mid, smoothstep(0.0, 0.42, h));
	col = mix(col, lower_mid, smoothstep(0.34, 0.76, h));
	col = mix(col, horizon, smoothstep(0.68, 1.0, h));

	float sun_dist = length((sky_uv - sun_p) * sky_aspect);
	col += vec3(1.00, 0.93, 0.76) * exp(-sun_dist * 1.45) * 0.14;
	col += vec3(0.94, 0.96, 1.00) * exp(-sun_dist * 0.55) * 0.06;

	if (h < 0.74) {
		vec2 c1_uv = vec2(sky_uv.x * 5.2 - t * 0.022, sky_uv.y * 4.4 + 0.3);
		float c1 = fbm3(c1_uv + vec2(value_noise(c1_uv * 0.65 + t * 0.008) * 0.42, 0.0));
		float wisp1 = smoothstep(0.46, 0.76, c1) * smoothstep(0.03, 0.22, h) * (1.0 - smoothstep(0.52, 0.74, h));
		col = mix(col, vec3(0.93, 0.96, 0.98), wisp1 * 0.42);
	}

	vec2 c2_uv = vec2(sky_uv.x * 4.2 - t * 0.040 + 4.1, sky_uv.y * 2.8);
	float c2 = fbm3(c2_uv);
	float cloud_body = smoothstep(0.45, 0.70, c2) * smoothstep(0.16, 0.44, h) * (1.0 - smoothstep(0.84, 1.0, h));
	if (cloud_body > 0.004) {
		vec2 sun_v = (sun_p - sky_uv) * sky_aspect;
		float sun_v_len2 = dot(sun_v, sun_v);
		vec2 to_sun = sun_v_len2 > 1e-8 ? sun_v * inversesqrt(sun_v_len2) : vec2(-0.5, -0.5);
		float c2_lit_sample = fbm3(c2_uv + to_sun * vec2(0.10, 0.07));
		float cloud_lit = smoothstep(-0.07, 0.10, c2_lit_sample - c2 + 0.038);
		float silver_rim = smoothstep(0.42, 0.68, c2) * exp(-sun_dist * 1.1) * 0.40;
		vec3 cloud_shadow = vec3(0.54, 0.70, 0.86);
		vec3 cloud_bright = vec3(0.98, 0.97, 0.92);
		vec3 cloud_col = mix(cloud_shadow, cloud_bright, cloud_lit) + vec3(0.06, 0.05, 0.02) * silver_rim;
		col = mix(col, cloud_col, cloud_body * 0.85);
	}

	col = mix(col, vec3(0.91, 0.90, 0.83), smoothstep(0.80, 1.0, h) * 0.30);
	return clamp(col, vec3(0.0), vec3(0.95));
}

vec3 render_dusk_sky(vec2 sky_uv, vec2 sun_p, vec2 sky_aspect, float t, float dawn_k, float blue_hour) {
	vec3 sunset_zenith = vec3(0.11, 0.10, 0.27);
	vec3 sunset_upper  = vec3(0.43, 0.19, 0.39);
	vec3 sunset_lower  = vec3(0.86, 0.37, 0.27);
	vec3 sunset_horiz  = vec3(1.00, 0.74, 0.38);

	vec3 dawn_zenith   = vec3(0.16, 0.24, 0.48);
	vec3 dawn_upper    = vec3(0.46, 0.42, 0.64);
	vec3 dawn_lower    = vec3(0.88, 0.60, 0.56);
	vec3 dawn_horiz    = vec3(0.99, 0.85, 0.62);

	vec3 bh_zenith     = vec3(0.05, 0.07, 0.20);
	vec3 bh_upper      = vec3(0.18, 0.18, 0.40);
	vec3 bh_lower      = vec3(0.42, 0.28, 0.48);
	vec3 bh_horiz      = vec3(0.68, 0.46, 0.52);

	vec3 zenith    = mix(mix(sunset_zenith, dawn_zenith, dawn_k), bh_zenith, blue_hour * 0.72);
	vec3 upper_mid = mix(mix(sunset_upper,  dawn_upper,  dawn_k), bh_upper,  blue_hour * 0.72);
	vec3 lower_mid = mix(mix(sunset_lower,  dawn_lower,  dawn_k), bh_lower,  blue_hour * 0.70);
	vec3 horizon   = mix(mix(sunset_horiz,  dawn_horiz,  dawn_k), bh_horiz,  blue_hour * 0.65);

	float h = clamp(sky_uv.y, 0.0, 1.0);
	vec3 col = mix(zenith, upper_mid, smoothstep(0.0, 0.35, h));
	col = mix(col, lower_mid, smoothstep(0.28, 0.70, h));
	col = mix(col, horizon, smoothstep(0.62, 1.0, h));

	float sdist = length((sky_uv - sun_p) * sky_aspect);
	vec3 glow_tint = mix(vec3(1.00, 0.68, 0.32), vec3(1.00, 0.80, 0.58), dawn_k);
	float sun_glow = exp(-sdist * 1.15) * 0.34 + exp(-sdist * 0.45) * 0.14;
	col += glow_tint * sun_glow * (1.0 - blue_hour * 0.78);

	if (h < 0.86) {
		vec2 h_uv = vec2(sky_uv.x * 5.6 - t * 0.030 + 1.7, sky_uv.y * 4.8);
		float high_n = fbm3(h_uv);
		float high_band = smoothstep(0.46, 0.75, high_n) * smoothstep(0.04, 0.24, h) * (1.0 - smoothstep(0.58, 0.86, h));
		vec3 wisp_col = mix(mix(vec3(0.95, 0.50, 0.44), vec3(0.97, 0.74, 0.68), dawn_k), vec3(0.54, 0.44, 0.68), blue_hour * 0.75);
		col = mix(col, wisp_col, high_band * 0.44);
	}

	vec2 m_uv = vec2(sky_uv.x * 4.2 - t * 0.062 + 7.2, sky_uv.y * 2.9);
	float m_n = fbm3(m_uv + vec2(value_noise(m_uv * 0.7 + vec2(-t * 0.020, 0.0)) * 0.32, 0.0));
	float m_mask = smoothstep(0.44, 0.69, m_n) * smoothstep(0.16, 0.42, h) * (1.0 - smoothstep(0.84, 1.0, h));
	if (m_mask > 0.005) {
		float m_below = fbm3(m_uv + vec2(0.02, 0.075));
		float rim = smoothstep(0.38, 0.62, m_n) * smoothstep(0.0, 0.15, m_n - m_below + 0.055);
		vec3 cloud_dark = mix(mix(vec3(0.20, 0.12, 0.26), vec3(0.32, 0.30, 0.48), dawn_k), vec3(0.14, 0.14, 0.30), blue_hour * 0.75);
		vec3 cloud_mid  = mix(mix(vec3(0.58, 0.24, 0.32), vec3(0.74, 0.48, 0.54), dawn_k), vec3(0.32, 0.26, 0.46), blue_hour * 0.75);
		vec3 cloud_rim  = mix(mix(vec3(1.00, 0.68, 0.30), vec3(1.00, 0.84, 0.56), dawn_k), vec3(0.72, 0.56, 0.76), blue_hour * 0.68);
		vec3 cloud_col  = mix(cloud_dark, cloud_mid, smoothstep(0.34, 0.84, h));
		cloud_col = mix(cloud_col, cloud_rim, clamp(rim * 1.12, 0.0, 1.0));
		col = mix(col, cloud_col, m_mask * 0.82);
	}

	if (h > 0.56) {
		vec2 l_uv = vec2(sky_uv.x * 5.8 - t * 0.095 + 12.4, sky_uv.y * 5.2);
		float l_n = fbm3(l_uv);
		float l_mask = smoothstep(0.52, 0.76, l_n) * smoothstep(0.58, 0.80, h) * (1.0 - smoothstep(0.92, 1.0, h));
		vec3 low_col = mix(mix(vec3(0.32, 0.17, 0.28), vec3(0.56, 0.42, 0.50), dawn_k), vec3(0.20, 0.18, 0.34), blue_hour * 0.75);
		col = mix(col, low_col, l_mask * 0.46);
		col += glow_tint * l_mask * 0.14 * (1.0 - blue_hour * 0.7);
	}

	return clamp(col, vec3(0.0), vec3(0.98));
}

vec3 render_night_sky(vec2 sky_uv, vec2 moon_p, vec2 sky_aspect, float t) {
	vec3 zenith  = vec3(0.012, 0.022, 0.072);
	vec3 mid_sky = vec3(0.032, 0.058, 0.158);
	vec3 horizon = vec3(0.082, 0.136, 0.270);

	float h = clamp(sky_uv.y, 0.0, 1.0);
	vec3 col = mix(zenith, mid_sky, smoothstep(0.0, 0.56, h));
	col = mix(col, horizon, smoothstep(0.48, 1.0, h));

	float mdist = length((sky_uv - moon_p) * sky_aspect);
	col += vec3(0.34, 0.54, 0.90) * exp(-mdist * 1.45) * 0.22;

	vec2 mw_uv = sky_uv + vec2(-t * 0.016, 0.0);
	float band_coord = (mw_uv.y - 0.42) + sin(mw_uv.x * TAU * 0.5 + 0.4) * 0.17;
	float mw_band = exp(-band_coord * band_coord * 13.5);
	if (mw_band > 0.02 && h < 0.94) {
		float mw_cloud = fbm3(vec2(mw_uv.x * 6.4, mw_uv.y * 4.0 + 2.3));
		float mw_detail = value_noise(vec2(mw_uv.x * 13.0 + 1.2, mw_uv.y * 7.5));
		float rift_off = band_coord + (mw_cloud - 0.5) * 0.14;
		float dark_rift = exp(-rift_off * rift_off * 95.0) * 0.42;
		float mw_str = mw_band * smoothstep(0.28, 0.74, mw_cloud) * (0.50 + 0.50 * mw_detail) * (1.0 - dark_rift);
		vec3 outer_neb = vec3(0.18, 0.36, 0.68);
		vec3 mid_neb   = vec3(0.46, 0.64, 0.94);
		vec3 core_warm = vec3(0.86, 0.84, 0.78);
		vec3 mw_col = mix(outer_neb, mid_neb, mw_detail);
		mw_col = mix(mw_col, core_warm, smoothstep(0.55, 0.88, mw_cloud) * mw_band * 0.35);
		col += mw_col * mw_str * 0.48 * (1.0 - smoothstep(0.76, 1.0, h));
	}

	float horizon_fade = 1.0 - smoothstep(0.82, 1.0, h) * 0.68;
	vec3 stars = vec3(0.0);
	stars += star_dust_layer(sky_uv, sky_aspect.x, 14.5, t, 0.16, 0.68) * 0.78;
	stars += star_layer_2x2(sky_uv + vec2(0.37, 0.19), sky_aspect.x, 8.2, t, 0.24, 0.82, 0.32) * 1.05;
	stars += star_layer_2x2(sky_uv + vec2(0.71, 0.53), sky_aspect.x, 4.8, t, 0.34, 0.86, 0.82) * 1.28;
	col += stars * horizon_fade;

	float cycle = floor(t / 5.2);
	float local_t = fract(t / 5.2);
	float meteor_life = smoothstep(0.10, 0.16, local_t) * (1.0 - smoothstep(0.30, 0.40, local_t));
	if (meteor_life > 0.001 && h < 0.66) {
		float prog = clamp((local_t - 0.10) / 0.30, 0.0, 1.0);
		vec2 start_p = vec2(0.12 + hash21(vec2(cycle, 3.1)) * 0.56, 0.10 + hash21(vec2(cycle, 7.9)) * 0.28);
		vec2 dir_iso = normalize(vec2(0.88, 0.38));
		vec2 head = start_p + (dir_iso / sky_aspect) * prog * 1.45;
		vec2 rel_iso = (sky_uv - head) * sky_aspect;
		if (dot(rel_iso, rel_iso) < 0.36) {
			float along = dot(rel_iso, -dir_iso);
			float perp = abs(dot(rel_iso, vec2(-dir_iso.y, dir_iso.x)));
			float tail = (1.0 - smoothstep(0.0, 0.46, along)) * step(0.0, along);
			float streak = exp(-perp * 82.0) * tail * meteor_life;
			float tip = exp(-length(rel_iso) * 32.0) * meteor_life;
			vec3 m_col = mix(vec3(0.76, 0.90, 1.00), vec3(1.00, 0.98, 0.92), (1.0 - smoothstep(0.0, 0.28, along)));
			col += m_col * (streak * 1.20 + tip * 1.50) * horizon_fade;
		}
	}

	if (h > 0.56) {
		vec2 nm_uv = vec2(sky_uv.x * 4.8 - t * 0.028 + 3.0, sky_uv.y * 4.2);
		float nm = smoothstep(0.52, 0.82, fbm3(nm_uv)) * smoothstep(0.58, 0.94, h);
		col = mix(col, vec3(0.15, 0.24, 0.44), nm * 0.30);
	}

	return clamp(col, vec3(0.0), vec3(1.0));
}

vec3 grade_painted_sky_pair(
	vec2 pano_uv,
	vec3 c0,
	vec3 c1,
	float w0,
	float coh,
	vec3 style_tint,
	float t,
	float progress,
	float surge
) {
	vec3 col = mix(c1, c0, w0) * style_tint;

	float l0 = dot(c0, vec3(0.299, 0.587, 0.114));
	float l1 = dot(c1, vec3(0.299, 0.587, 0.114));
	float ridge = clamp((l0 - l1) * 2.6, -0.28, 0.28) * coh;

	float warm_star = clamp((col.r * 0.56 + col.g * 0.44) - col.b * 0.62, 0.0, 1.0);
	float blue_rich = clamp(col.b - max(col.r, col.g) * 0.70, 0.0, 1.0);
	float twinkle = 0.88 + 0.13 * sin(t * 2.0 + pano_uv.x * 19.0 + pano_uv.y * 12.0)
	                     + 0.07 * cos(t * 3.3 - pano_uv.x * 29.0);

	float hero_ring = 0.0;
	vec2 m3 = (pano_uv - vec2(0.643, 0.158)) * vec2(2.133333, 1.0);
	float r3 = length(m3);
	hero_ring += exp(-r3 * 7.5) * (0.55 + 0.45 * sin(r3 * 46.0 - t * 2.2));
	vec2 s2 = (pano_uv - vec2(0.417, 0.121)) * vec2(2.133333, 1.0);
	float r2 = length(s2);
	hero_ring += exp(-r2 * 9.0) * (0.55 + 0.45 * sin(r2 * 48.0 - t * 2.6 + 1.4));
	vec2 m4 = (pano_uv - vec2(0.908, 0.129)) * vec2(2.133333, 1.0);
	float r4 = length(m4);
	hero_ring += exp(-r4 * 8.5) * (0.55 + 0.45 * sin(r4 * 44.0 - t * 2.0 + 2.8));
	vec2 s1 = (pano_uv - vec2(0.187, 0.412)) * vec2(2.133333, 1.0);
	float r1 = length(s1);
	hero_ring += exp(-r1 * 10.5) * (0.55 + 0.45 * sin(r1 * 50.0 - t * 2.9 + 4.1));

	vec3 shoulder = max(vec3(1.0) - col * 0.74, vec3(0.08));
	col += vec3(0.26, 0.19, 0.04) * warm_star * shoulder * (0.30 + 0.36 * progress + 0.56 * surge) * twinkle;
	col += vec3(0.32, 0.25, 0.07) * warm_star * shoulder * min(hero_ring, 1.25) * (0.24 + 0.30 * surge);
	col += vec3(0.02, 0.07, 0.18) * blue_rich * shoulder * (0.24 + 0.34 * progress);

	float ridge_band = smoothstep(0.35, 0.44, pano_uv.y) * (1.0 - smoothstep(0.455, 0.485, pano_uv.y));
	float ridge_wave = 0.55 + 0.45 * sin(pano_uv.x * 14.0 - t * 0.95) * cos(pano_uv.x * 23.0 + t * 0.62);
	col += vec3(0.06, 0.16, 0.17) * shoulder * ridge_band * ridge_wave * (0.24 + 0.18 * progress);

	vec3 ridge_tint = mix(vec3(0.45, 0.76, 1.00), vec3(1.00, 0.88, 0.48), clamp(warm_star * 2.2, 0.0, 1.0)) * style_tint;
	col += ridge_tint * ridge * (0.14 + 0.10 * surge);

	float final_luma = dot(col, vec3(0.299, 0.587, 0.114));
	col = mix(vec3(final_luma), col, 1.06 + 0.06 * progress);

	return clamp(col, vec3(0.0), vec3(1.0));
}

vec3 sample_starry_sky_steady(vec2 uv, float t, float progress, float surge, out float paint_mask) {
	vec2 pano_uv = vec2(
		mix(0.055, 0.945, fract(uv.x + 0.032)),
		clamp(uv.y * 1.16 + 0.012, 0.004, 0.475)
	);

	vec3 flow_sample = texture(van_gogh_flow, pano_uv).rgb;
	vec2 flow_dir = (flow_sample.rg * 2.0 - 1.0);
	float coh = flow_sample.b;

	float phase_jitter = value_noise(pano_uv * vec2(12.0, 7.0)) * 0.42;
	float speed = (0.22 + 0.16 * progress + 0.38 * surge) * style_flow_speed;
	float ph = t * speed + phase_jitter;
	float p0 = fract(ph);
	float p1 = fract(ph + 0.5);
	float w0 = 1.0 - abs(2.0 * p0 - 1.0);

	vec2 aspect_inv = vec2(0.46875, 1.0);
	float amp = (0.0125 + 0.0095 * progress + 0.015 * surge) * (0.42 + 0.72 * coh);
	vec2 uv0 = clamp(pano_uv - flow_dir * aspect_inv * (p0 - 0.5) * amp, vec2(0.045, 0.003), vec2(0.955, 0.485));
	vec2 uv1 = clamp(pano_uv - flow_dir * aspect_inv * (p1 - 0.5) * amp, vec2(0.045, 0.003), vec2(0.955, 0.485));

	vec3 c0 = texture(van_gogh_tex, uv0).rgb;
	vec3 c1 = texture(van_gogh_tex, uv1).rgb;
	vec3 col = grade_painted_sky_pair(pano_uv, c0, c1, w0, coh, style_target_tint, t, progress, surge);

	float sky_blue = clamp(col.b - max(col.r, col.g) * 0.68, 0.0, 1.0);
	float vortex_ripple = sin(dot(pano_uv * vec2(28.0, 16.0), flow_dir) - t * 2.4 * style_flow_speed);
	vec3 sky_sh = max(vec3(1.0) - col * 0.74, vec3(0.08));
	col = clamp(col + vec3(0.04, 0.10, 0.18) * sky_blue * coh * vortex_ripple * sky_sh * (0.22 + 0.16 * surge), vec3(0.0), vec3(1.0));

	float sky_prog = clamp(progress * 2.4, 0.0, 1.0);
	if (sky_prog >= 0.995) {
		paint_mask = 1.0;
	} else {
		float n_brush = fbm3(pano_uv * vec2(9.0, 5.5) - flow_dir * t * 0.12);
		float reveal = (1.0 - clamp(uv.y / max(sky_horizon_y, 0.01), 0.0, 1.0)) * 0.42 + coh * 0.24 + n_brush * 0.38;
		float thresh = mix(1.18, -0.22, sky_prog);
		paint_mask = smoothstep(thresh - 0.16, thresh + 0.14, reveal) * smoothstep(0.0, 0.03, progress);
	}

	return col;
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
	bool vg_ready = (van_gogh_active > 0.005 && van_gogh_progress > 0.002 && van_gogh_has_tex > 0.5);

	float vg_blend = 0.0;
	vec3 vg_col = vec3(0.0);
	if (vg_ready) {
		vec2 vg_uv = vec2(uv.x + scroll_x * parallax_factor, uv.y);
		float vg_mask = 0.0;
		vg_col = sample_starry_sky_steady(
			vg_uv, t, clamp(van_gogh_progress, 0.0, 1.0), clamp(van_gogh_surge, 0.0, 1.0), vg_mask
		);
		vg_blend = clamp(vg_mask * van_gogh_active, 0.0, 1.0);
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
				float sun_inner_corona = exp(-sr * 6.8) * 0.40;
				float sun_outer_glow = exp(-sr * 2.1) * 0.19;
				float sun_ring = exp(-abs(sr - 0.155) * 26.0) * 0.10 * (1.0 - horizon_warmth * 0.35);
				vec3 disc_core = mix(vec3(1.00, 0.99, 0.90), vec3(1.00, 0.84, 0.48), horizon_warmth);
				vec3 disc_limb = mix(vec3(1.00, 0.93, 0.72), vec3(1.00, 0.62, 0.28), horizon_warmth);
				vec3 halo_col  = mix(vec3(1.00, 0.92, 0.74), vec3(1.00, 0.58, 0.26), horizon_warmth);

				vec3 shoulder = max(vec3(1.0) - col * 0.42, vec3(0.25));
				col += halo_col * (sun_inner_corona + sun_outer_glow + sun_ring) * shoulder * sun_visibility * celestial_cycle_active;
				if (sr < 0.13) {
					float sun_disc = (1.0 - smoothstep(0.088, 0.118, sr));
					float limb_t = smoothstep(0.025, 0.105, sr);
					vec3 disc_col = mix(disc_core, disc_limb, limb_t * 0.65);
					col = mix(col, disc_col, sun_disc * sun_visibility * celestial_cycle_active * 0.96);
				}
			}

			if (moon_visibility > 0.01) {
				vec2 md = (body_uv - moon_sky_pos) * sky_aspect;
				float mr = length(md);
				float moon_halo = exp(-mr * 4.8) * 0.42 + exp(-mr * 1.65) * 0.20;
				float moon_ring = exp(-abs(mr - 0.165) * 24.0) * 0.085;
				col += vec3(0.54, 0.74, 1.00) * (moon_halo + moon_ring) * moon_visibility * celestial_cycle_active;

				if (mr < 0.108) {
					float moon_disc = (1.0 - smoothstep(0.078, 0.096, mr));
					float maria_large = fbm3(md * 14.5 + vec2(3.1, 1.7));
					float maria_fine = value_noise(md * 32.0 + vec2(8.4, 2.9));
					float maria_mask = smoothstep(0.34, 0.66, maria_large * 0.78 + maria_fine * 0.22);
					float sphere_lit = clamp(0.62 - md.x * 2.4 - md.y * 1.8, 0.28, 1.0);
					float rim_glow = smoothstep(0.052, 0.084, mr) * 0.24;
					vec3 maria_col = vec3(0.60, 0.70, 0.86);
					vec3 highland_col = vec3(0.95, 0.96, 0.98);
					vec3 moon_face = mix(maria_col, highland_col, 0.34 + 0.66 * maria_mask) * (0.76 + 0.24 * sphere_lit);
					moon_face += vec3(0.14, 0.16, 0.20) * rim_glow;
					col = mix(col, clamp(moon_face, vec3(0.0), vec3(0.99)), moon_disc * moon_visibility * celestial_cycle_active * 0.96);
				}
			}
		}

		if (solar_eclipse_active > 0.01) {
			float ep = clamp(solar_eclipse_progress, 0.0, 1.0);
			vec2 sd = (body_uv - eclipse_sun_pos) * sky_aspect;
			float sr = length(sd);

			float sun_disc = (1.0 - smoothstep(0.138, 0.148, sr));
			vec2 occ_off = vec2((1.0 - ep) * 0.29, (1.0 - ep) * -0.05);
			float mr = length(sd - occ_off);
			float occ = (1.0 - smoothstep(0.118, 0.142, mr));
			float lit_crescent = sun_disc * (1.0 - occ);

			float crimson_shift = smoothstep(0.25, 0.85, ep);
			float totality = smoothstep(0.84, 1.0, ep);

			vec3 day_gold = vec3(1.00, 0.96, 0.80);
			vec3 blood_crimson = vec3(0.96, 0.30, 0.14);
			vec3 disc_col = mix(day_gold, blood_crimson, crimson_shift);

			vec3 glow_col = mix(vec3(1.00, 0.90, 0.62), vec3(0.94, 0.34, 0.16), crimson_shift);
			float soft_glow = (exp(-sr * 5.2) * 0.44 + exp(-sr * 1.9) * 0.20) * (1.0 - totality * 0.68);
			col += glow_col * soft_glow * solar_eclipse_active;

			float occ_inside = sun_disc * occ;
			vec3 shadow_core = mix(vec3(0.055, 0.032, 0.068), vec3(0.012, 0.010, 0.024), totality);
			col = mix(col, shadow_core, occ_inside * solar_eclipse_active * 0.98);
			col = mix(col, disc_col, lit_crescent * solar_eclipse_active * 0.98);

			float bite_rim = sun_disc * (1.0 - smoothstep(0.132, 0.155, mr)) * smoothstep(0.112, 0.132, mr);
			col += vec3(1.00, 0.56, 0.18) * bite_rim * (1.0 - totality * 0.6) * smoothstep(0.05, 0.30, ep) * 0.48 * solar_eclipse_active;

			if (totality > 0.005) {
				float ring = exp(-abs(sr - 0.144) * 34.0);
				float ang = safe_atan(sd.y, sd.x);
				float ray_wave = 0.5 + 0.5 * sin(ang * 6.0 + t * 0.85);
				float ray_wave2 = 0.5 + 0.5 * sin(ang * 6.0 - t * 0.45 + 1.2);
				float rays = pow(max(mix(ray_wave, ray_wave2, 0.45), 1e-4), 2.4) * exp(-max(sr - 0.142, 0.0) * 6.8) * smoothstep(0.118, 0.148, sr);
				float outer_corona = exp(-max(sr - 0.144, 0.0) * 4.2) * smoothstep(0.125, 0.150, sr);

				vec3 ring_col = vec3(1.00, 0.82, 0.34);
				vec3 flare_col = vec3(1.00, 0.54, 0.16);
				vec3 corona_acc = ring_col * ring * 1.25
					+ flare_col * rays * 0.62
					+ mix(flare_col, ring_col, 0.35) * outer_corona * 0.44;
				col += corona_acc * totality * solar_eclipse_active;

				float black_core = (1.0 - smoothstep(0.124, 0.138, sr));
				col = mix(col, vec3(0.012, 0.010, 0.024), black_core * totality * solar_eclipse_active);
			}
		}

		if (vg_blend > 0.001) {
			col = mix(col, vg_col, vg_blend);
		}

		COLOR = vec4(clamp(col, vec3(0.0), vec3(1.0)), 1.0);
	}
}
