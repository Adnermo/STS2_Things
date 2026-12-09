shader_type canvas_item;
render_mode unshaded;

// Vintage Train (老式列车) 2nd Scenic Stop:
// Spire Millennium Twilight — Blight-Amethyst & Rose-Gold Snow Forest, Colossal Stone Arches & Fallen Titans
// (杀戮尖塔 2 千年枯萎暮穹 · 绯紫晶雪层叠针叶林 · 巨大自然石拱 · 倾倒青铜机械巨像 · 熔金穿林日光).
//
// Lore-inspired color palette (distinct from the sunny blue Bay Train):
//   - Sky: Cosmic Spire Abyssal Violet-Indigo zenith with faint Regent-era stars -> Blight-Amethyst & Dusty Crimson
//          dusk -> Molten Burnished-Amber horizon pierced by a low gilded Architect's twilight sun
//   - Snow: Physically chroma-selective twilight re-grading shifts plain white/glacier-blue snow into dreamy
//          Rose-Quartz / Amethyst-Lavender snow with warm Peach-Gold sunlit crests & deep Plum-Indigo shadows,
//          while preserving warm antique bronze automatons, ochre stone arches, and rich mahogany bark!
//   - Sunbeams: Silky zero-dither 12-tap gap-raymarched molten amber-gold shafts slicing through pine gaps,
//          hollow stone arches, and broken bronze gear spokes!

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

// Continuous-UV layer sampler (NEVER calls fract(u) before texture() so GPU mipmaps never produce seams!)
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

// Chroma-selective Spire Millennium Twilight color grade:
// Transforms neutral/glacier-blue snow & icicles into dreamy Rose-Amethyst / Dusk-Lavender snow with warm
// Peach-Gold sunlit crests, shifts dark evergreen needles into deep twilight indigo-spruce, and preserves
// antique burnished bronze automatons, weathered ochre stone arches, and warm mahogany bark in full richness!
vec3 grade_spire_twilight_layer(vec3 c, float sun_prox, float depth_weight) {
	float luma = dot(c, vec3(0.299, 0.587, 0.114));
	float max_c = max(c.r, max(c.g, c.b));
	float min_c = min(c.r, min(c.g, c.b));
	float sat = (max_c - min_c) / max(max_c, 0.001);

	// 1) Identify snow & pale glacier icicles vs vivid cyan glacial crystal ice vs glowing warm amber lanterns
	float warm_bias = c.r - c.b;
	float is_glacial_cyan = smoothstep(0.06, 0.22, c.g - c.r) * smoothstep(0.14, 0.36, c.b - c.r);
	float is_cool_snow = smoothstep(-0.02, 0.12, c.b - c.r) * smoothstep(0.22, 0.56, luma) * (1.0 - is_glacial_cyan * 0.55);
	float is_neutral_snow = smoothstep(0.54, 0.84, luma) * (1.0 - smoothstep(0.06, 0.24, warm_bias)) * (1.0 - smoothstep(0.22, 0.48, sat));
	float snow_w = clamp(max(is_cool_snow, is_neutral_snow), 0.0, 1.0);

	// 2) Map snow luminance cleanly onto Spire Twilight Amethyst-Rose Snow ramp:
	//    Shadow snow -> Twilight Plum-Amethyst | Mid snow -> Dusty Rose-Lavender | Sunlit crest -> Warm Peach-Rose Gold!
	vec3 snow_shd  = mix(vec3(0.32, 0.23, 0.48), vec3(0.42, 0.27, 0.54), depth_weight);
	vec3 snow_mid  = mix(vec3(0.76, 0.54, 0.72), vec3(0.84, 0.58, 0.72), sun_prox * 0.65);
	vec3 snow_lit  = mix(vec3(0.98, 0.79, 0.78), vec3(1.00, 0.88, 0.74), sun_prox * 0.75);
	vec3 snow_col  = mix(snow_shd, snow_mid, smoothstep(0.24, 0.64, luma));
	snow_col       = mix(snow_col, snow_lit, smoothstep(0.60, 0.94, luma));

	// 3) Identify dark conifer foliage & cool stone shadows -> subtly tint into twilight plum-slate harmony
	float is_warm_relic = smoothstep(0.03, 0.18, warm_bias); // bronze gears, sunlit ochre stone, golden larches, mahogany bark
	float dark_cool = (1.0 - snow_w) * (1.0 - is_warm_relic * 0.85) * (1.0 - is_glacial_cyan * 0.65);
	vec3 twilight_dark = c * vec3(0.84, 0.74, 0.98) + vec3(0.035, 0.014, 0.065) * (1.0 - luma);

	// 4) Warm gilded twilight kiss on ancient bronze titans, ochre stone arches, golden larches & mahogany trunks
	vec3 relic_lit = c * mix(vec3(0.92, 0.82, 0.94), vec3(1.10, 0.95, 0.82), smoothstep(0.22, 0.72, luma));
	// Prismatic amethyst-sapphire twilight sheen on frozen glacial tarns, crystal obelisks & waterfall ice columns!
	vec3 ice_crystal = mix(c * vec3(0.76, 0.82, 1.06), vec3(0.72, 0.86, 1.00), 0.28) + vec3(0.16, 0.08, 0.14) * sun_prox;

	vec3 base_graded = mix(relic_lit, twilight_dark, dark_cool * 0.76);
	base_graded = mix(base_graded, ice_crystal, is_glacial_cyan * 0.72);
	vec3 graded = mix(base_graded, snow_col, snow_w * 0.92);

	// 5) Preserve & softly illuminate warm amber wayshrine lanterns along the trackside!
	float is_lantern = smoothstep(0.56, 0.84, luma) * smoothstep(0.26, 0.54, warm_bias) * smoothstep(0.32, 0.68, sat);
	graded += vec3(0.34, 0.18, 0.03) * is_lantern * (1.0 - depth_weight * 0.6);
	return graded;
}

// Mythic Slay the Spire 2 Blight-Dusk & Astral Twilight Sky:
// Deep Abyssal Violet-Indigo zenith with faint Regent stars -> Blight-Amethyst & Dusty Crimson -> Molten Amber Horizon
vec3 render_spire_twilight_sky(vec2 uv, float travel, float t) {
	float h_norm = clamp(uv.y / 0.45, 0.0, 1.0);

	vec3 zenith    = vec3(0.09, 0.06, 0.21); // Cosmic Spire abyssal indigo-violet
	vec3 upper_mid = vec3(0.27, 0.12, 0.36); // Blight amethyst-plum
	vec3 lower_mid = vec3(0.62, 0.25, 0.42); // Crimson-rose twilight dusk
	vec3 horizon   = vec3(0.96, 0.64, 0.42); // Molten burnished amber-apricot horizon

	vec3 col = mix(zenith, upper_mid, smoothstep(0.0, 0.36, h_norm));
	col = mix(col, lower_mid, smoothstep(0.28, 0.70, h_norm));
	col = mix(col, horizon, smoothstep(0.60, 1.0, h_norm));

	// Subtle ethereal Regent-era starlight twinkling high in the deep violet zenith!
	if (h_norm < 0.44) {
		float star_fade = (1.0 - smoothstep(0.08, 0.44, h_norm));
		vec2 st_uv = vec2(uv.x * 58.0 + travel * 0.03, uv.y * 28.0);
		vec2 st_id = floor(st_uv);
		vec2 st_f = fract(st_uv) - 0.5;
		vec2 st_r = hash22(st_id + vec2(7.3, 19.1));
		vec2 st_d = st_f - (st_r - 0.5) * 0.52;
		float star_dot = exp(-dot(st_d, st_d) * 58.0);
		float twinkle = 0.55 + 0.45 * sin(t * mix(1.4, 3.6, st_r.x) + st_r.y * 24.0);
		float gate = smoothstep(0.84, 0.98, st_r.y);
		vec3 star_col = mix(vec3(0.88, 0.80, 1.00), vec3(1.00, 0.90, 0.68), st_r.x);
		col += star_col * star_dot * twinkle * gate * star_fade * 0.75;
	}

	// Slow non-repeating regional sky mood breath as the train journeys across open plains & deep canyons
	float sky_mood = 0.5 + 0.5 * sin(travel * 0.071 + 0.4) * cos(travel * 0.043 - 0.8);

	// Faint mythic Spire twilight aurora ribbon drifting slowly across the amethyst upper sky
	if (h_norm < 0.58) {
		float aur_x = uv.x * 3.1 + travel * 0.041;
		float wave_y = 0.135 + 0.048 * sin(aur_x * 2.1 + t * 0.14) + 0.030 * cos(aur_x * 4.3 - t * 0.10);
		float ribbon_d = (uv.y - wave_y) / 0.058;
		float ribbon = exp(-(ribbon_d * ribbon_d)) * smoothstep(0.02, 0.18, h_norm);
		float shimmer = fbm3(vec2(aur_x * 2.2, uv.y * 6.0 - t * 0.08));
		vec3 aur_col = mix(vec3(0.56, 0.32, 0.78), vec3(0.32, 0.78, 0.76), smoothstep(0.32, 0.72, shimmer) * (0.38 + 0.30 * sky_mood));
		col += aur_col * ribbon * smoothstep(0.30, 0.76, shimmer) * mix(0.20, 0.38, sky_mood);
	}

	// Blazing Architect's Gilded Amber-Gold Twilight Sun (upper-left, rich warm halo with zero white blowout!)
	vec2 aspect = vec2(2.1333, 1.0);
	float sdist = length((uv - sun_pos) * aspect);
	vec3 sky_sh = max(vec3(1.0) - col * 0.46, vec3(0.24));
	col += vec3(1.00, 0.68, 0.34) * sky_sh * exp(-sdist * 4.2) * 0.52;
	col += vec3(0.98, 0.50, 0.42) * sky_sh * exp(-sdist * 1.45) * 0.28;

	float sdisc = (1.0 - smoothstep(0.018, 0.048, sdist));
	col = mix(col, vec3(1.00, 0.93, 0.72), sdisc * 0.94);

	// High rose-gold wispy twilight cirrus streamers
	if (h_norm < 0.72) {
		vec2 c1_uv = vec2(uv.x * 4.8 + travel * 0.04 + t * 0.005, h_norm * 3.2 + 0.5);
		float c1 = fbm3(c1_uv);
		float wisp = smoothstep(0.50, 0.78, c1) * smoothstep(0.04, 0.22, h_norm) * (1.0 - smoothstep(0.50, 0.72, h_norm));
		vec3 wisp_col = mix(vec3(0.76, 0.44, 0.64), vec3(1.00, 0.78, 0.56), exp(-sdist * 1.15) * 0.75);
		col = mix(col, wisp_col, wisp * 0.38);
	}

	// Painterly 2-tone matte-gouache twilight clouds (deep plum bellies + glowing rose-amber sunlit rims!)
	if (h_norm < 0.78) {
		vec2 c2_uv = vec2(uv.x * 3.4 + travel * 0.08 + t * 0.009 + 4.1, h_norm * 2.4);
		float c2 = fbm3(c2_uv);
		float c_body = smoothstep(0.50, 0.74, c2) * smoothstep(0.10, 0.36, h_norm) * (1.0 - smoothstep(0.62, 0.78, h_norm));
		if (c_body > 0.004) {
			vec2 sun_v = (sun_pos - uv) * aspect;
			float sun_v_len2 = dot(sun_v, sun_v);
			vec2 to_sun = sun_v_len2 > 1e-8 ? sun_v * inversesqrt(sun_v_len2) : vec2(-0.38, -0.58);
			float c2_lit = fbm3(c2_uv + to_sun * vec2(0.10, 0.07));
			float lit_plane = smoothstep(-0.05, 0.09, c2_lit - c2 + 0.038);
			float gold_rim = exp(-sdist * 1.25) * 0.65;
			vec3 c_shadow = vec3(0.28, 0.16, 0.38);
			vec3 c_bright = mix(vec3(0.94, 0.58, 0.56), vec3(1.00, 0.82, 0.54), gold_rim);
			col = mix(col, mix(c_shadow, c_bright, lit_plane), c_body * 0.78);
		}
	}

	return clamp(col, vec3(0.0), vec3(1.0));
}

// Trackside crisp vintage railway telegraph poles & twilight-snow-topped granite viaduct parapet
vec3 composite_twilight_trackside(vec3 bg_col, vec2 uv, float travel) {
	vec3 col = bg_col;

	// 1) Weathered alpine granite railway viaduct parapet topped with rose-lavender twilight snow (Ruined mode)
	if (viaduct_strength > 0.01 && uv.y > viaduct_y - 0.032) {
		float vx = uv.x + travel * 1.05;
		float pillar_phase = fract(vx / 0.145);
		float is_pillar = (1.0 - smoothstep(0.07, 0.11, abs(pillar_phase - 0.5)));
		float snow_bump = value_noise(vec2(vx * 22.0, 3.4)) * 0.004;
		float coping_top = viaduct_y - is_pillar * 0.010 - snow_bump;
		float rail_mask = smoothstep(coping_top - 0.003, coping_top + 0.002, uv.y);

		if (rail_mask > 0.002) {
			float stone_var = value_noise(vec2(vx * 34.0, uv.y * 28.0));
			vec3 stone_dark = vec3(0.14, 0.12, 0.22);
			vec3 stone_mid  = vec3(0.28, 0.22, 0.35);
			float snow_thick = 0.009 + is_pillar * 0.003 + snow_bump * 0.6;
			float snow_depth = clamp((uv.y - coping_top) / max(snow_thick, 0.004), 0.0, 1.0);
			vec3 snow_cap = mix(vec3(0.94, 0.78, 0.80), vec3(0.46, 0.34, 0.56), snow_depth);
			float is_snow = 1.0 - smoothstep(0.55, 1.0, snow_depth);
			vec3 wall_col = mix(mix(stone_dark, stone_mid, stone_var * 0.42), snow_cap, is_snow * 0.90);

			float arch_x = abs(pillar_phase - 0.5) * 2.0;
			float arch_open = smoothstep(0.18, 0.28, arch_x)
				* smoothstep(viaduct_y + 0.014, viaduct_y + 0.022, uv.y)
				* (1.0 - smoothstep(viaduct_y + 0.056, viaduct_y + 0.068, uv.y));
			float solid = rail_mask * (1.0 - arch_open * 0.72) * viaduct_strength;
			col = mix(col, wall_col, solid * 0.90);
		}
	}

	// 2) Crisp delicate rose-snow-capped vintage railway telegraph poles & catenary wires
	if (pole_opacity > 0.01 && pole_spacing > 0.08) {
		float px_world = uv.x + travel * 0.85;
		float cell = fract(px_world / pole_spacing);
		float dist_pole = abs(cell - 0.5) * pole_spacing;

		float wire_span = fract(px_world / pole_spacing + 0.5);
		float wire_sag = 4.0 * wire_span * (1.0 - wire_span);
		float wire1_y = 0.095 + wire_sag * 0.042;
		float wire2_y = 0.132 + wire_sag * 0.048;
		float w1 = (1.0 - smoothstep(0.0005, 0.0018, abs(uv.y - wire1_y)));
		float w2 = (1.0 - smoothstep(0.0005, 0.0016, abs(uv.y - wire2_y)));
		float wire_alpha = max(w1, w2 * 0.78) * pole_opacity * 0.50;
		vec3 wire_col = vec3(0.22, 0.16, 0.28);
		col = mix(col, wire_col, wire_alpha);

		float pole_half_w = mix(0.0036, 0.0056, smoothstep(0.0, 0.48, uv.y));
		float mast = (1.0 - smoothstep(pole_half_w - 0.0005, pole_half_w + 0.0009, dist_pole));

		float arm1 = (1.0 - smoothstep(0.0185, 0.021, dist_pole)) * (1.0 - smoothstep(0.0018, 0.0038, abs(uv.y - 0.095)));
		float arm2 = (1.0 - smoothstep(0.0145, 0.017, dist_pole)) * (1.0 - smoothstep(0.0016, 0.0035, abs(uv.y - 0.132)));
		float brace_y = 0.095 + dist_pole * 1.15;
		float brace = (1.0 - smoothstep(0.011, 0.013, dist_pole)) * (1.0 - smoothstep(0.0009, 0.0022, abs(uv.y - brace_y)));

		float snow_arm1 = (1.0 - smoothstep(0.017, 0.020, dist_pole)) * (1.0 - smoothstep(0.0009, 0.0028, abs(uv.y - 0.0915)));
		float snow_arm2 = (1.0 - smoothstep(0.013, 0.016, dist_pole)) * (1.0 - smoothstep(0.0008, 0.0025, abs(uv.y - 0.1288)));
		float snow_cap_mask = max(snow_arm1, snow_arm2);

		float pole_mask = clamp(max(max(mast, arm1), max(arm2, brace * 0.85)), 0.0, 1.0);
		if (pole_mask > 0.002 || snow_cap_mask > 0.002) {
			float signed_d = (cell - 0.5) * pole_spacing;
			float sun_rim = (1.0 - smoothstep(-pole_half_w, 0.0008, signed_d)) * 0.62;
			vec3 pole_base = vec3(0.14, 0.10, 0.19);
			vec3 pole_lit  = vec3(0.68, 0.46, 0.34);
			vec3 pole_col  = mix(pole_base, pole_lit, sun_rim);
			float alpha = pole_mask * pole_opacity * mix(0.84, 0.68, ruined_vista);
			col = mix(col, pole_col, alpha);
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
	vec2 aspect = vec2(2.1333, 1.0);
	float sdist = length((uv - sun_pos) * aspect);
	float sun_prox = exp(-sdist * 1.15);

	// 1) Mythic Slay the Spire 2 Blight-Dusk & Astral Amethyst Sky + Regent stars + Architect's golden twilight sun
	vec3 col = render_spire_twilight_sky(uv, travel, t);

	// Exact 1:1 isotropic UV scales for 2x ultra-wide non-repeating strips + mutually coprime parallax speeds
	// (Combined 5-layer alignment cycle exceeds 30+ minutes so scenery NEVER looks repetitive!)
	const float EPIC_Y_TOP   = -0.005;
	const float EPIC_Y_BOT   = 0.450;
	const float EPIC_U_SCALE = 0.44;
	const float EPIC_SPEED   = 0.053;

	const float FAR_Y_TOP   = 0.178;
	const float FAR_Y_BOT   = 0.486;
	const float FAR_U_SCALE = 0.89;
	const float FAR_SPEED   = 0.107;

	const float MID_Y_TOP   = 0.105;
	const float MID_Y_BOT   = 0.492;
	const float MID_U_SCALE = 0.75;
	const float MID_SPEED   = 0.193;

	const float ARCH_Y_TOP   = 0.012;
	const float ARCH_Y_BOT   = 0.495;
	const float ARCH_U_SCALE = 0.38;
	const float ARCH_SPEED   = 0.271;

	const float NEAR_Y_TOP   = -0.025;
	const float NEAR_Y_BOT   = 0.492;
	const float NEAR_U_SCALE = 0.63;
	const float NEAR_SPEED   = 0.379;

	// 2) EPIC FANTASY HORIZON LAYER: Soaring amethyst-snow peaks & mountain-sized fallen bronze titans!
	float u_epic = uv.x * EPIC_U_SCALE + travel * EPIC_SPEED;
	vec4 epic_s = sample_layer(epic_vista_tex, u_epic, uv.y, EPIC_Y_TOP, EPIC_Y_BOT, 0.0);
	if (epic_s.a > 0.004) {
		vec3 epic_graded = grade_spire_twilight_layer(epic_s.rgb, sun_prox, 1.0);
		vec3 epic_haze = mix(vec3(0.46, 0.26, 0.48), vec3(0.98, 0.68, 0.46), sun_prox * 0.68);
		float epic_mist_t = mix(0.16, 0.38, smoothstep(0.08, 0.40, uv.y));
		col = mix(col, mix(epic_graded, epic_haze, epic_mist_t), epic_s.a);
	}

	// 3) FAR LAYER: Distant misty rose-lavender snow conifer mountain ridges
	float u_far = uv.x * FAR_U_SCALE + travel * FAR_SPEED;
	vec4 far_s = sample_layer(far_forest_tex, u_far, uv.y, FAR_Y_TOP, FAR_Y_BOT, 0.0);
	if (far_s.a > 0.004) {
		vec3 far_graded = grade_spire_twilight_layer(far_s.rgb, sun_prox, 0.85);
		vec3 far_haze = mix(vec3(0.44, 0.26, 0.48), vec3(0.96, 0.66, 0.46), sun_prox * 0.62);
		float far_mist_t = mix(0.24, 0.42, smoothstep(0.20, 0.46, uv.y));
		col = mix(col, mix(far_graded, far_haze, far_mist_t), far_s.a);
	}

	// 4) BACK-VALLEY ROSE-AMBER TWILIGHT MIST (dramatic aerial separation between distant titans & canyon!)
	vec2 sv = (sun_pos - uv) * vec2(1.0, 1.35);
	float sv_len2 = dot(sv, sv);
	vec2 sun_dir = sv_len2 > 1e-8 ? sv * inversesqrt(sv_len2) : vec2(-0.38, -0.58);
	vec2 to_sun_ray = normalize(mix(vec2(-0.38, -0.58), sun_dir, 0.26));

	float valley_mist = smoothstep(0.22, 0.47, uv.y) * (0.14 + 0.14 * sun_prox);
	vec3 valley_mist_col = mix(vec3(0.56, 0.34, 0.56), vec3(1.00, 0.72, 0.48), sun_prox * 0.72);
	col = mix(col, valley_mist_col, valley_mist);

	// 5) MID LAYER: Lush layered twilight pines draped in rose-amethyst snow with molten-gold backlit rims
	float u_mid = uv.x * MID_U_SCALE + travel * MID_SPEED;
	vec4 mid_s = sample_layer(mid_forest_tex, u_mid, uv.y, MID_Y_TOP, MID_Y_BOT, 0.0);
	if (mid_s.a > 0.004) {
		vec2 rim_p = uv + to_sun_ray * 0.012;
		float mid_up_a = sample_layer_alpha_lod(mid_forest_tex, rim_p.x * MID_U_SCALE + travel * MID_SPEED, rim_p.y, MID_Y_TOP, MID_Y_BOT, 0.7);
		float backlit_rim = clamp(mid_s.a - mid_up_a, 0.0, 1.0) * (0.62 + 0.65 * sun_prox);
		float mid_luma = dot(mid_s.rgb, vec3(0.299, 0.587, 0.114));

		vec3 mid_col = grade_spire_twilight_layer(mid_s.rgb, sun_prox, 0.55);
		float base_haze = smoothstep(0.34, 0.48, uv.y) * 0.16;
		mid_col = mix(mid_col, vec3(0.46, 0.30, 0.52), base_haze);
		mid_col += vec3(1.00, 0.76, 0.40) * backlit_rim * (0.36 + 0.42 * smoothstep(0.32, 0.85, mid_luma));
		col = mix(col, mid_col, mid_s.a);
	}

	// 6) ZERO-BANDING ANALYTIC SUN-FAN MOLTEN-GOLD CREPUSCULAR SUNBEAMS (5 wide-mip taps vs 36-tap loop: 7x faster, ZERO stripes!)
	// Blazing honey-amber & rose-gold volumetric shafts pour naturally through stone arches, frozen waterfalls, viaducts & pines!
	float hero_beam_energy = 0.0;
	float near_open_broad = 0.5;
	if (sunbeam_intensity > 0.01 && uv.y > 0.004 && uv.y < 0.52) {
		vec2 from_sun = uv - sun_pos;
		float fan_scale = 0.28 / max(from_sun.y + 0.36, 0.22);
		float fan_x = mix(sun_pos.x + from_sun.x * fan_scale, uv.x - uv.y * 0.42, 0.42);

		float u_bm_mid = fan_x * MID_U_SCALE + travel * MID_SPEED;
		float mid_open_broad = 1.0 - textureLod(mid_forest_tex, vec2(u_bm_mid, 0.42), 5.6).a;
		float mid_open_shaft = 1.0 - textureLod(mid_forest_tex, vec2(u_bm_mid, 0.56), 4.6).a;

		float u_bm_arch = (uv.x - uv.y * 0.40) * ARCH_U_SCALE + travel * ARCH_SPEED;
		float arch_open_broad = 1.0 - textureLod(stone_arch_tex, vec2(u_bm_arch, 0.42), 5.8).a;
		float arch_open_inner = 1.0 - textureLod(stone_arch_tex, vec2(u_bm_arch, 0.58), 4.6).a;

		float u_bm_near = (uv.x - uv.y * 0.44) * NEAR_U_SCALE + travel * NEAR_SPEED;
		near_open_broad = 1.0 - textureLod(near_forest_tex, vec2(u_bm_near, 0.46), 5.8).a;

		float mid_trans = mid_open_broad * 0.52 + mid_open_shaft * 0.28 + 0.20;
		float arch_trans = 0.30 + 0.70 * (arch_open_broad * 0.56 + arch_open_inner * 0.44);
		float near_trans = 0.48 + 0.52 * near_open_broad;
		float gap_open = clamp(mid_trans * arch_trans * near_trans, 0.0, 1.0);

		float shaft_core = pow(max(smoothstep(0.12, 0.86, gap_open), 0.0001), 1.28);
		float mie_glow = exp(-sdist * 1.12) * 0.58 + exp(-sdist * 2.55) * 0.34;
		float vert_env = smoothstep(0.0, 0.08, uv.y) * (1.0 - smoothstep(0.42, 0.52, uv.y));
		float height_att = mix(1.06, 0.62, smoothstep(0.05, 0.46, uv.y));

		hero_beam_energy = (shaft_core * (0.68 + 0.58 * mie_glow) + mie_glow * 0.24) * vert_env * height_att * sunbeam_intensity;

		vec3 shaft_gold = mix(vec3(1.00, 0.68, 0.34), vec3(1.00, 0.86, 0.56), clamp(shaft_core * 0.55 + exp(-sdist * 1.35) * 0.45, 0.0, 1.0));
		float bg_luma_mid = dot(col, vec3(0.299, 0.587, 0.114));
		float dark_boost = mix(0.62, 0.26, smoothstep(0.22, 0.88, bg_luma_mid));
		vec3 beam_shoulder = max(vec3(1.0) - col * 0.40, vec3(0.24));
		col += shaft_gold * beam_shoulder * hero_beam_energy * dark_boost;
	}

	// 7) MONUMENTAL 3-LANDMARK CANYON PLANE: Colossal Natural Stone Arches & Fallen Giant Clockwork Wheel!
	float u_arch = uv.x * ARCH_U_SCALE + travel * ARCH_SPEED;
	vec4 arch_s = sample_layer(stone_arch_tex, u_arch, uv.y, ARCH_Y_TOP, ARCH_Y_BOT, 0.0);
	if (arch_s.a > 0.004) {
		vec2 arch_rim_p = uv + to_sun_ray * 0.011;
		float arch_up_a = sample_layer_alpha_lod(stone_arch_tex, arch_rim_p.x * ARCH_U_SCALE + travel * ARCH_SPEED, arch_rim_p.y, ARCH_Y_TOP, ARCH_Y_BOT, 0.7);
		float arch_rim = clamp(arch_s.a - arch_up_a, 0.0, 1.0) * (0.66 + 0.58 * sun_prox);
		float arch_luma = dot(arch_s.rgb, vec3(0.299, 0.587, 0.114));

		vec3 arch_col = grade_spire_twilight_layer(arch_s.rgb, sun_prox, 0.30);
		float pier_base_mist = smoothstep(0.36, 0.49, uv.y) * 0.14;
		arch_col = mix(arch_col, vec3(0.44, 0.28, 0.48), pier_base_mist);
		arch_col += vec3(1.00, 0.74, 0.38) * arch_rim * (0.36 + 0.38 * smoothstep(0.30, 0.88, arch_luma));
		col = mix(col, arch_col, arch_s.a);
	}

	// 8) NEAR LAYER: Monumental close-up warm-mahogany & rose-amethyst snow-laden pine trunks soaring past top
	float u_near = uv.x * NEAR_U_SCALE + travel * NEAR_SPEED;
	vec4 near_s = sample_layer(near_forest_tex, u_near, uv.y, NEAR_Y_TOP, NEAR_Y_BOT, 0.0);
	if (near_s.a > 0.004) {
		vec2 near_rim_p = uv + to_sun_ray * 0.010;
		float near_up_a = sample_layer_alpha_lod(near_forest_tex, near_rim_p.x * NEAR_U_SCALE + travel * NEAR_SPEED, near_rim_p.y, NEAR_Y_TOP, NEAR_Y_BOT, 0.6);
		float near_rim = clamp(near_s.a - near_up_a, 0.0, 1.0) * (0.64 + 0.58 * sun_prox);
		float near_luma = dot(near_s.rgb, vec3(0.299, 0.587, 0.114));

		vec3 near_col = grade_spire_twilight_layer(near_s.rgb, sun_prox, 0.12);
		near_col += vec3(1.00, 0.74, 0.36) * near_rim * (0.34 + 0.38 * smoothstep(0.28, 0.85, near_luma));
		col = mix(col, near_col, near_s.a);
	}

	// 9) DELICATE FOREGROUND MIE ATMOSPHERIC VEIL + SUNLIT AMBER-ROSE DIAMOND-DUST SNOW GLINTS
	if (hero_beam_energy > 0.005) {
		float fg_luma = dot(col, vec3(0.299, 0.587, 0.114));
		float shadow_catch = mix(0.30, 0.10, smoothstep(0.16, 0.84, fg_luma));
		float fg_occ_mod = mix(1.0, 0.34, max(arch_s.a * 0.65, near_s.a * 0.72));
		float soft_veil = clamp((0.35 + 0.65 * near_open_broad) * (0.45 + 0.55 * sun_prox), 0.0, 1.0);
		vec3 fg_gold = vec3(1.00, 0.74, 0.40);
		vec3 fg_shoulder = max(vec3(1.0) - col * 0.38, vec3(0.22));
		col += fg_gold * fg_shoulder * hero_beam_energy * soft_veil * shadow_catch * fg_occ_mod;

		if (snow_glint_intensity > 0.01) {
			vec2 dust_uv = vec2(uv.x * 28.0 + travel * 4.4, uv.y * 14.0 - t * 0.38);
			vec2 dust_id = floor(dust_uv);
			vec2 dust_f = fract(dust_uv) - 0.5;
			vec2 dust_rnd = hash22(dust_id + vec2(13.7, 29.1));
			vec2 d_off = dust_f - (dust_rnd - 0.5) * 0.42;
			float spark = exp(-dot(d_off, d_off) * 42.0);
			float twinkle = pow(max(0.5 + 0.5 * sin(t * mix(2.4, 5.2, dust_rnd.x) + dust_rnd.y * 22.0), 0.0001), 2.4);
			float gate = smoothstep(0.62, 0.94, dust_rnd.y);
			float glint = spark * twinkle * gate * clamp(hero_beam_energy * 1.4, 0.0, 1.2) * snow_glint_intensity;
			vec3 spark_col = mix(vec3(1.00, 0.86, 0.78), vec3(1.00, 0.88, 0.56), dust_rnd.x);
			col += spark_col * glint * 0.92;
		}
	}

	// 10) Crisp rose-snow-capped trackside telegraph poles, frosted wires & alpine granite viaduct (Ruined mode)
	col = composite_twilight_trackside(col, uv, travel);

	float top_shade = smoothstep(0.0, 0.045, uv.y);
	col *= mix(0.92, 1.0, top_shade);

	COLOR = vec4(clamp(col, vec3(0.0), vec3(1.0)), 1.0);
}
