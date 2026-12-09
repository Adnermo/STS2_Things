shader_type canvas_item;
render_mode unshaded;

// "Sun and Moon" (“日与月”) — Ruined Vintage Train Carriage Dynamic Celestial Relighting Shader (V2 Clean Sunlit Polish).
// Removes blobby brown-orange heat smudges and replaces them with crisp sunlit mahogany caustics,
// luminous golden brass/steel sill rim highlights, and clean warm midday sunbeams across the carpet!

uniform sampler2D window_mask : hint_default_black, repeat_disable, filter_linear_mipmap;
uniform float time_sec = -1.0;
uniform float travel_offset = 0.0;
uniform float motion_direction = 1.0;
uniform float pole_spacing = 0.62;
uniform float horizon_y : hint_range(0.35, 0.60) = 0.472;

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

uniform float sconce_y = 0.235;
uniform float sconce_x = 0.216;
uniform float sconce_glow_strength : hint_range(0.0, 0.9) = 0.56;
uniform float mobile_mode = 0.0;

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
		u.y);
}

float fbm2(vec2 p) {
	return 0.62 * vnoise(p) + 0.38 * vnoise(p * 2.13 + vec2(5.7, 9.2));
}

// Fast 5-tap bilinear mipmapped kernel (replaces 9-tap kernel; hardware mip LOD provides smooth box blur!)
float sample_soft_mask(vec2 c, float rx, float ry, float lod) {
	float a = textureLod(window_mask, clamp(c, vec2(0.002), vec2(0.998)), lod).r * 0.36;
	a += textureLod(window_mask, clamp(c + vec2(-rx, -ry), vec2(0.002), vec2(0.998)), lod).r * 0.16;
	a += textureLod(window_mask, clamp(c + vec2( rx, -ry), vec2(0.002), vec2(0.998)), lod).r * 0.16;
	a += textureLod(window_mask, clamp(c + vec2(-rx,  ry), vec2(0.002), vec2(0.998)), lod).r * 0.16;
	a += textureLod(window_mask, clamp(c + vec2( rx,  ry), vec2(0.002), vec2(0.998)), lod).r * 0.16;
	return a;
}

void fragment() {
	vec4 tex = texture(TEXTURE, UV);
	if (tex.a < 0.004) {
		discard;
	}

	float t = (time_sec >= 0.0 ? time_sec : TIME);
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

	float is_floor = smoothstep(horizon_y - 0.020, horizon_y + 0.045, UV.y);
	float floor_depth = clamp((UV.y - horizon_y) / max(1.0 - horizon_y, 0.01), 0.0, 1.0);
	float ui_bottom_calm = 1.0 - smoothstep(0.84, 0.98, UV.y) * 0.26;

	vec3 base = tex.rgb;
	float luma = dot(base, vec3(0.299, 0.587, 0.114));

	vec3 night_sh  = vec3(0.36, 0.44, 0.64);
	vec3 night_lit = vec3(0.58, 0.68, 0.88);
	vec3 silver_sh  = vec3(0.56, 0.66, 0.86);
	vec3 silver_lit = vec3(0.96, 1.00, 1.12);
	vec3 frost_sh   = vec3(0.52, 0.78, 0.98);
	vec3 frost_lit  = vec3(0.92, 1.06, 1.18);
	vec3 blood_sh   = vec3(0.48, 0.17, 0.22);
	vec3 blood_lit  = vec3(1.14, 0.44, 0.36);

	vec3 sh_c = mix(mix(mix(night_sh, silver_sh, rise), frost_sh, frost * 0.74), blood_sh, blood);
	vec3 hi_c = mix(mix(mix(night_lit, silver_lit, rise), frost_lit, frost * 0.74), blood_lit, blood);

	if (dawn > 0.002) {
		float d_late = smoothstep(0.35, 1.0, dawn);
		vec3 dawn_sh  = mix(vec3(0.50, 0.42, 0.58), vec3(0.68, 0.54, 0.54), d_late);
		vec3 dawn_lit = mix(vec3(0.88, 0.68, 0.66), vec3(1.10, 0.89, 0.68), d_late);
		float dw = smoothstep(0.0, 0.60, dawn);
		sh_c = mix(sh_c, dawn_sh, dw);
		hi_c = mix(hi_c, dawn_lit, dw);
	}

	if (day > 0.002) {
		vec3 day_sh  = vec3(0.74, 0.65, 0.58);
		vec3 day_lit = vec3(1.16, 1.04, 0.88);

		vec3 sc_sh   = vec3(0.70, 0.46, 0.34);
		vec3 sc_lit  = vec3(1.24, 0.86, 0.54);

		vec3 zb_sh   = vec3(0.86, 0.72, 0.50);
		vec3 zb_lit  = vec3(1.30, 1.14, 0.84);

		vec3 sun_sh  = mix(mix(day_sh, sc_sh, scorch * 0.58), zb_sh, zenith_b);
		vec3 sun_lit = mix(mix(day_lit, sc_lit, scorch * 0.58), zb_lit, zenith_b);

		sh_c = mix(sh_c, sun_sh, day);
		hi_c = mix(hi_c, sun_lit, day);
	}

	if (ecl > 0.002) {
		vec3 ecl_sh  = vec3(0.24, 0.21, 0.38);
		vec3 ecl_lit = mix(vec3(0.76, 0.72, 0.94), vec3(1.06, 0.95, 0.80), cboost * 0.68);
		sh_c = mix(sh_c, ecl_sh, ecl);
		hi_c = mix(hi_c, ecl_lit, ecl);
	}

	float active_rise = max(rise, max(srise, dawn * 0.65));
	float sum_rs = rise + srise;
	float w_sun = sum_rs > 0.001 ? clamp(srise / sum_rs, 0.0, 1.0) : 0.0;
	float active_lum = mix(lum, slum, w_sun);
	float lum_scale = mix(1.0, clamp(0.78 + 0.30 * active_lum + 0.14 * strike_pulse, 0.85, 1.48), max(rise, srise));
	lum_scale = mix(lum_scale, clamp(0.84 + 0.28 * cboost + 0.16 * strike_pulse, 0.78, 1.42), ecl);
	vec3 graded = base * mix(sh_c, hi_c, smoothstep(0.10, 0.48, luma)) * lum_scale;

	float pole_sweep = 1.0;
	if (pole_spacing > 0.08) {
		float proj_pole_x = UV.x + travel * 0.85;
		float cell = fract(proj_pole_x / pole_spacing);
		float dist_pole = abs(cell - 0.5) * pole_spacing;
		pole_sweep = 1.0 - exp(-(dist_pole * dist_pole) / 0.0022) * 0.28 * active_rise;
	}

	// Centered Celestial Floor Pool pouring smoothly through the giant ruined opening onto the carpet!
	if (is_floor > 0.001 && active_rise > 0.02 && floor_depth < 0.92) {
		float cf_u = (UV.x - 0.50) / mix(0.30, 0.48, floor_depth);
		float center_fan = exp(-(cf_u * cf_u));
		float pool_fade = is_floor * smoothstep(0.02, 0.24, floor_depth) * (1.0 - smoothstep(0.58, 0.90, floor_depth));
		float caustic = 0.88 + 0.12 * sin(UV.x * 16.0 + travel * 3.4 + sin(UV.y * 12.0 - t * 2.0));

		vec3 moon_pool = mix(mix(vec3(0.68, 0.84, 1.00), vec3(0.68, 0.96, 1.00), frost * 0.75), vec3(1.00, 0.30, 0.16), blood);
		vec3 sun_pool  = mix(vec3(1.00, 0.84, 0.46), vec3(1.00, 0.94, 0.70), zenith_b);
		sun_pool = mix(sun_pool, vec3(1.00, 0.64, 0.24), scorch * 0.42);
		vec3 pool_col = mix(moon_pool, sun_pool, clamp(max(dawn, max(day, srise)), 0.0, 1.0));
		if (ecl > 0.002) {
			vec3 ecl_pool = mix(vec3(0.62, 0.54, 0.94), vec3(1.00, 0.90, 0.68), 0.36 + 0.56 * cboost);
			pool_col = mix(pool_col, ecl_pool, ecl);
		}

		float pool_str = (mix(0.18, 0.30, max(blood, max(day * 0.55, max(zenith_b, ecl * (0.45 + 0.55 * cboost))))) + 0.14 * strike_pulse) * clamp(active_lum, 0.75, 1.85);
		graded += pool_col * center_fan * pool_fade * pool_str * active_rise * pole_sweep * caustic * (0.65 + 0.55 * luma);

		// Sleek perspective-stretched horizontal wet sea-water reflection sheen (ZERO round cow-spot blotches!)
		if (deck_wetness > 0.01) {
			float wet_n = fbm2(vec2(UV.x * 13.0 + travel * 1.8, UV.y * 44.0 - t * 1.4));
			float glint = smoothstep(0.62, 0.88, wet_n) * center_fan * (1.0 - floor_depth * 0.38);
			graded *= mix(1.0, 0.86, deck_wetness * 0.48);
			graded += pool_col * glint * deck_wetness * 0.34 * active_rise;
		}

		// Subtle grazed perspective heat-sheen ribbons on the carpet (warm amber-gold even in Eclipse — zero pale grey-lavender spots!)
		if (deck_heat > 0.01) {
			float h_band = sin(UV.y * 54.0 - t * 2.8 + sin(UV.x * 11.0 + travel * 2.0) * 1.6) * 0.5 + 0.5;
			float h_grain = vnoise(vec2(UV.x * 18.0 + travel * 1.9, UV.y * 46.0 - t * 2.6));
			float shimmer = smoothstep(0.66, 0.92, h_band * 0.52 + h_grain * 0.48) * center_fan * pool_fade;
			float warm_wash = center_fan * pool_fade * 0.12;
			vec3 heat_c = mix(vec3(1.00, 0.74, 0.26), vec3(0.96, 0.52, 0.20), ecl * 0.72);
			graded += heat_c * (shimmer * 0.26 + warm_wash) * deck_heat * (0.65 + 0.35 * luma);
		}
	}

	// Single cached soft window-mask evaluation reused across wall rim-bounce, scorch sill, and eclipse sill (27 taps -> 5 taps!)
	float embrasure = -1.0;
	bool near_sill = abs(UV.y - (horizon_y - 0.012)) < 0.036;
	if (UV.y < horizon_y + 0.05 && (active_rise > 0.02 || (near_sill && (scorch > 0.01 || ecl > 0.01)))) {
		embrasure = sample_soft_mask(UV, 0.011, 0.016, 3.1);
		if (active_rise > 0.02 && embrasure > 0.01) {
			vec3 m_rim = mix(mix(vec3(0.54, 0.79, 1.00), vec3(0.70, 0.97, 1.00), frost * 0.82), vec3(1.00, 0.28, 0.12), blood);
			vec3 s_rim = mix(vec3(1.00, 0.80, 0.40), vec3(1.00, 0.95, 0.74), zenith_b);
			s_rim = mix(s_rim, vec3(1.00, 0.62, 0.18), scorch * 0.55);
			vec3 rim_col = mix(m_rim, s_rim, clamp(max(dawn, max(day, srise)), 0.0, 1.0));
			if (ecl > 0.002) {
				vec3 ecl_rim = mix(vec3(0.86, 0.84, 0.98), vec3(1.00, 0.92, 0.72), 0.48 + 0.44 * cboost);
				rim_col = mix(rim_col, ecl_rim, ecl);
			}
			graded += rim_col * embrasure * (0.22 + 0.24 * max(blood, max(scorch, max(zenith_b, ecl * (0.65 + 0.55 * cboost)))) + 0.18 * strike_pulse) * clamp(active_lum, 0.75, 1.75) * active_rise * (1.0 - is_floor * 0.78) * (0.48 + 0.65 * luma);
		}
	}

	// Creeping crystalline hoarfrost wave advancing inward from the steel sill during 【寒月霜寂】
	if (frost > 0.01) {
		float reach_dist = abs(UV.y - horizon_y);
		if (reach_dist < frost * 0.20 + 0.072) {
			float crystal_n = fbm2(vec2(UV.x * 34.0, UV.y * 28.0));
			float frost_front = 1.0 - smoothstep(frost * 0.02, frost * 0.20 + crystal_n * 0.07, reach_dist);
			float ice_glint = smoothstep(0.46, 0.80, crystal_n) * (0.70 + 0.30 * sin(UV.x * 60.0 + t * 3.0));
			graded += vec3(0.56, 0.90, 1.00) * frost_front * ice_glint * frost * 0.44;
		}
	}

	// Grazed molten-gold / silver-champagne sill highlight reusing cached embrasure (zero extra texture taps!)
	if (near_sill && (scorch > 0.01 || ecl > 0.01) && embrasure > 0.03) {
		float sill_open = smoothstep(0.04, 0.26, embrasure);
		float wall_taper = smoothstep(0.28, 0.38, UV.x) * (1.0 - smoothstep(0.66, 0.76, UV.x));
		if (scorch > 0.01 && wall_taper > 0.002) {
			float sill_wear = smoothstep(0.24, 0.80, fbm2(vec2(UV.x * 52.0, UV.y * 88.0 + 1.3)));
			float sill_line = exp(-abs(UV.y - (horizon_y - 0.012)) * 135.0) * sill_open * wall_taper;
			float shimmer = (0.45 + 0.55 * sill_wear) * (0.76 + 0.24 * sin(UV.x * 42.0 - t * 4.2));
			graded += vec3(1.00, 0.78, 0.32) * sill_line * shimmer * scorch * 0.52;
		}
		if (ecl > 0.01 && wall_taper > 0.002) {
			float sill_wear = smoothstep(0.22, 0.80, fbm2(vec2(UV.x * 52.0, UV.y * 88.0 + 2.7)));
			float sill_line = exp(-abs(UV.y - (horizon_y - 0.012)) * 145.0) * sill_open * wall_taper;
			float shimmer = (0.42 + 0.58 * sill_wear) * (0.78 + 0.22 * sin(UV.x * 38.0 - t * 3.1));
			vec3 ecl_sill_c = mix(vec3(0.84, 0.84, 0.98), vec3(1.00, 0.91, 0.68), 0.48 + 0.44 * cboost);
			graded += ecl_sill_c * sill_line * shimmer * ecl * (0.24 + 0.20 * cboost);
		}
	}

	// Surviving lone warm antique brass wall sconce (dims in daylight, bathes the darkened mahogany wall in cozy amber during Total Solar Eclipse!)
	float sconce_dim = max(1.0 - day * 0.74, ecl * 1.15);
	if (sconce_glow_strength * sconce_dim > 0.001 && abs(UV.y - sconce_y) < 0.34 && abs(UV.x - sconce_x) < 0.28) {
		float flicker = 0.92 + 0.08 * sin(t * 2.5 + 1.1) * (0.72 + 0.28 * sin(t * 5.7));
		vec2 d = (UV - vec2(sconce_x, sconce_y)) * vec2(3.1, 1.1);
		float r = length(d);
		float halo = exp(-r * 12.5) * 0.72 + exp(-r * 4.8) * 0.28;
		vec3 wood_shoulder = max(vec3(1.0) - graded * 0.50, vec3(0.20));
		float wall_mask = (1.0 - is_floor * 0.85);
		graded += vec3(1.00, 0.72, 0.32) * wood_shoulder * halo * sconce_glow_strength * sconce_dim * flicker * wall_mask;

		// Cozy golden-amber lantern falloff spilling warmly onto the darkened left mahogany paneling beside the sconce during Eclipse!
		if (ecl > 0.01) {
			float solid_wall = 1.0 - smoothstep(0.15, 0.75, textureLod(window_mask, UV, 1.5).r);
			vec2 dw = (UV - vec2(sconce_x - 0.024, sconce_y + 0.018)) * vec2(2.133, 1.0);
			float rw = length(dw);
			float wall_pool = exp(-rw * 10.5) * 0.40 + exp(-rw * 4.4) * 0.50;
			vec3 amber_wash = mix(vec3(1.00, 0.62, 0.20), vec3(1.00, 0.80, 0.42), exp(-rw * 8.0));
			graded += amber_wash * wood_shoulder * wall_pool * sconce_glow_strength * ecl * 0.86 * flicker * wall_mask * solid_wall;
		}
	}

	graded *= ui_bottom_calm;
	COLOR = vec4(clamp(graded, vec3(0.0), vec3(1.0)), tex.a);
}
