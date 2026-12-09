shader_type canvas_item;
render_mode unshaded;

// Vintage Train (老式列车) 3rd Scenic Stop:
// Cathedral Ancient Fantasy Forest & Parallel Express Railway
// (雄奇奇幻高挺古树林 · 圣殿翠金穿林日光 · 并行双轨铁桥).
//
// Visually distinct from Stop #1 (Azure Coastal Bay) and Stop #2 (Amethyst-Rose Twilight Snow):
//   - Sky: Deep Cathedral Emerald-Teal zenith -> Sunlit Jade-Viridian mist -> Warm Honey-Gold forest glade
//   - Forest Parallax (3 hand-painted Mega Crit lineless matte-gouache seamless strips, ZERO fract(u) before texture()):
//       1. epic_forest_tex (2560x640): Colossal ancient mossy Spire aqueduct arches, overgrown bronze wheels, emerald waterfalls
//       2. mid_forest_tex  (2048x640): Dense colonnade of ramrod-straight soaring ancient tree trunks
//       3. near_forest_tex (2048x640): Monumental trackside straight redwood/cedar trunks disappearing past top (y < 0)
//   - Sunbeams: Silky zero-dither 12-tap gap-raymarched emerald-gold cathedral shafts slicing cleanly between straight trunks
//   - Adjacent Trackbed: Painted-style mossy stone viaduct parapet, scrolling crossties & twin sunlit steel rails at rail_y
//     supporting the articulated 6-car parallel vintage express train rendered directly in front of this backdrop!

uniform float time_sec = -1.0;
uniform float travel_offset = 0.0;
uniform float motion_direction = 1.0;
uniform float cutoff_y : hint_range(0.42, 0.72) = 0.60;
uniform vec2 sun_pos = vec2(0.24, 0.085);
uniform float pole_spacing = 0.62;
uniform float pole_opacity : hint_range(0.0, 1.0) = 0.30;
uniform float rail_y : hint_range(0.38, 0.60) = 0.557;
uniform float rail_strength : hint_range(0.0, 1.0) = 1.0;
uniform float ruined_vista : hint_range(0.0, 1.0) = 0.0;
uniform float sunbeam_intensity : hint_range(0.0, 1.8) = 1.24;
uniform float spore_glint_intensity : hint_range(0.0, 1.5) = 1.0;

uniform sampler2D epic_forest_tex : source_color, hint_default_black, repeat_enable, filter_linear_mipmap;
uniform sampler2D mid_forest_tex : source_color, hint_default_black, repeat_enable, filter_linear_mipmap;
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
	vec2 u = f * f * f * (f * (f * 6.0 - 15.0) + 10.0);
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
		p = rot * p * 2.03 + vec2(11.3, 7.1);
		amp *= 0.5;
	}
	return v;
}

// Continuous-UV layer sampler (NEVER calls fract(u) before texture() so GPU mipmaps never produce seam lines!)
vec4 sample_layer(sampler2D tex, float u_cont, float y_uv, float y_top, float y_bot, float lod_bias) {
	if (y_uv < y_top) {
		return vec4(0.0);
	}
	float v_raw = (y_uv - y_top) / max(y_bot - y_top, 0.05);
	float v = clamp(v_raw, 0.008, 0.992);
	float top_fade = y_top <= 0.0 ? 1.0 : smoothstep(0.0, 0.020, v_raw);
	vec4 s = lod_bias > 0.01
		? textureLod(tex, vec2(u_cont, v), lod_bias)
		: texture(tex, vec2(u_cont, v));
	s.a *= top_fade;
	return s;
}

float sample_layer_alpha_lod(sampler2D tex, float u_cont, float y_uv, float y_top, float y_bot, float lod) {
	if (y_uv < y_top) {
		return 0.0;
	}
	float v_raw = (y_uv - y_top) / max(y_bot - y_top, 0.05);
	float v = clamp(v_raw, 0.008, 0.992);
	float top_fade = y_top <= 0.0 ? 1.0 : smoothstep(0.0, 0.020, v_raw);
	return textureLod(tex, vec2(u_cont, v), lod).a * top_fade;
}

// Luminous Overgrowth Cathedral Sky:
// Deep Emerald-Teal Canopy Zenith -> Jade-Viridian Mist -> Sunlit Chartreuse-Sage -> Warm Golden Glade Horizon
vec3 render_cathedral_forest_sky(vec2 uv, float travel, float t) {
	float h_norm = clamp(uv.y / 0.46, 0.0, 1.0);

	vec3 zenith    = vec3(0.05, 0.19, 0.23); // Deep Spire Overgrowth emerald-teal zenith
	vec3 upper_mid = vec3(0.14, 0.39, 0.37); // Luminous jade-viridian mist
	vec3 lower_mid = vec3(0.46, 0.72, 0.54); // Sun-drenched chartreuse-sage canopy glow
	vec3 horizon   = vec3(0.95, 0.88, 0.62); // Warm golden honey-mist forest glade

	vec3 col = mix(zenith, upper_mid, smoothstep(0.0, 0.34, h_norm));
	col = mix(col, lower_mid, smoothstep(0.28, 0.70, h_norm));
	col = mix(col, horizon, smoothstep(0.62, 1.0, h_norm));

	// Sunlit morning cathedral sun piercing the high emerald canopy (rich warm halo, zero white blowout!)
	vec2 aspect = vec2(2.1333, 1.0);
	float sdist = length((uv - sun_pos) * aspect);
	vec3 sky_sh = max(vec3(1.0) - col * 0.44, vec3(0.24));
	col += vec3(1.00, 0.90, 0.54) * sky_sh * exp(-sdist * 4.0) * 0.48;
	col += vec3(0.84, 0.96, 0.62) * sky_sh * exp(-sdist * 1.40) * 0.26;

	float sdisc = (1.0 - smoothstep(0.018, 0.050, sdist));
	col = mix(col, vec3(1.00, 0.97, 0.80), sdisc * 0.92);

	// Soft painterly 2-tone matte-gouache warm forest mist clouds drifting lazily above the towering treetops
	if (h_norm < 0.76) {
		vec2 c_uv = vec2(uv.x * 3.2 + travel * 0.06 + t * 0.008 + 2.7, h_norm * 2.5);
		float c = fbm3(c_uv);
		float c_body = smoothstep(0.50, 0.74, c) * smoothstep(0.08, 0.34, h_norm) * (1.0 - smoothstep(0.58, 0.76, h_norm));
		if (c_body > 0.004) {
			vec2 sun_v = (sun_pos - uv) * aspect;
			float sun_v_len2 = dot(sun_v, sun_v);
			vec2 to_sun = sun_v_len2 > 1e-8 ? sun_v * inversesqrt(sun_v_len2) : vec2(-0.34, -0.64);
			float c_lit = fbm3(c_uv + to_sun * vec2(0.10, 0.07));
			float lit_plane = smoothstep(-0.05, 0.09, c_lit - c + 0.036);
			vec3 c_shadow = vec3(0.18, 0.36, 0.36);
			vec3 c_bright = mix(vec3(0.84, 0.94, 0.74), vec3(1.00, 0.95, 0.72), exp(-sdist * 1.30) * 0.68);
			col = mix(col, mix(c_shadow, c_bright, lit_plane), c_body * 0.68);
		}
	}

	return clamp(col, vec3(0.0), vec3(1.0));
}

// Adjacent Twin-Track Mossy Stone Viaduct & Twin Steel Rails supporting the Parallel Vintage Express Train!
vec3 composite_parallel_railway_bed(vec3 bg_col, vec2 uv, float travel, float sun_prox) {
	vec3 col = bg_col;

	// 1) Subtle distant iron signal/telegraph masts running behind the adjacent track (adds speed cadence!)
	if (pole_opacity > 0.01 && pole_spacing > 0.08 && uv.y < rail_y + 0.02) {
		float px_world = uv.x + travel * 0.82;
		float cell = fract(px_world / pole_spacing);
		float dist_pole = abs(cell - 0.5) * pole_spacing;

		float wire_span = fract(px_world / pole_spacing + 0.5);
		float wire_sag = 4.0 * wire_span * (1.0 - wire_span);
		float wire1_y = 0.090 + wire_sag * 0.036;
		float w1 = (1.0 - smoothstep(0.0004, 0.0016, abs(uv.y - wire1_y)));
		col = mix(col, vec3(0.12, 0.20, 0.18), w1 * pole_opacity * 0.42);

		float pole_half_w = mix(0.0028, 0.0044, smoothstep(0.0, 0.46, uv.y));
		float mast = (1.0 - smoothstep(pole_half_w - 0.0004, pole_half_w + 0.0008, dist_pole));
		float arm1 = (1.0 - smoothstep(0.0145, 0.017, dist_pole)) * (1.0 - smoothstep(0.0014, 0.0030, abs(uv.y - 0.090)));
		float pole_mask = clamp(max(mast, arm1), 0.0, 1.0);
		if (pole_mask > 0.002) {
			float signed_d = (cell - 0.5) * pole_spacing;
			float sun_rim = (1.0 - smoothstep(-pole_half_w, 0.0006, signed_d)) * 0.58;
			vec3 pole_col = mix(vec3(0.11, 0.17, 0.15), vec3(0.62, 0.64, 0.38), sun_rim);
			col = mix(col, pole_col, pole_mask * pole_opacity * mix(0.74, 0.62, ruined_vista));
		}
	}

	// 2) Adjacent parallel railway embankment, mossy timber crossties, sunlit twin iron rails & arched stone viaduct
	if (rail_strength > 0.01 && uv.y > rail_y - 0.010) {
		float rx = uv.x + travel * 1.15;
		float dy = uv.y - rail_y;

		// Top crisp twin steel rail bar right at rail_y (UV.y = 0.443 -> Y = -74px, exact bogie wheel contact line!)
		float top_rail = (1.0 - smoothstep(0.0016, 0.0046, abs(dy)));
		float rail_glint = (1.0 - smoothstep(0.0004, 0.0020, abs(dy + 0.0012))) * (0.58 + 0.42 * sun_prox);
		float tie_phase = fract(rx * 26.0);
		float tie_hit = (1.0 - smoothstep(0.12, 0.28, abs(tie_phase - 0.5)));

		// Ballast & stone viaduct coping beneath the rails
		float deck_mask = smoothstep(-0.003, 0.003, dy);
		if (deck_mask > 0.002) {
			float stone_n = value_noise(vec2(rx * 32.0, uv.y * 36.0));
			float moss_n = value_noise(vec2(rx * 14.0 + 3.1, uv.y * 18.0));
			vec3 ballast = mix(vec3(0.13, 0.16, 0.15), vec3(0.22, 0.24, 0.20), stone_n);
			vec3 tie_col = vec3(0.17, 0.12, 0.09);
			float tie_band = (1.0 - smoothstep(0.002, 0.016, abs(dy - 0.006))) * tie_hit;
			vec3 bed_col = mix(ballast, tie_col, tie_band * 0.78);

			// Weathered mossy stone masonry parapet below dy > 0.014
			float wall_t = smoothstep(0.012, 0.020, dy);
			vec3 stone_dark = vec3(0.11, 0.16, 0.15);
			vec3 stone_mid  = vec3(0.22, 0.27, 0.23);
			vec3 moss_col   = vec3(0.21, 0.38, 0.24);
			vec3 wall_col   = mix(stone_dark, stone_mid, stone_n * 0.65);
			wall_col = mix(wall_col, moss_col, smoothstep(0.52, 0.78, moss_n) * 0.58);

			// Subtle arched viaduct buttresses along the lower retaining wall
			float pier_p = fract(rx / 0.155);
			float arch_x = abs(pier_p - 0.5) * 2.0;
			float arch_recess = smoothstep(0.22, 0.34, arch_x) * smoothstep(0.024, 0.036, dy);
			wall_col *= mix(1.0, 0.66, arch_recess * 0.75);

			vec3 combined = mix(bed_col, wall_col, wall_t);
			col = mix(col, combined, deck_mask * rail_strength * 0.94);
		}

		// Crisp dark iron rail body + warm sunlit golden-silver top steel reflection
		if (top_rail > 0.002) {
			vec3 rail_col = mix(vec3(0.16, 0.18, 0.19), vec3(0.92, 0.88, 0.68), rail_glint * 0.82);
			col = mix(col, rail_col, top_rail * rail_strength * 0.96);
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
	vec2 aspect = vec2(2.1333, 1.0);
	float sdist = length((uv - sun_pos) * aspect);
	float sun_prox = exp(-sdist * 1.15);

	// 1) Cathedral Emerald-Teal & Sunlit Gold-Jade Fantasy Forest Sky
	vec3 col = render_cathedral_forest_sky(uv, travel, t);

	// Exact 1:1 isotropic UV scales & true 3-plane seamless painted forest parallax speeds (ZERO fract(u)!)
	const float EPIC_Y_TOP   = -0.015;
	const float EPIC_Y_BOT   = 0.545;
	const float EPIC_U_SCALE = 0.82;
	const float EPIC_SPEED   = 0.14;

	const float MID_Y_TOP   = -0.025;
	const float MID_Y_BOT   = 0.562;
	const float MID_U_SCALE = 1.18;
	const float MID_SPEED   = 0.38;

	const float NEAR_Y_TOP   = -0.030;
	const float NEAR_Y_BOT   = 0.566;
	const float NEAR_U_SCALE = 0.88;
	const float NEAR_SPEED   = 0.72;

	// 2) EPIC FAR FOREST VISTA: Colossal ancient mossy Spire aqueducts, overgrown bronze wheels & emerald waterfalls!
	float u_epic = uv.x * EPIC_U_SCALE + travel * EPIC_SPEED;
	vec4 epic_s = sample_layer(epic_forest_tex, u_epic, uv.y, EPIC_Y_TOP, EPIC_Y_BOT, 0.0);
	if (epic_s.a > 0.004) {
		vec3 epic_haze = mix(vec3(0.18, 0.42, 0.39), vec3(0.88, 0.90, 0.62), sun_prox * 0.64);
		float epic_mist_t = mix(0.16, 0.38, smoothstep(0.06, 0.42, uv.y));
		col = mix(col, mix(epic_s.rgb, epic_haze, epic_mist_t), epic_s.a);
	}

	// 3) DEEP CATHEDRAL FOREST MIST (aerial perspective separating epic ancient ruins from straight trunk colonnade!)
	vec2 sv = (sun_pos - uv) * vec2(1.0, 1.35);
	float sv_len2 = dot(sv, sv);
	vec2 sun_dir = sv_len2 > 1e-8 ? sv * inversesqrt(sv_len2) : vec2(-0.34, -0.64);
	vec2 to_sun_ray = normalize(mix(vec2(-0.34, -0.64), sun_dir, 0.28));
	float glade_mist = smoothstep(0.18, 0.46, uv.y) * (0.14 + 0.14 * sun_prox);
	vec3 glade_mist_col = mix(vec3(0.24, 0.50, 0.44), vec3(0.92, 0.92, 0.64), sun_prox * 0.70);
	col = mix(col, glade_mist_col, glade_mist);

	// 4) MID LAYER: Dense colonnade of ramrod-straight soaring ancient forest trunks disappearing past y < 0
	float u_mid = uv.x * MID_U_SCALE + travel * MID_SPEED;
	vec4 mid_s = sample_layer(mid_forest_tex, u_mid, uv.y, MID_Y_TOP, MID_Y_BOT, 0.0);
	if (mid_s.a > 0.004) {
		vec2 rim_p = uv + to_sun_ray * 0.011;
		float mid_up_a = sample_layer_alpha_lod(mid_forest_tex, rim_p.x * MID_U_SCALE + travel * MID_SPEED, rim_p.y, MID_Y_TOP, MID_Y_BOT, 0.7);
		float backlit_rim = clamp(mid_s.a - mid_up_a, 0.0, 1.0) * (0.60 + 0.60 * sun_prox);
		vec3 mid_col = mix(mid_s.rgb, vec3(0.22, 0.46, 0.40), smoothstep(0.28, 0.47, uv.y) * 0.24);
		mid_col += vec3(0.98, 0.92, 0.52) * backlit_rim * 0.46;
		col = mix(col, mid_col, mid_s.a);
	}

	// 5) ZERO-BANDING ANALYTIC SUN-FAN CATHEDRAL GOD-RAYS (4 wide-mip taps vs 24-tap raymarch: 6x fewer GPU fetches, ZERO horizontal rings!)
	float hero_beam_energy = 0.0;
	float near_open_broad = 0.5;
	if (sunbeam_intensity > 0.01 && uv.y > 0.002 && uv.y < 0.56) {
		// Smooth C-infinity sun-fan perspective projection from upper-left canopy sun (no discrete steps, no p.y cutoff bands!)
		vec2 from_sun = uv - sun_pos;
		float fan_scale = 0.28 / max(from_sun.y + 0.36, 0.22);
		float fan_x = mix(sun_pos.x + from_sun.x * fan_scale, uv.x - uv.y * 0.42, 0.42);

		float u_beam_mid = fan_x * MID_U_SCALE + travel * MID_SPEED;
		float mid_open_broad = 1.0 - textureLod(mid_forest_tex, vec2(u_beam_mid, 0.42), 5.8).a;
		float mid_open_shaft = 1.0 - textureLod(mid_forest_tex, vec2(u_beam_mid, 0.56), 4.8).a;

		float u_beam_near = (uv.x - uv.y * 0.44) * NEAR_U_SCALE + travel * NEAR_SPEED;
		near_open_broad = 1.0 - textureLod(near_forest_tex, vec2(u_beam_near, 0.48), 5.8).a;
		float near_open_soft = 1.0 - textureLod(near_forest_tex, vec2(u_beam_near, 0.62), 4.8).a;

		float gap_open = clamp(
			(mid_open_broad * 0.50 + mid_open_shaft * 0.26 + 0.24)
			* (0.42 + 0.58 * (near_open_broad * 0.66 + near_open_soft * 0.34)),
			0.0,
			1.0
		);
		float shaft_core = pow(max(smoothstep(0.14, 0.88, gap_open), 0.0001), 1.32);
		float mie_glow = exp(-sdist * 1.15) * 0.56 + exp(-sdist * 2.65) * 0.32;
		float vert_env = smoothstep(0.0, 0.075, uv.y) * (1.0 - smoothstep(0.45, 0.56, uv.y));
		float height_att = mix(1.06, 0.58, smoothstep(0.05, 0.48, uv.y));

		hero_beam_energy = (shaft_core * (0.66 + 0.56 * mie_glow) + mie_glow * 0.24) * vert_env * height_att * sunbeam_intensity;

		vec3 shaft_col = mix(
			vec3(0.72, 0.94, 0.54),
			vec3(1.00, 0.93, 0.62),
			clamp(shaft_core * 0.54 + exp(-sdist * 1.35) * 0.46, 0.0, 1.0)
		);
		float bg_luma_mid = dot(col, vec3(0.299, 0.587, 0.114));
		float dark_boost = mix(0.58, 0.22, smoothstep(0.20, 0.86, bg_luma_mid));
		vec3 beam_shoulder = max(vec3(1.0) - col * 0.40, vec3(0.22));
		col += shaft_col * beam_shoulder * hero_beam_energy * dark_boost;
	}

	// 6) NEAR LAYER: Monumental close-up straight ancient redwood/cedar trunks soaring cleanly past y < 0!
	float u_near = uv.x * NEAR_U_SCALE + travel * NEAR_SPEED;
	vec4 near_s = sample_layer(near_forest_tex, u_near, uv.y, NEAR_Y_TOP, NEAR_Y_BOT, 0.0);
	if (near_s.a > 0.004) {
		vec2 near_rim_p = uv + to_sun_ray * 0.010;
		float near_up_a = sample_layer_alpha_lod(near_forest_tex, near_rim_p.x * NEAR_U_SCALE + travel * NEAR_SPEED, near_rim_p.y, NEAR_Y_TOP, NEAR_Y_BOT, 0.6);
		float near_rim = clamp(near_s.a - near_up_a, 0.0, 1.0) * (0.62 + 0.56 * sun_prox);
		vec3 near_col = near_s.rgb;
		near_col += vec3(0.96, 0.90, 0.50) * near_rim * 0.42;
		col = mix(col, near_col, near_s.a);
	}

	// 7) DELICATE FOREGROUND MIE ATMOSPHERIC BLOOM + FLOATING LIME-GOLD OVERGROWTH SPIRIT SPORES
	// Kept ultra-broad & gently attenuated across foreground redwood bark so trunks stay crisp with ZERO light bands!
	if (hero_beam_energy > 0.005) {
		float fg_luma = dot(col, vec3(0.299, 0.587, 0.114));
		float shadow_catch = mix(0.24, 0.08, smoothstep(0.16, 0.84, fg_luma));
		float fg_occ_mod = mix(1.0, 0.28, near_s.a);
		float soft_veil = clamp((0.35 + 0.65 * near_open_broad) * (0.45 + 0.55 * sun_prox), 0.0, 1.0);
		vec3 fg_gold = vec3(0.96, 0.92, 0.58);
		vec3 fg_shoulder = max(vec3(1.0) - col * 0.38, vec3(0.22));
		col += fg_gold * fg_shoulder * hero_beam_energy * soft_veil * shadow_catch * fg_occ_mod;

		if (spore_glint_intensity > 0.01) {
			vec2 sp_uv = vec2(uv.x * 24.0 + travel * 3.6, uv.y * 12.0 - t * 0.28);
			vec2 sp_id = floor(sp_uv);
			vec2 sp_f = fract(sp_uv) - 0.5;
			vec2 sp_rnd = hash22(sp_id + vec2(17.3, 41.9));
			vec2 d_off = sp_f - (sp_rnd - 0.5) * 0.44;
			float glow = exp(-dot(d_off, d_off) * 34.0);
			float pulse = 0.55 + 0.45 * sin(t * mix(1.8, 4.2, sp_rnd.x) + sp_rnd.y * 20.0);
			float gate = smoothstep(0.64, 0.94, sp_rnd.y);
			float glint = glow * pulse * gate * clamp(hero_beam_energy * 1.45, 0.0, 1.20) * spore_glint_intensity;
			vec3 sp_col = mix(vec3(0.76, 1.00, 0.56), vec3(1.00, 0.94, 0.58), sp_rnd.x);
			col += sp_col * glint * 0.88;
		}
	}

	// 8) Adjacent Twin-Track Mossy Stone Viaduct & Twin Steel Rails supporting the parallel train!
	col = composite_parallel_railway_bed(col, uv, travel, sun_prox);

	float top_shade = smoothstep(0.0, 0.045, uv.y);
	col *= mix(0.90, 1.0, top_shade);

	COLOR = vec4(clamp(col, vec3(0.0), vec3(1.0)), 1.0);
}
