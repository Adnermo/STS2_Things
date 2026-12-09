shader_type canvas_item;
render_mode unshaded;

// Low-perf Act 3 "Journey" procedural outdoor sky shader for standard (non-Imagination-Beast) encounters.
// 100% uniform-compatible with journey_sky_backdrop_base.gdshader:
//   - Preserves early sky_occluder_mask discard, Day/Dusk/Night cloud layers, Milky Way, stars, shooting meteor,
//     dynamic Sun/Moon discs + lunar maria, and Solar Eclipse + Totality corona
//   - Hoists uniform-only mood/celestial invariants into vertex()
//   - Uses 2-octave fbm2, 1 dust + 1 2x2 hero star layer with algebraic diffraction glints, and pow()-free totality rays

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

varying vec2 v_corridor_uv;
varying vec4 v_mood;     // (wd, wk, wn, dawn_k)
varying vec4 v_timing;   // (t, blue_hour, sky_aspect_x, horizon_inv)
varying vec4 v_sun_dusk; // (eff_sun_pos.xy, eff_dusk_sun_pos.xy)
varying vec2 v_eff_moon; // eff_moon_pos.xy

void vertex() {
	v_corridor_uv = vec2(UV.x, mix(uv_y_range.x, uv_y_range.y, UV.y));

	float w_sum = max(mood_day + mood_dusk + mood_night, 0.0001);
	float wd = mood_day / w_sum;
	float wk = mood_dusk / w_sum;
	float wn = mood_night / w_sum;
	float cel = celestial_cycle_active;
	float horizon_inv = 1.0 / max(sky_horizon_y, 0.01);

	vec2 eff_sun = mix(vec2(0.16, 0.22), sun_sky_pos, cel);
	vec2 eff_dusk_sun = mix(vec2(0.20, 0.66), sun_sky_pos, cel);
	vec2 eff_moon = mix(vec2(0.16, 0.24), moon_sky_pos, cel);
	if (solar_eclipse_active > 0.01) {
		eff_sun = mix(eff_sun, eclipse_sun_pos, solar_eclipse_active);
		eff_dusk_sun = mix(eff_dusk_sun, eclipse_sun_pos, solar_eclipse_active);
	}

	v_mood = vec4(wd, wk, wn, dawn_cool_bias * cel);
	v_timing = vec4(
		(time_sec >= 0.0 ? time_sec : TIME) + time_offset,
		cel * smoothstep(0.05, 0.65, moon_visibility),
		2.133333 * horizon_inv,
		horizon_inv
	);
	v_sun_dusk = vec4(eff_sun, eff_dusk_sun);
	v_eff_moon = eff_moon;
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

float fbm2(vec2 p) {
	const mat2 rot = mat2(vec2(0.80, -0.60), vec2(0.60, 0.80));
	float v = 0.62 * value_noise(p);
	p = rot * p * 2.04 + vec2(13.7, 7.3);
	v += 0.34 * value_noise(p);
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
	float halo_k = 1.0 / (1.0 + 38.0 * d2);
	float halo = halo_k * halo_k * 0.34;
	float twinkle = 0.66 + 0.34 * sin(t * mix(1.4, 3.2, rnd.y) + rnd.x * 6.28318);
	vec3 col = mix(vec3(0.72, 0.86, 1.00), vec3(1.00, 0.94, 0.80), fract(rnd.x * 9.7));
	return col * (core * 1.15 + halo) * twinkle;
}

vec3 star_layer_2x2_fast(vec2 uv, float aspect_x, float scale, float t, float drift_speed, float density_thresh, float sparkle_boost) {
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
			float size = mix(0.048, 0.116, mag);
			float core = 1.0 - smoothstep(0.0, size, d);
			float halo_k = 1.0 / (1.0 + 24.0 * d2);
			float halo = halo_k * halo_k * (0.28 + 0.34 * mag);

			float flare = 0.0;
			if (sparkle_boost > 0.01 && mag > 0.32) {
				float ax = abs(diff.x);
				float ay = abs(diff.y);
				float cross_h = max(1.0 - ay * 18.0, 0.0) * max(1.0 - ax * 3.8, 0.0);
				float cross_v = max(1.0 - ax * 18.0, 0.0) * max(1.0 - ay * 3.8, 0.0);
				flare = (cross_h * cross_h + cross_v * cross_v) * sparkle_boost * smoothstep(0.32, 0.98, mag);
			}

			float phase = rnd.x * 6.28318 + rnd.y * 17.0;
			float speed = mix(1.5, 3.6, rnd.y);
			float twinkle = 0.64 + 0.36 * sin(t * speed + phase);

			float temp = fract(rnd.x * 11.3);
			vec3 col = temp < 0.45
				? mix(vec3(0.68, 0.85, 1.00), vec3(0.92, 0.96, 1.00), temp / 0.45)
				: mix(vec3(0.98, 0.96, 0.90), vec3(1.00, 0.86, 0.64), (temp - 0.45) / 0.55);

			acc += col * (core * 1.42 + halo + flare) * twinkle;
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
		float c1 = fbm2(c1_uv);
		float wisp1 = smoothstep(0.46, 0.76, c1) * smoothstep(0.03, 0.22, h) * (1.0 - smoothstep(0.52, 0.74, h));
		col = mix(col, vec3(0.93, 0.96, 0.98), wisp1 * 0.42);
	}

	vec2 c2_uv = vec2(sky_uv.x * 4.2 - t * 0.040 + 4.1, sky_uv.y * 2.8);
	float c2 = fbm2(c2_uv);
	float cloud_body = smoothstep(0.45, 0.70, c2) * smoothstep(0.16, 0.44, h) * (1.0 - smoothstep(0.84, 1.0, h));
	if (cloud_body > 0.004) {
		vec2 sun_v = (sun_p - sky_uv) * sky_aspect;
		float sun_v_len2 = dot(sun_v, sun_v);
		vec2 to_sun = sun_v_len2 > 1e-8 ? sun_v * inversesqrt(sun_v_len2) : vec2(-0.5, -0.5);
		float c2_lit_sample = fbm2(c2_uv + to_sun * vec2(0.10, 0.07));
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
		float high_n = fbm2(h_uv);
		float high_band = smoothstep(0.46, 0.75, high_n) * smoothstep(0.04, 0.24, h) * (1.0 - smoothstep(0.58, 0.86, h));
		vec3 wisp_col = mix(mix(vec3(0.95, 0.50, 0.44), vec3(0.97, 0.74, 0.68), dawn_k), vec3(0.54, 0.44, 0.68), blue_hour * 0.75);
		col = mix(col, wisp_col, high_band * 0.44);
	}

	vec2 m_uv = vec2(sky_uv.x * 4.2 - t * 0.062 + 7.2, sky_uv.y * 2.9);
	float m_n = fbm2(m_uv);
	float m_mask = smoothstep(0.44, 0.69, m_n) * smoothstep(0.16, 0.42, h) * (1.0 - smoothstep(0.84, 1.0, h));
	if (m_mask > 0.005) {
		float m_below = fbm2(m_uv + vec2(0.02, 0.075));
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
		float l_n = fbm2(l_uv);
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
		float mw_cloud = fbm2(vec2(mw_uv.x * 6.4, mw_uv.y * 4.0 + 2.3));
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
	stars += star_dust_layer(sky_uv, sky_aspect.x, 13.5, t, 0.16, 0.66) * 0.84;
	stars += star_layer_2x2_fast(sky_uv + vec2(0.51, 0.37), sky_aspect.x, 5.6, t, 0.28, 0.78, 0.72) * 1.28;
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
			vec3 m_col = mix(vec3(0.76, 0.90, 1.00), vec3(1.00, 0.98, 0.92), 1.0 - smoothstep(0.0, 0.28, along));
			col += m_col * (streak * 1.20 + tip * 1.50) * horizon_fade;
		}
	}

	if (h > 0.56) {
		vec2 nm_uv = vec2(sky_uv.x * 4.8 - t * 0.028 + 3.0, sky_uv.y * 4.2);
		float nm = smoothstep(0.52, 0.82, fbm2(nm_uv)) * smoothstep(0.58, 0.94, h);
		col = mix(col, vec3(0.15, 0.24, 0.44), nm * 0.30);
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

	float t = v_timing.x;
	float blue_hour = v_timing.y;
	vec2 sky_aspect = vec2(v_timing.z, 1.0);
	float sky_y = clamp(uv.y * v_timing.w, 0.0, 1.0);
	vec2 sky_uv = vec2(uv.x + scroll_x * parallax_factor, sky_y);
	vec2 body_uv = vec2(uv.x, sky_y);

	float wd = v_mood.x;
	float wk = v_mood.y;
	float wn = v_mood.z;
	float dawn_k = v_mood.w;

	vec3 col = vec3(0.0);
	if (wd > 0.001) {
		col += render_day_sky(sky_uv, v_sun_dusk.xy, sky_aspect, t) * wd;
	}
	if (wk > 0.001) {
		col += render_dusk_sky(sky_uv, v_sun_dusk.zw, sky_aspect, t, dawn_k, blue_hour) * wk;
	}
	if (wn > 0.001) {
		col += render_night_sky(sky_uv, v_eff_moon, sky_aspect, t) * wn;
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
				float sun_disc = 1.0 - smoothstep(0.088, 0.118, sr);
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
				float moon_disc = 1.0 - smoothstep(0.078, 0.096, mr);
				float maria_large = fbm2(md * 14.5 + vec2(3.1, 1.7));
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

		float sun_disc = 1.0 - smoothstep(0.138, 0.148, sr);
		vec2 occ_off = vec2((1.0 - ep) * 0.29, (1.0 - ep) * -0.05);
		float mr = length(sd - occ_off);
		float occ = 1.0 - smoothstep(0.118, 0.142, mr);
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
			float ang = (dot(sd, sd) > 1e-8) ? atan(sd.y, sd.x) : 0.0;
			float ray_wave = 0.5 + 0.5 * sin(ang * 6.0 + t * 0.85);
			float ray_wave2 = 0.5 + 0.5 * sin(ang * 6.0 - t * 0.45 + 1.2);
			float rw = clamp(mix(ray_wave, ray_wave2, 0.45), 0.0, 1.0);
			float rw_p = rw * rw * mix(1.0, rw, 0.4);
			float rays = rw_p * exp(-max(sr - 0.142, 0.0) * 6.8) * smoothstep(0.118, 0.148, sr);
			float outer_corona = exp(-max(sr - 0.144, 0.0) * 4.2) * smoothstep(0.125, 0.150, sr);

			vec3 ring_col = vec3(1.00, 0.82, 0.34);
			vec3 flare_col = vec3(1.00, 0.54, 0.16);
			vec3 corona_acc = ring_col * ring * 1.25
				+ flare_col * rays * 0.62
				+ mix(flare_col, ring_col, 0.35) * outer_corona * 0.44;
			col += corona_acc * totality * solar_eclipse_active;

			float black_core = 1.0 - smoothstep(0.124, 0.138, sr);
			col = mix(col, vec3(0.012, 0.010, 0.024), black_core * totality * solar_eclipse_active);
		}
	}

	COLOR = vec4(clamp(col, vec3(0.0), vec3(1.0)), 1.0);
}
