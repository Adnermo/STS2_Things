shader_type canvas_item;
render_mode unshaded;

// Low-perf "Sun and Moon" (“日与月”) — Optical Coastal Ocean & Celestial Sky Backdrop (Moon / Sun / Eclipse).
// Preserves exact eclipse/dawn/day/night color grading, horizon split seam, twin-star reflections,
// and hollow Eclipse corona ring while replacing fbm3 -> fbm2, trimming ocean waves to 1 C2 noise octave,
// sharing a single specular glint pass, and simplifying the starfield to 1 crisp pinpoint layer.

uniform highp float time_sec = -1.0;
uniform highp float travel_offset = 0.0;
uniform float motion_direction = 1.0;
uniform float sea_horizon_y : hint_range(0.16, 0.36) = 0.295;
uniform float cutoff_y : hint_range(0.42, 0.68) = 0.56;

uniform float moon_rise_progress : hint_range(0.0, 1.0) = 1.0;
uniform vec2 moon_center_uv = vec2(0.50, 0.150);
uniform float moon_radius_y : hint_range(0.06, 0.26) = 0.130;
uniform float moon_luminance : hint_range(0.5, 3.4) = 1.0;
uniform float blood_moon_mix : hint_range(0.0, 1.0) = 0.0;
uniform float frost_chill_mix : hint_range(0.0, 1.0) = 0.0;
uniform float tide_level : hint_range(0.0, 1.0) = 0.33;
uniform float tide_surge_lift : hint_range(-0.25, 1.0) = 0.0;
uniform float strike_pulse : hint_range(0.0, 1.0) = 0.0;

uniform float dawn_progress : hint_range(0.0, 1.0) = 0.0;
uniform float sun_daylight_mix : hint_range(0.0, 1.0) = 0.0;
uniform float sun_rise_progress : hint_range(0.0, 1.0) = 0.0;
uniform vec2 sun_center_uv = vec2(0.50, 0.515);
uniform float sun_radius_y : hint_range(0.08, 0.28) = 0.174;
uniform float sun_luminance : hint_range(0.6, 3.6) = 1.0;
uniform float zenith_blaze_mix : hint_range(0.0, 1.0) = 0.0;
uniform float solar_scorch_mix : hint_range(0.0, 1.0) = 0.0;
uniform float flare_intensity : hint_range(0.0, 1.0) = 0.0;
uniform float flare_hit_pulse : hint_range(0.0, 1.0) = 0.0;

uniform float eclipse_mix : hint_range(0.0, 1.0) = 0.0;
uniform float eclipse_warning : hint_range(0.0, 1.0) = 0.0;
uniform float diamond_ring_pulse : hint_range(0.0, 1.0) = 0.0;
uniform float syzygy_level : hint_range(0.0, 1.0) = 0.0;

uniform sampler2D sky_occluder_mask : hint_default_white, repeat_disable, filter_linear_mipmap;
uniform float has_sky_occluder_mask = 0.0;
uniform float mobile_mode = 0.0;
uniform vec2 uv_y_range = vec2(0.0, 1.0);

const float TAU_VAL = 6.28318530718;
const float NOISE_PERIOD = 256.0;

float hash21_periodic(highp vec2 i) {
	highp vec2 w = mod(i, NOISE_PERIOD);
	highp vec3 p3 = fract(vec3(w.xyx) * vec3(0.1031, 0.1030, 0.0973));
	p3 += dot(p3, p3.yzx + 33.33);
	return fract((p3.x + p3.y) * p3.z);
}

vec2 hash22_periodic(highp vec2 i) {
	highp vec2 w = mod(i, NOISE_PERIOD);
	highp vec3 p3 = fract(vec3(w.xyx) * vec3(0.1031, 0.1030, 0.0973));
	p3 += dot(p3, p3.yzx + 33.33);
	return fract((p3.xx + p3.yz) * p3.zy);
}

float value_noise(highp vec2 p) {
	highp vec2 i = floor(p);
	vec2 f = vec2(p - i);
	highp vec2 i0 = mod(i, NOISE_PERIOD);
	highp vec2 i1 = mod(i0 + 1.0, NOISE_PERIOD);
	vec2 u = f * f * (3.0 - 2.0 * f);
	return mix(
		mix(hash21_periodic(i0), hash21_periodic(vec2(i1.x, i0.y)), u.x),
		mix(hash21_periodic(vec2(i0.x, i1.y)), hash21_periodic(i1), u.x),
		u.y
	);
}

vec3 vnoise_grad(highp vec2 p) {
	highp vec2 i = floor(p);
	vec2 f = vec2(p - i);
	highp vec2 i0 = mod(i, NOISE_PERIOD);
	highp vec2 i1 = mod(i0 + 1.0, NOISE_PERIOD);
	vec2 u = f * f * (3.0 - 2.0 * f);
	vec2 du = 6.0 * f * (1.0 - f);

	float a = hash21_periodic(i0);
	float b = hash21_periodic(vec2(i1.x, i0.y));
	float c = hash21_periodic(vec2(i0.x, i1.y));
	float d = hash21_periodic(i1);
	float k1 = b - a;
	float k2 = c - a;
	float k3 = a - b - c + d;
	return vec3(a + k1 * u.x + k2 * u.y + k3 * u.x * u.y, du * vec2(k1 + k3 * u.y, k2 + k3 * u.x));
}

float fbm2(highp vec2 p) {
	const mat2 rot = mat2(vec2(0.80, -0.60), vec2(0.60, 0.80));
	return 0.62 * value_noise(p) + 0.38 * value_noise(rot * p * 2.03 + vec2(11.3, 7.1));
}

vec3 fbm2_grad(highp vec2 p) {
	const mat2 rot = mat2(vec2(0.80, -0.60), vec2(0.60, 0.80));
	const vec2 c0 = vec2(0.80, -0.60) * 2.03;
	const vec2 c1 = vec2(0.60, 0.80) * 2.03;
	vec3 n1 = vnoise_grad(p);
	vec3 n2 = vnoise_grad(rot * p * 2.03 + vec2(11.3, 7.1));
	vec2 g2 = vec2(dot(n2.yz, c0), dot(n2.yz, c1));
	return vec3(0.62 * n1.x + 0.38 * n2.x, 0.62 * n1.yz + 0.38 * g2);
}

float ocean_glint_layer(highp vec2 p_local, highp vec2 p_shift, highp float t, float wave_warp, float seed) {
	highp vec2 p = vec2(p_local.x + p_local.y * 0.19 + p_shift.x, p_local.y + wave_warp + p_shift.y);
	float row_shift = hash21_periodic(vec2(mod(floor(p.y), NOISE_PERIOD), seed + 13.7)) * 17.3;
	highp vec2 sp = vec2(p.x + row_shift, p.y);
	highp vec2 cell = mod(floor(sp), NOISE_PERIOD);
	vec2 f = vec2(sp - floor(sp)) - 0.5;
	vec2 rnd = hash22_periodic(cell + vec2(seed, seed * 1.73));
	vec2 d = f - (rnd - 0.5) * vec2(0.28, 0.24);
	float win = (1.0 - smoothstep(0.12, 0.50, abs(f.x))) * (1.0 - smoothstep(0.12, 0.50, abs(f.y)));
	float blade = exp(-abs(d.x) * 3.8 - abs(d.y) * 10.8) * win;
	float tw_s = 0.5 + 0.5 * sin(float(mod(t * mix(2.4, 5.0, rnd.x), TAU_VAL)) + rnd.y * 23.0);
	return blade * (tw_s * tw_s) * smoothstep(0.30, 0.84, rnd.x);
}

// Lightweight analytical ocean wave field: 2 sweeping swells + optional surge + 1-2 rotated noise octaves
vec3 ocean_height_and_grad(highp vec2 wp_local, highp float travel_x, highp float t, float chop, float surge, float detail_w, bool is_mobile) {
	highp float ph1_shift = mod(0.84 * travel_x - t * 1.02, TAU_VAL);
	float ph1 = float(0.84 * wp_local.x + 0.74 * wp_local.y + ph1_shift);
	float a1 = 0.32 + 0.14 * surge;
	float h = a1 * (0.50 + 0.50 * sin(ph1));
	vec2 grad = (0.50 * a1 * cos(ph1)) * vec2(0.84, 0.74);

	highp float ph2_shift = mod(-1.02 * travel_x - t * 1.42, TAU_VAL);
	float ph2 = float(-1.02 * wp_local.x + 1.56 * wp_local.y + ph2_shift);
	float a2 = 0.22 + 0.11 * surge + 0.04 * chop;
	h += a2 * (0.50 + 0.50 * sin(ph2));
	grad += (0.50 * a2 * cos(ph2)) * vec2(-1.02, 1.56);

	if (surge > 0.005) {
		highp float sw_shift = mod(-0.22 * travel_x - t * 2.15, TAU_VAL);
		float sw_p = float(-0.22 * wp_local.x + 0.96 * wp_local.y + sw_shift);
		float base = max(0.50 + 0.50 * sin(sw_p), 0.0001);
		float sb = sqrt(base);
		h += (base * sb) * (0.48 * surge);
		grad += (0.75 * sb * cos(sw_p) * (0.48 * surge)) * vec2(-0.22, 0.96);
	}

	float n_amp = 0.46 + 0.24 * chop + 0.16 * surge;
	const vec2 m1_c0 = vec2(0.68, 0.24);
	const vec2 m1_c1 = vec2(-0.56, 1.62);
	highp vec2 sh1 = mod(m1_c0 * travel_x + vec2(t * 0.24, -t * 0.54), NOISE_PERIOD);
	vec3 n1 = vnoise_grad(m1_c0 * wp_local.x + m1_c1 * wp_local.y + sh1);
	vec2 g1 = vec2(dot(n1.yz, m1_c0), dot(n1.yz, m1_c1));
	float n_val = n1.x;
	vec2 n_grad = g1;

	if (!is_mobile && detail_w > 0.002) {
		const vec2 m2_c0 = vec2(1.05139, -0.53571);
		const vec2 m2_c1 = vec2(1.24847, 2.45027);
		highp vec2 sh2 = mod(m2_c0 * travel_x + vec2(-t * 0.36, -t * 0.78) + vec2(7.3, 4.1), NOISE_PERIOD);
		vec3 n2 = vnoise_grad(m2_c0 * wp_local.x + m2_c1 * wp_local.y + sh2);
		vec2 g2 = vec2(dot(n2.yz, m2_c0), dot(n2.yz, m2_c1));
		float w2 = 0.36 * detail_w;
		float w1 = 1.0 - 0.28 * detail_w;
		n_val = n1.x * w1 + n2.x * w2;
		n_grad = g1 * w1 + g2 * w2;
	}

	h += n_val * n_amp;
	grad += n_grad * n_amp;
	return vec3(h, grad);
}

// Astronomical pinpoint starfield: 2-layer + diamond sparkles on Desktop LowPerf; ultra-light single-layer on Mobile
vec3 star_field_lite(vec2 uv, highp float travel, highp float t, bool is_mobile) {
	highp float s_shift = mod(travel * 0.14, NOISE_PERIOD);
	if (is_mobile) {
		highp vec2 p1 = vec2(uv.x * 52.0 + s_shift, uv.y * 24.375);
		highp vec2 c1 = floor(p1);
		float pres = hash21_periodic(c1 + vec2(31.7, 73.1));
		if (pres <= 0.78) {
			return vec3(0.0);
		}
		vec2 rnd = hash22_periodic(c1 + vec2(5.1, 11.3));
		vec2 diff = (vec2(p1 - c1) - 0.5) - (rnd - 0.5) * 0.58;
		float d2 = dot(diff, diff);
		if (d2 >= 0.036) {
			return vec3(0.0);
		}
		float d = sqrt(d2);
		float mag = smoothstep(0.78, 0.995, pres);
		float core = 1.0 - smoothstep(0.0, mix(0.024, 0.048, mag), d);
		float halo = exp(-d * 52.0) * (0.16 + 0.18 * mag);
		float tw = 0.66 + 0.34 * sin(float(mod(t * mix(1.8, 4.4, rnd.y), TAU_VAL)) + rnd.x * 24.0);
		vec3 col = mix(vec3(0.75, 0.88, 1.00), vec3(1.00, 0.94, 0.82), rnd.x);
		return col * (core * 1.12 + halo) * tw * (0.36 + 0.76 * mag);
	}

	vec3 stars = vec3(0.0);
	highp vec2 p1 = vec2(uv.x * 40.0 + s_shift, uv.y * 18.75);
	highp vec2 c1 = floor(p1);
	float pres1 = hash21_periodic(c1 + vec2(31.7, 73.1));
	if (pres1 > 0.855) {
		vec2 rnd1 = hash22_periodic(c1 + vec2(5.1, 11.3));
		vec2 diff1 = (vec2(p1 - c1) - 0.5) - (rnd1 - 0.5) * 0.58;
		float d2 = dot(diff1, diff1);
		if (d2 < 0.045) {
			float d1 = sqrt(d2);
			float mag1 = smoothstep(0.855, 0.996, pres1);
			float core1 = (1.0 - smoothstep(0.0, mix(0.020, 0.036, mag1), d1));
			float halo1 = exp(-d1 * 64.0) * (0.18 + 0.16 * mag1);
			float tw1 = 0.68 + 0.32 * sin(float(mod(t * mix(2.1, 4.8, rnd1.y), TAU_VAL)) + rnd1.x * 24.0);
			float cross_h = exp(-abs(diff1.y) * 175.0) * exp(-abs(diff1.x) * 24.0);
			float cross_v = exp(-abs(diff1.x) * 175.0) * exp(-abs(diff1.y) * 24.0);
			float diamond = (cross_h + cross_v) * smoothstep(0.32, 0.95, mag1) * (0.45 + 0.55 * tw1) * 0.48;
			vec3 col1 = mix(vec3(0.76, 0.89, 1.00), vec3(1.00, 0.94, 0.82), rnd1.x);
			stars += col1 * (core1 * 1.08 + halo1 + diamond) * tw1 * (0.55 + 0.58 * mag1);
		}
	}

	highp vec2 p2 = vec2(uv.x * 96.0 + s_shift + 19.7, uv.y * 45.0 + 7.3);
	highp vec2 c2 = floor(p2);
	float pres2 = hash21_periodic(c2 + vec2(61.3, 19.9));
	if (pres2 > 0.72) {
		vec2 rnd2 = hash22_periodic(c2 + vec2(13.7, 29.1));
		vec2 diff2 = (vec2(p2 - c2) - 0.5) - (rnd2 - 0.5) * 0.62;
		float d2_sq = dot(diff2, diff2);
		if (d2_sq < 0.016) {
			float d2 = sqrt(d2_sq);
			float mag2 = smoothstep(0.72, 0.995, pres2);
			float core2 = (1.0 - smoothstep(0.0, mix(0.032, 0.058, mag2), d2));
			float halo2 = exp(-d2 * 42.0) * 0.14;
			float tw2 = 0.62 + 0.38 * sin(float(mod(t * mix(1.6, 4.2, rnd2.y), TAU_VAL)) + rnd2.x * 31.0);
			vec3 col2 = mix(vec3(0.74, 0.86, 1.00), vec3(0.98, 0.95, 0.88), rnd2.x);
			stars += col2 * (core2 + halo2) * tw2 * (0.20 + 0.38 * mag2);
		}
	}
	return stars;
}

void eval_sky_palette(
	float rise, float blood, float frost, float dawn, float day, float zenith_b, float scorch,
	float ewarn, float ecl, float syz, float dring,
	out vec3 zenith, out vec3 mid, out vec3 horizon)
{
	vec3 silver_zenith = mix(vec3(0.014, 0.030, 0.084), vec3(0.024, 0.064, 0.158), rise);
	vec3 silver_mid = mix(vec3(0.032, 0.070, 0.160), vec3(0.065, 0.160, 0.318), rise);
	vec3 silver_horizon = mix(vec3(0.082, 0.152, 0.270), vec3(0.235, 0.415, 0.605), rise);

	zenith = mix(mix(silver_zenith, vec3(0.028, 0.092, 0.205), frost * 0.74), vec3(0.042, 0.008, 0.024), blood);
	mid = mix(mix(silver_mid, vec3(0.092, 0.255, 0.435), frost * 0.74), vec3(0.180, 0.020, 0.038), blood);
	horizon = mix(mix(silver_horizon, vec3(0.410, 0.690, 0.855), frost * 0.74), vec3(0.510, 0.092, 0.068), blood);

	if (dawn > 0.002) {
		float d_late = smoothstep(0.32, 1.0, dawn);
		float dawn_w = smoothstep(0.0, 0.55, dawn);
		zenith = mix(zenith, mix(vec3(0.064, 0.060, 0.190), vec3(0.110, 0.215, 0.455), d_late), dawn_w);
		mid = mix(mid, mix(vec3(0.275, 0.165, 0.320), vec3(0.585, 0.375, 0.405), d_late), dawn_w);
		horizon = mix(horizon, mix(vec3(0.785, 0.395, 0.325), vec3(1.000, 0.725, 0.380), d_late), dawn_w);
	}
	if (day > 0.002) {
		vec3 sun_z = mix(mix(vec3(0.088, 0.290, 0.640), vec3(0.200, 0.190, 0.360), scorch * 0.68), vec3(0.110, 0.165, 0.380), zenith_b);
		vec3 sun_m = mix(mix(vec3(0.300, 0.555, 0.825), vec3(0.680, 0.365, 0.220), scorch * 0.68), vec3(0.700, 0.370, 0.125), zenith_b);
		vec3 sun_h = mix(mix(vec3(1.000, 0.855, 0.575), vec3(1.000, 0.715, 0.310), scorch * 0.68), vec3(1.000, 0.785, 0.340), zenith_b);
		zenith = mix(zenith, sun_z, day);
		mid = mix(mid, sun_m, day);
		horizon = mix(horizon, sun_h, day);
	}
	float eff_warn = ewarn * (1.0 - ecl);
	if (eff_warn > 0.002) {
		zenith = mix(zenith, vec3(0.020, 0.024, 0.092), eff_warn * 0.92);
		mid = mix(mid, vec3(0.155, 0.108, 0.215), eff_warn * 0.82);
		horizon = mix(horizon, vec3(0.710, 0.385, 0.200), eff_warn * 0.68);
	}
	if (ecl > 0.002) {
		zenith = mix(zenith, vec3(0.015, 0.016, 0.045) + vec3(0.008, 0.006, 0.018) * (syz * 0.45 + dring * 0.35), ecl);
		mid = mix(mid, vec3(0.055, 0.042, 0.115) + vec3(0.025, 0.015, 0.040) * (syz * 0.45 + dring * 0.30), ecl);
		horizon = mix(horizon, vec3(0.620, 0.280, 0.160) + vec3(0.140, 0.095, 0.055) * (syz * 0.40 + dring * 0.45), ecl);
	}
}

vec3 render_celestial_sky(vec2 uv, float h_norm, highp float travel, highp float t) {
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
	float ewarn = clamp(eclipse_warning, 0.0, 1.0);
	float dring = clamp(diamond_ring_pulse, 0.0, 1.0);
	float syz = clamp(syzygy_level, 0.0, 1.0);

	vec3 zenith, mid, horizon;
	eval_sky_palette(rise, blood, frost, dawn, day, zenith_b, scorch, ewarn, ecl, syz, dring, zenith, mid, horizon);

	vec3 col = mix(zenith, mid, smoothstep(0.0, 0.52, h_norm));
	col = mix(col, horizon, smoothstep(0.44, 1.0, h_norm));

	vec2 aspect = vec2(2.1333, 1.0);
	float mdist = length((uv - moon_center_uv) * aspect);
	float sdist = length((uv - sun_center_uv) * aspect);

	float night_star_fade = (1.0 - smoothstep(0.08, 0.74, dawn)) * (1.0 - smoothstep(0.0, 0.25, day));
	float warn_star_fade = smoothstep(0.32, 0.96, ewarn) * (1.0 - ecl) * (1.0 - smoothstep(0.26, 0.56, h_norm)) * 0.55;
	float ecl_star_fade = smoothstep(0.25, 0.85, ecl);
	float star_day_fade = max(night_star_fade, max(ecl_star_fade, warn_star_fade));
	float star_clear = mix(smoothstep(0.16, 0.50, mdist), smoothstep(0.26, 0.62, sdist), max(ecl_star_fade, warn_star_fade));
	float star_band = 1.0 - smoothstep(mix(0.62, 0.52, ecl_star_fade), mix(0.98, 0.88, ecl_star_fade), h_norm);
	float star_vis = star_band * star_clear * (1.0 - blood * 0.45 * (1.0 - ecl)) * star_day_fade;
	bool is_mobile = (mobile_mode >= 0.5);
	if (star_vis > 0.02) {
		col += star_field_lite(uv, travel, t, is_mobile) * star_vis * mix(0.96 - 0.24 * rise, 1.22, ecl_star_fade);
	}

	float dawn_rays_env = smoothstep(0.16, 0.85, dawn) * (1.0 - smoothstep(0.18, 0.92, day)) * (1.0 - ecl);
	if (dawn_rays_env > 0.005) {
		vec2 rel_h = (uv - vec2(0.50, sea_horizon_y + 0.030)) * aspect;
		float dist_h = length(rel_h);
		float ang_h = (dist_h > 1e-4) ? atan(rel_h.y, rel_h.x) : 0.0;
		float shaft_n = 0.5 + 0.32 * sin(ang_h * 14.0 + float(mod(t * 0.35, TAU_VAL))) + 0.18 * cos(ang_h * 25.0 - 0.7);
		float shafts = smoothstep(0.38, 0.86, shaft_n) * exp(-dist_h * 1.42) * smoothstep(0.04, 0.30, dist_h);
		float dawn_beacon = exp(-abs(uv.x - 0.50) * 3.1) * smoothstep(0.42, 1.0, h_norm);
		col += vec3(1.00, 0.80, 0.46) * (dawn_beacon * 0.48 + shafts * 0.34) * dawn_rays_env;
	}

	float twin_sep = smoothstep(0.045, 0.22, abs(sun_center_uv.x - moon_center_uv.x)) * smoothstep(0.02, 0.25, rise) * smoothstep(0.02, 0.25, srise);
	float twin_sky_bal = twin_sep * (1.0 - ecl);
	if (twin_sky_bal > 0.005) {
		float moon_side = exp(-abs(uv.x - moon_center_uv.x) * 3.2) * smoothstep(0.22, 1.0, h_norm);
		float sun_side = exp(-abs(uv.x - sun_center_uv.x) * 2.9) * smoothstep(0.22, 1.0, h_norm);
		float horiz_mist = smoothstep(0.45, 1.0, h_norm);
		col = mix(col, mix(vec3(0.18, 0.34, 0.56), vec3(0.46, 0.66, 0.88), horiz_mist), moon_side * twin_sky_bal * 0.38);
		col += vec3(0.32, 0.54, 0.84) * moon_side * horiz_mist * twin_sky_bal * 0.16;
		col += vec3(1.00, 0.78, 0.42) * max(vec3(1.0) - col * 0.55, vec3(0.18)) * sun_side * (0.14 + 0.20 * horiz_mist) * twin_sky_bal;
	}

	if (rise > 0.005 && ecl < 0.995) {
		float moon_sky_w = max(1.0 - max(ecl, smoothstep(0.20, 0.75, srise * rise)), twin_sep * (1.0 - ecl) * 0.92);
		if (moon_sky_w > 0.005) {
			vec3 halo_tint = mix(mix(vec3(0.56, 0.78, 1.00), vec3(0.62, 0.93, 1.00), frost * 0.78), vec3(1.00, 0.25, 0.09), blood);
			float pre_rise_glow = smoothstep(0.0, 0.22, rise) * exp(-abs(uv.x - moon_center_uv.x) * 4.2) * smoothstep(0.58, 1.0, h_norm);
			float scatter = exp(-mdist * mix(2.35, 1.75, blood)) * mix(0.32, 0.26, blood) + exp(-mdist * mix(5.2, 3.5, blood)) * 0.44;
			col += halo_tint * (pre_rise_glow * (0.28 + 0.16 * lum) + scatter * smoothstep(0.06, 0.55, rise) * lum * (0.82 + 0.42 * blood + 0.28 * strike_pulse)) * moon_sky_w;
		}
	}

	if (srise > 0.005) {
		float day_scat_keep = 1.0 - ecl * 0.84;
		if (day_scat_keep > 0.005) {
			vec3 sun_halo_col = mix(vec3(1.00, 0.80, 0.38), vec3(1.00, 0.76, 0.32), zenith_b);
			sun_halo_col = mix(sun_halo_col, vec3(1.00, 0.52, 0.18), scorch * 0.48);
			sun_halo_col = mix(sun_halo_col, vec3(0.84, 0.38, 0.16), ewarn * (1.0 - ecl) * 0.65);
			float sun_pre = smoothstep(0.0, 0.22, srise) * exp(-abs(uv.x - sun_center_uv.x) * 2.8) * smoothstep(0.45, 1.0, h_norm);
			float sun_scat = exp(-sdist * mix(1.95, 1.55, zenith_b)) * mix(0.34, 0.42, zenith_b) + exp(-sdist * mix(4.2, 3.1, zenith_b)) * 0.38;
			vec3 sky_shoulder = max(vec3(1.0) - col * 0.55, vec3(0.18));
			col += sun_halo_col * (sun_pre * (0.34 + 0.14 * clamp(slum, 0.8, 1.5)) + sky_shoulder * sun_scat * smoothstep(0.05, 0.50, srise) * clamp(slum, 0.75, 1.65) * (0.86 + 0.24 * strike_pulse)) * day_scat_keep;
		}
		if (ecl > 0.005) {
			float ecl_out = max(sdist - 0.155, 0.0);
			float ecl_wide = exp(-ecl_out * mix(3.1, 2.15, syz)) * (0.26 + 0.16 * syz);
			float ecl_near = exp(-ecl_out * mix(8.5, 5.8, syz)) * (0.22 + 0.16 * syz + 0.30 * dring);
			vec3 ecl_sky_glow = mix(vec3(0.42, 0.38, 0.68), vec3(0.98, 0.90, 0.78), clamp(ecl_near * 1.6 + dring * 0.55, 0.0, 1.0));
			col += ecl_sky_glow * (ecl_wide + ecl_near) * ecl * (1.0 + 0.34 * dring + 0.20 * strike_pulse);
		}
	}

	// 2-octave fbm2 coastal cloud layer (analytic gradient directional rim on Desktop LowPerf; zero extra fbm passes!)
	highp float c1_shift = mod(travel * 0.16 + t * 0.014 + 2.4, NOISE_PERIOD);
	highp vec2 c1_uv = vec2(uv.x * 3.8 + c1_shift, h_norm * 2.5);
	vec3 c1_g = is_mobile ? vec3(fbm2(c1_uv), 0.0, 0.0) : fbm2_grad(c1_uv);
	float c1_n = c1_g.x;
	float c1_body = smoothstep(0.45, 0.70, c1_n) * smoothstep(0.08, 0.40, h_norm) * (1.0 - smoothstep(0.80, 1.0, h_norm));
	if (c1_body > 0.004) {
		float sum_rs = rise + srise;
		float w_sun = sum_rs > 0.001 ? clamp(srise / sum_rs, 0.0, 1.0) : 0.0;
		float light_dist = mix(mdist, sdist, w_sun);
		float light_vis = max(rise, max(srise, dawn * 0.85));
		float rim;
		if (is_mobile) {
			rim = smoothstep(0.46, 0.76, c1_n + (1.0 - h_norm) * 0.12) * exp(-light_dist * 1.05) * smoothstep(0.06, 0.55, light_vis);
		} else {
			vec2 light_uv = mix(moon_center_uv, sun_center_uv, w_sun);
			vec2 to_light = normalize((light_uv - uv) * aspect + vec2(0.001));
			float d_lit = dot(c1_g.yz, to_light * vec2(0.11, 0.08));
			rim = smoothstep(-0.04, 0.11, d_lit + 0.035) * exp(-light_dist * 1.05) * smoothstep(0.06, 0.55, light_vis);
		}

		vec3 c_dark = mix(mix(vec3(0.04, 0.09, 0.19), vec3(0.12, 0.26, 0.40), frost * 0.6), vec3(0.12, 0.022, 0.042), blood);
		vec3 c_rim = mix(mix(vec3(0.78, 0.90, 1.00), vec3(0.86, 0.98, 1.00), frost * 0.75), vec3(1.00, 0.48, 0.22), blood) * clamp(lum, 0.8, 1.85);
		if (dawn > 0.002) {
			float dw = smoothstep(0.0, 0.65, dawn);
			c_dark = mix(c_dark, vec3(0.32, 0.21, 0.34), dw);
			c_rim = mix(c_rim, vec3(1.00, 0.76, 0.46), dw);
		}
		if (day > 0.002) {
			c_dark = mix(c_dark, mix(vec3(0.44, 0.56, 0.74), vec3(0.74, 0.46, 0.26), max(scorch * 0.65, zenith_b * 0.82)), day);
			c_rim = mix(c_rim, mix(vec3(1.00, 0.95, 0.80), vec3(1.00, 0.98, 0.88), zenith_b) * clamp(slum, 0.85, 1.55), day);
		}
		float ew = ewarn * (1.0 - ecl);
		if (ew > 0.002) {
			c_dark = mix(c_dark, vec3(0.16, 0.12, 0.22), ew * 0.72);
			c_rim = mix(c_rim, vec3(0.92, 0.52, 0.28), ew * 0.68);
		}
		if (ecl > 0.002) {
			c_dark = mix(c_dark, vec3(0.030, 0.025, 0.068), ecl);
			c_rim = mix(c_rim, mix(vec3(0.84, 0.44, 0.28), vec3(0.95, 0.90, 1.00), exp(-sdist * 2.1) * 0.82 + dring * 0.35), ecl);
		}
		vec3 c_col = mix(c_dark, c_rim, clamp(rim * 1.42 + day * (1.0 - ecl) * 0.28, 0.0, 1.0));
		col = mix(col, c_col, c1_body * mix(0.76, mix(0.60, 0.74, ecl), day));
	}

	return clamp(col, vec3(0.0), vec3(1.0));
}

float fast_spec16(float ndoth) {
	float x2 = ndoth * ndoth;
	float x4 = x2 * x2;
	float x8 = x4 * x4;
	return x8 * x8;
}

vec3 render_celestial_ocean(vec2 uv, float sea_t_raw, float eff_horizon, highp float travel, highp float t) {
	float sea_t = clamp(sea_t_raw, 0.0, 1.0);
	float sea_sqrt = sqrt(max(sea_t, 0.0001));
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
	float ewarn = clamp(eclipse_warning, 0.0, 1.0);
	float dring = clamp(diamond_ring_pulse, 0.0, 1.0);
	float syz = clamp(syzygy_level, 0.0, 1.0);

	float lift_pos = max(0.0, tide_surge_lift);
	float chop = clamp(0.28 * tide_level * (1.0 - day * (1.0 - ecl)) + 0.90 * lift_pos, 0.0, 1.25);

	vec3 sky_z, sky_m, sky_h;
	eval_sky_palette(rise, blood, frost, dawn, day, zenith_b, scorch, ewarn, ecl, syz, dring, sky_z, sky_m, sky_h);

	highp float z_dist = 1.0 / (max(sea_t_raw, 0.0) * 0.92 + 0.068);
	highp vec2 wp_local = vec2((uv.x - 0.50) * z_dist * 4.4, z_dist * 1.45);
	highp float travel_x = travel * 4.2;

	bool is_mobile = (mobile_mode >= 0.5);
	float detail_w = is_mobile ? 0.0 : smoothstep(0.05, 0.30, sea_t);
	vec3 hg = ocean_height_and_grad(wp_local, travel_x, t, chop, lift_pos, detail_w, is_mobile);
	float h_c = hg.x;
	float slope_scale = mix(0.20, 0.50, sea_sqrt) * (1.0 + 0.65 * lift_pos);
	vec3 N = normalize(vec3(-hg.y * slope_scale, 1.0, -hg.z * slope_scale * 1.42));
	vec3 V = normalize(vec3(-(uv.x - 0.50) * 0.85, mix(0.11, 0.43, sea_sqrt), 1.0));
	float ndotv = clamp(dot(N, V), 0.02, 1.0);

	float omv = 1.0 - ndotv;
	float omv2 = omv * omv;
	float fresnel = mix(0.07 + 0.93 * (omv2 * omv2), 0.80, exp(-sea_t * 9.5) * 0.68);

	vec3 deep_c = mix(mix(mix(vec3(0.012, 0.044, 0.120), vec3(0.022, 0.098, 0.228), rise), vec3(0.032, 0.152, 0.315), frost * 0.74), vec3(0.078, 0.014, 0.032), blood);
	vec3 shal_c = mix(mix(mix(vec3(0.038, 0.140, 0.295), vec3(0.068, 0.262, 0.470), rise), vec3(0.118, 0.422, 0.618), frost * 0.74), vec3(0.275, 0.046, 0.062), blood);

	if (dawn > 0.002) {
		float d_late = smoothstep(0.32, 1.0, dawn);
		float dw = smoothstep(0.0, 0.58, dawn);
		deep_c = mix(deep_c, mix(vec3(0.054, 0.064, 0.172), vec3(0.068, 0.140, 0.285), d_late), dw);
		shal_c = mix(shal_c, mix(vec3(0.180, 0.146, 0.275), vec3(0.228, 0.275, 0.432), d_late), dw);
	}
	if (day > 0.002) {
		deep_c = mix(deep_c, mix(vec3(0.018, 0.160, 0.388), vec3(0.098, 0.144, 0.272), max(scorch * 0.45, zenith_b * 0.42)), day);
		shal_c = mix(shal_c, mix(vec3(0.064, 0.402, 0.635), vec3(0.345, 0.300, 0.278), max(scorch * 0.42, zenith_b * 0.38)), day);
	}
	float ew = ewarn * (1.0 - ecl);
	if (ew > 0.002) {
		deep_c = mix(deep_c, vec3(0.012, 0.044, 0.134), ew * 0.80);
		shal_c = mix(shal_c, vec3(0.046, 0.138, 0.288), ew * 0.74);
	}
	if (ecl > 0.002) {
		deep_c = mix(deep_c, vec3(0.014, 0.018, 0.052), ecl);
		shal_c = mix(shal_c, vec3(0.054, 0.044, 0.126), ecl);
	}

	float crest_h = smoothstep(0.46, 0.86, h_c);
	float fwd_face = smoothstep(-0.10, 0.38, -N.z);
	vec3 water_body = mix(deep_c, shal_c, clamp(smoothstep(0.06, 0.88, 1.0 - sea_t * 0.52) * 0.62 + crest_h * 0.44, 0.0, 1.0));
	vec3 sss_col = mix(mix(vec3(0.08, 0.48, 0.70), vec3(0.24, 0.80, 0.92), frost * 0.7), vec3(0.70, 0.16, 0.11), blood);
	sss_col = mix(sss_col, mix(vec3(0.08, 0.64, 0.74), vec3(0.96, 0.70, 0.30), zenith_b * 0.65), day);
	sss_col = mix(sss_col, vec3(0.46, 0.32, 0.70), ecl);
	water_body += sss_col * crest_h * fwd_face * (0.28 + 0.42 * max(rise, max(day, ecl * 0.45)));

	vec3 R = reflect(-V, N);
	float refl_h = clamp(1.0 - clamp(R.y * mix(1.72, 1.46, ecl), 0.0, 1.0), 0.0, 1.0);
	vec3 sky_refl = mix(sky_z, mix(sky_m, sky_h, smoothstep(0.22, 0.95, refl_h)), smoothstep(0.0, 0.52, refl_h));
	if (ecl > 0.005) {
		float mid_band = smoothstep(0.18, 0.56, refl_h) * (1.0 - smoothstep(0.56, 0.92, refl_h));
		sky_refl = mix(sky_refl, vec3(0.24, 0.14, 0.25), mid_band * ecl * 0.46);
	}

	float twin_sep = smoothstep(0.045, 0.22, abs(sun_center_uv.x - moon_center_uv.x)) * smoothstep(0.02, 0.25, rise) * smoothstep(0.02, 0.25, srise);
	float dx_c = uv.x - 0.50;
	if (dawn > 0.01 && day < 0.98 && ecl < 0.95) {
		float df_u = dx_c / mix(0.22, 0.52, sea_t);
		sky_refl += vec3(1.00, 0.66, 0.32) * exp(-(df_u * df_u)) * 0.36 * dawn * (1.0 - day * 0.65) * (1.0 - ecl) * (1.0 - twin_sep * 0.40);
	}

	vec3 col = mix(water_body, sky_refl, clamp(fresnel * mix(0.84, 0.78, ecl), 0.12, 0.87));
	col += mix(sky_h, sky_m, 0.28 * ecl) * smoothstep(0.44, 0.88, h_c) * smoothstep(0.02, 0.38, -N.z) * (0.10 + 0.08 * (1.0 - sea_t)) * (1.0 - ecl * 0.32);

	// Subsurface emergence & Eclipse Warning glows
	float dx = uv.x - moon_center_uv.x;
	float sub_env = smoothstep(0.0, 0.08, rise) * (1.0 - smoothstep(0.35, 0.75, rise));
	if (sub_env > 0.005 && sea_t < 0.48) {
		float sub_w = mix(0.055, 0.115, smoothstep(0.0, 0.5, rise));
		float sub_core = exp(-(dx * dx) / max(sub_w * sub_w, 0.002)) * exp(-sea_t * 7.2) * (1.0 - smoothstep(0.22, 0.46, sea_t));
		col += vec3(0.48, 0.84, 1.00) * sub_core * (0.65 + 0.35 * crest_h) * sub_env * 0.95;
	}

	float warn_sub_env = ewarn * (1.0 - ecl * 0.88);
	if (warn_sub_env > 0.005 && sea_t < 0.78) {
		float warn_fade = 1.0 - smoothstep(0.42, 0.76, sea_t);
		col = mix(col, col * vec3(0.54, 0.76, 1.08), exp(-(dx_c * dx_c) / 0.028) * exp(-sea_t * 3.0) * warn_fade * warn_sub_env * 0.65);
		float warn_core = exp(-(dx_c * dx_c) / 0.015) * exp(-sea_t * 4.0) * warn_fade;
		float warn_pulse = 0.80 + 0.20 * sin(float(mod(t * 2.7, TAU_VAL)) - sea_t * 16.0);
		col += mix(vec3(0.24, 0.66, 1.00), vec3(0.76, 0.94, 1.00), clamp(warn_core, 0.0, 1.0)) * warn_core * 1.45 * warn_pulse * warn_sub_env;
	}

	float sdx = uv.x - sun_center_uv.x;
	float sun_sub_env = smoothstep(0.0, 0.08, srise) * (1.0 - smoothstep(0.38, 0.82, srise)) * (1.0 - ecl);
	if (sun_sub_env > 0.005 && sea_t < 0.52) {
		float sub_w = mix(0.085, 0.185, smoothstep(0.0, 0.55, srise));
		float sub_core = exp(-(sdx * sdx) / max(sub_w * sub_w, 0.002)) * exp(-sea_t * 5.8) * (1.0 - smoothstep(0.24, 0.50, sea_t));
		col += vec3(1.00, 0.76, 0.28) * sub_core * (0.68 + 0.32 * crest_h) * sun_sub_env * 1.25;
	}

	// Single shared micro-facet glint layer for Sunpath, Moonpath, Twin Moonpath & Eclipse Corona
	float sum_rs = rise + srise;
	float w_sun_orb = sum_rs > 0.001 ? clamp(srise / sum_rs, 0.0, 1.0) : 0.0;
	float use_sun = clamp(max(srise, max(day, dawn * 0.85)), 0.0, 1.0);
	float cel_vis = max(smoothstep(0.04, 0.58, max(rise, srise)), dawn * 0.72);
	float active_lum = mix(mix(lum, slum, clamp(max(day, w_sun_orb), 0.0, 1.0)), slum, twin_sep);
	float active_dx = mix(mix(dx, sdx, clamp(max(w_sun_orb, day * (1.0 - rise)), 0.0, 1.0)), sdx, twin_sep);

	float flare = clamp(flare_intensity, 0.0, 1.0);
	float fhit = clamp(flare_hit_pulse, 0.0, 1.0);
	vec3 L = normalize(vec3(-active_dx * 1.15, mix(0.16, 0.28, max(rise, srise)), 1.0));
	float ndoth = max(dot(N, normalize(L + V)), 0.0);

	float base_fan_w = mix(
		mix(0.092, 0.32, sea_t) * (0.88 + 0.22 * blood),
		mix(0.148, 0.44, sea_t) * (0.96 + 0.18 * zenith_b + 0.14 * flare),
		use_sun
	);
	base_fan_w = mix(base_fan_w, mix(0.105, 0.31, sea_t) * (0.96 + 0.18 * zenith_b + 0.14 * flare), twin_sep);
	float solid_bar_keep = (1.0 - ecl * 0.92) * (1.0 - ew * 0.70);
	float path_env = exp(-(active_dx * active_dx) / max(base_fan_w * base_fan_w * 0.62, 0.004)) * cel_vis * solid_bar_keep;

	float s16 = fast_spec16(ndoth);
	float spec_broad = s16 * (0.55 + 0.65 * crest_h);
	float s64 = (s16 * s16) * (s16 * s16);
	float spec_sharp = s64 * 1.85;

	float wave_gl_warp = (h_c - 0.5) * 0.95;
	highp vec2 gl_shift = mod(vec2(travel_x * 2.35 + travel * 1.35, -t * 0.68), NOISE_PERIOD);
	float gl_a = ocean_glint_layer(vec2(wp_local.x * 2.35, wp_local.y * 5.80), gl_shift, t, wave_gl_warp, 1.7);
	float gl_raw = gl_a * 1.18 * smoothstep(0.36, 0.78, h_c + max(-N.z, 0.0) * 0.18);
	float glint_spark = gl_raw * (0.20 + (2.05 + 0.65 * flare) * path_env);

	vec3 moon_path_c = mix(mix(vec3(0.84, 0.93, 1.00), vec3(0.76, 0.98, 1.00), frost * 0.75), vec3(1.00, 0.42, 0.16), blood);
	vec3 sun_path_c = mix(vec3(1.00, 0.74, 0.26), vec3(1.00, 0.88, 0.46), clamp(day * 0.65 + zenith_b * 0.45 + flare * 0.35, 0.0, 1.0));
	vec3 sun_glint_c = mix(vec3(1.00, 0.92, 0.62), vec3(1.00, 0.99, 0.88), clamp(day * 0.45 + zenith_b * 0.55 + flare * 0.45, 0.0, 1.0));
	vec3 path_c = mix(moon_path_c, sun_path_c, use_sun);
	vec3 glint_c = mix(moon_path_c * 1.06, sun_glint_c, use_sun);

	float liquid_sheen = path_env * (0.34 + 0.66 * smoothstep(0.30, 0.76, h_c + N.z * 0.32));
	col = mix(col, path_c, clamp(liquid_sheen * mix(0.56, 0.76 + 0.12 * flare, use_sun) * clamp(active_lum, 0.75, 1.55), 0.0, 0.91));
	vec3 shoulder = max(vec3(1.0) - col * 0.34, vec3(0.26));
	col += path_c * shoulder * spec_broad * (0.26 * solid_bar_keep + (1.32 + 0.45 * flare) * path_env) * clamp(active_lum, 0.8, 1.85);
	col += glint_c * shoulder * (spec_sharp * (0.18 * solid_bar_keep + (1.42 + 0.55 * flare) * path_env) + glint_spark * 1.48 * solid_bar_keep) * clamp(active_lum, 0.8, 2.0) * (1.0 + 0.35 * max(strike_pulse, fhit * 0.75));

	// Second cool silver-blue Moonpath when twin stars separate horizontally
	float twin_moon_env = 0.0;
	if (twin_sep > 0.005) {
		float twin_moon_w = twin_sep * (1.0 - ecl) * smoothstep(0.04, 0.58, rise) * solid_bar_keep;
		if (twin_moon_w > 0.004) {
			vec3 L_m = normalize(vec3(-dx * 1.15, mix(0.16, 0.28, rise), 1.0));
			float m16 = fast_spec16(max(dot(N, normalize(L_m + V)), 0.0));
			float moon_fan_w = mix(0.082, 0.26, sea_t);
			float moon_env = exp(-(dx * dx) / max(moon_fan_w * moon_fan_w * 0.62, 0.003)) * twin_moon_w;
			twin_moon_env = moon_env;
			float moon_cool_w = moon_fan_w * 1.55;
			col = mix(col, col * vec3(0.70, 0.86, 1.14) + vec3(0.02, 0.07, 0.16), min(exp(-(dx * dx) / max(moon_cool_w * moon_cool_w, 0.008)) * twin_moon_w * 0.55, 0.55));
			float m_lum = clamp(lum, 0.75, 1.65);
			col = mix(col, moon_path_c, clamp(moon_env * (0.34 + 0.66 * smoothstep(0.30, 0.76, h_c + N.z * 0.32)) * 0.66 * m_lum, 0.0, 0.90));
			vec3 m_sh = max(vec3(1.0) - col * 0.32, vec3(0.28));
			col += (moon_path_c * m16 * (0.55 + 0.65 * crest_h) * 1.32 + vec3(0.92, 0.97, 1.00) * ((m16 * m16) * (m16 * m16) * 2.4 + gl_raw * 2.9)) * m_sh * moon_env * m_lum;
		}
	}

	// Total Solar Eclipse hollow corona ring reflection (reuses shared gl_raw)
	if (ecl > 0.005) {
		float ring_u = dx_c / mix(0.094, 0.232, sea_sqrt);
		float ring_v = (sea_t - 0.235) / 0.195;
		float refl_r = length(vec2(ring_u + N.x * 0.42, ring_v + N.z * 0.46));

		float dark_void = exp(-refl_r * refl_r * 3.1) * (1.0 - smoothstep(0.04, 0.68, sea_t)) * (0.72 + 0.28 * (1.0 - crest_h));
		col *= mix(1.0, 0.38, dark_void * ecl);

		float wave_slats = smoothstep(0.28, 0.84, h_c * 0.68 + N.z * 0.72);
		float hollow_ring = exp(-abs(refl_r - 1.03) * 5.2) * smoothstep(0.56, 0.92, refl_r);
		float wing_d = abs(ring_u + N.x * 0.28) - 1.38;
		float wing_refl = exp(-(wing_d * wing_d) / 0.46) * exp(-sea_t * 3.2) * (0.48 + 0.52 * syz);
		float kiss_d = abs(dx_c) - 0.098;
		float wing_kiss = exp(-(kiss_d * kiss_d) / 0.0018) * exp(-sea_t * 10.5) * (0.55 + 0.45 * wave_slats);

		float sea_ring_fade = 1.0 - smoothstep(0.04, 0.90, sea_t);
		float ring_band = (hollow_ring * (1.08 + 0.42 * syz) + wing_refl * 0.56 + wing_kiss * 0.68) * (0.14 + 0.86 * wave_slats) * sea_ring_fade;
		float ring_zone = clamp((hollow_ring * 1.25 + wing_refl * 0.60 + wing_kiss * 0.55) * sea_ring_fade, 0.0, 1.35);

		vec3 ecl_ring_c = mix(vec3(0.66, 0.60, 0.90), vec3(1.00, 0.91, 0.72), clamp(hollow_ring * 1.05 + wing_kiss * 0.75 + dring * 0.45, 0.0, 1.0));
		vec3 ecl_glint_c = mix(vec3(0.95, 0.94, 1.00), vec3(1.00, 0.97, 0.86), 0.52 + 0.48 * dring);
		float amb_fade = 1.0 - smoothstep(0.20, 0.58, sea_t);
		float ecl_glints;
		if (is_mobile) {
			ecl_glints = gl_raw * 1.95 * (0.09 * amb_fade + 2.15 * ring_zone) + spec_sharp * 0.58 * clamp(ring_band, 0.0, 1.0);
		} else {
			float ecl_sparkles = 0.0;
			if (ring_zone > 0.008 || amb_fade > 0.02) {
				highp vec2 ef_a_shift = mod(vec2(travel_x * 2.55 + travel * 1.40, -t * 0.74), NOISE_PERIOD);
				float ecl_facet_a = ocean_glint_layer(vec2(wp_local.x * 2.55, wp_local.y * 7.60), ef_a_shift, t, wave_gl_warp * 1.15, 3.1);
				ecl_sparkles = ecl_facet_a * 0.92 * smoothstep(0.26, 0.78, h_c + N.z * 0.38);
			}
			ecl_glints = (ecl_sparkles * 1.55 + gl_raw * 0.72) * (0.09 * amb_fade + 2.30 * ring_zone)
				+ spec_sharp * 0.58 * clamp(ring_band, 0.0, 1.0);
		}

		vec3 ecl_sh = max(vec3(1.0) - col * 0.28, vec3(0.32));
		col += ecl_ring_c * ecl_sh * ring_band * 0.82 * ecl * (1.0 + 0.42 * dring + 0.24 * strike_pulse);
		col += ecl_glint_c * ecl_sh * ecl_glints * 1.34 * ecl * (1.0 + 0.55 * dring + 0.35 * max(strike_pulse, fhit * 0.75));
	}

	// Chord-width parting collars during Moon/Sun horizon emergence
	float dy_hor = eff_horizon - moon_center_uv.y;
	if (abs(dy_hor) < moon_radius_y * 1.06 && rise > 0.04 && sea_t < 0.38) {
		float chord_uv_x = sqrt(max(0.0004, moon_radius_y * moon_radius_y - dy_hor * dy_hor)) / 2.133333;
		float dist_chord = abs(dx) / max(chord_uv_x * 1.22, 0.015);
		float cu = max(dist_chord - 0.55, 0.0) * 1.85;
		float hu = (dist_chord - 0.96) * 5.2;
		float wake = (0.52 + 0.48 * sin(sea_t * 68.0 - float(mod(t * 8.0, TAU_VAL)))) * exp(-sea_t * 12.0) * (1.0 - smoothstep(0.16, 0.36, sea_t));
		col += mix(vec3(0.88, 0.97, 1.00), vec3(0.86, 0.76, 1.00), ecl) * (exp(-(cu * cu)) * 0.75 * (1.0 - ecl * 0.75) + exp(-(hu * hu)) * 0.85) * wake * 1.15;
	}

	float sdy_hor = eff_horizon - sun_center_uv.y;
	if (abs(sdy_hor) < sun_radius_y * 1.22 && srise > 0.04 && sea_t < 0.46) {
		float chord_uv_x = sqrt(max(0.0020, sun_radius_y * sun_radius_y - min(sdy_hor * sdy_hor, sun_radius_y * sun_radius_y * 0.88))) / 2.133333;
		float dist_chord = abs(sdx) / max(chord_uv_x * 1.24, 0.022);
		float mu_c = max(dist_chord - 0.48, 0.0) * 1.75;
		float su_c = (dist_chord - 0.92) * 4.5;
		float boil = (0.58 + 0.42 * sin(sea_t * 58.0 - float(mod(t * 6.8, TAU_VAL)) + h_c * 4.0)) * exp(-sea_t * 9.5) * (1.0 - smoothstep(0.20, 0.44, sea_t));
		col += mix(vec3(1.00, 0.92, 0.58), vec3(0.96, 0.84, 0.98), ecl * 0.65) * (exp(-(mu_c * mu_c)) * 0.92 * (1.0 - ecl * 0.88) + exp(-(su_c * su_c)) * 0.78 * mix(1.0, 1.15, ecl)) * boil * 1.28;
	}

	// Wave-crest whitecaps during surge / high tide (wind-sheared fbm2 lace on Desktop LowPerf; fast slope whitecaps on Mobile)
	float foam_env = max(smoothstep(0.015, 0.14, lift_pos), smoothstep(0.52, 0.74, tide_level) * max(1.0 - day, ecl));
	if (sea_t > 0.04 && foam_env > 0.005) {
		float foam_thresh = mix(0.76, 0.52, clamp(lift_pos * 1.05 + tide_level * 0.24 * (1.0 - day * (1.0 - ecl)), 0.0, 1.0));
		float crest_slope;
		float foam_lace;
		if (is_mobile) {
			crest_slope = smoothstep(foam_thresh, foam_thresh + 0.22, h_c + max(-N.z, 0.0) * 0.36);
			foam_lace = crest_slope * smoothstep(0.04, 0.34, sea_t) * foam_env;
		} else {
			const vec2 fm_c0 = vec2(1.14, 0.42);
			const vec2 fm_c1 = vec2(-0.88, 2.38);
			highp vec2 fm_sh = mod(fm_c0 * travel_x + vec2(travel * 0.8 + 2.1, -t * 1.70), NOISE_PERIOD);
			float foam_n = fbm2(fm_c0 * wp_local.x + fm_c1 * wp_local.y + fm_sh);
			crest_slope = smoothstep(0.48, 0.84, h_c + max(-N.z, 0.0) * 0.38);
			float fm_d_th = mix(0.72, 0.44, clamp(lift_pos * 1.05 + tide_level * 0.24 * (1.0 - day * (1.0 - ecl)), 0.0, 1.0));
			foam_lace = smoothstep(fm_d_th, fm_d_th + 0.19, foam_n) * crest_slope * smoothstep(0.04, 0.34, sea_t) * foam_env;
		}
		vec3 foam_col = mix(mix(vec3(0.88, 0.96, 1.00), vec3(0.86, 0.99, 1.00), frost * 0.75), vec3(1.00, 0.64, 0.48), blood * 0.78);
		foam_col = mix(foam_col, vec3(1.00, 0.91, 0.70), ecl * 0.88);
		col = mix(col, foam_col, clamp(foam_lace * (0.24 + 0.48 * lift_pos), 0.0, 0.78));
		col += foam_col * gl_raw * crest_slope * (0.35 + 0.65 * lift_pos) * foam_env;
	}

	// Atmospheric horizon mist veil
	float mist_h = exp(-sea_t * mix(14.5, 8.2, lift_pos));
	vec3 mist_col = mix(sky_h, path_c, clamp(path_env * 0.65, 0.0, 0.85));
	if (ecl > 0.005) {
		float corona_edge_d = abs(dx_c) - 0.102;
		vec3 ecl_mist = mix(sky_h, vec3(1.00, 0.93, 0.80), exp(-(corona_edge_d * corona_edge_d) / 0.0024) * 0.62);
		ecl_mist = mix(ecl_mist, vec3(0.10, 0.08, 0.16), exp(-(dx_c * dx_c) / 0.0038) * 0.72);
		mist_col = mix(mist_col, ecl_mist, ecl);
	}
	if (twin_moon_env > 0.004) {
		mist_col = mix(mist_col, mix(vec3(0.58, 0.76, 0.96), moon_path_c, 0.62), clamp(twin_moon_env * 0.72, 0.0, 0.82));
	}
	if (lift_pos > 0.01) {
		vec3 surge_mist_c = mix(mix(vec3(0.68, 0.82, 0.96), vec3(0.80, 0.96, 1.00), frost * 0.75), vec3(0.86, 0.32, 0.24), blood * 0.75);
		mist_col = mix(mist_col, mix(surge_mist_c, vec3(0.82, 0.62, 0.44), ecl * 0.82), lift_pos * 0.48);
	}
	col = mix(col, mist_col, clamp(mist_h * mix(0.62, mix(0.78, 0.68, ecl), use_sun) * (1.0 + 0.20 * lift_pos), 0.0, 0.92));

	float parapet_sh = smoothstep(0.402, 0.456, uv.y) * mix(0.24, 0.16, day * (1.0 - ecl));
	col = mix(col, deep_c * 0.55, parapet_sh);
	return clamp(col, vec3(0.0), vec3(1.0));
}

void fragment() {
	vec2 full_uv = vec2(UV.x, mix(uv_y_range.x, uv_y_range.y, UV.y));
	if (full_uv.y > cutoff_y) {
		discard;
	}
	if (has_sky_occluder_mask > 0.5) {
		if (textureLod(sky_occluder_mask, full_uv, 2.5).r < 0.002) {
			discard;
		}
	}

	highp float t = (time_sec >= 0.0 ? time_sec : TIME);
	highp float travel = travel_offset * motion_direction;
	float ecl = clamp(eclipse_mix, 0.0, 1.0);

	float day_settle = smoothstep(0.0, 0.85, max(dawn_progress, sun_daylight_mix)) * 0.022;
	float eff_horizon = sea_horizon_y + day_settle - tide_level * 0.012 * (1.0 - sun_daylight_mix * (1.0 - ecl)) - tide_surge_lift * 0.036;
	float surge_p = max(0.0, tide_surge_lift);
	highp float we_p1 = mod(travel * 2.4 - t * 1.5, TAU_VAL);
	highp float we_p2 = mod(-travel * 1.4 - t * 2.2, TAU_VAL);
	float split_y = eff_horizon
		+ sin(full_uv.x * 24.0 + float(we_p1)) * (0.0014 + 0.0036 * surge_p)
		+ sin(full_uv.x * 13.5 + float(we_p2)) * (0.0042 * surge_p);

	float sea_blend = smoothstep(split_y - 0.0045, split_y + 0.0045, full_uv.y);
	vec3 col;
	if (sea_blend <= 0.001) {
		col = render_celestial_sky(full_uv, clamp(full_uv.y / max(split_y, 0.01), 0.0, 1.0), travel, t);
	} else if (sea_blend >= 0.999) {
		col = render_celestial_ocean(full_uv, max(0.0, full_uv.y - split_y) / max(0.50 - split_y, 0.05), eff_horizon, travel, t);
	} else {
		vec3 c_sky = render_celestial_sky(full_uv, clamp(full_uv.y / max(split_y, 0.01), 0.0, 1.0), travel, t);
		vec3 c_sea = render_celestial_ocean(full_uv, max(0.0, full_uv.y - split_y) / max(0.50 - split_y, 0.05), eff_horizon, travel, t);
		col = mix(c_sky, c_sea, sea_blend);
	}

	COLOR = vec4(clamp(col, vec3(0.0), vec3(1.0)), 1.0);
}
