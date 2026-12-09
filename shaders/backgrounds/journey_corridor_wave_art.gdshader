shader_type canvas_item;
render_mode unshaded;

// Lightweight Worlds 0..6 radial wave transition shader (van_gogh_progress >= 0.995, neither side Realism).
// Preserves exact uniform contract and Worlds 0..6 pixel parity with journey_corridor_lighting.gdshader,
// while stripping Realism ocean (~1000 lines) and Stone corridor / sconces / stained-glass shading completely.

uniform sampler2D window_mask : hint_default_black, repeat_enable, filter_linear_mipmap;
uniform sampler2D left_window_mask : hint_default_black, repeat_disable, filter_linear_mipmap;
uniform sampler2D right_window_mask : hint_default_black, repeat_disable, filter_linear_mipmap;
uniform float has_left_mask = 0.0;
uniform float has_right_neighbor = 0.0;
uniform float dynamic_ray_active = 0.0;
uniform float cycle_beam_scale : hint_range(0.0, 1.5) = 1.0;

uniform float mood_day : hint_range(0.0, 1.0) = 1.0;
uniform float mood_dusk : hint_range(0.0, 1.0) = 0.0;
uniform float mood_night : hint_range(0.0, 1.0) = 0.0;
uniform float dawn_cool_bias : hint_range(0.0, 1.0) = 0.0;
uniform float van_gogh_progress : hint_range(0.0, 1.0) = 0.0;
uniform float van_gogh_surge : hint_range(0.0, 1.0) = 0.0;
uniform sampler2D van_gogh_oil_corridor : hint_default_black, repeat_disable, filter_linear_mipmap;
uniform sampler2D van_gogh_corridor_flow : hint_default_black, repeat_disable, filter_linear;
uniform float van_gogh_has_tex = 0.0;
uniform sampler2D realism_noise_lut : hint_default_white, repeat_enable, filter_linear;
uniform float realism_has_noise_lut = 0.0;
uniform sampler2D prev_style_corridor : hint_default_black, repeat_disable, filter_linear_mipmap;
uniform sampler2D prev_style_flow : hint_default_black, repeat_disable, filter_linear;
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
uniform sampler2D stained_glass_light : hint_default_white, repeat_disable, filter_linear_mipmap;
uniform float stained_glass_strength : hint_range(0.0, 1.0) = 0.0;
uniform float refract_pulse : hint_range(0.0, 1.0) = 0.0;

uniform float time_sec = -1.0;
uniform float time_offset = 0.0;
uniform float horizon_y : hint_range(0.35, 0.65) = 0.433;
uniform float floor_light_slope_x : hint_range(-0.6, 0.6) = 0.24;
uniform float floor_light_strength : hint_range(0.0, 0.8) = 0.24;

uniform float sconce_y : hint_range(0.15, 0.55) = 0.299;
uniform float sconce_glow_strength : hint_range(0.0, 0.9) = 0.44;
uniform int lantern_count = 6;
uniform vec4 sconce_xs_a = vec4(0.223, 0.277, 0.473, 0.527);
uniform vec4 sconce_xs_b = vec4(0.723, 0.777, -1.0, -1.0);

float safe_atan(float y, float x) {
	return (max(abs(x), abs(y)) > 0.0001) ? atan(y, x) : 0.0;
}

float vg_hash21(vec2 p) {
	p = fract(p * vec2(123.34, 456.21));
	p += dot(p, p + 45.32);
	return fract(p.x * p.y);
}

float vg_vnoise(vec2 p) {
	vec2 i = floor(p);
	vec2 f = fract(p);
	vec2 u = f * f * (3.0 - 2.0 * f);
	return mix(
		mix(vg_hash21(i), vg_hash21(i + vec2(1.0, 0.0)), u.x),
		mix(vg_hash21(i + vec2(0.0, 1.0)), vg_hash21(i + vec2(1.0, 1.0)), u.x),
		u.y);
}

float lantern_halo(vec2 uv, float sx, float sy) {
	if (sx < -0.2) {
		return 0.0;
	}
	vec2 d = (uv - vec2(sx, sy)) * vec2(2.88, 0.92);
	float r2 = dot(d, d);
	if (r2 > 0.85) {
		return 0.0;
	}
	float r = sqrt(r2);
	return exp(-r * 11.2) * 0.68 + exp(-r * 4.5) * 0.32;
}


vec3 grade_painted_corridor_pair(
	vec2 uv,
	vec3 c0,
	vec3 c1,
	float w0,
	float coh,
	float paint_order,
	vec3 style_tint,
	float t,
	float progress,
	float surge,
	float is_floor,
	float floor_depth
) {
	vec3 col = mix(c1, c0, w0) * style_tint;

	// Zero-extra-fetch directional oil impasto ridge relief from the dual-phase pair!
	float l0 = dot(c0, vec3(0.299, 0.587, 0.114));
	float l1 = dot(c1, vec3(0.299, 0.587, 0.114));
	float ridge = clamp((l0 - l1) * 2.8, -0.25, 0.25) * coh;

	// Filmic highlight shoulder preserves swirling lantern brushwork without neon-yellow clipping!
	float warm_glow = clamp((col.r * 0.58 + col.g * 0.42) - col.b * 0.56, 0.0, 1.0);
	float blue_rich = clamp(col.b - max(col.r, col.g) * 0.70, 0.0, 1.0);
	float breath = 0.92 + 0.10 * sin(t * 2.1 + uv.x * 16.0 - uv.y * 8.0)
	                    + 0.05 * cos(t * 3.4 - uv.x * 24.0);
	vec3 shoulder = max(vec3(1.0) - col * 0.72, vec3(0.08));

	// Keep upper lanterns richly luminous while keeping mid-floor golden glare refined for crisp actor readability
	float floor_glow_calm = 1.0 - is_floor * smoothstep(0.08, 0.58, floor_depth) * 0.46;
	col += vec3(0.20, 0.14, 0.025) * warm_glow * shoulder * (0.24 + 0.34 * progress + 0.54 * surge) * breath * floor_glow_calm;
	col += vec3(0.014, 0.048, 0.125) * blue_rich * shoulder * (0.20 + 0.28 * progress);

	// Independent 6-lantern warm candle flicker & shimmering golden near-wall floor oil reflections
	if (abs(uv.y - 0.295) < 0.22 && is_floor < 0.65) {
		float l_acc = 0.0;
		l_acc += lantern_halo(uv, 0.208, 0.290) * (0.82 + 0.18 * sin(t * 2.6 + 0.0) + 0.08 * cos(t * 5.1 + 1.1));
		l_acc += lantern_halo(uv, 0.284, 0.294) * (0.82 + 0.18 * sin(t * 2.9 + 1.9) + 0.08 * cos(t * 4.7 + 2.4));
		l_acc += lantern_halo(uv, 0.464, 0.302) * (0.82 + 0.18 * sin(t * 2.4 + 3.8) + 0.08 * cos(t * 5.4 + 0.6));
		l_acc += lantern_halo(uv, 0.534, 0.292) * (0.82 + 0.18 * sin(t * 3.1 + 5.7) + 0.08 * cos(t * 4.4 + 3.9));
		l_acc += lantern_halo(uv, 0.714, 0.296) * (0.82 + 0.18 * sin(t * 2.7 + 7.6) + 0.08 * cos(t * 5.2 + 1.8));
		l_acc += lantern_halo(uv, 0.794, 0.295) * (0.82 + 0.18 * sin(t * 2.5 + 9.5) + 0.08 * cos(t * 4.9 + 4.7));
		col += vec3(0.24, 0.16, 0.032) * shoulder * min(l_acc, 1.35) * (1.0 - is_floor * 0.78) * (0.24 + 0.20 * progress + 0.28 * surge);
	}
	if (is_floor > 0.01 && floor_depth < 0.58) {
		float refl_band = is_floor * (1.0 - smoothstep(0.05, 0.55, floor_depth));
		float refl_rip = 0.5 + 0.5 * sin(uv.x * 42.0 + sin(t * 1.85 + uv.y * 28.0) * 1.6);
		col += vec3(0.22, 0.16, 0.04) * warm_glow * shoulder * refl_band * smoothstep(0.45, 0.95, refl_rip) * (0.18 + 0.22 * surge);
	}

	vec3 ridge_tint = mix(vec3(0.38, 0.70, 0.98), vec3(1.00, 0.85, 0.44), clamp(warm_glow * 2.0, 0.0, 1.0)) * style_tint;
	col += ridge_tint * ridge * (0.11 + 0.08 * surge) * (1.0 - is_floor * 0.32);

	// Museum-grade figure-ground depth staging on combat floor:
	// Deepen overly bright cyan/ochre floor highlights across the character & Boss stage band (y = 0.48..0.88)
	// into velvety Prussian-ultramarine gouache while preserving shimmering lantern reflections near the wall base!
	float stage_band = is_floor * smoothstep(0.08, 0.42, floor_depth);
	float stage_luma = dot(col, vec3(0.299, 0.587, 0.114));
	float glare_tame = smoothstep(0.24, 0.72, stage_luma) * stage_band;
	col = mix(col, col * vec3(0.76, 0.81, 0.92), glare_tame * 0.36);
	col *= mix(1.0, 0.86, stage_band * (1.0 - smoothstep(0.75, 1.0, floor_depth) * 0.35));
	// Gentle peripheral theater vignette focuses attention onto the combat stage & Boss whale
	float edge_x = abs(uv.x - 0.5) * 2.0;
	col *= 1.0 - smoothstep(0.68, 1.0, edge_x) * 0.10;

	// Outward-rippling golden-cobalt brushstroke resonance wave during Boss Paint Surge
	if (surge > 0.01) {
		float wave_pos = fract(t * 0.72);
		float wave_dist = abs(paint_order - wave_pos);
		float wave_band = exp(-wave_dist * wave_dist * 42.0) * surge;
		vec3 wave_tint = mix(style_wave_glow_color, style_wave_crest_color, clamp(warm_glow * 1.6 + 0.25, 0.0, 1.0));
		col += wave_tint * shoulder * wave_band * (0.20 + 0.22 * coh);
	}

	return clamp(col, vec3(0.0), vec3(1.0));
}

// Wave-uniform texture selector avoiding duplicate sampler2D-parameter function inlining on D3D12.
vec4 sample_corr_tex(bool use_prev, vec2 uv) {
	if (use_prev) {
		return texture(prev_style_corridor, uv);
	} else {
		return texture(van_gogh_oil_corridor, uv);
	}
}

vec4 sample_corr_flow(bool use_prev, vec2 uv) {
	if (use_prev) {
		return texture(prev_style_flow, uv);
	} else {
		return texture(van_gogh_corridor_flow, uv);
	}
}

// 7 FPS Stop-Motion Paper-Theatre Collage Corridor Sampler (V2 Museum Polish):
//   - ZERO grid tearing or liquid oil smearing: preserves razor-crisp architecture, engravings, lace & halftone!
//   - Subtle global 7 FPS cardstock breathing + animated cotton-paper fiber grain + vintage halftone patina
//   - Warm Victorian candlelit lantern pools & velvet-sepia floor staging for crisp figure-ground contrast!
vec3 sample_collage_corridor_stopmotion(
	bool use_prev,
	vec2 uv,
	vec3 style_tint,
	float flow_spd,
	float t,
	float progress,
	float surge,
	float is_floor,
	float floor_depth,
	bool is_full_world,
	out vec2 flow_dir,
	out float coh,
	out float paint_order
) {
	flow_dir = vec2(1.0, 0.0);
	coh = 0.5;
	paint_order = 1.0;
	if (progress < 0.995 || surge > 0.01) {
		vec4 fs = sample_corr_flow(use_prev, uv);
		flow_dir = fs.rg * 2.0 - 1.0;
		coh = fs.b;
		paint_order = fs.a;
	}

	float eff_hor = is_full_world ? 0.562 : horizon_y;
	float eff_floor = is_full_world ? smoothstep(eff_hor - 0.020, eff_hor + 0.045, uv.y) : is_floor;
	float eff_depth = is_full_world ? clamp((uv.y - eff_hor) / max(1.0 - eff_hor, 0.01), 0.0, 1.0) : floor_depth;

	// Crisp 7 FPS stop-motion clock (continuous smooth micro-drift + gentle top-pinned pendulum sway on hanging strings!)
	float qt = floor(t * 7.0 * flow_spd) / 7.0;
	float frame_idx = floor(qt * 7.0);
	float upper_alive = 1.0 - eff_floor * 0.90;
	vec2 gentle_breath = vec2(
		sin(qt * 1.9 + uv.y * 2.2) * (is_full_world ? 0.00055 : 0.00028),
		cos(qt * 2.3 + uv.x * 3.1) * (is_full_world ? 0.00072 : 0.00048)
	) * upper_alive * (1.0 + 0.8 * surge);
	if (is_full_world && uv.y < 0.36) {
		float hang_mask = (1.0 - smoothstep(0.27, 0.36, uv.y));
		float left_mob = smoothstep(0.04, 0.09, uv.x) * (1.0 - smoothstep(0.22, 0.27, uv.x));
		float mid_mob = smoothstep(0.26, 0.30, uv.x) * (1.0 - smoothstep(0.47, 0.51, uv.x));
		float right_mob = smoothstep(0.84, 0.88, uv.x) * (1.0 - smoothstep(0.97, 1.00, uv.x));
		float pend = (left_mob * sin(qt * 1.65) + mid_mob * sin(qt * 1.35 + 1.8) + right_mob * sin(qt * 2.05 + 3.4));
		gentle_breath.x += uv.y * pend * hang_mask * 0.0032;
	}
	vec2 sample_uv = clamp(uv + gentle_breath, vec2(0.001), vec2(0.999));

	vec3 col = sample_corr_tex(use_prev, sample_uv).rgb * style_tint;
	float coll_luma = dot(col, vec3(0.299, 0.587, 0.114));

	// Animated 7 FPS multi-scale cotton-paper fiber grain & subtle antique cross-fiber boil
	float fine_grain = vg_hash21(floor(uv * vec2(640.0, 300.0)) + vec2(frame_idx * 19.3, frame_idx * 7.1)) - 0.5;
	float fiber_h = vg_vnoise(vec2(uv.x * 165.0 + frame_idx * 2.3, uv.y * 24.0 + frame_idx * 0.9)) - 0.5;
	float coarse_paper = vg_vnoise(uv * vec2(62.0, 30.0) + vec2(frame_idx * 2.9, frame_idx * 1.4)) - 0.5;
	col += vec3(0.032, 0.027, 0.020) * fine_grain
	     + vec3(0.019, 0.016, 0.011) * fiber_h
	     + vec3(0.020, 0.016, 0.011) * coarse_paper;

	// Warm Victorian antique-brass candlelit shimmer on hanging brass & parchment highlights
	float warm_glow = clamp((col.r * 0.62 + col.g * 0.38) - col.b * 0.60, 0.0, 1.0);
	float lantern_step = 0.92 + 0.10 * sin(qt * 4.2 + uv.x * 15.0) + 0.04 * cos(qt * 7.1 - uv.x * 23.0);
	vec3 shoulder = max(vec3(1.0) - col * 0.70, vec3(0.12));
	col += vec3(0.16, 0.115, 0.040) * warm_glow * shoulder * ((is_full_world ? 0.13 : 0.24) + 0.42 * surge) * lantern_step * (1.0 - eff_floor * 0.60);

	if (is_full_world && uv.y < 0.50) {
		// (a) Subtle 7 FPS antique star-chart pinhole twinkle + warm theatre stage-lamp wash across dark charcoal backdrop
		float dark_sky = (1.0 - smoothstep(0.14, 0.24, coll_luma)) * smoothstep(0.44, 0.52, uv.x) * (1.0 - smoothstep(0.84, 0.90, uv.x));
		if (dark_sky > 0.01) {
			vec2 star_cell = floor(uv * vec2(96.0, 44.0));
			vec2 star_f = fract(uv * vec2(96.0, 44.0)) - 0.5;
			float s_rnd = vg_hash21(star_cell + vec2(3.7, 19.1));
			float is_pin = step(0.955, s_rnd) * (1.0 - smoothstep(0.08, 0.24, length(star_f)));
			float pin_tw = 0.45 + 0.55 * sin(qt * (2.6 + fract(s_rnd * 17.0) * 2.4) + s_rnd * TAU);
			float spot_x = (uv.x - (0.64 + 0.05 * sin(qt * 0.55))) * 3.8;
			float spot_y = (uv.y - 0.24) * 2.8;
			float stage_lamp = exp(-(spot_x * spot_x + spot_y * spot_y)) * (0.85 + 0.15 * sin(qt * 2.1));
			col += vec3(0.96, 0.87, 0.66) * is_pin * pin_tw * dark_sky * (0.34 + 0.20 * surge);
			col += vec3(0.055, 0.044, 0.028) * stage_lamp * dark_sky * (0.65 + 0.45 * surge);
		}
		// (b) Solar eclipse ring (0.302, 0.074) gold-foil ray pulse + crescent moon (0.279, 0.364) gleam + brass gear catchlight
		vec2 ec_d = (uv - vec2(0.302, 0.074)) * vec2(2.133333, 1.0);
		float ec_r = length(ec_d);
		if (ec_r > 0.04 && ec_r < 0.22) {
			float ec_ang = safe_atan(ec_d.y, ec_d.x);
			float ec_u = (ec_r - 0.115) / 0.052;
			float ec_rays = (0.55 + 0.45 * sin(ec_ang * 12.0 - qt * 1.4)) * exp(-(ec_u * ec_u));
			col += vec3(0.24, 0.19, 0.095) * shoulder * ec_rays * (0.28 + 0.30 * surge);
		}
		vec2 mn_d = (uv - vec2(0.279, 0.364)) * vec2(2.133333, 1.0);
		float mn_r = length(mn_d);
		if (mn_r < 0.18) {
			float mn_gleam = exp(-(mn_r * mn_r) / 0.014) * (0.72 + 0.28 * sin(qt * 1.9 + uv.y * 12.0));
			col += vec3(0.22, 0.19, 0.13) * shoulder * mn_gleam * smoothstep(0.35, 0.65, coll_luma) * (0.30 + 0.28 * surge);
		}
		if (uv.y < 0.32) {
			float is_brass = smoothstep(0.12, 0.24, col.r - col.b) * smoothstep(0.08, 0.18, col.g - col.b) * smoothstep(0.22, 0.50, coll_luma);
			float brass_sweep = smoothstep(0.58, 0.96, 0.5 + 0.5 * sin(uv.x * 22.0 - uv.y * 14.0 - qt * 2.8));
			col += vec3(0.34, 0.26, 0.10) * shoulder * is_brass * brass_sweep * (0.38 + 0.35 * surge);
		}
	}

	// Legacy corridor only: warm lantern pool spill beneath 3 pillar sconce pairs
	if (!is_full_world && is_floor > 0.01 && floor_depth < 0.72) {
		float l_spill = 0.0;
		float lx0 = (uv.x - 0.250) * 8.5;
		float lx1 = (uv.x - 0.500) * 8.5;
		float lx2 = (uv.x - 0.750) * 8.5;
		l_spill += exp(-(lx0 * lx0));
		l_spill += exp(-(lx1 * lx1));
		l_spill += exp(-(lx2 * lx2));
		float floor_falloff = is_floor * (1.0 - smoothstep(0.02, 0.68, floor_depth));
		col += vec3(0.11, 0.080, 0.038) * l_spill * floor_falloff * lantern_step * 0.52;
	}

	// Subtle dark paper-theatre depth shadow along horizon seam & warm antique vignette
	float base_seam_u = (uv.y - eff_hor) * 34.0;
	float base_seam = exp(-(base_seam_u * base_seam_u));
	col *= 1.0 - base_seam * (is_full_world ? 0.06 : 0.20);
	float stage_band = eff_floor * smoothstep(0.12, 0.52, eff_depth);
	col *= mix(1.0, 0.90, stage_band * 0.55);
	float edge_x = abs(uv.x - 0.5) * 2.0;
	col *= 1.0 - smoothstep(0.70, 1.0, edge_x) * 0.14;

	// Tactile torn-parchment & crimson paper-shimmer ripple on Collage Spell Surge (matte, zero neon!)
	if (surge > 0.01) {
		float wave_pos = fract(qt * 0.78);
		float wave_dist = abs(paint_order - wave_pos);
		float wave_band = exp(-wave_dist * wave_dist * 56.0) * surge;
		col = mix(col, vec3(0.92, 0.85, 0.70), wave_band * 0.26);
	}

	return clamp(col, vec3(0.0), vec3(1.0));
}

// 9 FPS Synthetic Cubism Living Gallery Corridor Sampler:
//   - Preserves razor-crisp bold charcoal geometric contours & flat matte gouache color planes
//   - Subtle 9 FPS planar breathing on upper architecture (zero combat-floor jitter or seam tearing!)
//   - Subtle woven linen canvas grain + diagonal prismatic facet catchlight shimmer + gallery floor bounce pools!
vec3 sample_picasso_corridor(
	bool use_prev,
	vec2 uv,
	vec3 style_tint,
	float flow_spd,
	float t,
	float progress,
	float surge,
	float is_floor,
	float floor_depth,
	bool is_full_world,
	out vec2 flow_dir,
	out float coh,
	out float paint_order
) {
	flow_dir = vec2(1.0, 0.0);
	coh = 0.5;
	paint_order = 1.0;
	if (progress < 0.995 || surge > 0.01) {
		vec4 fs = sample_corr_flow(use_prev, uv);
		flow_dir = fs.rg * 2.0 - 1.0;
		coh = fs.b;
		paint_order = fs.a;
	}

	float eff_hor = is_full_world ? 0.526 : horizon_y;
	float eff_floor = is_full_world ? smoothstep(eff_hor - 0.016, eff_hor + 0.036, uv.y) : is_floor;
	float eff_depth = is_full_world ? clamp((uv.y - eff_hor) / max(1.0 - eff_hor, 0.01), 0.0, 1.0) : floor_depth;

	float qt = floor(t * 9.0 * flow_spd) / 9.0;
	float frame_idx = floor(qt * 9.0);
	float upper_alive = 1.0 - eff_floor * 0.94;
	vec2 planar_breath = vec2(
		sin(qt * 2.2 + uv.y * 3.0) * 0.00024,
		cos(qt * 2.7 + uv.x * 3.8) * 0.00038
	) * upper_alive * (1.0 + 0.75 * surge);
	// Gentle 9 FPS bottom-pinned breeze sway on right Mediterranean cypress tree silhouette (x = 0.87..0.94, y = 0.10..0.51)
	if (is_full_world && uv.x > 0.86 && uv.x < 0.95 && uv.y > 0.08 && uv.y < 0.51) {
		float cy_x = smoothstep(0.86, 0.89, uv.x) * (1.0 - smoothstep(0.92, 0.95, uv.x));
		float cy_h = clamp((0.51 - uv.y) / 0.41, 0.0, 1.0);
		planar_breath.x += sin(qt * 1.9 + cy_h * 1.6) * cy_h * cy_h * cy_x * 0.0022;
	}
	vec2 sample_uv = clamp(uv + planar_breath, vec2(0.001), vec2(0.999));

	vec3 col = sample_corr_tex(use_prev, sample_uv).rgb * style_tint;
	float luma = dot(col, vec3(0.299, 0.587, 0.114));
	float ink_keep = smoothstep(0.10, 0.20, luma);

	// Woven linen gallery-canvas texture (fixed single-scale amplitude, moire-safe frequency!)
	float linen_x = sin(uv.x * 420.0) * 0.5 + 0.5;
	float linen_y = sin(uv.y * 200.0) * 0.5 + 0.5;
	float weave = (linen_x * linen_y - 0.25) * 0.016;
	float grain = (vg_hash21(floor(uv * vec2(620.0, 290.0)) + vec2(frame_idx * 13.7, frame_idx * 5.9)) - 0.5) * 0.022;
	col += (vec3(1.0, 0.94, 0.82) * weave + vec3(grain)) * ink_keep;

	float c_rnd = 0.5;
	if (is_full_world) {
		// Color-plane-locked 9 FPS Cubist facet breathing (shifts each real painted polygon cohesively — ZERO synthetic grid seams!)
		vec3 plane_key = floor(col * 7.0);
		c_rnd = vg_hash21(plane_key.rg * 13.7 + vec2(plane_key.b * 29.3, 5.1));
		float plane_osc = sin(qt * 1.65 + c_rnd * TAU);
		col += mix(vec3(-0.018, 0.006, 0.028), vec3(0.028, 0.018, -0.010), smoothstep(-0.25, 0.25, plane_osc)) * ink_keep * (0.62 - eff_floor * 0.34);

		// Radial moonlight prism shafts fanning from the painted Cubist crescent moon at (0.399, 0.036)
		if (uv.y < 0.478 && uv.x > 0.34) {
			vec2 moon_d = (uv - vec2(0.399, 0.036)) * vec2(2.133333, 1.0);
			float moon_r = length(moon_d);
			if (moon_r > 0.002) {
				float moon_ang = safe_atan(moon_d.y, moon_d.x);
				float shaft = smoothstep(0.45, 0.92, 0.5 + 0.5 * sin(moon_ang * 6.0 - qt * 0.85));
				float sky_mask = smoothstep(0.34, 0.44, uv.x) * (1.0 - smoothstep(0.41, 0.478, uv.y)) * exp(-moon_r * 0.85);
				vec3 shaft_col = mix(vec3(0.24, 0.54, 0.88), vec3(0.95, 0.82, 0.42), smoothstep(0.75, 0.98, shaft));
				col += shaft_col * shaft * sky_mask * (0.075 + 0.14 * surge);
			}
		}
		// Subtle 9 FPS gouache moonlight dashes strictly on the Mediterranean sea strip (x = 0.44..0.74, y = 0.473..0.532)
		if (uv.x > 0.43 && uv.x < 0.75 && uv.y > 0.470 && uv.y < 0.534) {
			float sea_env = smoothstep(0.43, 0.47, uv.x) * (1.0 - smoothstep(0.71, 0.75, uv.x))
			              * smoothstep(0.470, 0.484, uv.y) * (1.0 - smoothstep(0.518, 0.534, uv.y));
			float dash = step(0.62, sin(uv.x * 58.0 - qt * 2.8 + floor(uv.y * 160.0) * 1.9)) * step(0.25, sin(uv.y * 220.0));
			col += vec3(0.46, 0.72, 0.92) * dash * sea_env * (0.14 + 0.16 * surge);
		}
	} else {
		// Legacy corridor: kinetic 9 FPS diagonal cubist facet prism shimmer
		vec2 rot_u = vec2(uv.x * 1.85 - uv.y * 0.50, uv.x * 0.92 + uv.y * 0.86);
		vec2 cell = floor(rot_u * 8.5);
		c_rnd = vg_hash21(cell + vec2(7.3, 11.9));
		float prism_wave = 0.5 + 0.5 * sin(rot_u.x * 5.6 - qt * 3.4 + c_rnd * TAU);
		float prism_glint = step(0.66, prism_wave) * ink_keep * (1.0 - eff_floor * 0.65);

		float warm_f = smoothstep(0.08, 0.26, col.r - col.b);
		float cool_f = smoothstep(0.06, 0.24, col.b - col.r);
		vec3 glint_col = mix(vec3(0.99, 0.84, 0.34), vec3(0.95, 0.42, 0.20), warm_f);
		glint_col = mix(glint_col, vec3(0.28, 0.66, 0.98), cool_f * 0.85);
		col = mix(col, glint_col, prism_glint * (0.15 + 0.22 * surge));

		float pane_osc = sin(qt * 1.9 + c_rnd * TAU);
		col += mix(vec3(-0.022, 0.007, 0.032), vec3(0.030, 0.019, -0.012), step(0.0, pane_osc)) * ink_keep * (0.58 - eff_floor * 0.30);
	}

	// Warm cadmium-ochre sunlit accent on terracotta planes
	float lantern_pulse = 0.90 + 0.12 * sin(qt * 5.2 + uv.x * 18.0);
	vec3 shoulder = max(vec3(1.0) - col * 0.68, vec3(0.14));
	float warm_glow = clamp((col.r * 0.60 + col.g * 0.40) - col.b * 0.56, 0.0, 1.0);
	col += vec3(0.20, 0.14, 0.038) * warm_glow * shoulder * ((is_full_world ? 0.16 : 0.28) + 0.48 * surge) * lantern_pulse * (1.0 - eff_floor * 0.62);

	// Dramatic museum chiaroscuro figure-ground staging
	float picasso_seam_u = (uv.y - eff_hor) * 30.0;
	float base_seam = exp(-(picasso_seam_u * picasso_seam_u));
	col *= 1.0 - base_seam * (is_full_world ? 0.08 : 0.24);
	float stage_band = eff_floor * smoothstep(0.08, 0.56, eff_depth);
	col *= mix(vec3(1.0), vec3(0.82, 0.84, 0.92), stage_band * (is_full_world ? 0.42 : 0.62));
	float edge_x = abs(uv.x - 0.5) * 2.0;
	col *= 1.0 - smoothstep(0.66, 1.0, edge_x) * 0.16;

	// Crisp geometric prism ripple on Picasso Spell Surge!
	if (surge > 0.01) {
		float wave_pos = fract(qt * 0.82);
		float wave_dist = abs(paint_order - wave_pos);
		float wave_band = exp(-wave_dist * wave_dist * 58.0) * surge * ink_keep;
		vec3 surge_col = mix(vec3(0.95, 0.78, 0.24), vec3(0.86, 0.30, 0.18), step(0.5, c_rnd));
		col = mix(col, surge_col, wave_band * 0.28);
	}

	return clamp(col, vec3(0.0), vec3(1.0));
}

// 60 FPS Song-Yuan Splash-Ink & Xuan Rice-Paper Corridor Sampler:
//   - Gentle 60 FPS horizontal cloud-mist drift strictly in the misty horizon band & wet-ink floor (ZERO wall jitter!)
//   - Fine mulberry Xuan rice-paper fiber grain + warm breathing cinnabar-vermilion glow on the 6 alcove lanterns
//   - Subtle drifting cloud-mist veil brightening near horizon_y + calm figure-ground contrast on combat floor
//   - Sweeping wet-ink & cinnabar calligraphy ripple on Boss Spell Surge!
vec3 sample_inkwash_corridor(
	bool use_prev,
	vec2 uv,
	vec3 style_tint,
	float flow_spd,
	float t,
	float progress,
	float surge,
	float is_floor,
	float floor_depth,
	bool is_full_world,
	out vec2 flow_dir,
	out float coh,
	out float paint_order
) {
	float eff_hor = is_full_world ? 0.530 : horizon_y;
	float eff_floor = is_full_world ? smoothstep(eff_hor - 0.025, eff_hor + 0.050, uv.y) : is_floor;
	float eff_depth = is_full_world ? clamp((uv.y - eff_hor) / max(1.0 - eff_hor, 0.01), 0.0, 1.0) : floor_depth;

	flow_dir = vec2(1.0, 0.0);
	coh = 0.5;
	paint_order = 1.0;
	if (eff_floor > 0.0001 || progress < 0.995 || surge > 0.01) {
		vec4 fs = sample_corr_flow(use_prev, uv);
		flow_dir = fs.rg * 2.0 - 1.0;
		coh = fs.b;
		paint_order = fs.a;
	}

	// Mist-blended mountain valley band & wet-ink river drift softly at 60 FPS while crags & pine stay razor-steady!
	float mist_center = is_full_world ? 0.515 : (horizon_y + 0.042);
	float mist_dy = (uv.y - mist_center) / (is_full_world ? 0.088 : 0.095);
	float mist_band = exp(-(mist_dy * mist_dy));
	float wet_floor_zone = eff_floor * (0.28 + 0.52 * mist_band + 0.18 * (1.0 - eff_depth));
	// Keep miniature sampan hull crisp at exact measured (0.247, 0.681) & keep foreground reeds out of river smear!
	if (is_full_world) {
		vec2 boat_d = (uv - vec2(0.247, 0.681)) * vec2(12.0, 20.0);
		wet_floor_zone *= smoothstep(0.55, 1.55, length(boat_d));
		if (uv.x < 0.43 && uv.y > 0.82) {
			float reed_zone = (1.0 - smoothstep(0.36, 0.43, uv.x)) * smoothstep(0.82, 0.86, uv.y);
			wet_floor_zone *= 1.0 - reed_zone;
		}
	}
	float adv_amp = (0.0026 + 0.0042 * surge) * wet_floor_zone * (0.45 + 0.55 * coh);

	// Gentle breeze sway on foreground reeds & cliff pine canopy in full-world scroll
	vec2 base_uv = uv;
	if (is_full_world && uv.x > 0.04 && uv.x < 0.23 && uv.y < 0.285) {
		float pine_env = smoothstep(0.04, 0.08, uv.x) * (1.0 - smoothstep(0.19, 0.23, uv.x)) * (1.0 - smoothstep(0.21, 0.285, uv.y));
		base_uv.x = clamp(uv.x + sin(t * 1.15 * flow_spd + uv.y * 14.0 + uv.x * 8.0) * 0.0012 * pine_env, 0.001, 0.999);
	} else if (is_full_world && uv.x < 0.42 && uv.y > 0.83) {
		float reed_h = clamp((0.99 - uv.y) / 0.16, 0.0, 1.0);
		float reed_env = (1.0 - smoothstep(0.35, 0.42, uv.x)) * reed_h * reed_h;
		base_uv.x = clamp(uv.x + sin(t * 1.45 * flow_spd + uv.x * 26.0) * 0.0016 * reed_env, 0.001, 0.999);
	}

	vec3 col;
	bool in_waterfall = is_full_world && uv.x > 0.136 && uv.x < 0.196 && uv.y > 0.288 && uv.y < 0.542;
	if (in_waterfall) {
		vec3 wf_base = sample_corr_tex(use_prev, uv).rgb * style_tint;
		float wf_luma = dot(wf_base, vec3(0.299, 0.587, 0.114));
		float wf_edge = smoothstep(0.136, 0.148, uv.x) * (1.0 - smoothstep(0.184, 0.196, uv.x))
		              * smoothstep(0.288, 0.312, uv.y) * (1.0 - smoothstep(0.515, 0.542, uv.y));
		float wf_mask = smoothstep(0.58, 0.78, wf_luma) * wf_edge;
		float wf_ph = t * (0.55 + 0.30 * surge) * flow_spd + vg_vnoise(uv * vec2(32.0, 10.0)) * 0.42;
		float wp0 = fract(wf_ph);
		float wp1 = fract(wf_ph + 0.5);
		float ww0 = 1.0 - abs(2.0 * wp0 - 1.0);
		vec2 wuv0 = clamp(uv - vec2(0.0, (wp0 - 0.5) * 0.016), vec2(0.001), vec2(0.999));
		vec2 wuv1 = clamp(uv - vec2(0.0, (wp1 - 0.5) * 0.016), vec2(0.001), vec2(0.999));
		vec3 wf_flow = mix(sample_corr_tex(use_prev, wuv1).rgb, sample_corr_tex(use_prev, wuv0).rgb, ww0) * style_tint;
		col = mix(wf_base, wf_flow, wf_mask);
		// Rising silk-mist puff where the waterfall meets the valley cloud sea (0.172, 0.525)
		vec2 spray_d = (uv - vec2(0.172, 0.522)) * vec2(26.0, 34.0);
		float spray = exp(-dot(spray_d, spray_d)) * (0.65 + 0.35 * sin(t * 2.4 + uv.x * 48.0));
		col = mix(col, vec3(0.94, 0.92, 0.87), spray * 0.28);
	} else if (adv_amp > 0.00015) {
		float speed = (0.11 + 0.08 * progress + 0.24 * surge) * flow_spd;
		float ph = t * speed + vg_vnoise(uv * vec2(10.0, 5.5)) * 0.36;
		float p0 = fract(ph);
		float p1 = fract(ph + 0.5);
		float w0 = 1.0 - abs(2.0 * p0 - 1.0);
		vec2 drift_dir = mix(vec2(1.0, 0.0), flow_dir, 0.45) * vec2(0.46875, 1.0);
		vec2 uv0 = clamp(uv - drift_dir * (p0 - 0.5) * adv_amp, vec2(0.001), vec2(0.999));
		vec2 uv1 = clamp(uv - drift_dir * (p1 - 0.5) * adv_amp, vec2(0.001), vec2(0.999));
		col = mix(sample_corr_tex(use_prev, uv1).rgb, sample_corr_tex(use_prev, uv0).rgb, w0) * style_tint;
	} else {
		col = sample_corr_tex(use_prev, base_uv).rgb * style_tint;
	}

	// Fine mulberry Xuan rice-paper fiber grain (fixed single-scale tactile paper amplitude!)
	float paper_fine = (vg_hash21(floor(uv * vec2(780.0, 360.0))) - 0.5) * 0.011;
	float fiber_h = (vg_vnoise(vec2(uv.x * 145.0, uv.y * 28.0)) - 0.5) * 0.010;
	float fiber_v = (vg_vnoise(vec2(uv.x * 36.0, uv.y * 124.0)) - 0.5) * 0.007;
	col += vec3(1.00, 0.94, 0.80) * (paper_fine + fiber_h + fiber_v);

	// Warm breathing cinnabar-vermilion glow (strict r - max(g,b) isolates true red sun without leaking onto Xuan ivory paper!)
	float is_cinnabar = smoothstep(0.08, 0.22, col.r - max(col.g, col.b)) * (1.0 - eff_floor * 0.88);
	float lantern_breath = 0.88 + 0.12 * sin(t * 1.9 + uv.x * 10.0) + 0.04 * cos(t * 3.1 - uv.x * 16.0);
	vec3 shoulder = max(vec3(1.0) - col * 0.65, vec3(0.15));
	col += vec3(0.28, 0.10, 0.042) * is_cinnabar * shoulder * lantern_breath * ((is_full_world ? 0.36 : 0.42) + 0.58 * surge);

	if (is_full_world && uv.y < 0.32) {
		// Soft breathing vermilion solar corona centered on the painted setting sun (0.434, 0.101)
		vec2 sun_d = (uv - vec2(0.434, 0.101)) * vec2(2.133333, 1.0);
		float sun_r = length(sun_d);
		float sun_breath = 0.80 + 0.20 * sin(t * 1.45 * flow_spd);
		float sun_aura = exp(-sun_r * 6.8) * (0.14 + 0.12 * surge) * sun_breath;
		col += vec3(0.92, 0.42, 0.26) * shoulder * sun_aura;
	}

	// Subtle 60 FPS drifting horizontal cloud-mist veil breathing gently through the valley horizon
	if (mist_band > 0.02) {
		float mn1 = vg_vnoise(vec2(uv.x * 6.8 - t * 0.095 * flow_spd, uv.y * 11.5 + 1.4));
		float mn2 = vg_vnoise(vec2(uv.x * 13.4 - t * 0.165 * flow_spd + 3.2, uv.y * 18.0));
		float mist_veil = smoothstep(0.38, 0.80, mn1 * 0.65 + mn2 * 0.35) * mist_band;
		col = mix(col, vec3(0.925, 0.900, 0.848), mist_veil * ((is_full_world ? 0.12 : 0.16) + 0.10 * surge));
	}

	// Calm museum-scroll figure-ground contrast on combat river floor (never blows out bright!)
	float stage_band = eff_floor * smoothstep(0.06, 0.48, eff_depth);
	float stage_luma = dot(col, vec3(0.299, 0.587, 0.114));
	float glare_tame = smoothstep(0.46, 0.84, stage_luma) * stage_band;
	col = mix(col, col * vec3(0.84, 0.85, 0.83), glare_tame * (is_full_world ? 0.36 : 0.32));
	float edge_x = abs(uv.x - 0.5) * 2.0;
	col *= 1.0 - smoothstep(0.68, 1.0, edge_x) * 0.11;

	// Sweeping ink-wash + cinnabar calligraphy ripple on Boss Spell Surge
	if (surge > 0.01) {
		float wave_pos = fract(t * 0.62);
		float wave_dist = abs(paint_order - wave_pos);
		float wave_band = exp(-wave_dist * wave_dist * 46.0) * surge;
		float bristle = vg_vnoise(vec2(uv.x * 46.0 - t * 2.4, uv.y * 16.0));
		vec3 surge_ink = mix(vec3(0.08, 0.09, 0.11), vec3(0.80, 0.19, 0.14), smoothstep(0.56, 0.84, bristle));
		col = mix(col, surge_ink, wave_band * 0.24 * (1.0 - eff_floor * 0.25));
		col += vec3(0.953, 0.925, 0.867) * shoulder * wave_band * smoothstep(0.62, 0.88, bristle) * 0.15;
	}

	return clamp(col, vec3(0.0), vec3(1.0));
}

// Smooth thin-film Frutiger Aero iridescent spectrum (cyan -> aqua -> spring-lime -> pearl-rose)
vec3 aero_corr_iridescent(float phase) {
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

// 60 FPS Frutiger Aero Eco-Glass & Sunlit Shallow-Water Corridor Sampler:
//   - Upper frosted-glass pillars & Gothic lancet tracery stay razor-crisp (zero architectural wobble!)
//   - Reflective shallow-water combat floor (y >= 0.43) shimmers smoothly with 60 FPS water refraction
//     and perspective-foreshortened dual-layer sunlit water-caustic networks!
//   - Sweeping translucent Vista/XMB aurora light ribbons glide gracefully across the upper arches
//   - Luminous cyan-aqua glass orb & droplet sconce glow breathes organically at 60 FPS!
vec3 sample_aero_corridor(
	bool use_prev,
	vec2 uv,
	vec3 style_tint,
	float flow_spd,
	float t,
	float progress,
	float surge,
	float is_floor,
	float floor_depth,
	bool is_full_world,
	out vec2 flow_dir,
	out float coh,
	out float paint_order
) {
	float eff_hor = is_full_world ? 0.542 : horizon_y;
	float eff_floor = is_full_world ? smoothstep(eff_hor - 0.012, eff_hor + 0.032, uv.y) : is_floor;
	float eff_depth = is_full_world ? clamp((uv.y - eff_hor) / max(1.0 - eff_hor, 0.01), 0.0, 1.0) : floor_depth;

	float spd_t = t * flow_spd;
	// Gentle 60 FPS shallow-water lagoon ripple (strictly below horizon; exclude leaping glass dolphin tail!)
	float water_env = eff_floor * smoothstep(0.015, 0.14, eff_depth) * (1.0 - smoothstep(0.76, 0.98, eff_depth) * 0.55);
	if (is_full_world && uv.x > 0.72 && uv.x < 0.82 && uv.y < 0.60) {
		vec2 dol_d = (uv - vec2(0.768, 0.542)) * vec2(26.0, 20.0);
		water_env *= smoothstep(0.55, 1.45, length(dol_d));
	}
	flow_dir = vec2(1.0, 0.0);
	coh = 0.5;
	paint_order = 1.0;
	if (water_env > 0.004 || progress < 0.995 || surge > 0.01) {
		vec4 fs = sample_corr_flow(use_prev, uv);
		flow_dir = fs.rg * 2.0 - 1.0;
		coh = fs.b;
		paint_order = fs.a;
	}
	vec2 sample_uv = uv;
	if (water_env > 0.004) {
		float w_amp = is_full_world ? 0.68 : 1.0;
		float w1 = sin(uv.x * 32.0 - spd_t * 2.05 + uv.y * 18.0) * 0.0014 * w_amp;
		float w2 = cos(uv.x * 20.0 + spd_t * 1.48 - uv.y * 28.0) * 0.0011 * w_amp;
		float ripple_scale = (1.0 + 0.70 * surge) * water_env * (0.55 + 0.45 * coh);
		sample_uv = clamp(uv + vec2((w1 + w2 * 0.65) * 0.46875, w2 * 0.85) * ripple_scale, vec2(0.001), vec2(0.999));
	}

	vec3 col;
	bool in_aero_wf = is_full_world && uv.x > 0.228 && uv.x < 0.352 && uv.y > 0.422 && uv.y < 0.560;
	if (in_aero_wf) {
		vec3 wf_base = sample_corr_tex(use_prev, sample_uv).rgb * style_tint;
		float wf_luma = dot(wf_base, vec3(0.299, 0.587, 0.114));
		float wf_edge = smoothstep(0.228, 0.252, uv.x) * (1.0 - smoothstep(0.326, 0.352, uv.x))
		              * smoothstep(0.422, 0.448, uv.y) * (1.0 - smoothstep(0.535, 0.560, uv.y));
		float wf_mask = smoothstep(0.62, 0.82, wf_luma) * wf_edge;
		float wf_ph = spd_t * (0.65 + 0.30 * surge) + vg_vnoise(uv * vec2(28.0, 12.0)) * 0.38;
		float wp0 = fract(wf_ph);
		float wp1 = fract(wf_ph + 0.5);
		float ww0 = 1.0 - abs(2.0 * wp0 - 1.0);
		vec2 wuv0 = clamp(uv - vec2(0.0, (wp0 - 0.5) * 0.015), vec2(0.001), vec2(0.999));
		vec2 wuv1 = clamp(uv - vec2(0.0, (wp1 - 0.5) * 0.015), vec2(0.001), vec2(0.999));
		vec3 wf_flow = mix(sample_corr_tex(use_prev, wuv1).rgb, sample_corr_tex(use_prev, wuv0).rgb, ww0) * style_tint;
		col = mix(wf_base, wf_flow, wf_mask);
		vec2 sp_d = (uv - vec2(0.296, 0.542)) * vec2(20.0, 38.0);
		float sp_glow = exp(-dot(sp_d, sp_d)) * (0.65 + 0.35 * sin(spd_t * 3.1 + uv.x * 52.0));
		col += vec3(0.16, 0.24, 0.26) * sp_glow * wf_edge;
	} else {
		col = sample_corr_tex(use_prev, sample_uv).rgb * style_tint;
	}
	vec3 shoulder = max(vec3(1.0) - col * 0.62, vec3(0.16));

	// 1. 60 FPS Sunlit Swimming-Pool Caustic Shimmer + gentle outward concentric ripple highlights
	if (eff_floor > 0.005) {
		float persp = 1.0 + (1.0 - eff_depth) * 1.35;
		vec2 c_uv = vec2(uv.x * 16.5 * persp, eff_depth * 10.5 * persp);
		float ca = abs(vg_vnoise(c_uv + vec2(-spd_t * 0.58, spd_t * 0.24)) - 0.5);
		float cb = abs(vg_vnoise(c_uv * 1.32 + vec2(spd_t * 0.42, -spd_t * 0.36) + vec2(4.7, 8.3)) - 0.5);
		float caustic_net = (1.0 - smoothstep(0.018, 0.135, min(ca, cb))) * (0.62 + 0.38 * (1.0 - smoothstep(0.02, 0.21, max(ca, cb))));
		float floor_calm = eff_floor * smoothstep(0.02, 0.18, eff_depth) * (1.0 - smoothstep(0.66, 0.98, eff_depth) * 0.72);
		vec3 caustic_tint = is_full_world
			? mix(vec3(0.58, 0.96, 0.98), vec3(0.88, 0.99, 1.00), 0.5 + 0.5 * sin(uv.x * 9.0 + spd_t * 0.85))
			: mix(vec3(0.58, 0.98, 1.00), vec3(0.62, 0.99, 0.82), 0.5 + 0.5 * sin(uv.x * 9.0 + spd_t * 0.85));
		col += caustic_tint * shoulder * caustic_net * floor_calm * ((is_full_world ? 0.072 : 0.20) + 0.20 * surge);

		if (is_full_world) {
			// Subtle outward-expanding specular ripples around the leaping dolphin splash & center lagoon ring
			vec2 rd1 = (uv - vec2(0.735, 0.678)) * vec2(2.133333, 5.2);
			float rr1 = length(rd1);
			float rip1 = exp(-rr1 * 5.2) * smoothstep(0.55, 0.96, 0.5 + 0.5 * sin(rr1 * 48.0 - spd_t * 3.1));
			vec2 rd2 = (uv - vec2(0.592, 0.792)) * vec2(2.133333, 4.8);
			float rr2 = length(rd2);
			float rip2 = exp(-rr2 * 5.6) * smoothstep(0.55, 0.96, 0.5 + 0.5 * sin(rr2 * 44.0 - spd_t * 2.6 + 1.5));
			col += vec3(0.76, 0.98, 1.00) * shoulder * (rip1 * 0.12 + rip2 * 0.085) * eff_floor;
		}
	}

	// 2. Sweeping translucent Vista/XMB aurora light ribbons across the open upper sky
	float upper_zone = 1.0 - smoothstep(eff_hor - 0.08, eff_hor + 0.02, uv.y);
	if (upper_zone > 0.005) {
		float a_curve1 = uv.y - ((is_full_world ? 0.105 : 0.16) + 0.048 * sin(uv.x * 6.8 - spd_t * 0.52) + 0.020 * cos(uv.x * 12.0 + spd_t * 0.36));
		float a_curve2 = uv.y - ((is_full_world ? 0.185 : 0.28) + 0.040 * cos(uv.x * 5.8 + spd_t * 0.44 + 1.4));
		float rib1_u = a_curve1 / 0.052;
		float rib2_u = a_curve2 / 0.045;
		float ribbon1 = exp(-(rib1_u * rib1_u)) * (0.65 + 0.35 * sin(uv.x * 11.0 - spd_t * 1.15));
		float ribbon2 = exp(-(rib2_u * rib2_u)) * (0.65 + 0.35 * cos(uv.x * 9.0 + spd_t * 0.92));
		vec3 irid1 = aero_corr_iridescent(uv.x * 0.85 - spd_t * 0.09);
		vec3 irid2 = aero_corr_iridescent(uv.x * 0.72 + spd_t * 0.07 + 0.35);
		col += (irid1 * ribbon1 * (is_full_world ? 0.080 : 0.14) + irid2 * ribbon2 * (is_full_world ? 0.060 : 0.11)) * shoulder * upper_zone * (0.72 + 0.55 * surge);

		if (is_full_world) {
			// Gentle breathing warm-pearl sunburst corona + pastel rainbow halo behind floating Eco-Earth globe (0.369, 0.148)
			// GLSL ES 3.00 safe: strictly avoid pow(negative, 2.0) and guard atan(0, 0)!
			vec2 sun_d = (uv - vec2(0.369, 0.148)) * vec2(2.133333, 1.0);
			float sun_r = length(sun_d);
			float sun_ang = sun_r > 0.001 ? atan(sun_d.y, sun_d.x) : 0.0;
			float sun_rays = 0.76 + 0.24 * sin(sun_ang * 10.0 + spd_t * 0.42) * cos(sun_ang * 6.0 - spd_t * 0.28);
			float sun_core = exp(-(sun_r * sun_r) * 24.0) * (0.85 + 0.15 * sin(spd_t * 1.65));
			float ring_u = (sun_r - 0.195) / 0.032;
			float sun_ring = exp(-(ring_u * ring_u)) * (0.72 + 0.28 * sin(spd_t * 1.25 + sun_ang * 2.0));
			vec3 prism_col = aero_corr_iridescent(sun_ang * 0.15915 + spd_t * 0.06);
			col += (vec3(0.96, 0.99, 1.00) * sun_core * sun_rays * 0.105 + prism_col * sun_ring * 0.065) * shoulder * (1.0 + 0.55 * surge);

			// Soft spinning thin-film iridescent rim sheen on the 3 hero painted sky bubbles!
			if (uv.x > 0.78) {
				vec2 b0 = (uv - vec2(0.869, 0.155)) * vec2(2.133333, 1.0);
				vec2 b1 = (uv - vec2(0.928, 0.258)) * vec2(2.133333, 1.0);
				vec2 b2 = (uv - vec2(0.822, 0.376)) * vec2(2.133333, 1.0);
				float r0 = length(b0); float u0 = (r0 - 0.042) / 0.011;
				float r1 = length(b1); float u1 = (r1 - 0.064) / 0.013;
				float r2 = length(b2); float u2 = (r2 - 0.040) / 0.011;
				float b_rim = exp(-(u0 * u0)) + exp(-(u1 * u1)) + exp(-(u2 * u2));
				if (b_rim > 0.02) {
					float b_ang = r1 < 0.09 ? (r1 > 0.001 ? atan(b1.y, b1.x) : 0.0) : (r0 < 0.07 ? (r0 > 0.001 ? atan(b0.y, b0.x) : 0.0) : (r2 > 0.001 ? atan(b2.y, b2.x) : 0.0));
					vec3 b_irid = aero_corr_iridescent(b_ang * 0.15915 - spd_t * 0.22);
					col += b_irid * shoulder * min(b_rim, 1.0) * (0.14 + 0.18 * surge);
				}
			}
		}
	}

	// 3. Breathing luminous glass specular shimmer (tightened to catch glass towers/dome/globe rim — zero flat-sky bleed!)
	float is_aqua_orb = smoothstep(0.08, 0.26, (col.g * 0.56 + col.b * 0.44) - col.r * 0.78) * (1.0 - eff_floor * 0.88);
	if (is_full_world) {
		is_aqua_orb *= smoothstep(0.14, 0.34, col.r) * smoothstep(0.42, 0.64, col.g);
	}
	float orb_breath = 0.86 + 0.14 * sin(spd_t * 1.95 + uv.x * 12.5) + 0.04 * cos(spd_t * 3.10 - uv.x * 19.0);
	vec3 orb_col = is_full_world ? vec3(0.09, 0.22, 0.28) : vec3(0.10, 0.28, 0.28);
	col += orb_col * is_aqua_orb * shoulder * orb_breath * ((is_full_world ? 0.14 : 0.34) + 0.34 * surge);

	// 4. Cobalt-preserving figure-ground polish on the sunlit water floor (bright optimistic corners, zero gloomy vignette!)
	float stage_band = eff_floor * smoothstep(0.06, 0.52, eff_depth);
	float stage_luma = dot(col, vec3(0.299, 0.587, 0.114));
	float glare_tame = smoothstep(is_full_world ? 0.52 : 0.42, 0.88, stage_luma) * stage_band;
	vec3 floor_balance = is_full_world ? vec3(0.74, 0.87, 0.99) : vec3(0.82, 0.90, 0.94);
	col = mix(col, col * floor_balance, glare_tame * (is_full_world ? 0.32 : 0.28));
	float edge_x = abs(uv.x - 0.5) * 2.0;
	col *= 1.0 - smoothstep(0.74, 1.0, edge_x) * (is_full_world ? 0.04 : 0.12);

	// 5. Shimmering iridescent bubble-aurora sweep on Boss Spell Surge
	if (surge > 0.01) {
		float wave_pos = fract(spd_t * 0.68);
		float wave_dist = abs(paint_order - wave_pos);
		float wave_band = exp(-(wave_dist * wave_dist) * 44.0) * surge;
		vec3 surge_irid = aero_corr_iridescent(uv.x * 1.2 - spd_t * 0.35);
		col += mix(surge_irid, vec3(0.90, 0.99, 1.00), 0.35) * shoulder * wave_band * (0.28 + 0.20 * coh);
	}

	return clamp(col, vec3(0.0), vec3(1.0));
}

// Refined Tiffany stained-glass jewel prism spectrum (identical to journey_sky_backdrop.gdshader!)
vec3 maximalist_corr_jewel_prism(float phase) {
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

// 60 FPS Maximalist Gothic Stained-Glass x Illuminated Manuscript x Wunderkammer Corridor Sampler (V2 Luxury):
//   - Razor-crisp baroque gold-leaf arch cornices, velvet drapery, carved Gothic plinths & inlaid marble floor (ZERO wobble!)
//   - Gentle 60 FPS warm gilded filigree specular shimmer across carved gold cornices & pillar brass astrolabes
//   - Subtle low-contrast inlaid marble & antique-brass rosette sheen on the flat combat floor
//   - Warm breathing organic candlelight ambiance anchored to exact V2 pillar table lanterns (y=0.309) & apex lanterns (y=0.012)!
vec3 sample_maximalist_corridor(
	bool use_prev,
	vec2 uv,
	vec3 style_tint,
	float flow_spd,
	float t,
	float progress,
	float surge,
	float is_floor,
	float floor_depth,
	bool is_full_world,
	out vec2 flow_dir,
	out float coh,
	out float paint_order
) {
	flow_dir = vec2(1.0, 0.0);
	coh = 0.5;
	paint_order = 1.0;
	if (progress < 0.995 || surge > 0.01) {
		vec4 fs = sample_corr_flow(use_prev, uv);
		flow_dir = fs.rg * 2.0 - 1.0;
		coh = fs.b;
		paint_order = fs.a;
	}

	float rot_dx = uv.x - 0.5;
	float eff_hor = is_full_world ? (0.555 + 0.28 * rot_dx * rot_dx) : horizon_y;
	float eff_floor = is_full_world ? smoothstep(eff_hor - 0.018, eff_hor + 0.042, uv.y) : is_floor;
	float eff_depth = is_full_world ? clamp((uv.y - eff_hor) / max(1.0 - eff_hor, 0.01), 0.0, 1.0) : floor_depth;

	float spd_t = t * flow_spd;
	vec3 col = sample_corr_tex(use_prev, uv).rgb * style_tint;
	float luma = dot(col, vec3(0.299, 0.587, 0.114));
	float came_keep = smoothstep(0.08, 0.19, luma);
	vec3 shoulder = max(vec3(1.0) - col * 0.64, vec3(0.14));

	// 1. 60 FPS Gentle Warm Gilded Filigree Specular Shimmer across carved gold cornices, armillary & brass curios
	float is_gold_leaf = smoothstep(0.07, 0.22, col.r - col.b)
	                   * smoothstep(0.04, 0.18, col.g - col.b)
	                   * smoothstep(0.18, 0.46, luma) * came_keep;
	float upper_mask = 1.0 - eff_floor * 0.78;
	float sheen_a = 0.5 + 0.5 * sin(uv.x * 15.0 - uv.y * 9.0 - spd_t * 1.25);
	float sheen_b = 0.5 + 0.5 * cos(uv.x * 10.5 + uv.y * 11.5 - spd_t * 0.86 + 1.1);
	float filigree_gleam = (smoothstep(0.60, 0.95, sheen_a) * 0.65 + smoothstep(0.72, 0.97, sheen_b) * 0.38);
	float spec_crest = smoothstep(0.85, 0.985, sheen_a * sheen_b * 1.24);
	vec3 gold_tint = mix(vec3(1.00, 0.918, 0.627), vec3(1.00, 0.97, 0.84), spec_crest);
	col += gold_tint * shoulder * is_gold_leaf * upper_mask * (filigree_gleam * (0.15 + 0.24 * surge) + spec_crest * (0.18 + 0.24 * surge));

	// 2. Subtle low-contrast polished obsidian/malachite/porphyry marble & inlaid brass orbit sheen on flat floor
	if (eff_floor > 0.005) {
		float persp = 1.0 + (1.0 - eff_depth) * 1.25;
		vec2 m_uv = vec2(uv.x * 16.0 * persp, eff_depth * 9.5 * persp);
		float glint_a = 0.5 + 0.5 * sin(m_uv.x * 0.78 - m_uv.y * 0.58 - spd_t * 1.02);
		float glint_b = 0.5 + 0.5 * cos(m_uv.x * 0.54 + m_uv.y * 0.88 + spd_t * 0.74);
		float rosette_glint = smoothstep(0.70, 0.96, glint_a * glint_b * 1.22);
		float floor_calm = eff_floor * smoothstep(0.03, 0.22, eff_depth) * (1.0 - smoothstep(0.58, 0.94, eff_depth) * 0.82);
		float is_floor_brass = smoothstep(0.04, 0.16, col.r - col.b) * smoothstep(0.02, 0.13, col.g - col.b) * smoothstep(0.08, 0.28, luma);
		col += vec3(1.00, 0.918, 0.627) * shoulder * is_floor_brass * (0.35 + 0.65 * rosette_glint) * floor_calm * (0.14 + 0.14 * surge);
		vec3 marble_prism = maximalist_corr_jewel_prism(uv.x * 1.15 + eff_depth * 0.45 - spd_t * 0.05);
		vec3 marble_sheen = mix(vec3(0.84, 0.88, 0.92), marble_prism, 0.36);
		col += marble_sheen * shoulder * rosette_glint * floor_calm * (0.065 + 0.095 * surge) * came_keep;
	}

	// 3. Warm breathing candlelight ambiance
	float is_amber_lamp = smoothstep(0.18, 0.38, col.r - col.b) * smoothstep(0.42, 0.78, luma) * (1.0 - eff_floor * 0.92);
	float lamp_flicker = 0.88 + 0.08 * sin(spd_t * 2.35 + uv.x * 16.5)
	                   + 0.04 * cos(spd_t * 4.30 - uv.x * 24.0)
	                   + 0.02 * sin(spd_t * 7.10 + uv.x * 37.0);
	col += vec3(0.28, 0.18, 0.052) * is_amber_lamp * shoulder * lamp_flicker * ((is_full_world ? 0.22 : 0.28) + 0.44 * surge);

	if (!is_full_world) {
		if (is_floor < 0.72) {
			float candle_acc = 0.0;
			if (abs(uv.y - 0.309) < 0.24) {
				candle_acc += lantern_halo(uv, 0.205, 0.309);
				candle_acc += lantern_halo(uv, 0.283, 0.309);
				candle_acc += lantern_halo(uv, 0.464, 0.309);
				candle_acc += lantern_halo(uv, 0.536, 0.309);
				candle_acc += lantern_halo(uv, 0.717, 0.309);
				candle_acc += lantern_halo(uv, 0.796, 0.309);
			}
			if (uv.y < 0.20) {
				candle_acc += lantern_halo(uv, 0.114, 0.012) * 0.78;
				candle_acc += lantern_halo(uv, 0.371, 0.012) * 0.78;
				candle_acc += lantern_halo(uv, 0.624, 0.012) * 0.78;
				candle_acc += lantern_halo(uv, 0.881, 0.012) * 0.78;
			}
			if (candle_acc > 0.001) {
				float wall_w = 1.0 - is_floor * 0.80;
				col += vec3(0.24, 0.155, 0.048) * shoulder * candle_acc * lamp_flicker * wall_w * (0.48 + 0.35 * surge);
			}
		}
	} else {
		// Full-world Celestial Rotunda:
		// (a) Rotating 16-petal Tiffany rose-window stained-glass jewel radiance anchored at (0.359, 0.166)
		vec2 rose_d = (uv - vec2(0.359, 0.166)) * vec2(2.133333, 1.0);
		float rose_r = length(rose_d);
		if (rose_r < 0.34 && eff_floor < 0.85) {
			float rose_ang = rose_r > 0.001 ? atan(rose_d.y, rose_d.x) : 0.0;
			float petal_c = cos(rose_ang * 16.0 - spd_t * 0.42);
			float petal_glow = 0.72 + 0.42 * (petal_c * petal_c) * (1.0 - smoothstep(0.18, 0.28, rose_r));
			float rose_glow = exp(-(rose_r * rose_r) / 0.042) * (0.84 + 0.16 * sin(spd_t * 1.45 - rose_r * 16.0)) * petal_glow;
			vec3 jewel = maximalist_corr_jewel_prism(rose_ang / TAU + spd_t * 0.038);
			col += mix(vec3(1.00, 0.88, 0.56), jewel, 0.48) * shoulder * rose_glow * came_keep * (1.0 - eff_floor * 0.85) * (0.16 + 0.24 * surge);
		}
		// (b) Nocturnal midnight-sapphire velvet dome alcove (strictly clamped to y < 0.412 — ZERO leak onto warm wood wainscot!)
		if (uv.x > 0.522 && uv.x < 0.754 && uv.y > 0.012 && uv.y < 0.412) {
			float dome_fade = (1.0 - smoothstep(0.390, 0.412, uv.y)) * smoothstep(0.522, 0.538, uv.x) * (1.0 - smoothstep(0.738, 0.754, uv.x));
			float cool_dome = 1.0 - smoothstep(0.08, 0.22, col.r - col.b);
			float is_star = smoothstep(0.18, 0.42, luma) * cool_dome * dome_fade;
			float tw = 0.55 + 0.45 * sin(spd_t * 2.9 + uv.x * 68.0 + uv.y * 46.0);
			col += vec3(1.00, 0.92, 0.64) * shoulder * is_star * tw * (0.34 + 0.30 * surge);
			float neb_n = vg_vnoise(vec2(uv.x * 11.0 - spd_t * 0.06, uv.y * 9.0 + spd_t * 0.04));
			float is_velvet = smoothstep(0.01, 0.08, col.b - col.r * 1.12) * dome_fade;
			col += vec3(0.04, 0.07, 0.18) * shoulder * is_velvet * smoothstep(0.35, 0.82, neb_n) * (0.45 + 0.30 * surge);
		}
		// (c) Bioluminescent emerald shimmer on outer Wunderkammer specimen jars, scarabs & right-shelf peacock fan!
		if ((uv.x < 0.215 || uv.x > 0.785) && uv.y < 0.49) {
			float is_emerald = smoothstep(0.02, 0.11, col.g - col.r * 1.12) * smoothstep(0.10, 0.34, luma) * came_keep;
			float jar_pulse = 0.68 + 0.32 * sin(spd_t * 2.15 + uv.x * 22.0 + uv.y * 14.0);
			col += vec3(0.08, 0.34, 0.22) * shoulder * is_emerald * jar_pulse * (0.36 + 0.30 * surge);
		}
	}

	// 4. Museum figure-ground staging: subtle baseboard shadow + calm combat stage + gentle peripheral vignette
	float max_seam_u = (uv.y - eff_hor) * 32.0;
	float base_seam = exp(-(max_seam_u * max_seam_u));
	col *= 1.0 - base_seam * (is_full_world ? 0.06 : 0.16);
	float stage_band = eff_floor * smoothstep(0.14, 0.58, eff_depth);
	float glare_tame = smoothstep(0.46, 0.86, luma) * stage_band;
	col = mix(col, col * vec3(0.88, 0.87, 0.92), glare_tame * 0.20);
	float edge_x = abs(uv.x - 0.5) * 2.0;
	col *= 1.0 - smoothstep(0.68, 1.0, edge_x) * 0.12;

	// 5. Refined pale-gold filigree & translucent cathedral prism resonance wave on Boss Spell Surge
	if (surge > 0.01) {
		float wave_pos = fract(spd_t * 0.65);
		float wave_dist = abs(paint_order - wave_pos);
		float wave_band = exp(-(wave_dist * wave_dist) * 52.0) * surge * came_keep;
		vec3 surge_prism = maximalist_corr_jewel_prism(uv.x * 1.4 - spd_t * 0.28);
		col += mix(vec3(1.00, 0.918, 0.627), surge_prism, 0.34) * shoulder * wave_band * (0.24 + 0.18 * coh);
	}

	return clamp(col, vec3(0.0), vec3(1.0));
}

// Stepped ANSI BBS Retro Terminal Cathedral Corridor Sampler (ZERO UV distortion!):
//   - Keeps all 256x80 V2 Gothic cathedral ANSI glyphs 100% razor-sharp!
//   - Stage-spotlight separation: calms noisy upper-hall masonry behind the Boss zone while spotlighting
//     the central combat stage & perspective floor rails
//   - Smooth perspective floor data-bus traces (`ascii_corridor_flow.png` coh + depth rails) pulsing along rails
//   - Richer animated upper-hall data-stream cascade & breathing warm golden phosphor lamp blooms
vec3 sample_ascii_corridor(
	bool use_prev,
	vec2 uv,
	vec3 style_tint,
	float flow_spd,
	float t,
	float progress,
	float surge,
	float is_floor,
	float floor_depth,
	bool is_full_world,
	out vec2 flow_dir,
	out float coh,
	out float paint_order
) {
	vec4 fs = sample_corr_flow(use_prev, uv);
	flow_dir = fs.rg * 2.0 - 1.0;
	coh = fs.b;
	paint_order = fs.a;

	float eff_hor = is_full_world ? 0.4875 : 0.4375;
	float eff_floor = is_full_world ? smoothstep(eff_hor - 0.010, eff_hor + 0.025, uv.y) : is_floor;
	float eff_depth = is_full_world ? clamp((uv.y - eff_hor) / max(1.0 - eff_hor, 0.01), 0.0, 1.0) : floor_depth;

	float spd_t = t * flow_spd;
	float qt = floor(spd_t * 12.0) / 12.0;
	float frame_idx = floor(qt * 12.0);

	// Strictly ZERO UV warp so every 256x80 monospace ANSI glyph remains 100% pixel-crisp!
	vec3 col = sample_corr_tex(use_prev, uv).rgb * style_tint;
	float luma = dot(col, vec3(0.299, 0.587, 0.114));
	float glyph_ink = smoothstep(0.06, 0.24, luma);

	// Exact 256x80 ANSI character cell coordinates
	vec2 glyph_cell = floor(uv * vec2(256.0, 80.0));
	vec2 cell_uv = (glyph_cell + 0.5) / vec2(256.0, 80.0);
	float cell_rnd = vg_hash21(glyph_cell + vec2(frame_idx * 0.29, 17.3));

	// Gentle Boss-backdrop separation preserving sculpted ANSI luminance
	float upper_wall = 1.0 - smoothstep(0.10, 0.72, eff_floor);
	vec2 boss_d = (uv - vec2(0.65, 0.32)) * vec2(2.15, 2.75);
	float boss_backdrop = exp(-dot(boss_d, boss_d));
	float is_gold_lamp = smoothstep(0.14, 0.34, col.r - col.b) * smoothstep(0.24, 0.66, luma) * (1.0 - eff_floor * 0.90);
	float hall_calm = 1.0 - upper_wall * (0.10 * boss_backdrop * (1.0 - is_gold_lamp * 0.70));

	// 1. Living per-cell phosphor breath (single crisp scanline pass owned cleanly by CRT post-FX!)
	float cell_breath = 0.96 + 0.04 * sin(qt * 12.0 + cell_rnd * TAU);
	col *= mix(1.0, cell_breath, 0.35 + 0.65 * glyph_ink) * hall_calm;
	vec3 shoulder = max(vec3(1.0) - col * 0.48, vec3(0.22));

	// 2. Breathing warm golden phosphor LED / beacon blooms
	float lamp_breath = 0.80 + 0.16 * sin(spd_t * 1.95 + cell_uv.x * 11.0) + 0.06 * cos(spd_t * 4.2 - cell_uv.x * 19.0);
	float lamp_spark = 0.92 + 0.08 * sin(qt * 8.4 + cell_uv.x * 23.0);
	float lamp_mod = lamp_breath * lamp_spark * (1.0 - 0.30 * boss_backdrop);
	col += vec3(0.30, 0.22, 0.058) * is_gold_lamp * shoulder * lamp_mod * (0.34 + 0.44 * surge);

	if (!is_full_world && is_floor < 0.72) {
		float lamp_acc = 0.0;
		if (abs(cell_uv.y - 0.309) < 0.24) {
			lamp_acc += lantern_halo(cell_uv, 0.205, 0.309);
			lamp_acc += lantern_halo(cell_uv, 0.283, 0.309);
			lamp_acc += lantern_halo(cell_uv, 0.464, 0.309);
			lamp_acc += lantern_halo(cell_uv, 0.536, 0.309);
			lamp_acc += lantern_halo(cell_uv, 0.717, 0.309);
			lamp_acc += lantern_halo(cell_uv, 0.796, 0.309);
		}
		if (cell_uv.y < 0.22) {
			lamp_acc += lantern_halo(cell_uv, 0.114, 0.015) * 0.88;
			lamp_acc += lantern_halo(cell_uv, 0.371, 0.015) * 0.88;
			lamp_acc += lantern_halo(cell_uv, 0.624, 0.015) * 0.88;
			lamp_acc += lantern_halo(cell_uv, 0.881, 0.015) * 0.88;
		}
		if (lamp_acc > 0.001) {
			float wall_w = (1.0 - is_floor * 0.82) * (1.0 - 0.34 * boss_backdrop);
			float glyph_amp = 0.34 + 0.90 * glyph_ink;
			col += vec3(0.28, 0.20, 0.062) * shoulder * lamp_acc * lamp_breath * wall_w * glyph_amp * (0.40 + 0.28 * surge);
		}

		if (abs(cell_uv.y - 0.275) < 0.095) {
			float d0 = abs(cell_uv.x - 0.244);
			float d1 = abs(cell_uv.x - 0.500);
			float d2 = abs(cell_uv.x - 0.756);
			float nearest_dx = min(d0, min(d1, d2));
			float nearest_dy = abs(cell_uv.y - 0.275);
			if (nearest_dx < 0.032 && nearest_dy < 0.078) {
				float shrine_r = length(vec2(nearest_dx * 2.133333, nearest_dy));
				float shrine_pulse = 0.76 + 0.24 * sin(spd_t * 3.0 - shrine_r * 38.0 + floor(cell_uv.x * 4.0) * 1.4);
				float core_zone = (1.0 - smoothstep(0.012, 0.036, shrine_r)) * glyph_ink;
				float frame_zone = smoothstep(0.022, 0.034, shrine_r) * (1.0 - smoothstep(0.056, 0.074, shrine_r)) * glyph_ink;
				float frame_trace = smoothstep(0.62, 0.94, 0.5 + 0.5 * sin(safe_atan(cell_uv.y - 0.275, nearest_dx + 0.001) * 4.0 - spd_t * 3.4));
				col += vec3(1.000, 0.890, 0.440) * shoulder * core_zone * shrine_pulse * (0.44 + 0.34 * surge);
				col += mix(vec3(0.086, 0.933, 1.000), vec3(0.141, 1.000, 0.620), frame_trace * 0.65)
				     * shoulder * frame_zone * (0.22 + 0.26 * frame_trace + 0.20 * surge);
			}
		}

		float is_frieze = step(1.5, glyph_cell.y) * step(glyph_cell.y, 3.5);
		if (is_frieze > 0.5 && glyph_ink > 0.15) {
			float frieze_scan = fract(uv.x * 6.2 - spd_t * 0.54);
			float frieze_u = (frieze_scan - 0.92) * 18.0;
			float frieze_head = exp(-(frieze_u * frieze_u));
			float frieze_tail = smoothstep(0.54, 0.92, frieze_scan) * (1.0 - step(0.94, frieze_scan));
			col += vec3(0.141, 1.000, 0.620) * shoulder * frieze_tail * glyph_ink * 0.26;
			col += mix(vec3(0.086, 0.933, 1.000), vec3(1.000, 0.890, 0.480), frieze_head) * shoulder * frieze_head * glyph_ink * (0.48 + 0.28 * surge);
		}
		if (is_floor < 0.45 && glyph_ink > 0.14) {
			float col_rnd = vg_hash21(vec2(glyph_cell.x, 7.1));
			float col_active = step(0.64, col_rnd);
			float cascade_p = fract(uv.y * 2.20 - spd_t * (0.34 + 0.34 * col_rnd) + col_rnd * 5.0);
			float cascade_u = (cascade_p - 0.90) * 16.0;
			float cascade_head = exp(-(cascade_u * cascade_u));
			float cascade_tail = smoothstep(0.48, 0.90, cascade_p) * (1.0 - smoothstep(0.90, 0.98, cascade_p));
			float hall_mask = col_active * (1.0 - 0.66 * boss_backdrop) * (0.45 + 0.55 * coh);
			vec3 cascade_col = mix(vec3(0.086, 0.933, 1.000), vec3(0.141, 1.000, 0.620), fract(col_rnd * 3.7));
			col += cascade_col * shoulder * glyph_ink * hall_mask * (cascade_tail * 0.28 + cascade_head * (0.44 + 0.24 * surge));
		}
		if (is_floor < 0.20 && glyph_ink > 0.32) {
			float spark_rnd = vg_hash21(glyph_cell + vec2(frame_idx * 0.61, 29.3));
			float data_spark = step(0.984, spark_rnd) * (1.0 - 0.52 * boss_backdrop);
			vec3 spark_col = mix(vec3(0.949, 1.000, 1.000), vec3(1.000, 0.910, 0.478), step(0.992, spark_rnd));
			col += spark_col * shoulder * data_spark * (0.46 + 0.28 * surge);
		}
	} else if (is_full_world && eff_floor < 0.60) {
		// Full-world Orbital Mainframe Abyss:
		// (a) Counter-rotating orbital phosphor packets centered on measured Dyson core (0.637, 0.259) — isolated from monoliths & ridge!
		vec2 orb_d = (cell_uv - vec2(0.637, 0.259)) * vec2(2.133333, 1.0);
		float orb_r = length(orb_d);
		bool in_dyson_sky = (uv.x > 0.376 && uv.x < 0.890 && uv.y < 0.415) && !(uv.x < 0.405 && uv.y > 0.250);
		if (in_dyson_sky && orb_r > 0.10 && orb_r < 0.58) {
			float orb_ang = orb_r > 0.001 ? atan(orb_d.y, orb_d.x) : 0.0;
			if (glyph_ink > 0.12) {
				bool inner_ring = orb_r < 0.235;
				float spin_phase = inner_ring ? (orb_ang * 3.0 + spd_t * 2.75) : (orb_ang * 3.0 - spd_t * 2.15 + orb_r * 5.0);
				float ring_pulse = smoothstep(0.52, 0.98, 0.5 + 0.5 * sin(spin_phase));
				vec3 ring_col = inner_ring
					? mix(vec3(0.20, 0.98, 0.68), vec3(1.00, 0.86, 0.42), 0.35 + 0.35 * cos(orb_ang * 2.0 - spd_t * 1.4))
					: mix(vec3(0.12, 0.93, 1.00), vec3(0.20, 0.96, 0.62), 0.5 + 0.5 * cos(orb_ang * 2.0 + spd_t * 1.1));
				col += ring_col * shoulder * glyph_ink * (0.35 + 0.65 * coh) * ring_pulse * (0.36 + 0.36 * surge) * (1.0 - eff_floor);
			}
			// Subtle deep cyan-violet accretion horizon breath around r ~ 0.155
			float acc_u = (orb_r - 0.155) / 0.026;
			float acc_glow = exp(-(acc_u * acc_u)) * (0.70 + 0.30 * sin(spd_t * 1.9 - orb_ang * 2.0));
			col += vec3(0.08, 0.20, 0.34) * shoulder * acc_glow * (0.20 + 0.18 * surge) * (1.0 - 0.45 * boss_backdrop);
		}
		// (b) Crisp vertical telemetry data-stream cascade strictly across server monolith skylines (excludes Dyson left ring tip!)
		bool in_monolith_zone = ((uv.x < 0.402) && !(uv.x > 0.374 && uv.y < 0.255)) || (uv.x > 0.892);
		if (in_monolith_zone && glyph_ink > 0.14) {
			float col_rnd = vg_hash21(vec2(glyph_cell.x, 7.1));
			float col_active = step(0.58, col_rnd);
			float cascade_p = fract(uv.y * 2.35 - spd_t * (0.36 + 0.32 * col_rnd) + col_rnd * 5.0);
			float cascade_u = (cascade_p - 0.90) * 16.0;
			float cascade_head = exp(-(cascade_u * cascade_u));
			float cascade_tail = smoothstep(0.46, 0.90, cascade_p) * (1.0 - smoothstep(0.90, 0.98, cascade_p));
			vec3 cascade_col = mix(vec3(0.086, 0.933, 1.000), vec3(0.141, 1.000, 0.620), fract(col_rnd * 3.7));
			col += cascade_col * shoulder * glyph_ink * col_active * (0.45 + 0.55 * coh) * (cascade_tail * 0.30 + cascade_head * (0.50 + 0.28 * surge));
			// Horizontal telemetry equalizer sweep on warm/emerald multicolor status bars inside server racks
			float is_bar = smoothstep(0.04, 0.16, max(col.r, col.g) - col.b * 0.88) * smoothstep(0.24, 0.50, luma);
			float eq_scan = smoothstep(0.55, 0.95, 0.5 + 0.5 * sin(uv.x * 54.0 - qt * 7.5 + glyph_cell.y * 1.7));
			col += vec3(0.22, 0.95, 0.72) * shoulder * is_bar * eq_scan * (0.30 + 0.25 * surge);
		}
		// (c) Subtle twinkling starfield/node sparks across cosmos
		if (eff_floor < 0.20 && glyph_ink > 0.30) {
			float spark_rnd = vg_hash21(glyph_cell + vec2(frame_idx * 0.61, 29.3));
			float data_spark = step(0.984, spark_rnd) * (1.0 - 0.55 * boss_backdrop);
			vec3 spark_col = mix(vec3(0.949, 1.000, 1.000), vec3(1.000, 0.910, 0.478), step(0.992, spark_rnd));
			col += spark_col * shoulder * data_spark * (0.46 + 0.28 * surge);
		}
	}

	// 5. Stage-spotlight floor play zone + exact perspective floor data-bus traces
	if (eff_floor > 0.005) {
		float fy_exact = is_full_world
			? clamp((uv.y - 0.4875) / 0.5125, 0.0, 1.0)
			: clamp((uv.y - 0.4375) / 0.5625, 0.0, 1.0);
		float depth_exact = is_full_world
			? 1.0 / (0.19 + fy_exact * 1.28)
			: 1.0 / (0.20 + fy_exact * 1.25);
		float uv_z = depth_exact * (is_full_world ? 2.55 : 3.8);
		float uv_x = (uv.x - 0.50) * depth_exact * (is_full_world ? 6.8 : 10.5);
		float rail_dist = abs(uv_x - round(uv_x));
		float tie_dist = abs(uv_z - round(uv_z));
		float rail_mask = 1.0 - smoothstep(0.05, 0.17, rail_dist);
		float tie_mask = 1.0 - smoothstep(0.06, 0.20, tie_dist);
		float trace_geom = max(rail_mask, tie_mask * 0.62);

		vec2 p_d = (vec2(uv.x, fy_exact) - vec2(0.24, 0.40)) * vec2(3.4, 2.6);
		vec2 b_d = (vec2(uv.x, fy_exact) - vec2(0.66, 0.34)) * vec2(2.6, 2.6);
		float player_spot = exp(-dot(p_d, p_d));
		float boss_spot = exp(-dot(b_d, b_d));
		float stage_spot = 0.78 + 0.36 * max(player_spot, boss_spot);
		col *= mix(0.95, 1.08, clamp((stage_spot - 0.78) / 0.36, 0.0, 1.0));

		float rail_id = round(uv_x);
		float rail_rnd = vg_hash21(vec2(rail_id, 11.3));
		float bus_phase = fract(uv_z * 0.22 + spd_t * (0.36 + 0.20 * rail_rnd) + rail_rnd * 3.1);
		float bus_u = (bus_phase - 0.88) * 15.0;
		float bus_crest = exp(-(bus_u * bus_u));
		float bus_wake = smoothstep(0.46, 0.88, bus_phase) * (1.0 - smoothstep(0.88, 0.97, bus_phase));

		float z_phase = fract(uv_z * 0.16 + spd_t * 0.25);
		float z_u = (z_phase - 0.90) * 14.0;
		float z_head = exp(-(z_u * z_u));
		float z_trail = smoothstep(0.50, 0.90, z_phase) * (1.0 - smoothstep(0.90, 0.98, z_phase));
		float aisle_w = 0.5 + 0.5 * sin(abs(uv_x) * 1.35 - spd_t * 2.1 + uv_z * 0.48);
		float aisle_pulse = smoothstep(0.64, 0.96, aisle_w);

		float floor_calm = eff_floor * smoothstep(0.015, 0.14, eff_depth) * (1.0 - smoothstep(0.66, 0.96, eff_depth) * 0.74);
		float flow_weight = (0.45 + 0.55 * coh) * stage_spot;
		vec3 bus_col;
		if (is_full_world) {
			// Sleek orbital mainframe runway palette (electric cyan outer rails -> bright emerald-cyan aisle, subtle gold center spine!)
			float center_rail = 1.0 - smoothstep(0.25, 1.65, abs(rail_id));
			vec3 base_runway = mix(vec3(0.10, 0.86, 1.00), vec3(0.16, 1.00, 0.68), center_rail * 0.72 + (0.20 + 0.16 * sin(rail_id * 1.7)));
			bus_col = mix(base_runway, vec3(1.00, 0.86, 0.42), (1.0 - step(0.5, abs(rail_id))) * 0.32 * bus_crest);
		} else {
			vec3 arch_pool_tint = mix(vec3(0.086, 0.933, 1.000), vec3(0.141, 1.000, 0.620), smoothstep(0.20, 0.42, cell_uv.x));
			arch_pool_tint = mix(arch_pool_tint, vec3(1.000, 0.780, 0.340), smoothstep(0.48, 0.68, cell_uv.x));
			arch_pool_tint = mix(arch_pool_tint, vec3(0.560, 0.480, 1.000), smoothstep(0.74, 0.92, cell_uv.x));
			bus_col = mix(arch_pool_tint, vec3(0.141, 1.000, 0.620), 0.35 * sin(rail_id * 1.7) + 0.35);
		}
		float rail_gain = 0.18 + 0.82 * trace_geom;
		col += bus_col * shoulder * glyph_ink * floor_calm * flow_weight * rail_gain * (bus_wake * 0.38 + z_trail * 0.22 + aisle_pulse * 0.16 + 0.24 * surge * bus_wake);
		col += mix(bus_col, vec3(0.949, 1.000, 1.000), 0.46) * shoulder * glyph_ink * floor_calm * flow_weight * rail_gain * (bus_crest * 0.48 + z_head * 0.26) * (1.0 + 0.35 * surge);
	}

	// 6. Slow rolling CRT vertical electron-beam refresh highlight bar across bright glyphs
	float refresh_d = fract(uv.y - spd_t * 0.14) - 0.5;
	float refresh_bar = exp(-(refresh_d * refresh_d) * 96.0) * glyph_ink;
	col += vec3(0.18, 0.86, 0.98) * shoulder * refresh_bar * (0.14 + 0.18 * surge);

	// 7. Gentle peripheral dark-CRT edge vignette keeping combat center crisp
	float edge_x = abs(uv.x - 0.5) * 2.0;
	col *= 1.0 - smoothstep(0.72, 1.0, edge_x) * 0.10;

	// 8. Stepped ANSI compile scan wave on Boss Spell Surge
	if (surge > 0.01) {
		float wave_pos = fract(qt * 0.72);
		float wave_dist = abs(paint_order - wave_pos);
		float wave_band = exp(-(wave_dist * wave_dist) * 62.0) * surge;
		float tier = fract(glyph_cell.y * 0.25 + frame_idx * 0.15);
		vec3 surge_col = tier < 0.34 ? vec3(0.086, 0.933, 1.000) : (tier < 0.68 ? vec3(0.141, 1.000, 0.620) : vec3(1.000, 0.831, 0.278));
		col += surge_col * shoulder * wave_band * (0.18 + 0.32 * glyph_ink);
	}

	return clamp(col, vec3(0.0), vec3(1.0));
}

vec3 sample_style_corridor_flowing(
	bool use_prev,
	vec2 uv,
	float t,
	float progress,
	float surge,
	float is_floor,
	float floor_depth,
	out vec2 flow_dir,
	out float coh,
	out float paint_order
) {
	float mode = use_prev ? style_prev_motion_mode : style_motion_mode;
	vec3 tint = use_prev ? style_prev_tint : style_target_tint;
	float flow_spd = use_prev ? style_prev_flow_speed : style_flow_speed;
	bool is_fw = (use_prev ? style_prev_full_world : style_full_world) > 0.5;
	if (mode > 5.5) {
		return sample_ascii_corridor(
			use_prev, uv, tint, flow_spd, t, progress, surge, is_floor, floor_depth, is_fw, flow_dir, coh, paint_order
		);
	}
	if (mode > 4.5) {
		return sample_maximalist_corridor(
			use_prev, uv, tint, flow_spd, t, progress, surge, is_floor, floor_depth, is_fw, flow_dir, coh, paint_order
		);
	}
	if (mode > 3.5) {
		return sample_aero_corridor(
			use_prev, uv, tint, flow_spd, t, progress, surge, is_floor, floor_depth, is_fw, flow_dir, coh, paint_order
		);
	}
	if (mode > 2.5) {
		return sample_inkwash_corridor(
			use_prev, uv, tint, flow_spd, t, progress, surge, is_floor, floor_depth, is_fw, flow_dir, coh, paint_order
		);
	}
	if (mode > 1.5) {
		return sample_picasso_corridor(
			use_prev, uv, tint, flow_spd, t, progress, surge, is_floor, floor_depth, is_fw, flow_dir, coh, paint_order
		);
	}
	if (mode > 0.5) {
		return sample_collage_corridor_stopmotion(
			use_prev, uv, tint, flow_spd, t, progress, surge, is_floor, floor_depth, is_fw, flow_dir, coh, paint_order
		);
	}

	vec4 fs = sample_corr_flow(use_prev, uv);
	flow_dir = fs.rg * 2.0 - 1.0;
	coh = fs.b;
	paint_order = fs.a;

	float phase_jitter = vg_vnoise(uv * vec2(13.0, 7.0)) * 0.40;
	float speed = (0.18 + 0.16 * progress + 0.38 * surge) * flow_spd;
	float ph = t * speed + phase_jitter;
	float p0 = fract(ph);
	float p1 = fract(ph + 0.5);
	float w0 = 1.0 - abs(2.0 * p0 - 1.0);

	vec2 aspect_inv = vec2(0.46875, 1.0); // 960 / 2048
	float amp = (0.0044 + 0.0048 * progress + 0.0085 * surge) * (0.35 + 0.72 * coh);
	vec2 uv0 = clamp(uv - flow_dir * aspect_inv * (p0 - 0.5) * amp, vec2(0.001), vec2(0.999));
	vec2 uv1 = clamp(uv - flow_dir * aspect_inv * (p1 - 0.5) * amp, vec2(0.001), vec2(0.999));

	vec3 c0 = sample_corr_tex(use_prev, uv0).rgb;
	vec3 c1 = sample_corr_tex(use_prev, uv1).rgb;
	return grade_painted_corridor_pair(
		uv, c0, c1, w0, coh, paint_order, tint, t, progress, surge, is_floor, floor_depth
	);
}

// Sharp angular torn-paper scrapbook frontier SDF (shared identically by corridor & sky shaders!):
// Combines faceted polygonal scrapbook-sheet tabs, staggered tilted clippings, and sharp fibrous cotton deckle teeth.
float eval_collage_tear_sd(vec2 uv, float wp_live, float max_front) {
	vec2 rel = (uv - style_wave_origin) * vec2(2.133333, 1.0);
	float r = length(rel);
	float ang = safe_atan(rel.y, rel.x);

	// 1. Faceted angular paper-sheet perimeter (12 staggered torn paper tabs protruding/receding asymmetrically)
	float tab_f = (ang + PI) * (12.0 / TAU);
	float tab_i = floor(tab_f);
	float tab_frac = fract(tab_f);
	float h0 = vg_hash21(vec2(tab_i, 3.7));
	float h1 = vg_hash21(vec2(mod(tab_i + 1.0, 12.0), 3.7));
	// Sharp piecewise-linear polygon corner (crisp cut cardstock, NOT round sine wave!)
	float facet = (mix(h0, h1, clamp(tab_frac * 1.15 - 0.075, 0.0, 1.0)) - 0.5) * 0.13;

	// 2. Staggered tilted rectangular scrapbook patch cells snapping along the frontier!
	vec2 rot_p = vec2(rel.x * 0.94 - rel.y * 0.34, rel.x * 0.34 + rel.y * 0.94);
	vec2 patch_id = floor(rot_p * vec2(5.2, 4.6));
	float patch_lag = (vg_hash21(patch_id + vec2(17.1, 9.3)) - 0.5) * 0.088;

	// 3. High-frequency sharp jagged paper-fiber tear teeth (triangular ridged noise = authentic ripped paper!)
	float n1 = abs(vg_vnoise(uv * vec2(28.0, 14.0) + vec2(4.2, 1.9)) - 0.5) * 2.0;
	float n2 = abs(vg_vnoise(uv * vec2(76.0, 38.0) + vec2(11.3, 6.7)) - 0.5) * 2.0;
	float deckle_tear = (n1 - 0.5) * 0.044 + (n2 - 0.5) * 0.022;

	float front = wp_live * max_front;
	return r - (front + facet + patch_lag + deckle_tear);
}

// Matte physical Victorian scrapbook collar swatch (alternating ruled ledger, crimson stitched brocade,
// midnight indigo star-chart, and antique kraft halftone) — ZERO additive neon glow!
vec3 sample_scrapbook_collar_swatch(vec2 uv, float ang, float sd_inner, float frame_idx) {
	float seg_f = (ang + PI) * (16.0 / TAU) + (vg_vnoise(uv * vec2(16.0, 8.0)) - 0.5) * 0.55;
	float seg_id = floor(seg_f);
	float pick = mod(seg_id + floor(vg_hash21(vec2(seg_id, 5.1)) * 4.0), 4.0);
	float grain = (vg_hash21(floor(uv * vec2(560.0, 260.0)) + vec2(frame_idx * 11.7, frame_idx * 5.3)) - 0.5) * 0.07;

	vec3 swatch;
	if (pick < 0.5) {
		// Aged cream ruled ledger page
		swatch = vec3(0.84, 0.77, 0.62);
		float rule = smoothstep(0.78, 0.96, abs(sin(uv.y * 175.0 + uv.x * 12.0)));
		swatch = mix(swatch, vec3(0.56, 0.48, 0.36), rule * 0.42);
	} else if (pick < 1.5) {
		// Deep Victorian crimson woven damask + pale dashed basting stitches!
		swatch = vec3(0.47, 0.15, 0.17);
		float weave = step(0.35, sin(uv.x * 290.0) * sin(uv.y * 290.0));
		swatch += vec3(0.08, 0.03, 0.03) * weave;
		float stitch = step(0.0, sin((uv.x * 2.133 + uv.y) * 160.0)) * (1.0 - smoothstep(0.002, 0.006, abs(sd_inner + 0.015)));
		swatch = mix(swatch, vec3(0.90, 0.84, 0.70), stitch * 0.82);
	} else if (pick < 2.5) {
		// Midnight-indigo celestial star-chart clipping with tiny antique-gold pinhole stars!
		swatch = vec3(0.13, 0.18, 0.28);
		vec2 sc = floor(uv * vec2(110.0, 52.0));
		float star = step(0.87, vg_hash21(sc + vec2(2.3, 8.1)));
		swatch = mix(swatch, vec3(0.89, 0.78, 0.49), star * 0.86);
	} else {
		// Vintage kraft newsprint with crisp Ben-Day halftone dots!
		swatch = vec3(0.74, 0.62, 0.44);
		float dot_p = step(0.42, sin(uv.x * 220.0) * sin(uv.y * 110.0));
		swatch = mix(swatch, vec3(0.32, 0.25, 0.18), dot_p * 0.36);
	}
	return clamp(swatch + vec3(grain, grain * 0.9, grain * 0.75), vec3(0.0), vec3(1.0));
}

// Sharp angular Synthetic Cubism polygonal prism frontier SDF (shared identically by corridor & sky shaders!):
// Combines crisp 11-sided angular polygon peaks with rotated triangular prism shard facets.
float eval_picasso_prism_sd(vec2 uv, float wp_live, float max_front) {
	vec2 rel = (uv - style_wave_origin) * vec2(2.133333, 1.0);
	float r = length(rel);
	float ang = safe_atan(rel.y, rel.x);

	float sec_f = (ang + PI) * (11.0 / TAU);
	float sec_i = floor(sec_f);
	float sec_frac = fract(sec_f);
	float h0 = vg_hash21(vec2(sec_i, 12.7));
	float h1 = vg_hash21(vec2(mod(sec_i + 1.0, 11.0), 12.7));
	float poly_ridge = (mix(h0, h1, sec_frac) - 0.5) * 0.145;

	vec2 rp = vec2(rel.x * 0.866 - rel.y * 0.50, rel.x * 0.50 + rel.y * 0.866);
	vec2 tri_cell = floor(rp * vec2(5.4, 5.4));
	vec2 tri_f = fract(rp * vec2(5.4, 5.4));
	float tri_half = step(tri_f.x + tri_f.y, 1.0);
	float shard_lag = (vg_hash21(tri_cell + vec2(tri_half * 19.3, 4.7)) - 0.5) * 0.095;

	float front = wp_live * max_front;
	return r - (front + poly_ridge + shard_lag);
}

// Bold Synthetic Cubism triangular facet collar (terracotta, cadmium gold, cobalt, viridian, warm ivory + charcoal ink lines!)
vec3 sample_picasso_collar_swatch(vec2 uv, float ang, float frame_idx) {
	vec2 rel = (uv - style_wave_origin) * vec2(2.133333, 1.0);
	vec2 rp = vec2(rel.x * 0.866 - rel.y * 0.50, rel.x * 0.50 + rel.y * 0.866) * 14.5;
	vec2 cell = floor(rp);
	vec2 f = fract(rp);
	float tri_id = step(f.x + f.y, 1.0);
	float seg = floor((ang + PI) * (15.0 / TAU));
	float pick = mod(seg + floor(vg_hash21(cell + vec2(tri_id * 11.7, 3.1)) * 5.0), 5.0);

	vec3 col;
	if (pick < 0.5) {
		col = vec3(0.84, 0.28, 0.16); // Terracotta vermilion
	} else if (pick < 1.5) {
		col = vec3(0.93, 0.72, 0.20); // Cadmium yellow
	} else if (pick < 2.5) {
		col = vec3(0.14, 0.36, 0.70); // Cobalt blue
	} else if (pick < 3.5) {
		col = vec3(0.12, 0.48, 0.44); // Viridian teal
	} else {
		col = vec3(0.94, 0.89, 0.77); // Warm ivory canvas
	}

	float d_diag = abs((f.x + f.y) - 1.0);
	float d_edge = min(min(f.x, 1.0 - f.x), min(f.y, 1.0 - f.y));
	float charcoal_line = 1.0 - smoothstep(0.038, 0.090, min(d_diag * 0.707, d_edge));
	float grain = (vg_hash21(floor(uv * vec2(560.0, 260.0)) + vec2(frame_idx * 9.3, 4.1)) - 0.5) * 0.045;
	col = mix(col + vec3(grain), vec3(0.075, 0.082, 0.105), charcoal_line * 0.92);
	return clamp(col, vec3(0.0), vec3(1.0));
}

// Smooth 60 FPS Capillary Xuan-Paper Ink-Bleed SDF (pixel-locked twin of journey_sky_backdrop.gdshader!):
// Multi-octave organic ink bloom: 5-lobe cloud spread + mid-freq capillary ink fingers + fine mulberry paper fiber veins.
float eval_inkwash_bleed_sd(vec2 uv, float wp, float max_front) {
	vec2 rel = (uv - style_wave_origin) * vec2(2.133333, 1.0);
	float r = length(rel);
	float ang = safe_atan(rel.y, rel.x);
	vec2 rdir = rel / max(r, 0.0001);

	float bloom = sin(ang * 5.0 + wp * 3.6) * 0.056
	            + cos(ang * 3.0 - wp * 2.4 + 1.15) * 0.036;
	float fingers = (vg_vnoise(rel * 6.8 - rdir * wp * 2.4 + vec2(4.1, 7.3)) - 0.5) * 0.125;
	float veins = (vg_vnoise(rel * 21.0 + vec2(rel.y * 5.5, -rel.x * 4.5) - rdir * wp * 3.8) - 0.5) * 0.054;
	float fibers = (vg_vnoise(uv * vec2(96.0, 24.0)) - 0.5) * 0.018
	             + (vg_vnoise(uv * vec2(28.0, 82.0)) - 0.5) * 0.016;

	float front = wp * max_front;
	return r - (front + bloom + fingers + veins + fibers);
}

// Smooth 60 FPS Frutiger Aero Iridescent Soap-Bubble & Frosted-Glass Refraction SDF
// (pixel-locked identical math to journey_sky_backdrop.gdshader's eval_sky_aero_bubble_sd!):
float eval_corr_aero_bubble_sd(vec2 uv, float wp, float max_front) {
	vec2 rel = (uv - style_wave_origin) * vec2(2.133333, 1.0);
	float r = length(rel);
	float ang = safe_atan(rel.y, rel.x);
	vec2 rdir = rel / max(r, 0.0001);

	float swell = sin(ang * 6.0 + wp * 4.2) * 0.044
	            + cos(ang * 4.0 - wp * 3.1 + 0.85) * 0.028
	            + sin(ang * 9.0 + wp * 5.8 - 1.20) * 0.014;
	float scallops = (vg_vnoise(rel * 5.8 - rdir * wp * 2.2 + vec2(2.7, 6.1)) - 0.5) * 0.088;
	float ripples = (vg_vnoise(rel * 16.0 + vec2(rel.y * 4.0, -rel.x * 3.6) - rdir * wp * 3.5) - 0.5) * 0.032;

	float front = wp * max_front;
	return r - (front + swell + scallops + ripples);
}

// Smooth 60 FPS Maximalist 8-Fold Gothic Kaleidoscope Rose-Window & Filigree SDF
// (pixel-locked identical polar math to journey_sky_backdrop.gdshader's eval_sky_maximalist_kaleidoscope_sd!):
float eval_corridor_maximalist_kaleidoscope_sd(vec2 uv, float wp, float max_front) {
	vec2 rel = (uv - style_wave_origin) * vec2(2.133333, 1.0);
	float r = length(rel);
	float ang = safe_atan(rel.y, rel.x);
	float spin_ang = ang + wp * 0.58;

	float rosette = (cos(8.0 * spin_ang) + 0.45 * cos(16.0 * spin_ang)) * 0.042;
	float lancet_cusp = abs(sin(8.0 * spin_ang)) * 0.016;
	float filigree_n = (vg_vnoise(rel * 11.0 - vec2(wp * 2.2, 0.0)) - 0.5) * 0.022;

	float front = wp * max_front;
	return r - (front + rosette + lancet_cusp + filigree_n);
}

// Fine Character-Cell Stepped ANSI Scanline Compilation SDF (pixel-locked twin of journey_sky_backdrop.gdshader!):
// Advances across the cathedral in razor-sharp 256x80 character-row/column steps with block & row stagger.
float eval_corridor_ascii_compile_sd(vec2 uv, float wp_live, float max_front) {
	vec2 grid = vec2(256.0, 80.0);
	vec2 cell = floor(uv * grid);
	vec2 q_uv = (cell + 0.5) / grid;
	vec2 q_rel = (q_uv - style_wave_origin) * vec2(2.133333, 1.0);
	float r_q = length(q_rel);
	float cell_lag = (vg_hash21(cell + vec2(7.3, 19.1)) - 0.5) * 0.022;
	float block_lag = (vg_hash21(vec2(floor(cell.x * 0.25), cell.y)) - 0.5) * 0.024;
	float row_lag = (vg_hash21(vec2(cell.y, 4.3)) - 0.5) * 0.042;
	float front = wp_live * max_front;
	return r_q - (front + cell_lag + block_lag + row_lag);
}

// 6-Blade Hexagonal Camera Shutter / Optical Aperture Iris SDF (pixel-locked twin of journey_sky_backdrop.gdshader!):
// Sweeps a crisp mechanical 35mm lens aperture outward from the Boss origin to snap fantasy straight into reality.

//     with translucent wet-paper soak ring, charred-sumi splash crest, feibai bristles & cinnabar embers!
//   - Picasso Cubism (entering OR exiting to painterly): razor-sharp geometric prismatic shatter wave.
//   - Collage (entering OR exiting to painterly): physical hand-torn scrapbook-paper wave.
//   - Painterly styles: silky swirling impasto brushstroke wave.
vec3 sample_corridor_with_radial_wave(
	vec2 uv,
	float t,
	float progress,
	float surge,
	float is_floor,
	float floor_depth,
	out vec2 flow_dir,
	out float coh,
	out float paint_order,
	out float wave_target_mask
) {
	bool wave_on = (style_wave_active > 0.005 && prev_style_has_tex > 0.5);

	float wp = 0.0;
	vec2 rel = vec2(0.0);
	float r = 0.0;
	float ang = 0.0;
	vec2 radial_dir = vec2(1.0, 0.0);
	float max_front = 1.0;

	bool target_is_ascii = false;
	bool target_is_maximalist = false;
	bool target_is_aero = false;
	bool target_is_ink = false;
	bool target_is_picasso = false;
	bool target_is_collage = false;
	bool use_ascii_wave = false;
	bool use_maximalist_wave = false;
	bool use_aero_wave = false;
	bool use_inkwash_wave = false;
	bool use_picasso_wave = false;
	bool use_collage_wave = false;
	float wave_env = 0.0;

	float sd = 0.0;
	float target_mask = 1.0;
	vec2 sample_uv = uv;
	float wp_live = 0.0;
	float frame_idx = 0.0;
	float crest = 0.0;
	float trailing_wake = 0.0;
	float halo = 0.0;

	flow_dir = vec2(1.0, 0.0);
	coh = 0.5;
	paint_order = 1.0;
	wave_target_mask = 1.0;

	// Phase A: compute wave signed distance, blend mask, and refracted UV without duplicating world samplers.
	// Keeping exactly 1 target and 1 previous sampler call avoids 33x function inlining blowup in D3D12 DXIL compilation.
	if (wave_on) {
		wp = clamp(style_wave_progress, 0.0, 1.0);
		rel = (uv - style_wave_origin) * vec2(2.133333, 1.0);
		r = length(rel);
		ang = (r > 0.0001) ? atan(rel.y, rel.x) : 0.0;
		radial_dir = (r > 0.0001) ? (rel / r) : vec2(1.0, 0.0);

		float max_dx = max(style_wave_origin.x, 1.0 - style_wave_origin.x) * 2.133333;
		float max_dy = max(style_wave_origin.y, 1.0 - style_wave_origin.y);
		max_front = sqrt(max_dx * max_dx + max_dy * max_dy) + 0.24;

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
		use_ascii_wave = !sdf_force_starry && (sdf_use_prev ? prev_is_ascii : (target_is_ascii || (style_motion_mode < 0.5 && prev_is_ascii)));
		use_maximalist_wave = !sdf_force_starry && !use_ascii_wave && (sdf_use_prev ? prev_is_maximalist : (target_is_maximalist || (style_motion_mode < 0.5 && prev_is_maximalist)));
		use_aero_wave = !sdf_force_starry && !use_ascii_wave && !use_maximalist_wave && (sdf_use_prev ? prev_is_aero : (target_is_aero || (style_motion_mode < 0.5 && prev_is_aero)));
		use_inkwash_wave = !sdf_force_starry && !use_ascii_wave && !use_maximalist_wave && !use_aero_wave && (sdf_use_prev ? prev_is_ink : (target_is_ink || (style_motion_mode < 0.5 && prev_is_ink)));
		use_picasso_wave = !sdf_force_starry && !use_ascii_wave && !use_maximalist_wave && !use_aero_wave && !use_inkwash_wave && (sdf_use_prev ? prev_is_picasso : (target_is_picasso || (style_motion_mode < 0.5 && prev_is_picasso)));
		use_collage_wave = !sdf_force_starry && !use_ascii_wave && !use_maximalist_wave && !use_aero_wave && !use_inkwash_wave && !use_picasso_wave && (sdf_use_prev ? prev_is_collage : (target_is_collage || (style_motion_mode < 0.5 && prev_is_collage)));
		wave_env = smoothstep(0.0, 0.04, wp) * (1.0 - smoothstep(0.93, 1.0, wp)) * style_wave_active;

		if (use_ascii_wave) {
			// Razor-sharp stepped terminal compiler wave (pixel-locked with sky)
			wp_live = mix(wp, floor(wp * 24.0) / 24.0, 0.34);
			frame_idx = floor(t * 14.0);
			sd = eval_corridor_ascii_compile_sd(uv, wp_live, max_front);
			target_mask = 1.0 - smoothstep(-0.0018, 0.0018, sd);
		} else if (use_maximalist_wave) {
			// 8-fold Gothic kaleidoscope rose-window wave
			sd = eval_corridor_maximalist_kaleidoscope_sd(uv, wp, max_front);
			target_mask = 1.0 - smoothstep(-0.012, 0.012, sd);
			if (abs(sd) < 0.12) {
				float refr_u = sd / 0.036;
				float prism_bend = exp(-(refr_u * refr_u)) * wave_env * (0.0085 * sin(sd * 74.0));
				sample_uv = clamp(uv - radial_dir * vec2(0.46875, 1.0) * prism_bend, vec2(0.001), vec2(0.999));
			}
		} else if (use_aero_wave) {
			// Frutiger Aero soap-bubble & frosted-glass refraction wave
			sd = eval_corr_aero_bubble_sd(uv, wp, max_front);
			target_mask = 1.0 - smoothstep(-0.018, 0.018, sd);
			if (abs(sd) < 0.17) {
				float refr_u = sd / 0.052;
				float lens_bend = exp(-(refr_u * refr_u)) * wave_env * (0.016 * sin(sd * 55.0));
				sample_uv = clamp(uv - radial_dir * vec2(0.46875, 1.0) * lens_bend, vec2(0.001), vec2(0.999));
			}
		} else if (use_inkwash_wave) {
			// Capillary xuan-paper ink-bleed wave
			sd = eval_inkwash_bleed_sd(uv, wp, max_front);
			target_mask = 1.0 - smoothstep(-0.020, 0.020, sd);
		} else if (use_picasso_wave) {
			// Synthetic Cubism geometric prism shatter wave
			wp_live = mix(wp, floor(wp * 11.0) / 11.0, 0.36);
			frame_idx = floor(t * 9.0);
			sd = eval_picasso_prism_sd(uv, wp_live, max_front);
			target_mask = 1.0 - smoothstep(-0.004, 0.004, sd);
		} else if (use_collage_wave) {
			// Physical hand-torn collage paper-theatre wave (13-FPS stop-motion cadence, zero neon glow)
			wp_live = mix(wp, floor(wp * 13.0) / 13.0, 0.34);
			frame_idx = floor(t * 7.0);
			sd = eval_collage_tear_sd(uv, wp_live, max_front);
			target_mask = 1.0 - smoothstep(-0.0045, 0.0045, sd);
		} else {
			// Standard painterly brushstroke radial wave (non-collage styles)
			float undul = sin(ang * 5.0 + wp * 4.5) * 0.048
			            + cos(ang * 9.0 - wp * 6.0) * 0.024;
			float bristle_coarse = (vg_vnoise(uv * vec2(18.0, 9.0) - radial_dir * wp * 3.2) - 0.5) * 0.085;
			float bristle_fine = (vg_vnoise(uv * vec2(38.0, 19.0) - radial_dir * wp * 5.4) - 0.5) * 0.036;
			float front = wp * max_front;
			sd = r - (front + undul + bristle_coarse + bristle_fine);
			float feather = 0.045 + 0.025 * (1.0 - wp);
			target_mask = 1.0 - smoothstep(-feather, feather, sd);
			crest = exp(-sd * sd * 92.0) * wave_env;
			trailing_wake = exp(-sd * sd * 14.0) * (1.0 - smoothstep(-0.02, 0.06, sd)) * wave_env;
			halo = exp(-sd * sd * 24.0) * wave_env;
			sample_uv = clamp(uv - radial_dir * vec2(0.46875, 1.0) * crest * 0.017, vec2(0.001), vec2(0.999));
		}
		wave_target_mask = target_mask;
	}

	// Phase B: single unified 8-style sampler call inside a wave-uniform loop (1 inlined copy total).
	vec3 next_col = vec3(0.0);
	vec3 prev_col = vec3(0.0);
	int pass_limit = wave_on ? 2 : 1;
	for (int pass_idx = 0; pass_idx < 2; pass_idx++) {
		if (pass_idx >= pass_limit) {
			break;
		}
		bool use_prev = (pass_idx == 1);
		if ((!use_prev && target_mask <= 0.002) || (use_prev && target_mask >= 0.998)) {
			continue;
		}
		vec2 p_dir = vec2(1.0, 0.0);
		float p_coh = 0.5;
		float p_ord = 1.0;
		vec3 sampled = sample_style_corridor_flowing(
			use_prev, sample_uv, t, progress, surge, is_floor, floor_depth, p_dir, p_coh, p_ord
		);
		if (use_prev) {
			prev_col = sampled;
		} else {
			next_col = sampled;
			flow_dir = p_dir;
			coh = p_coh;
			paint_order = p_ord;
		}
	}
	if (!wave_on) {
		return next_col;
	}
	vec3 col = (target_mask >= 0.998)
		? next_col
		: ((target_mask <= 0.002) ? prev_col : mix(prev_col, next_col, target_mask));

	// Phase C: frontier collar / rim / shadow overlay (strictly band-guarded per style so ~90%+ pixels skip collar ALU!).
	if (wave_env > 0.002) {
		if (use_ascii_wave) {
			if (abs(sd) < 0.085) {
			vec2 cell_id = floor(uv * vec2(256.0, 80.0));
			float cell_rnd = vg_hash21(cell_id + vec2(frame_idx * 0.41, 7.9));
			float spark_rnd = vg_hash21(cell_id + vec2(frame_idx * 0.73, 23.7));
			float scan_slice = 0.50 + 0.50 * step(0.32, fract(uv.y * 80.0));
			float scan_line = 0.80 + 0.20 * sin(uv.y * 960.0 * 1.15 - t * 18.0);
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
				float swirl_n = vg_vnoise(rel * 15.0 - vec2(t * 2.8, 0.0));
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
			vec3 jewel_col = maximalist_corr_jewel_prism(petal_id * 0.21 + wp * 0.42);
			float glint_n = vg_vnoise(vec2(spin_ang * 18.0, r * 26.0 - t * 1.5));
			float c_a = abs(vg_vnoise(vec2(spin_ang * 12.0, r * 22.0 - t * 1.1)) - 0.5);
			float c_b = abs(vg_vnoise(vec2(spin_ang * 18.0 + 3.1, r * 30.0 + t * 0.8)) - 0.5);
			float caustic_lace = 1.0 - smoothstep(0.02, 0.17, min(c_a, c_b));
			vec3 shoulder = max(vec3(1.0) - col * 0.58, vec3(0.20));

			if (target_is_maximalist) {
				// 1. Subtle beveled bronze shadow right ahead of the slender gold filigree hairline
				float bevel_ahead = smoothstep(-0.002, 0.008, sd) * (1.0 - smoothstep(0.014, 0.040, sd)) * wave_env;
				col = mix(col, col * vec3(0.76, 0.72, 0.80), bevel_ahead * 0.34);

				// 2. Ethereal translucent stained-glass prism caustics wake (0.18..0.34 blend so painted corridor breathes!)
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
				float fleck_n = vg_vnoise(vec2(spin_ang * 42.0, r * 54.0 - t * 2.2));
				float fleck = exp(-(rim_core_u * rim_core_u)) * smoothstep(0.74, 0.94, fleck_n) * wave_env;
				col += ivory_spark * shoulder * (pinpoint * 0.92 + fleck * 0.55);
			} else {
				// Exiting Maximalist -> Starry Night: translucent crystal stained-glass veil parts outward as starry oil blooms!
				float out_wake = smoothstep(0.003, 0.014, sd) * (1.0 - smoothstep(0.028, 0.070, sd)) * wave_env;
				vec3 glass_glaze = mix(
					col * (0.88 + 0.28 * jewel_col) + jewel_col * shoulder * (0.18 + 0.20 * caustic_lace),
					dark_bronze_came,
					spoke_came * 0.34
				);
				col = mix(col, glass_glaze, clamp(0.18 + 0.12 * caustic_lace, 0.18, 0.30) * out_wake);

				float oil_crest = smoothstep(-0.074, -0.018, sd) * (1.0 - smoothstep(-0.010, 0.006, sd)) * wave_env;
				float swirl_n = vg_vnoise(rel * 15.0 - vec2(t * 2.8, 0.0));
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
			vec3 irid_prism = aero_corr_iridescent(ang * 0.48 - wp * 1.45 + sd * 6.0);
			float caustic_n = vg_vnoise(rel * 22.0 + vec2(t * 1.1, -t * 0.75));
			float glint_n = vg_vnoise(vec2(ang * 18.0 + wp * 4.8, r * 26.0 - t * 1.6));
			vec3 shoulder = max(vec3(1.0) - col * 0.56, vec3(0.20));

			if (target_is_aero) {
				// 1. Frosted liquid-glass halo right ahead of the advancing soap-bubble meniscus
				float frost_ahead = smoothstep(-0.004, 0.018, sd) * (1.0 - smoothstep(0.030, 0.090, sd)) * wave_env;
				vec3 frosted = mix(col, vec3(0.76, 0.96, 1.00), 0.34 + 0.16 * caustic_n);
				col = mix(col, frosted, frost_ahead * 0.62);

				// 2. Thin-film iridescent rainbow chromatic wake trailing directly inside the bubble rim
				float prism_wake = smoothstep(-0.088, -0.028, sd) * (1.0 - smoothstep(-0.010, 0.010, sd)) * wave_env;
				col = mix(col, mix(col + irid_prism * shoulder * 0.58, irid_prism, 0.34), prism_wake * 0.84);

				// 3. Glossy bright white-cyan soap-bubble membrane specular crest at sd = 0
				float mem_u = sd / 0.020;
				float membrane_crest = exp(-(mem_u * mem_u)) * (0.76 + 0.24 * caustic_n) * wave_env;
				col = mix(col, bubble_white, membrane_crest * 0.88);

				// 4. Sparkling cyan-iridescent lens glints popping around the bubble membrane
				float gl_u = (sd + 0.006) / 0.018;
				float glints = exp(-(gl_u * gl_u)) * smoothstep(0.60, 0.85, glint_n) * wave_env;
				col += mix(bubble_white, irid_prism, 0.42) * shoulder * glints * 0.82;
			} else {
				// Exiting Aero -> Starry Night: soap-bubble shell pops outward while cobalt-gold starry oil blooms inside!
				float shell_out = smoothstep(0.002, 0.024, sd) * (1.0 - smoothstep(0.036, 0.090, sd)) * wave_env;
				col = mix(col, mix(irid_prism, bubble_white, 0.35), shell_out * 0.68);

				float oil_crest = smoothstep(-0.082, -0.020, sd) * (1.0 - smoothstep(-0.012, 0.008, sd)) * wave_env;
				float swirl_n = vg_vnoise(rel * 15.0 - vec2(t * 2.8, 0.0));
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
			vec3 sumi_ink = vec3(0.078, 0.090, 0.110);     // #14171C charred sumi ink crest
			vec3 feibai_ivory = vec3(0.953, 0.925, 0.867); // #F3ECDD flying-white bristles
			vec3 cinnabar = vec3(0.776, 0.180, 0.133);     // #C62E22 vermilion seal embers

			float cap_grain = vg_vnoise(rel * 30.0 + vec2(t * 0.35, -t * 0.25));
			float bristle_n = vg_vnoise(vec2(ang * 16.0 + wp * 4.2, r * 24.0 - t * 1.4));
			float ember_n = vg_vnoise(rel * 19.0 + vec2(t * 1.6, -t * 1.1));

			if (target_is_ink) {
				// 1. Soft watery wet-paper translucent soak ring ahead of the ink front
				float wet_soak = smoothstep(-0.004, 0.018, sd) * (1.0 - smoothstep(0.028, 0.088, sd)) * wave_env;
				float wet_luma = dot(col, vec3(0.299, 0.587, 0.114));
				vec3 soaked = mix(col, vec3(wet_luma) * vec3(0.85, 0.84, 0.80), 0.44) * 0.78;
				col = mix(col, soaked, wet_soak * (0.64 + 0.36 * cap_grain));

				// 2. Rich charred-sumi splash crest bleeding organically along the capillary frontier
				float ink_u = (sd + 0.010) / 0.030;
				float ink_crest = exp(-(ink_u * ink_u)) * (0.60 + 0.40 * cap_grain) * wave_env;
				col = mix(col, sumi_ink, ink_crest * 0.86);

				// 3. Expressive feibai flying-white bristle streaks right inside the ink crest
				float feibai_zone = smoothstep(-0.074, -0.036, sd) * (1.0 - smoothstep(-0.018, 0.004, sd)) * wave_env;
				float feibai_mask = feibai_zone * smoothstep(0.46, 0.78, bristle_n);
				col = mix(col, feibai_ivory, feibai_mask * 0.82);

				// 4. Flickering cinnabar-vermilion seal embers right along the wet ink lip
				float emb_u = (sd + 0.003) / 0.022;
				float ember_band = exp(-(emb_u * emb_u)) * smoothstep(0.62, 0.84, ember_n) * wave_env;
				col = mix(col, cinnabar, ember_band * 0.88);
			} else {
				// Exiting InkWash -> Starry Night: swirling cobalt & gold paint breaks outward from inside the wet ink veil!
				float veil_soak = smoothstep(0.002, 0.024, sd) * (1.0 - smoothstep(0.036, 0.092, sd)) * wave_env;
				col = mix(col, sumi_ink, veil_soak * 0.70 * (0.62 + 0.38 * cap_grain));

				float oil_crest = smoothstep(-0.082, -0.020, sd) * (1.0 - smoothstep(-0.012, 0.008, sd)) * wave_env;
				float swirl_n = vg_vnoise(rel * 15.0 - vec2(t * 2.8, 0.0));
				vec3 oil_rim = mix(style_wave_glow_color, style_wave_crest_color, smoothstep(0.28, 0.74, swirl_n));
				vec3 oil_shoulder = max(vec3(1.0) - col * 0.58, vec3(0.18));
				col = mix(col, col + oil_rim * oil_shoulder * 0.78, oil_crest * 0.78);

				float emb_u = sd / 0.020;
				float ember_band = exp(-(emb_u * emb_u)) * smoothstep(0.58, 0.82, ember_n) * wave_env;
				col = mix(col, cinnabar, ember_band * 0.76);
			}
			}
		} else if (use_picasso_wave) {
			// Widen shadow band near wave origin (r < 0.15) for discontinuous shard_lag (0.095) + poly_ridge angular jump.
			float pic_sh_band = (r < 0.15) ? 0.34 : 0.20;
			vec3 ink_black = vec3(0.075, 0.082, 0.105);

			if (target_is_picasso) {
				// 1. Hard geometric plane drop shadow cast onto outgoing corridor
				if (sd >= 0.0 && sd < pic_sh_band) {
					float sd_sh = eval_picasso_prism_sd(uv - vec2(0.007, 0.013), wp_live, max_front);
					float cast_sh = (1.0 - smoothstep(-0.004, 0.042, sd_sh)) * wave_env;
					col *= 1.0 - cast_sh * 0.58;
				}
				if (sd > -0.078 && sd < 0.018) {
					// 2. Bold Synthetic Cubism color-plane prism collar (-0.062 .. -0.009)
					float in_collar = smoothstep(-0.064, -0.056, sd) * (1.0 - smoothstep(-0.012, -0.006, sd)) * wave_env;
					if (in_collar > 0.005) {
						vec3 facet_col = sample_picasso_collar_swatch(uv, ang, frame_idx);
						col = mix(col, facet_col, in_collar * 0.94);
					}

					// 3. Razor-sharp charcoal architectural borders flanking the advancing cubist prism belt!
					float outer_ink = (1.0 - smoothstep(0.003, 0.011, abs(sd + 0.003))) * wave_env;
					float inner_ink = (1.0 - smoothstep(0.002, 0.008, abs(sd + 0.060))) * wave_env;
					col = mix(col, ink_black, clamp(outer_ink + inner_ink * 0.85, 0.0, 1.0) * 0.95);
				}
			} else {
				// Exiting Picasso -> Starry Night: geometric facets shatter open to reveal swirling oil sky/stone!
				if (sd <= 0.0 && sd > -pic_sh_band) {
					float sd_sh = eval_picasso_prism_sd(uv - vec2(0.007, 0.013), wp_live, max_front);
					float inner_sh = smoothstep(-0.038, 0.004, sd_sh) * wave_env;
					col *= 1.0 - inner_sh * 0.54;
				}
				if (sd > -0.018 && sd < 0.068) {
					float out_collar = smoothstep(0.006, 0.012, sd) * (1.0 - smoothstep(0.050, 0.058, sd)) * wave_env;
					if (out_collar > 0.005) {
						vec3 facet_col = sample_picasso_collar_swatch(uv, ang, frame_idx);
						col = mix(col, facet_col, out_collar * 0.92);
					}

					float fracture_ink = (1.0 - smoothstep(0.003, 0.011, abs(sd - 0.003))) * wave_env;
					col = mix(col, ink_black, fracture_ink * 0.95);
				}
			}
		} else if (use_collage_wave) {
			// Physical top-left stage light drop shadow (widen guard near origin for patch_lag 0.088 + deckle + facet jump).
			float col_sh_band = (r < 0.15) ? 0.36 : 0.24;

			if (target_is_collage) {
				// 1. Dark sepia drop shadow cast ONTO old Starry Night right outside the overhanging torn paper!
				if (sd >= 0.0 && sd < col_sh_band) {
					float sd_sh = eval_collage_tear_sd(uv - vec2(0.006, 0.013), wp_live, max_front);
					float cast_shadow = (1.0 - smoothstep(-0.004, 0.038, sd_sh)) * wave_env;
					col *= 1.0 - cast_shadow * 0.62;
				}
				if (sd > -0.095 && sd < 0.018) {
					float pulp_jitter = (vg_vnoise(uv * vec2(92.0, 46.0)) - 0.5) * 0.009;
					float collar_jitter = (vg_vnoise(uv * vec2(32.0, 16.0) + vec2(9.4, 3.1)) - 0.5) * 0.024;
					float fiber_grain = (vg_hash21(floor(uv * vec2(620.0, 290.0)) + vec2(frame_idx * 13.1, 4.7)) - 0.5) * 0.06;
					vec3 pulp_col = vec3(0.935, 0.895, 0.785) + vec3(fiber_grain);

					// 2. Stepped overlapping scrapbook collar glued right inside the advancing tear (-0.056 .. -0.012)!
					float collar_w = 0.050 + collar_jitter;
					float in_collar = smoothstep(-collar_w - 0.004, -collar_w + 0.004, sd) * (1.0 - smoothstep(-0.011, -0.005, sd)) * wave_env;
					// Subtle shadow cast by the scrapbook collar onto the newly revealed Collage corridor behind it!
					float collar_inner_shadow = smoothstep(-collar_w - 0.022, -collar_w - 0.002, sd) * (1.0 - smoothstep(-collar_w - 0.002, -collar_w + 0.004, sd)) * wave_env;
					col *= 1.0 - collar_inner_shadow * 0.40;
					if (in_collar > 0.005) {
						vec3 swatch = sample_scrapbook_collar_swatch(uv, ang, sd + collar_w, frame_idx);
						// Inner 2.5px raw cream deckle lip on the trailing edge of the glued scrapbook collar too!
						float inner_pulp = smoothstep(-collar_w - 0.003, -collar_w + 0.003, sd) * (1.0 - smoothstep(-collar_w + 0.005, -collar_w + 0.011, sd));
						swatch = mix(swatch, pulp_col, inner_pulp * 0.88);
						col = mix(col, swatch, in_collar);
					}

					// 3. Exposed raw torn cotton-paper pulp deckle edge right along the cutting frontier (-0.014 .. +0.004)!
					float deckle_pulp = smoothstep(-0.015 + pulp_jitter, -0.008 + pulp_jitter, sd)
					                  * (1.0 - smoothstep(0.001 + pulp_jitter * 0.4, 0.005 + pulp_jitter * 0.4, sd)) * wave_env;
					col = mix(col, pulp_col, deckle_pulp * 0.96);

					// 4. Translucent aged masking-tape tabs bridging across the scrapbook collar at 9 angular tabs!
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
				// Exiting Collage -> Starry Night: Collage cardstock rips open & curls back, casting a dark
				// paper overhang shadow INWARD onto the revealed Starry Night oil canvas underneath!
				if (sd <= 0.0 && sd > -col_sh_band) {
					float sd_sh = eval_collage_tear_sd(uv - vec2(0.006, 0.013), wp_live, max_front);
					float inner_shadow = smoothstep(-0.036, 0.004, sd_sh) * wave_env;
					col *= 1.0 - inner_shadow * 0.58;
				}
				if (sd > -0.018 && sd < 0.072) {
					float pulp_jitter = (vg_vnoise(uv * vec2(92.0, 46.0)) - 0.5) * 0.009;
					float collar_jitter = (vg_vnoise(uv * vec2(32.0, 16.0) + vec2(9.4, 3.1)) - 0.5) * 0.024;
					float fiber_grain = (vg_hash21(floor(uv * vec2(620.0, 290.0)) + vec2(frame_idx * 13.1, 4.7)) - 0.5) * 0.06;
					vec3 pulp_col = vec3(0.935, 0.895, 0.785) + vec3(fiber_grain);

					// Torn scrapbook backing collar on the receding Collage paper edge (+0.012 .. +0.054)
					float collar_w = 0.046 + collar_jitter;
					float out_collar = smoothstep(0.006, 0.012, sd) * (1.0 - smoothstep(collar_w - 0.004, collar_w + 0.004, sd)) * wave_env;
					if (out_collar > 0.005) {
						vec3 swatch = sample_scrapbook_collar_swatch(uv, ang, collar_w - sd, frame_idx);
						float outer_pulp = smoothstep(collar_w - 0.011, collar_w - 0.005, sd) * (1.0 - smoothstep(collar_w - 0.003, collar_w + 0.003, sd));
						swatch = mix(swatch, pulp_col, outer_pulp * 0.85);
						col = mix(col, swatch, out_collar);
					}

					// Raw cream torn cotton-paper pulp lip along the tearing edge (-0.003 .. +0.014)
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
	float vg_p = clamp(van_gogh_progress, 0.0, 1.0);
	float vg_s = clamp(van_gogh_surge, 0.0, 1.0);
	bool wave_on = (style_wave_active > 0.005 && prev_style_has_tex > 0.5);
	bool any_full_world = (style_full_world > 0.5) || (wave_on && style_prev_full_world > 0.5);
	bool skip_base_tex = (style_full_world > 0.5) && (!wave_on || style_prev_full_world > 0.5);

	float tex_a = 1.0;
	if (!skip_base_tex) {
		tex_a = texture(TEXTURE, UV).a;
		if (tex_a < 0.004 && !any_full_world) {
			discard;
		}
	}

	float t = (time_sec >= 0.0 ? time_sec : TIME) + time_offset;
	float is_floor = smoothstep(horizon_y - 0.020, horizon_y + 0.045, UV.y);
	float floor_depth = clamp((UV.y - horizon_y) / max(1.0 - horizon_y, 0.01), 0.0, 1.0);
	float ui_bottom_calm = 1.0 - smoothstep(0.84, 0.98, UV.y) * 0.24;

	vec2 vg_flow_dir = vec2(1.0, 0.0);
	float vg_coh = 0.5;
	float vg_paint_order = 1.0;
	float vg_wave_mask = 1.0;
	vec3 vg_oil_wall = sample_corridor_with_radial_wave(
		UV, t, vg_p, vg_s, is_floor, floor_depth, vg_flow_dir, vg_coh, vg_paint_order, vg_wave_mask
	);

	float out_alpha = wave_on
		? mix(mix(tex_a, 1.0, style_prev_full_world), mix(tex_a, 1.0, style_full_world), vg_wave_mask)
		: mix(tex_a, 1.0, style_full_world);
	if (out_alpha < 0.004) {
		discard;
	}
	COLOR = vec4(clamp(vg_oil_wall * ui_bottom_calm, vec3(0.0), vec3(1.0)), out_alpha);
}
