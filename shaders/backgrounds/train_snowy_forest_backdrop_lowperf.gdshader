shader_type canvas_item;
render_mode unshaded;

// Low-perf Vintage Train 2nd Scenic Stop: Spire Millennium Twilight Snow Forest.
// Preserves all 5 parallax layers & exact Rose-Amethyst / Plum-Indigo / Peach-Gold twilight grade,
// uses 2-octave fbm2, zero ternary texture sampling, 3-tap god-rays, and analytic edge rims.

uniform float time_sec = -1.0;
uniform float travel_offset = 0.0;
uniform float motion_direction = 1.0;
uniform float cutoff_y : hint_range(0.42, 0.68) = 0.56;
uniform vec2 sun_pos = vec2(0.24, 0.110);
uniform float pole_spacing = 0.62;
uniform float pole_opacity : hint_range(0.0, 1.0) = 0.44;
uniform float viaduct_y : hint_range(0.38, 0.56) = 0.454;
uniform float viaduct_strength : hint_range(0.0, 1.0) = 0.0;
uniform float ruined_vista : hint_range(0.0, 1.0) = 0.0;
uniform float sunbeam_intensity : hint_range(0.0, 1.8) = 1.30;
uniform float snow_glint_intensity : hint_range(0.0, 1.5) = 1.0;

uniform sampler2D epic_vista_tex : source_color, hint_default_black, repeat_enable, filter_linear_mipmap;
uniform sampler2D far_forest_tex : source_color, hint_default_black, repeat_enable, filter_linear_mipmap;
uniform sampler2D mid_forest_tex : source_color, hint_default_black, repeat_enable, filter_linear_mipmap;
uniform sampler2D stone_arch_tex : source_color, hint_default_black, repeat_enable, filter_linear_mipmap;
uniform sampler2D near_forest_tex : source_color, hint_default_black, repeat_enable, filter_linear_mipmap;

uniform sampler2D sky_occluder_mask : hint_default_white, repeat_disable, filter_linear_mipmap;
uniform float has_sky_occluder_mask = 0.0;
uniform vec2 rect_uv_y_range = vec2(0.0, 1.0);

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

// Continuous-UV layer sampler (no fract(u), no ternary texture sampling)
vec4 sample_layer_base(sampler2D tex, float u_cont, float y_uv, float y_top, float y_bot) {
	if (y_uv < y_top) {
		return vec4(0.0);
	}
	float v_raw = (y_uv - y_top) / max(y_bot - y_top, 0.05);
	float v = clamp(v_raw, 0.008, 0.992);
	float top_fade = y_top <= 0.0 ? 1.0 : smoothstep(0.0, 0.020, v_raw);
	vec4 s = texture(tex, vec2(u_cont, v));
	s.a *= top_fade;
	return s;
}

vec3 grade_spire_twilight_layer(vec3 c, float sun_prox, float depth_weight) {
	float luma = dot(c, vec3(0.299, 0.587, 0.114));
	float max_c = max(c.r, max(c.g, c.b));
	float min_c = min(c.r, min(c.g, c.b));
	float sat = (max_c - min_c) / max(max_c, 0.001);

	float warm_bias = c.r - c.b;
	float is_glacial_cyan = smoothstep(0.06, 0.22, c.g - c.r) * smoothstep(0.14, 0.36, c.b - c.r);
	float is_cool_snow = smoothstep(-0.02, 0.12, c.b - c.r) * smoothstep(0.22, 0.56, luma) * (1.0 - is_glacial_cyan * 0.55);
	float is_neutral_snow = smoothstep(0.54, 0.84, luma) * (1.0 - smoothstep(0.06, 0.24, warm_bias)) * (1.0 - smoothstep(0.22, 0.48, sat));
	float snow_w = clamp(max(is_cool_snow, is_neutral_snow), 0.0, 1.0);

	vec3 snow_shd = mix(vec3(0.32, 0.23, 0.48), vec3(0.42, 0.27, 0.54), depth_weight);
	vec3 snow_mid = mix(vec3(0.76, 0.54, 0.72), vec3(0.84, 0.58, 0.72), sun_prox * 0.65);
	vec3 snow_lit = mix(vec3(0.98, 0.79, 0.78), vec3(1.00, 0.88, 0.74), sun_prox * 0.75);
	vec3 snow_col = mix(snow_shd, snow_mid, smoothstep(0.24, 0.64, luma));
	snow_col = mix(snow_col, snow_lit, smoothstep(0.60, 0.94, luma));

	float is_warm_relic = smoothstep(0.03, 0.18, warm_bias);
	float dark_cool = (1.0 - snow_w) * (1.0 - is_warm_relic * 0.85) * (1.0 - is_glacial_cyan * 0.65);
	vec3 twilight_dark = c * vec3(0.84, 0.74, 0.98) + vec3(0.035, 0.014, 0.065) * (1.0 - luma);
	vec3 relic_lit = c * mix(vec3(0.92, 0.82, 0.94), vec3(1.10, 0.95, 0.82), smoothstep(0.22, 0.72, luma));
	vec3 ice_crystal = mix(c * vec3(0.76, 0.82, 1.06), vec3(0.72, 0.86, 1.00), 0.28) + vec3(0.16, 0.08, 0.14) * sun_prox;

	vec3 base_graded = mix(relic_lit, twilight_dark, dark_cool * 0.76);
	base_graded = mix(base_graded, ice_crystal, is_glacial_cyan * 0.72);
	vec3 graded = mix(base_graded, snow_col, snow_w * 0.92);

	float is_lantern = smoothstep(0.56, 0.84, luma) * smoothstep(0.26, 0.54, warm_bias) * smoothstep(0.32, 0.68, sat);
	graded += vec3(0.34, 0.18, 0.03) * is_lantern * (1.0 - depth_weight * 0.6);
	return graded;
}

vec3 render_spire_twilight_sky(vec2 uv, float travel, float t, float sdist) {
	float h_norm = clamp(uv.y / 0.45, 0.0, 1.0);

	vec3 col = mix(vec3(0.09, 0.06, 0.21), vec3(0.27, 0.12, 0.36), smoothstep(0.0, 0.36, h_norm));
	col = mix(col, vec3(0.62, 0.25, 0.42), smoothstep(0.28, 0.70, h_norm));
	col = mix(col, vec3(0.96, 0.64, 0.42), smoothstep(0.60, 1.0, h_norm));

	if (h_norm < 0.44) {
		vec2 st_uv = vec2(uv.x * 52.0 + travel * 0.03, uv.y * 24.0);
		vec2 st_r = hash22(floor(st_uv) + vec2(7.3, 19.1));
		if (st_r.y > 0.85) {
			float star_fade = 1.0 - smoothstep(0.08, 0.44, h_norm);
			vec2 st_d = (fract(st_uv) - 0.5) - (st_r - 0.5) * 0.50;
			float star_dot = exp(-dot(st_d, st_d) * 56.0);
			float twinkle = 0.55 + 0.45 * sin(t * mix(1.4, 3.4, st_r.x) + st_r.y * 24.0);
			vec3 star_col = mix(vec3(0.88, 0.80, 1.00), vec3(1.00, 0.90, 0.68), st_r.x);
			col += star_col * star_dot * twinkle * smoothstep(0.85, 0.98, st_r.y) * star_fade * 0.75;
		}
	}

	float sky_mood = 0.5 + 0.5 * sin(travel * 0.071 + 0.4) * cos(travel * 0.043 - 0.8);

	// Lightweight analytic aurora ribbon + 1-tap noise shimmer
	if (h_norm < 0.58) {
		float aur_x = uv.x * 3.1 + travel * 0.041;
		float wave_y = 0.135 + 0.048 * sin(aur_x * 2.1 + t * 0.14) + 0.030 * cos(aur_x * 4.3 - t * 0.10);
		float ribbon_d = (uv.y - wave_y) / 0.058;
		float ribbon = exp(-(ribbon_d * ribbon_d)) * smoothstep(0.02, 0.18, h_norm);
		if (ribbon > 0.01) {
			float shimmer = value_noise(vec2(aur_x * 2.4, uv.y * 6.0 - t * 0.08));
			vec3 aur_col = mix(vec3(0.56, 0.32, 0.78), vec3(0.32, 0.78, 0.76), smoothstep(0.32, 0.72, shimmer) * (0.38 + 0.30 * sky_mood));
			col += aur_col * ribbon * smoothstep(0.30, 0.76, shimmer) * mix(0.20, 0.38, sky_mood);
		}
	}

	vec3 sky_sh = max(vec3(1.0) - col * 0.46, vec3(0.24));
	col += vec3(1.00, 0.68, 0.34) * sky_sh * exp(-sdist * 4.2) * 0.52;
	col += vec3(0.98, 0.50, 0.42) * sky_sh * exp(-sdist * 1.45) * 0.28;

	float sdisc = 1.0 - smoothstep(0.018, 0.048, sdist);
	col = mix(col, vec3(1.00, 0.93, 0.72), sdisc * 0.94);

	// Single 2-octave fbm2 twilight cloud bank (combines soft cirrus + 2-tone gouache rim)
	if (h_norm < 0.78) {
		float c2 = fbm2(vec2(uv.x * 3.4 + travel * 0.08 + t * 0.009 + 4.1, h_norm * 2.4));
		float wisp = smoothstep(0.46, 0.74, c2) * smoothstep(0.04, 0.20, h_norm) * (1.0 - smoothstep(0.48, 0.70, h_norm));
		vec3 wisp_col = mix(vec3(0.76, 0.44, 0.64), vec3(1.00, 0.78, 0.56), exp(-sdist * 1.15) * 0.75);
		col = mix(col, wisp_col, wisp * 0.28);

		float c_body = smoothstep(0.50, 0.74, c2) * smoothstep(0.10, 0.36, h_norm) * (1.0 - smoothstep(0.62, 0.78, h_norm));
		if (c_body > 0.004) {
			float lit_plane = smoothstep(0.48, 0.75, c2 + (1.0 - h_norm) * 0.14);
			float gold_rim = exp(-sdist * 1.25) * 0.65;
			vec3 c_shadow = vec3(0.28, 0.16, 0.38);
			vec3 c_bright = mix(vec3(0.94, 0.58, 0.56), vec3(1.00, 0.82, 0.54), gold_rim);
			col = mix(col, mix(c_shadow, c_bright, lit_plane), c_body * 0.78);
		}
	}

	return clamp(col, vec3(0.0), vec3(1.0));
}

vec3 composite_twilight_trackside(vec3 bg_col, vec2 uv, float travel) {
	vec3 col = bg_col;

	if (viaduct_strength > 0.01 && uv.y > viaduct_y - 0.032) {
		float vx = uv.x + travel * 1.05;
		float pillar_phase = fract(vx / 0.145);
		float is_pillar = 1.0 - smoothstep(0.07, 0.11, abs(pillar_phase - 0.5));
		float snow_bump = sin(vx * 78.0 + 1.2) * 0.0018 + 0.0018;
		float coping_top = viaduct_y - is_pillar * 0.010 - snow_bump;
		float rail_mask = smoothstep(coping_top - 0.003, coping_top + 0.002, uv.y);

		if (rail_mask > 0.002) {
			float stone_var = value_noise(vec2(vx * 30.0, uv.y * 26.0));
			float snow_thick = 0.009 + is_pillar * 0.003 + snow_bump * 0.6;
			float snow_depth = clamp((uv.y - coping_top) / max(snow_thick, 0.004), 0.0, 1.0);
			vec3 snow_cap = mix(vec3(0.94, 0.78, 0.80), vec3(0.46, 0.34, 0.56), snow_depth);
			float is_snow = 1.0 - smoothstep(0.55, 1.0, snow_depth);
			vec3 wall_col = mix(mix(vec3(0.14, 0.12, 0.22), vec3(0.28, 0.22, 0.35), stone_var * 0.42), snow_cap, is_snow * 0.90);

			float arch_x = abs(pillar_phase - 0.5) * 2.0;
			float arch_open = smoothstep(0.18, 0.28, arch_x)
				* smoothstep(viaduct_y + 0.014, viaduct_y + 0.022, uv.y)
				* (1.0 - smoothstep(viaduct_y + 0.056, viaduct_y + 0.068, uv.y));
			col = mix(col, wall_col, rail_mask * (1.0 - arch_open * 0.72) * viaduct_strength * 0.90);
		}
	}

	if (pole_opacity > 0.01 && pole_spacing > 0.08) {
		float px_world = uv.x + travel * 0.85;
		float cell = fract(px_world / pole_spacing);
		float dist_pole = abs(cell - 0.5) * pole_spacing;

		float wire_span = fract(px_world / pole_spacing + 0.5);
		float wire_sag = 4.0 * wire_span * (1.0 - wire_span);
		float w1 = 1.0 - smoothstep(0.0005, 0.0018, abs(uv.y - (0.095 + wire_sag * 0.042)));
		float w2 = 1.0 - smoothstep(0.0005, 0.0016, abs(uv.y - (0.132 + wire_sag * 0.048)));
		col = mix(col, vec3(0.22, 0.16, 0.28), max(w1, w2 * 0.78) * pole_opacity * 0.50);

		float pole_half_w = mix(0.0036, 0.0056, smoothstep(0.0, 0.48, uv.y));
		float mast = 1.0 - smoothstep(pole_half_w - 0.0005, pole_half_w + 0.0009, dist_pole);
		float arm1 = (1.0 - smoothstep(0.0185, 0.021, dist_pole)) * (1.0 - smoothstep(0.0018, 0.0038, abs(uv.y - 0.095)));
		float arm2 = (1.0 - smoothstep(0.0145, 0.017, dist_pole)) * (1.0 - smoothstep(0.0016, 0.0035, abs(uv.y - 0.132)));
		float brace = (1.0 - smoothstep(0.011, 0.013, dist_pole)) * (1.0 - smoothstep(0.0009, 0.0022, abs(uv.y - (0.095 + dist_pole * 1.15))));

		float snow_arm1 = (1.0 - smoothstep(0.017, 0.020, dist_pole)) * (1.0 - smoothstep(0.0009, 0.0028, abs(uv.y - 0.0915)));
		float snow_arm2 = (1.0 - smoothstep(0.013, 0.016, dist_pole)) * (1.0 - smoothstep(0.0008, 0.0025, abs(uv.y - 0.1288)));
		float snow_cap_mask = max(snow_arm1, snow_arm2);

		float pole_mask = clamp(max(max(mast, arm1), max(arm2, brace * 0.85)), 0.0, 1.0);
		if (pole_mask > 0.002 || snow_cap_mask > 0.002) {
			float signed_d = (cell - 0.5) * pole_spacing;
			float sun_rim = (1.0 - smoothstep(-pole_half_w, 0.0008, signed_d)) * 0.62;
			vec3 pole_col = mix(vec3(0.14, 0.10, 0.19), vec3(0.68, 0.46, 0.34), sun_rim);
			col = mix(col, pole_col, pole_mask * pole_opacity * mix(0.84, 0.68, ruined_vista));
			col = mix(col, vec3(0.98, 0.84, 0.84), snow_cap_mask * pole_opacity * 0.88);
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
	float sun_prox = exp(-sdist * 1.15);

	vec3 col = render_spire_twilight_sky(uv, travel, t, sdist);

	// All 5 parallax layers preserved with exact isotropic scales & coprime speeds
	const float EPIC_Y_TOP = -0.005;
	const float EPIC_Y_BOT = 0.450;
	const float EPIC_U_SCALE = 0.44;
	const float EPIC_SPEED = 0.053;

	const float FAR_Y_TOP = 0.178;
	const float FAR_Y_BOT = 0.486;
	const float FAR_U_SCALE = 0.89;
	const float FAR_SPEED = 0.107;

	const float MID_Y_TOP = 0.105;
	const float MID_Y_BOT = 0.492;
	const float MID_U_SCALE = 0.75;
	const float MID_SPEED = 0.193;

	const float ARCH_Y_TOP = 0.012;
	const float ARCH_Y_BOT = 0.495;
	const float ARCH_U_SCALE = 0.38;
	const float ARCH_SPEED = 0.271;

	const float NEAR_Y_TOP = -0.025;
	const float NEAR_Y_BOT = 0.492;
	const float NEAR_U_SCALE = 0.63;
	const float NEAR_SPEED = 0.379;

	// Layer 1: Epic fantasy horizon
	vec4 epic_s = sample_layer_base(epic_vista_tex, uv.x * EPIC_U_SCALE + travel * EPIC_SPEED, uv.y, EPIC_Y_TOP, EPIC_Y_BOT);
	if (epic_s.a > 0.004) {
		vec3 epic_graded = grade_spire_twilight_layer(epic_s.rgb, sun_prox, 1.0);
		vec3 epic_haze = mix(vec3(0.46, 0.26, 0.48), vec3(0.98, 0.68, 0.46), sun_prox * 0.68);
		col = mix(col, mix(epic_graded, epic_haze, mix(0.16, 0.38, smoothstep(0.08, 0.40, uv.y))), epic_s.a);
	}

	// Layer 2: Far misty snow conifer ridge
	vec4 far_s = sample_layer_base(far_forest_tex, uv.x * FAR_U_SCALE + travel * FAR_SPEED, uv.y, FAR_Y_TOP, FAR_Y_BOT);
	if (far_s.a > 0.004) {
		vec3 far_graded = grade_spire_twilight_layer(far_s.rgb, sun_prox, 0.85);
		vec3 far_haze = mix(vec3(0.44, 0.26, 0.48), vec3(0.96, 0.66, 0.46), sun_prox * 0.62);
		col = mix(col, mix(far_graded, far_haze, mix(0.24, 0.42, smoothstep(0.20, 0.46, uv.y))), far_s.a);
	}

	// Back-valley twilight mist
	float valley_mist = smoothstep(0.22, 0.47, uv.y) * (0.14 + 0.14 * sun_prox);
	col = mix(col, mix(vec3(0.56, 0.34, 0.56), vec3(1.00, 0.72, 0.48), sun_prox * 0.72), valley_mist);

	// Layer 3: Mid twilight pines (analytic alpha-edge rim instead of extra tap)
	vec4 mid_s = sample_layer_base(mid_forest_tex, uv.x * MID_U_SCALE + travel * MID_SPEED, uv.y, MID_Y_TOP, MID_Y_BOT);
	if (mid_s.a > 0.004) {
		float mid_rim = (1.0 - smoothstep(0.25, 0.94, mid_s.a)) * (0.58 + 0.58 * sun_prox);
		vec3 mid_col = mix(grade_spire_twilight_layer(mid_s.rgb, sun_prox, 0.55), vec3(0.46, 0.30, 0.52), smoothstep(0.34, 0.48, uv.y) * 0.16);
		mid_col += vec3(1.00, 0.76, 0.40) * mid_rim * 0.36;
		col = mix(col, mid_col, mid_s.a);
	}

	// 3-tap wide-mip analytic sun-fan crepuscular sunbeams
	float hero_beam_energy = 0.0;
	float near_open_broad = 0.5;
	if (sunbeam_intensity > 0.01 && uv.y > 0.004 && uv.y < 0.52) {
		vec2 from_sun = uv - sun_pos;
		float fan_scale = 0.28 / max(from_sun.y + 0.36, 0.22);
		float fan_x = mix(sun_pos.x + from_sun.x * fan_scale, uv.x - uv.y * 0.42, 0.42);

		float mid_open = 1.0 - textureLod(mid_forest_tex, vec2(fan_x * MID_U_SCALE + travel * MID_SPEED, 0.48), 5.6).a;
		float arch_open = 1.0 - textureLod(stone_arch_tex, vec2((uv.x - uv.y * 0.40) * ARCH_U_SCALE + travel * ARCH_SPEED, 0.48), 5.6).a;
		near_open_broad = 1.0 - textureLod(near_forest_tex, vec2((uv.x - uv.y * 0.44) * NEAR_U_SCALE + travel * NEAR_SPEED, 0.46), 5.8).a;

		float gap_open = clamp((mid_open * 0.80 + 0.20) * (0.30 + 0.70 * arch_open) * (0.48 + 0.52 * near_open_broad), 0.0, 1.0);
		float sc = smoothstep(0.12, 0.86, gap_open);
		float shaft_core = sc * mix(1.0, sqrt(max(sc, 0.0)), 0.56);
		float mie_glow = sun_prox * 0.58 + exp(-sdist * 2.55) * 0.34;
		float vert_env = smoothstep(0.0, 0.08, uv.y) * (1.0 - smoothstep(0.42, 0.52, uv.y));
		float height_att = mix(1.06, 0.62, smoothstep(0.05, 0.46, uv.y));

		hero_beam_energy = (shaft_core * (0.68 + 0.58 * mie_glow) + mie_glow * 0.24) * vert_env * height_att * sunbeam_intensity;

		vec3 shaft_gold = mix(vec3(1.00, 0.68, 0.34), vec3(1.00, 0.86, 0.56), clamp(shaft_core * 0.55 + sun_prox * 0.45, 0.0, 1.0));
		float bg_luma_mid = dot(col, vec3(0.299, 0.587, 0.114));
		float dark_boost = mix(0.62, 0.26, smoothstep(0.22, 0.88, bg_luma_mid));
		col += shaft_gold * max(vec3(1.0) - col * 0.40, vec3(0.24)) * hero_beam_energy * dark_boost;
	}

	// Layer 4: Monumental stone arches & clockwork wheel
	vec4 arch_s = sample_layer_base(stone_arch_tex, uv.x * ARCH_U_SCALE + travel * ARCH_SPEED, uv.y, ARCH_Y_TOP, ARCH_Y_BOT);
	if (arch_s.a > 0.004) {
		float arch_rim = (1.0 - smoothstep(0.25, 0.94, arch_s.a)) * (0.60 + 0.52 * sun_prox);
		vec3 arch_col = mix(grade_spire_twilight_layer(arch_s.rgb, sun_prox, 0.30), vec3(0.44, 0.28, 0.48), smoothstep(0.36, 0.49, uv.y) * 0.14);
		arch_col += vec3(1.00, 0.74, 0.38) * arch_rim * 0.34;
		col = mix(col, arch_col, arch_s.a);
	}

	// Layer 5: Near snow-laden pine trunks
	vec4 near_s = sample_layer_base(near_forest_tex, uv.x * NEAR_U_SCALE + travel * NEAR_SPEED, uv.y, NEAR_Y_TOP, NEAR_Y_BOT);
	if (near_s.a > 0.004) {
		float near_rim = (1.0 - smoothstep(0.25, 0.94, near_s.a)) * (0.58 + 0.52 * sun_prox);
		vec3 near_col = grade_spire_twilight_layer(near_s.rgb, sun_prox, 0.12) + vec3(1.00, 0.74, 0.36) * near_rim * 0.32;
		col = mix(col, near_col, near_s.a);
	}

	// Foreground Mie veil & lightweight diamond-dust snow glints
	if (hero_beam_energy > 0.005) {
		float fg_luma = dot(col, vec3(0.299, 0.587, 0.114));
		float shadow_catch = mix(0.30, 0.10, smoothstep(0.16, 0.84, fg_luma));
		float fg_occ_mod = mix(1.0, 0.34, max(arch_s.a * 0.65, near_s.a * 0.72));
		float soft_veil = clamp((0.35 + 0.65 * near_open_broad) * (0.45 + 0.55 * sun_prox), 0.0, 1.0);
		col += vec3(1.00, 0.74, 0.40) * max(vec3(1.0) - col * 0.38, vec3(0.22)) * hero_beam_energy * soft_veil * shadow_catch * fg_occ_mod;

		if (snow_glint_intensity > 0.01) {
			vec2 dust_uv = vec2(uv.x * 24.0 + travel * 4.4, uv.y * 12.0 - t * 0.38);
			vec2 dust_rnd = hash22(floor(dust_uv) + vec2(13.7, 29.1));
			if (dust_rnd.y > 0.66) {
				vec2 d_off = (fract(dust_uv) - 0.5) - (dust_rnd - 0.5) * 0.40;
				float spark = exp(-dot(d_off, d_off) * 42.0);
				float tw = 0.5 + 0.5 * sin(t * mix(2.4, 5.0, dust_rnd.x) + dust_rnd.y * 22.0);
				float glint = spark * (tw * tw) * smoothstep(0.66, 0.95, dust_rnd.y) * min(hero_beam_energy * 1.4, 1.2) * snow_glint_intensity;
				col += mix(vec3(1.00, 0.86, 0.78), vec3(1.00, 0.88, 0.56), dust_rnd.x) * glint * 0.92;
			}
		}
	}

	col = composite_twilight_trackside(col, uv, travel);
	col *= mix(0.92, 1.0, smoothstep(0.0, 0.045, uv.y));

	COLOR = vec4(clamp(col, vec3(0.0), vec3(1.0)), 1.0);
}
