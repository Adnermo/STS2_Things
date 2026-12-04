shader_type canvas_item;
render_mode unshaded;

// "Sun and Moon" (“日与月”) — Cinema-Grade Optical Coastal Ocean & Celestial Sky Backdrop (Tri-Phase Moon / Sun / Solar Eclipse).
// Supports:
//   - Phase 1: Silver / Frost / Blood Moon coastal night sky, starfield & specular Moonpath
//   - Phase 2: Dawn Rest crepuscular shafts, Colossal Sunrise mirage bridge, Daylight / Scorch / Zenith Sunpath
//   - Phase 3: Eclipse Warning (bruised indigo zenith + cold subsurface silver-blue ocean omen) -> Total Eclipse Midday Twilight
//              (deep obsidian-indigo zenith with returning stars, 360° burnt-copper/amber horizon ring, and obsidian-indigo ocean
//              reflecting the hollow luminous pearlescent-white / champagne-gold / twilight-violet Eclipse Corona ring!)

uniform float time_sec = -1.0;
uniform float travel_offset = 0.0;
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
		u.y);
}

float ocean_glint_layer(vec2 p, float t, float seed) {
	float row_id = floor(p.y);
	float row_shift = hash21(vec2(row_id, seed + 13.7)) * 17.3;
	vec2 sp = vec2(p.x + row_shift, p.y);
	vec2 cell = floor(sp);
	vec2 f = fract(sp) - 0.5;
	vec2 rnd = hash22(cell + vec2(seed, seed * 1.73));

	vec2 jitter = (rnd - 0.5) * vec2(0.24, 0.20);
	vec2 d = f - jitter;
	float win_x = smoothstep(0.50, 0.14, abs(f.x));
	float win_y = smoothstep(0.50, 0.18, abs(f.y));
	float blade = exp(-abs(d.x) * 4.4) * exp(-abs(d.y) * 11.5) * win_x * win_y;

	float tw = pow(0.5 + 0.5 * sin(t * mix(2.6, 5.4, rnd.x) + rnd.y * 23.0), 2.0);
	float gate = smoothstep(0.32, 0.84, rnd.x);
	return blade * tw * gate;
}

float fbm3(vec2 p) {
	float v = 0.0;
	float amp = 0.54;
	const mat2 rot = mat2(vec2(0.80, -0.60), vec2(0.60, 0.80));
	for (int i = 0; i < 3; i++) {
		v += amp * value_noise(p);
		p = rot * p * 2.03 + vec2(11.3, 7.1);
		amp *= 0.5;
	}
	return v;
}

float ocean_height(vec2 wp, float t, float chop, float surge, float detail_w) {
	float h = 0.0;
	vec2 d1 = vec2(0.88, 0.47);
	float ph1 = dot(wp, d1) * 1.15 - t * 1.10;
	h += (0.50 + 0.50 * sin(ph1 + 0.55 * sin(wp.x * 0.42 - wp.y * 0.28))) * (0.36 + 0.14 * surge);

	vec2 d2 = vec2(-0.76, 0.65);
	float ph2 = dot(wp, d2) * 1.65 - t * 1.45;
	h += (0.50 + 0.50 * sin(ph2 + 0.45 * cos(wp.x * 0.55 + wp.y * 0.35))) * (0.24 + 0.12 * surge);

	// Dramatic rolling perspective ocean swells when tide_surge_lift > 0 (Moon Tidal Surge / Eclipse Coronal Surge)
	if (surge > 0.005) {
		float sw_ph = wp.y * 0.96 - wp.x * 0.22 - t * 2.15 + 0.65 * sin(wp.x * 0.34 + t * 0.75);
		float swell_ridge = pow(max(0.50 + 0.50 * sin(sw_ph), 0.0001), 1.55);
		float cross_sw = 0.50 + 0.50 * sin(wp.y * 1.68 + wp.x * 0.48 - t * 2.75);
		h += (swell_ridge * 0.44 + cross_sw * 0.20) * surge;
	}

	float n1 = value_noise(wp * vec2(0.72, 1.18) + vec2(t * 0.22, -t * 0.52));
	float n2 = value_noise(wp * vec2(1.75, 2.65) + vec2(-t * 0.38, -t * 0.82) + vec2(7.3, 4.1));
	// Skip sub-pixel high-frequency octave near horizon (reduces horizon aliasing shimmer AND saves 3 noise calls/px!)
	float n3 = detail_w > 0.01
		? value_noise(wp * vec2(3.80, 5.40) + vec2(t * 0.65, -t * 1.25) + vec2(15.2, 9.7)) * detail_w
		: 0.5 * 0.0;
	h += (n1 * 0.52 + n2 * (0.32 + 0.16 * (1.0 - detail_w)) + n3 * 0.16) * (0.46 + 0.26 * chop + 0.16 * surge);
	return h;
}

// Dual-layer crisp astronomical starfield (isotropic 32:15 cells -> mathematically round pinpoints!)
// Layer 1: Rare bright 1st-magnitude pinpoint stars with tight core + hairline diamond twinkle
// Layer 2: Rich subtle background field of tiny 3rd-magnitude pinpoint stars
vec3 star_field(vec2 uv, float travel, float t) {
	vec3 stars = vec3(0.0);

	// Layer 1: Rare bright 1st-magnitude pinpoint stars (40.0 / 18.75 = 2.1333 exact 32:15 aspect)
	vec2 p1 = vec2(uv.x * 40.0 + travel * 0.14, uv.y * 18.75);
	vec2 c1 = floor(p1);
	float pres1 = hash21(c1 + vec2(31.7, 73.1));
	if (pres1 > 0.855) {
		vec2 rnd1 = hash22(c1 + vec2(5.1, 11.3));
		vec2 diff1 = (fract(p1) - 0.5) - (rnd1 - 0.5) * 0.58;
		float d2 = dot(diff1, diff1);
		if (d2 < 0.045) {
			float d1 = sqrt(d2);
			float mag1 = smoothstep(0.855, 0.996, pres1);
			float core1 = smoothstep(mix(0.020, 0.036, mag1), 0.0, d1);
			float halo1 = exp(-d1 * 64.0) * (0.18 + 0.16 * mag1);
			float tw1 = 0.68 + 0.32 * sin(t * mix(2.1, 4.8, rnd1.y) + rnd1.x * 24.0);
			// Subtle hairline 4-point diamond sparkle on brightest 1st-magnitude stars
			float cross_h = exp(-abs(diff1.y) * 175.0) * exp(-abs(diff1.x) * 24.0);
			float cross_v = exp(-abs(diff1.x) * 175.0) * exp(-abs(diff1.y) * 24.0);
			float diamond = (cross_h + cross_v) * smoothstep(0.32, 0.95, mag1) * (0.45 + 0.55 * tw1) * 0.48;
			vec3 col1 = mix(vec3(0.76, 0.89, 1.00), vec3(1.00, 0.94, 0.82), rnd1.x);
			stars += col1 * (core1 * 1.08 + halo1 + diamond) * tw1 * (0.55 + 0.58 * mag1);
		}
	}

	// Layer 2: Rich subtle field of tiny pinpoint 3rd-magnitude stars (96.0 / 45.0 = 2.1333 aspect)
	vec2 p2 = vec2(uv.x * 96.0 + travel * 0.14 + 19.7, uv.y * 45.0 + 7.3);
	vec2 c2 = floor(p2);
	float pres2 = hash21(c2 + vec2(61.3, 19.9));
	if (pres2 > 0.72) {
		vec2 rnd2 = hash22(c2 + vec2(13.7, 29.1));
		vec2 diff2 = (fract(p2) - 0.5) - (rnd2 - 0.5) * 0.62;
		float d2_sq = dot(diff2, diff2);
		if (d2_sq < 0.016) {
			float d2 = sqrt(d2_sq);
			float mag2 = smoothstep(0.72, 0.995, pres2);
			float core2 = smoothstep(mix(0.032, 0.058, mag2), 0.0, d2);
			float halo2 = exp(-d2 * 42.0) * 0.14;
			float tw2 = 0.62 + 0.38 * sin(t * mix(1.6, 4.2, rnd2.y) + rnd2.x * 31.0);
			vec3 col2 = mix(vec3(0.74, 0.86, 1.00), vec3(0.98, 0.95, 0.88), rnd2.x);
			stars += col2 * (core2 + halo2) * tw2 * (0.20 + 0.38 * mag2);
		}
	}

	return stars;
}

// Compute shared atmospheric sky palette so ocean Fresnel reflections match the live sky 100% seamlessly!
void eval_sky_palette(
	float rise, float blood, float frost, float dawn, float day, float zenith_b, float scorch,
	float ewarn, float ecl, float syz, float dring,
	out vec3 zenith, out vec3 mid, out vec3 horizon)
{
	vec3 silver_zenith  = mix(vec3(0.014, 0.030, 0.084), vec3(0.024, 0.064, 0.158), rise);
	vec3 silver_mid     = mix(vec3(0.032, 0.070, 0.160), vec3(0.065, 0.160, 0.318), rise);
	vec3 silver_horizon = mix(vec3(0.082, 0.152, 0.270), vec3(0.235, 0.415, 0.605), rise);

	vec3 frost_zenith   = vec3(0.028, 0.092, 0.205);
	vec3 frost_mid      = vec3(0.092, 0.255, 0.435);
	vec3 frost_horizon  = vec3(0.410, 0.690, 0.855);

	vec3 blood_zenith   = vec3(0.042, 0.008, 0.024);
	vec3 blood_mid      = vec3(0.180, 0.020, 0.038);
	vec3 blood_horizon  = vec3(0.510, 0.092, 0.068);

	zenith  = mix(mix(silver_zenith,  frost_zenith,  frost * 0.74), blood_zenith,  blood);
	mid     = mix(mix(silver_mid,     frost_mid,     frost * 0.74), blood_mid,     blood);
	horizon = mix(mix(silver_horizon, frost_horizon, frost * 0.74), blood_horizon, blood);

	if (dawn > 0.002) {
		float d_late = smoothstep(0.32, 1.0, dawn);
		vec3 dawn_z = mix(vec3(0.064, 0.060, 0.190), vec3(0.110, 0.215, 0.455), d_late);
		vec3 dawn_m = mix(vec3(0.275, 0.165, 0.320), vec3(0.585, 0.375, 0.405), d_late);
		vec3 dawn_h = mix(vec3(0.785, 0.395, 0.325), vec3(1.000, 0.725, 0.380), d_late);
		float dawn_w = smoothstep(0.0, 0.55, dawn);
		zenith  = mix(zenith,  dawn_z, dawn_w);
		mid     = mix(mid,     dawn_m, dawn_w);
		horizon = mix(horizon, dawn_h, dawn_w);
	}

	if (day > 0.002) {
		vec3 day_z = vec3(0.088, 0.290, 0.640);
		vec3 day_m = vec3(0.300, 0.555, 0.825);
		vec3 day_h = vec3(1.000, 0.855, 0.575);

		vec3 scorch_z = vec3(0.200, 0.190, 0.360);
		vec3 scorch_m = vec3(0.680, 0.365, 0.220);
		vec3 scorch_h = vec3(1.000, 0.715, 0.310);

		vec3 zb_z = vec3(0.110, 0.165, 0.380);
		vec3 zb_m = vec3(0.700, 0.370, 0.125);
		vec3 zb_h = vec3(1.000, 0.785, 0.340);

		vec3 sun_z = mix(mix(day_z, scorch_z, scorch * 0.68), zb_z, zenith_b);
		vec3 sun_m = mix(mix(day_m, scorch_m, scorch * 0.68), zb_m, zenith_b);
		vec3 sun_h = mix(mix(day_h, scorch_h, scorch * 0.68), zb_h, zenith_b);

		zenith  = mix(zenith,  sun_z, day);
		mid     = mix(mid,     sun_m, day);
		horizon = mix(horizon, sun_h, day);
	}

	// Beat 1 Eclipse Warning: zenith bruises deeply into ominous twilight indigo-violet while horizon cools to brooding copper
	float eff_warn = ewarn * (1.0 - ecl);
	if (eff_warn > 0.002) {
		vec3 warn_z = vec3(0.020, 0.024, 0.092);
		vec3 warn_m = vec3(0.155, 0.108, 0.215);
		vec3 warn_h = vec3(0.710, 0.385, 0.200);
		zenith  = mix(zenith,  warn_z, eff_warn * 0.92);
		mid     = mix(mid,     warn_m, eff_warn * 0.82);
		horizon = mix(horizon, warn_h, eff_warn * 0.68);
	}

	// Phase 3 Total Solar Eclipse: Dramatic Midday Twilight (deep obsidian-indigo zenith + 360° burnt-copper/amber horizon ring!)
	if (ecl > 0.002) {
		vec3 ecl_z = vec3(0.015, 0.016, 0.045) + vec3(0.008, 0.006, 0.018) * (syz * 0.45 + dring * 0.35);
		vec3 ecl_m = vec3(0.055, 0.042, 0.115) + vec3(0.025, 0.015, 0.040) * (syz * 0.45 + dring * 0.30);
		vec3 ecl_h = vec3(0.620, 0.280, 0.160) + vec3(0.140, 0.095, 0.055) * (syz * 0.40 + dring * 0.45);
		zenith  = mix(zenith,  ecl_z, ecl);
		mid     = mix(mid,     ecl_m, ecl);
		horizon = mix(horizon, ecl_h, ecl);
	}
}

vec3 render_celestial_sky(vec2 uv, float h_norm, float travel, float t) {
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

	// Crisp pinpoint stars visible in Night, faint omen stars emerging in Beat 1 bruised zenith, and returning vividly during Total Solar Eclipse!
	float night_star_fade = (1.0 - smoothstep(0.08, 0.74, dawn)) * (1.0 - smoothstep(0.0, 0.25, day));
	float warn_star_fade = smoothstep(0.32, 0.96, ewarn) * (1.0 - ecl) * (1.0 - smoothstep(0.26, 0.56, h_norm)) * 0.55;
	float ecl_star_fade = smoothstep(0.25, 0.85, ecl);
	float star_day_fade = max(night_star_fade, max(ecl_star_fade, warn_star_fade));
	float star_clear = mix(smoothstep(0.16, 0.50, mdist), smoothstep(0.26, 0.62, sdist), max(ecl_star_fade, warn_star_fade));
	float star_band = 1.0 - smoothstep(mix(0.62, 0.52, ecl_star_fade), mix(0.98, 0.88, ecl_star_fade), h_norm);
	float star_vis = star_band * star_clear * (1.0 - blood * 0.45 * (1.0 - ecl)) * star_day_fade;
	if (star_vis > 0.02) {
		float star_gain = mix(0.96 - 0.24 * rise, 1.22, ecl_star_fade);
		col += star_field(uv, travel, t) * star_vis * star_gain;
	}

	// Serene asymmetric crepuscular dawn shafts fanning up from the empty center horizon during the Dawn Rest Turn!
	float dawn_rays_env = smoothstep(0.16, 0.85, dawn) * (1.0 - smoothstep(0.18, 0.92, day)) * (1.0 - ecl);
	if (dawn_rays_env > 0.005) {
		vec2 rel_h = (uv - vec2(0.50, sea_horizon_y + 0.030)) * aspect;
		float ang_h = atan(rel_h.y, rel_h.x);
		float dist_h = length(rel_h);
		float shaft_n = value_noise(vec2(ang_h * 9.5 + 1.8, t * 0.14)) * 0.65
			+ value_noise(vec2(ang_h * 21.0 - 0.7, t * 0.22)) * 0.35;
		float shafts = smoothstep(0.38, 0.86, shaft_n) * exp(-dist_h * 1.42) * smoothstep(0.04, 0.30, dist_h);
		float dawn_beacon = exp(-abs(uv.x - 0.50) * 3.1) * smoothstep(0.42, 1.0, h_norm);
		col += vec3(1.00, 0.80, 0.46) * (dawn_beacon * 0.48 + shafts * 0.34) * dawn_rays_env;
	}

	// Phase 1 Lunar sky scatter (attenuates cleanly as Moon enters solar eclipse shadow)
	if (rise > 0.005 && ecl < 0.995) {
		float moon_sky_w = 1.0 - max(ecl, smoothstep(0.20, 0.75, srise * rise));
		if (moon_sky_w > 0.005) {
			vec3 silver_glow = vec3(0.56, 0.78, 1.00);
			vec3 frost_glow  = vec3(0.62, 0.93, 1.00);
			vec3 blood_glow  = vec3(1.00, 0.25, 0.09);
			vec3 halo_tint = mix(mix(silver_glow, frost_glow, frost * 0.78), blood_glow, blood);

			float pre_rise_glow = smoothstep(0.0, 0.22, rise) * exp(-abs(uv.x - moon_center_uv.x) * 4.2) * smoothstep(0.58, 1.0, h_norm);
			col += halo_tint * pre_rise_glow * (0.28 + 0.16 * lum) * moon_sky_w;

			float scatter_wide = exp(-mdist * mix(2.35, 1.75, blood)) * mix(0.32, 0.26, blood);
			float scatter_core = exp(-mdist * mix(5.2, 3.5, blood)) * 0.44;
			col += halo_tint * (scatter_wide + scatter_core) * smoothstep(0.06, 0.55, rise) * lum * (0.82 + 0.42 * blood + 0.28 * strike_pulse) * moon_sky_w;
		}
	}

	// Phase 2 Solar atmospheric scatter -> transitions smoothly into deep pearlescent-violet Eclipse Corona sky glow!
	if (srise > 0.005) {
		float day_scat_keep = 1.0 - ecl * 0.84;
		if (day_scat_keep > 0.005) {
			vec3 sun_halo_col = mix(vec3(1.00, 0.80, 0.38), vec3(1.00, 0.76, 0.32), zenith_b);
			sun_halo_col = mix(sun_halo_col, vec3(1.00, 0.52, 0.18), scorch * 0.48);
			sun_halo_col = mix(sun_halo_col, vec3(0.84, 0.38, 0.16), ewarn * (1.0 - ecl) * 0.65);

			float sun_pre = smoothstep(0.0, 0.22, srise) * exp(-abs(uv.x - sun_center_uv.x) * 2.8) * smoothstep(0.45, 1.0, h_norm);
			col += sun_halo_col * sun_pre * (0.34 + 0.14 * clamp(slum, 0.8, 1.5)) * day_scat_keep;

			float sun_wide = exp(-sdist * mix(1.95, 1.55, zenith_b)) * mix(0.34, 0.42, zenith_b);
			float sun_core = exp(-sdist * mix(4.2, 3.1, zenith_b)) * 0.38;
			vec3 sky_shoulder = max(vec3(1.0) - col * 0.55, vec3(0.18));
			col += sun_halo_col * sky_shoulder * (sun_wide + sun_core) * smoothstep(0.05, 0.50, srise) * clamp(slum, 0.75, 1.65) * (0.86 + 0.24 * strike_pulse) * day_scat_keep;
		}

		if (ecl > 0.005) {
			// Smooth monotonic atmospheric corona scatter (ZERO concentric floating sky ring band!)
			float ecl_out = max(sdist - 0.155, 0.0);
			float ecl_wide = exp(-ecl_out * mix(3.1, 2.15, syz)) * (0.26 + 0.16 * syz);
			float ecl_near = exp(-ecl_out * mix(8.5, 5.8, syz)) * (0.22 + 0.16 * syz + 0.30 * dring);
			vec3 ecl_sky_glow = mix(vec3(0.42, 0.38, 0.68), vec3(0.98, 0.90, 0.78), clamp(ecl_near * 1.6 + dring * 0.55, 0.0, 1.0));
			col += ecl_sky_glow * (ecl_wide + ecl_near) * ecl * (1.0 + 0.34 * dring + 0.20 * strike_pulse);
		}
	}

	// Sweeping matte-gouache coastal clouds with smooth multi-phase sunlit / moonlit / eclipse-rimmed lighting
	vec2 c1_uv = vec2(uv.x * 3.8 + travel * 0.16 + t * 0.014 + 2.4, h_norm * 2.5);
	float c1_n = fbm3(c1_uv);
	float c1_body = smoothstep(0.45, 0.70, c1_n) * smoothstep(0.08, 0.40, h_norm) * (1.0 - smoothstep(0.80, 1.0, h_norm));
	if (c1_body > 0.004) {
		float sum_rs = rise + srise;
		float w_sun = sum_rs > 0.001 ? clamp(srise / sum_rs, 0.0, 1.0) : 0.0;
		vec2 light_uv = mix(moon_center_uv, sun_center_uv, w_sun);
		float light_dist = mix(mdist, sdist, w_sun);
		float light_vis = max(rise, max(srise, dawn * 0.85));
		vec2 to_light = normalize((light_uv - uv) * aspect + vec2(0.001));
		float c1_lit = fbm3(c1_uv + to_light * vec2(0.11, 0.08));
		float rim = smoothstep(-0.04, 0.11, c1_lit - c1_n + 0.035) * exp(-light_dist * 1.05) * smoothstep(0.06, 0.55, light_vis);

		vec3 c_dark = mix(mix(vec3(0.04, 0.09, 0.19), vec3(0.12, 0.26, 0.40), frost * 0.6), vec3(0.12, 0.022, 0.042), blood);
		vec3 c_rim  = mix(mix(vec3(0.78, 0.90, 1.00), vec3(0.86, 0.98, 1.00), frost * 0.75), vec3(1.00, 0.48, 0.22), blood) * clamp(lum, 0.8, 1.85);

		if (dawn > 0.002) {
			vec3 d_dark = vec3(0.32, 0.21, 0.34);
			vec3 d_rim  = vec3(1.00, 0.76, 0.46);
			c_dark = mix(c_dark, d_dark, smoothstep(0.0, 0.65, dawn));
			c_rim  = mix(c_rim,  d_rim,  smoothstep(0.0, 0.65, dawn));
		}
		if (day > 0.002) {
			vec3 s_dark = mix(vec3(0.44, 0.56, 0.74), vec3(0.74, 0.46, 0.26), max(scorch * 0.65, zenith_b * 0.82));
			vec3 s_rim  = mix(vec3(1.00, 0.95, 0.80), vec3(1.00, 0.98, 0.88), zenith_b) * clamp(slum, 0.85, 1.55);
			c_dark = mix(c_dark, s_dark, day);
			c_rim  = mix(c_rim,  s_rim,  day);
		}
		if (ewarn * (1.0 - ecl) > 0.002) {
			float ew = ewarn * (1.0 - ecl);
			c_dark = mix(c_dark, vec3(0.16, 0.12, 0.22), ew * 0.72);
			c_rim  = mix(c_rim,  vec3(0.92, 0.52, 0.28), ew * 0.68);
		}
		if (ecl > 0.002) {
			vec3 e_dark = vec3(0.030, 0.025, 0.068);
			vec3 e_rim  = mix(vec3(0.84, 0.44, 0.28), vec3(0.95, 0.90, 1.00), exp(-sdist * 2.1) * 0.82 + dring * 0.35);
			c_dark = mix(c_dark, e_dark, ecl);
			c_rim  = mix(c_rim,  e_rim,  ecl);
		}

		vec3 c_col = mix(c_dark, c_rim, clamp(rim * 1.42 + day * (1.0 - ecl) * 0.28, 0.0, 1.0));
		col = mix(col, c_col, c1_body * mix(0.76, mix(0.60, 0.74, ecl), day));
	}

	return clamp(col, vec3(0.0), vec3(1.0));
}

vec3 render_celestial_ocean(vec2 uv, float sea_t_raw, float eff_horizon, float travel, float t) {
	float sea_t = clamp(sea_t_raw, 0.0, 1.0);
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

	float z_dist = 1.0 / (max(sea_t_raw, 0.0) * 0.92 + 0.068);
	float world_x = (uv.x - 0.50) * z_dist * 4.4 + travel * 4.2;
	float world_z = z_dist * 1.45;
	vec2 wp = vec2(world_x, world_z);

	float eps = 0.075 + 0.045 * (1.0 - sea_t);
	float detail_w = smoothstep(0.06, 0.22, sea_t);
	float h_c = ocean_height(wp, t, chop, lift_pos, detail_w);
	float h_x = ocean_height(wp + vec2(eps, 0.0), t, chop, lift_pos, detail_w);
	float h_z = ocean_height(wp + vec2(0.0, eps), t, chop, lift_pos, detail_w);

	float slope_scale = mix(0.26, 0.64, pow(max(sea_t, 0.0001), 0.55)) * (1.0 + 0.72 * lift_pos);
	vec3 N = normalize(vec3((h_c - h_x) / eps * slope_scale, 1.0, (h_c - h_z) / eps * slope_scale * 1.48));

	vec3 V = normalize(vec3(-(uv.x - 0.50) * 0.85, mix(0.10, 0.44, pow(max(sea_t, 0.0001), 0.72)), 1.0));
	float ndotv = clamp(dot(N, V), 0.02, 1.0);

	float fresnel = 0.06 + 0.94 * pow(1.0 - ndotv, 3.6);
	fresnel = mix(fresnel, 0.78, exp(-sea_t * 10.0) * 0.65);

	// Deep translucent ocean body palette (Night / Frost / Blood / Dawn / Daylight / Eclipse Obsidian-Indigo)
	vec3 s_deep = mix(vec3(0.012, 0.042, 0.115), vec3(0.020, 0.095, 0.220), rise);
	vec3 s_shal = mix(vec3(0.036, 0.135, 0.285), vec3(0.065, 0.255, 0.460), rise);
	vec3 f_deep = vec3(0.032, 0.150, 0.310);
	vec3 f_shal = vec3(0.115, 0.415, 0.610);
	vec3 b_deep = vec3(0.075, 0.012, 0.028);
	vec3 b_shal = vec3(0.265, 0.042, 0.056);

	vec3 deep_c = mix(mix(s_deep, f_deep, frost * 0.74), b_deep, blood);
	vec3 shal_c = mix(mix(s_shal, f_shal, frost * 0.74), b_shal, blood);

	if (dawn > 0.002) {
		float d_late = smoothstep(0.32, 1.0, dawn);
		vec3 dd = mix(vec3(0.052, 0.062, 0.165), vec3(0.065, 0.135, 0.275), d_late);
		vec3 ds = mix(vec3(0.175, 0.140, 0.265), vec3(0.220, 0.265, 0.420), d_late);
		float dw = smoothstep(0.0, 0.58, dawn);
		deep_c = mix(deep_c, dd, dw);
		shal_c = mix(shal_c, ds, dw);
	}
	if (day > 0.002) {
		vec3 day_d = mix(vec3(0.018, 0.155, 0.375), vec3(0.095, 0.140, 0.265), max(scorch * 0.45, zenith_b * 0.42));
		vec3 day_s = mix(vec3(0.060, 0.390, 0.620), vec3(0.340, 0.295, 0.270), max(scorch * 0.42, zenith_b * 0.38));
		deep_c = mix(deep_c, day_d, day);
		shal_c = mix(shal_c, day_s, day);
	}
	if (ewarn * (1.0 - ecl) > 0.002) {
		float ew = ewarn * (1.0 - ecl);
		deep_c = mix(deep_c, vec3(0.010, 0.040, 0.125), ew * 0.80);
		shal_c = mix(shal_c, vec3(0.042, 0.132, 0.275), ew * 0.74);
	}
	if (ecl > 0.002) {
		deep_c = mix(deep_c, vec3(0.008, 0.010, 0.032), ecl);
		shal_c = mix(shal_c, vec3(0.032, 0.026, 0.084), ecl);
	}

	float crest_h = smoothstep(0.48, 0.86, h_c);
	vec3 water_body = mix(deep_c, shal_c, smoothstep(0.08, 0.85, 1.0 - sea_t * 0.55) * 0.65 + crest_h * 0.45);
	vec3 sss_col = mix(mix(vec3(0.08, 0.46, 0.68), vec3(0.24, 0.78, 0.90), frost * 0.7), vec3(0.68, 0.14, 0.10), blood);
	sss_col = mix(sss_col, mix(vec3(0.08, 0.62, 0.72), vec3(0.95, 0.68, 0.28), zenith_b * 0.65), day);
	sss_col = mix(sss_col, vec3(0.38, 0.26, 0.62), ecl);
	float sss_factor = crest_h * smoothstep(-0.12, 0.38, -N.z) * (0.28 + 0.42 * max(rise, day));
	water_body += sss_col * sss_factor;

	vec3 R = reflect(-V, N);
	float refl_h = clamp(1.0 - clamp(R.y * 2.2, 0.0, 1.0), 0.0, 1.0);
	vec3 sky_refl = mix(sky_m, sky_h, smoothstep(0.15, 0.95, refl_h));
	sky_refl = mix(sky_z, sky_refl, smoothstep(0.0, 0.55, refl_h));

	float dx_c = uv.x - 0.50;
	if (dawn > 0.01 && day < 0.98 && ecl < 0.95) {
		float df_u = dx_c / mix(0.22, 0.52, sea_t);
		float dawn_fan = exp(-(df_u * df_u));
		sky_refl += vec3(1.00, 0.66, 0.32) * dawn_fan * 0.36 * dawn * (1.0 - day * 0.65) * (1.0 - ecl);
	}

	vec3 col = mix(water_body, sky_refl, clamp(fresnel * 0.84, 0.10, 0.88));

	// --- Pre-Emergence Subsurface Bioluminescent Lunar / Molten-Gold Solar Glow Under the Waves ---
	float dx = uv.x - moon_center_uv.x;
	float sub_env = smoothstep(0.0, 0.08, rise) * (1.0 - smoothstep(0.35, 0.75, rise));
	if (sub_env > 0.005 && sea_t < 0.44) {
		float sub_w = mix(0.055, 0.115, smoothstep(0.0, 0.5, rise));
		float sub_core = exp(-(dx * dx) / max(sub_w * sub_w, 0.002)) * exp(-sea_t * 7.2);
		col += vec3(0.48, 0.84, 1.00) * sub_core * (0.65 + 0.35 * crest_h) * sub_env * 0.95;
	}

	// --- Beat 1 Eclipse Warning: Haunting Cold Silver-Blue Subsurface Lunar Glow Beneath the Dimming Sun! ---
	float warn_sub_env = ewarn * (1.0 - ecl * 0.88);
	if (warn_sub_env > 0.005 && sea_t < 0.72) {
		// Deepen warm ocean reflection slightly directly over the rising submerged Moon to heighten cold omen contrast
		float omen_shadow = exp(-(dx_c * dx_c) / 0.028) * exp(-sea_t * 3.0);
		col = mix(col, col * vec3(0.54, 0.76, 1.08), omen_shadow * warn_sub_env * 0.65);

		float warn_core = exp(-(dx_c * dx_c) / 0.015) * exp(-sea_t * 4.0);
		float warn_halo = exp(-(dx_c * dx_c) / 0.042) * exp(-sea_t * 2.5);
		float warn_pulse = 0.80 + 0.20 * sin(t * 2.7 - sea_t * 16.0);
		float warn_ripples = (0.45 + 0.55 * smoothstep(0.32, 0.82, h_c + N.z * 0.45));
		vec3 cold_sub_c = mix(vec3(0.24, 0.66, 1.00), vec3(0.76, 0.94, 1.00), clamp(warn_core * 0.95, 0.0, 1.0));
		col += cold_sub_c * (warn_core * 1.15 + warn_halo * 0.42) * warn_ripples * warn_pulse * warn_sub_env;
		// Shimmering cold lunar horizon meniscus right beneath the descending Sun's bottom limb
		float cold_edge = exp(-(dx_c * dx_c) / 0.0075) * exp(-sea_t * 14.5) * (0.65 + 0.35 * sin(sea_t * 54.0 - t * 6.0));
		col += vec3(0.74, 0.94, 1.00) * cold_edge * warn_sub_env * 0.88;
	}

	float sdx = uv.x - sun_center_uv.x;
	float sun_sub_env = smoothstep(0.0, 0.08, srise) * (1.0 - smoothstep(0.38, 0.82, srise)) * (1.0 - ecl);
	if (sun_sub_env > 0.005 && sea_t < 0.48) {
		float sub_w = mix(0.085, 0.185, smoothstep(0.0, 0.55, srise));
		float sub_core = exp(-(sdx * sdx) / max(sub_w * sub_w, 0.002)) * exp(-sea_t * 5.8);
		col += vec3(1.00, 0.76, 0.28) * sub_core * (0.68 + 0.32 * crest_h) * sun_sub_env * 1.25;
	}

	// =========================================================================
	// TRUE SPECULAR MICRO-FACET SUNPATH, MOONPATH, & TOTAL ECLIPSE HOLLOW CORONA RING REFLECTION!
	// =========================================================================
	float sum_rs = rise + srise;
	float w_sun_orb = sum_rs > 0.001 ? clamp(srise / sum_rs, 0.0, 1.0) : 0.0;
	float use_sun = clamp(max(srise, max(day, dawn * 0.85)), 0.0, 1.0);
	float cel_vis = max(smoothstep(0.04, 0.58, max(rise, srise)), dawn * 0.72);
	float active_lum = mix(lum, slum, clamp(max(day, w_sun_orb), 0.0, 1.0));
	float active_dx = mix(dx, sdx, clamp(max(w_sun_orb, day * (1.0 - rise)), 0.0, 1.0));

	float flare = clamp(flare_intensity, 0.0, 1.0);
	float fhit = clamp(flare_hit_pulse, 0.0, 1.0);

	float light_elev = mix(0.16, 0.28, max(rise, srise));
	vec3 L = normalize(vec3(-active_dx * 1.15, light_elev, 1.0));
	vec3 H_vec = normalize(L + V);
	float ndoth = max(dot(N, H_vec), 0.0);

	float base_fan_w = mix(
		mix(0.092, 0.32, sea_t) * (0.88 + 0.22 * blood),
		mix(0.148, 0.44, sea_t) * (0.96 + 0.18 * zenith_b + 0.14 * flare),
		use_sun);
	float solid_bar_keep = (1.0 - ecl * 0.92) * (1.0 - ewarn * (1.0 - ecl) * 0.70);
	float path_env = exp(-(active_dx * active_dx) / max(base_fan_w * base_fan_w * 0.62, 0.004)) * cel_vis * solid_bar_keep;

	float spec_broad = pow(ndoth, mix(26.0, 18.0, use_sun)) * (0.55 + 0.65 * crest_h);
	float spec_sharp = pow(ndoth, mix(140.0, 105.0, use_sun)) * 1.85;

	float gl_a = ocean_glint_layer(vec2(wp.x * 2.40 + travel * 1.4, wp.y * 5.80 - t * 0.65), t, 1.7);
	float gl_b = ecl < 0.95
		? ocean_glint_layer(vec2(wp.x * 3.25 + travel * 1.4 + 4.3, wp.y * 8.10 - t * 0.84 + 0.5), t, 9.3)
		: 0.0;
	float gl_raw = (gl_a * 0.82 + gl_b * 0.56) * smoothstep(0.42, 0.80, h_c);
	float glint_spark = gl_raw * (0.18 + (1.95 + 0.65 * flare) * path_env);

	vec3 moon_path_c = mix(mix(vec3(0.84, 0.93, 1.00), vec3(0.76, 0.98, 1.00), frost * 0.75), vec3(1.00, 0.42, 0.16), blood);
	vec3 sun_path_c  = mix(vec3(1.00, 0.74, 0.26), vec3(1.00, 0.88, 0.46), clamp(day * 0.65 + zenith_b * 0.45 + flare * 0.35, 0.0, 1.0));
	vec3 sun_glint_c = mix(vec3(1.00, 0.92, 0.62), vec3(1.00, 0.99, 0.88), clamp(day * 0.45 + zenith_b * 0.55 + flare * 0.45, 0.0, 1.0));

	vec3 path_c = mix(moon_path_c, sun_path_c, use_sun);
	vec3 glint_c = mix(moon_path_c * 1.06, sun_glint_c, use_sun);

	float liquid_sheen = path_env * (0.36 + 0.64 * smoothstep(0.32, 0.76, h_c + N.z * 0.35));
	col = mix(col, path_c, clamp(liquid_sheen * mix(0.56, 0.78 + 0.12 * flare, use_sun) * clamp(active_lum, 0.75, 1.55), 0.0, 0.92));
	vec3 shoulder = max(vec3(1.0) - col * 0.34, vec3(0.26));
	col += path_c * shoulder * spec_broad * (0.28 * solid_bar_keep + (1.35 + 0.45 * flare) * path_env) * clamp(active_lum, 0.8, 1.85);
	col += glint_c * shoulder * (spec_sharp * (0.20 * solid_bar_keep + (1.45 + 0.55 * flare) * path_env) + glint_spark * 1.45 * solid_bar_keep) * clamp(active_lum, 0.8, 2.0) * (1.0 + 0.35 * max(strike_pulse, fhit * 0.75));

	// --- TOTAL ECLIPSE HOLLOW LUMINOUS CORONA RING REFLECTION ON OBSIDIAN-INDIGO WATER! ---
	if (ecl > 0.005) {
		float ring_u = (uv.x - 0.50) / mix(0.092, 0.225, pow(max(sea_t, 0.0001), 0.70));
		float ring_v = (sea_t - 0.24) / 0.185;
		vec2 refl_p = vec2(ring_u + N.x * 0.38, ring_v + N.z * 0.48);
		float refl_r = length(refl_p);

		// Deepen central occluded Moon-disc shadow void right beneath the black Moon!
		float dark_void = exp(-refl_r * refl_r * 3.8) * smoothstep(0.62, 0.04, sea_t);
		col *= mix(1.0, 0.36, dark_void * ecl);

		// Authentic crisp horizontal wave-facet slats cutting clean obsidian troughs across the hollow reflection
		float wave_slats = smoothstep(0.32, 0.84, h_c * 0.66 + N.z * 0.76 + 0.16 * sin(wp.y * 6.2 - t * 2.5));
		float wave_break = 0.10 + 0.90 * wave_slats;
		float hollow_ring = exp(-abs(refl_r - 1.03) * 5.8) * smoothstep(0.60, 0.92, refl_r);
		float wing_d = abs(ring_u) - 1.42;
		float wing_refl = exp(-(wing_d * wing_d) / 0.38) * exp(-sea_t * 3.4) * (0.45 + 0.55 * syz);
		float ring_band = (hollow_ring * (1.12 + 0.42 * syz) + wing_refl * 0.50) * wave_break * smoothstep(0.88, 0.05, sea_t);

		float ring_zone = clamp((hollow_ring * 1.25 + wing_refl * 0.55) * smoothstep(0.88, 0.04, sea_t), 0.0, 1.35);

		// Razor horizontal facet glints dancing on tilted wave crests inside the reflection zone (culled far from ring!)
		float ecl_sparkles = 0.0;
		if (ring_zone > 0.015 || sea_t < 0.52) {
			float ecl_facet_a = ocean_glint_layer(vec2(wp.x * 2.70 + travel * 1.45, wp.y * 8.40 - t * 0.78), t, 3.1);
			float ecl_facet_b = ring_zone > 0.04
				? ocean_glint_layer(vec2(wp.x * 4.10 + travel * 1.45 + 5.7, wp.y * 12.60 - t * 1.05), t, 11.9)
				: 0.0;
			ecl_sparkles = (ecl_facet_a * 0.85 + ecl_facet_b * 0.72) * smoothstep(0.28, 0.80, h_c + N.z * 0.40);
		}

		vec3 ecl_ring_c = mix(vec3(0.62, 0.58, 0.88), vec3(1.00, 0.90, 0.70), clamp(hollow_ring * 1.15 + dring * 0.45, 0.0, 1.0));
		vec3 ecl_glint_c = mix(vec3(0.95, 0.94, 1.00), vec3(1.00, 0.97, 0.85), 0.52 + 0.48 * dring);

		float ecl_glints = (ecl_sparkles * 1.65 + gl_raw * 0.75) * (0.08 + 2.35 * ring_zone)
			+ spec_sharp * 0.62 * clamp(ring_band, 0.0, 1.0);
		vec3 ecl_sh = max(vec3(1.0) - col * 0.28, vec3(0.32));
		col += ecl_ring_c * ecl_sh * ring_band * 0.78 * ecl * (1.0 + 0.42 * dring + 0.24 * strike_pulse);
		col += ecl_glint_c * ecl_sh * ecl_glints * 1.38 * ecl * (1.0 + 0.55 * dring + 0.35 * max(strike_pulse, fhit * 0.75));
	}

	// --- Exact Chord-Width Waterline Parting Collar for Moon ---
	float dy_hor = eff_horizon - moon_center_uv.y;
	if (abs(dy_hor) < moon_radius_y * 1.06 && rise > 0.04 && sea_t < 0.34) {
		float chord_uv_x = sqrt(max(0.0004, moon_radius_y * moon_radius_y - dy_hor * dy_hor)) / 2.133333;
		float dist_chord = abs(dx) / max(chord_uv_x * 1.22, 0.015);
		float collar_u = max(dist_chord - 0.55, 0.0) * 1.85;
		float collar_x = exp(-(collar_u * collar_u));
		float horn_u = (dist_chord - 0.96) * 5.2;
		float edge_horns = exp(-(horn_u * horn_u)) * 0.85;
		float wake_rings = (0.52 + 0.48 * sin(sea_t * 68.0 - t * 8.0)) * exp(-sea_t * 12.0);
		vec3 collar_c = mix(vec3(0.88, 0.97, 1.00), vec3(0.86, 0.76, 1.00), ecl);
		col += collar_c * (collar_x * 0.75 * (1.0 - ecl * 0.75) + edge_horns) * wake_rings * 1.15;
	}

	// --- Exact Chord-Width Molten-Gold Mirage Bridge & Steaming Collar for Colossal Sun ---
	float sdy_hor = eff_horizon - sun_center_uv.y;
	if (abs(sdy_hor) < sun_radius_y * 1.22 && srise > 0.04 && sea_t < 0.42) {
		float chord_uv_x = sqrt(max(0.0020, sun_radius_y * sun_radius_y - min(sdy_hor * sdy_hor, sun_radius_y * sun_radius_y * 0.88))) / 2.133333;
		float dist_chord = abs(sdx) / max(chord_uv_x * 1.24, 0.022);
		float mirage_u = max(dist_chord - 0.48, 0.0) * 1.75;
		float mirage_w = exp(-(mirage_u * mirage_u)) * (1.0 - ecl * 0.88);
		float srim_u = (dist_chord - 0.92) * 4.5;
		float steam_rim = exp(-(srim_u * srim_u)) * 0.78;
		float boil_ripples = (0.58 + 0.42 * sin(sea_t * 58.0 - t * 6.8 + h_c * 4.0)) * exp(-sea_t * 9.5);
		vec3 sun_collar_c = mix(vec3(1.00, 0.92, 0.58), vec3(0.96, 0.84, 0.98), ecl * 0.65);
		col += sun_collar_c * (mirage_w * 0.92 + steam_rim * mix(1.0, 1.15, ecl)) * boil_ripples * 1.28;
	}

	// Dramatic optical wave-crest whitecaps, wind-sheared foam streaks & surging specular glints (Moon Tidal Surge / Eclipse Coronal Maelstrom)
	if (sea_t > 0.05 && (lift_pos > 0.03 || (tide_level > 0.55 && (day < 0.5 || ecl > 0.5)))) {
		float foam_n = fbm3(wp * vec2(1.25, 2.55) + vec2(travel * 0.8 + 2.1, -t * 1.75));
		float foam_fine = value_noise(wp * vec2(3.6, 7.2) + vec2(-t * 0.9, -t * 2.4));
		float foam_thresh = mix(0.72, 0.44, clamp(lift_pos * 1.05 + tide_level * 0.24 * (1.0 - day * (1.0 - ecl)), 0.0, 1.0));
		float crest_slope = smoothstep(0.48, 0.84, h_c + max(-N.z, 0.0) * 0.38);
		float foam_lace = smoothstep(foam_thresh, foam_thresh + 0.18, foam_n * 0.72 + foam_fine * 0.28) * crest_slope * smoothstep(0.05, 0.36, sea_t);
		float crest_glints = gl_raw * crest_slope * (0.45 + 0.85 * lift_pos) * smoothstep(0.04, 0.28, sea_t);

		vec3 foam_col = mix(mix(vec3(0.88, 0.96, 1.00), vec3(0.86, 0.99, 1.00), frost * 0.75), vec3(1.00, 0.64, 0.48), blood * 0.78);
		foam_col = mix(foam_col, vec3(1.00, 0.91, 0.70), ecl * 0.88);
		col = mix(col, foam_col, clamp(foam_lace * (0.28 + 0.56 * lift_pos), 0.0, 0.84));
		col += foam_col * crest_glints * (0.35 + 0.65 * lift_pos);
	}

	// Organic Atmospheric Horizon Mist Veil (thickens into drifting stormy sea-spray haze when tide_surge_lift > 0!)
	float mist_decay = mix(17.5, 8.8, lift_pos);
	float mist_h = exp(-sea_t * mist_decay);
	if (lift_pos > 0.01) {
		float spray_haze = fbm3(vec2(uv.x * 9.5 + travel * 0.85 + t * 0.35, sea_t * 6.5 - t * 0.55));
		mist_h = clamp(mist_h * (1.0 + lift_pos * (0.35 + 0.55 * spray_haze)), 0.0, 1.0);
	}
	vec3 mist_col = mix(sky_h, path_c, clamp(path_env * 0.65, 0.0, 0.85));
	if (lift_pos > 0.01) {
		vec3 surge_mist_c = mix(mix(vec3(0.68, 0.82, 0.96), vec3(0.80, 0.96, 1.00), frost * 0.75), vec3(0.86, 0.32, 0.24), blood * 0.75);
		surge_mist_c = mix(surge_mist_c, vec3(0.82, 0.62, 0.44), ecl * 0.82);
		mist_col = mix(mist_col, surge_mist_c, lift_pos * 0.48);
	}
	col = mix(col, mist_col, clamp(mist_h * mix(0.58, mix(0.76, 0.64, ecl), use_sun) * (1.0 + 0.22 * lift_pos), 0.0, 0.90));

	return clamp(col, vec3(0.0), vec3(1.0));
}

void fragment() {
	if (UV.y > cutoff_y) {
		discard;
	}
	if (has_sky_occluder_mask > 0.5) {
		if (textureLod(sky_occluder_mask, UV, 2.5).r < 0.002) {
			discard;
		}
	}

	float t = (time_sec >= 0.0 ? time_sec : TIME);
	float travel = travel_offset * motion_direction;
	float ecl = clamp(eclipse_mix, 0.0, 1.0);

	float day_settle = smoothstep(0.0, 0.85, max(dawn_progress, sun_daylight_mix)) * 0.022;
	float eff_horizon = sea_horizon_y + day_settle - tide_level * 0.012 * (1.0 - sun_daylight_mix * (1.0 - ecl)) - tide_surge_lift * 0.036;
	float surge_p = max(0.0, tide_surge_lift);
	float wave_edge = sin(UV.x * 24.0 + travel * 2.4 - t * 1.5) * (0.0014 + 0.0036 * surge_p)
		+ sin(UV.x * 13.5 - travel * 1.4 - t * 2.2) * (0.0042 * surge_p);
	float split_y = eff_horizon + wave_edge;

	float sea_blend = smoothstep(split_y - 0.0035, split_y + 0.0035, UV.y);
	vec3 col;
	if (sea_blend <= 0.001) {
		float h_norm = clamp(UV.y / max(split_y, 0.01), 0.0, 1.0);
		col = render_celestial_sky(UV, h_norm, travel, t);
	} else if (sea_blend >= 0.999) {
		float sea_t_raw = max(0.0, UV.y - split_y) / max(0.50 - split_y, 0.05);
		col = render_celestial_ocean(UV, sea_t_raw, eff_horizon, travel, t);
	} else {
		float h_norm = clamp(UV.y / max(split_y, 0.01), 0.0, 1.0);
		float sea_t_raw = max(0.0, UV.y - split_y) / max(0.50 - split_y, 0.05);
		vec3 c_sky = render_celestial_sky(UV, h_norm, travel, t);
		vec3 c_sea = render_celestial_ocean(UV, sea_t_raw, eff_horizon, travel, t);
		col = mix(c_sky, c_sea, sea_blend);
	}

	COLOR = vec4(clamp(col, vec3(0.0), vec3(1.0)), 1.0);
}
