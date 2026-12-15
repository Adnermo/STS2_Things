shader_type canvas_item;
render_mode unshaded;

// 4-Plane 3D Aerial-Perspective Moonlit Alpine Express window vista for Act 3 Journey Railway's
// Refrigerated Ice-Carriage Merchant Room (《铁道冷藏车厢 · 冰原夜行四层纵深窗景》):
//   Plane 0: Deep curved starry night sky dome + soft painterly glowing crescent moon & atmospheric lunar corona
//            + drifting northern aurora veil + 2-tone moonlit gouache clouds;
//   Plane 1: 1:1 Zero-Squash Far Panorama (`window_vista_far.png`, 3840x480, U=0.690, speed=0.042):
//            bathed in luminous glacial aerial perspective haze so peaks, mirror fjord, stone viaduct,
//            icefall & warm-lit mountain village lighthouse recede miles into the cold alpine night;
//   Plane 2: Glowing valley fog + rolling mid-distance twilight pine-ridge silhouette (`speed=0.105`) + low frost mist
//            acting as a physical 3D bridge separating far mountains from close trackside;
//   Plane 3: 1:1 Zero-Squash High-Contrast Near Trackside (`window_vista_near.png`, 3072x480, U=0.862, speed=0.215):
//            deep dark foreground shadows + crisp moonlit silver top rimlight + warm golden lantern spill on snow;
//   Plane 4: Ultra-close dark trackside snow-embankment & passing timber rail posts (`speed=0.72`),
//            wide-spaced snow-capped telegraph poles (`speed=0.68`) & 3-depth optical bokeh snowfall!
// Strictly zero early `return;` inside fragment() and captures `varying vec4 v_modulate` (Godot 4.5.1 safe).

uniform float time_sec = 0.0;
uniform float travel_offset = 0.0;
uniform float motion_direction = 1.0;
uniform float pole_spacing = 1.12;
uniform float pole_opacity : hint_range(0.0, 1.0) = 0.62;

uniform sampler2D far_vista_tex : source_color, hint_default_black, repeat_enable, filter_linear_mipmap;
uniform sampler2D near_vista_tex : source_color, hint_default_black, repeat_enable, filter_linear_mipmap;

varying vec4 v_modulate;

void vertex() {
	v_modulate = COLOR;
}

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
	vec2 u = f * f * f * (f * (f * 6.0 - 15.0) + 10.0);
	float a = hash21(i);
	float b = hash21(i + vec2(1.0, 0.0));
	float c = hash21(i + vec2(0.0, 1.0));
	float d = hash21(i + vec2(1.0, 1.0));
	return mix(mix(a, b, u.x), mix(c, d, u.x), u.y);
}

float fbm2(vec2 p) {
	float v = 0.58 * value_noise(p);
	p = mat2(vec2(0.80, -0.60), vec2(0.60, 0.80)) * p * 2.04 + vec2(9.7, 5.3);
	v += 0.42 * value_noise(p);
	return v;
}

vec4 sample_layer(sampler2D tex, float u_cont, float y_uv, float y_top, float y_bot) {
	float v_raw = (y_uv - y_top) / max(y_bot - y_top, 0.05);
	float in_y = step(y_top, y_uv);
	float v = clamp(v_raw, 0.006, 0.994);
	float top_fade = y_top <= 0.0 ? 1.0 : smoothstep(0.0, 0.025, v_raw);
	vec4 s = texture(tex, vec2(u_cont, v));
	s.a *= top_fade * in_y;
	return s;
}

float sample_layer_alpha_lod(sampler2D tex, float u_cont, float y_uv, float y_top, float y_bot, float lod) {
	float v_raw = (y_uv - y_top) / max(y_bot - y_top, 0.05);
	float in_y = step(y_top, y_uv);
	float v = clamp(v_raw, 0.006, 0.994);
	float top_fade = y_top <= 0.0 ? 1.0 : smoothstep(0.0, 0.025, v_raw);
	return textureLod(tex, vec2(u_cont, v), lod).a * top_fade * in_y;
}

// Plane 1 Grade: Soft, misty, low-contrast far aerial perspective (pushes peaks & fjord miles into the distance!)
vec3 grade_far_vista(vec3 c, float y_uv, float moon_prox) {
	float luma = dot(c, vec3(0.299, 0.587, 0.114));
	float max_c = max(c.r, max(c.g, c.b));
	float min_c = min(c.r, min(c.g, c.b));
	float sat = (max_c - min_c) / max(max_c, 0.001);
	float warm_bias = c.r - c.b;

	// Tiny warm glowing alpine village windows & stone lighthouse beacon punch cleanly through distant winter mist
	float is_warm_lamp = smoothstep(0.40, 0.74, luma) * smoothstep(0.14, 0.40, warm_bias) * smoothstep(0.20, 0.54, sat);

	// Lift far shadows & soften far contrast via true atmospheric scattering
	vec3 lifted = mix(vec3(0.14, 0.23, 0.39), c * vec3(0.76, 0.85, 0.98), 0.72);
	vec3 far_haze = mix(vec3(0.22, 0.35, 0.53), vec3(0.36, 0.52, 0.70), smoothstep(0.28, 0.94, y_uv));
	far_haze += vec3(0.10, 0.14, 0.18) * moon_prox;

	float mist_t = mix(0.24, 0.48, smoothstep(0.22, 0.92, y_uv)) * (1.0 - is_warm_lamp * 0.90);
	vec3 graded = mix(lifted, far_haze, mist_t);

	// Crisp subtle moonlit glint on distant snow peaks & mirror fjord beneath the moon
	graded += vec3(0.16, 0.22, 0.30) * smoothstep(0.58, 0.92, luma) * moon_prox * (1.0 - is_warm_lamp);
	graded += vec3(0.76, 0.48, 0.12) * is_warm_lamp;
	return graded;
}

// Plane 3 Grade: Rich, deep, high-contrast close trackside (pops decisively forward in 3D against misty far mountains!)
vec3 grade_near_trackside(vec3 c, float y_uv) {
	float luma = dot(c, vec3(0.299, 0.587, 0.114));
	float max_c = max(c.r, max(c.g, c.b));
	float min_c = min(c.r, min(c.g, c.b));
	float sat = (max_c - min_c) / max(max_c, 0.001);
	float warm_bias = c.r - c.b;

	float is_warm_lamp = smoothstep(0.42, 0.74, luma) * smoothstep(0.16, 0.42, warm_bias) * smoothstep(0.22, 0.56, sat);
	float is_wood = smoothstep(0.03, 0.17, warm_bias) * (1.0 - is_warm_lamp);

	// Deepen close-up shadows (strong S-curve foreground contrast!) while keeping moonlit snow caps crisp
	vec3 deepened = pow(max(c, vec3(0.001)), vec3(1.36)) * vec3(0.72, 0.80, 0.92);
	vec3 wood_col = pow(max(c, vec3(0.001)), vec3(1.18)) * vec3(0.84, 0.74, 0.70);
	vec3 snow_hi  = mix(deepened, c * vec3(0.80, 0.90, 1.02), smoothstep(0.56, 0.88, luma));

	vec3 graded = mix(snow_hi, wood_col, is_wood * 0.80);
	// Slight cool shadow anchor along the very bottom embankment touching the dark trackbed
	graded *= mix(1.0, 0.74, smoothstep(0.84, 1.0, y_uv));

	// Cozy golden-amber glow on the signal-cabin window & hanging iron wayside lantern
	graded += vec3(0.84, 0.50, 0.10) * is_warm_lamp;
	return graded;
}

vec3 render_curved_winter_sky(vec2 uv, float travel, float t, vec2 moon_pos, out float moon_prox) {
	vec3 zenith  = vec3(0.032, 0.060, 0.155);
	vec3 mid_sky = vec3(0.115, 0.205, 0.365);
	vec3 horizon = vec3(0.365, 0.540, 0.730);

	vec3 col = mix(zenith, mid_sky, smoothstep(0.0, 0.44, uv.y));
	col = mix(col, horizon, smoothstep(0.34, 0.94, uv.y));

	vec2 aspect = vec2(6.071, 1.0); // exact 1360x224 aspect so moon & halo stay perfectly circular
	vec2 md = (uv - moon_pos) * aspect;
	float m_dist = length(md);
	moon_prox = exp(-m_dist * 0.85);

	// Atmospheric 3-tier lunar corona illuminating surrounding twilight sky & clouds (soft, painterly, never flat!)
	col += vec3(0.40, 0.58, 0.80) * exp(-m_dist * 1.15) * 0.22;
	col += vec3(0.68, 0.82, 0.98) * exp(-m_dist * 3.40) * 0.34;
	col += vec3(0.88, 0.94, 1.00) * exp(-m_dist * 9.50) * 0.24;

	// Ethereal pale-teal northern aurora curtain drifting gently across upper arch sky
	float aur_x = uv.x * 2.5 + travel * 0.020;
	float aur_y = 0.26 + 0.08 * sin(aur_x * 2.1 + t * 0.15) + 0.04 * cos(aur_x * 4.2 - t * 0.11);
	float aur_band = exp(-pow((uv.y - aur_y) / 0.14, 2.0)) * smoothstep(0.02, 0.22, uv.y) * (1.0 - smoothstep(0.56, 0.88, uv.y));
	float aur_shimmer = fbm2(vec2(aur_x * 2.1, uv.y * 3.8 - t * 0.07));
	vec3 aur_col = mix(vec3(0.20, 0.60, 0.72), vec3(0.46, 0.78, 0.92), smoothstep(0.34, 0.76, aur_shimmer));
	col += aur_col * aur_band * smoothstep(0.34, 0.78, aur_shimmer) * 0.22;

	// Soft painterly glowing moon with subtle earthshine shadow side & warm-silver backlit crescent limb
	float disc_outer = 1.0 - smoothstep(0.056, 0.080, m_dist);
	float disc_bite = 1.0 - smoothstep(0.048, 0.074, length(md - vec2(0.030, -0.014)));
	float crescent = clamp(disc_outer - disc_bite * 0.88, 0.0, 1.0);
	float earthshine = disc_outer * (1.0 - crescent) * 0.22;
	float lunar_tex = 0.90 + 0.10 * value_noise(md * 32.0 + vec2(3.1, 7.4));
	col = mix(col, vec3(0.24, 0.34, 0.50), earthshine);
	col = mix(col, vec3(0.95, 0.96, 1.00) * lunar_tex, crescent * 0.88);

	// Two non-aligned irregular winter star layers twinkling cleanly in deep velvet zenith
	float star_env = (1.0 - smoothstep(0.06, 0.52, uv.y)) * (1.0 - smoothstep(0.06, 0.28, 1.0 - m_dist));
	vec2 st1_uv = vec2(uv.x * 53.0 + travel * 0.022, uv.y * 9.7);
	vec2 st1_r = hash22(floor(st1_uv) + vec2(11.3, 27.9));
	vec2 st1_d = (fract(st1_uv) - 0.5) - (st1_r - 0.5) * 0.58;
	float star1 = exp(-dot(st1_d, st1_d) * 60.0) * smoothstep(0.84, 0.98, st1_r.y);
	float tw1 = 0.55 + 0.45 * sin(t * mix(1.5, 3.6, st1_r.x) + st1_r.y * 22.0);
	col += mix(vec3(0.84, 0.93, 1.00), vec3(1.00, 0.94, 0.80), st1_r.x) * star1 * tw1 * star_env * 0.78;

	vec2 st2_uv = vec2(uv.x * 89.0 + travel * 0.015, uv.y * 15.3);
	vec2 st2_r = hash22(floor(st2_uv) + vec2(37.1, 7.4));
	vec2 st2_d = (fract(st2_uv) - 0.5) - (st2_r - 0.5) * 0.62;
	float star2 = exp(-dot(st2_d, st2_d) * 76.0) * smoothstep(0.88, 0.99, st2_r.y);
	col += vec3(0.76, 0.88, 1.00) * star2 * star_env * 0.48;

	// Painterly 2-tone moonlit gouache night clouds (dark indigo bellies + luminous silver moon-facing rims!)
	float cloud_env = smoothstep(0.04, 0.22, uv.y) * (1.0 - smoothstep(0.56, 0.88, uv.y));
	vec2 cl_uv = vec2(uv.x * 4.2 + travel * 0.026 + t * 0.004, uv.y * 2.1 + 1.2);
	float cl = fbm2(cl_uv);
	vec2 to_moon = normalize(moon_pos - uv + vec2(1e-4));
	float cl_lit = fbm2(cl_uv + to_moon * vec2(0.09, 0.06));
	float cl_body = smoothstep(0.49, 0.78, cl) * cloud_env;
	float lit_edge = smoothstep(-0.04, 0.09, cl_lit - cl + 0.028);
	vec3 cl_shd = vec3(0.11, 0.19, 0.34);
	vec3 cl_hi  = mix(vec3(0.44, 0.60, 0.78), vec3(0.76, 0.88, 0.98), moon_prox * 0.65);
	col = mix(col, mix(cl_shd, cl_hi, lit_edge), cl_body * 0.52);

	return col;
}

// Plane 2: Soft rolling mid-distance twilight alpine ridge & snowy spruce-crown silhouette
// Creates the critical intermediate depth bridge between misty Far Peaks and dark High-Contrast Near Trackside!
vec3 composite_mid_valley_ridge(vec3 bg_col, vec2 uv, float travel, float moon_prox) {
	vec3 col = bg_col;
	float mx = uv.x * 3.8 + travel * 0.40;
	// Gentle rolling valley hills with open low fjord gaps so far lake & village shine cleanly through!
	float hill_macro = 0.775
		+ 0.095 * sin(mx * 0.85 + 0.6)
		+ 0.055 * cos(mx * 1.90 - 1.2)
		+ 0.032 * sin(mx * 3.70 + 2.1);
	// Delicate distant conifer crown serrations strictly on higher ridge swells (open valley dips stay smooth!)
	float pine_zone = smoothstep(0.84, 0.69, hill_macro);
	float crown_wave = abs(sin(mx * 27.0 + value_noise(vec2(mx * 6.0, 2.0)) * 3.5));
	float ridge_y = hill_macro - pine_zone * (0.018 + 0.024 * crown_wave);

	float ridge_mask = smoothstep(ridge_y - 0.010, ridge_y + 0.008, uv.y);
	float ridge_rim = smoothstep(ridge_y - 0.012, ridge_y + 0.006, uv.y) * (1.0 - smoothstep(ridge_y + 0.006, ridge_y + 0.036, uv.y));

	vec3 ridge_dark = vec3(0.085, 0.155, 0.285);
	vec3 ridge_mist = vec3(0.175, 0.295, 0.455);
	float base_fog = smoothstep(ridge_y + 0.02, 0.98, uv.y);
	vec3 ridge_col = mix(ridge_dark, ridge_mist, base_fog * 0.62);
	// Soft moonlit frost rim kissing the silhouette crest
	ridge_col += mix(vec3(0.28, 0.44, 0.64), vec3(0.54, 0.72, 0.90), moon_prox) * ridge_rim * 0.46;

	col = mix(col, ridge_col, ridge_mask * 0.88);
	return col;
}

// Plane 4: Ultra-close dark silhouette trackside speed cues (low snow-topped rail posts + sleek telegraph poles)
vec3 composite_foreground_rush(vec3 bg_col, vec2 uv, float travel) {
	vec3 col = bg_col;

	// 1) Calm wide-spaced snow-capped telegraph poles & twin sagging wires
	if (pole_opacity > 0.01 && pole_spacing > 0.15) {
		float px_world = uv.x + travel * 0.68;
		float cell = fract(px_world / pole_spacing);
		float dist_pole = abs(cell - 0.5) * pole_spacing;

		float wire_span = fract(px_world / pole_spacing + 0.5);
		float wire_sag = 4.0 * wire_span * (1.0 - wire_span);
		float wire1_y = 0.21 + wire_sag * 0.10;
		float wire2_y = 0.30 + wire_sag * 0.12;
		float w1 = 1.0 - smoothstep(0.003, 0.010, abs(uv.y - wire1_y));
		float w2 = 1.0 - smoothstep(0.003, 0.009, abs(uv.y - wire2_y));
		float wire_a = max(w1, w2 * 0.75) * pole_opacity * 0.50;
		col = mix(col, vec3(0.05, 0.08, 0.15), wire_a);

		float pole_half_w = mix(0.0040, 0.0064, uv.y);
		float mast = 1.0 - smoothstep(pole_half_w - 0.0007, pole_half_w + 0.0011, dist_pole);
		float arm1 = (1.0 - smoothstep(0.018, 0.022, dist_pole)) * (1.0 - smoothstep(0.007, 0.015, abs(uv.y - 0.21)));
		float arm2 = (1.0 - smoothstep(0.014, 0.018, dist_pole)) * (1.0 - smoothstep(0.007, 0.014, abs(uv.y - 0.30)));
		float snow1 = (1.0 - smoothstep(0.016, 0.020, dist_pole)) * (1.0 - smoothstep(0.003, 0.011, abs(uv.y - 0.196)));

		float pole_mask = clamp(max(max(mast, arm1), arm2), 0.0, 1.0);
		float signed_d = (cell - 0.5) * pole_spacing;
		float moon_rim = (1.0 - smoothstep(-pole_half_w, 0.0012, signed_d)) * 0.60;
		vec3 pole_col = mix(vec3(0.035, 0.055, 0.110), vec3(0.24, 0.38, 0.56), moon_rim);

		col = mix(col, pole_col, pole_mask * pole_opacity * 0.92);
		col = mix(col, vec3(0.84, 0.92, 0.99), snow1 * pole_opacity * 0.90);

		float pole_idx = floor(px_world / pole_spacing);
		float has_lamp = step(0.45, fract(pole_idx * 0.5 + 0.25));
		vec2 lamp_d = vec2((cell - 0.5) * pole_spacing * 5.8, (uv.y - 0.41) * 1.15);
		float lamp_core = exp(-dot(lamp_d, lamp_d) * 185.0) * has_lamp;
		float lamp_halo = exp(-dot(lamp_d, lamp_d) * 18.0) * has_lamp;
		col += vec3(1.00, 0.72, 0.26) * (lamp_core * 0.85 + lamp_halo * 0.22) * pole_opacity;
	}

	// 2) Ultra-close fast-passing low dark-silhouette trackside snow-guardrail & dark embankment (very bottom 9%!)
	//    Gives instant foreground-to-background 3D scale & rail velocity cue!
	float rx = uv.x + travel * 0.78;
	float bank_y = 0.915 + 0.018 * sin(rx * 22.0) + 0.010 * cos(rx * 47.0);
	float bank_mask = smoothstep(bank_y - 0.012, bank_y + 0.010, uv.y);
	// Low wooden railway guardrail bar & staggered posts skimming past near the bottom sill
	float post_cell = fract(rx / 0.165);
	float post_dist = abs(post_cell - 0.5) * 0.165;
	float post_mask = (1.0 - smoothstep(0.0045, 0.0068, post_dist)) * smoothstep(0.845, 0.862, uv.y);
	float rail_bar = (1.0 - smoothstep(0.008, 0.015, abs(uv.y - 0.880))) * 0.75;
	float fg_sil = clamp(max(bank_mask * 0.86, max(post_mask * 0.82, rail_bar * 0.55)), 0.0, 1.0);
	float fg_snow_lip = (1.0 - smoothstep(0.003, 0.014, abs(uv.y - bank_y))) * 0.42;

	vec3 fg_dark = vec3(0.032, 0.056, 0.108);
	col = mix(col, fg_dark, fg_sil);
	col = mix(col, vec3(0.48, 0.64, 0.82), fg_snow_lip);

	return col;
}

// Organic wind-blown snowfall with optional near-glass optical bokeh softness
float organic_snow_plane(vec2 uv, float travel, float t, vec2 grid, float wind_speed, float fall_speed, float seed_off, float base_radius, float streak_x) {
	float sway_y = sin(uv.x * 10.5 + t * 1.25 + seed_off) * 0.026;
	vec2 p = vec2(uv.x * grid.x + travel * wind_speed, (uv.y + sway_y) * grid.y - t * fall_speed);
	vec2 id = floor(p);
	vec2 f = fract(p) - 0.5;
	vec2 rnd = hash22(id + vec2(seed_off, seed_off * 1.618));
	float rnd_sz = hash21(id + vec2(seed_off * 2.3, 19.7));

	vec2 offset = (rnd - 0.5) * 0.72;
	float r = base_radius * mix(0.68, 1.48, rnd_sz);
	vec2 d = (f - offset) * vec2(streak_x, 1.28);
	float dot_val = exp(-dot(d, d) / max(r * r, 0.001));
	float gate = smoothstep(0.56, 0.95, rnd.y);
	return dot_val * gate;
}

void fragment() {
	vec2 uv = UV;
	float t = time_sec;
	float travel = travel_offset * motion_direction;

	// Single slowly drifting lunar position (glides smoothly from Window #5 -> #1 over ~90s, never duplicated!)
	float moon_x = fract(0.54 - travel * 0.010);
	vec2 moon_pos = vec2(moon_x, 0.215);
	float moon_prox = 0.0;

	// PLANE 0: Deep curved starry twilight sky dome + painterly moon & atmospheric corona + aurora + backlit clouds
	vec3 col = render_curved_winter_sky(uv, travel, t, moon_pos, moon_prox);

	// EXACT 1:1 ZERO-SQUASH ISOTROPIC SCALES (WindowBackdrop = 1360x224):
	//   FAR  (3840x480, 8.00:1) across dy=1.10 (246.4px) -> U_SCALE = 1360 / (246.4 * 8.0) = 0.690!
	//   NEAR (3072x480, 6.40:1) across dy=1.10 (246.4px) -> U_SCALE = 1360 / (246.4 * 6.4) = 0.862!
	const float FAR_Y_TOP   = -0.06;
	const float FAR_Y_BOT   = 1.04;
	const float FAR_U_SCALE = 0.690;
	const float FAR_SPEED   = 0.042;

	const float NEAR_Y_TOP   = -0.04;
	const float NEAR_Y_BOT   = 1.06;
	const float NEAR_U_SCALE = 0.862;
	const float NEAR_SPEED   = 0.215;

	// PLANE 1: Far Misty Alpine Peaks, Mirror Fjord, Stone Viaduct, Icefall & Warm-Lit Mountain Village Lighthouse
	float u_far = uv.x * FAR_U_SCALE + travel * FAR_SPEED;
	vec4 far_s = sample_layer(far_vista_tex, u_far, uv.y, FAR_Y_TOP, FAR_Y_BOT);
	if (far_s.a > 0.004) {
		vec3 g_far = grade_far_vista(far_s.rgb, uv.y, moon_prox);
		col = mix(col, g_far, far_s.a);
	}

	// Luminous drifting Far-Valley Glacial Fog separating the distant mountains/fjord from the midground ridge!
	float fog_noise1 = fbm2(vec2(uv.x * 3.6 + travel * 0.085, uv.y * 2.4 + 0.7));
	float far_valley_fog = smoothstep(0.46, 0.92, uv.y) * (0.20 + 0.16 * fog_noise1);
	vec3 far_fog_col = mix(vec3(0.28, 0.44, 0.64), vec3(0.44, 0.62, 0.80), moon_prox * 0.55);
	col = mix(col, far_fog_col, far_valley_fog);

	// PLANE 2: Rolling Mid-Distance Twilight Alpine Ridge & Pine-Crown Silhouette
	col = composite_mid_valley_ridge(col, uv, travel, moon_prox);

	// Soft Low Trackside Frost Mist Layer physically separating Mid-Ridge from Near Trackside!
	float fog_noise2 = fbm2(vec2(uv.x * 4.8 + travel * 0.15 + 5.2, uv.y * 2.8));
	float mid_valley_fog = smoothstep(0.64, 0.98, uv.y) * (0.14 + 0.14 * fog_noise2);
	col = mix(col, vec3(0.30, 0.46, 0.65), mid_valley_fog);

	// Far slow delicate snowflakes drifting behind the near trackside landmarks
	float gust_env = 0.48 + 0.52 * smoothstep(0.26, 0.78, fbm2(vec2(uv.x * 2.7 + travel * 0.72, uv.y * 1.9 - t * 0.20)));
	float snow_far = organic_snow_plane(uv, travel, t, vec2(49.3, 11.1), 7.2, 1.25, 7.3, 0.095, 0.62);
	col += vec3(0.70, 0.84, 0.98) * snow_far * 0.26 * gust_env;

	// PLANE 3: High-Contrast Close Trackside (Tall Spruces, Cozy Glowing Signal Cabin & Water Tower, Stone Lantern Post, Boulder)
	float u_near = uv.x * NEAR_U_SCALE + travel * NEAR_SPEED;
	vec4 near_s = sample_layer(near_vista_tex, u_near, uv.y, NEAR_Y_TOP, NEAR_Y_BOT);
	if (near_s.a > 0.004) {
		float near_up = sample_layer_alpha_lod(near_vista_tex, u_near - 0.0022, uv.y - 0.014, NEAR_Y_TOP, NEAR_Y_BOT, 0.7);
		float near_rim = clamp(near_s.a - near_up, 0.0, 1.0);
		vec3 g_near = grade_near_trackside(near_s.rgb, uv.y);
		// Crisp moonlit silver top-edge rimlight separating dark close shapes from luminous misty valley behind!
		g_near += vec3(0.70, 0.88, 1.00) * near_rim * (0.34 + 0.18 * moon_prox);
		col = mix(col, g_near, near_s.a);
	}

	// Warm wide-mip golden bloom cast by the signal cabin window & hanging wayside iron lantern onto nearby snow & fog!
	float v_near_raw = (uv.y - NEAR_Y_TOP) / (NEAR_Y_BOT - NEAR_Y_TOP);
	if (v_near_raw > 0.05 && v_near_raw < 0.99) {
		vec4 near_blur = textureLod(near_vista_tex, vec2(u_near, clamp(v_near_raw, 0.01, 0.99)), 3.2);
		float warm_spill = smoothstep(0.06, 0.26, near_blur.r - near_blur.b) * smoothstep(0.18, 0.52, near_blur.r) * near_blur.a;
		col += vec3(0.95, 0.60, 0.18) * warm_spill * 0.42;
	}

	// PLANE 4: Ultra-close dark silhouette trackside guardrail, snow embankment & wide-spaced telegraph poles
	col = composite_foreground_rush(col, uv, travel);

	// Mid & Ultra-Close Out-of-Focus Bokeh Snowfall rushing past the cold glass!
	float snow_mid = organic_snow_plane(uv, travel, t, vec2(27.7, 6.4), 13.8, 1.95, 23.9, 0.125, 0.56);
	float snow_bokeh = organic_snow_plane(uv, travel, t, vec2(11.9, 3.1), 24.5, 2.85, 67.3, 0.245, 0.46);
	col += vec3(0.82, 0.92, 1.00) * snow_mid * 0.36 * gust_env;
	col += vec3(0.88, 0.96, 1.00) * snow_bokeh * 0.28 * gust_env;

	// Subtle cold railcar glass diagonal specular sheen & grounded arch/sill vignette
	float pane_u = fract(uv.x * 4.72 + 0.06);
	float glass_glare = exp(-pow(((pane_u - 0.34) + (uv.y - 0.45) * 0.42) / 0.13, 2.0)) * 0.045;
	col += vec3(0.74, 0.88, 1.00) * glass_glare;

	float vert_shade = mix(0.86, 1.0, smoothstep(0.0, 0.14, uv.y)) * mix(1.0, 0.82, smoothstep(0.86, 1.0, uv.y));
	col *= vert_shade;

	COLOR = vec4(clamp(col, vec3(0.0), vec3(1.0)), 1.0) * v_modulate;
}
