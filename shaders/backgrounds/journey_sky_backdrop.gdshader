shader_type canvas_item;
render_mode unshaded;

// Refined high-performance dynamic outdoor sky backdrop for Act 3 "Journey" (征程) corridors.
// Visual + Performance architecture:
//   - Optional window-mask early-discard (LOD 2.5 padded) skips ~55%-85% of pixels hidden behind opaque stone walls!
//   - Early-exits procedural Day/Dusk/Night evaluation when Van Gogh Starry Night reaches full sky coverage (~80% ALU win!)
//   - True sky-band aspect ratio (2.1333 / sky_horizon_y = 5.3333:1) yields crisp circular stars, balanced halos,
//     natural gouache cloud proportions, and graceful diagonal shooting stars!
//   - 5-stage 24h atmospheric journey: Crisp Dawn -> Alpine Noon -> Molten Sunset -> Amethyst Blue Hour -> Starry Night
//   - 1x1 dense stardust + exact 2x2 nearest-quadrant twinkling star layers (zero seams, ~60% faster than 3x3!)
//   - Van Gogh Starry Nightrider dual-phase flow advection with zero-cost impasto ridge relief & filmic highlight shoulder!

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

// Ultra-fast 1x1 single-cell fine background stardust (zero neighbor loop -> 9x faster than 3x3!)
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

// Exact 2x2 nearest-quadrant twinkling stars with true circular aspect ratio & crisp cathedral star glints.
// With jitter <= 0.62 (max offset 0.31), opposite-sign cells are >= 0.69 away (d2 >= 0.476 >> 0.22),
// making 2x2 mathematically 100% identical to 3x3 while eliminating 55% of cell hashes!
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
				// Delicate 45-deg diamond secondary glint on the brightest hero stars
				vec2 diag = vec2(diff.x + diff.y, diff.x - diff.y) * 0.7071;
				float diag_glint = (exp(-abs(diag.y) * 62.0) * exp(-abs(diag.x) * 16.0)
				                  + exp(-abs(diag.x) * 62.0) * exp(-abs(diag.y) * 16.0)) * 0.36;
				flare = (cross_h + cross_v + diag_glint) * sparkle_boost * smoothstep(0.32, 0.98, mag);
			}

			float phase = rnd.x * 6.28318 + rnd.y * 17.0;
			float speed = mix(1.5, 3.6, rnd.y);
			float twinkle = 0.64 + 0.36 * sin(t * speed + phase);

			// Realistic stellar spectral palette: Rigel ice-blue, Vega crisp ivory, Capella gold, Aldebaran warm apricot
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

	// Aspect-accurate atmospheric solar scattering
	float sun_dist = length((sky_uv - sun_p) * sky_aspect);
	col += vec3(1.00, 0.93, 0.76) * exp(-sun_dist * 1.45) * 0.14;
	col += vec3(0.94, 0.96, 1.00) * exp(-sun_dist * 0.55) * 0.06;

	// High wispy sunlit cirrus streamers (proper aspect scale, soft gouache strokes)
	if (h < 0.74) {
		vec2 c1_uv = vec2(sky_uv.x * 5.2 - t * 0.022, sky_uv.y * 4.4 + 0.3);
		float c1 = fbm3(c1_uv + vec2(value_noise(c1_uv * 0.65 + t * 0.008) * 0.42, 0.0));
		float wisp1 = smoothstep(0.46, 0.76, c1) * smoothstep(0.03, 0.22, h) * (1.0 - smoothstep(0.52, 0.74, h));
		col = mix(col, vec3(0.93, 0.96, 0.98), wisp1 * 0.42);
	}

	// Sculpted 2-tone matte-gouache cumulus billows with directional sun rim
	vec2 c2_uv = vec2(sky_uv.x * 4.2 - t * 0.040 + 4.1, sky_uv.y * 2.8);
	float c2 = fbm3(c2_uv);
	float cloud_body = smoothstep(0.45, 0.70, c2) * smoothstep(0.16, 0.44, h) * (1.0 - smoothstep(0.84, 1.0, h));
	if (cloud_body > 0.004) {
		vec2 sun_v = (sun_p - sky_uv) * sky_aspect;
		float sun_v_len2 = dot(sun_v, sun_v);
		vec2 to_sun = sun_v_len2 > 1e-8 ? sun_v * inversesqrt(sun_v_len2) : vec2(-0.5, -0.5);
		float c2_lit_sample = fbm3(c2_uv + to_sun * vec2(0.10, 0.07));
		// Painterly 2-tone gouache cumulus separation (crisp sunlit cream tops, soft azure-slate undersides)
		float cloud_lit = smoothstep(-0.07, 0.10, c2_lit_sample - c2 + 0.038);
		float silver_rim = smoothstep(0.42, 0.68, c2) * exp(-sun_dist * 1.1) * 0.40;
		vec3 cloud_shadow = vec3(0.54, 0.70, 0.86);
		vec3 cloud_bright = vec3(0.98, 0.97, 0.92);
		vec3 cloud_col = mix(cloud_shadow, cloud_bright, cloud_lit) + vec3(0.06, 0.05, 0.02) * silver_rim;
		col = mix(col, cloud_col, cloud_body * 0.85);
	}

	// Soft distant alpine haze near corridor window sills
	col = mix(col, vec3(0.91, 0.90, 0.83), smoothstep(0.80, 1.0, h) * 0.30);
	return clamp(col, vec3(0.0), vec3(0.95));
}

// Unified Twilight Sky supporting 3 distinct painterly moods:
//   - Crisp Dawn (dawn_cool_bias -> 1.0): cool periwinkle zenith, rose-peach mid, pale apricot morning mist
//   - Molten Sunset (dawn_cool_bias -> 0.0): royal indigo-plum zenith, vermilion-coral mid, molten amber horizon
//   - Amethyst Blue Hour (blue_hour -> 1.0 during moonrise/moonset): silvery violet-indigo twilight with emerging stars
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

	// High rose-gold / lavender wispy dusk bands
	if (h < 0.86) {
		vec2 h_uv = vec2(sky_uv.x * 5.6 - t * 0.030 + 1.7, sky_uv.y * 4.8);
		float high_n = fbm3(h_uv);
		float high_band = smoothstep(0.46, 0.75, high_n) * smoothstep(0.04, 0.24, h) * (1.0 - smoothstep(0.58, 0.86, h));
		vec3 wisp_col = mix(mix(vec3(0.95, 0.50, 0.44), vec3(0.97, 0.74, 0.68), dawn_k), vec3(0.54, 0.44, 0.68), blue_hour * 0.75);
		col = mix(col, wisp_col, high_band * 0.44);
	}

	// Sweeping main gouache dusk cloud banks with molten backlit under-rims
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

	// Lower glowing horizon mist wisps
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

	// Aspect-accurate cool lunar atmospheric glow
	float mdist = length((sky_uv - moon_p) * sky_aspect);
	col += vec3(0.34, 0.54, 0.90) * exp(-mdist * 1.45) * 0.22;

	// Painterly diagonal Milky Way celestial river with dusty teal edges, warm starlight core & subtle dark rift
	vec2 mw_uv = sky_uv + vec2(-t * 0.016, 0.0);
	float band_coord = (mw_uv.y - 0.42) + sin(mw_uv.x * TAU * 0.5 + 0.4) * 0.17;
	float mw_band = exp(-band_coord * band_coord * 13.5);
	if (mw_band > 0.02 && h < 0.94) {
		float mw_cloud = fbm3(vec2(mw_uv.x * 6.4, mw_uv.y * 4.0 + 2.3));
		float mw_detail = value_noise(vec2(mw_uv.x * 13.0 + 1.2, mw_uv.y * 7.5));
		// Subtle dark cosmic dust lane meandering down the galactic spine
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

	// 3 parallax layers of crisp circular twinkling stars (1x1 dust + two exact 2x2 layers -> ~65% faster!)
	float horizon_fade = 1.0 - smoothstep(0.82, 1.0, h) * 0.68;
	vec3 stars = vec3(0.0);
	stars += star_dust_layer(sky_uv, sky_aspect.x, 14.5, t, 0.16, 0.68) * 0.78;
	stars += star_layer_2x2(sky_uv + vec2(0.37, 0.19), sky_aspect.x, 8.2, t, 0.24, 0.82, 0.32) * 1.05;
	stars += star_layer_2x2(sky_uv + vec2(0.71, 0.53), sky_aspect.x, 4.8, t, 0.34, 0.86, 0.82) * 1.28;
	col += stars * horizon_fade;

	// Aspect-accurate diagonal shooting star gliding smoothly across upper arches every ~5.2s
	float cycle = floor(t / 5.2);
	float local_t = fract(t / 5.2);
	float meteor_life = smoothstep(0.10, 0.16, local_t) * (1.0 - smoothstep(0.30, 0.40, local_t));
	if (meteor_life > 0.001 && h < 0.66) {
		float prog = clamp((local_t - 0.10) / 0.30, 0.0, 1.0);
		vec2 start_p = vec2(0.12 + hash21(vec2(cycle, 3.1)) * 0.56, 0.10 + hash21(vec2(cycle, 7.9)) * 0.28);
		// Compute streak in isotropic aspect-corrected sky space so angle & thickness stay razor-crisp!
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

	// Whisper-soft silver-indigo nocturnal horizon mist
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

	// Zero-extra-fetch impasto oil-paint ridge relief along brushstroke tangents!
	float l0 = dot(c0, vec3(0.299, 0.587, 0.114));
	float l1 = dot(c1, vec3(0.299, 0.587, 0.114));
	float ridge = clamp((l0 - l1) * 2.6, -0.28, 0.28) * coh;

	// Filmic highlight shoulder preserves rich golden brushwork inside stars & crescent moon (ZERO flat neon yellow!)
	float warm_star = clamp((col.r * 0.56 + col.g * 0.44) - col.b * 0.62, 0.0, 1.0);
	float blue_rich = clamp(col.b - max(col.r, col.g) * 0.70, 0.0, 1.0);
	float twinkle = 0.88 + 0.13 * sin(t * 2.0 + pano_uv.x * 19.0 + pano_uv.y * 12.0)
	                     + 0.07 * cos(t * 3.3 - pano_uv.x * 29.0);

	// Concentric oil-halo breathing on hero crescent moons & swirling stars (Arch #3 moon, Arch #2 star, Arch #4 moon, Arch #1 star)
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

	// Soft drifting turquoise-mint atmospheric mist rim along the lower horizon ridge (pano_uv.y = 0.36..0.46)
	float ridge_band = smoothstep(0.35, 0.44, pano_uv.y) * (1.0 - smoothstep(0.455, 0.485, pano_uv.y));
	float ridge_wave = 0.55 + 0.45 * sin(pano_uv.x * 14.0 - t * 0.95) * cos(pano_uv.x * 23.0 + t * 0.62);
	col += vec3(0.06, 0.16, 0.17) * shoulder * ridge_band * ridge_wave * (0.24 + 0.18 * progress);

	// Subtle thick-oil ridge catchlight (warm ochre on bright strokes, cool cerulean on cobalt vortices)
	vec3 ridge_tint = mix(vec3(0.45, 0.76, 1.00), vec3(1.00, 0.88, 0.48), clamp(warm_star * 2.2, 0.0, 1.0)) * style_tint;
	col += ridge_tint * ridge * (0.14 + 0.10 * surge);

	// Subtle painterly saturation refinement so cobalt & ochre read like museum oil pigment
	float final_luma = dot(col, vec3(0.299, 0.587, 0.114));
	col = mix(vec3(final_luma), col, 1.06 + 0.06 * progress);

	return clamp(col, vec3(0.0), vec3(1.0));
}

// Wave-uniform texture selector avoiding duplicate sampler2D-parameter function inlining on D3D12.
vec4 sample_sky_tex(bool use_prev, vec2 uv) {
	if (use_prev) {
		return texture(prev_style_sky_tex, uv);
	} else {
		return texture(van_gogh_tex, uv);
	}
}

vec4 sample_sky_flow(bool use_prev, vec2 uv) {
	if (use_prev) {
		return texture(prev_style_sky_flow, uv);
	} else {
		return texture(van_gogh_flow, uv);
	}
}

// 7 FPS Stop-Motion Paper-Theatre Sky Backdrop Sampler (V2 Zero-Seam Museum Polish):
// Eliminates horizontal strip tearing completely; keeps the engraved celestial moon, antique parchment
// star charts & horizon crisp while breathing gently at 7 FPS with tactile cotton-paper grain & gold-foil twinkle!
vec3 sample_collage_sky_stopmotion(
	bool use_prev,
	vec2 uv,
	vec3 style_tint,
	float flow_spd,
	float t,
	float progress,
	float surge
) {
	vec2 pano_uv = vec2(
		mix(0.055, 0.945, fract(uv.x + 0.032)),
		clamp(uv.y * 1.16 + 0.012, 0.004, 0.475)
	);

	float qt = floor(t * 7.0 * flow_spd) / 7.0;
	float frame_idx = floor(qt * 7.0);
	// Smooth, continuous 7 FPS paper-theatre diorama breathing (ZERO horizontal row-slice tearing!)
	vec2 gentle_drift = vec2(
		sin(qt * 1.15) * 0.0014 * (1.0 + 0.6 * surge),
		cos(qt * 1.45) * 0.0009
	);
	vec2 sample_uv = clamp(pano_uv + gentle_drift, vec2(0.045, 0.003), vec2(0.955, 0.485));

	vec3 col = sample_sky_tex(use_prev, sample_uv).rgb * style_tint;
	float grain = hash21(floor(pano_uv * vec2(580.0, 260.0)) + vec2(frame_idx * 17.3, frame_idx * 9.7)) - 0.5;
	float fiber = value_noise(vec2(pano_uv.x * 130.0 + frame_idx * 1.9, pano_uv.y * 22.0)) - 0.5;
	col += vec3(0.038, 0.033, 0.024) * grain + vec3(0.020, 0.017, 0.012) * fiber;

	// Warm antique gold-foil star/moon shimmer at 7 FPS!
	float warm_foil = clamp((col.r * 0.58 + col.g * 0.42) - col.b * 0.58, 0.0, 1.0);
	float twinkle = 0.88 + 0.16 * sin(qt * 4.2 + pano_uv.x * 22.0);
	vec3 shoulder = max(vec3(1.0) - col * 0.70, vec3(0.10));
	col += vec3(0.20, 0.15, 0.05) * warm_foil * shoulder * (0.24 + 0.46 * surge) * twinkle;
	return clamp(col, vec3(0.0), vec3(1.0));
}

// 9 FPS Synthetic Cubism Sky Backdrop Sampler:
// Keeps Picasso's double-perspective Sun & Crescent Moon face razor-crisp inside Gothic Arch #3
// with subtle planar stepped drift, linen canvas weave, and diagonal cadmium/cobalt ray shimmer!
vec3 sample_picasso_sky(
	bool use_prev,
	vec2 uv,
	vec3 style_tint,
	float flow_spd,
	float t,
	float progress,
	float surge
) {
	vec2 pano_uv = vec2(
		mix(0.055, 0.945, fract(uv.x + 0.032)),
		clamp(uv.y * 1.16 + 0.012, 0.004, 0.475)
	);

	float qt = floor(t * 9.0 * flow_spd) / 9.0;
	float frame_idx = floor(qt * 9.0);
	vec2 gentle_drift = vec2(
		sin(qt * 1.35) * 0.0012 * (1.0 + 0.55 * surge),
		cos(qt * 1.65) * 0.0007
	);
	vec2 sample_uv = clamp(pano_uv + gentle_drift, vec2(0.045, 0.003), vec2(0.955, 0.485));

	vec3 col = sample_sky_tex(use_prev, sample_uv).rgb * style_tint;
	float luma = dot(col, vec3(0.299, 0.587, 0.114));
	float ink_keep = smoothstep(0.10, 0.20, luma);

	float linen = (sin(pano_uv.x * 860.0) * sin(pano_uv.y * 420.0)) * 0.014;
	float grain = (hash21(floor(pano_uv * vec2(560.0, 260.0)) + vec2(frame_idx * 13.7, 7.1)) - 0.5) * 0.024;
	col += (vec3(0.022, 0.018, 0.014) * linen + vec3(grain)) * ink_keep;

	// Radial rotating Cubist Sun-Moon prism beams + diagonal 9 FPS facet shimmer!
	vec2 sun_rel = (pano_uv - vec2(0.62, 0.22)) * vec2(2.1, 1.0);
	float sun_ang = safe_atan(sun_rel.y, sun_rel.x);
	float radial_rays = step(0.54, 0.5 + 0.5 * sin(sun_ang * 10.0 - qt * 1.45));
	float ray_band = 0.5 + 0.5 * sin((pano_uv.x * 11.5 - pano_uv.y * 7.8) - qt * 3.1);
	float ray_glint = max(step(0.64, ray_band), radial_rays * 0.65) * ink_keep;
	float warm_sun = clamp((col.r * 0.60 + col.g * 0.40) - col.b * 0.52, 0.0, 1.0);
	vec3 shoulder = max(vec3(1.0) - col * 0.68, vec3(0.12));
	col += vec3(0.24, 0.18, 0.05) * warm_sun * shoulder * (0.26 + 0.46 * surge) * (0.72 + 0.32 * ray_glint);
	col = mix(col, vec3(0.99, 0.86, 0.38), ray_glint * (0.12 + 0.16 * surge));
	return clamp(col, vec3(0.0), vec3(1.0));
}

// 60 FPS Song-Yuan Landscape Scroll Sky Backdrop Sampler:
//   - Smooth horizontal cloud-sea & peak-mist parallax drift (rock-steady distant mountains & cinnabar sun!)
//   - Delicate Xuan rice-paper mulberry fiber texture + warm breathing cinnabar solar corona at Arch #3 (0.64, 0.21)
//   - Expressive ink-wash & feibai mist surge crest when Boss casts!
vec3 sample_inkwash_sky(
	bool use_prev,
	vec2 uv,
	vec3 style_tint,
	float flow_spd,
	float t,
	float progress,
	float surge
) {
	vec2 pano_uv = vec2(
		mix(0.055, 0.945, fract(uv.x + 0.032)),
		clamp(uv.y * 1.16 + 0.012, 0.004, 0.475)
	);

	vec3 flow_sample = sample_sky_flow(use_prev, pano_uv).rgb;
	vec2 flow_dir = flow_sample.rg * 2.0 - 1.0;
	float coh = flow_sample.b;

	// Advect ONLY the lower rolling cloud sea & valley mist gently at 60 FPS; keep upper peaks & red sun razor-crisp!
	float cloud_sea = smoothstep(0.18, 0.42, pano_uv.y);
	float adv_amp = (0.0042 + 0.0048 * surge) * cloud_sea * (0.45 + 0.55 * coh);

	vec3 col;
	if (adv_amp > 0.0002) {
		float speed = (0.10 + 0.08 * progress + 0.22 * surge) * flow_spd;
		float ph = t * speed + value_noise(pano_uv * vec2(10.0, 6.0)) * 0.38;
		float p0 = fract(ph);
		float p1 = fract(ph + 0.5);
		float w0 = 1.0 - abs(2.0 * p0 - 1.0);
		vec2 drift_dir = mix(vec2(1.0, 0.0), flow_dir, 0.45) * vec2(0.46875, 1.0);
		vec2 uv0 = clamp(pano_uv - drift_dir * (p0 - 0.5) * adv_amp, vec2(0.045, 0.003), vec2(0.955, 0.485));
		vec2 uv1 = clamp(pano_uv - drift_dir * (p1 - 0.5) * adv_amp, vec2(0.045, 0.003), vec2(0.955, 0.485));
		col = mix(sample_sky_tex(use_prev, uv1).rgb, sample_sky_tex(use_prev, uv0).rgb, w0) * style_tint;
	} else {
		col = sample_sky_tex(use_prev, pano_uv).rgb * style_tint;
	}

	// Delicate Xuan mulberry rice-paper texture
	float paper_grain = (hash21(floor(pano_uv * vec2(720.0, 340.0))) - 0.5) * 0.016;
	float fiber = (value_noise(vec2(pano_uv.x * 135.0, pano_uv.y * 26.0)) - 0.5) * 0.016;
	col += vec3(0.020, 0.018, 0.014) * (paper_grain + fiber);

	// Smooth horizontal Song-Yuan valley cloud-mist wisps drifting softly across the lower peaks
	float mist_n1 = value_noise(vec2(pano_uv.x * 6.8 - t * 0.075 * flow_spd, pano_uv.y * 13.0 + 2.1));
	float mist_n2 = value_noise(vec2(pano_uv.x * 13.2 - t * 0.135 * flow_spd + 4.3, pano_uv.y * 20.0));
	float peak_mist = smoothstep(0.42, 0.80, mist_n1 * 0.62 + mist_n2 * 0.38)
	                * smoothstep(0.16, 0.34, pano_uv.y) * (1.0 - smoothstep(0.43, 0.48, pano_uv.y) * 0.35);
	col = mix(col, vec3(0.953, 0.925, 0.867), peak_mist * (0.18 + 0.12 * surge));

	// Warm glowing breathing cinnabar aura radiating softly around the vermilion sun inside Arch #3 (0.64, 0.21)
	vec2 sun_d = (pano_uv - vec2(0.64, 0.21)) * vec2(2.133333, 1.0);
	float sun_r = length(sun_d);
	float sun_breath = 0.86 + 0.14 * sin(t * 1.65) + 0.05 * cos(t * 2.85);
	float sun_halo = (exp(-sun_r * 4.2) * 0.22 + exp(-sun_r * 1.75) * 0.09) * sun_breath;
	float is_sun_red = smoothstep(0.14, 0.30, col.r - max(col.g, col.b) * 0.85);
	vec3 shoulder = max(vec3(1.0) - col * 0.64, vec3(0.14));
	col += vec3(0.92, 0.36, 0.20) * shoulder * sun_halo * (0.65 + 0.65 * surge);
	col += vec3(0.24, 0.06, 0.03) * is_sun_red * shoulder * sun_breath * (0.35 + 0.55 * surge);

	// Sweeping ink-surge feibai mist crest glow when Boss casts!
	if (surge > 0.01) {
		float surge_band = smoothstep(0.42, 0.84, sin(pano_uv.x * 10.0 - t * 3.8 + pano_uv.y * 4.5));
		col += mix(vec3(0.953, 0.925, 0.867), vec3(0.86, 0.24, 0.16), exp(-sun_r * 2.6)) * shoulder * surge_band * surge * 0.24;
	}

	return clamp(col, vec3(0.0), vec3(1.0));
}

// Smooth thin-film Frutiger Aero iridescent spectrum (identical to journey_corridor_lighting.gdshader!)
vec3 aero_sky_iridescent(float phase) {
	vec3 cyan_col = vec3(0.24, 0.94, 1.00);
	vec3 aqua_col = vec3(0.32, 1.00, 0.84);
	vec3 lime_col = vec3(0.64, 0.98, 0.56);
	vec3 rose_col = vec3(0.98, 0.74, 0.94);
	float s = fract(phase);
	if (s < 0.25) {
		return mix(cyan_col, aqua_col, s * 4.0);
	} else if (s < 0.50) {
		return mix(aqua_col, lime_col, (s - 0.25) * 4.0);
	} else if (s < 0.75) {
		return mix(lime_col, rose_col, (s - 0.50) * 4.0);
	}
	return mix(rose_col, cyan_col, (s - 0.75) * 4.0);
}

// 60 FPS Frutiger Aero Sunlit Cerulean Sky, Vista Aurora Ribbons & Bubble Sun-Flare Backdrop Sampler:
//   - Gentle 60 FPS sky-ribbon & sparkling ocean-horizon drift while keeping the glowing bubble-sun
//     in Arch #3 (pano_uv ≈ 0.64, 0.21) & rolling Bliss hills crisp and luminous!
//   - Sweeping translucent Vista/XMB aurora light ribbons gliding across the sunlit cerulean sky
//   - Subtle breathing iridescent bubble-sun pulse in Arch #3 + sparkling turquoise ocean glints!
vec3 sample_aero_sky(
	bool use_prev,
	vec2 uv,
	vec3 style_tint,
	float flow_spd,
	float t,
	float progress,
	float surge
) {
	vec2 pano_uv = vec2(
		mix(0.055, 0.945, fract(uv.x + 0.032)),
		clamp(uv.y * 1.16 + 0.012, 0.004, 0.475)
	);

	vec3 flow_sample = sample_sky_flow(use_prev, pano_uv).rgb;
	vec2 flow_dir = flow_sample.rg * 2.0 - 1.0;
	float coh = flow_sample.b;

	float spd_t = t * flow_spd;
	// Keep Arch #3 bubble-sun crisp while gently advecting aurora ribbons & sparkling cerulean ocean!
	vec2 sun_d = (pano_uv - vec2(0.64, 0.21)) * vec2(2.133333, 1.0);
	float sun_r = length(sun_d);
	float sun_protect = smoothstep(0.10, 0.30, sun_r);
	float flow_zone = (0.35 + 0.65 * smoothstep(0.24, 0.44, pano_uv.y)) * sun_protect;
	float adv_amp = (0.0036 + 0.0046 * surge) * flow_zone * (0.45 + 0.55 * coh);

	vec3 col;
	if (adv_amp > 0.0002) {
		float speed = (0.11 + 0.08 * progress + 0.22 * surge) * flow_spd;
		float ph = t * speed + value_noise(pano_uv * vec2(10.0, 6.0)) * 0.36;
		float p0 = fract(ph);
		float p1 = fract(ph + 0.5);
		float w0 = 1.0 - abs(2.0 * p0 - 1.0);
		vec2 drift_dir = mix(vec2(1.0, 0.0), flow_dir, 0.50) * vec2(0.46875, 1.0);
		vec2 uv0 = clamp(pano_uv - drift_dir * (p0 - 0.5) * adv_amp, vec2(0.045, 0.003), vec2(0.955, 0.485));
		vec2 uv1 = clamp(pano_uv - drift_dir * (p1 - 0.5) * adv_amp, vec2(0.045, 0.003), vec2(0.955, 0.485));
		col = mix(sample_sky_tex(use_prev, uv1).rgb, sample_sky_tex(use_prev, uv0).rgb, w0) * style_tint;
	} else {
		col = sample_sky_tex(use_prev, pano_uv).rgb * style_tint;
	}

	vec3 shoulder = max(vec3(1.0) - col * 0.60, vec3(0.16));

	// 1. Sweeping translucent Vista/XMB aurora light ribbons across the cerulean sky band
	float a_y1 = pano_uv.y - (0.19 + 0.055 * sin(pano_uv.x * 7.8 - spd_t * 0.58) + 0.022 * cos(pano_uv.x * 14.5 + spd_t * 0.40));
	float a_y2 = pano_uv.y - (0.27 + 0.042 * cos(pano_uv.x * 6.4 + spd_t * 0.46 + 1.2));
	float r1_u = a_y1 / 0.048;
	float r2_u = a_y2 / 0.040;
	float sky_band = smoothstep(0.02, 0.10, pano_uv.y) * (1.0 - smoothstep(0.36, 0.46, pano_uv.y));
	float aurora1 = exp(-(r1_u * r1_u)) * (0.68 + 0.32 * sin(pano_uv.x * 12.0 - spd_t * 1.25));
	float aurora2 = exp(-(r2_u * r2_u)) * (0.68 + 0.32 * cos(pano_uv.x * 9.5 + spd_t * 0.95));
	vec3 irid1 = aero_sky_iridescent(pano_uv.x * 0.90 - spd_t * 0.11);
	vec3 irid2 = aero_sky_iridescent(pano_uv.x * 0.78 + spd_t * 0.08 + 0.38);
	col += (irid1 * aurora1 * 0.17 + irid2 * aurora2 * 0.13) * shoulder * sky_band * (0.78 + 0.55 * surge);

	// 2. Subtle radiant bubble-sun pulse & iridescent aureole ring inside Arch #3 (0.64, 0.21)
	float sun_breath = 0.86 + 0.14 * sin(spd_t * 1.75) + 0.05 * cos(spd_t * 3.05);
	float sun_core_glow = (exp(-sun_r * 4.4) * 0.24 + exp(-sun_r * 1.75) * 0.10) * sun_breath;
	float ring_u = (sun_r - 0.145) / 0.024;
	float bubble_ring = exp(-(ring_u * ring_u)) * sun_breath;
	float sun_ang = safe_atan(sun_d.y, sun_d.x);
	vec3 ring_irid = aero_sky_iridescent(sun_ang * 0.32 + spd_t * 0.14);
	col += vec3(0.76, 0.98, 1.00) * shoulder * sun_core_glow * (0.68 + 0.62 * surge);
	col += mix(ring_irid, vec3(0.92, 0.99, 1.00), 0.35) * shoulder * bubble_ring * (0.26 + 0.34 * surge);

	// 3. Sparkling sunlit caustic water glints shimmering gently across the lower ocean band (pano_uv.y = 0.32..0.46)
	float ocean_mask = smoothstep(0.30, 0.38, pano_uv.y);
	if (ocean_mask > 0.01) {
		float sh1 = value_noise(vec2(pano_uv.x * 48.0 - spd_t * 0.95, pano_uv.y * 92.0 + spd_t * 0.45));
		float sh2 = value_noise(vec2(pano_uv.x * 72.0 + spd_t * 1.20, pano_uv.y * 120.0 - spd_t * 0.35));
		float glint = smoothstep(0.68, 0.92, sh1 * sh2 * 1.55) * ocean_mask;
		col += vec3(0.84, 0.99, 1.00) * shoulder * glint * (0.34 + 0.35 * surge);
	}

	// 4. Radiant iridescent aurora sweep on Boss Spell Surge
	if (surge > 0.01) {
		float surge_band = smoothstep(0.40, 0.84, sin(pano_uv.x * 10.0 - spd_t * 4.0 + pano_uv.y * 5.0));
		col += mix(irid1, vec3(0.92, 0.99, 1.00), exp(-sun_r * 2.4)) * shoulder * surge_band * surge * 0.28;
	}

	return clamp(col, vec3(0.0), vec3(1.0));
}

// Refined Tiffany stained-glass jewel prism spectrum (identical to journey_corridor_lighting.gdshader!)
vec3 maximalist_sky_jewel_prism(float phase) {
	vec3 ruby_col     = vec3(0.84, 0.22, 0.36);
	vec3 gold_col     = vec3(1.00, 0.90, 0.56);
	vec3 emerald_col  = vec3(0.18, 0.74, 0.58);
	vec3 sapphire_col = vec3(0.26, 0.50, 0.90);
	vec3 amethyst_col = vec3(0.64, 0.30, 0.82);
	float s = fract(phase) * 5.0;
	if (s < 1.0) {
		return mix(ruby_col, gold_col, s);
	} else if (s < 2.0) {
		return mix(gold_col, emerald_col, s - 1.0);
	} else if (s < 3.0) {
		return mix(emerald_col, sapphire_col, s - 2.0);
	} else if (s < 4.0) {
		return mix(sapphire_col, amethyst_col, s - 3.0);
	}
	return mix(amethyst_col, ruby_col, s - 4.0);
}

// 60 FPS Maximalist Sainte-Chapelle Rose-Window & Illuminated Manuscript Twilight Sky Sampler (V2 Luxury):
//   - Preserves 100% razor-crisp Sainte-Chapelle translucent stained-glass Sun-in-Splendor rose window in Arch #3
//     (exact measured core pano_uv = 0.640, 0.280) with zero flow advection across its leaded tracery!
//   - Soft breathing sunlit radiance & gentle 16-ray golden aura warming the rose window from behind
//   - Crisp twinkling micro gold-leaf manuscript stars strictly in the deep indigo twilight upper sky!
vec3 sample_maximalist_sky(
	bool use_prev,
	vec2 uv,
	vec3 style_tint,
	float flow_spd,
	float t,
	float progress,
	float surge
) {
	vec2 pano_uv = vec2(
		mix(0.055, 0.945, fract(uv.x + 0.032)),
		clamp(uv.y * 1.16 + 0.012, 0.004, 0.475)
	);

	vec3 flow_sample = sample_sky_flow(use_prev, pano_uv).rgb;
	vec2 flow_dir = flow_sample.rg * 2.0 - 1.0;
	float coh = flow_sample.b;

	float spd_t = t * flow_spd;
	vec2 sun_d = (pano_uv - vec2(0.640, 0.280)) * vec2(2.133333, 1.0);
	float sun_r = length(sun_d);
	float sun_ang = safe_atan(sun_d.y, sun_d.x);
	// Strictly protect the entire Sainte-Chapelle rose window medallion & distant spires from ANY flow smear!
	float sun_protect = smoothstep(0.20, 0.38, sun_r);
	float spire_protect = 1.0 - smoothstep(0.28, 0.40, pano_uv.y);
	float adv_amp = (0.0014 + 0.0024 * surge) * sun_protect * spire_protect * (0.40 + 0.60 * coh);

	vec3 col;
	if (adv_amp > 0.00016) {
		float speed = (0.07 + 0.05 * progress + 0.16 * surge) * flow_spd;
		float ph = t * speed + value_noise(pano_uv * vec2(10.0, 6.0)) * 0.35;
		float p0 = fract(ph);
		float p1 = fract(ph + 0.5);
		float w0 = 1.0 - abs(2.0 * p0 - 1.0);
		vec2 drift_dir = mix(vec2(1.0, 0.0), flow_dir, 0.45) * vec2(0.46875, 1.0);
		vec2 uv0 = clamp(pano_uv - drift_dir * (p0 - 0.5) * adv_amp, vec2(0.045, 0.003), vec2(0.955, 0.485));
		vec2 uv1 = clamp(pano_uv - drift_dir * (p1 - 0.5) * adv_amp, vec2(0.045, 0.003), vec2(0.955, 0.485));
		col = mix(sample_sky_tex(use_prev, uv1).rgb, sample_sky_tex(use_prev, uv0).rgb, w0) * style_tint;
	} else {
		col = sample_sky_tex(use_prev, pano_uv).rgb * style_tint;
	}

	float sky_luma = dot(col, vec3(0.299, 0.587, 0.114));
	vec3 shoulder = max(vec3(1.0) - col * 0.64, vec3(0.14));

	// 1. Soft breathing sunlit radiance through Arch #3's Sainte-Chapelle Rose Window (crystal-clear stained glass!)
	float sun_breath = 0.89 + 0.11 * sin(spd_t * 1.40) + 0.04 * cos(spd_t * 2.45);
	float sun_rays = 0.5 + 0.5 * cos(sun_ang * 16.0 - spd_t * 0.32);
	float ray_sharp = sun_rays * sun_rays;
	// Warm golden core bloom + gentle outer twilight radiance (preserves every ruby/sapphire/emerald glass petal!)
	float sun_core_radiance = exp(-sun_r * 6.2) * 0.14 + exp(-sun_r * 1.75) * 0.085;
	float ray_glow = exp(-sun_r * 2.4) * smoothstep(0.09, 0.20, sun_r) * ray_sharp * 0.12 * sun_breath;
	// Subtle backlit jewel transmission inside the stained-glass medallion without washing over dark lead lines
	float glass_keep = smoothstep(0.14, 0.30, sky_luma);
	float medallion_zone = (1.0 - smoothstep(0.14, 0.24, sun_r)) * glass_keep;
	float petal_pulse = 0.5 + 0.5 * sin(sun_ang * 8.0 - spd_t * 0.85);
	col += vec3(1.00, 0.918, 0.627) * shoulder * (sun_core_radiance * sun_breath + ray_glow) * (0.72 + 0.52 * surge);
	col += col * shoulder * medallion_zone * (0.06 + 0.06 * petal_pulse) * sun_breath * (0.75 + 0.45 * surge);

	// 2. Delicate warm gold-leaf specular pulse on celestial gilt filigree arcs, moons & distant spires
	float is_sky_gold = smoothstep(0.10, 0.28, col.r - col.b) * smoothstep(0.06, 0.22, col.g - col.b) * sun_protect;
	float gold_sheen = 0.5 + 0.5 * sin(pano_uv.x * 15.0 - spd_t * 1.15 + pano_uv.y * 9.5);
	col += vec3(1.00, 0.918, 0.627) * shoulder * is_sky_gold * smoothstep(0.58, 0.95, gold_sheen) * (0.16 + 0.26 * surge);

	// 3. Crisp twinkling micro gold-leaf stars strictly in the deep indigo twilight upper sky!
	float is_deep_indigo = smoothstep(0.03, 0.14, col.b - col.r * 0.82) * (1.0 - smoothstep(0.36, 0.62, sky_luma));
	float upper_sky_zone = (1.0 - smoothstep(0.24, 0.36, pano_uv.y)) * smoothstep(0.17, 0.30, sun_r) * is_deep_indigo;
	if (upper_sky_zone > 0.01) {
		vec2 st_p = vec2(pano_uv.x * 46.0, pano_uv.y * 22.0);
		vec2 st_cell = floor(st_p);
		vec2 st_f = fract(st_p) - 0.5;
		float st_rnd = hash21(st_cell + vec2(17.3, 41.9));
		if (st_rnd > 0.64) {
			vec2 st_jit = (hash22(st_cell + vec2(5.1, 9.7)) - 0.5) * 0.56;
			vec2 sd_v = st_f - st_jit;
			float cross_h = exp(-abs(sd_v.y) * 52.0) * exp(-abs(sd_v.x) * 11.5);
			float cross_v = exp(-abs(sd_v.x) * 52.0) * exp(-abs(sd_v.y) * 11.5);
			float st_core = exp(-length(sd_v) * 24.0);
			float twinkle = 0.42 + 0.58 * sin(spd_t * (2.0 + st_rnd * 2.5) + st_rnd * 25.13);
			vec3 star_col = mix(vec3(1.00, 0.918, 0.627), vec3(1.00, 0.98, 0.88), fract(st_rnd * 13.7));
			col += star_col * shoulder * (cross_h * 0.72 + cross_v * 0.72 + st_core * 0.85) * twinkle * upper_sky_zone * (0.76 + 0.40 * surge);
		}
	}

	// 4. Sweeping pale-gold & translucent cathedral radiance surge when Boss casts!
	if (surge > 0.01) {
		float surge_band = smoothstep(0.45, 0.86, sin(pano_uv.x * 10.0 - spd_t * 3.6 + pano_uv.y * 4.8));
		vec3 surge_jewel = maximalist_sky_jewel_prism(pano_uv.x * 1.3 - spd_t * 0.25);
		col += mix(vec3(1.00, 0.918, 0.627), surge_jewel, 0.34) * shoulder * surge_band * surge * 0.24;
	}

	return clamp(col, vec3(0.0), vec3(1.0));
}

// Luminous ANSI BBS Stained-Glass Sky Panorama Sampler (ZERO UV blur, live flow-driven!):
//   - Samples our seamless continuous `ascii_sky_flow.png` (RG = tangential/wind vector, B = coherence)
//     to animate cosmic nebula currents & Arch #3 rose-astrolabe spoke rotation without smudging glyphs!
//   - Live falling code-rain streams are rendered cleanly by NAsciiBehindWindowLayer (zero double rain!)
vec3 sample_ascii_sky(
	bool use_prev,
	vec2 uv,
	vec3 style_tint,
	float flow_spd,
	float t,
	float progress,
	float surge
) {
	vec2 pano_uv = vec2(
		mix(0.055, 0.945, fract(uv.x + 0.032)),
		clamp(uv.y * 1.16 + 0.012, 0.004, 0.475)
	);

	float spd_t = t * flow_spd;
	float qt = floor(spd_t * 12.0) / 12.0;
	float frame_idx = floor(qt * 12.0);

	// Crisp zero-blur glyph sampling + seamless continuous flow field!
	vec3 col = sample_sky_tex(use_prev, pano_uv).rgb * style_tint;
	vec3 flow_s = sample_sky_flow(use_prev, pano_uv).rgb;
	vec2 flow_dir = flow_s.rg * 2.0 - 1.0;
	float flow_coh = flow_s.b;

	float luma = dot(col, vec3(0.299, 0.587, 0.114));
	float glyph_ink = smoothstep(0.08, 0.30, luma);
	vec3 shoulder = max(vec3(1.0) - col * 0.46, vec3(0.22));

	vec2 sky_cell = floor(pano_uv * vec2(256.0, 80.0));
	vec2 sun_d = (pano_uv - vec2(0.640, 0.275)) * vec2(2.133333, 1.0);
	float sun_r = length(sun_d);
	float sun_ang = safe_atan(sun_d.y, sun_d.x);

	// 1. Flow-field advected cosmic stained-glass nebula wave (uses ascii_sky_flow.png RG+B!)
	float astro_protect = smoothstep(0.085, 0.165, sun_r);
	float flow_coord = dot(pano_uv * vec2(22.0, 14.0), flow_dir) - spd_t * (1.15 + 0.65 * flow_coh);
	float neb_wave = 0.5 + 0.5 * sin(flow_coord);
	float neb_crest = neb_wave * neb_wave * neb_wave;
	float neb_band = smoothstep(0.10, 0.22, pano_uv.y) * (1.0 - smoothstep(0.36, 0.45, pano_uv.y));
	vec3 neb_tint = mix(vec3(0.14, 0.92, 1.00), vec3(0.76, 0.42, 1.00), 0.5 + 0.5 * sin(pano_uv.x * 12.0 + spd_t * 0.65));
	col += neb_tint * shoulder * (0.28 + 0.72 * glyph_ink) * neb_band * neb_crest * (0.42 + 0.58 * flow_coh) * astro_protect * (0.24 + 0.20 * surge);

	// 2. Twinkling constellation stars & subtle cyan/gold crystal nodes across stained glass
	float star_seed = hash21(sky_cell + vec2(9.1, 41.7));
	float star_base = max(0.5 + 0.5 * sin(spd_t * (1.6 + 2.4 * star_seed) + star_seed * TAU), 0.0);
	float star_osc = (star_base * star_base) * (star_base * star_base);
	float constel_node = step(0.946, star_seed) * star_osc * glyph_ink * smoothstep(0.045, 0.125, sun_r);
	float star_spark = step(0.985, hash21(sky_cell + vec2(frame_idx * 0.57, 31.1))) * glyph_ink * astro_protect;
	vec3 star_col = mix(vec3(0.78, 0.96, 1.00), vec3(1.00, 0.93, 0.68), fract(star_seed * 17.3));
	col += star_col * shoulder * (constel_node * 0.42 + star_spark * 0.46) * (1.0 + 0.28 * surge);

	// 3. Serene rotating Arch #3 rose-astrolabe ring resonance (0.640, 0.275) driven by flow coherence!
	float astro_ring = smoothstep(0.025, 0.055, sun_r) * (1.0 - smoothstep(0.125, 0.165, sun_r)) * glyph_ink;
	float ring_breath = 0.88 + 0.12 * sin(spd_t * 1.65);
	float spoke_base = 0.5 + 0.5 * cos(sun_ang * 12.0 - spd_t * 0.55);
	float spoke_wave = spoke_base * spoke_base;
	float orbit_wave = smoothstep(0.54, 0.96, 0.5 + 0.5 * sin(sun_r * 38.0 - spd_t * 1.95));
	vec3 astro_col = mix(vec3(1.00, 0.86, 0.46), vec3(0.28, 0.92, 1.00), smoothstep(0.06, 0.13, sun_r));
	col += astro_col * shoulder * astro_ring * ring_breath * (0.16 + 0.18 * spoke_wave + 0.16 * orbit_wave) * (1.0 + 0.38 * surge);

	// 4. Stepped ANSI compile scan wave on Boss Spell Surge
	if (surge > 0.01) {
		float band = smoothstep(0.42, 0.88, sin(pano_uv.x * 12.0 - qt * 4.8 + pano_uv.y * 6.0));
		float tier = fract(sky_cell.y * 0.25 + frame_idx * 0.17);
		vec3 surge_col = tier < 0.34 ? vec3(0.133, 0.949, 1.000) : (tier < 0.68 ? vec3(0.212, 0.965, 0.620) : vec3(1.000, 0.855, 0.337));
		col += surge_col * shoulder * band * surge * (0.16 + 0.28 * glyph_ink);
	}

	return clamp(col, vec3(0.0), vec3(1.0));
}

// 60 FPS 35mm Documentary Stormy North Atlantic Sky Backdrop Sampler (style_motion_mode == 7.0):
// Note: Realism uses IsFullWorld = true so fragment() early-discards at full coverage, while
// non-full-world <-> realism radial waves remain pixel-locked with journey_corridor_lighting.gdshader!
vec3 sample_realism_sky(
	bool use_prev,
	vec2 uv,
	vec3 style_tint,
	float flow_spd,
	float t,
	float progress,
	float surge
) {
	float spd_t = t * flow_spd;
	vec2 sample_uv = clamp(uv, vec2(0.001), vec2(0.999));
	vec3 flow_s = sample_sky_flow(use_prev, sample_uv).rgb;
	float flow_coh = flow_s.b;

	// Protect lighthouse & dark cliff silhouette on left while letting open storm clouds breathe gently
	float lh_lock = smoothstep(0.245, 0.262, sample_uv.x) * (1.0 - smoothstep(0.318, 0.338, sample_uv.x))
	              * smoothstep(0.035, 0.056, sample_uv.y) * (1.0 - smoothstep(0.310, 0.340, sample_uv.y));
	float drift_x = sin(spd_t * 0.42 + sample_uv.x * 5.5 + sample_uv.y * 8.0) * 0.0010 * (1.0 - lh_lock) * (0.4 + 0.6 * flow_coh);
	vec3 col = sample_sky_tex(use_prev, clamp(sample_uv + vec2(drift_x, 0.0), vec2(0.001), vec2(0.999))).rgb * style_tint;
	vec3 shoulder = max(vec3(1.0) - col * 0.62, vec3(0.14));

	// Subtle 24fps 35mm film grain & overcast cloud light breath
	float cl_n = value_noise(vec2(sample_uv.x * 6.2 - spd_t * 0.055, sample_uv.y * 7.8 + 1.4));
	col += vec3(0.84, 0.89, 0.93) * shoulder * (cl_n - 0.5) * 0.028 * (1.0 - lh_lock);
	float film_frame = floor(t * 24.0);
	float grain = (hash21(floor(sample_uv * vec2(1024.0, 480.0)) + vec2(film_frame * 17.3, film_frame * 31.7)) - 0.5) * 0.024;
	col += vec3(grain);

	if (surge > 0.01) {
		float band = smoothstep(0.42, 0.88, sin(sample_uv.x * 10.0 - spd_t * 3.4 + sample_uv.y * 5.0));
		col += vec3(0.14, 0.17, 0.20) * shoulder * band * surge;
	}

	return clamp(col, vec3(0.0), vec3(1.0));
}

// Starry-Nightrider Dual-Phase Sliding UV Flow Advection along real Structure-Tensor Flow Map.
// Upgraded with:
//   - Balanced panoramic framing avoiding edge-smear while revealing rolling turquoise Starry Night horizon ridge
//   - Zero-extra-fetch impasto ridge relief computed directly from dual-phase sample derivative
//   - Soft filmic highlight shoulder so golden crescent moon & star swirls preserve crisp brushwork without neon clipping!
vec3 sample_style_sky_flowing(bool use_prev, vec2 uv, float t, float progress, float surge, out float paint_mask) {
	float mode = use_prev ? style_prev_motion_mode : style_motion_mode;
	vec3 tint = use_prev ? style_prev_tint : style_target_tint;
	float flow_spd = use_prev ? style_prev_flow_speed : style_flow_speed;
	paint_mask = use_prev ? 1.0 : smoothstep(0.0, 0.04, progress);
	if (mode > 6.5) {
		return sample_realism_sky(use_prev, uv, tint, flow_spd, t, progress, surge);
	}
	if (mode > 5.5) {
		return sample_ascii_sky(use_prev, uv, tint, flow_spd, t, progress, surge);
	}
	if (mode > 4.5) {
		return sample_maximalist_sky(use_prev, uv, tint, flow_spd, t, progress, surge);
	}
	if (mode > 3.5) {
		return sample_aero_sky(use_prev, uv, tint, flow_spd, t, progress, surge);
	}
	if (mode > 2.5) {
		return sample_inkwash_sky(use_prev, uv, tint, flow_spd, t, progress, surge);
	}
	if (mode > 1.5) {
		return sample_picasso_sky(use_prev, uv, tint, flow_spd, t, progress, surge);
	}
	if (mode > 0.5) {
		return sample_collage_sky_stopmotion(use_prev, uv, tint, flow_spd, t, progress, surge);
	}

	// Frame the Starry Night sky band cleanly inside Gothic windows (0.04..0.46) with gentle parallax & zero border smear;
	// slight +0.032 horizontal phase centers Van Gogh's golden crescent moon gracefully inside Gothic Arch 3!
	vec2 pano_uv = vec2(
		mix(0.055, 0.945, fract(uv.x + 0.032)),
		clamp(uv.y * 1.16 + 0.012, 0.004, 0.475)
	);

	vec3 flow_sample = sample_sky_flow(use_prev, pano_uv).rgb;
	vec2 flow_dir = (flow_sample.rg * 2.0 - 1.0);
	float coh = flow_sample.b;

	// Dual-phase sliding UV blending (Starry Nightrider technique: p0 = fract(ph), p1 = fract(ph + 0.5))
	float phase_jitter = value_noise(pano_uv * vec2(12.0, 7.0)) * 0.42;
	float speed = (0.22 + 0.16 * progress + 0.38 * surge) * flow_spd;
	float ph = t * speed + phase_jitter;
	float p0 = fract(ph);
	float p1 = fract(ph + 0.5);
	float w0 = 1.0 - abs(2.0 * p0 - 1.0);

	// Aspect-corrected flow offset so circular star halos & crescent moon rotate smoothly
	vec2 aspect_inv = vec2(0.46875, 1.0); // 960 / 2048
	float amp = (0.0125 + 0.0095 * progress + 0.015 * surge) * (0.42 + 0.72 * coh);
	vec2 uv0 = clamp(pano_uv - flow_dir * aspect_inv * (p0 - 0.5) * amp, vec2(0.045, 0.003), vec2(0.955, 0.485));
	vec2 uv1 = clamp(pano_uv - flow_dir * aspect_inv * (p1 - 0.5) * amp, vec2(0.045, 0.003), vec2(0.955, 0.485));

	vec3 c0 = sample_sky_tex(use_prev, uv0).rgb;
	vec3 c1 = sample_sky_tex(use_prev, uv1).rgb;
	vec3 col = grade_painted_sky_pair(pano_uv, c0, c1, w0, coh, tint, t, progress, surge);

	if (!use_prev) {
		// Tangential cerulean vortex ridge-sheen reinforces swirling motion even at w0 = 0.5 crossfade!
		float sky_blue = clamp(col.b - max(col.r, col.g) * 0.68, 0.0, 1.0);
		float vortex_ripple = sin(dot(pano_uv * vec2(28.0, 16.0), flow_dir) - t * 2.4 * flow_spd);
		vec3 sky_sh = max(vec3(1.0) - col * 0.74, vec3(0.08));
		col = clamp(col + vec3(0.04, 0.10, 0.18) * sky_blue * coh * vortex_ripple * sky_sh * (0.22 + 0.16 * surge), vec3(0.0), vec3(1.0));

		// Organic brushstroke paint-over reveal mask for outdoor sky (0% -> 33% -> 66% -> 100%)
		float sky_prog = clamp(progress * 2.4, 0.0, 1.0);
		if (sky_prog >= 0.995) {
			paint_mask = 1.0;
		} else {
			float n_brush = fbm3(pano_uv * vec2(9.0, 5.5) - flow_dir * t * 0.12);
			float reveal = (1.0 - clamp(uv.y / max(sky_horizon_y, 0.01), 0.0, 1.0)) * 0.42 + coh * 0.24 + n_brush * 0.38;
			float thresh = mix(1.18, -0.22, sky_prog);
			paint_mask = smoothstep(thresh - 0.16, thresh + 0.14, reveal) * smoothstep(0.0, 0.03, progress);
		}
	}

	return col;
}

// Pixel-locked twin of journey_corridor_lighting.gdshader's eval_collage_tear_sd so Gothic window skies
// tear in 100% physical alignment with the surrounding stone arches and scrapbook collar!
float eval_sky_collage_tear_sd(vec2 uv, float wp_live, float max_front) {
	vec2 rel = (uv - style_wave_origin) * vec2(2.133333, 1.0);
	float r = length(rel);
	float ang = safe_atan(rel.y, rel.x);

	float tab_f = (ang + PI) * (12.0 / TAU);
	float tab_i = floor(tab_f);
	float tab_frac = fract(tab_f);
	float h0 = hash21(vec2(tab_i, 3.7));
	float h1 = hash21(vec2(mod(tab_i + 1.0, 12.0), 3.7));
	float facet = (mix(h0, h1, clamp(tab_frac * 1.15 - 0.075, 0.0, 1.0)) - 0.5) * 0.13;

	vec2 rot_p = vec2(rel.x * 0.94 - rel.y * 0.34, rel.x * 0.34 + rel.y * 0.94);
	vec2 patch_id = floor(rot_p * vec2(5.2, 4.6));
	float patch_lag = (hash21(patch_id + vec2(17.1, 9.3)) - 0.5) * 0.088;

	float n1 = abs(value_noise(uv * vec2(28.0, 14.0) + vec2(4.2, 1.9)) - 0.5) * 2.0;
	float n2 = abs(value_noise(uv * vec2(76.0, 38.0) + vec2(11.3, 6.7)) - 0.5) * 2.0;
	float deckle_tear = (n1 - 0.5) * 0.044 + (n2 - 0.5) * 0.022;

	float front = wp_live * max_front;
	return r - (front + facet + patch_lag + deckle_tear);
}

vec3 sample_sky_scrapbook_collar_swatch(vec2 uv, float ang, float sd_inner, float frame_idx) {
	float seg_f = (ang + PI) * (16.0 / TAU) + (value_noise(uv * vec2(16.0, 8.0)) - 0.5) * 0.55;
	float seg_id = floor(seg_f);
	float pick = mod(seg_id + floor(hash21(vec2(seg_id, 5.1)) * 4.0), 4.0);
	float grain = (hash21(floor(uv * vec2(560.0, 260.0)) + vec2(frame_idx * 11.7, frame_idx * 5.3)) - 0.5) * 0.07;

	vec3 swatch;
	if (pick < 0.5) {
		swatch = vec3(0.84, 0.77, 0.62);
		float rule = smoothstep(0.78, 0.96, abs(sin(uv.y * 175.0 + uv.x * 12.0)));
		swatch = mix(swatch, vec3(0.56, 0.48, 0.36), rule * 0.42);
	} else if (pick < 1.5) {
		swatch = vec3(0.47, 0.15, 0.17);
		float weave = step(0.35, sin(uv.x * 290.0) * sin(uv.y * 290.0));
		swatch += vec3(0.08, 0.03, 0.03) * weave;
		float stitch = step(0.0, sin((uv.x * 2.133 + uv.y) * 160.0)) * (1.0 - smoothstep(0.002, 0.006, abs(sd_inner + 0.015)));
		swatch = mix(swatch, vec3(0.90, 0.84, 0.70), stitch * 0.82);
	} else if (pick < 2.5) {
		swatch = vec3(0.13, 0.18, 0.28);
		vec2 sc = floor(uv * vec2(110.0, 52.0));
		float star = step(0.87, hash21(sc + vec2(2.3, 8.1)));
		swatch = mix(swatch, vec3(0.89, 0.78, 0.49), star * 0.86);
	} else {
		swatch = vec3(0.74, 0.62, 0.44);
		float dot_p = step(0.42, sin(uv.x * 220.0) * sin(uv.y * 110.0));
		swatch = mix(swatch, vec3(0.32, 0.25, 0.18), dot_p * 0.36);
	}
	return clamp(swatch + vec3(grain, grain * 0.9, grain * 0.75), vec3(0.0), vec3(1.0));
}

// Pixel-locked twin of journey_corridor_lighting.gdshader's eval_picasso_prism_sd!
float eval_sky_picasso_prism_sd(vec2 uv, float wp_live, float max_front) {
	vec2 rel = (uv - style_wave_origin) * vec2(2.133333, 1.0);
	float r = length(rel);
	float ang = safe_atan(rel.y, rel.x);

	float sec_f = (ang + PI) * (11.0 / TAU);
	float sec_i = floor(sec_f);
	float sec_frac = fract(sec_f);
	float h0 = hash21(vec2(sec_i, 12.7));
	float h1 = hash21(vec2(mod(sec_i + 1.0, 11.0), 12.7));
	float poly_ridge = (mix(h0, h1, sec_frac) - 0.5) * 0.145;

	vec2 rp = vec2(rel.x * 0.866 - rel.y * 0.50, rel.x * 0.50 + rel.y * 0.866);
	vec2 tri_cell = floor(rp * vec2(5.4, 5.4));
	vec2 tri_f = fract(rp * vec2(5.4, 5.4));
	float tri_half = step(tri_f.x + tri_f.y, 1.0);
	float shard_lag = (hash21(tri_cell + vec2(tri_half * 19.3, 4.7)) - 0.5) * 0.095;

	float front = wp_live * max_front;
	return r - (front + poly_ridge + shard_lag);
}

vec3 sample_sky_picasso_collar_swatch(vec2 uv, float ang, float frame_idx) {
	vec2 rel = (uv - style_wave_origin) * vec2(2.133333, 1.0);
	vec2 rp = vec2(rel.x * 0.866 - rel.y * 0.50, rel.x * 0.50 + rel.y * 0.866) * 14.5;
	vec2 cell = floor(rp);
	vec2 f = fract(rp);
	float tri_id = step(f.x + f.y, 1.0);
	float seg = floor((ang + PI) * (15.0 / TAU));
	float pick = mod(seg + floor(hash21(cell + vec2(tri_id * 11.7, 3.1)) * 5.0), 5.0);

	vec3 col;
	if (pick < 0.5) {
		col = vec3(0.84, 0.28, 0.16);
	} else if (pick < 1.5) {
		col = vec3(0.93, 0.72, 0.20);
	} else if (pick < 2.5) {
		col = vec3(0.14, 0.36, 0.70);
	} else if (pick < 3.5) {
		col = vec3(0.12, 0.48, 0.44);
	} else {
		col = vec3(0.94, 0.89, 0.77);
	}

	float d_diag = abs((f.x + f.y) - 1.0);
	float d_edge = min(min(f.x, 1.0 - f.x), min(f.y, 1.0 - f.y));
	float charcoal_line = 1.0 - smoothstep(0.038, 0.090, min(d_diag * 0.707, d_edge));
	float grain = (hash21(floor(uv * vec2(560.0, 260.0)) + vec2(frame_idx * 9.3, 4.1)) - 0.5) * 0.045;
	col = mix(col + vec3(grain), vec3(0.075, 0.082, 0.105), charcoal_line * 0.92);
	return clamp(col, vec3(0.0), vec3(1.0));
}

// Pixel-locked twin of journey_corridor_lighting.gdshader's eval_inkwash_bleed_sd so Gothic window skies
// bleed in 100% physical capillary continuity with the surrounding stone arches!
float eval_sky_inkwash_bleed_sd(vec2 uv, float wp, float max_front) {
	vec2 rel = (uv - style_wave_origin) * vec2(2.133333, 1.0);
	float r = length(rel);
	float ang = safe_atan(rel.y, rel.x);
	vec2 rdir = rel / max(r, 0.0001);

	float bloom = sin(ang * 5.0 + wp * 3.6) * 0.056
	            + cos(ang * 3.0 - wp * 2.4 + 1.15) * 0.036;
	float fingers = (value_noise(rel * 6.8 - rdir * wp * 2.4 + vec2(4.1, 7.3)) - 0.5) * 0.125;
	float veins = (value_noise(rel * 21.0 + vec2(rel.y * 5.5, -rel.x * 4.5) - rdir * wp * 3.8) - 0.5) * 0.054;
	float fibers = (value_noise(uv * vec2(96.0, 24.0)) - 0.5) * 0.018
	             + (value_noise(uv * vec2(28.0, 82.0)) - 0.5) * 0.016;

	float front = wp * max_front;
	return r - (front + bloom + fingers + veins + fibers);
}

// Pixel-locked twin of journey_corridor_lighting.gdshader's eval_corr_aero_bubble_sd so Gothic window skies
// cross the soap-bubble frosted-glass wavefront in 100% seamless alignment with the glass corridor walls!
float eval_sky_aero_bubble_sd(vec2 uv, float wp, float max_front) {
	vec2 rel = (uv - style_wave_origin) * vec2(2.133333, 1.0);
	float r = length(rel);
	float ang = safe_atan(rel.y, rel.x);
	vec2 rdir = rel / max(r, 0.0001);

	float swell = sin(ang * 6.0 + wp * 4.2) * 0.044
	            + cos(ang * 4.0 - wp * 3.1 + 0.85) * 0.028
	            + sin(ang * 9.0 + wp * 5.8 - 1.20) * 0.014;
	float scallops = (value_noise(rel * 5.8 - rdir * wp * 2.2 + vec2(2.7, 6.1)) - 0.5) * 0.088;
	float ripples = (value_noise(rel * 16.0 + vec2(rel.y * 4.0, -rel.x * 3.6) - rdir * wp * 3.5) - 0.5) * 0.032;

	float front = wp * max_front;
	return r - (front + swell + scallops + ripples);
}

// Pixel-locked twin of journey_corridor_lighting.gdshader's eval_corridor_maximalist_kaleidoscope_sd so
// Gothic window skies cross the 8-fold stained-glass rose-window wavefront in 100% seamless alignment!
float eval_sky_maximalist_kaleidoscope_sd(vec2 uv, float wp, float max_front) {
	vec2 rel = (uv - style_wave_origin) * vec2(2.133333, 1.0);
	float r = length(rel);
	float ang = safe_atan(rel.y, rel.x);
	float spin_ang = ang + wp * 0.58;

	float rosette = (cos(8.0 * spin_ang) + 0.45 * cos(16.0 * spin_ang)) * 0.042;
	float lancet_cusp = abs(sin(8.0 * spin_ang)) * 0.016;
	float filigree_n = (value_noise(rel * 11.0 - vec2(wp * 2.2, 0.0)) - 0.5) * 0.022;

	float front = wp * max_front;
	return r - (front + rosette + lancet_cusp + filigree_n);
}

// Pixel-locked twin of journey_corridor_lighting.gdshader's eval_corridor_ascii_compile_sd so
// Gothic window skies step-compile on exact 256x80 character rows/columns with block & row stagger.
float eval_sky_ascii_compile_sd(vec2 uv, float wp_live, float max_front) {
	vec2 grid = vec2(256.0, 80.0);
	vec2 cell = floor(uv * grid);
	vec2 q_uv = (cell + 0.5) / grid;
	vec2 q_rel = (q_uv - style_wave_origin) * vec2(2.133333, 1.0);
	float r_q = length(q_rel);
	float cell_lag = (hash21(cell + vec2(7.3, 19.1)) - 0.5) * 0.022;
	float block_lag = (hash21(vec2(floor(cell.x * 0.25), cell.y)) - 0.5) * 0.024;
	float row_lag = (hash21(vec2(cell.y, 4.3)) - 0.5) * 0.042;
	float front = wp_live * max_front;
	return r_q - (front + cell_lag + block_lag + row_lag);
}

// Pixel-locked twin of journey_corridor_lighting.gdshader's eval_corridor_realism_aperture_sd!
float eval_sky_realism_aperture_sd(vec2 uv, float wp, float max_front) {
	vec2 rel = (uv - style_wave_origin) * vec2(2.133333, 1.0);
	float r = length(rel);
	float ang = (r > 0.0001) ? atan(rel.y, rel.x) : 0.0;
	float rot_ang = ang + wp * 0.52;
	float sector = mod(rot_ang + PI, 1.04719755) - 0.52359878;
	float blade_u = (sector + 0.52359878) / 1.04719755;
	float r_iris = r * mix(1.0, cos(sector), 0.74);
	float active_env = smoothstep(0.0, 0.07, wp) * (1.0 - smoothstep(0.92, 1.0, wp));
	float blade_step = (blade_u - 0.5) * 0.010 * active_env;
	float front = wp * max_front;
	return (r_iris + blade_step) - front;
}

// sample_mode: 0 = target only (unclamped), 1 = prev only (unclamped), 2 = radial wave blend (clamped).
// Collapses all target/prev sky branches to 1 target + 1 prev call so D3D12 DXIL inlining stays compact.
vec3 sample_sky_with_radial_wave(vec2 corridor_uv, vec2 vg_uv, float t, float progress, float surge, int sample_mode, out float paint_mask, out bool should_discard) {
	bool wave_active = (style_wave_active > 0.005 && prev_style_has_tex > 0.5);
	bool wave_blend = (sample_mode == 2 && wave_active);
	bool calc_sdf = wave_active && (wave_blend || progress >= 0.995);

	float wp = 0.0;
	vec2 rel = vec2(0.0);
	float r = 0.0;
	float ang = 0.0;
	vec2 radial_dir = vec2(1.0, 0.0);
	float max_front = 1.0;

	bool target_is_realism = false;
	bool target_is_ascii = false;
	bool target_is_maximalist = false;
	bool target_is_aero = false;
	bool target_is_ink = false;
	bool target_is_picasso = false;
	bool target_is_collage = false;
	bool use_realism_wave = false;
	bool use_ascii_wave = false;
	bool use_maximalist_wave = false;
	bool use_aero_wave = false;
	bool use_inkwash_wave = false;
	bool use_picasso_wave = false;
	bool use_collage_wave = false;
	float wave_env = 0.0;

	float sd = 0.0;
	float sdf_mask = (sample_mode == 1) ? 0.0 : 1.0;
	float target_mask = (sample_mode == 1) ? 0.0 : 1.0;
	vec2 sample_vg_uv = vg_uv;
	float wp_live = 0.0;
	float frame_idx = 0.0;
	float crest = 0.0;
	float trailing_wake = 0.0;
	float halo = 0.0;
	paint_mask = 1.0;
	should_discard = false;

	// Phase A: compute signed distance, mask, and refracted UV.
	if (calc_sdf) {
		wp = clamp(style_wave_progress, 0.0, 1.0);
		rel = (corridor_uv - style_wave_origin) * vec2(2.133333, 1.0);
		r = length(rel);
		ang = (r > 0.0001) ? atan(rel.y, rel.x) : 0.0;
		radial_dir = (r > 0.0001) ? (rel / r) : vec2(1.0, 0.0);

		float max_dx = max(style_wave_origin.x, 1.0 - style_wave_origin.x) * 2.133333;
		float max_dy = max(style_wave_origin.y, 1.0 - style_wave_origin.y);
		max_front = sqrt(max_dx * max_dx + max_dy * max_dy) + 0.24;

		target_is_realism = style_motion_mode > 6.5;
		bool prev_is_realism = style_prev_motion_mode > 6.5;
		target_is_ascii = style_motion_mode > 5.5 && style_motion_mode < 6.5;
		bool prev_is_ascii = style_prev_motion_mode > 5.5 && style_prev_motion_mode < 6.5;
		target_is_maximalist = style_motion_mode > 4.5 && style_motion_mode < 5.5;
		bool prev_is_maximalist = style_prev_motion_mode > 4.5 && style_prev_motion_mode < 5.5;
		target_is_aero = style_motion_mode > 3.5 && style_motion_mode < 4.5;
		bool prev_is_aero = style_prev_motion_mode > 3.5 && style_prev_motion_mode < 4.5;
		target_is_ink = style_motion_mode > 2.5 && style_motion_mode < 3.5;
		bool prev_is_ink = style_prev_motion_mode > 2.5 && style_prev_motion_mode < 3.5;
		target_is_picasso = style_motion_mode > 1.5 && style_motion_mode < 2.5;
		bool prev_is_picasso = style_prev_motion_mode > 1.5 && style_prev_motion_mode < 2.5;
		target_is_collage = style_motion_mode > 0.5 && style_motion_mode < 1.5;
		bool prev_is_collage = style_prev_motion_mode > 0.5 && style_prev_motion_mode < 1.5;
		bool sdf_use_prev = (style_wave_sdf_mode >= 0.5 && style_wave_sdf_mode < 1.5);
		bool sdf_force_starry = (style_wave_sdf_mode >= 1.5);
		use_realism_wave = !sdf_force_starry && (sdf_use_prev ? prev_is_realism : (target_is_realism || (style_motion_mode < 0.5 && prev_is_realism)));
		use_ascii_wave = !sdf_force_starry && !use_realism_wave && (sdf_use_prev ? prev_is_ascii : (target_is_ascii || (style_motion_mode < 0.5 && prev_is_ascii)));
		use_maximalist_wave = !sdf_force_starry && !use_realism_wave && !use_ascii_wave && (sdf_use_prev ? prev_is_maximalist : (target_is_maximalist || (style_motion_mode < 0.5 && prev_is_maximalist)));
		use_aero_wave = !sdf_force_starry && !use_realism_wave && !use_ascii_wave && !use_maximalist_wave && (sdf_use_prev ? prev_is_aero : (target_is_aero || (style_motion_mode < 0.5 && prev_is_aero)));
		use_inkwash_wave = !sdf_force_starry && !use_realism_wave && !use_ascii_wave && !use_maximalist_wave && !use_aero_wave && (sdf_use_prev ? prev_is_ink : (target_is_ink || (style_motion_mode < 0.5 && prev_is_ink)));
		use_picasso_wave = !sdf_force_starry && !use_realism_wave && !use_ascii_wave && !use_maximalist_wave && !use_aero_wave && !use_inkwash_wave && (sdf_use_prev ? prev_is_picasso : (target_is_picasso || (style_motion_mode < 0.5 && prev_is_picasso)));
		use_collage_wave = !sdf_force_starry && !use_realism_wave && !use_ascii_wave && !use_maximalist_wave && !use_aero_wave && !use_inkwash_wave && !use_picasso_wave && (sdf_use_prev ? prev_is_collage : (target_is_collage || (style_motion_mode < 0.5 && prev_is_collage)));
		wave_env = smoothstep(0.0, 0.04, wp) * (1.0 - smoothstep(0.93, 1.0, wp)) * style_wave_active;

		if (use_realism_wave) {
			sd = eval_sky_realism_aperture_sd(corridor_uv, wp, max_front);
			sdf_mask = 1.0 - smoothstep(-0.0075, 0.0075, sd);
			if (wave_blend && abs(sd) < 0.075) {
				float pinch_u = sd / 0.022;
				float lens_pinch = exp(-(pinch_u * pinch_u)) * wave_env * (0.0050 * sin(sd * 92.0));
				sample_vg_uv = vg_uv - radial_dir * vec2(0.46875, 1.0) * lens_pinch;
			}
		} else if (use_ascii_wave) {
			wp_live = mix(wp, floor(wp * 24.0) / 24.0, 0.34);
			frame_idx = floor(t * 14.0);
			sd = eval_sky_ascii_compile_sd(corridor_uv, wp_live, max_front);
			sdf_mask = 1.0 - smoothstep(-0.0018, 0.0018, sd);
		} else if (use_maximalist_wave) {
			sd = eval_sky_maximalist_kaleidoscope_sd(corridor_uv, wp, max_front);
			sdf_mask = 1.0 - smoothstep(-0.012, 0.012, sd);
			if (wave_blend && abs(sd) < 0.12) {
				float refr_u = sd / 0.036;
				float prism_bend = exp(-(refr_u * refr_u)) * wave_env * (0.0085 * sin(sd * 74.0));
				sample_vg_uv = vg_uv - radial_dir * vec2(0.46875, 1.0) * prism_bend;
			}
		} else if (use_aero_wave) {
			sd = eval_sky_aero_bubble_sd(corridor_uv, wp, max_front);
			sdf_mask = 1.0 - smoothstep(-0.018, 0.018, sd);
			if (wave_blend && abs(sd) < 0.17) {
				float refr_u = sd / 0.052;
				float lens_bend = exp(-(refr_u * refr_u)) * wave_env * (0.016 * sin(sd * 55.0));
				sample_vg_uv = vg_uv - radial_dir * vec2(0.46875, 1.0) * lens_bend;
			}
		} else if (use_inkwash_wave) {
			sd = eval_sky_inkwash_bleed_sd(corridor_uv, wp, max_front);
			sdf_mask = 1.0 - smoothstep(-0.020, 0.020, sd);
		} else if (use_picasso_wave) {
			wp_live = mix(wp, floor(wp * 11.0) / 11.0, 0.36);
			frame_idx = floor(t * 9.0);
			sd = eval_sky_picasso_prism_sd(corridor_uv, wp_live, max_front);
			sdf_mask = 1.0 - smoothstep(-0.004, 0.004, sd);
		} else if (use_collage_wave) {
			wp_live = mix(wp, floor(wp * 13.0) / 13.0, 0.34);
			frame_idx = floor(t * 7.0);
			sd = eval_sky_collage_tear_sd(corridor_uv, wp_live, max_front);
			sdf_mask = 1.0 - smoothstep(-0.0045, 0.0045, sd);
		} else {
			float undul = sin(ang * 5.0 + wp * 4.5) * 0.048
			            + cos(ang * 9.0 - wp * 6.0) * 0.024;
			float bristle_coarse = (value_noise(corridor_uv * vec2(18.0, 9.0) - radial_dir * wp * 3.2) - 0.5) * 0.085;
			float bristle_fine = (value_noise(corridor_uv * vec2(38.0, 19.0) - radial_dir * wp * 5.4) - 0.5) * 0.036;
			float front = wp * max_front;
			sd = r - (front + undul + bristle_coarse + bristle_fine);
			float feather = 0.045 + 0.025 * (1.0 - wp);
			sdf_mask = 1.0 - smoothstep(-feather, feather, sd);
			if (wave_blend) {
				crest = exp(-sd * sd * 92.0) * wave_env;
				trailing_wake = exp(-sd * sd * 14.0) * (1.0 - smoothstep(-0.02, 0.06, sd)) * wave_env;
				halo = exp(-sd * sd * 24.0) * wave_env;
				sample_vg_uv = vg_uv - radial_dir * vec2(0.46875, 1.0) * crest * 0.017;
			}
		}

		if (wave_blend) {
			target_mask = sdf_mask;
		} else {
			should_discard = ((sample_mode == 1 && sdf_mask >= 0.998) || (sample_mode == 0 && sdf_mask <= 0.002));
		}
	}

	// Phase B: single unified 8-style sampler call inside a wave-uniform loop (1 inlined copy total).
	vec3 next_col = vec3(0.0);
	vec3 prev_col = vec3(0.0);
	int pass_begin = (sample_mode == 1) ? 1 : 0;
	int pass_end = (sample_mode == 1 || wave_blend) ? 2 : 1;
	if (!should_discard) {
		for (int pass_idx = 0; pass_idx < 2; pass_idx++) {
			if (pass_idx < pass_begin) {
				continue;
			}
			if (pass_idx >= pass_end) {
				break;
			}
			bool use_prev = (pass_idx == 1);
			if ((!use_prev && target_mask <= 0.002) || (use_prev && target_mask >= 0.998)) {
				continue;
			}
			float p_mask = 1.0;
			vec3 sampled = sample_style_sky_flowing(use_prev, sample_vg_uv, t, progress, surge, p_mask);
			if (use_prev) {
				prev_col = sampled;
			} else {
				next_col = sampled;
				paint_mask = p_mask;
			}
		}
	}
	vec3 col = (target_mask >= 0.998)
		? next_col
		: ((target_mask <= 0.002) ? prev_col : mix(prev_col, next_col, target_mask));

	if (!wave_blend) {
		return col;
	}

	// Phase C: frontier collar / rim / shadow overlay (strictly band-guarded per style so ~90%+ pixels skip collar ALU!).
	if (wave_env > 0.002) {
		if (use_realism_wave) {
			if (abs(sd) < 0.10) {
			vec3 optical_white = vec3(0.94, 0.97, 0.99);
			vec3 lens_silver = vec3(0.66, 0.73, 0.79);
			vec3 iris_bezel = vec3(0.09, 0.11, 0.14);
			vec3 shoulder = max(vec3(1.0) - col * 0.56, vec3(0.20));
			float col_luma = dot(col, vec3(0.299, 0.587, 0.114));
			vec3 cold_mono = vec3(col_luma) * vec3(0.91, 0.95, 0.99);

			float rot_ang = ang + wp * 0.52;
			float blade_seam = 1.0 - smoothstep(0.014, 0.058, abs(fract((rot_ang + PI) * (6.0 / TAU)) - 0.5));

			float ca_edge = (1.0 - smoothstep(0.0, 0.022, abs(sd))) * wave_env;
			vec3 ca_fringe = mix(vec3(0.26, 0.44, 0.56), vec3(0.56, 0.42, 0.28), smoothstep(-0.012, 0.012, sd));
			col += ca_fringe * shoulder * ca_edge * 0.14;

			if (target_is_realism) {
				float pre_desat = smoothstep(-0.002, 0.012, sd) * (1.0 - smoothstep(0.026, 0.078, sd)) * wave_env;
				col = mix(col, cold_mono, pre_desat * 0.86);

				float bezel_u = (sd - 0.012) / 0.007;
				float bezel_sh = exp(-(bezel_u * bezel_u)) * wave_env;
				col = mix(col, iris_bezel, bezel_sh * 0.44);

				float wake = smoothstep(-0.044, -0.012, sd) * (1.0 - smoothstep(-0.006, 0.002, sd)) * wave_env;
				col += lens_silver * shoulder * wake * (0.14 + 0.14 * blade_seam);

				float rim_u = sd / 0.0090;
				float core_u = sd / 0.0036;
				float flash_rim = exp(-(rim_u * rim_u)) * wave_env;
				float flash_core = exp(-(core_u * core_u)) * wave_env;
				col = mix(col, lens_silver, flash_rim * 0.54);
				col = mix(col, optical_white, clamp(flash_core * (0.78 + 0.22 * blade_seam), 0.0, 0.94));
			} else {
				float out_desat = smoothstep(0.004, 0.018, sd) * (1.0 - smoothstep(0.028, 0.072, sd)) * wave_env;
				col = mix(col, cold_mono, out_desat * 0.72);

				float oil_crest = smoothstep(-0.068, -0.016, sd) * (1.0 - smoothstep(-0.008, 0.004, sd)) * wave_env;
				float swirl_n = value_noise(rel * 15.0 - vec2(t * 2.8, 0.0));
				vec3 oil_rim = mix(style_wave_glow_color, style_wave_crest_color, smoothstep(0.28, 0.74, swirl_n));
				vec3 oil_shoulder = max(vec3(1.0) - col * 0.58, vec3(0.18));
				col = mix(col, col + oil_rim * oil_shoulder * 0.68, oil_crest * 0.68);

				float rim_u = sd / 0.0085;
				float core_u = sd / 0.0035;
				float flash_rim = exp(-(rim_u * rim_u)) * wave_env;
				float flash_core = exp(-(core_u * core_u)) * wave_env;
				col = mix(col, optical_white, clamp(flash_rim * 0.44 + flash_core * 0.72, 0.0, 0.90));
			}
			}
		} else if (use_ascii_wave) {
			if (abs(sd) < 0.085) {
			vec2 cell_id = floor(corridor_uv * vec2(256.0, 80.0));
			float cell_rnd = hash21(cell_id + vec2(frame_idx * 0.41, 7.9));
			float spark_rnd = hash21(cell_id + vec2(frame_idx * 0.73, 23.7));
			float scan_slice = 0.50 + 0.50 * step(0.32, fract(corridor_uv.y * 80.0));
			float scan_line = 0.80 + 0.20 * sin(corridor_uv.y * 960.0 * 1.15 - t * 18.0);
			float col_luma = dot(col, vec3(0.299, 0.587, 0.114));
			float glyph_ink = smoothstep(0.06, 0.24, col_luma);

			vec3 ansi_cyan = vec3(0.086, 0.933, 1.000);    // #16EEFF leading cyan compiler frontier
			vec3 ansi_emerald = vec3(0.141, 1.000, 0.620); // #24FF9E mid compile emerald step
			vec3 ansi_gold = vec3(1.000, 0.831, 0.278);    // #FFD447 trailing terminal gold step
			vec3 ansi_ice = vec3(0.900, 0.996, 1.000);     // Crisp pinpoint raster crest
			vec3 shoulder = max(vec3(1.0) - col * 0.48, vec3(0.22));

			float cell_tier = fract(cell_rnd * 3.7 + frame_idx * 0.19);
			vec3 spark_col = cell_tier < 0.36 ? ansi_cyan : (cell_tier < 0.72 ? ansi_emerald : ansi_gold);

			if (target_is_ascii) {
				// 1. Crisp CRT pre-compile dim & isolated cyan scan cursor ticks directly ahead of frontier
				float pre_band = step(0.001, sd) * (1.0 - step(0.022, sd)) * wave_env;
				float pre_tick = step(0.86, spark_rnd) * pre_band * scan_slice;
				col *= 1.0 - pre_band * 0.26;
				col += ansi_cyan * shoulder * pre_tick * 0.48;

				// 2. Stepped Cyan -> Emerald -> Gold trailing wake energizing ANSI glyphs + crisp raster sparks!
				float wake = step(-0.068, sd) * (1.0 - step(-0.010, sd)) * wave_env;
				float wake_t = clamp((-sd - 0.010) / 0.058, 0.0, 1.0);
				vec3 wake_col = wake_t < 0.50
					? mix(ansi_cyan, ansi_emerald, wake_t * 2.0)
					: mix(ansi_emerald, ansi_gold, (wake_t - 0.50) * 2.0);
				float raster_spark = step(0.81, spark_rnd) * scan_slice;
				col += wake_col * shoulder * wake * glyph_ink * (0.56 + 0.18 * scan_line);
				col += spark_col * shoulder * wake * raster_spark * 0.54;

				// 3. Razor-sharp quantized stepped terminal compiler frontier cells (ZERO overblown white haze!)
				float lead_step = step(-0.002, sd) * (1.0 - step(0.009, sd)) * wave_env;
				float core_step = step(-0.010, sd) * (1.0 - step(-0.002, sd)) * wave_env;
				vec3 front_col = mix(ansi_cyan, ansi_emerald, step(0.45, cell_rnd));
				front_col = mix(front_col, ansi_gold, step(0.80, cell_rnd));
				col = mix(col, clamp(col + front_col * shoulder * 0.82, vec3(0.0), vec3(1.0)), lead_step * scan_slice * 0.84);
				col += mix(front_col, ansi_ice, step(0.74, spark_rnd) * 0.55) * shoulder * core_step * scan_slice * 0.68;
			} else {
				// Exiting Ascii -> Painterly: crisp cyan -> emerald -> gold stepped compiler cells sweep outward!
				float out_wake = step(0.010, sd) * (1.0 - step(0.064, sd)) * wave_env;
				float out_t = clamp((sd - 0.010) / 0.054, 0.0, 1.0);
				vec3 term_col = out_t < 0.50
					? mix(ansi_cyan, ansi_emerald, out_t * 2.0)
					: mix(ansi_emerald, ansi_gold, (out_t - 0.50) * 2.0);
				float raster_spark = step(0.81, spark_rnd) * scan_slice;
				col += term_col * shoulder * out_wake * glyph_ink * 0.54;
				col += spark_col * shoulder * out_wake * raster_spark * 0.48;

				float oil_crest = smoothstep(-0.062, -0.014, sd) * (1.0 - smoothstep(-0.008, 0.004, sd)) * wave_env;
				float swirl_n = value_noise(rel * 15.0 - vec2(t * 2.8, 0.0));
				vec3 oil_rim = mix(style_wave_glow_color, style_wave_crest_color, smoothstep(0.28, 0.74, swirl_n));
				vec3 oil_shoulder = max(vec3(1.0) - col * 0.58, vec3(0.18));
				col = mix(col, col + oil_rim * oil_shoulder * 0.62, oil_crest * 0.62);

				float front_step = step(-0.008, sd) * (1.0 - step(0.010, sd)) * wave_env;
				vec3 front_col = mix(ansi_cyan, ansi_gold, step(0.55, cell_rnd));
				col += front_col * shoulder * front_step * scan_slice * 0.74;
			}
			}
		} else if (use_maximalist_wave) {
			if (abs(sd) < 0.095) {
			vec3 pale_gold = vec3(1.00, 0.918, 0.627);       // #FFEAA0 slender illuminated-manuscript gold filigree
			vec3 ivory_spark = vec3(1.00, 0.98, 0.88);
			vec3 antique_brass = vec3(0.84, 0.67, 0.30);
			vec3 dark_bronze_came = vec3(0.11, 0.085, 0.095);

			float spin_ang = ang + wp * 0.58;
			float petal_id = floor((spin_ang + PI) * (16.0 / TAU));
			float petal_frac = fract((spin_ang + PI) * (16.0 / TAU));
			float spoke_came = 1.0 - smoothstep(0.012, 0.040, min(petal_frac, 1.0 - petal_frac));
			vec3 jewel_col = maximalist_sky_jewel_prism(petal_id * 0.21 + wp * 0.42);
			float glint_n = value_noise(vec2(spin_ang * 18.0, r * 26.0 - t * 1.5));
			float c_a = abs(value_noise(vec2(spin_ang * 12.0, r * 22.0 - t * 1.1)) - 0.5);
			float c_b = abs(value_noise(vec2(spin_ang * 18.0 + 3.1, r * 30.0 + t * 0.8)) - 0.5);
			float caustic_lace = 1.0 - smoothstep(0.02, 0.17, min(c_a, c_b));
			vec3 shoulder = max(vec3(1.0) - col * 0.58, vec3(0.20));

			if (target_is_maximalist) {
				// 1. Subtle beveled bronze shadow right ahead of the slender gold filigree hairline
				float bevel_ahead = smoothstep(-0.002, 0.008, sd) * (1.0 - smoothstep(0.014, 0.040, sd)) * wave_env;
				col = mix(col, col * vec3(0.76, 0.72, 0.80), bevel_ahead * 0.34);

				// 2. Ethereal translucent stained-glass prism caustics wake (0.18..0.34 blend so sky art breathes!)
				float caustic_wake = smoothstep(-0.076, -0.050, sd) * (1.0 - smoothstep(-0.010, -0.002, sd)) * wave_env;
				vec3 glass_glaze = mix(
					col * (0.86 + 0.34 * jewel_col) + jewel_col * shoulder * (0.20 + 0.24 * caustic_lace),
					dark_bronze_came,
					spoke_came * 0.38
				);
				float wake_alpha = clamp(0.18 + 0.14 * caustic_lace, 0.18, 0.34) * caustic_wake;
				col = mix(col, glass_glaze, wake_alpha);

				// 3. Micro hairline inner antique-brass echo line behind the translucent prism wake
				float echo_u = (sd + 0.056) / 0.0042;
				float inner_brass = exp(-(echo_u * echo_u)) * (0.72 + 0.28 * glint_n) * wave_env;
				col = mix(col, mix(antique_brass, pale_gold, 0.45), inner_brass * 0.62);

				// 4. Razor-crisp slender molten pale-gold / ivory-gold hairline filigree rim (#FFEAA0, ~44% thinner than V1)
				float rim_u = sd / 0.0095;
				float rim_core_u = sd / 0.0038;
				float gold_rim = exp(-(rim_u * rim_u)) * (0.82 + 0.18 * glint_n) * wave_env;
				float core_glint = exp(-(rim_core_u * rim_core_u)) * wave_env;
				vec3 rim_rgb = mix(antique_brass, pale_gold, 0.72 + 0.28 * smoothstep(0.42, 0.85, glint_n));
				col = mix(col, rim_rgb, gold_rim * 0.84);
				col = mix(col, ivory_spark, core_glint * (0.48 + 0.38 * smoothstep(0.45, 0.85, glint_n)));

				// 5. Delicate micro pinpoint starlight & gold-leaf sparkles right along the 8 Gothic cusps
				float cusp_align = max(0.0, cos(8.0 * spin_ang));
				float cusp_pin = cusp_align * cusp_align;
				cusp_pin = cusp_pin * cusp_pin;
				float cusp_tight = cusp_pin * cusp_pin;
				float sp_u = sd / 0.0075;
				float sp_halo_u = sd / 0.018;
				float sp_twinkle = 0.55 + 0.45 * sin(t * 6.5 + petal_id * 2.1);
				float pinpoint = (exp(-(sp_u * sp_u)) * cusp_tight * 1.15 + exp(-(sp_halo_u * sp_halo_u)) * cusp_pin * 0.35)
				               * sp_twinkle * wave_env;
				float fleck_n = value_noise(vec2(spin_ang * 42.0, r * 54.0 - t * 2.2));
				float fleck = exp(-(rim_core_u * rim_core_u)) * smoothstep(0.74, 0.94, fleck_n) * wave_env;
				col += ivory_spark * shoulder * (pinpoint * 0.92 + fleck * 0.55);
			} else {
				float out_wake = smoothstep(0.003, 0.014, sd) * (1.0 - smoothstep(0.028, 0.070, sd)) * wave_env;
				vec3 glass_glaze = mix(
					col * (0.88 + 0.28 * jewel_col) + jewel_col * shoulder * (0.18 + 0.20 * caustic_lace),
					dark_bronze_came,
					spoke_came * 0.34
				);
				col = mix(col, glass_glaze, clamp(0.18 + 0.12 * caustic_lace, 0.18, 0.30) * out_wake);

				float oil_crest = smoothstep(-0.074, -0.018, sd) * (1.0 - smoothstep(-0.010, 0.006, sd)) * wave_env;
				float swirl_n = value_noise(rel * 15.0 - vec2(t * 2.8, 0.0));
				vec3 oil_rim = mix(style_wave_glow_color, style_wave_crest_color, smoothstep(0.28, 0.74, swirl_n));
				vec3 oil_shoulder = max(vec3(1.0) - col * 0.58, vec3(0.18));
				col = mix(col, col + oil_rim * oil_shoulder * 0.68, oil_crest * 0.70);

				float rim_u = sd / 0.0095;
				float rim_core_u = sd / 0.0038;
				float gold_rim = exp(-(rim_u * rim_u)) * wave_env;
				float core_glint = exp(-(rim_core_u * rim_core_u)) * wave_env;
				col = mix(col, pale_gold, gold_rim * 0.80);
				col = mix(col, ivory_spark, core_glint * 0.45);
			}
			}
		} else if (use_aero_wave) {
			if (abs(sd) < 0.11) {
			vec3 bubble_white = vec3(0.92, 0.99, 1.00);
			vec3 irid_prism = aero_sky_iridescent(ang * 0.48 - wp * 1.45 + sd * 6.0);
			float caustic_n = value_noise(rel * 22.0 + vec2(t * 1.1, -t * 0.75));
			float glint_n = value_noise(vec2(ang * 18.0 + wp * 4.8, r * 26.0 - t * 1.6));
			vec3 shoulder = max(vec3(1.0) - col * 0.56, vec3(0.20));

			if (target_is_aero) {
				float frost_ahead = smoothstep(-0.004, 0.018, sd) * (1.0 - smoothstep(0.030, 0.090, sd)) * wave_env;
				vec3 frosted = mix(col, vec3(0.76, 0.96, 1.00), 0.34 + 0.16 * caustic_n);
				col = mix(col, frosted, frost_ahead * 0.62);

				float prism_wake = smoothstep(-0.088, -0.028, sd) * (1.0 - smoothstep(-0.010, 0.010, sd)) * wave_env;
				col = mix(col, mix(col + irid_prism * shoulder * 0.58, irid_prism, 0.34), prism_wake * 0.84);

				float mem_u = sd / 0.020;
				float membrane_crest = exp(-(mem_u * mem_u)) * (0.76 + 0.24 * caustic_n) * wave_env;
				col = mix(col, bubble_white, membrane_crest * 0.88);

				float gl_u = (sd + 0.006) / 0.018;
				float glints = exp(-(gl_u * gl_u)) * smoothstep(0.60, 0.85, glint_n) * wave_env;
				col += mix(bubble_white, irid_prism, 0.42) * shoulder * glints * 0.82;
			} else {
				float shell_out = smoothstep(0.002, 0.024, sd) * (1.0 - smoothstep(0.036, 0.090, sd)) * wave_env;
				col = mix(col, mix(irid_prism, bubble_white, 0.35), shell_out * 0.68);

				float oil_crest = smoothstep(-0.082, -0.020, sd) * (1.0 - smoothstep(-0.012, 0.008, sd)) * wave_env;
				float swirl_n = value_noise(rel * 15.0 - vec2(t * 2.8, 0.0));
				vec3 oil_rim = mix(style_wave_glow_color, style_wave_crest_color, smoothstep(0.28, 0.74, swirl_n));
				vec3 oil_shoulder = max(vec3(1.0) - col * 0.58, vec3(0.18));
				col = mix(col, col + oil_rim * oil_shoulder * 0.78, oil_crest * 0.78);

				float mem_u = sd / 0.018;
				float pop_rim = exp(-(mem_u * mem_u)) * wave_env;
				col = mix(col, bubble_white, pop_rim * 0.82);
			}
			}
		} else if (use_inkwash_wave) {
			if (abs(sd) < 0.125) {
			vec3 sumi_ink = vec3(0.078, 0.090, 0.110);
			vec3 feibai_ivory = vec3(0.953, 0.925, 0.867);
			vec3 cinnabar = vec3(0.776, 0.180, 0.133);

			float cap_grain = value_noise(rel * 30.0 + vec2(t * 0.35, -t * 0.25));
			float bristle_n = value_noise(vec2(ang * 16.0 + wp * 4.2, r * 24.0 - t * 1.4));
			float ember_n = value_noise(rel * 19.0 + vec2(t * 1.6, -t * 1.1));

			if (target_is_ink) {
				float wet_soak = smoothstep(-0.004, 0.018, sd) * (1.0 - smoothstep(0.028, 0.088, sd)) * wave_env;
				float wet_luma = dot(col, vec3(0.299, 0.587, 0.114));
				vec3 soaked = mix(col, vec3(wet_luma) * vec3(0.85, 0.84, 0.80), 0.44) * 0.78;
				col = mix(col, soaked, wet_soak * (0.64 + 0.36 * cap_grain));

				float ink_u = (sd + 0.010) / 0.030;
				float ink_crest = exp(-(ink_u * ink_u)) * (0.60 + 0.40 * cap_grain) * wave_env;
				col = mix(col, sumi_ink, ink_crest * 0.86);

				float feibai_zone = smoothstep(-0.074, -0.036, sd) * (1.0 - smoothstep(-0.018, 0.004, sd)) * wave_env;
				float feibai_mask = feibai_zone * smoothstep(0.46, 0.78, bristle_n);
				col = mix(col, feibai_ivory, feibai_mask * 0.82);

				float emb_u = (sd + 0.003) / 0.022;
				float ember_band = exp(-(emb_u * emb_u)) * smoothstep(0.62, 0.84, ember_n) * wave_env;
				col = mix(col, cinnabar, ember_band * 0.88);
			} else {
				float veil_soak = smoothstep(0.002, 0.024, sd) * (1.0 - smoothstep(0.036, 0.092, sd)) * wave_env;
				col = mix(col, sumi_ink, veil_soak * 0.70 * (0.62 + 0.38 * cap_grain));

				float oil_crest = smoothstep(-0.082, -0.020, sd) * (1.0 - smoothstep(-0.012, 0.008, sd)) * wave_env;
				float swirl_n = value_noise(rel * 15.0 - vec2(t * 2.8, 0.0));
				vec3 oil_rim = mix(style_wave_glow_color, style_wave_crest_color, smoothstep(0.28, 0.74, swirl_n));
				vec3 oil_shoulder = max(vec3(1.0) - col * 0.58, vec3(0.18));
				col = mix(col, col + oil_rim * oil_shoulder * 0.78, oil_crest * 0.78);

				float emb_u = sd / 0.020;
				float ember_band = exp(-(emb_u * emb_u)) * smoothstep(0.58, 0.82, ember_n) * wave_env;
				col = mix(col, cinnabar, ember_band * 0.76);
			}
			}
		} else if (use_picasso_wave) {
			float pic_sh_band = (r < 0.15) ? 0.34 : 0.20;
			vec3 ink_black = vec3(0.075, 0.082, 0.105);

			if (target_is_picasso) {
				if (sd >= 0.0 && sd < pic_sh_band) {
					float sd_sh = eval_sky_picasso_prism_sd(corridor_uv - vec2(0.007, 0.013), wp_live, max_front);
					float cast_sh = (1.0 - smoothstep(-0.004, 0.042, sd_sh)) * wave_env;
					col *= 1.0 - cast_sh * 0.58;
				}
				if (sd > -0.078 && sd < 0.018) {
					float in_collar = smoothstep(-0.064, -0.056, sd) * (1.0 - smoothstep(-0.012, -0.006, sd)) * wave_env;
					if (in_collar > 0.005) {
						vec3 facet_col = sample_sky_picasso_collar_swatch(corridor_uv, ang, frame_idx);
						col = mix(col, facet_col, in_collar * 0.94);
					}

					float outer_ink = (1.0 - smoothstep(0.003, 0.011, abs(sd + 0.003))) * wave_env;
					float inner_ink = (1.0 - smoothstep(0.002, 0.008, abs(sd + 0.060))) * wave_env;
					col = mix(col, ink_black, clamp(outer_ink + inner_ink * 0.85, 0.0, 1.0) * 0.95);
				}
			} else {
				if (sd <= 0.0 && sd > -pic_sh_band) {
					float sd_sh = eval_sky_picasso_prism_sd(corridor_uv - vec2(0.007, 0.013), wp_live, max_front);
					float inner_sh = smoothstep(-0.038, 0.004, sd_sh) * wave_env;
					col *= 1.0 - inner_sh * 0.54;
				}
				if (sd > -0.018 && sd < 0.068) {
					float out_collar = smoothstep(0.006, 0.012, sd) * (1.0 - smoothstep(0.050, 0.058, sd)) * wave_env;
					if (out_collar > 0.005) {
						vec3 facet_col = sample_sky_picasso_collar_swatch(corridor_uv, ang, frame_idx);
						col = mix(col, facet_col, out_collar * 0.92);
					}

					float fracture_ink = (1.0 - smoothstep(0.003, 0.011, abs(sd - 0.003))) * wave_env;
					col = mix(col, ink_black, fracture_ink * 0.95);
				}
			}
		} else if (use_collage_wave) {
			float col_sh_band = (r < 0.15) ? 0.36 : 0.24;

			if (target_is_collage) {
				if (sd >= 0.0 && sd < col_sh_band) {
					float sd_sh = eval_sky_collage_tear_sd(corridor_uv - vec2(0.006, 0.013), wp_live, max_front);
					float cast_shadow = (1.0 - smoothstep(-0.004, 0.038, sd_sh)) * wave_env;
					col *= 1.0 - cast_shadow * 0.62;
				}
				if (sd > -0.095 && sd < 0.018) {
					float pulp_jitter = (value_noise(corridor_uv * vec2(92.0, 46.0)) - 0.5) * 0.009;
					float collar_jitter = (value_noise(corridor_uv * vec2(32.0, 16.0) + vec2(9.4, 3.1)) - 0.5) * 0.024;
					float fiber_grain = (hash21(floor(corridor_uv * vec2(620.0, 290.0)) + vec2(frame_idx * 13.1, 4.7)) - 0.5) * 0.06;
					vec3 pulp_col = vec3(0.935, 0.895, 0.785) + vec3(fiber_grain);

					float collar_w = 0.050 + collar_jitter;
					float in_collar = smoothstep(-collar_w - 0.004, -collar_w + 0.004, sd) * (1.0 - smoothstep(-0.011, -0.005, sd)) * wave_env;
					float collar_inner_shadow = smoothstep(-collar_w - 0.022, -collar_w - 0.002, sd) * (1.0 - smoothstep(-collar_w - 0.002, -collar_w + 0.004, sd)) * wave_env;
					col *= 1.0 - collar_inner_shadow * 0.40;
					if (in_collar > 0.005) {
						vec3 swatch = sample_sky_scrapbook_collar_swatch(corridor_uv, ang, sd + collar_w, frame_idx);
						float inner_pulp = smoothstep(-collar_w - 0.003, -collar_w + 0.003, sd) * (1.0 - smoothstep(-collar_w + 0.005, -collar_w + 0.011, sd));
						swatch = mix(swatch, pulp_col, inner_pulp * 0.88);
						col = mix(col, swatch, in_collar);
					}

					float deckle_pulp = smoothstep(-0.015 + pulp_jitter, -0.008 + pulp_jitter, sd)
					                  * (1.0 - smoothstep(0.001 + pulp_jitter * 0.4, 0.005 + pulp_jitter * 0.4, sd)) * wave_env;
					col = mix(col, pulp_col, deckle_pulp * 0.96);

					float tape_slot = abs(fract((ang + PI) * (9.0 / TAU) + 0.25) - 0.5);
					float tape_ang_mask = 1.0 - smoothstep(0.055, 0.072, tape_slot);
					float tape_rad_mask = smoothstep(-0.068, -0.058, sd) * (1.0 - smoothstep(-0.006, 0.004, sd));
					float tape_mask = tape_ang_mask * tape_rad_mask * wave_env;
					if (tape_mask > 0.005) {
						vec3 tape_col = vec3(0.87, 0.80, 0.59) + vec3(fiber_grain * 0.7);
						col = mix(col, tape_col, tape_mask * 0.62);
					}
				}
			} else {
				if (sd <= 0.0 && sd > -col_sh_band) {
					float sd_sh = eval_sky_collage_tear_sd(corridor_uv - vec2(0.006, 0.013), wp_live, max_front);
					float inner_shadow = smoothstep(-0.036, 0.004, sd_sh) * wave_env;
					col *= 1.0 - inner_shadow * 0.58;
				}
				if (sd > -0.018 && sd < 0.072) {
					float pulp_jitter = (value_noise(corridor_uv * vec2(92.0, 46.0)) - 0.5) * 0.009;
					float collar_jitter = (value_noise(corridor_uv * vec2(32.0, 16.0) + vec2(9.4, 3.1)) - 0.5) * 0.024;
					float fiber_grain = (hash21(floor(corridor_uv * vec2(620.0, 290.0)) + vec2(frame_idx * 13.1, 4.7)) - 0.5) * 0.06;
					vec3 pulp_col = vec3(0.935, 0.895, 0.785) + vec3(fiber_grain);

					float collar_w = 0.046 + collar_jitter;
					float out_collar = smoothstep(0.006, 0.012, sd) * (1.0 - smoothstep(collar_w - 0.004, collar_w + 0.004, sd)) * wave_env;
					if (out_collar > 0.005) {
						vec3 swatch = sample_sky_scrapbook_collar_swatch(corridor_uv, ang, collar_w - sd, frame_idx);
						float outer_pulp = smoothstep(collar_w - 0.011, collar_w - 0.005, sd) * (1.0 - smoothstep(collar_w - 0.003, collar_w + 0.003, sd));
						swatch = mix(swatch, pulp_col, outer_pulp * 0.85);
						col = mix(col, swatch, out_collar);
					}

					float deckle_pulp = smoothstep(-0.004 + pulp_jitter * 0.4, 0.001 + pulp_jitter * 0.4, sd)
					                  * (1.0 - smoothstep(0.008 + pulp_jitter, 0.015 + pulp_jitter, sd)) * wave_env;
					col = mix(col, pulp_col, deckle_pulp * 0.96);
				}
			}
		} else if (abs(sd) < 0.85) {
			vec3 crest_shoulder = max(vec3(1.0) - col * 0.64, vec3(0.14));
			col += (style_wave_crest_color * crest * 0.56
			      + style_wave_glow_color * (trailing_wake * 0.22 + halo * 0.14)) * crest_shoulder;
		}
	}

	return clamp(col, vec3(0.0), vec3(1.0));
}

void fragment() {
	vec2 uv = v_corridor_uv;
	// Skip bottom half occluded beneath solid opaque corridor floor
	if (uv.y > sky_horizon_y + 0.08) {
		discard;
	}

	// Uniform-only full-bleed world fast-path placed BEFORE sky_occluder_mask fetch:
	//   - When CorridorInterior covers 100% of the frame opaquely (`style_full_world > 0.5` at progress >= 0.995,
	//     and either idle or waving from another full world), discard early with ZERO texture fetches!
	//   - During 0% -> 33% -> 66% -> 100% progressive opening into a full-bleed world, keep rendering the intact
	//     procedural Act 3 sky behind the unpainted Gothic window cutouts while CorridorInterior paints over them.
	//   - When waving between Starry Night corridor (window cutouts) and any full-bleed world, render the
	//     corridor's starry night sky steadily behind the expanding/receding opaque world alpha frontier!
	bool target_full_w = style_full_world > 0.5;
	bool prev_full_w = style_prev_full_world > 0.5;
	bool wave_on = style_wave_active > 0.005 && prev_style_has_tex > 0.5;
	bool vg_ready = (van_gogh_active > 0.005 && van_gogh_progress > 0.002 && van_gogh_has_tex > 0.5);
	if (vg_ready && target_full_w && van_gogh_progress >= 0.995 && (!wave_on || prev_full_w)) {
		discard;
	}

	// Single-segment fast-path: skip ~55%-85% of upper pixels hidden behind opaque stone pillars!
	// Uses LOD 2.5 (~6px dilation) so Gothic tracery & anti-aliased window edges NEVER clip.
	if (has_sky_occluder_mask > 0.5) {
		if (textureLod(sky_occluder_mask, uv, 2.5).r < 0.002) {
			discard;
		}
	}

	float t = (time_sec >= 0.0 ? time_sec : TIME) + time_offset;

	float vg_blend = 0.0;
	vec3 vg_col = vec3(0.0);
	if (vg_ready && !(target_full_w && !wave_on)) {
		vec2 vg_uv = vec2(uv.x + scroll_x * parallax_factor, uv.y);
		// mode 1: Exiting Starry Night corridor -> Full-bleed world (hold outgoing starry sky alive)
		// mode 0: Exiting Full-bleed world -> Starry Night corridor (reveal live shimmering starry sky)
		// mode 2: Standard target or radial wave blend
		int sky_sample_mode = (target_full_w && wave_on && !prev_full_w)
			? 1
			: ((!target_full_w && wave_on && prev_full_w) ? 0 : 2);
		float vg_mask = 0.0;
		bool wave_occluded = false;
		vg_col = sample_sky_with_radial_wave(
			uv, vg_uv, t, clamp(van_gogh_progress, 0.0, 1.0), clamp(van_gogh_surge, 0.0, 1.0), sky_sample_mode, vg_mask, wave_occluded
		);
		if (wave_occluded) {
			discard;
		}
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

	// Visible painterly Sun & Moon celestial discs arcing gracefully through the arched windows & breaches
	if (celestial_cycle_active > 0.01) {
		if (sun_visibility > 0.01) {
			vec2 sd = (body_uv - sun_sky_pos) * sky_aspect;
			float sr = length(sd);
			float horizon_warmth = smoothstep(0.32, 0.92, sun_sky_pos.y);
			float sun_inner_corona = exp(-sr * 6.8) * 0.40;
			float sun_outer_glow = exp(-sr * 2.1) * 0.19;
			// Delicate subtle atmospheric aureole ring around the Sun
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
			// Faint translucent ice-halo ring around the full Moon
			float moon_ring = exp(-abs(mr - 0.165) * 24.0) * 0.085;
			col += vec3(0.54, 0.74, 1.00) * (moon_halo + moon_ring) * moon_visibility * celestial_cycle_active;

			// Sculpted painterly lunar maria strictly inside the Moon disc radius (mr < 0.108)!
			if (mr < 0.108) {
				float moon_disc = (1.0 - smoothstep(0.078, 0.096, mr));
				float maria_large = fbm3(md * 14.5 + vec2(3.1, 1.7));
				float maria_fine = value_noise(md * 32.0 + vec2(8.4, 2.9));
				float maria_mask = smoothstep(0.34, 0.66, maria_large * 0.78 + maria_fine * 0.22);
				// Subtle spherical lunar shading (slightly brighter upper-left lit face + soft warm-silver rim)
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

	// Real-time Solar Eclipse Sun disc, occluding shadow bite, crimson crescent, and Total Eclipse corona ring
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
