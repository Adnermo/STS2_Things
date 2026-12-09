shader_type canvas_item;
render_mode unshaded;

// Refined high-performance dynamic mood ambient lighting + hardware-mipmapped floor-projected arch light pools
// + Living Van Gogh oil-painted cathedral transformation for Act 3 "Journey" (征程) corridors.
// Upgrades:
//   - Full-oil fast-path skips ALL stone mood/floor/lantern shading at Stage 3 (>50% fragment ALU savings!)
//   - Dawn vs Sunset cool/warm ambient separation (crisp rose-peach morning vs molten amber sunset)
//   - Soft highlight shoulder on stone wall sconces (zero white-clipped stone halos at midnight)
//   - Refined Noon & Midnight zenith window-pool depth so high-sun & full-moon never flatten out
//   - Van Gogh museum-grade figure-ground staging: luminous upper arches + rich calm Prussian-cobalt combat floor
//     with zero-cost impasto ridge relief, filmic lantern highlight shoulder, and crisp anisotropic bristle frontier!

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

float periodic_cloud_pulse(float x, float t) {
	float w1 = sin(x * TAU - t * 0.65);
	float w2 = sin(x * TAU * 2.0 - t * 1.05 + 1.7);
	return 0.84 + 0.16 * (0.65 * w1 + 0.35 * w2);
}

float sample_floor_mask_chained_lod(vec2 p, float lod) {
	float py = clamp(p.y, 0.02, horizon_y);
	if (p.x >= 0.0 && p.x <= 1.0) {
		return textureLod(window_mask, vec2(clamp(p.x, 0.002, 0.998), py), lod).r;
	}
	if (p.x < 0.0 && p.x >= -1.0 && has_left_mask > 0.5) {
		return textureLod(left_window_mask, vec2(clamp(p.x + 1.0, 0.002, 0.998), py), lod).r;
	}
	if (p.x > 1.0 && p.x <= 2.0 && has_right_neighbor > 0.5) {
		return textureLod(right_window_mask, vec2(clamp(p.x - 1.0, 0.002, 0.998), py), lod).r;
	}
	return 0.0;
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

float realism_vnoise(vec2 p) {
	if (realism_has_noise_lut > 0.5) {
		vec2 i = floor(p);
		vec2 f = fract(p);
		vec2 u = f * f * (3.0 - 2.0 * f);
		return texture(realism_noise_lut, (i + u + 0.5) * 0.00390625).r;
	}
	return vg_vnoise(p);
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

// Asymmetric C1-wrap-safe swash & breaker envelope synchronized to NRealismTheatreStage.cs
// (0.0 with zero derivative at both p=0 and p=1 -> zero wrap blink; edge0 < edge1 strict for GLES3!)
float realism_swash_env(float p, out float rush, out float impact_pk, out float life) {
	float up = smoothstep(0.02, 0.24, p);
	float dn = 1.0 - smoothstep(0.30, 0.94, p);
	float e = clamp(up * dn, 0.0, 1.0);
	float env = (e > 0.0001) ? mix(e, sqrt(max(e, 0.00001)), 0.42) : 0.0;
	rush = smoothstep(0.02, 0.14, p) * (1.0 - smoothstep(0.16, 0.36, p));
	impact_pk = smoothstep(0.03, 0.13, p) * (1.0 - smoothstep(0.15, 0.34, p));
	life = smoothstep(0.01, 0.12, p) * (1.0 - smoothstep(0.72, 0.96, p));
	return env;
}

// 2-octave rotated value noise for organic wave domain warping & soft surf breakup (grid-free!)
float realism_fbm2(vec2 p) {
	float v = realism_vnoise(p) * 0.64;
	p = vec2(p.x * 0.80 - p.y * 0.60, p.x * 0.60 + p.y * 0.80) * 2.04 + vec2(17.3, 31.7);
	v += realism_vnoise(p) * 0.36;
	return v;
}

// 4-octave rotated choppy ocean fBM (3-4-5 orthonormal rotation per octave -> zero grid alignment!)
float realism_fbm4(vec2 p) {
	float v = realism_vnoise(p) * 0.500;
	p = vec2(p.x * 0.80 - p.y * 0.60, p.x * 0.60 + p.y * 0.80) * 2.03 + vec2(13.7, 29.1);
	v += realism_vnoise(p) * 0.265;
	p = vec2(p.x * 0.80 - p.y * 0.60, p.x * 0.60 + p.y * 0.80) * 2.05 + vec2(41.2, 11.9);
	v += realism_vnoise(p) * 0.145;
	p = vec2(p.x * 0.80 - p.y * 0.60, p.x * 0.60 + p.y * 0.80) * 2.02 + vec2(7.9, 53.4);
	v += realism_vnoise(p) * 0.090;
	return v;
}

// Stretched cellular ridged foam-webbing (aerated lacy North Atlantic spume net over dark teal water!)
float realism_spume_web(vec2 p) {
	float n0 = 1.0 - abs(2.0 * realism_vnoise(p) - 1.0);
	vec2 p1 = vec2(p.x * 0.80 - p.y * 0.60, p.x * 0.60 + p.y * 0.80) * 2.18 + vec2(19.4, 8.6);
	float n1 = 1.0 - abs(2.0 * realism_vnoise(p1) - 1.0);
	return clamp(n0 * n0 * 0.58 + (n0 * n1) * 0.42, 0.0, 1.0);
}

// Guard mask protecting the unmasked thin lighthouse finial tip above y = 0.068 from sky advection bleed
float realism_spire_guard(vec2 p) {
	return smoothstep(0.270, 0.281, p.x) * (1.0 - smoothstep(0.301, 0.312, p.x))
	     * smoothstep(0.042, 0.055, p.y) * (1.0 - smoothstep(0.081, 0.096, p.y));
}

// Two-tier catadioptric Fresnel volumetric Mie scatter lobe (tight tungsten core + wide soft rain-mist halo)
float realism_fresnel_beam_eval(float along, float perp, float abs_sx, float rain_mist, out float halo_val) {
	float reach_k = 1.02 / max(abs_sx, 0.34);
	float start_fade = smoothstep(0.008, 0.044, along);
	// Tier 1: tighter collimated warm tungsten Fresnel core shaft
	float core_w = 0.011 + along * 0.088;
	float core_u = perp / core_w;
	float core = exp(-(core_u * core_u) * 1.95) * exp(-along * reach_k * 0.92) * start_fade * rain_mist;
	// Tier 2: wider atmospheric rain-mist Mie scatter halo
	float halo_w = 0.024 + along * 0.225;
	float halo_u = perp / halo_w;
	halo_val = exp(-(halo_u * halo_u) * 1.25) * exp(-along * reach_k * 1.24) * start_fade * (0.72 + 0.28 * rain_mist);
	return core;
}

// Evaluates one surging translucent seawater swash sheet as an exact scalar-transmittance affine
// Porter-Duff operator (`output_col = out_k * input_col + out_p`) so both B-over-A and A-over-B
// composite orders can be blended from at most 1 evaluation per train (eliminates duplicate 4x loop!).
float realism_eval_swash_train(
	bool use_prev,
	vec2 uv,
	vec3 style_tint,
	float spd_t,
	float surge,
	float on_shelf,
	float front_y,
	float env,
	float reach_max,
	float rush,
	float retreat,
	float life,
	float seed_off,
	float strength,
	out float out_k,
	out vec3 out_p
) {
	out_k = 1.0;
	out_p = vec3(0.0);
	if (life <= 0.002 || on_shelf <= 0.002) {
		return 0.0;
	}
	float d = front_y - uv.y;
	if (d < -0.0055) {
		return 0.0;
	}

	// Grounding contact shadow directly ahead of the advancing foam lip on the wet dark basalt
	float sh_ahead = smoothstep(-0.0046, -0.0012, d) * (1.0 - smoothstep(-0.0008, 0.0012, d))
	               * life * on_shelf * (0.45 + 0.55 * rush);
	float k = 1.0 - sh_ahead * 0.28 * strength;
	vec3 p = vec3(0.0);

	float sm = smoothstep(-0.0016, 0.0022, d) * on_shelf * life;
	if (sm <= 0.001) {
		out_k = k;
		return 0.0;
	}

	// Subtle refracted wet basalt & lighthouse reflection sliding beneath the moving seawater sheet
	vec2 refr_uv = clamp(
		uv + vec2(
			sin(uv.y * 240.0 + spd_t * 4.2 + seed_off) * 0.00085,
			clamp(d * 0.10 - rush * 0.0022, -0.0035, 0.0035)
		),
		vec2(0.001),
		vec2(0.999)
	);
	vec3 under_col = sample_corr_tex(use_prev, refr_uv).rgb * style_tint * 0.78;

	// Glassy cold Atlantic slate-teal translucent water body reflecting overcast storm sky
	float body_span = max(reach_max * max(env, 0.16), 0.008);
	float body_grad = clamp(d / body_span, 0.0, 1.0);
	float sheet_rip = realism_vnoise(vec2(uv.x * 64.0 + spd_t * 0.95 + seed_off, (uv.y - env * reach_max * 0.65) * 155.0));
	vec3 water_tint = mix(
		vec3(0.265, 0.358, 0.364),
		vec3(0.470, 0.545, 0.560),
		smoothstep(0.14, 0.86, body_grad * 0.62 + sheet_rip * 0.46)
	) * style_tint;
	vec3 sheet_base = mix(under_col, water_tint, clamp(0.40 + 0.34 * body_grad + 0.18 * rush, 0.0, 0.85));
	// Glassy pale overcast sky mirror sheen on the thinning retreating seawater sheet
	float thin_film = retreat * (1.0 - body_grad * 0.55) * (0.55 + 0.45 * smoothstep(0.22, 0.78, sheet_rip));
	sheet_base = mix(sheet_base, vec3(0.635, 0.700, 0.725) * style_tint, clamp(thin_film * 0.36, 0.0, 0.38));
	float water_alpha = clamp(sm * (0.28 + 0.34 * env + 0.16 * rush) * strength, 0.0, 0.78);
	float inv_wa = 1.0 - water_alpha;
	k *= inv_wa;
	p = p * inv_wa + sheet_base * water_alpha;

	// Domain-warped high-frequency cellular perforated foam web (advances shoreward on run-up, stretches on retreat!)
	vec2 web_warp = vec2(
		realism_fbm2(vec2(uv.x * 26.0 + seed_off, uv.y * 54.0 - spd_t * 0.22)) - 0.5,
		realism_fbm2(vec2(uv.x * 32.0 + seed_off + 9.1, uv.y * 62.0 + spd_t * 0.18)) - 0.5
	);
	float drain_stretch = 1.0 - 0.34 * retreat;
	vec2 web_uv = vec2(
		uv.x * 68.0 + spd_t * 0.26 + seed_off + web_warp.x * 1.55,
		(uv.y - env * reach_max * 0.74) * 172.0 * drain_stretch + web_warp.y * 1.15
	);
	float fweb = realism_spume_web(web_uv);
	float fweb_hi = realism_spume_web(web_uv * 2.15 + vec2(4.7, -2.9));
	float fweb2 = realism_vnoise(web_uv * 2.65 + vec2(5.3, 1.7));
	float perf_cell = smoothstep(0.28 + 0.18 * retreat, 0.78, fweb * 0.58 + fweb_hi * 0.42);
	float trail_fade = 0.45 + 0.55 * (1.0 - smoothstep(0.004, max(reach_max * 0.96, 0.012), d));
	float web_lo = 0.40 - 0.14 * rush - 0.08 * surge;
	float web_cov = smoothstep(web_lo, 0.80, fweb * 0.56 + fweb_hi * 0.24 + fweb2 * 0.32) * (0.38 + 0.62 * perf_cell);
	float trail_amt = clamp(sm * web_cov * trail_fade * (0.34 + 0.44 * rush + 0.24 * env) * strength, 0.0, 0.82);
	float inv_ta = 1.0 - trail_amt;
	k *= inv_ta;
	p = p * inv_ta + (vec3(0.755, 0.805, 0.822) * style_tint) * trail_amt;

	// Stretched seaward-draining micro-bubble filaments during retreat (dn; monotonic -y drift, zero reversal!)
	if (retreat > 0.01) {
		vec2 dr_uv = vec2(uv.x * 195.0 + seed_off + web_warp.x * 2.2, (uv.y + spd_t * 0.018) * 76.0);
		float dr_fil = realism_spume_web(dr_uv);
		float dr_speck = realism_vnoise(vec2(uv.x * 310.0 + seed_off, (uv.y + spd_t * 0.024) * 145.0));
		float dr_amt = clamp(
			sm * retreat * smoothstep(0.56, 0.88, dr_fil * 0.65 + dr_speck * 0.35)
			* trail_fade * (1.0 - trail_amt * 0.55) * 0.40 * strength,
			0.0,
			0.46
		);
		float inv_da = 1.0 - dr_amt;
		k *= inv_da;
		p = p * inv_da + (vec3(0.805, 0.850, 0.868) * style_tint) * dr_amt;
	}

	// Jagged lacy bright foam leading lip (lip_w ~ 0.006..0.013 UV; thick on rush, beaded on retreat)
	float lip_amt = 0.0;
	if (d < 0.0135) {
		float lip_jit = realism_vnoise(vec2(uv.x * 92.0 - spd_t * 0.36 + seed_off, 9.2));
		float lip_w = 0.0058 + 0.0074 * (0.35 + 0.65 * rush) * (0.58 + 0.42 * lip_jit);
		float lip_band = smoothstep(-0.0012, 0.0018, d) * (1.0 - smoothstep(lip_w * 0.30, lip_w, d));
		if (lip_band > 0.0001) {
			float lip_lace = smoothstep(0.16, 0.68, fweb * 0.50 + fweb_hi * 0.22 + fweb2 * 0.42 + rush * 0.24);
			lip_amt = clamp(lip_band * lip_lace * on_shelf * life * (0.52 + 0.48 * rush + 0.18 * env + 0.14 * surge) * strength, 0.0, 0.94);
			float inv_la = 1.0 - lip_amt;
			k *= inv_la;
			p = p * inv_la + (vec3(0.875, 0.908, 0.925) * style_tint) * lip_amt;
		}
	}

	// Fine bubbling speckle grit directly behind the leading meniscus
	float grit_band = smoothstep(0.0008, 0.0026, d) * (1.0 - smoothstep(0.0055, 0.0125, d));
	if (grit_band > 0.0001) {
		float grit_n = realism_vnoise(vec2(uv.x * 340.0 + web_warp.x * 3.0 + seed_off, (uv.y - env * reach_max * 0.72) * 380.0));
		float grit_amt = clamp(grit_band * smoothstep(0.60, 0.88, grit_n) * on_shelf * life * (0.50 + 0.45 * rush) * strength, 0.0, 0.72);
		float inv_ga = 1.0 - grit_amt;
		k *= inv_ga;
		p = p * inv_ga + (vec3(0.910, 0.938, 0.952) * style_tint) * grit_amt;
	}

	// Crisp 1-2px bright beaded leading meniscus right along the advancing/retreating edge (d ~ 0)
	float meniscus_amt = 0.0;
	float meniscus_band = smoothstep(-0.0005, 0.0007, d) * (1.0 - smoothstep(0.0012, 0.0026, d));
	if (meniscus_band > 0.0001) {
		float bead_n = realism_vnoise(vec2(uv.x * 260.0 + seed_off - spd_t * 0.42, uv.y * 320.0));
		float bead_n2 = realism_vnoise(vec2(uv.x * 420.0 + seed_off * 1.7 + spd_t * 0.25, 14.6));
		float meniscus_bead = smoothstep(0.24 - 0.12 * rush, 0.76, bead_n * 0.60 + bead_n2 * 0.40 + 0.16 * rush);
		meniscus_amt = clamp(meniscus_band * meniscus_bead * on_shelf * life * (0.72 + 0.28 * rush + 0.15 * retreat) * strength, 0.0, 0.96);
		float inv_ma = 1.0 - meniscus_amt;
		k *= inv_ma;
		p = p * inv_ma + (vec3(0.935, 0.956, 0.968) * style_tint) * meniscus_amt;
	}

	out_k = k;
	out_p = p;
	return water_alpha * (1.0 - max(lip_amt, meniscus_amt) * 0.65);
}

// 60 FPS 35mm Documentary Stormy North Atlantic Basalt Coast Corridor Sampler (style_motion_mode == 7.0):
//   - Exact measured packed coordinates (`realism_corridor.png`, 2048x960):
//       * Distant ocean-sky horizon: y = 0.3726
//       * Flat wet basalt shelf horizon: y = 0.5406 (safe above 4P back row 0.574)
//       * White stone lighthouse lantern center: (0.2907, 0.1120), spire tip y = 0.0586
//       * Wet-shelf vertical lighthouse reflection: x = 0.2907, y in [0.541, 0.855]
//   - Baked `realism_corridor_flow.png` (1024x480 RGBA) mask contract:
//       * R = ocean_mask (exact open sea + left cliff surf apron carving tightly around every basalt crag)
//       * G = cliff_impact (signed-distance proximity to jagged basalt headland waterline, x in [0.00, 0.46])
//       * B = rock_lock (solid lock mask on basalt cliffs + coastal grass + white stone lighthouse tower)
//       * A = paint_order (smooth radial transition wave edge jitter)
//   - Shared phase clock locked to `NRealismTheatreStage.cs` C# spray plumes (`SWELL_PERIOD = 4.20`, `OBLIQUE_K = 0.52`):
//       1. Perspective-correct marching North Atlantic groundswells, capillary micro-chop, emerald-teal SSS, spindrift & 3D foam
//       2. Violent cliff-foot breaker slam erupting upward + cascading frothy runoff rivulets & wet-rock Fresnel sheen
//       3. Staggered dual-train shelf-rim breaker slap roll, smooth-blended beaded swash sheets & C1 wet-basalt mirror memory
//       4. Continuous rightward cloud/virga drift, rare 12.6s buried sheet lightning, dual-sided Fresnel beams, cat's-paw puddles & 35mm grain
vec3 sample_realism_corridor(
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
	float ocean_mask = fs.r;
	float cliff_impact = fs.g;
	paint_order = fs.a;
	coh = fs.r;
	flow_dir = vec2(-0.78, 0.14);

	float spd_t = t * flow_spd;
	const float ocean_top_y = 0.3726;
	const float shelf_y = 0.5406;
	const vec2 lh_pos = vec2(0.2907, 0.1120);
	const float SWELL_PERIOD = 4.20;
	const float OBLIQUE_K = 0.52;

	float sky_mask = 1.0 - smoothstep(ocean_top_y - 0.022, ocean_top_y + 0.012, uv.y);
	float shelf_mask = smoothstep(shelf_y - 0.006, shelf_y + 0.014, uv.y);
	float shelf_depth = clamp((uv.y - shelf_y) / (1.0 - shelf_y), 0.0, 1.0);

	// Soft Boss silhouette protection box (x in [0.52, 0.85], y in [0.22, 0.60]) & HP bar calm band (y in [0.67, 0.80])
	float boss_box = smoothstep(0.48, 0.54, uv.x) * (1.0 - smoothstep(0.83, 0.89, uv.x))
	               * smoothstep(0.18, 0.24, uv.y) * (1.0 - smoothstep(0.57, 0.63, uv.y));
	float hp_bar_calm = 1.0 - smoothstep(0.652, 0.680, uv.y) * (1.0 - smoothstep(0.785, 0.818, uv.y)) * 0.76;

	// Pixel-segmented rock & lighthouse lock + tiny finial tip guard above y = 0.068 (ZERO wobble on stone/tower!)
	float spire_guard = smoothstep(0.274, 0.283, uv.x) * (1.0 - smoothstep(0.299, 0.308, uv.x))
	                  * smoothstep(0.044, 0.056, uv.y) * (1.0 - smoothstep(0.080, 0.095, uv.y));
	float rock_lock = clamp(max(fs.b, spire_guard), 0.0, 1.0);
	float cliff_interior_calm = 1.0 - (1.0 - smoothstep(0.32, 0.38, uv.x)) * smoothstep(0.21, 0.26, uv.y);

	// Rotating 7.5s dual-sided warm tungsten lighthouse clock (shared across sea glints, volumetric beams & wet shelf!)
	float beam_theta = spd_t * (TAU / 7.5);
	float beam_sx = sin(beam_theta);
	float beam_cz = cos(beam_theta);
	float facing_flare = smoothstep(-0.18, 0.96, beam_cz);
	float counter_flare = smoothstep(-0.18, 0.96, -beam_cz);

	// Rare subtle buried storm-cloud sheet lightning (T = 12.6s = 3 * SWELL_PERIOD, double-flicker around 3.1s..3.7s, ZERO strobe!)
	float lt_mod = mod(spd_t, SWELL_PERIOD * 3.0);
	float lt_u1 = (lt_mod - 3.14) / 0.095;
	float lt_u2 = (lt_mod - 3.48) / 0.155;
	float lt_flash = clamp(exp(-(lt_u1 * lt_u1)) * 0.74 + exp(-(lt_u2 * lt_u2)), 0.0, 1.0)
	               * smoothstep(2.65, 2.95, lt_mod) * (1.0 - smoothstep(3.92, 4.18, lt_mod));

	// Base photo sample + ultra-calm perspective-aligned foreground rain-ripple micro-refraction below live swash zone
	vec2 uv_off = vec2(0.0);
	if (uv.y > 0.585) {
		float low_calm = smoothstep(0.585, 0.635, uv.y) * (1.0 - smoothstep(0.70, 0.98, shelf_depth) * 0.45) * (0.35 + 0.65 * hp_bar_calm);
		float r_n = realism_vnoise(vec2(uv.x * 42.0 - spd_t * 2.15 + uv.y * 18.0, uv.y * 108.0 + spd_t * 0.95)) - 0.5;
		float r_n2 = realism_vnoise(vec2(uv.x * 74.0 - spd_t * 2.85 - uv.y * 22.0 + 7.3, uv.y * 156.0 + spd_t * 1.25)) - 0.5;
		uv_off += vec2((r_n * 0.65 + r_n2 * 0.35) * 0.00048, (r_n * 0.45 - r_n2 * 0.55) * 0.00038) * low_calm;
	}

	vec2 sample_uv = clamp(uv + uv_off, vec2(0.001), vec2(0.999));
	vec3 col = sample_corr_tex(use_prev, sample_uv).rgb * style_tint;

	// Continuous rightward (+x) storm-cloud & virga drift + scrolling 2-octave density shading + rare buried sheet lightning
	if (sky_mask > 0.005 && rock_lock < 0.98) {
		float cl_w = sky_mask * (1.0 - rock_lock) * (1.0 - rock_lock) * cliff_interior_calm * (1.0 - ocean_mask);
		if (cl_w > 0.002) {
			float alt_par = mix(1.16, 0.52, clamp(uv.y / ocean_top_y, 0.0, 1.0));
			// Dual-phase C1 raised-cosine rightward UV advection (T = 6.30s = 1.5 * SWELL_PERIOD; tower/crags/grass 100% locked!)
			const float CLOUD_PERIOD = 6.30;
			const float DRIFT_SPAN = 0.0125;
			float c_ph0 = fract(spd_t / CLOUD_PERIOD);
			float c_ph1 = fract(c_ph0 + 0.5);
			float c_w0 = 0.5 - 0.5 * cos(c_ph0 * TAU);
			float c_w1 = 1.0 - c_w0;
			float sway_y = sin(spd_t * 0.36 + uv.x * 6.5) * 0.00048 * alt_par;
			float span_x = DRIFT_SPAN * alt_par;
			vec2 c_uv0 = clamp(uv + vec2(-(c_ph0 - 0.5) * span_x, -(c_ph0 - 0.5) * 0.0010 * alt_par + sway_y), vec2(0.001), vec2(0.999));
			vec2 c_uv1 = clamp(uv + vec2(-(c_ph1 - 0.5) * span_x, -(c_ph1 - 0.5) * 0.0010 * alt_par + sway_y), vec2(0.001), vec2(0.999));
			vec4 f0 = sample_corr_flow(use_prev, c_uv0);
			vec4 f1 = sample_corr_flow(use_prev, c_uv1);
			float ok0 = (1.0 - clamp(max(max(f0.b, f0.r), realism_spire_guard(c_uv0)), 0.0, 1.0))
			          * (1.0 - smoothstep(ocean_top_y - 0.012, ocean_top_y + 0.004, c_uv0.y));
			float ok1 = (1.0 - clamp(max(max(f1.b, f1.r), realism_spire_guard(c_uv1)), 0.0, 1.0))
			          * (1.0 - smoothstep(ocean_top_y - 0.012, ocean_top_y + 0.004, c_uv1.y));
			vec3 base_sky = col;
			vec3 tap0 = mix(base_sky, sample_corr_tex(use_prev, c_uv0).rgb * style_tint, ok0);
			vec3 tap1 = mix(base_sky, sample_corr_tex(use_prev, c_uv1).rgb * style_tint, ok1);
			col = mix(base_sky, tap0 * c_w0 + tap1 * c_w1, cl_w);

			// 2-octave scrolling silver-lining / cool storm-belly density shading (±0.052 peak) moving rightward (+x)
			float cl_macro = realism_fbm2(vec2(uv.x * 5.4 - spd_t * 0.095 * alt_par, uv.y * 6.8 + spd_t * 0.010 + 1.4));
			float cl_detail = realism_fbm2(vec2(uv.x * 11.5 - spd_t * 0.165 * alt_par + 4.7, uv.y * 9.6 - 0.8));
			float cl_signed = cl_macro * 0.66 + cl_detail * 0.34 - 0.50;
			vec3 cl_tint = (cl_signed >= 0.0) ? vec3(0.88, 0.92, 0.96) : vec3(0.95, 0.89, 0.82);
			vec3 sky_sh = max(vec3(1.0) - col * 0.62, vec3(0.14));
			col += cl_tint * style_tint * sky_sh * (cl_signed * 0.104 * cl_w);

			// Delicate wind-slanted rain virga curtains drifting rightward below storm-cloud bellies
			float virga_band = smoothstep(0.14, 0.28, uv.y) * (1.0 - smoothstep(ocean_top_y - 0.018, ocean_top_y + 0.006, uv.y));
			if (virga_band > 0.005) {
				float virga_n = realism_fbm2(vec2((uv.x - uv.y * 0.28) * 18.0 - spd_t * 0.26, uv.y * 4.2 + spd_t * 0.12));
				col -= vec3(0.10, 0.11, 0.12) * style_tint * (smoothstep(0.52, 0.88, virga_n) * virga_band * cl_w * 0.15);
			}

			// Rare buried upper storm-cloud sheet lightning (y < 0.30, centered x ~ 0.66..0.75, y ~ 0.11, clear of Boss box!)
			if (lt_flash > 0.002 && uv.y < 0.30) {
				vec2 lt_d1 = (uv - vec2(0.66, 0.105)) * vec2(1.0 / 0.145, 1.0 / 0.088);
				vec2 lt_d2 = (uv - vec2(0.75, 0.122)) * vec2(1.0 / 0.125, 1.0 / 0.075);
				float lt_blob = exp(-dot(lt_d1, lt_d1)) * 0.82 + exp(-dot(lt_d2, lt_d2)) * 0.68;
				float lt_ceil = 1.0 - smoothstep(0.19, 0.295, uv.y);
				float lt_cloud = realism_fbm2(vec2(uv.x * 9.5 - spd_t * 0.08 + 3.1, uv.y * 12.0 + 2.2));
				float lt_crevice = smoothstep(0.24, 0.78, lt_cloud);
				float lt_val = clamp(lt_blob * (0.42 + 0.58 * lt_crevice), 0.0, 1.0)
				             * lt_ceil * cl_w * (1.0 - boss_box * 0.92) * lt_flash;
				vec3 lt_sh = max(vec3(1.0) - col * 0.62, vec3(0.14));
				col += vec3(0.78, 0.87, 1.00) * style_tint * lt_sh * (lt_val * 0.108);
			}
		}
	}

	// =========================================================================
	// 1. PERSPECTIVE-CORRECT MARCHING NORTH ATLANTIC OCEAN (ocean_mask > 0.005)
	// =========================================================================
	if (ocean_mask > 0.005) {
		float sea_v = clamp((uv.y - ocean_top_y) / (shelf_y - ocean_top_y), 0.0, 1.0);
		float z_depth = 1.0 / (sea_v + 0.095); // ~10.526 near horizon -> 0.913242 at basalt shelf rim
		float z_rel = z_depth - 0.913242;
		float aa_near = smoothstep(0.0, 0.14, sea_v);
		float hor_damp = smoothstep(0.0, 0.16, sea_v);
		float aa_fine = smoothstep(0.05, 0.30, sea_v);
		float aa_cap = smoothstep(0.14, 0.44, sea_v);

		// Perspective ocean plane coordinates (2048x960 -> aspect 2.133333, crisp chop across full width!)
		float persp_x = (uv.x - 0.5) * 2.133333 * (z_depth * 0.58 + 0.72);
		float persp_z = z_depth;

		// Multi-scale organic wave crest curvature (scrolls shoreward & right-to-left -> ZERO straight ribbon bars!)
		float warp_lo = realism_fbm2(vec2(uv.x * 7.5 + spd_t * 0.14, z_rel * 0.42 + spd_t * 0.10)) - 0.5;
		float warp_hi = realism_fbm2(vec2(persp_x * 3.8 + spd_t * 0.38, persp_z * 1.35 + spd_t * 0.24)) - 0.5;
		float warp1 = warp_lo * 0.72 + warp_hi * 0.58;
		float warp2 = realism_fbm2(vec2(persp_x * 4.4 - spd_t * 0.28 + 9.4, persp_z * 1.55 + spd_t * 0.30)) - 0.5;
		// Tighten warp right at shelf_y so incoming primary crest locks cleanly onto pA breaker slap
		float rim_lock = 1.0 - smoothstep(0.86, 1.0, sea_v) * 0.50;

		// Primary heavy groundswell train (T = 4.20s, marches shoreward from horizon toward shelf, sweeping right-to-left!)
		float swell_steep = 0.50 + 0.14 * surge;
		float phi1 = (z_rel * 0.85 + spd_t / SWELL_PERIOD - (1.0 - uv.x) * OBLIQUE_K + warp1 * 0.32 * rim_lock) * TAU;
		float ph1_w = phi1 + swell_steep * sin(phi1);
		float s1 = sin(ph1_w);
		float h1 = 0.5 + 0.5 * s1;
		// Analytical slope wrt z_depth: > 0 = steep curling front face toward viewer; < 0 = sky-reflecting back slope!
		float d1 = cos(ph1_w) * (1.0 + swell_steep * cos(phi1));

		// Subtle staggered half-cycle fore-roller aligned to pB so every secondary shelf slap has a visible approaching crest
		float phi1b = (z_rel * 0.90 + spd_t / SWELL_PERIOD + 0.50 - (1.0 - uv.x) * 0.44 + 0.08 * sin(uv.x * 7.5) + warp2 * 0.26 * rim_lock) * TAU;
		float ph1b_w = phi1b + 0.44 * sin(phi1b);
		float h1b = 0.5 + 0.5 * sin(ph1b_w);
		float d1b = cos(ph1b_w) * (1.0 + 0.44 * cos(phi1b));
		float b_wt = 0.26 * smoothstep(0.16, 0.82, sea_v);

		// Secondary oblique cross-swell (T = 2.95s, shallow opposing angle -> authentic crossed North Atlantic sea)
		float phi2 = (z_rel * 1.32 + spd_t / 2.95 + uv.x * 0.58 + warp2 * 0.42) * TAU;
		float ph2_w = phi2 + 0.40 * sin(phi2);
		float h2 = 0.5 + 0.5 * sin(ph2_w);
		float d2 = cos(ph2_w) * (1.0 + 0.40 * cos(phi2));

		// Tertiary short wind-driven storm chop (T = 1.85s, strongly broken by local chop warp!)
		float phi3 = (z_rel * 2.45 + spd_t / 1.85 - (1.0 - uv.x) * 1.65 + warp_hi * 0.85) * TAU;
		float ph3_w = phi3 + 0.36 * sin(phi3);
		float h3 = 0.5 + 0.5 * sin(ph3_w);
		float d3 = cos(ph3_w) * (1.0 + 0.36 * cos(phi3));

		// Crisp 1/1000s-shutter perspective-scaled 4-octave choppy relief + finite-difference micro-facet normals
		vec2 chop_uv_a = vec2(persp_x * 9.2 + spd_t * 1.35, persp_z * 5.8 + spd_t * 0.82);
		vec2 chop_uv_b = vec2(persp_x * 15.5 - spd_t * 0.92 + 6.4, persp_z * 9.4 + spd_t * 1.18);
		float chop_a = realism_fbm4(chop_uv_a);
		float chop_b = realism_fbm4(chop_uv_b);
		float chop = chop_a * 0.58 + chop_b * 0.42;

		float chop_dz = (realism_fbm2(chop_uv_a + vec2(0.0, 0.16)) - realism_fbm2(chop_uv_a - vec2(0.0, 0.16))) * 1.45
		              + (realism_vnoise(chop_uv_b + vec2(0.0, 0.24)) - realism_vnoise(chop_uv_b - vec2(0.0, 0.24))) * 0.95;
		float chop_dx = (realism_vnoise(chop_uv_a + vec2(0.22, 0.0)) - realism_vnoise(chop_uv_a - vec2(0.22, 0.0))) * 0.55;
		float pyr_peak = (1.0 - abs(2.0 * chop_a - 1.0)) * 0.55 + (1.0 - abs(2.0 * chop_b - 1.0)) * 0.45;

		float wave_h_raw = clamp(
			h1 * 0.44 + h1b * b_wt + h2 * 0.24 + h3 * 0.16 * aa_near
			+ (chop - 0.5) * 0.56 * (0.40 + 0.60 * aa_near),
			0.0,
			1.0
		);
		// Horizon atmospheric amplitude damping for sea_v < 0.16 eliminates distant wave-row banding
		float wave_h = mix(0.50, wave_h_raw, 0.22 + 0.78 * hor_damp);
		float slope_z = (d1 * 0.56 + d1b * (b_wt * 0.85) + d2 * 0.26 + d3 * 0.20 * aa_near
		              + (chop_dz + chop_dx * 0.40) * (0.35 + 0.65 * aa_near)) * (0.18 + 0.82 * hor_damp);

		float front_face = smoothstep(0.02, 0.82, slope_z);
		float trough_dark = (1.0 - smoothstep(0.10, 0.54, wave_h)) * (0.48 + 0.52 * front_face);
		float back_slope = smoothstep(0.05, 0.78, -slope_z);
		// Keep steep curling front walls deep dark cold teal (Fresnel strictly on flattened sky-facing slopes!)
		float horiz_fres = (1.0 - sea_v) * 0.30 * (1.0 - front_face * 0.78);
		float fresnel = clamp(horiz_fres + back_slope * (0.62 + 0.14 * (1.0 - sea_v)), 0.0, 1.0);

		// Authentic 35mm documentary color science sampled from realism_corridor.png (ZERO neon/cartoon blue!)
		vec3 c_trough  = vec3(0.088, 0.145, 0.146) * style_tint;
		vec3 c_mid     = vec3(0.240, 0.328, 0.326) * style_tint;
		vec3 c_sky     = vec3(0.515, 0.585, 0.598) * style_tint;
		vec3 c_foam_sh = vec3(0.570, 0.640, 0.670) * style_tint;
		vec3 c_spume   = vec3(0.655, 0.715, 0.728) * style_tint;
		vec3 c_foam    = vec3(0.845, 0.885, 0.905) * style_tint;

		// Sample open overcast storm sky mist (clamped clear of left dark basalt headland x < 0.455!)
		float hor_x = clamp(max(uv.x, 0.455), 0.002, 0.998);
		vec3 hor_sky = sample_corr_tex(use_prev, vec2(hor_x, ocean_top_y - 0.012)).rgb * style_tint;
		vec3 sky_refl_col = mix(c_sky, hor_sky, 0.44 * smoothstep(0.36, 0.56, uv.x));

		vec3 sea_col = mix(c_mid, c_trough, clamp(front_face * 0.86 + trough_dark * 0.54, 0.0, 1.0));
		// Muted documentary North Atlantic emerald-teal subsurface translucency under thin curling crests (ZERO neon!)
		float curl_slope = max(d1, d1b * 0.75);
		float crest_trans = smoothstep(0.46, 0.84, wave_h) * smoothstep(-0.08, 0.62, curl_slope)
		                  * (1.0 - back_slope * 0.55) * (0.35 + 0.65 * sea_v) * hor_damp;
		sea_col = mix(sea_col, vec3(0.165, 0.365, 0.345) * style_tint, crest_trans * 0.54);
		float facet_sheen = fresnel * (0.46 + 0.38 * smoothstep(0.38, 0.78, chop));
		sea_col = mix(sea_col, sky_refl_col, clamp(facet_sheen, 0.0, 0.86));

		// Floating aerated spume webbing drifts slightly slower than gravity-wave phase speed -> swells roll through foam!
		vec2 spume_uv = vec2(persp_x * 11.2 + spd_t * 0.72, persp_z * 7.8 + spd_t * 0.38);
		float web_coarse = realism_spume_web(spume_uv + vec2(warp_hi * 1.45, warp_lo * 0.95));
		float web_fine = realism_spume_web(spume_uv * 2.15 + vec2(spd_t * 0.45, -spd_t * 0.22));
		float lacy_web = mix(web_coarse, web_coarse * 0.52 + web_fine * 0.48, aa_fine);

		// Headland surf bay & left apron naturally churn thicker aerated foam; swells steepen shoaling toward shelf_y
		float shallow_bay = clamp((1.0 - smoothstep(0.28, 0.56, uv.x)) * 0.72 + cliff_impact * 0.62, 0.0, 1.0);
		float surf_shoal = smoothstep(0.50, 0.98, sea_v) * 0.32;
		float far_calm = 1.0 - smoothstep(0.10, 0.46, sea_v);

		// Patchy storm-gust modulation shatters long crests into natural staggered North Atlantic whitecap clusters
		float patch_env = realism_fbm2(vec2(persp_x * 3.1 + spd_t * 0.32 + 2.7, persp_z * 1.9 + spd_t * 0.22));
		float patch_hi = realism_fbm4(vec2(persp_x * 14.0 + spd_t * 1.05, persp_z * 8.6 + spd_t * 0.68));

		float spume_lo = 0.42 - 0.22 * shallow_bay - 0.10 * surf_shoal - 0.09 * surge + 0.08 * far_calm;
		float spume_gate = smoothstep(spume_lo, 0.82, wave_h * 0.48 + patch_env * 0.34 + chop * 0.28);
		float web_thr = 0.36 - 0.14 * shallow_bay;
		float spume_amt = clamp(
			smoothstep(web_thr, 0.80, lacy_web)
			* (0.18 + 0.82 * spume_gate)
			* (0.42 + 0.52 * shallow_bay + 0.26 * surf_shoal + 0.24 * surge)
			* (0.32 + 0.68 * aa_near),
			0.0,
			0.90
		);
		sea_col = mix(sea_col, c_spume, spume_amt);

		// Crisp ragged breaking whitecap patches along primary, fore-roller, cross-swell & short chop peaks!
		float cp_lo = 0.24 - 0.16 * shallow_bay - 0.10 * surge + 0.14 * far_calm;
		float crest_patch = smoothstep(cp_lo, 0.74, patch_env * 0.62 + patch_hi * 0.52);
		float far_cap_fade = mix(1.0, 0.42, far_calm * (1.0 - shallow_bay * 0.75));
		float c1_lo = 0.60 - 0.18 * shallow_bay - 0.10 * surf_shoal - 0.10 * surge + 0.08 * far_calm;
		float c1b_lo = 0.66 - 0.16 * shallow_bay - 0.08 * surge;
		float c2_lo = 0.68 - 0.14 * shallow_bay - 0.08 * surge + 0.06 * far_calm;
		float cc_lo = 0.76 - 0.12 * shallow_bay - 0.08 * surge + 0.05 * far_calm;

		float crest1 = smoothstep(c1_lo, 0.92, h1 * 0.64 + patch_hi * 0.46) * smoothstep(-0.32, 0.55, d1)
		             * (0.24 + 0.76 * crest_patch) * far_cap_fade;
		float crest1b = smoothstep(c1b_lo, 0.94, h1b * 0.62 + patch_hi * 0.46) * smoothstep(-0.24, 0.58, d1b)
		              * (b_wt * 2.6) * (0.24 + 0.76 * crest_patch);
		float crest2 = smoothstep(c2_lo, 0.95, h2 * 0.54 + h3 * 0.26 + pyr_peak * 0.36)
		             * smoothstep(-0.18, 0.62, d2 + chop_dz * 0.35) * crest_patch;
		float chop_cap = smoothstep(cc_lo, 0.96, chop_a * 0.44 + chop_b * 0.36 + h1 * 0.26 + h3 * 0.18)
		               * smoothstep(0.05, 0.55, chop_dz) * aa_near;

		float whitecap_raw = max(max(crest1, crest1b), max(crest2 * 0.80, chop_cap * 0.82));
		float whitecap = smoothstep(0.22, 0.68, whitecap_raw * (0.55 + 0.70 * lacy_web + 0.25 * patch_hi))
		               * (0.28 + 0.72 * aa_near);

		// 3D leeward foam shading: cool-slate shadowed foam undersides beneath bright sky-lit crest ridges
		float cap_shade = smoothstep(0.16, 0.52, whitecap_raw) * (1.0 - whitecap) * front_face;
		sea_col *= 1.0 - cap_shade * 0.26;
		float foam_lit = clamp(
			smoothstep(0.24, 0.80, whitecap * (0.68 + 0.36 * patch_hi)) * (1.0 - front_face * 0.48) + back_slope * 0.32,
			0.0,
			1.0
		);
		vec3 foam_tint = mix(c_foam_sh, c_spume, smoothstep(0.05, 0.48, foam_lit));
		foam_tint = mix(foam_tint, c_foam, smoothstep(0.42, 0.88, foam_lit));
		sea_col = mix(sea_col, foam_tint, clamp(whitecap * (0.86 + 0.14 * shallow_bay + 0.14 * surge), 0.0, 0.96));

		// Anisotropic rightward-sheared (+x) windblown spindrift mist streaks whipping off tallest breaking whitecaps
		float phi1_up = phi1 - (0.034 * OBLIQUE_K) * TAU;
		float h1_up = 0.5 + 0.5 * sin(phi1_up + swell_steep * sin(phi1_up));
		float spindrift_src = max(
			smoothstep(0.32, 0.82, max(crest1, crest1b)),
			smoothstep(0.76, 0.97, h1_up) * crest_patch * far_cap_fade * 0.72
		);
		if (spindrift_src > 0.005) {
			vec2 spin_uv = vec2(persp_x * 6.2 - spd_t * 2.45, (persp_z - persp_x * 0.14) * 34.0 + spd_t * 0.42);
			float spin_str = realism_fbm2(spin_uv);
			float spin_hi = realism_vnoise(vec2(persp_x * 14.5 - spd_t * 3.80, (persp_z - persp_x * 0.14) * 58.0));
			float spin_fil = smoothstep(0.46, 0.88, spin_str * 0.65 + spin_hi * 0.35);
			float spindrift = spindrift_src * spin_fil * (0.28 + 0.72 * aa_near) * (1.0 - whitecap * 0.55)
			                * (1.0 - boss_box * 0.58) * (0.32 + 0.16 * surge);
			sea_col = mix(sea_col, vec3(0.790, 0.845, 0.870) * style_tint, clamp(spindrift, 0.0, 0.42));
		}

		// Crisp 35mm Leica surface grit + directional capillary wind-chop micro-relief & overcast sparkle (moire-free for sea_v < 0.14!)
		float micro_grain = realism_fbm2(vec2(persp_x * 28.0 + spd_t * 1.85, persp_z * 20.0 + spd_t * 1.15));
		float micro_mod = mix(1.0, 0.90 + 0.20 * micro_grain, aa_fine * (1.0 - whitecap * 0.50));
		sea_col *= micro_mod;
		if (aa_cap > 0.002) {
			vec2 cap_uv = vec2(persp_x * 26.0 - spd_t * 2.15, persp_z * 38.0 + spd_t * 1.45);
			float cap_n0 = realism_fbm2(cap_uv + vec2(chop_dx * 0.85, chop_dz * 0.65));
			float cap_dz = realism_vnoise(cap_uv + vec2(0.0, 0.28)) - realism_vnoise(cap_uv - vec2(0.0, 0.28));
			float cap_dx = realism_vnoise(cap_uv * 1.35 + vec2(0.26, 0.0)) - realism_vnoise(cap_uv * 1.35 - vec2(0.26, 0.0));
			float cap_relief = (cap_n0 - 0.5) * 0.18 + cap_dz * 0.16;
			sea_col *= 1.0 + cap_relief * aa_cap * (1.0 - whitecap * 0.62);
			float cap_tilt = smoothstep(0.24, 0.66, -cap_dz * 1.15 + cap_dx * 0.45 + (cap_n0 - 0.5) * 0.55);
			float cap_spark = cap_tilt * cap_tilt * (0.28 + 0.72 * back_slope) * aa_cap * (1.0 - whitecap * 0.80);
			sea_col = mix(sea_col, sky_refl_col * 1.14, clamp(cap_spark * 0.34, 0.0, 0.36));
		}

		// Symmetric warm tungsten amber glint when EITHER primary or 180-deg counter Fresnel beam crosses open sea!
		float beam_w_denom = 0.095 + (1.0 - sea_v) * 0.12;
		float sweep_x_p = clamp(lh_pos.x + beam_sx * 0.58, 0.05, 0.96);
		float sweep_dx_p = (uv.x - sweep_x_p) / beam_w_denom;
		float sweep_glint_p = exp(-(sweep_dx_p * sweep_dx_p)) * smoothstep(0.08, 0.72, beam_sx);
		float sweep_x_c = clamp(lh_pos.x - beam_sx * 0.58, 0.05, 0.96);
		float sweep_dx_c = (uv.x - sweep_x_c) / beam_w_denom;
		float sweep_glint_c = exp(-(sweep_dx_c * sweep_dx_c)) * smoothstep(0.08, 0.72, -beam_sx) * 0.45;
		float sweep_glint = (sweep_glint_p + sweep_glint_c) * smoothstep(0.32, 0.46, uv.x);
		float bay_dx = (uv.x - lh_pos.x) / (0.055 + sea_v * 0.045);
		float bay_glint = exp(-(bay_dx * bay_dx)) * (facing_flare + counter_flare * 0.42) * smoothstep(0.42, 0.92, sea_v);
		float facet_spec = smoothstep(0.42, 0.86, back_slope * 0.62 + chop * 0.56) * (1.0 - whitecap * 0.45);
		sea_col += vec3(1.00, 0.77, 0.40) * style_tint * (sweep_glint * 0.115 + bay_glint * 0.14) * facet_spec * (1.0 + 0.35 * surge);

		// Faint cool blue-silver sheet-lightning bounce grazing far sea wave backs
		if (lt_flash > 0.002) {
			float lt_sea_x = smoothstep(0.38, 0.68, uv.x);
			float lt_sea_z = 1.0 - smoothstep(0.06, 0.68, sea_v);
			float lt_sea_b = lt_flash * lt_sea_x * (0.35 + 0.65 * lt_sea_z) * back_slope
			               * (1.0 - whitecap * 0.55) * (1.0 - boss_box * 0.45);
			sea_col += vec3(0.76, 0.86, 1.00) * style_tint * (lt_sea_b * 0.032);
		}

		// Extended horizon atmospheric perspective compression (sea_v in [0.0, 0.38]) & seamless mist dissolve
		float open_horizon = smoothstep(0.38, 0.48, uv.x);
		float atmo_haze = (1.0 - smoothstep(0.0, 0.38, sea_v)) * open_horizon;
		float hor_mist = (1.0 - smoothstep(0.0, 0.20, sea_v)) * open_horizon;
		float haze_w = clamp(atmo_haze * atmo_haze * 0.42 + hor_mist * hor_mist * 0.58 + hor_mist * 0.14, 0.0, 1.0);
		sea_col = mix(sea_col, hor_sky, haze_w);

		// Replace frozen static whitecap ghosts: ~86% live marching ocean + ~14% soft low-contrast photo ambient anchor
		// with gentle rock-edge contact ambient occlusion strictly where waves meet the basalt crags!
		float orig_luma = dot(col, vec3(0.299, 0.587, 0.114));
		vec3 soft_anchor = mix(vec3(0.245, 0.320, 0.324) * style_tint, mix(vec3(orig_luma), col, 0.72), 0.48);
		float edge_band = smoothstep(0.0, 0.18, ocean_mask) * (1.0 - smoothstep(0.35, 0.94, ocean_mask));
		float away_from_shelf = 1.0 - smoothstep(shelf_y - 0.016, shelf_y - 0.004, uv.y);
		float rock_ao = edge_band * (1.0 - smoothstep(0.40, 0.48, uv.x)) * smoothstep(0.04, 0.30, cliff_impact) * away_from_shelf;
		sea_col *= 1.0 - rock_ao * 0.24;

		float live_w = mix(0.86, 0.74, edge_band);
		col = mix(col, mix(soft_anchor, sea_col, live_w), ocean_mask);
	}

	// Shared locked dual-train oblique swell clock (exact match with NRealismTheatreStage.cs C# spray plumes!)
	bool in_cliff_zone = cliff_impact > 0.01 && uv.x < 0.48 && uv.y > 0.29 && uv.y < shelf_y + 0.012;
	bool in_swash_zone = uv.y > 0.515 && uv.y < 0.635;
	float wet_slick = 0.0;
	float swash_sheet_amt = 0.0;

	if (in_cliff_zone || in_swash_zone) {
		float pA = fract(spd_t / SWELL_PERIOD - (1.0 - uv.x) * OBLIQUE_K);
		float pB = fract(spd_t / SWELL_PERIOD + 0.50 - (1.0 - uv.x) * 0.44 + 0.08 * sin(uv.x * 7.5));
		float rushA = 0.0;
		float impA = 0.0;
		float lifeA = 0.0;
		float rushB = 0.0;
		float impB = 0.0;
		float lifeB = 0.0;
		float envA = realism_swash_env(pA, rushA, impA, lifeA);
		float envB = realism_swash_env(pB, rushB, impB, lifeB);

		// =========================================================================
		// 2. VIOLENT CLIFF-FOOT BREAKER SLAM & CASCADING ROCK RUN-OFF
		// =========================================================================
		if (in_cliff_zone) {
			// Strictly protect the white stone lighthouse tower from spray overdraw
			float lh_clear = 1.0 - smoothstep(0.248, 0.262, uv.x) * (1.0 - smoothstep(0.318, 0.334, uv.x))
			                     * (1.0 - smoothstep(0.295, 0.332, uv.y));
			float spray_ceil = smoothstep(0.305, 0.345, uv.y) * (1.0 - smoothstep(shelf_y - 0.004, shelf_y + 0.010, uv.y));
			float crag_var = 0.70 + 0.30 * realism_vnoise(vec2(uv.x * 26.0, 4.1));
			float nose_exp = 0.78 + 0.32 * smoothstep(0.20, 0.42, uv.x);

			// (a) Boiling frothy rebound foam cushion pulsing at the cliff waterline foot
			float foot_env = clamp(max(envA, envB * 0.80), 0.0, 1.0);
			float foot_n = realism_spume_web(vec2(uv.x * 78.0 + spd_t * 1.15, uv.y * 88.0 - foot_env * 1.40));
			float foot_hi = realism_fbm2(vec2(uv.x * 135.0 + spd_t * 1.60, uv.y * 125.0));
			float foot_foam = smoothstep(0.28, 0.88, cliff_impact) * smoothstep(0.08, 0.62, ocean_mask)
			                * (0.32 + 0.68 * foot_env) * smoothstep(0.24, 0.74, foot_n * 0.68 + foot_hi * 0.42) * spray_ceil;
			col = mix(col, vec3(0.845, 0.882, 0.902) * style_tint, clamp(foot_foam * (0.76 + 0.18 * surge), 0.0, 0.92));

			// (b) Fine VERTICAL cascading frothy white runoff rivulets pouring off wet basalt columns during retreat (dn)
			float drainA = smoothstep(0.18, 0.34, pA) * (1.0 - smoothstep(0.46, 0.90, pA));
			float drainB = smoothstep(0.18, 0.34, pB) * (1.0 - smoothstep(0.46, 0.90, pB));
			float rock_face = smoothstep(0.14, 0.52, rock_lock) * smoothstep(0.36, 0.86, cliff_impact) * lh_clear * spray_ceil;
			if (rock_face > 0.005 && (drainA > 0.001 || drainB > 0.001)) {
				float jx = (realism_vnoise(uv * vec2(110.0, 26.0)) - 0.5) * 0.32;
				float rivA = 0.0;
				if (drainA > 0.001) {
					float strA = realism_vnoise(vec2(uv.x * 185.0 + jx, (uv.y - pA * 0.18) * 22.0));
					float brkA = realism_fbm2(vec2(uv.x * 120.0, (uv.y - pA * 0.14) * 64.0 + 5.2));
					rivA = smoothstep(0.62, 0.92, strA * 0.72 + brkA * 0.44) * smoothstep(0.44, 0.82, strA) * drainA;
				}
				float rivB = 0.0;
				if (drainB > 0.001) {
					float strB = realism_vnoise(vec2(uv.x * 172.0 - jx + 11.3, (uv.y - pB * 0.16) * 24.0));
					float brkB = realism_fbm2(vec2(uv.x * 112.0 + 6.1, (uv.y - pB * 0.12) * 60.0));
					rivB = smoothstep(0.64, 0.92, strB * 0.72 + brkB * 0.44) * smoothstep(0.46, 0.82, strB) * drainB * 0.74;
				}

				float riv = clamp(max(rivA, rivB) * rock_face * (0.82 + 0.30 * surge), 0.0, 1.0);
				float wet_rock = clamp(max(drainA, drainB * 0.80) * rock_face, 0.0, 1.0);
				col *= mix(1.0, 0.78, wet_rock * 0.72);
				// Subtle wet-rock overcast sky Fresnel sheen glinting off draining black basalt column facets
				float crag_facet = smoothstep(0.42, 0.84, realism_fbm2(vec2(uv.x * 96.0 + jx * 2.0, uv.y * 58.0)));
				float wet_fres = wet_rock * crag_facet * (1.0 - riv * 0.70);
				col = mix(col, vec3(0.560, 0.640, 0.680) * style_tint, wet_fres * 0.24);
				col = mix(col, vec3(0.815, 0.860, 0.882) * style_tint, riv * 0.62);
			}

			// (c) Crisp shattered 1/1000s-shutter upward-erupting breaker spray plume (gated on active impA/impB!)
			float erupt_A = 0.0;
			if (impA > 0.001) {
				float plume_nA = realism_fbm4(vec2(uv.x * 58.0 + pA * 0.95, (uv.y + pA * 0.155) * 44.0));
				float spray_nA = realism_vnoise(vec2(uv.x * 165.0 + pA * 1.80, (uv.y + pA * 0.22) * 115.0));
				float shredA = plume_nA * 0.68 + spray_nA * 0.38;
				float reach_impA = smoothstep(0.92 - impA * (0.76 + 0.14 * surge), 1.02 - impA * 0.38, cliff_impact + (shredA - 0.46) * 0.40);
				erupt_A = impA * reach_impA * smoothstep(0.32, 0.78, shredA);
			}
			float erupt_B = 0.0;
			if (impB > 0.001) {
				float plume_nB = realism_fbm4(vec2(uv.x * 62.0 + pB * 0.85 + 11.3, (uv.y + pB * 0.135) * 48.0));
				float spray_nB = realism_vnoise(vec2(uv.x * 158.0 + pB * 1.60 + 7.4, (uv.y + pB * 0.19) * 110.0));
				float shredB = plume_nB * 0.68 + spray_nB * 0.38;
				float reach_impB = smoothstep(0.94 - impB * (0.64 + 0.12 * surge), 1.02 - impB * 0.30, cliff_impact + (shredB - 0.46) * 0.38);
				erupt_B = impB * reach_impB * smoothstep(0.34, 0.80, shredB) * 0.76;
			}
			float erupt = clamp(max(erupt_A, erupt_B) * crag_var * nose_exp * lh_clear * spray_ceil * (1.0 + 0.38 * surge), 0.0, 1.0);
			if (erupt > 0.0005) {
				vec3 burst_col = mix(vec3(0.715, 0.772, 0.800), vec3(0.882, 0.914, 0.930), smoothstep(0.28, 0.78, erupt)) * style_tint;
				col = mix(col, burst_col, clamp(erupt * 0.88, 0.0, 0.94));
			}
		}

		// =========================================================================
		// 3. WAVE-SLAPPING & FOAMING SWASH ONTO WET BASALT SHELF (y <= 0.625!)
		// =========================================================================
		if (in_swash_zone) {
			// Organic scalloped shoreline tongues driven by continuous spd_t noise (ZERO fract() pops, ZERO ruler edge!)
			float sc_macroA = realism_vnoise(vec2(uv.x * 6.4 - spd_t * 0.055, 2.3));
			float sc_medA   = realism_vnoise(vec2(uv.x * 16.0 - spd_t * 0.18, 7.1));
			float sc_fineA  = realism_vnoise(vec2(uv.x * 44.0 - spd_t * 0.28, 13.7));
			float sc_microA = realism_vnoise(vec2(uv.x * 114.0 + (sc_medA - 0.5) * 1.45 - spd_t * 0.34, 21.3)) - 0.5;
			float scallopA  = sc_macroA * 0.44 + sc_medA * 0.38 + sc_fineA * 0.18;

			float sc_macroB = realism_vnoise(vec2(uv.x * 7.2 - spd_t * 0.048 + 14.2, 5.9));
			float sc_medB   = realism_vnoise(vec2(uv.x * 18.0 - spd_t * 0.16 + 8.3, 11.4));
			float sc_fineB  = realism_vnoise(vec2(uv.x * 46.0 - spd_t * 0.24 + 3.7, 17.2));
			float sc_microB = realism_vnoise(vec2(uv.x * 118.0 + (sc_medB - 0.5) * 1.45 - spd_t * 0.30 + 6.9, 25.8)) - 0.5;
			float scallopB  = sc_macroB * 0.44 + sc_medB * 0.38 + sc_fineB * 0.18;

			float rim_sc = sc_macroA * 0.32 + sc_medA * 0.40 + sc_fineB * 0.28 - 0.46;
			// Hard vertical safety cap at y = 0.625 keeps 1P/front-row feet (0.685) & red HP bars 100% uncluttered!
			float shelf_cap = 1.0 - smoothstep(0.608, 0.625, uv.y);
			float rim_start = shelf_y + rim_sc * 0.0040;
			float on_shelf = smoothstep(rim_start - 0.003, rim_start + 0.004, uv.y) * shelf_cap;

			float bay_amp = 0.84 + 0.24 * smoothstep(0.18, 0.68, uv.x);
			float reachA_max = min((0.032 + 0.025 * scallopA + 0.012 * surge) * bay_amp, 0.074);
			float reachB_max = min((0.024 + 0.022 * scallopB + 0.010 * surge) * bay_amp, 0.064);

			float frontA = min(shelf_y - 0.002 + envA * reachA_max + sc_microA * 0.0026 * envA, 0.623);
			float frontB = min(shelf_y - 0.002 + envB * reachB_max + sc_microB * 0.0024 * envB, 0.623);
			float peakA  = min(shelf_y - 0.002 + reachA_max, 0.623);
			float peakB  = min(shelf_y - 0.002 + reachB_max, 0.623);
			float retA = smoothstep(0.28, 0.44, pA) * (1.0 - smoothstep(0.78, 0.96, pA));
			float retB = smoothstep(0.28, 0.44, pB) * (1.0 - smoothstep(0.78, 0.96, pB));

			// (a) Widened organic tidal-rim foam skirt (±0.0072 scallop) + dark wet-rock breakups dissolve y = 0.5406 seam
			if (uv.y > 0.522 && uv.y < 0.562) {
				float rim_edge = shelf_y + rim_sc * 0.0144;
				float rim_u = (uv.y - (rim_edge - 0.0010)) / 0.0058;
				float rim_band = exp(-(rim_u * rim_u));
				float rock_tooth = realism_fbm2(vec2(uv.x * 29.0 + 3.4, uv.y * 82.0 + 1.1));
				float tooth_mask = smoothstep(0.56, 0.82, rock_tooth) * rim_band;
				col *= 1.0 - tooth_mask * 0.34 * (1.0 - max(rushA, rushB) * 0.65);
				float rim_foam_n = realism_spume_web(vec2(uv.x * 72.0 + spd_t * 0.62, uv.y * 150.0));
				float rim_foam_hi = realism_vnoise(vec2(uv.x * 165.0 - spd_t * 0.38, uv.y * 220.0));
				float rim_foam = rim_band * (1.0 - tooth_mask * 0.78)
				               * smoothstep(0.22, 0.72, rim_foam_n * 0.72 + rim_foam_hi * 0.34)
				               * (0.58 + 0.32 * max(envA, envB));
				col = mix(col, vec3(0.765, 0.818, 0.838) * style_tint, rim_foam * 0.72);
			}

			// (b) True C1 Wet-Basalt Mirror Slick Memory (freshly drenched rock darkens to 0.72x & gleams, fades cleanly by p=0.94!)
			float soak_decA = smoothstep(0.20, 0.34, pA) * (1.0 - smoothstep(0.50, 0.94, pA));
			float soak_decB = smoothstep(0.20, 0.34, pB) * (1.0 - smoothstep(0.50, 0.94, pB));
			float u_rA = clamp((uv.y - shelf_y) / max(reachA_max, 0.005), 0.0, 1.0);
			float u_rB = clamp((uv.y - shelf_y) / max(reachB_max, 0.005), 0.0, 1.0);
			float wet_memA = (1.0 - smoothstep(-0.006, 0.002, uv.y - peakA))
			               * smoothstep(-0.004, 0.008, uv.y - frontA) * soak_decA * (1.0 - u_rA * 0.25);
			float wet_memB = (1.0 - smoothstep(-0.006, 0.002, uv.y - peakB))
			               * smoothstep(-0.004, 0.008, uv.y - frontB) * soak_decB * (1.0 - u_rB * 0.25);
			wet_slick = clamp(max(wet_memA, wet_memB * 0.88), 0.0, 1.0) * on_shelf;
			if (wet_slick > 0.003) {
				float slick_tex = realism_vnoise(vec2(uv.x * 68.0, uv.y * 145.0));
				float slick_var = wet_slick * (0.82 + 0.18 * slick_tex);
				col *= mix(1.0, 0.72, slick_var);
				float sky_gap = 0.75 + 0.40 * smoothstep(0.32, 0.56, uv.x) * (1.0 - smoothstep(0.68, 0.90, uv.x));
				float slick_rip = 0.68 + 0.32 * smoothstep(0.25, 0.82, realism_vnoise(vec2(uv.x * 46.0 - spd_t * 0.45, uv.y * 110.0 + spd_t * 0.18)));
				col = mix(col, vec3(0.540, 0.610, 0.640) * style_tint, slick_var * slick_rip * sky_gap * 0.21);
				// Faint cool blue-silver overcast bounce on the wet dark basalt mirror slick during sheet lightning
				if (lt_flash > 0.002) {
					float lt_sh_x = smoothstep(0.36, 0.68, uv.x);
					col += vec3(0.76, 0.86, 1.00) * style_tint * (slick_var * slick_rip * lt_sh_x * lt_flash * 0.026);
				}
			}

			// (c) Staggered dual-train translucent seawater sheets: exact affine Porter-Duff composite!
			// Evaluates Train A and Train B at most once each (1 call site in 2-iter loop -> zero duplicate 4x cost!).
			float b_on_top = smoothstep(-0.18, 0.18, rushB - rushA);
			float kA = 1.0;
			vec3 pA_col = vec3(0.0);
			float sA = 0.0;
			float kB = 1.0;
			vec3 pB_col = vec3(0.0);
			float sB = 0.0;
			for (int sw_i = 0; sw_i < 2; sw_i++) {
				bool use_b = (sw_i == 1);
				float k_val = 1.0;
				vec3 p_val = vec3(0.0);
				float s_val = realism_eval_swash_train(
					use_prev, uv, style_tint, spd_t, surge, on_shelf,
					use_b ? frontB : frontA,
					use_b ? envB : envA,
					use_b ? reachB_max : reachA_max,
					use_b ? rushB : rushA,
					use_b ? retB : retA,
					use_b ? lifeB : lifeA,
					use_b ? 17.4 : 0.0,
					use_b ? 0.88 : 1.00,
					k_val, p_val
				);
				if (use_b) {
					kB = k_val;
					pB_col = p_val;
					sB = s_val;
				} else {
					kA = k_val;
					pA_col = p_val;
					sA = s_val;
				}
			}
			vec3 over_ba = kA * pB_col + pA_col;
			vec3 over_ab = kB * pA_col + pB_col;
			vec3 over_p = (b_on_top <= 0.001) ? over_ba : ((b_on_top >= 0.999) ? over_ab : mix(over_ba, over_ab, b_on_top));
			col = col * (kA * kB) + over_p;
			swash_sheet_amt = clamp(max(sA, sB), 0.0, 1.0);

			// (d) Shelf-rim rolling breaker slap lip along y = 0.5406 (gated on active rushA/rushB!)
			if (uv.y > 0.518 && uv.y < 0.558 && (rushA > 0.001 || rushB > 0.001)) {
				float slapA = 0.0;
				float slap_sh_a = 0.0;
				if (rushA > 0.001) {
					float slap_cyA = shelf_y - 0.0068 + smoothstep(0.02, 0.24, pA) * 0.0145 + (sc_medA - 0.5) * 0.0048;
					float roll_hA = 0.0064 + 0.0048 * rushA + 0.0022 * surge;
					float u_sA = (uv.y - slap_cyA) / roll_hA;
					if (abs(u_sA) < 3.0) {
						float roll_nA = realism_fbm4(vec2(uv.x * 68.0 + spd_t * 0.95, (uv.y - pA * 0.09) * 145.0));
						slapA = exp(-(u_sA * u_sA)) * rushA * smoothstep(0.20, 0.68, roll_nA);
					}
					float sh_uA = (uv.y - (slap_cyA + roll_hA * 0.90)) / (roll_hA * 0.60);
					slap_sh_a = exp(-(sh_uA * sh_uA)) * rushA;
				}
				float slapB = 0.0;
				float slap_sh_b = 0.0;
				if (rushB > 0.001) {
					float slap_cyB = shelf_y - 0.0062 + smoothstep(0.02, 0.24, pB) * 0.0128 + (sc_medB - 0.5) * 0.0044;
					float roll_hB = 0.0056 + 0.0040 * rushB + 0.0018 * surge;
					float u_sB = (uv.y - slap_cyB) / roll_hB;
					if (abs(u_sB) < 3.0) {
						float roll_nB = realism_fbm4(vec2(uv.x * 72.0 + spd_t * 0.88 + 12.7, (uv.y - pB * 0.08) * 150.0));
						slapB = exp(-(u_sB * u_sB)) * rushB * smoothstep(0.22, 0.70, roll_nB) * 0.80;
					}
					float sh_uB = (uv.y - (slap_cyB + roll_hB * 0.90)) / (roll_hB * 0.60);
					slap_sh_b = exp(-(sh_uB * sh_uB)) * rushB * 0.78;
				}

				float slap_tot = clamp(max(slapA, slapB) * (1.05 + 0.36 * surge), 0.0, 1.0);
				float slap_sh = clamp(max(slap_sh_a, slap_sh_b), 0.0, 1.0);
				col *= 1.0 - slap_sh * (1.0 - slap_tot) * 0.28;

				vec3 slap_col = mix(vec3(0.765, 0.816, 0.836), vec3(0.892, 0.922, 0.936), smoothstep(0.22, 0.74, slap_tot)) * style_tint;
				col = mix(col, slap_col, clamp(slap_tot * 0.92, 0.0, 0.95));
			}
		}
	}

	float luma = dot(col, vec3(0.299, 0.587, 0.114));
	vec3 shoulder = max(vec3(1.0) - col * 0.62, vec3(0.14));

	// =========================================================================
	// 4. DUAL-SIDED FRESNEL LIGHTHOUSE BEAMS, WET-SHELF REFLECTIONS & PUDDLES
	// =========================================================================
	if (uv.y < shelf_y + 0.02) {
		vec2 d_lh = (uv - lh_pos) * vec2(2.133333, 1.0);
		float r_lh = length(d_lh);
		float abs_sx = abs(beam_sx);

		// Real dual-sided 180-deg opposing catadioptric Fresnel beams (1.0x primary + 0.42x softer counter-beam, C1 at sx=0!)
		float vis_r = smoothstep(0.02, 0.48, beam_sx);
		float vis_l = smoothstep(0.02, 0.48, -beam_sx);
		float right_w = vis_r + vis_l * 0.42;
		float left_w = vis_l + vis_r * 0.42;
		if (right_w > 0.002 || left_w > 0.002) {
			float along_r = 0.0;
			float perp_r = 0.0;
			bool in_r = false;
			if (right_w > 0.002 && d_lh.x > -0.02) {
				float pitch_r = mix(0.055, 0.096, 0.5 + 0.5 * beam_cz);
				vec2 dir_r = normalize(vec2(1.0, pitch_r));
				along_r = dot(d_lh, dir_r);
				if (along_r > 0.008) {
					perp_r = abs(dot(d_lh, vec2(-dir_r.y, dir_r.x)));
					in_r = perp_r < (0.024 + along_r * 0.225) * 2.8;
				}
			}
			float along_l = 0.0;
			float perp_l = 0.0;
			bool in_l = false;
			if (left_w > 0.002 && d_lh.x < 0.02) {
				float pitch_l = mix(0.055, 0.096, 0.5 - 0.5 * beam_cz);
				vec2 dir_l = normalize(vec2(-1.0, pitch_l));
				along_l = dot(d_lh, dir_l);
				if (along_l > 0.008) {
					perp_l = abs(dot(d_lh, vec2(-dir_l.y, dir_l.x)));
					in_l = perp_l < (0.024 + along_l * 0.225) * 2.8;
				}
			}
			if (in_r || in_l) {
				float rain_mist = 0.76 + 0.24 * realism_fbm2(vec2(uv.x * 16.0 - spd_t * 0.65, uv.y * 12.0 + spd_t * 0.95));
				float beam_core = 0.0;
				float beam_halo = 0.0;
				if (in_r) {
					float h_r = 0.0;
					float c_r = realism_fresnel_beam_eval(along_r, perp_r, abs_sx, rain_mist, h_r);
					beam_core += c_r * right_w;
					beam_halo += h_r * (vis_r + vis_l * 0.48);
				}
				if (in_l) {
					float h_l = 0.0;
					float c_l = realism_fresnel_beam_eval(along_l, perp_l, abs_sx, rain_mist, h_l);
					beam_core += c_l * left_w;
					beam_halo += h_l * (vis_l + vis_r * 0.48);
				}
				float beam_gate = (1.0 - shelf_mask) * (1.0 - boss_box * 0.54);
				col += (vec3(1.00, 0.82, 0.46) * beam_core * (0.210 + 0.088 * surge)
				      + vec3(0.98, 0.78, 0.44) * beam_halo * (0.095 + 0.045 * surge)) * shoulder * beam_gate;
			}
		}

		// Warm tungsten lighthouse lantern core pulse + symmetric forward/back-scatter Mie bloom at (0.2907, 0.1120)
		if (r_lh < 0.36) {
			float optic_flare = facing_flare + counter_flare * 0.40;
			float lh_core = exp(-r_lh * 58.0) * (0.30 + 0.46 * optic_flare)
			              + exp(-r_lh * 14.5) * (0.095 + 0.175 * optic_flare)
			              + exp(-r_lh * 4.8) * (0.032 + 0.068 * optic_flare);
			col += vec3(1.00, 0.79, 0.40) * shoulder * lh_core * (1.0 + 0.32 * surge);
		}
	}

	// Wet dark basalt shelf (y > 0.5406): vertical & sweeping amber Fresnel reflections + cat's-paw rainwater ripples
	if (shelf_mask > 0.01) {
		if (abs(uv.x - lh_pos.x) < 0.085 && uv.y < 0.88) {
			float refl_y = smoothstep(0.540, 0.562, uv.y) * (1.0 - smoothstep(0.765, 0.862, uv.y));
			float refl_dx = (uv.x - lh_pos.x) / (0.015 + shelf_depth * 0.017);
			float refl_col = exp(-(refl_dx * refl_dx)) * refl_y;
			float refl_rip = 0.45 + 0.55 * smoothstep(0.28, 0.86, 0.5 + 0.5 * sin(uv.y * 210.0 + sin(uv.x * 88.0 + spd_t * 2.1) * 1.9 - spd_t * 3.0));
			float wet_boost = 1.0 + wet_slick * 0.72 + swash_sheet_amt * 0.42;
			float optic_refl = facing_flare + counter_flare * 0.38;
			col += vec3(0.98, 0.74, 0.36) * shoulder * refl_col * refl_rip * wet_boost * (0.052 + 0.135 * optic_refl + 0.06 * surge);
		}

		// Faint grazing warm-amber reflection sweep gliding smoothly across wet basalt shelf (strictly above HP bars y > 0.67!)
		if (uv.x > 0.26 && uv.x < 0.90 && uv.y > 0.542 && uv.y < 0.668) {
			float sw_y = smoothstep(0.545, 0.568, uv.y) * (1.0 - smoothstep(0.625, 0.665, uv.y));
			float sw_x_box = smoothstep(0.28, 0.35, uv.x) * (1.0 - smoothstep(0.81, 0.88, uv.x));
			float abs_sx = abs(beam_sx);
			float sw_lobe = (beam_sx >= 0.0) ? 1.0 : 0.42;
			float sw_vis = smoothstep(0.06, 0.58, abs_sx) * sw_lobe;
			if (sw_vis > 0.002) {
				float sw_cx = mix(0.32, 0.84, abs_sx);
				float sw_dx = (uv.x - sw_cx) / (0.095 + (uv.y - shelf_y) * 0.52);
				float sw_rip = 0.48 + 0.52 * smoothstep(0.26, 0.82, realism_fbm2(vec2(uv.x * 58.0 - spd_t * 1.15, uv.y * 160.0 + spd_t * 0.45)));
				float sw_wet = 0.28 + wet_slick * 0.78 + swash_sheet_amt * 0.68;
				float sw_val = exp(-(sw_dx * sw_dx)) * sw_y * sw_x_box * sw_vis * sw_rip * sw_wet;
				col += vec3(0.98, 0.75, 0.38) * shoulder * sw_val * (0.052 + 0.028 * surge);
			}
		}

		// Perspective-foreshortened anisotropic 2-octave "cat's-paw" rainwater puddle ripples (attenuated under HP bars!)
		float ripple_zone = smoothstep(0.585, 0.625, uv.y);
		if (ripple_zone > 0.005) {
			float sh_z = 1.0 / (shelf_depth + 0.18);
			float sh_x = (uv.x - 0.5) * 2.133333 * (sh_z * 0.42 + 0.58);
			float gust_macro = realism_fbm2(vec2(sh_x * 2.6 - spd_t * 0.62, sh_z * 3.1 + spd_t * 0.24));
			float gust_patch = smoothstep(0.36, 0.78, gust_macro);
			float pool_mask = smoothstep(0.14, 0.42, luma) * ripple_zone * (1.0 - smoothstep(0.72, 0.99, shelf_depth) * 0.42);
			float cat_env = gust_patch * pool_mask * hp_bar_calm;
			if (cat_env > 0.002) {
				vec2 cat_p = vec2(sh_x * 24.0 + sh_z * 9.5 - spd_t * 3.25, sh_z * 48.0 - sh_x * 6.0 + spd_t * 1.40);
				float cat_warp = (realism_vnoise(cat_p * 0.28 + vec2(3.7, 8.2)) - 0.5) * 1.85;
				float oct1 = realism_vnoise(cat_p + vec2(cat_warp, cat_warp * 0.65));
				float oct1_d = realism_vnoise(cat_p + vec2(cat_warp, cat_warp * 0.65 + 0.26)) - oct1;
				vec2 cat_p2 = vec2(sh_x * 46.0 - sh_z * 11.0 - spd_t * 4.40 + 11.4, sh_z * 86.0 + sh_x * 8.0 + spd_t * 1.95);
				float oct2 = realism_vnoise(cat_p2);
				float oct2_d = realism_vnoise(cat_p2 + vec2(0.0, 0.30)) - oct2;
				float cat_slope = oct1_d * 1.55 + oct2_d * 0.92;
				float cat_hi = smoothstep(0.06, 0.42, -cat_slope) * (0.45 + 0.55 * smoothstep(0.32, 0.78, oct1 * 0.64 + oct2 * 0.36));
				float cat_lo = smoothstep(0.08, 0.44, cat_slope);
				col *= 1.0 - cat_lo * cat_env * (0.048 + 0.024 * surge);
				vec3 cat_sky = mix(vec3(0.74, 0.82, 0.87), vec3(0.80, 0.89, 1.00), lt_flash * 0.65);
				col += cat_sky * shoulder * cat_hi * cat_env * (0.056 + 0.036 * surge + 0.022 * lt_flash);
			}
		}
	}

	// Fine midtone-weighted 24fps 35mm documentary photographic film grain (~0.024) + soft optical corner vignette (0.16)
	float film_luma = clamp(dot(col, vec3(0.299, 0.587, 0.114)), 0.0, 1.0);
	float mid_u = 2.0 * film_luma - 1.0;
	float grain_env = clamp(1.0 - mid_u * mid_u, 0.25, 1.0);
	float film_frame = floor(t * 24.0);
	float grain = (vg_hash21(floor(uv * vec2(1024.0, 480.0)) + vec2(film_frame * 17.3, film_frame * 31.7)) - 0.5) * 0.024 * grain_env;
	col += vec3(grain);

	vec2 vig_d = (uv - vec2(0.5, 0.5)) * vec2(1.16, 1.04);
	float vig = smoothstep(0.46, 0.96, dot(vig_d, vig_d));
	col *= 1.0 - vig * 0.16;

	// Subtle cool overcast exposure sweep on Boss cast surge
	if (surge > 0.01) {
		float wave_pos = fract(spd_t * 0.65);
		float wave_dist = abs(paint_order - wave_pos);
		float wave_band = exp(-(wave_dist * wave_dist) * 48.0) * surge;
		col += vec3(0.14, 0.17, 0.20) * shoulder * wave_band;
	}

	return clamp(col, vec3(0.0), vec3(1.0));
}

// Starry-Nightrider Dual-Phase Sliding UV Flow Advection driven by the corridor's OWN
// real structure-tensor brushstroke flow field (`van_gogh_corridor_flow.png`):
//   R, G = brushstroke tangent (vx, vy)
//   B    = brushstroke coherence (damped on iron lantern cores & armillary rings for crisp silhouettes)
//   A    = LIC-bristle-baked architectural paint_order (0.00 -> 1.00)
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
	if (mode > 6.5) {
		return sample_realism_corridor(
			use_prev, uv, tint, flow_spd, t, progress, surge, is_floor, floor_depth, is_fw, flow_dir, coh, paint_order
		);
	}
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
float eval_corridor_realism_aperture_sd(vec2 uv, float wp, float max_front) {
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

// One-shot radial transition wave radiating outward from the Imagination Beast's center:
//   - Ascii (entering OR exiting to Starry Night): quantized stepped ANSI character-block compile wave
//     with electric-cyan (#16EEFF) terminal cursor blocks & vivid BBS magenta (#FF44CC) scan wake!
//   - Maximalist (entering OR exiting to Starry Night): smooth 60 FPS 8-fold Gothic rose-window kaleidoscope
//     wave with molten burnished gold lead-came rim (#FFD85C) & 16-petal stained-glass wake!
//   - Aero (entering OR exiting to Starry Night): smooth 60 FPS iridescent soap-bubble & frosted-glass
//     refraction wave with curved bubble-lens distortion, glossy white-cyan crest & rainbow prism wake!
//   - InkWash (entering OR exiting to Starry Night): smooth 60 FPS capillary Xuan-paper ink-bleed wave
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
			// 35MM camera shutter / 6-blade optical aperture focus-pull wave
			sd = eval_corridor_realism_aperture_sd(uv, wp, max_front);
			target_mask = 1.0 - smoothstep(-0.0075, 0.0075, sd);
			if (abs(sd) < 0.075) {
				float pinch_u = sd / 0.022;
				float lens_pinch = exp(-(pinch_u * pinch_u)) * wave_env * (0.0050 * sin(sd * 92.0));
				sample_uv = clamp(uv - radial_dir * vec2(0.46875, 1.0) * lens_pinch, vec2(0.001), vec2(0.999));
			}
		} else if (use_ascii_wave) {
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

			// Subtle thin chromatic lens fringe right along the aperture boundary
			float ca_edge = (1.0 - smoothstep(0.0, 0.022, abs(sd))) * wave_env;
			vec3 ca_fringe = mix(vec3(0.26, 0.44, 0.56), vec3(0.56, 0.42, 0.28), smoothstep(-0.012, 0.012, sd));
			col += ca_fringe * shoulder * ca_edge * 0.14;

			if (target_is_realism) {
				// 1. Cold monochrome desaturation band ahead of the shutter ring stripping fantasy saturation!
				float pre_desat = smoothstep(-0.002, 0.012, sd) * (1.0 - smoothstep(0.026, 0.078, sd)) * wave_env;
				col = mix(col, cold_mono, pre_desat * 0.86);

				// 2. Dark mechanical iris bezel shadow immediately outside the optical flash edge
				float bezel_u = (sd - 0.012) / 0.007;
				float bezel_sh = exp(-(bezel_u * bezel_u)) * wave_env;
				col = mix(col, iris_bezel, bezel_sh * 0.44);

				// 3. Crisp focus-settled slate-silver optical lens ring just inside the aperture
				float wake = smoothstep(-0.044, -0.012, sd) * (1.0 - smoothstep(-0.006, 0.002, sd)) * wave_env;
				col += lens_silver * shoulder * wake * (0.14 + 0.14 * blade_seam);

				// 4. Razor-sharp white-silver camera shutter flash rim & 6-blade iris seam glints along sd = 0
				float rim_u = sd / 0.0090;
				float core_u = sd / 0.0036;
				float flash_rim = exp(-(rim_u * rim_u)) * wave_env;
				float flash_core = exp(-(core_u * core_u)) * wave_env;
				col = mix(col, lens_silver, flash_rim * 0.54);
				col = mix(col, optical_white, clamp(flash_core * (0.78 + 0.22 * blade_seam), 0.0, 0.94));
			} else {
				// Exiting Realism -> Starry Night: cold monochrome shutter aperture sweeps outward as color paint returns!
				float out_desat = smoothstep(0.004, 0.018, sd) * (1.0 - smoothstep(0.028, 0.072, sd)) * wave_env;
				col = mix(col, cold_mono, out_desat * 0.72);

				float oil_crest = smoothstep(-0.068, -0.016, sd) * (1.0 - smoothstep(-0.008, 0.004, sd)) * wave_env;
				float swirl_n = vg_vnoise(rel * 15.0 - vec2(t * 2.8, 0.0));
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

// Live animated directional bristle tip ripple strictly along local brushstroke tangent `dir`
float vg_brush_ripple(vec2 uv, vec2 dir, float t) {
	vec2 p = uv * vec2(2.1333, 1.0);
	vec2 d = normalize(dir + vec2(0.0001)) * 0.016;
	vec2 drift = dir * (t * 0.28);
	float s =
		vg_vnoise((p - d) * 24.0 - drift) * 0.30 +
		vg_vnoise( p      * 24.0 - drift) * 0.40 +
		vg_vnoise((p + d) * 24.0 - drift) * 0.30;
	return (s - 0.5);
}

void fragment() {
	float vg_p = clamp(van_gogh_progress, 0.0, 1.0);
	float vg_s = clamp(van_gogh_surge, 0.0, 1.0);
	bool vg_enabled = (vg_p > 0.005 && van_gogh_has_tex > 0.5);
	bool wave_on = (style_wave_active > 0.005 && prev_style_has_tex > 0.5);
	bool any_full_world = vg_enabled && (style_full_world > 0.5 || (wave_on && style_prev_full_world > 0.5));
	bool skip_base_tex = vg_enabled && style_full_world > 0.5 && vg_p >= 0.995 && (!wave_on || style_prev_full_world > 0.5);
	vec4 tex = vec4(0.0, 0.0, 0.0, 1.0);
	if (!skip_base_tex) {
		tex = texture(TEXTURE, UV);
		if (tex.a < 0.004 && !any_full_world) {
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
	vec3 vg_oil_wall = vec3(0.0);
	float oil_paint_mix = 0.0;
	float pre_wet_glaze = 0.0;
	float bristle_rim = 0.0;

	bool vg_full_oil = false;
	if (vg_enabled) {
		if (vg_p >= 0.995) {
			vg_oil_wall = sample_corridor_with_radial_wave(
				UV, t, vg_p, vg_s, is_floor, floor_depth, vg_flow_dir, vg_coh, vg_paint_order, vg_wave_mask
			);
			// Full Stage 3 fast-path: skip ALL underlying stone grading, floor pools, and 7 lantern loops (>50% ALU win!)
			vg_full_oil = true;
		} else if (!wave_on) {
			// Exact T1-T2 paint_order pre-test: ripple is in [-0.5, +0.5], so unpainted stone skips the full world shader,
			// and pixels outside the active frontier band skip vg_brush_ripple() completely!
			vec4 pre_fs = texture(van_gogh_corridor_flow, UV);
			bool is_realism_mode = style_motion_mode > 6.5;
			vg_flow_dir = is_realism_mode ? vec2(-0.78, 0.14) : (pre_fs.rg * 2.0 - 1.0);
			vg_coh = is_realism_mode ? pre_fs.r : pre_fs.b;
			vg_paint_order = pre_fs.a;

			float front = vg_p * 1.02;
			float ripple_amp = 0.032 * (0.40 + 0.60 * vg_coh) + 0.016 * vg_s;
			float max_shift = 0.5 * ripple_amp + 0.001;

			if (vg_p >= 0.04 && vg_paint_order <= front - 0.017 - max_shift) {
				oil_paint_mix = 1.0;
				vg_oil_wall = sample_corridor_with_radial_wave(
					UV, t, vg_p, vg_s, is_floor, floor_depth, vg_flow_dir, vg_coh, vg_paint_order, vg_wave_mask
				);
				vg_full_oil = true;
			} else if (vg_p <= 0.955 && vg_paint_order >= front + 0.105 + max_shift) {
				// Pure unpainted stone region ahead of wet glaze: skip both vg_brush_ripple and world shader!
			} else {
				float ripple = vg_brush_ripple(UV, vg_flow_dir, t);
				float active_mid = smoothstep(0.01, 0.07, vg_p) * (1.0 - smoothstep(0.94, 0.995, vg_p));
				float order_live = vg_paint_order + ripple * ripple_amp;

				if (vg_p <= 0.955 && vg_paint_order >= front + 0.017 + max_shift) {
					pre_wet_glaze = (1.0 - smoothstep(front, front + 0.105, order_live)) * active_mid;
				} else {
					oil_paint_mix = (1.0 - smoothstep(front - 0.017, front + 0.017, order_live)) * smoothstep(0.0, 0.04, vg_p);
					oil_paint_mix = mix(oil_paint_mix, 1.0, smoothstep(0.955, 0.995, vg_p));
					if (oil_paint_mix > 0.0001) {
						vg_oil_wall = sample_corridor_with_radial_wave(
							UV, t, vg_p, vg_s, is_floor, floor_depth, vg_flow_dir, vg_coh, vg_paint_order, vg_wave_mask
						);
					}
					if (oil_paint_mix >= 0.998) {
						vg_full_oil = true;
					} else {
						pre_wet_glaze = (1.0 - smoothstep(front, front + 0.105, order_live)) * (1.0 - oil_paint_mix) * active_mid;
						float edge_band = oil_paint_mix * (1.0 - oil_paint_mix) * 4.0;
						bristle_rim = edge_band * active_mid * clamp(0.45 + 0.95 * (ripple + 0.30), 0.0, 1.0) * (0.45 + 0.55 * vg_coh);
					}
				}
			}
		} else {
			vg_oil_wall = sample_corridor_with_radial_wave(
				UV, t, vg_p, vg_s, is_floor, floor_depth, vg_flow_dir, vg_coh, vg_paint_order, vg_wave_mask
			);
			float ripple = vg_brush_ripple(UV, vg_flow_dir, t);
			float front = vg_p * 1.02;
			float active_mid = smoothstep(0.01, 0.07, vg_p) * (1.0 - smoothstep(0.94, 0.995, vg_p));
			// Anisotropic bristle tongues aligned to local brushstroke/flow tangent for organic 0->33->66->100% reveal
			float order_live = vg_paint_order + ripple * (0.032 * (0.40 + 0.60 * vg_coh) + 0.016 * vg_s);

			oil_paint_mix = (1.0 - smoothstep(front - 0.017, front + 0.017, order_live)) * smoothstep(0.0, 0.04, vg_p);
			oil_paint_mix = mix(oil_paint_mix, 1.0, smoothstep(0.955, 0.995, vg_p));

			if (oil_paint_mix >= 0.998) {
				// Mid-stage fast-path: pixels already 100% painted (e.g. upper 66% in Stage 2) skip stone pass!
				vg_full_oil = true;
			} else {
				// Translucent style-matched wet underpainting glaze directly ahead of advancing frontier
				pre_wet_glaze = (1.0 - smoothstep(front, front + 0.105, order_live)) * (1.0 - oil_paint_mix) * active_mid;

				// Delicate frontier catchlight strictly on advancing coherent crests
				float edge_band = oil_paint_mix * (1.0 - oil_paint_mix) * 4.0;
				bristle_rim = edge_band * active_mid * clamp(0.45 + 0.95 * (ripple + 0.30), 0.0, 1.0) * (0.45 + 0.55 * vg_coh);
			}
		}
	}

	if (vg_full_oil) {
		float out_alpha = wave_on
			? mix(mix(tex.a, 1.0, style_prev_full_world), mix(tex.a, 1.0, style_full_world), vg_wave_mask)
			: mix(tex.a, 1.0, style_full_world);
		COLOR = vec4(clamp(vg_oil_wall * ui_bottom_calm, vec3(0.0), vec3(1.0)), out_alpha);
	} else if (tex.a < 0.004) {
		// Progressive opening paint-over inside the 4 Gothic window cutouts for a full-bleed world:
		// blend straight alpha over live intact SkyBackdrop with ZERO dark premultiplied fringe!
		float win_alpha = clamp(oil_paint_mix + bristle_rim * 0.30, 0.0, 1.0) * style_full_world;
		if (win_alpha < 0.004) {
			discard;
		}
		vec3 rim_tint = mix(style_wave_glow_color, style_wave_crest_color, vg_coh);
		vec3 win_col = vg_oil_wall * ui_bottom_calm;
		vec3 rim_shoulder = max(vec3(1.0) - win_col * 0.55, vec3(0.20));
		win_col += rim_tint * rim_shoulder * bristle_rim * (0.18 + 0.12 * vg_s);
		COLOR = vec4(clamp(win_col, vec3(0.0), vec3(1.0)), win_alpha);
	} else {
	float w_sum = max(mood_day + mood_dusk + mood_night, 0.0001);
	float wd = mood_day / w_sum;
	float wk = mood_dusk / w_sum;
	float wn = mood_night / w_sum;
	float dawn_k = dawn_cool_bias * dynamic_ray_active;

	vec3 base = tex.rgb;
	float luma = dot(base, vec3(0.299, 0.587, 0.114));

	vec3 graded = vec3(0.0);
	float dusk_cloud = 1.0;

	if (wd > 0.001) {
		vec3 day_shadow = vec3(0.90, 0.97, 1.09);
		vec3 day_lit    = vec3(1.25, 1.23, 1.17);
		vec3 col_day = base * mix(day_shadow, day_lit, smoothstep(0.15, 0.52, luma));
		col_day += vec3(0.024, 0.028, 0.034) * (1.0 - floor_depth * 0.45);
		graded += col_day * wd;
	}
	if (wk > 0.001) {
		dusk_cloud = periodic_cloud_pulse(UV.x, t);
		// Distinguish Crisp Morning Dawn (cool lavender shadows, peach-gold highlights) vs Molten Sunset (plum shadows, amber highlights)
		vec3 dusk_shadow = mix(vec3(0.74, 0.60, 0.76), vec3(0.76, 0.74, 0.90), dawn_k);
		vec3 dusk_lit    = mix(vec3(1.38, 0.94, 0.68), vec3(1.28, 1.08, 0.92), dawn_k);
		vec3 col_dusk = base * mix(dusk_shadow, dusk_lit, smoothstep(0.14, 0.50, luma));
		col_dusk *= mix(0.93, 1.06, dusk_cloud);
		vec3 dusk_air = mix(vec3(0.022, 0.010, 0.014), vec3(0.018, 0.018, 0.028), dawn_k);
		col_dusk += dusk_air * (1.0 - floor_depth * 0.50);
		graded += col_dusk * wk;
	}
	if (wn > 0.001) {
		vec3 night_shadow = vec3(0.40, 0.50, 0.74);
		vec3 night_lit    = vec3(0.78, 0.91, 1.16);
		vec3 col_night = base * mix(night_shadow, night_lit, smoothstep(0.14, 0.50, luma));
		col_night += vec3(0.005, 0.013, 0.030) * (1.0 - floor_depth * 0.46);
		graded += col_night * wn;
	}

	// --- Soft, broad dappled arched-window bounce light via 1 hardware textureLod() fetch ---
	if (is_floor > 0.001 && floor_light_strength > 0.001 && floor_depth < 0.92 && cycle_beam_scale > 0.004) {
		float static_slope = floor_light_slope_x * (wd * 0.94 + wk * 1.18 + wn * 0.88);
		float mood_slope = mix(static_slope, floor_light_slope_x, dynamic_ray_active);
		float zenith_soft = 1.0 - smoothstep(0.06, 0.30, abs(mood_slope));
		float proj_y = horizon_y - 0.05 - floor_depth * 0.40;
		float proj_x = UV.x - floor_depth * mood_slope;

		float pool_lod = 4.1 + floor_depth * 1.4 + zenith_soft * 0.55;
		float m_blur = sample_floor_mask_chained_lod(vec2(proj_x, proj_y), pool_lod);

		float seam_left = mix(smoothstep(0.0, 0.045, UV.x), 1.0, step(0.5, has_left_mask));
		float seam_right = mix((1.0 - smoothstep(0.955, 1.0, UV.x)), 1.0, step(0.5, has_right_neighbor));
		float seam_safe = seam_left * seam_right;
		float pool_fade = is_floor * smoothstep(0.03, 0.32, floor_depth) * (1.0 - smoothstep(0.56, 0.92, floor_depth)) * seam_safe;
		float cloud_mod = mix(1.0, dusk_cloud, wk);

		vec3 dusk_pool = mix(vec3(1.00, 0.66, 0.36), vec3(1.00, 0.82, 0.62), dawn_k);
		vec3 pool_col =
			vec3(0.98, 0.94, 0.82) * wd * 0.86 +
			dusk_pool * wk * 0.94 +
			vec3(0.58, 0.77, 1.00) * wn * 0.64;
		if (vg_p > 0.005) {
			// Style-matched Stage 1–2 window bounce light over still-stone flagstones
			float vg_swirl = 0.5 + 0.5 * sin(UV.x * TAU * 3.0 - t * 0.72);
			vec3 vg_pool = mix(style_wave_glow_color, style_wave_crest_color, 0.34 + 0.46 * vg_swirl);
			float stage1_boost = smoothstep(0.04, 0.36, vg_p);
			pool_col = mix(pool_col, vg_pool * (1.18 + 0.26 * vg_s), stage1_boost);
		}
		float stained_floor_boost = 1.0;
		if (stained_glass_strength > 0.005 && proj_x >= 0.0 && proj_x <= 1.0) {
			float color_lod = 3.2 + floor_depth * 1.5 + zenith_soft * 0.5;
			vec2 p_clamped = vec2(clamp(proj_x, 0.002, 0.998), clamp(proj_y, 0.02, horizon_y));
			vec3 g_col = textureLod(stained_glass_light, p_clamped, color_lod).rgb;
			float gl = dot(g_col, vec3(0.299, 0.587, 0.114));
			vec3 vivid_pool = clamp(mix(vec3(gl), g_col, 1.48) * 1.30, vec3(0.0), vec3(1.55));
			float mood_scale = wd * 0.94 + wk * 1.00 + wn * 0.76;
			pool_col = mix(pool_col, vivid_pool * mood_scale * (1.0 + 0.36 * refract_pulse), stained_glass_strength);
			float m_soft = sample_floor_mask_chained_lod(vec2(proj_x, proj_y), 4.6 + floor_depth * 1.6);
			m_blur = mix(m_blur, m_soft, stained_glass_strength * 0.65);
			pool_fade *= mix(1.0, 1.0 - smoothstep(0.46, 0.82, floor_depth), stained_glass_strength * 0.75);
			stained_floor_boost = mix(1.0, 1.32, stained_glass_strength);
		}

		float stone_grain = 0.64 + 0.82 * luma;
		// Retain soft overhead pools at Noon & Midnight instead of letting the floor go flat
		float zenith_floor_calm = mix(1.0, 0.74, zenith_soft);
		graded += pool_col * m_blur * pool_fade * floor_light_strength * 0.82 * stained_floor_boost * zenith_floor_calm * cloud_mod * stone_grain * cycle_beam_scale;
	}

	// --- Chromatic stained-glass bounce spill hugging the carved stone window embrasures ---
	if (stained_glass_strength > 0.005 && UV.y < horizon_y + 0.05 && cycle_beam_scale > 0.004) {
		float embrasure = textureLod(window_mask, clamp(UV, vec2(0.002), vec2(0.998)), 2.9).r;
		if (embrasure > 0.01) {
			vec3 spill_col = textureLod(stained_glass_light, clamp(UV, vec2(0.002), vec2(0.998)), 2.5).rgb;
			float sl = dot(spill_col, vec3(0.299, 0.587, 0.114));
			spill_col = clamp(mix(vec3(sl), spill_col, 1.45), vec3(0.0), vec3(1.4));
			float spill_mood = (wd * 0.30 + wk * 0.34 + wn * 0.24) * (1.0 + 0.45 * refract_pulse);
			graded += spill_col * embrasure * spill_mood * stained_glass_strength * (1.0 - is_floor * 0.65) * (0.65 + 0.55 * luma) * cycle_beam_scale;
		}
	}

	// --- Warm Architect wall-lantern local stone halos with soft highlight shoulder (zero white-clipped pillars!) ---
	float sconce_mood = wd * 0.16 + wk * 0.64 + wn * 1.02;
	if (sconce_glow_strength > 0.001 && sconce_mood > 0.01 && abs(UV.y - sconce_y) < 0.32) {
		float flicker = 0.94 + 0.06 * sin(t * 2.3 + UV.x * TAU * 2.0) * (0.7 + 0.3 * sin(t * 5.7 + UV.x * TAU));
		float s_acc = 0.0;
		s_acc += lantern_halo(UV, sconce_xs_a.x, sconce_y);
		s_acc += lantern_halo(UV, sconce_xs_a.y, sconce_y);
		s_acc += lantern_halo(UV, sconce_xs_a.z, sconce_y);
		s_acc += lantern_halo(UV, sconce_xs_a.w, sconce_y);
		s_acc += lantern_halo(UV, sconce_xs_b.x, sconce_y);
		s_acc += lantern_halo(UV, sconce_xs_b.y, sconce_y);
		s_acc += lantern_halo(UV, sconce_xs_b.z, sconce_y);
		if (s_acc > 0.001) {
			float wall_weight = 1.0 - is_floor * 0.78;
			vec3 lantern_col = mix(vec3(1.00, 0.78, 0.44), vec3(1.00, 0.66, 0.28), wn);
			vec3 stone_shoulder = max(vec3(1.0) - graded * 0.46, vec3(0.20));
			graded += lantern_col * stone_shoulder * s_acc * sconce_mood * sconce_glow_strength * flicker * wall_weight;
		}
	}

	graded *= ui_bottom_calm;

	// Living style-matched paint-over composite (Stages 1 & 2 progressive transition zones)
	float final_alpha = tex.a;
	if (vg_enabled) {
		vec3 glaze_tint = mix(vec3(0.64, 0.76, 1.04), style_wave_glow_color * 0.90 + vec3(0.28), style_full_world);
		vec3 glaze_add = style_wave_glow_color * (style_full_world > 0.5 ? 0.14 : 0.22);
		vec3 glazed_stone = mix(graded, graded * glaze_tint + glaze_add, pre_wet_glaze * 0.55);
		graded = mix(glazed_stone, vg_oil_wall * ui_bottom_calm, oil_paint_mix);

		// Style-matched frontier catchlight strictly on advancing coherent crests
		vec3 rim_tint = mix(style_wave_glow_color, style_wave_crest_color, vg_coh);
		vec3 rim_shoulder = max(vec3(1.0) - graded * 0.55, vec3(0.20));
		graded += rim_tint * rim_shoulder * bristle_rim * (0.16 + 0.11 * vg_s);
		final_alpha = mix(tex.a, max(tex.a, style_full_world), oil_paint_mix);
	}

	COLOR = vec4(clamp(graded, vec3(0.0), vec3(1.0)), final_alpha);
	}
}
