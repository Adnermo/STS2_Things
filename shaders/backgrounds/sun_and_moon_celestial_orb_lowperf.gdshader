shader_type canvas_item;
render_mode unshaded, blend_mix;

// Low-perf "Sun and Moon" (“日与月”) — Tri-Phase 3D Rotating Celestial Spheres (Moon / Sun / Total Solar Eclipse).
// Preserves equirectangular Moon/Sun sampling, Silver/Frost/Blood & Dawn/Day/Scorch/Zenith grading,
// eclipse overlap bite, Diamond Ring & 4-point spikes, curved dipole corona streamers, and exact horizon seam;
// eliminates 5-tap Moon bump finite differencing (5 -> 1 tap), trims Sun to 1 tap, and trims ang_noise chains.

uniform sampler2D moon_tex : hint_default_black, repeat_enable, filter_linear_mipmap;
uniform sampler2D sun_tex : hint_default_black, repeat_enable, filter_linear_mipmap;
uniform sampler2D sky_occluder_mask : hint_default_white, repeat_disable, filter_linear_mipmap;
uniform float has_sky_occluder_mask = 0.0;
uniform float mobile_mode = 0.0;
uniform vec2 uv_y_range = vec2(0.0, 1.0);

uniform highp float time_sec = -1.0;
uniform highp float travel_offset = 0.0;
uniform float motion_direction = 1.0;

uniform float sea_horizon_y : hint_range(0.16, 0.36) = 0.295;
uniform float tide_level : hint_range(0.0, 1.0) = 0.33;
uniform float tide_surge_lift : hint_range(-0.25, 1.0) = 0.0;

// Phase 1 — Moon uniforms
uniform float moon_rise_progress : hint_range(0.0, 1.0) = 1.0;
uniform vec2 moon_center_uv = vec2(0.50, 0.150);
uniform float moon_radius_y : hint_range(0.06, 0.26) = 0.130;
uniform float moon_spin = 0.72;
uniform float moon_luminance : hint_range(0.5, 3.4) = 1.0;
uniform float blood_moon_mix : hint_range(0.0, 1.0) = 0.0;
uniform float frost_chill_mix : hint_range(0.0, 1.0) = 0.0;
uniform float tide_pulse : hint_range(0.0, 1.0) = 0.0;

// Phase 2 — Colossal Sun uniforms
uniform float dawn_progress : hint_range(0.0, 1.0) = 0.0;
uniform float sun_daylight_mix : hint_range(0.0, 1.0) = 0.0;
uniform float sun_rise_progress : hint_range(0.0, 1.0) = 0.0;
uniform vec2 sun_center_uv = vec2(0.50, 0.515);
uniform float sun_radius_y : hint_range(0.08, 0.28) = 0.174;
uniform float sun_spin = 0.14;
uniform float sun_luminance : hint_range(0.6, 3.6) = 1.0;
uniform float zenith_blaze_mix : hint_range(0.0, 1.0) = 0.0;
uniform float solar_scorch_mix : hint_range(0.0, 1.0) = 0.0;
uniform float flare_pulse : hint_range(0.0, 1.0) = 0.0;
uniform float flare_intensity : hint_range(0.0, 1.0) = 0.0;
uniform float flare_hit_pulse : hint_range(0.0, 1.0) = 0.0;

// Phase 3 — Total Solar Eclipse uniforms
uniform float eclipse_mix : hint_range(0.0, 1.0) = 0.0;
uniform float eclipse_warning : hint_range(0.0, 1.0) = 0.0;
uniform float diamond_ring_pulse : hint_range(0.0, 1.0) = 0.0;
uniform float syzygy_level : hint_range(0.0, 1.0) = 0.0;
uniform float eclipse_melt_mix : hint_range(0.0, 1.0) = 0.0;

uniform float strike_pulse : hint_range(0.0, 1.0) = 0.0;
uniform float hurt_flash : hint_range(0.0, 1.0) = 0.0;
uniform float moon_hurt_flash : hint_range(0.0, 1.0) = 0.0;
uniform float sun_hurt_flash : hint_range(0.0, 1.0) = 0.0;

uniform float pole_spacing = 0.62;
uniform float pole_opacity : hint_range(0.0, 1.0) = 0.86;
uniform float viaduct_y : hint_range(0.38, 0.56) = 0.448;
uniform float viaduct_strength : hint_range(0.0, 1.0) = 0.82;

const float PI_VAL = 3.14159265359;
const float TAU_VAL = 6.28318530718;

float hash21(vec2 p) {
	p = fract(p * vec2(127.1, 311.7));
	p += dot(p, p + 34.53);
	return fract(p.x * p.y);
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

float ang_noise(float ang, float freq, float phase) {
	return vnoise(vec2(cos(ang), sin(ang)) * freq + vec2(phase, -phase * 0.63));
}

float safe_atan(float y, float x) {
	return (length(vec2(x, y)) > 1e-4) ? atan(y, x) : 0.0;
}

float pow4(float x) {
	float x2 = x * x;
	return x2 * x2;
}

float pow8(float x) {
	float x4 = pow4(x);
	return x4 * x4;
}

// Fast Diamond Ring + Baily's Beads + 4-point astronomical diffraction spikes
vec4 eval_diamond_ring(vec2 p, float rn, float ang, vec2 dir, float intensity, float t, float spin_val, bool is_mobile) {
	if (intensity <= 0.003 || rn > 2.80) {
		return vec4(0.0);
	}
	float arc_dot = dot(p / max(rn, 0.0001), dir);
	float arc_w = smoothstep(0.58, 0.97, arc_dot);

	float valley;
	if (is_mobile) {
		valley = smoothstep(0.32, 0.88, 0.5 + 0.30 * sin(ang * 31.0 + 1.1) + 0.20 * cos(ang * 53.0 - 0.7));
	} else {
		float limb_h = textureLod(moon_tex, vec2(fract(ang / TAU_VAL + 0.5 + spin_val), clamp(0.5 + 0.34 * sin(ang), 0.05, 0.95)), 1.0).a;
		valley = smoothstep(0.46, 0.88, (1.0 - limb_h) * 0.82 + 0.24 * (0.5 + 0.5 * sin(ang * 31.0 + 1.1)));
	}
	float beads = exp(-abs(rn - 1.004) * 72.0) * arc_w * valley * (0.90 + 0.24 * sin(t * 7.5 + ang * 19.0));
	float ring_band = exp(-abs(rn - 1.003) * 64.0) * (arc_w * arc_w);

	vec2 dp = p - dir * 1.006;
	float jd = length(dp);
	float jewel_core = exp(-jd * 22.0) * 1.68 + exp(-jd * 6.2) * 0.54 + exp(-jd * 2.4) * 0.14;

	// 4-point diffraction spikes tilted 18 deg (+ secondary diagonal ticks on Desktop LowPerf)
	const float cs1 = 0.9510565;
	const float sn1 = 0.3090170;
	vec2 dp1 = vec2(dp.x * cs1 - dp.y * sn1, dp.x * sn1 + dp.y * cs1);
	float spike_h = exp(-abs(dp1.y) * 86.0 - abs(dp1.x) * 1.48);
	float spike_v = exp(-abs(dp1.x) * 86.0 - abs(dp1.y) * 1.48);
	float spike_d = 0.0;
	if (!is_mobile) {
		const float cs2 = 0.7071068;
		vec2 dp2 = vec2((dp1.x - dp1.y) * cs2, (dp1.x + dp1.y) * cs2);
		spike_d = (exp(-abs(dp2.y) * 102.0) * exp(-abs(dp2.x) * 3.5)
			+ exp(-abs(dp2.x) * 102.0) * exp(-abs(dp2.y) * 3.5)) * 0.38;
	}
	float spikes = (spike_h + spike_v + spike_d) * (1.0 - smoothstep(0.0, 2.45, jd));

	float raw_e = (jewel_core + spikes * 1.24 + beads * 1.25 + ring_band * 0.58) * intensity;
	float total_e = raw_e / (1.0 + raw_e * 0.34);

	vec3 col = mix(vec3(0.86, 0.90, 1.00), vec3(1.00, 0.88, 0.58), clamp(ring_band * 0.85 + beads * 0.95 + jewel_core * 0.40, 0.0, 1.0));
	col = mix(col, vec3(1.00, 0.99, 0.96), clamp(jewel_core * 0.85 + spikes * 0.82 + beads * 0.72, 0.0, 1.0));
	return vec4(col, clamp(total_e * 0.92, 0.0, 0.97));
}

void fragment() {
	vec2 full_uv = vec2(UV.x, mix(uv_y_range.x, uv_y_range.y, UV.y));
	bool is_mobile = (mobile_mode >= 0.5);
	bool skip_pixel = (full_uv.y > 0.54);
	if (!skip_pixel && has_sky_occluder_mask > 0.5) {
		if (textureLod(sky_occluder_mask, full_uv, 2.5).r < 0.002) {
			skip_pixel = true;
		}
	}

	highp float t = (time_sec >= 0.0 ? time_sec : TIME);
	highp float travel = travel_offset * motion_direction;
	float tf = float(mod(t, 1024.0));
	float rise = clamp(moon_rise_progress, 0.0, 1.0);
	float lum = clamp(moon_luminance, 0.5, 3.4);
	float blood = clamp(blood_moon_mix, 0.0, 1.0);
	float frost = clamp(frost_chill_mix, 0.0, 1.0);

	float srise = clamp(sun_rise_progress, 0.0, 1.0);
	float slum = clamp(sun_luminance, 0.6, 3.6);
	float zenith_b = clamp(zenith_blaze_mix, 0.0, 1.0);
	float scorch = clamp(solar_scorch_mix, 0.0, 1.0);
	float day = clamp(sun_daylight_mix, 0.0, 1.0);

	float ecl = clamp(eclipse_mix, 0.0, 1.0);
	float ewarn = clamp(eclipse_warning, 0.0, 1.0) * (1.0 - ecl);
	float dring = clamp(diamond_ring_pulse, 0.0, 1.0);
	float syz = clamp(syzygy_level, 0.0, 1.0);
	float emelt = clamp(eclipse_melt_mix, 0.0, 1.0);
	float eff_m_hurt = clamp(max(hurt_flash, moon_hurt_flash), 0.0, 1.0);
	float eff_s_hurt = clamp(max(hurt_flash, sun_hurt_flash), 0.0, 1.0);

	float day_settle = smoothstep(0.0, 0.85, max(dawn_progress, day)) * 0.022;
	float eff_horizon = sea_horizon_y + day_settle - tide_level * 0.012 * (1.0 - day * (1.0 - ecl)) - tide_surge_lift * 0.036;
	float surge_p = max(0.0, tide_surge_lift);
	highp float we_p1 = mod(travel * 2.4 - t * 1.5, TAU_VAL);
	highp float we_p2 = mod(-travel * 1.4 - t * 2.2, TAU_VAL);
	float wave_line = eff_horizon
		+ sin(full_uv.x * 24.0 + float(we_p1)) * (0.0014 + 0.0036 * surge_p)
		+ sin(full_uv.x * 13.5 + float(we_p2)) * (0.0042 * surge_p);

	vec2 aspect = vec2(2.133333, 1.0);

	// Moon spherical equirectangular projection & seamless derivatives
	vec2 rel = (full_uv - moon_center_uv) * aspect;
	float breathe = 1.0 + 0.007 * sin(tf * 1.15) * (1.0 - ecl * 0.65) - 0.016 * eff_m_hurt * sin(eff_m_hurt * PI_VAL);
	float eff_radius = max(moon_radius_y * breathe, 0.01);
	vec2 p = rel / eff_radius;
	float rn = length(p);

	float pz_raw = 0.0;
	vec3 n_tilt = vec3(0.0, 0.0, 1.0);
	float lat = 0.0;
	float u_wrap = 0.0;
	float v_coord = 0.5;
	vec2 grad_x = vec2(0.0);
	vec2 grad_y = vec2(0.0);
	if (rise > 0.002) {
		float r2_clamped = min(dot(p, p), 0.9992);
		pz_raw = sqrt(max(0.0, 1.0 - r2_clamped));
		n_tilt.x = p.x * 0.99144 - p.y * 0.13053;
		float y_roll = p.x * 0.13053 + p.y * 0.99144;
		n_tilt.y = y_roll * 0.99692 - pz_raw * 0.07846;
		n_tilt.z = y_roll * 0.07846 + pz_raw * 0.99692;
		n_tilt = normalize(n_tilt);

		float lon = safe_atan(n_tilt.x, n_tilt.z);
		lat = asin(clamp(-n_tilt.y, -1.0, 1.0));
		u_wrap = fract(lon / TAU_VAL + 0.5 + moon_spin);
		v_coord = clamp(0.5 - lat / PI_VAL, 0.008, 0.992);

		float du_dx = dFdx(u_wrap);
		du_dx -= round(du_dx);
		float du_dy = dFdy(u_wrap);
		du_dy -= round(du_dy);
		grad_x = vec2(du_dx, dFdx(v_coord));
		grad_y = vec2(du_dy, dFdy(v_coord));
	}

	// Sun spherical equirectangular projection & seamless derivatives
	vec2 srel = (full_uv - sun_center_uv) * aspect;
	float sbreathe = 1.0 + 0.008 * sin(tf * 1.45) * (1.0 - ecl * 0.65) + 0.028 * zenith_b - 0.014 * eff_s_hurt * sin(eff_s_hurt * PI_VAL);
	float seff_radius = max(sun_radius_y * sbreathe, 0.01);
	vec2 sp = srel / seff_radius;
	float srn = length(sp);

	float spz_raw = 0.0;
	float su_wrap = 0.0;
	float sv_coord = 0.5;
	vec2 sgrad_x = vec2(0.0);
	vec2 sgrad_y = vec2(0.0);
	if (srise > 0.002) {
		float sr2_clamped = min(dot(sp, sp), 0.9992);
		spz_raw = sqrt(max(0.0, 1.0 - sr2_clamped));
		vec3 sn_tilt;
		sn_tilt.x = sp.x * 0.99357 + sp.y * 0.11320;
		float sy_roll = -sp.x * 0.11320 + sp.y * 0.99357;
		sn_tilt.y = sy_roll * 0.99813 - spz_raw * 0.06105;
		sn_tilt.z = sy_roll * 0.06105 + spz_raw * 0.99813;
		sn_tilt = normalize(sn_tilt);

		float slon = safe_atan(sn_tilt.x, sn_tilt.z);
		float slat = asin(clamp(-sn_tilt.y, -1.0, 1.0));
		su_wrap = fract(slon / TAU_VAL + 0.5 + sun_spin);
		sv_coord = clamp(0.5 - slat / PI_VAL, 0.008, 0.992);

		float sdu_dx = dFdx(su_wrap);
		sdu_dx -= round(sdu_dx);
		float sdu_dy = dFdy(su_wrap);
		sdu_dy -= round(sdu_dy);
		sgrad_x = vec2(sdu_dx, dFdx(sv_coord));
		sgrad_y = vec2(sdu_dy, dFdy(sv_coord));
	}

	if (skip_pixel) {
		discard;
	}

	// Geometric Moon-over-Sun eclipse overlap
	vec2 sep_vec = (sun_center_uv - moon_center_uv) * aspect;
	float sep_dist = length(sep_vec);
	float sum_r = seff_radius + eff_radius;
	float diff_r = abs(seff_radius - eff_radius);
	float raw_overlap = clamp((sum_r - sep_dist) / max(sum_r - diff_r, 0.001), 0.0, 1.0);
	float both_vis = smoothstep(0.01, 0.14, rise) * smoothstep(0.01, 0.14, srise);
	float overlap = raw_overlap * both_vis;
	float halo_fade = clamp(max(ecl, smoothstep(0.45, 0.90, overlap)), 0.0, 1.0);
	float overlap_backlit = smoothstep(0.68, 0.985, overlap);
	float backlit = clamp(max(smoothstep(0.76, 0.985, ecl), overlap_backlit * overlap_backlit), 0.0, 1.0);
	float corona_vis = clamp(max(ecl, smoothstep(0.72, 0.98, overlap) * 0.85), 0.0, 1.0);

	vec3 out_rgb = vec3(0.0);
	float out_alpha = 0.0;
	float above_water = 1.0 - smoothstep(wave_line - 0.0040, wave_line + 0.0045, full_uv.y);
	bool moon_occludes_sun = (rise > 0.002 && rn < 0.968 && above_water > 0.998);

	// ==================== PASS 1: COLOSSAL 3D SUN + ECLIPSE CORONA ====================
	if (srise > 0.002 && above_water > 0.002 && !moon_occludes_sun) {
		float sang = safe_atan(srel.y, srel.x);
		float day_corona_keep = 1.0 - ecl * 0.94;

		vec3 corona_warm = mix(vec3(1.00, 0.76, 0.24), vec3(1.00, 0.90, 0.56), zenith_b);
		corona_warm = mix(corona_warm, vec3(1.00, 0.52, 0.12), scorch * 0.42);
		if (ewarn > 0.005) {
			corona_warm = mix(corona_warm, vec3(0.86, 0.36, 0.12), ewarn * 0.72);
		}

		float flare_i = clamp(flare_intensity, 0.0, 1.0);
		float fhit = clamp(flare_hit_pulse, 0.0, 1.0);
		float corona_tongues = 0.0;
		if (day_corona_keep > 0.02 && srn > 0.90 && srn < 1.42) {
			float cw = 0.5 + 0.30 * sin(sang * 9.0 + tf * 1.1) + 0.20 * cos(sang * 17.0 - tf * 1.6 + 1.4);
			float flame_ext = 1.01 + (0.095 + 0.065 * zenith_b + 0.055 * scorch + 0.16 * flare_i) * cw;
			corona_tongues = (1.0 - smoothstep(0.975, flame_ext + 0.075, srn)) * smoothstep(0.92, 1.01, srn) * (0.42 + 0.58 * cw) * day_corona_keep;
		}

		float prom_arch = 0.0;
		if (flare_i > 0.005 && srn > 0.92 && srn < 3.00) {
			float loop_keep = 1.0 - ecl;
			float loops = 0.0;
			if (loop_keep > 0.01 && srn < 1.65) {
				float warp_l = sin(sang * 11.0 + tf * 1.4) * 0.032;
				float loop_l = exp(-abs(length((sp - vec2(-0.96, 0.12)) * vec2(0.92, 1.12)) - (0.34 + 0.05 * fhit + warp_l)) * 22.0);
				float loop_r = exp(-abs(length((sp - vec2(0.97, -0.08)) * vec2(0.88, 1.15)) - (0.38 + 0.05 * fhit - warp_l)) * 20.0);
				loops = (loop_l + loop_r) * smoothstep(0.96, 1.05, srn) * 0.85 * loop_keep;
			}
			float jet_n = 0.5 + 0.32 * sin(sang * 15.0 - tf * 1.2) + 0.18 * cos(sang * 27.0 + tf * 1.8);
			float js = smoothstep(0.50, 0.90, jet_n);
			float jets = (js * js) * exp(-max(srn - 0.96, 0.0) * 1.55) * smoothstep(0.92, 1.05, srn);
			float hit_ring = exp(-abs(srn - (1.02 + (1.0 - fhit) * 0.72)) * 32.0) * fhit * 0.75 * loop_keep;
			prom_arch = (loops + jets * (0.72 + 0.35 * fhit + 0.42 * ecl) + hit_ring) * flare_i;
		}

		float sun_inner_halo = exp(-max(srn - 0.96, 0.0) * mix(3.4, 2.25, max(zenith_b, flare_i * 0.55))) * (1.0 - smoothstep(0.90, 2.65, srn)) * day_corona_keep;
		float sun_rim_flare = exp(-abs(srn - 1.00) * 20.0) * (0.62 + 0.38 * max(zenith_b, flare_i * 0.85)) * day_corona_keep;

		float sflare_ring = 0.0;
		if (flare_pulse > 0.005 && ecl < 0.98) {
			float r1 = 1.02 + flare_pulse * 1.12;
			float e1 = (1.0 - flare_pulse) * smoothstep(0.0, 0.14, flare_pulse);
			float r2 = 1.00 + max(0.0, flare_pulse - 0.22) * 1.22;
			float e2 = (1.0 - clamp((flare_pulse - 0.22) / 0.78, 0.0, 1.0)) * smoothstep(0.22, 0.36, flare_pulse);
			sflare_ring = (exp(-abs(srn - r1) * 28.0) * e1 + exp(-abs(srn - r2) * 24.0) * e2 * 0.72) * 0.96 * (1.0 - ecl);
		}

		float scorch_halo = 0.0;
		float sundog_bright = 0.0;
		if (scorch > 0.01 && ecl < 0.98) {
			float hr = mix(1.10, 1.32, smoothstep(0.0, 0.75, scorch));
			float halo_core = exp(-abs(srn - hr) * 38.0);
			float ac = abs(cos(sang));
			float parhelia_ang = pow8(ac) * pow4(ac) * (ac * ac);
			float sundogs = exp(-abs(srn - hr) * 20.0) * parhelia_ang * 1.35;
			float sundog_tail = exp(-abs(srel.y) / (seff_radius * 0.11)) * smoothstep(hr - 0.05, hr + 0.06, srn) * exp(-max(srn - hr, 0.0) * 4.5) * 0.58;
			scorch_halo = (halo_core * 0.78 + exp(-max(srn - hr, 0.0) * 14.0) * smoothstep(hr - 0.03, hr + 0.01, srn) * 0.36) * scorch * (1.0 - ecl);
			sundog_bright = (sundogs + sundog_tail) * scorch * (1.0 - ecl);
		}

		float god_rays = 0.0;
		float anamorphic_bar = 0.0;
		float sun_shock = 0.0;
		if (day_corona_keep > 0.02 && srn > 0.75 && srn < 3.40) {
			// Single ang_noise + analytic high-freq harmonic (replaces 3 ang_noise calls)
			float rn1 = ang_noise(sang + tf * 0.04, 7.5, 1.2);
			float rn2 = 0.5 + 0.30 * sin(sang * 19.0 - tf * 0.55) + 0.20 * cos(sang * 31.0 + tf * 0.30);
			float fine_shafts = smoothstep(0.46, 0.86, rn1 * 0.56 + rn2 * 0.44);
			float ns = smoothstep(0.54, 0.90, rn2);
			float radial_env = exp(-max(srn - 0.96, 0.0) * mix(2.8, 1.35, zenith_b)) * smoothstep(0.90, 1.06, srn);
			god_rays = (fine_shafts * 0.48 + (ns * ns) * 0.58) * radial_env * (0.14 + 0.86 * zenith_b) * day_corona_keep * clamp(slum, 0.85, 1.75);

			float streak_y = exp(-abs(srel.y) / (seff_radius * mix(0.055, 0.090, zenith_b)));
			float streak_x = exp(-abs(srel.x) / (seff_radius * mix(1.45, 2.85, zenith_b))) * smoothstep(0.75, 1.02, srn);
			anamorphic_bar = streak_y * streak_x * (0.14 + 0.56 * zenith_b + 0.35 * strike_pulse) * day_corona_keep;
		}
		if (strike_pulse > 0.005 && ecl < 0.85) {
			float sr = 1.04 + (1.0 - strike_pulse) * 1.18;
			sun_shock = exp(-abs(srn - sr) * 34.0) * 1.10 * strike_pulse * (1.0 - ecl);
		}

		float shalo_a = clamp(
			(sun_inner_halo * 0.46 + sun_rim_flare * 0.56 + corona_tongues * 0.66 + prom_arch * 0.92
			 + god_rays * 0.68 + anamorphic_bar * 0.72 + scorch_halo * 0.82
			 + sundog_bright * 0.90 + sflare_ring + sun_shock * 0.95)
			* clamp(slum, 0.85, 1.55) * 0.78 * above_water,
			0.0, 0.95
		);
		vec3 shalo_col = mix(corona_warm, vec3(1.00, 0.96, 0.78), clamp(god_rays * 0.65 + anamorphic_bar * 0.85 + sun_shock + sundog_bright * 0.78 + sun_rim_flare * 0.55 + prom_arch * 0.55, 0.0, 1.0));
		shalo_col = mix(shalo_col, vec3(1.00, 0.56, 0.14), clamp(corona_tongues * 0.62 + sflare_ring * 0.42 + scorch_halo * 0.38, 0.0, 1.0));
		if (ecl > 0.01 && flare_i > 0.01) {
			shalo_col = mix(shalo_col, mix(vec3(0.92, 0.78, 0.58), vec3(1.00, 0.97, 0.90), clamp(fhit + prom_arch * 0.5, 0.0, 1.0)), ecl * 0.84);
		}
		out_rgb = clamp(shalo_col, vec3(0.0), vec3(1.0));
		out_alpha = shalo_a;

		// 1b) Total Solar Eclipse Pearlescent Curved Helmet Streamers (1 ang_noise + analytic striations)
		if (corona_vis > 0.004 && srn < 3.45) {
			float ecl_ang = sang - 0.24;
			float r_out = max(srn - 0.988, 0.0);
			float eq_curve = ecl_ang - sin(2.0 * ecl_ang) * (0.28 * (1.0 - exp(-r_out * 1.35)));

			float ce = max(cos(eq_curve + 0.07), 0.0);
			float cw = max(-cos(eq_curve - 0.11), 0.0);
			float east_main = mix(ce * ce, pow4(ce), clamp(r_out * 0.65, 0.0, 1.0));
			float west_main = mix(cw * cw, pow4(cw), clamp(r_out * 0.65, 0.0, 1.0));
			float ww = max(cos(eq_curve - 2.60), 0.0);
			float ew = max(cos(eq_curve - 0.50), 0.0);
			float eq_shape = clamp(east_main * 1.08 + west_main * 0.94 + pow4(ww) * 0.56 + pow4(ew) * 0.48, 0.0, 1.38);

			float s_n1 = ang_noise(eq_curve + tf * 0.014, 12.5, 1.9);
			float s_n2 = 0.5 + 0.32 * sin(eq_curve * 29.0 - tf * 0.4 + r_out * 0.6) + 0.18 * cos(eq_curve * 51.0 + tf * 0.25);
			float silky_rays = 0.24 + 0.76 * smoothstep(0.22, 0.86, s_n1 * 0.55 + s_n2 * 0.45);
			float fine_t = smoothstep(0.42, 0.88, s_n2);
			float fine_threads = fine_t * sqrt(max(fine_t, 0.0));

			float eq_reach = mix(1.92, 3.05, clamp(syz + dring * 0.18 + strike_pulse * 0.15, 0.0, 1.0)) * (0.46 + 0.54 * eq_shape);
			float streamer_env = exp(-r_out / max(eq_reach - 0.92, 0.24) * 2.15)
				* (1.0 - smoothstep(0.98, eq_reach + 0.44, srn)) * smoothstep(0.95, 1.012, srn);
			float helmet_streamers = streamer_env * (silky_rays * 0.80 + fine_threads * 0.56)
				* (0.18 + 0.82 * eq_shape) * (0.78 + 0.46 * syz + 0.24 * dring * strike_pulse);

			float sp_sin = abs(sin(ecl_ang));
			float pole_mask = pow4(sp_sin);
			float polar_brushes = 0.0;
			if (pole_mask > 0.005 && r_out < 1.85) {
				float pole_ang = ecl_ang + sin(2.0 * ecl_ang) * (0.24 * (1.0 - exp(-r_out * 1.75)));
				float pole_fils = smoothstep(0.30, 0.86, 0.5 + 0.34 * sin(pole_ang * 26.0 + tf * 0.25) + 0.16 * cos(pole_ang * 48.0 - tf * 0.35));
				polar_brushes = pole_mask * pole_fils * exp(-r_out * mix(3.2, 2.15, syz)) * smoothstep(0.95, 1.015, srn) * (0.36 + 0.26 * syz);
			}

			float inner_k_corona = exp(-r_out * mix(16.0, 10.5, syz)) * smoothstep(0.972, 1.004, srn) * (1.02 + 0.28 * syz + 0.22 * dring);
			float inner_pearl = exp(-r_out * mix(4.6, 3.1, syz)) * (1.0 - smoothstep(0.96, 2.50, srn)) * (0.48 + 0.28 * syz + 0.18 * dring);

			// Localized subtle ember prominences (analytic, zero ang_noise)
			float h_prom = 0.0;
			if (r_out < 0.10) {
				float c1 = max(0.5 + 0.5 * cos(sang + 2.44), 0.0);
				float c2 = max(0.5 + 0.5 * cos(sang - 0.38), 0.0);
				float p_cluster = clamp(pow8(pow8(c1)) * 0.72 + pow8(pow8(c2)) * 0.68, 0.0, 0.85);
				float p_reach = 0.008 + (0.026 + 0.010 * syz) * p_cluster;
				h_prom = (1.0 - smoothstep(0.002, p_reach + 0.014, r_out)) * smoothstep(0.990, 1.003, srn) * p_cluster * 0.52;
			}

			float melt_total = 0.0;
			float melt_wisps = 0.0;
			float melt_sparks = 0.0;
			if (emelt > 0.008 && srn < 2.55) {
				float m_n = ang_noise(sang + tf * 0.14, 10.5, tf * 0.62 + r_out * 2.2);
				float m_f = 0.5 + 0.5 * sin(sang * 26.0 - tf * 1.4 + r_out * 8.0);
				float m_turb = m_n * 0.64 + m_f * 0.36;
				float melt_flare = exp(-r_out * mix(5.4, 3.1, m_turb)) * smoothstep(0.975, 1.012, srn) * smoothstep(0.28, 0.84, m_turb) * emelt * 0.88;
				float ws = smoothstep(0.46, 0.88, m_turb);
				melt_wisps = (ws * ws) * exp(-r_out * 2.60) * smoothstep(0.985, 1.03, srn) * emelt * 0.84;
				if (!is_mobile) {
					vec2 spark_p = sp * 13.0 + vec2(sin(tf * 0.8 + sp.y * 2.0) * 0.4, tf * 1.45);
					float sp_cell = hash21(floor(spark_p));
					vec2 sp_f = fract(spark_p) - 0.5;
					float sp_dot = (1.0 - smoothstep(0.0, 0.14, length(sp_f))) * smoothstep(0.86, 0.98, sp_cell);
					melt_sparks = sp_dot * smoothstep(1.01, 1.08, srn) * exp(-max(srn - 1.05, 0.0) * 2.4) * emelt * 0.95;
				}
				melt_total = melt_flare * 0.80 + melt_wisps * 0.74 + melt_sparks * 0.90;
			}

			float rad_grad = clamp(r_out / max(eq_reach - 0.95, 0.42), 0.0, 1.0);
			vec3 c_inner = vec3(1.00, 0.99, 0.96);
			vec3 c_mid = mix(vec3(0.95, 0.95, 0.99), vec3(1.00, 0.92, 0.79), 0.28 + 0.24 * syz);
			vec3 c_outer = mix(vec3(0.56, 0.62, 0.86), vec3(0.76, 0.70, 0.84), 0.26 + 0.22 * s_n2);

			vec3 ecl_col = mix(c_inner, c_mid, smoothstep(0.0, 0.30, rad_grad));
			ecl_col = mix(ecl_col, c_outer, smoothstep(0.28, 0.90, rad_grad));
			ecl_col = mix(ecl_col, c_inner, clamp(inner_k_corona * 0.86 + fine_threads * streamer_env * 0.38, 0.0, 1.0));
			if (h_prom > 0.003) {
				ecl_col = mix(ecl_col, vec3(0.96, 0.54, 0.36), clamp(h_prom * 0.72, 0.0, 0.58));
			}
			if (melt_total > 0.005) {
				vec3 melt_c = mix(vec3(0.82, 0.19, 0.07), vec3(1.00, 0.72, 0.26), clamp(melt_wisps * 1.25 + melt_total * 0.40, 0.0, 1.0));
				if (!is_mobile) {
					melt_c = mix(melt_c, vec3(1.00, 0.92, 0.58), clamp(melt_sparks * 1.10, 0.0, 1.0));
				}
				ecl_col = mix(ecl_col, melt_c, clamp(melt_total * 0.88, 0.0, 1.0));
			}

			float ecl_lum = clamp(0.94 + 0.24 * (slum - 1.0) + 0.24 * syz + 0.26 * dring + 0.18 * dring * strike_pulse, 0.80, 1.72);
			float ecl_a = clamp(
				(helmet_streamers * 0.84 + polar_brushes * 0.58 + inner_k_corona * 0.88 + inner_pearl * 0.48 + h_prom * 0.48 + melt_total * 0.84)
				* corona_vis * ecl_lum * above_water,
				0.0, 0.97
			);
			float ec_comb = ecl_a + out_alpha * (1.0 - ecl_a);
			out_rgb = ec_comb > 0.001 ? (ecl_col * ecl_a + out_rgb * out_alpha * (1.0 - ecl_a)) / ec_comb : ecl_col;
			out_alpha = clamp(ec_comb, 0.0, 1.0);
		}

		// 2) 3D volumetric Solar Photosphere (2-tap convective granulation on Desktop LowPerf; 1-tap on Mobile)
		if (srn < 1.02) {
			float sdisc_mask = (1.0 - smoothstep(0.976, 1.005, srn)) * above_water;
			if (sdisc_mask > 0.002) {
				float drift_u = sin(sv_coord * 13.0 + tf * 1.05) * 0.0040;
				float drift_v = cos(su_wrap * 16.0 - tf * 0.80) * 0.0030;
				vec4 s_main = textureGrad(sun_tex, vec2(fract(su_wrap + drift_u), clamp(sv_coord + drift_v, 0.008, 0.992)), sgrad_x, sgrad_y);
				vec3 photosphere = s_main.rgb;
				float gran = s_main.a;
				if (!is_mobile) {
					vec4 s_veil = textureGrad(sun_tex, vec2(fract(su_wrap + 0.37 + tf * 0.010), clamp(1.0 - sv_coord, 0.008, 0.992)), sgrad_x, sgrad_y);
					photosphere = mix(s_main.rgb, max(s_main.rgb, s_veil.rgb), 0.24);
					gran = mix(s_main.a, s_veil.a, 0.22);
				}
				float mu = clamp(spz_raw, 0.0, 1.0);
				float sqrt_mu = sqrt(mu);

				float p_luma = dot(photosphere, vec3(0.299, 0.587, 0.114));
				vec3 sun_base = mix(vec3(0.92, 0.34, 0.05), vec3(1.00, 0.72, 0.18), smoothstep(0.32, 0.68, p_luma));
				sun_base = mix(sun_base, vec3(1.00, 0.96, 0.78), smoothstep(0.64, 0.94, p_luma));

				vec3 limb_tint = mix(vec3(0.96, 0.40, 0.08), vec3(1.04, 1.00, 0.90), sqrt_mu);
				vec3 sun_face = mix(photosphere, sun_base, 0.52) * limb_tint * (0.56 + 0.62 * sqrt_mu);

				float core_radiance = (mu * mu) * (0.34 + 0.28 * smoothstep(0.45, 0.85, gran));
				sun_face += vec3(1.00, 0.97, 0.84) * core_radiance * (0.72 + 0.45 * zenith_b);

				float omm = 1.0 - mu;
				float sfresnel = omm * omm * sqrt(omm);
				vec3 chromo_rim = mix(vec3(1.00, 0.66, 0.18), vec3(1.00, 0.95, 0.72), zenith_b * 0.72);
				sun_face += chromo_rim * sfresnel * (0.64 + 0.34 * scorch + 0.38 * zenith_b);

				if (scorch > 0.01) {
					vec3 sc_col = mix(vec3(0.88, 0.24, 0.04), vec3(1.00, 0.82, 0.34), smoothstep(0.30, 0.86, p_luma));
					sun_face = mix(sun_face, sun_face * 0.65 + sc_col * (0.42 + 0.32 * sqrt_mu), scorch * 0.46);
				}
				if (zenith_b > 0.01) {
					vec3 z_mapped = mix(vec3(0.95, 0.38, 0.06), vec3(1.00, 0.74, 0.22), smoothstep(0.30, 0.66, p_luma));
					z_mapped = mix(z_mapped, vec3(1.00, 0.99, 0.90), smoothstep(0.60, 0.90, p_luma) * (0.50 + 0.50 * mu)) * (0.72 + 0.48 * sqrt_mu);
					z_mapped += vec3(1.00, 0.98, 0.88) * (mu * sqrt_mu) * 0.36;
					sun_face = mix(sun_face, z_mapped, zenith_b * 0.78);
				}
				if (ewarn > 0.005) {
					vec3 warn_face = mix(vec3(0.58, 0.16, 0.04), vec3(0.86, 0.36, 0.09), smoothstep(0.26, 0.66, p_luma));
					warn_face = mix(warn_face, vec3(0.96, 0.62, 0.24), smoothstep(0.64, 0.94, p_luma)) * (0.58 + 0.52 * sqrt_mu);
					warn_face += vec3(0.42, 0.68, 0.98) * smoothstep(0.18, 0.95, sp.y) * (omm * omm) * 0.42;
					sun_face = mix(sun_face, warn_face, ewarn * 0.76);
				}
				if (ecl > 0.01) {
					vec3 ecl_chromo = mix(vec3(1.00, 0.86, 0.64), vec3(1.00, 0.99, 0.94), smoothstep(0.10, 0.58, sfresnel));
					sun_face = mix(sun_face, ecl_chromo * (1.12 + 0.26 * syz + 0.24 * dring), ecl * (0.72 + 0.28 * sfresnel));
				}

				float eff_slum = mix(slum, 1.0 + (slum - 1.0) * 0.42, zenith_b) + 0.14 * strike_pulse;
				vec3 sboosted = sun_face * eff_slum;
				float peak_c = max(sboosted.r, max(sboosted.g, sboosted.b));
				if (peak_c > 0.78) {
					sun_face = sboosted * ((peak_c / (1.0 + (peak_c - 0.78) * 0.82)) / peak_c);
					sun_face = mix(sun_face, vec3(1.00, 0.97, 0.88), smoothstep(1.16, 2.10, peak_c) * 0.52);
				} else {
					sun_face = sboosted;
				}

				if (eff_s_hurt > 0.005) {
					float ripple = exp(-abs(srn - (1.0 - eff_s_hurt) * 1.1) * 14.0) + 0.45 * eff_s_hurt;
					sun_face = mix(sun_face, vec3(1.00, 1.00, 0.98), clamp(eff_s_hurt * 0.55 * ripple, 0.0, 0.76));
				}

				float semerge = smoothstep(0.02, 0.12, srise) * (1.0 - smoothstep(0.76, 0.96, srise));
				if (semerge > 0.005) {
					float dist_water = max(0.0, wave_line - full_uv.y);
					float steam = is_mobile
						? (exp(-dist_water * 14.0) * (0.5 + 0.5 * sin(full_uv.x * 92.0 - tf * 4.4)) * 0.48)
						: (exp(-dist_water * 14.0) * smoothstep(0.36, 0.76, vnoise(vec2(full_uv.x * 34.0, full_uv.y * 16.0 - tf * 4.4))) * 0.62);
					sun_face += vec3(1.00, 0.97, 0.82) * (exp(-dist_water * 65.0) * 1.05 + steam) * semerge;
				}

				out_rgb = mix(out_rgb, clamp(sun_face, vec3(0.0), vec3(1.0)), sdisc_mask);
				out_alpha = clamp(max(out_alpha, sdisc_mask), 0.0, 1.0);
			}
		}
	}

	// ==================== PASS 2: SINGLE-TAP 3D VOLUMETRIC MOON SPHERE ====================
	if (rise > 0.002 && above_water > 0.002) {
		float ang = safe_atan(rel.y, rel.x);

		float front_halo_keep = 1.0 - halo_fade;
		if (front_halo_keep > 0.003) {
			vec3 corona_col = mix(mix(vec3(0.68, 0.84, 1.00), vec3(0.66, 0.96, 1.00), frost * 0.82), vec3(1.00, 0.24, 0.08), blood);
			float inner_halo = exp(-max(rn - 0.93, 0.0) * mix(3.3, 1.90, blood)) * (1.0 - smoothstep(0.85, 2.45, rn));
			float rim_flare = exp(-abs(rn - 1.00) * 16.5) * (0.34 + 0.66 * blood);

			float grav_ring = 0.0;
			if (tide_pulse > 0.005) {
				float e1 = (1.0 - tide_pulse) * smoothstep(0.0, 0.14, tide_pulse);
				float e2 = (1.0 - clamp((tide_pulse - 0.22) / 0.78, 0.0, 1.0)) * smoothstep(0.22, 0.36, tide_pulse);
				grav_ring = (exp(-abs(rn - (1.02 + tide_pulse * 1.15)) * 26.0) * e1 + exp(-abs(rn - (1.00 + max(0.0, tide_pulse - 0.22) * 1.25)) * 22.0) * e2 * 0.72) * 0.95;
			}

			float ice_ring = 0.0;
			if (frost > 0.01) {
				float halo_r = mix(1.08, 1.40, smoothstep(0.0, 0.75, frost));
				float ac = abs(cos(ang));
				float ac2 = ac * ac;
				float parhelia = (ac2 * ac2 * ac2) * 0.82 + 0.24;
				float hex_g = pow8(max(0.5 + 0.5 * cos(ang * 6.0 - tf * 0.9), 0.0));
				ice_ring = (exp(-abs(rn - halo_r) * 26.0) * parhelia + hex_g * exp(-abs(rn - halo_r) * 18.0) * 0.65) * frost * 0.88;
			}

			float blood_rays = 0.0;
			if (blood > 0.01) {
				float ra = max(0.5 + 0.5 * sin(ang * 10.0 + tf * 1.1), 0.0);
				float rb = max(0.5 + 0.5 * sin(ang * 16.0 - tf * 0.75 + 1.4), 0.0);
				blood_rays = ((ra * ra * ra) * 0.65 + pow4(rb) * 0.45) * exp(-max(rn - 0.96, 0.0) * 2.5) * smoothstep(0.88, 1.08, rn) * blood * lum;
			}

			float shock_ring = strike_pulse > 0.005 ? exp(-abs(rn - (1.02 + (1.0 - strike_pulse) * 1.15)) * 20.0) * strike_pulse * 1.10 : 0.0;
			float halo_alpha = clamp((inner_halo * 0.42 + rim_flare * 0.50 + blood_rays * 0.44 + ice_ring + grav_ring + shock_ring) * lum * 0.72 * above_water * front_halo_keep, 0.0, 0.94);
			vec3 ring_boost_col = mix(mix(corona_col, vec3(0.84, 0.97, 1.00), clamp(grav_ring + ice_ring * 0.6, 0.0, 1.0)), vec3(1.00, 0.56, 0.24), clamp(shock_ring, 0.0, 1.0));
			vec3 mhalo_rgb = ring_boost_col * clamp(0.95 + 0.42 * (lum - 1.0) + 0.35 * strike_pulse, 0.75, 1.9);

			float comb_mh = halo_alpha + out_alpha * (1.0 - halo_alpha);
			out_rgb = comb_mh > 0.001 ? (mhalo_rgb * halo_alpha + out_rgb * out_alpha * (1.0 - halo_alpha)) / comb_mh : mhalo_rgb;
			out_alpha = clamp(comb_mh, 0.0, 1.0);
		}

		// 3D Volumetric Moon Sphere (fast 3-tap forward-diff crater relief on Desktop LowPerf; 1-tap height mod on Mobile)
		if (rn < 1.02) {
			float disc_mask = (1.0 - smoothstep(0.974, 1.006, rn)) * above_water;
			if (disc_mask > 0.002) {
				vec4 m_center = textureGrad(moon_tex, vec2(u_wrap, v_coord), grad_x, grad_y);
				vec3 albedo = m_center.rgb;
				float luma = dot(albedo, vec3(0.299, 0.587, 0.114));
				float crater_h = m_center.a;

				vec3 N_relief = n_tilt;
				if (!is_mobile) {
					float eps_u = 0.0020;
					float eps_v = 0.0040;
					float cos_lat = max(0.32, cos(lat));
					float h_r = textureGrad(moon_tex, vec2(fract(u_wrap + eps_u), v_coord), grad_x, grad_y).a;
					float h_d = textureGrad(moon_tex, vec2(u_wrap, clamp(v_coord + eps_v, 0.008, 0.992)), grad_x, grad_y).a;
					vec3 T = normalize(vec3(n_tilt.z, 0.0, -n_tilt.x) + vec3(0.0001, 0.0, 0.0));
					vec3 B = normalize(cross(n_tilt, T));
					N_relief = normalize(n_tilt - T * ((h_r - crater_h) * 2.2 * cos_lat) - B * ((h_d - crater_h) * 1.75));
				}

				vec3 face_col = vec3(0.0);
				if (backlit < 0.999) {
					vec3 L = normalize(vec3(-0.44, -0.24, 0.86));
					float ndotl_macro = clamp(dot(n_tilt, L), 0.0, 1.0);
					float ndotl;
					if (is_mobile) {
						float relief_mod = mix(0.82, 1.18, crater_h);
						ndotl = clamp(ndotl_macro * mix(1.0, relief_mod, 0.65 - 0.25 * ndotl_macro), 0.0, 1.0);
					} else {
						float ndotl_relief = clamp(dot(N_relief, L), 0.0, 1.0);
						float oblique_weight = mix(0.68, 1.0, 1.0 - ndotl_macro * 0.55);
						ndotl = mix(ndotl_macro, ndotl_relief, oblique_weight);
					}
					float regolith_diff = mix(ndotl, sqrt(ndotl), 0.52) * mix(0.86, 1.12, sqrt(max(pz_raw, 0.05)));

					float lit_factor = 0.20 + 0.94 * regolith_diff;
					float shadow_mask = clamp(1.0 - smoothstep(0.02, 0.56, ndotl_macro), 0.0, 1.0);
					float omp = 1.0 - clamp(pz_raw, 0.0, 1.0);
					float fresnel = omp * omp * sqrt(omp);
					float rim_sun = fresnel * (0.30 + 0.70 * smoothstep(0.05, 0.75, ndotl_macro));

					face_col = albedo * vec3(0.97, 1.00, 1.06) * lit_factor + vec3(0.11, 0.21, 0.42) * shadow_mask * (0.55 + 0.45 * luma);
					face_col += vec3(0.76, 0.90, 1.00) * rim_sun * 0.42;

					if (frost > 0.005) {
						vec3 frost_albedo = mix(vec3(0.46, 0.76, 0.98), vec3(0.94, 0.99, 1.00), smoothstep(0.16, 0.80, luma));
						vec3 frost_face = frost_albedo * (0.28 + 0.96 * regolith_diff) + vec3(0.16, 0.42, 0.66) * shadow_mask * 0.55 + vec3(0.76, 0.98, 1.00) * fresnel * 0.55;
						face_col = mix(face_col, frost_face, frost * 0.84);
					}

					float blood_mask = 0.0;
					if (blood > 0.005) {
						vec3 blood_albedo = mix(vec3(0.26, 0.024, 0.036), vec3(0.80, 0.105, 0.052), smoothstep(0.16, 0.56, luma));
						blood_albedo = mix(blood_albedo, vec3(1.00, 0.440, 0.155), smoothstep(0.54, 0.92, luma));
						vec3 blood_face = blood_albedo * (0.36 + 0.86 * regolith_diff) + vec3(0.42, 0.045, 0.032) * shadow_mask * 0.62 + vec3(1.00, 0.34, 0.10) * fresnel * 0.58;

						float sweep_noise = is_mobile ? crater_h * 0.22 : vnoise(vec2(u_wrap * 10.0, v_coord * 8.0)) * 0.24;
						float sweep_coord = (1.0 - ndotl_macro) * 0.72 + (1.0 - pz_raw) * 0.28 + sweep_noise;
						float thresh = mix(1.30, -0.30, blood);
						blood_mask = smoothstep(thresh - 0.16, thresh + 0.16, sweep_coord);
						float trans_active = smoothstep(0.02, 0.14, blood) * (1.0 - smoothstep(0.86, 0.98, blood));
						float shock_u = (sweep_coord - thresh) * 9.5;
						face_col = mix(face_col, blood_face, blood_mask) + vec3(1.00, 0.46, 0.12) * exp(-(shock_u * shock_u)) * trans_active * 0.82;
					}

					float eff_lum = mix(lum, 1.0 + (lum - 1.0) * 0.78, blood_mask) + 0.15 * strike_pulse;
					vec3 boosted = face_col * eff_lum;
					face_col = boosted / (vec3(1.0) + max(boosted - vec3(0.76), vec3(0.0)) * 0.72);

					if (!is_mobile) {
						float cloud_wisp = smoothstep(0.55, 0.83, vnoise(vec2(full_uv.x * 6.5 + travel * 0.20, full_uv.y * 8.0 + 1.2)));
						vec3 wisp_col = mix(vec3(0.08, 0.14, 0.26), vec3(0.32, 0.05, 0.07), blood_mask);
						face_col = mix(face_col, wisp_col, cloud_wisp * 0.20 * (1.0 - smoothstep(1.2, 2.2, lum) * 0.6));
					}
				}

				float partial_sweep = smoothstep(0.52, 0.90, overlap) * (1.0 - backlit);
				if (backlit > 0.002 || partial_sweep > 0.002) {
					float e_relief = is_mobile
						? mix(0.42, 1.0, crater_h * 0.55 + clamp(pz_raw, 0.0, 1.0) * 0.45)
						: ((0.32 + 0.68 * clamp(dot(N_relief, normalize(vec3(0.24, 0.34, 0.91))), 0.0, 1.0)) * mix(0.62, 1.0, sqrt(clamp(pz_raw, 0.0, 1.0))));
					vec3 earthshine = vec3(0.036, 0.038, 0.068) * (0.28 + 0.90 * luma) * e_relief;

					vec2 sun_dir = sep_dist > 0.0005 ? (sep_vec / sep_dist) : vec2(0.0, -1.0);
					float sun_facing_limb = smoothstep(-0.25, 0.85, dot(p / max(rn, 0.001), sun_dir));
					float rim_arc = mix(sun_facing_limb, 1.0, ecl);
					float inv_pz = max(1.0 - clamp(pz_raw, 0.0, 1.0), 0.0);
					float inv8 = pow8(inv_pz);
					float razor_fres = inv8 * pow4(inv_pz) * (inv_pz * inv_pz);
					vec3 inner_diff_rim = mix(vec3(0.86, 0.88, 0.98), vec3(1.00, 0.98, 0.93), razor_fres);
					vec3 dark_moon = vec3(0.007, 0.008, 0.016) + earthshine + inner_diff_rim * razor_fres * rim_arc * (0.58 + 0.30 * syz + 0.42 * dring);

					if (emelt > 0.008) {
						dark_moon += vec3(0.68, 0.22, 0.08) * (pow4(inv_pz) * inv_pz * inv_pz) * emelt * 0.42;
					}
					face_col = mix(face_col, dark_moon, clamp(backlit + sun_facing_limb * partial_sweep * 0.28, 0.0, 1.0));
					if (partial_sweep > 0.002) {
						face_col += vec3(1.00, 0.84, 0.56) * inv8 * sun_facing_limb * partial_sweep * 0.36;
					}
				}

				if (eff_m_hurt > 0.005) {
					float ripple = exp(-abs(rn - (1.0 - eff_m_hurt) * 1.1) * 14.0) + 0.45 * eff_m_hurt;
					vec3 hurt_tint = mix(vec3(1.00, 0.97, 0.92), vec3(0.96, 0.86, 1.00), backlit);
					face_col = mix(face_col, hurt_tint, clamp(eff_m_hurt * 0.58 * ripple, 0.0, 0.78));
				}

				float emerge_active = smoothstep(0.02, 0.12, rise) * (1.0 - smoothstep(0.76, 0.96, rise));
				if (emerge_active > 0.005) {
					float dist_water = max(0.0, wave_line - full_uv.y);
					float wet = is_mobile
						? (exp(-dist_water * 18.0) * (0.5 + 0.5 * sin(full_uv.x * 110.0 - tf * 5.5)) * 0.38)
						: (exp(-dist_water * 18.0) * smoothstep(0.42, 0.78, vnoise(vec2(full_uv.x * 42.0, full_uv.y * 20.0 - tf * 5.5))) * 0.48);
					face_col += mix(vec3(0.78, 0.95, 1.00), vec3(0.66, 0.82, 1.00), backlit * 0.65) * (exp(-dist_water * 90.0) * 0.85 + wet) * emerge_active;
				}

				out_rgb = mix(out_rgb, clamp(face_col, vec3(0.0), vec3(1.0)), disc_mask);
				out_alpha = clamp(max(out_alpha, disc_mask), 0.0, 1.0);
			}
		}

		// PASS 2b: Auto convergence & manual Diamond Ring
		float auto_dr = smoothstep(0.76, 0.90, overlap) * (1.0 - smoothstep(0.935, 0.992, overlap)) * both_vis;
		if (auto_dr > 0.004) {
			vec2 auto_dir = sep_dist > 0.0005 ? (sep_vec / sep_dist) : vec2(0.0, -1.0);
			vec4 dr_auto = eval_diamond_ring(p, rn, ang, auto_dir, auto_dr * 1.15, tf, moon_spin, is_mobile);
			float a_dr = dr_auto.a * above_water;
			if (a_dr > 0.002) {
				float c_a = a_dr + out_alpha * (1.0 - a_dr);
				out_rgb = c_a > 0.001 ? clamp((dr_auto.rgb * a_dr + out_rgb * out_alpha * (1.0 - a_dr)) / c_a + dr_auto.rgb * a_dr * 0.35, vec3(0.0), vec3(1.0)) : dr_auto.rgb;
				out_alpha = clamp(c_a, 0.0, 1.0);
			}
		}

		if (dring > 0.004) {
			vec2 manual_dir = normalize(vec2(0.72, -0.69));
			vec4 dr_man = eval_diamond_ring(p, rn, ang, manual_dir, dring * (1.12 + 0.48 * strike_pulse), tf, moon_spin, is_mobile);
			float a_man = dr_man.a * above_water;
			float strike_bloom = strike_pulse > 0.005 ? exp(-length(p - manual_dir * 1.006) * mix(3.2, 1.65, strike_pulse)) * strike_pulse * dring * 0.42 : 0.0;
			float fx_a = clamp(a_man + strike_bloom * above_water, 0.0, 0.97);
			if (fx_a > 0.002) {
				vec3 fx_col = mix(vec3(1.00, 0.96, 0.86), dr_man.rgb, clamp(a_man / max(fx_a, 0.001), 0.0, 1.0));
				float c_a = fx_a + out_alpha * (1.0 - fx_a);
				out_rgb = c_a > 0.001 ? clamp((fx_col * fx_a + out_rgb * out_alpha * (1.0 - fx_a)) / c_a + fx_col * fx_a * 0.24, vec3(0.0), vec3(1.0)) : fx_col;
				out_alpha = clamp(c_a, 0.0, 1.0);
			}
		}
	}

	// ==================== PASS 3: TELEGRAPH POLES, WIRES & VIADUCT ====================
	float sum_rs = rise + srise;
	float w_sun = sum_rs > 0.001 ? clamp(srise / sum_rs, 0.0, 1.0) : 0.0;
	vec2 active_center = mix(moon_center_uv, sun_center_uv, w_sun);
	float active_rise = max(rise, srise);
	float active_lum = mix(lum, slum, w_sun);
	float warm_tint = clamp(max(dawn_progress * 0.7, day), 0.0, 1.0) * (1.0 - ecl);
	float sun_behind_pole = srise * (1.0 - smoothstep(0.85, 1.38, srn)) * (1.0 - ecl * 0.65);
	float ecl_behind_pole = ecl * (1.0 - smoothstep(0.90, 1.68, rn));

	if (viaduct_strength > 0.01 && full_uv.y > viaduct_y - 0.032) {
		float vx = full_uv.x + float(mod(travel * 1.05, 145.0));
		float pillar_phase = fract(vx / 0.145);
		float is_pillar = 1.0 - smoothstep(0.07, 0.11, abs(pillar_phase - 0.5));
		float coping_top = viaduct_y - is_pillar * 0.011;
		float rail_mask = smoothstep(coping_top - 0.005, coping_top + 0.004, full_uv.y);
		if (rail_mask > 0.002) {
			float arch_x = abs(pillar_phase - 0.5) * 2.0;
			float arch_open = smoothstep(0.18, 0.28, arch_x)
				* smoothstep(viaduct_y + 0.012, viaduct_y + 0.022, full_uv.y)
				* (1.0 - smoothstep(viaduct_y + 0.055, viaduct_y + 0.068, full_uv.y));
			float solid = rail_mask * (1.0 - arch_open * 0.72) * viaduct_strength * 0.92;
			float top_edge = exp(-abs(full_uv.y - coping_top) * 95.0);
			vec3 wall_dark = mix(mix(mix(vec3(0.07, 0.10, 0.17), vec3(0.16, 0.04, 0.06), blood), vec3(0.13, 0.09, 0.08), warm_tint), vec3(0.042, 0.038, 0.078), ecl);
			vec3 wall_rim = mix(mix(vec3(0.32, 0.44, 0.60), vec3(0.72, 0.22, 0.16), blood), vec3(1.00, 0.80, 0.42), warm_tint) * clamp(active_lum * 0.9, 0.7, 1.45);
			wall_rim = mix(wall_rim, mix(vec3(0.84, 0.78, 0.96), vec3(1.00, 0.88, 0.64), 0.48 + 0.36 * dring) * clamp(0.95 + 0.35 * syz + 0.30 * dring, 0.8, 1.55), ecl);
			out_rgb = mix(out_rgb, mix(wall_dark, wall_rim, top_edge * 0.86), solid);
			out_alpha = clamp(out_alpha + solid * (1.0 - out_alpha), 0.0, 1.0);
		}
	}

	if (pole_opacity > 0.01 && pole_spacing > 0.08) {
		float px_world = full_uv.x + float(mod(travel * 0.85, pole_spacing * 256.0));
		float cell = fract(px_world / pole_spacing);
		float dist_pole = abs(cell - 0.5) * pole_spacing;

		float wire_span = fract(px_world / pole_spacing + 0.5);
		float wire_sag = 4.0 * wire_span * (1.0 - wire_span);
		float w1 = 1.0 - smoothstep(0.0007, 0.0026, abs(full_uv.y - (0.095 + wire_sag * 0.042)));
		float w2 = 1.0 - smoothstep(0.0006, 0.0022, abs(full_uv.y - (0.132 + wire_sag * 0.048)));
		float wire_a = max(w1, w2 * 0.82) * pole_opacity * 0.64;
		if (wire_a > 0.002) {
			vec3 wire_col = mix(mix(mix(vec3(0.07, 0.10, 0.16), vec3(0.18, 0.05, 0.06), blood), vec3(0.16, 0.10, 0.07), warm_tint), vec3(0.045, 0.040, 0.082), ecl);
			wire_col = mix(wire_col, vec3(0.82, 0.52, 0.22), sun_behind_pole * 0.45);
			wire_col = mix(wire_col, vec3(0.92, 0.86, 0.78), ecl_behind_pole * 0.52);
			out_rgb = mix(out_rgb, wire_col, wire_a);
			out_alpha = clamp(out_alpha + wire_a * (1.0 - out_alpha), 0.0, 1.0);
		}

		float pole_half_w = mix(0.0044, 0.0072, smoothstep(0.02, 0.48, full_uv.y));
		float mast = (1.0 - smoothstep(pole_half_w - 0.0008, pole_half_w + 0.0016, dist_pole)) * smoothstep(0.015, 0.035, full_uv.y);
		float arm1 = (1.0 - smoothstep(0.019, 0.024, dist_pole)) * (1.0 - smoothstep(0.0022, 0.0052, abs(full_uv.y - 0.095)));
		float arm2 = (1.0 - smoothstep(0.015, 0.019, dist_pole)) * (1.0 - smoothstep(0.0020, 0.0046, abs(full_uv.y - 0.132)));
		float brace = (1.0 - smoothstep(0.012, 0.015, dist_pole)) * (1.0 - smoothstep(0.0011, 0.0030, abs(full_uv.y - (0.095 + dist_pole * 1.15))));
		float pole_mask = clamp(max(max(mast, arm1), max(arm2, brace * 0.85)), 0.0, 1.0);
		if (pole_mask > 0.002) {
			float signed_d = (cell - 0.5) * pole_spacing;
			float rim = (1.0 - smoothstep(-pole_half_w, 0.001, signed_d * sign(full_uv.x - active_center.x + 0.0001))) * 0.62;
			float edge_wrap = smoothstep(pole_half_w * 0.35, pole_half_w * 1.05, dist_pole) * max(sun_behind_pole, ecl_behind_pole * 0.88);
			vec3 pole_dark = mix(mix(mix(vec3(0.06, 0.09, 0.14), vec3(0.14, 0.03, 0.04), blood), vec3(0.11, 0.075, 0.06), warm_tint), vec3(0.035, 0.032, 0.068), ecl);
			vec3 pole_lit = mix(mix(vec3(0.32, 0.44, 0.62), vec3(0.86, 0.24, 0.14), blood), vec3(1.00, 0.84, 0.44), warm_tint) * clamp(active_lum * 0.88, 0.75, 1.45);
			pole_lit = mix(pole_lit, mix(vec3(0.88, 0.84, 0.98), vec3(1.00, 0.88, 0.62), 0.52 + 0.38 * dring) * clamp(0.95 + 0.35 * syz + 0.35 * dring, 0.8, 1.55), ecl);
			float pa = pole_mask * pole_opacity * mix(0.90, 0.84, max(sun_behind_pole, ecl_behind_pole) * 0.4);
			out_rgb = mix(out_rgb, mix(pole_dark, pole_lit, clamp(rim * active_rise + edge_wrap * 0.78, 0.0, 1.0)), pa);
			out_alpha = clamp(out_alpha + pa * (1.0 - out_alpha), 0.0, 1.0);
		}
	}

	if (out_alpha < 0.002) {
		discard;
	}
	COLOR = vec4(clamp(out_rgb, vec3(0.0), vec3(1.0)), out_alpha);
}
