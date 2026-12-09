shader_type canvas_item;
render_mode unshaded;

// Lightweight mobile/GLES3.0 (Adreno/Mali/PowerVR) Act 3 "Journey" corridor + 8-style Imagination Beast shader.
// Preserves the exact uniform contract of journey_corridor_lighting.gdshader and all 8 real painted 2048x960 worlds,
// while eliminating dynamic loops, ternary sampler selectors, inverted smoothstep(), multi-octave FBM storms, and
// excessive register pressure that can trigger KGSL/TDR GPU hangs on mobile OpenGL ES 3.2 drivers.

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

vec2 compute_mobile_style_uv(vec2 uv, vec4 flow, float mode, float flow_spd, float t, float surge, float is_floor) {
	vec2 dir = flow.rg * 2.0 - 1.0;
	float coh = flow.b;
	vec2 aspect_inv = vec2(0.46875, 1.0);
	float spd = max(flow_spd, 0.0);

	if (mode > 6.5) {
		// Realism (mode 7): gentle North Atlantic ocean wave sway strictly inside distant sea band (0.373..0.540)
		float sea_band = smoothstep(0.372, 0.405, uv.y) * (1.0 - smoothstep(0.515, 0.544, uv.y));
		float swell = sin(uv.x * 26.0 - t * 1.35 * spd + uv.y * 18.0) * 0.0018
		            + cos(uv.x * 48.0 + t * 1.95 * spd - uv.y * 34.0) * 0.0008;
		float chop_y = sin(uv.x * 32.0 + t * 1.60 * spd) * 0.0009;
		return clamp(uv + vec2(swell, chop_y) * sea_band * (1.0 + 0.45 * surge), vec2(0.001), vec2(0.999));
	}
	if (mode > 5.5) {
		// Ascii (mode 6): crisp stepped 12 FPS pixel lock (no subpixel blur)
		return clamp(uv, vec2(0.001), vec2(0.999));
	}
	if (mode > 4.5) {
		// Maximalist (mode 5): micro-shimmer along illuminated stained-glass flow
		float shimmer = sin(t * 1.4 * spd + uv.x * 12.0 + uv.y * 8.0) * 0.0012 * (1.0 - is_floor * 0.75);
		return clamp(uv + dir * aspect_inv * shimmer * (0.4 + 0.6 * coh), vec2(0.001), vec2(0.999));
	}
	if (mode > 3.5) {
		// Frutiger Aero (mode 4): gentle shallow lagoon ripple strictly below horizon (0.542)
		float water = smoothstep(0.535, 0.585, uv.y);
		float rip_x = sin(uv.y * 42.0 - t * 2.2 * spd + uv.x * 14.0) * 0.0024;
		float rip_y = cos(uv.x * 28.0 + t * 1.7 * spd) * 0.0008;
		return clamp(uv + vec2(rip_x, rip_y) * water * (1.0 + 0.35 * surge), vec2(0.001), vec2(0.999));
	}
	if (mode > 2.5) {
		// Song-Yuan InkWash (mode 3): subtle horizontal mist breath near valley horizon (0.515)
		float mu = (uv.y - 0.515) / 0.14;
		float mist_w = exp(-(mu * mu));
		float drift = sin(t * 0.9 * spd + uv.y * 16.0 + uv.x * 7.0) * 0.0018 * mist_w;
		return clamp(uv + vec2(drift, 0.0), vec2(0.001), vec2(0.999));
	}
	if (mode > 1.5) {
		// Picasso (mode 2): 9 FPS subtle planar breathing above floor
		float qt = floor(t * 9.0 * spd) / 9.0;
		float upper = 1.0 - smoothstep(0.49, 0.56, uv.y) * 0.85;
		vec2 off = vec2(sin(qt * 1.7 + uv.y * 3.0) * 0.0005, cos(qt * 2.1 + uv.x * 3.0) * 0.0006) * upper;
		return clamp(uv + off, vec2(0.001), vec2(0.999));
	}
	if (mode > 0.5) {
		// Collage (mode 1): 7 FPS paper-theatre cutout breathing above stage horizon
		float qt = floor(t * 7.0 * spd) / 7.0;
		float upper = 1.0 - smoothstep(0.52, 0.60, uv.y) * 0.88;
		vec2 off = vec2(sin(qt * 1.9 + uv.y * 2.4) * 0.0006, cos(qt * 2.3 + uv.x * 3.1) * 0.0007) * upper;
		return clamp(uv + off, vec2(0.001), vec2(0.999));
	}

	// Starry Night (mode 0): single-tap smooth oscillating impasto flow advection (0 ghosting, 1 texture fetch!)
	float osc = sin(t * (1.35 + 0.55 * surge) * spd + uv.x * 11.0 + uv.y * 8.0);
	float amp = (0.0038 + 0.0024 * surge) * (0.35 + 0.65 * coh) * (1.0 - is_floor * 0.42);
	return clamp(uv - dir * aspect_inv * (osc * amp), vec2(0.001), vec2(0.999));
}

vec3 grade_mobile_style_sample(
	vec3 raw,
	vec4 flow,
	vec2 uv,
	float mode,
	float flow_spd,
	float t,
	float progress,
	float surge,
	float is_floor,
	float floor_depth,
	vec3 tint
) {
	vec3 col = raw * tint;
	float luma = dot(col, vec3(0.299, 0.587, 0.114));
	float coh = flow.b;
	float paint_order = flow.a;
	vec3 shoulder = max(vec3(1.0) - col * 0.68, vec3(0.14));
	float spd = max(flow_spd, 0.0);

	if (mode > 6.5) {
		// Realism (mode 7): stormy North Atlantic overcast contrast + sweeping lighthouse beam at (0.2907, 0.1120)
		vec2 lh = (uv - vec2(0.2907, 0.1120)) * vec2(2.133333, 1.0);
		float lh_r = length(lh);
		float lh_halo = exp(-lh_r * 16.0) * (0.86 + 0.14 * sin(t * 2.4));
		float sweep_ang = sin(t * 0.52 * spd) * 0.42 + 0.14;
		vec2 sweep_dir = vec2(cos(sweep_ang), sin(sweep_ang) * 0.35);
		float beam_dot = lh_r > 0.002 ? dot(lh / lh_r, sweep_dir) : 0.0;
		float beam_cone = smoothstep(0.92, 0.996, abs(beam_dot)) * exp(-lh_r * 2.2) * (1.0 - smoothstep(0.36, 0.44, uv.y));
		col += vec3(0.96, 0.90, 0.72) * shoulder * (lh_halo * 0.34 + beam_cone * 0.16) * (1.0 + 0.35 * surge);

		// Subtle wet-basalt surf sheen strictly below shelf horizon (y = 0.5406)
		float wet_band = smoothstep(0.540, 0.620, uv.y) * (1.0 - smoothstep(0.76, 0.94, uv.y));
		float wet_glint = 0.5 + 0.5 * sin(uv.x * 24.0 - t * 1.15 * spd + uv.y * 12.0);
		col += vec3(0.12, 0.17, 0.21) * wet_band * wet_glint * smoothstep(0.16, 0.55, luma) * 0.22;

		// Cool documentary edge vignette for actor figure-ground clarity
		float ex = abs(uv.x - 0.5) * 2.0;
		col *= 1.0 - smoothstep(0.65, 1.0, ex) * 0.12;
	} else if (mode > 5.5) {
		// Ascii (mode 6): lightweight inline CRT scanline & phosphor hum (replaces heavy mobile BackBufferCopy!)
		float qt = floor(t * 12.0 * spd) / 12.0;
		float scan = 0.94 + 0.06 * sin(uv.y * 480.0);
		float roll_y = fract(uv.y - qt * 0.14);
		float roll_d = roll_y - 0.5;
		float sweep = exp(-(roll_d * roll_d) * 55.0) * 0.075;
		col = col * scan + vec3(0.06, 0.22, 0.14) * shoulder * (sweep + surge * 0.08);
	} else if (mode > 4.5) {
		// Maximalist (mode 5): warm gilded filigree gleam across highlights
		float warm = clamp((col.r * 0.62 + col.g * 0.38) - col.b * 0.55, 0.0, 1.0);
		float glint = 0.5 + 0.5 * sin(uv.x * 18.0 - uv.y * 12.0 - t * 2.0 * spd);
		col += vec3(0.26, 0.20, 0.07) * warm * shoulder * (0.16 + 0.22 * glint + 0.24 * surge);
	} else if (mode > 3.5) {
		// Frutiger Aero (mode 4): airy cyan-white caustic glass sheen
		float caustic = 0.5 + 0.5 * sin(uv.x * 28.0 + t * 1.9 * spd + sin(uv.y * 18.0 - t * 1.3));
		float water = smoothstep(0.52, 0.72, uv.y);
		col += vec3(0.14, 0.28, 0.34) * shoulder * caustic * (0.06 + 0.14 * water + 0.14 * surge);
	} else if (mode > 2.5) {
		// Song-Yuan InkWash (mode 3): subtle drifting rice-paper mist veil near valley horizon
		float mb_u = (uv.y - 0.515) / 0.11;
		float mist_band = exp(-(mb_u * mb_u));
		float mist_w = 0.5 + 0.5 * sin(uv.x * 11.0 - t * 0.55 * spd + uv.y * 7.0);
		col = mix(col, vec3(0.90, 0.87, 0.80), mist_band * mist_w * 0.14);
	} else if (mode > 1.5) {
		// Picasso (mode 2): 9 FPS subtle Synthetic Cubism gallery warmth
		float qt = floor(t * 9.0 * spd) / 9.0;
		float warm = clamp(col.r - col.b * 0.55, 0.0, 1.0);
		col += vec3(0.11, 0.08, 0.03) * warm * shoulder * (0.16 + 0.08 * sin(qt * 2.7 + uv.x * 8.0) + 0.18 * surge);
	} else if (mode > 0.5) {
		// Collage (mode 1): 7 FPS warm Victorian brass/parchment candle flicker
		float qt = floor(t * 7.0 * spd) / 7.0;
		float warm = clamp((col.r * 0.62 + col.g * 0.38) - col.b * 0.60, 0.0, 1.0);
		float flick = 0.90 + 0.10 * sin(qt * 3.8 + uv.x * 13.0);
		col += vec3(0.16, 0.115, 0.04) * warm * shoulder * (0.14 + 0.28 * surge) * flick * (1.0 - is_floor * 0.55);
	} else {
		// Starry Night (mode 0): rich cobalt-gold oil breath + calm Prussian combat floor staging
		float warm_glow = clamp((col.r * 0.60 + col.g * 0.40) - col.b * 0.58, 0.0, 1.0);
		float blue_rich = clamp(col.b - max(col.r, col.g) * 0.70, 0.0, 1.0);
		float breath = 0.90 + 0.10 * sin(t * 2.1 + uv.x * 14.0 + uv.y * 9.0);
		float floor_calm = 1.0 - is_floor * smoothstep(0.08, 0.58, floor_depth) * 0.46;
		col += vec3(0.18, 0.13, 0.025) * warm_glow * shoulder * (0.20 + 0.28 * progress + 0.42 * surge) * breath * floor_calm;
		col += vec3(0.014, 0.048, 0.125) * blue_rich * shoulder * (0.18 + 0.24 * progress);

		float stage_band = is_floor * smoothstep(0.08, 0.42, floor_depth);
		float glare_tame = smoothstep(0.24, 0.72, luma) * stage_band;
		col = mix(col, col * vec3(0.76, 0.81, 0.92), glare_tame * 0.36);
		col *= mix(1.0, 0.86, stage_band * (1.0 - smoothstep(0.75, 1.0, floor_depth) * 0.35));

		float ex = abs(uv.x - 0.5) * 2.0;
		col *= 1.0 - smoothstep(0.68, 1.0, ex) * 0.10;

		if (surge > 0.01) {
			float wp = fract(t * 0.72);
			float wd = paint_order - wp;
			float band = exp(-(wd * wd) * 42.0) * surge;
			vec3 wt = mix(style_wave_glow_color, style_wave_crest_color, clamp(warm_glow * 1.6 + 0.25, 0.0, 1.0));
			col += wt * shoulder * band * (0.18 + 0.18 * coh);
		}
	}

	return clamp(col, vec3(0.0), vec3(1.0));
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

	float vg_coh = 0.5;
	float vg_paint_order = 1.0;
	float vg_wave_mask = 1.0;
	vec3 vg_oil_wall = vec3(0.0);
	float oil_paint_mix = 0.0;
	float pre_wet_glaze = 0.0;
	float bristle_rim = 0.0;
	bool vg_full_oil = false;

	if (vg_enabled) {
		bool need_style_sample = true;
		vec4 prefetched_flow = vec4(0.5, 0.5, 0.5, 1.0);
		bool has_prefetched_flow = false;
		if (!wave_on && vg_p < 0.995) {
			prefetched_flow = texture(van_gogh_corridor_flow, UV);
			has_prefetched_flow = true;
			vg_coh = prefetched_flow.b;
			vg_paint_order = prefetched_flow.a;
			float front = vg_p * 1.02;
			float ripple_amp = 0.028 * (0.40 + 0.60 * vg_coh) + 0.014 * vg_s;
			float max_shift = 0.45 * ripple_amp + 0.001;
			if (vg_p >= 0.04 && vg_paint_order <= front - 0.018 - max_shift) {
				oil_paint_mix = 1.0;
				vg_full_oil = true;
			} else if (vg_p <= 0.955 && vg_paint_order >= front + 0.105 + max_shift) {
				need_style_sample = false;
			} else {
				float ripple = sin(UV.x * 46.0 - t * 1.1) * cos(UV.y * 28.0 + t * 0.8) * 0.45;
				float active_mid = smoothstep(0.01, 0.07, vg_p) * (1.0 - smoothstep(0.94, 0.995, vg_p));
				float order_live = vg_paint_order + ripple * ripple_amp;
				oil_paint_mix = (1.0 - smoothstep(front - 0.018, front + 0.018, order_live)) * smoothstep(0.0, 0.04, vg_p);
				oil_paint_mix = mix(oil_paint_mix, 1.0, smoothstep(0.955, 0.995, vg_p));
				if (oil_paint_mix >= 0.998) {
					vg_full_oil = true;
				} else {
					pre_wet_glaze = (1.0 - smoothstep(front, front + 0.105, order_live)) * (1.0 - oil_paint_mix) * active_mid;
					float edge_band = oil_paint_mix * (1.0 - oil_paint_mix) * 4.0;
					bristle_rim = edge_band * active_mid * clamp(0.50 + 0.70 * ripple, 0.0, 1.0) * (0.45 + 0.55 * vg_coh);
					if (oil_paint_mix <= 0.0001) {
						need_style_sample = false;
					}
				}
			}
		}

		float wp = clamp(style_wave_progress, 0.0, 1.0);
		float target_mask = 1.0;
		float wave_env = 0.0;
		float sd = 0.0;
		float ang = 0.0;
		bool use_realism_wave = false;
		bool target_is_realism = style_motion_mode > 6.5;
		vec2 sample_uv = UV;

		if (wave_on) {
			vec2 rel = (UV - style_wave_origin) * vec2(2.133333, 1.0);
			float r = length(rel);
			ang = (r > 0.0001) ? atan(rel.y, rel.x) : 0.0;
			vec2 radial_dir = (r > 0.0001) ? (rel / r) : vec2(1.0, 0.0);

			float max_dx = max(style_wave_origin.x, 1.0 - style_wave_origin.x) * 2.133333;
			float max_dy = max(style_wave_origin.y, 1.0 - style_wave_origin.y);
			float max_front = sqrt(max_dx * max_dx + max_dy * max_dy) + 0.24;

			bool prev_is_realism = style_prev_motion_mode > 6.5;
			bool sdf_use_prev = (style_wave_sdf_mode >= 0.5 && style_wave_sdf_mode < 1.5);
			bool sdf_force_starry = (style_wave_sdf_mode >= 1.5);
			use_realism_wave = !sdf_force_starry && (sdf_use_prev ? prev_is_realism : (target_is_realism || (style_motion_mode < 0.5 && prev_is_realism)));
			wave_env = smoothstep(0.0, 0.04, wp) * (1.0 - smoothstep(0.93, 1.0, wp)) * style_wave_active;

			if (use_realism_wave) {
				float rot_ang = ang + wp * 0.52;
				float hex_mod = cos(rot_ang * 6.0) * 0.018;
				sd = r - (wp * max_front + hex_mod);
				target_mask = 1.0 - smoothstep(-0.010, 0.010, sd);
			} else {
				float undul = sin(ang * 5.0 + wp * 4.5) * 0.044 + cos(ang * 9.0 - wp * 6.0) * 0.022;
				sd = r - (wp * max_front + undul);
				float feather = 0.036 + 0.020 * (1.0 - wp);
				target_mask = 1.0 - smoothstep(-feather, feather, sd);
				if (abs(sd) < 0.35) {
					float crest_push = exp(-(sd * sd) * 84.0) * wave_env * 0.012;
					sample_uv = clamp(UV - radial_dir * vec2(0.46875, 1.0) * crest_push, vec2(0.001), vec2(0.999));
				}
			}
			vg_wave_mask = target_mask;
		}

		// Direct unrolled sampling (ZERO loops, ZERO ternary sampler selectors for Adreno GLES 3.00!)
		vec3 next_col = vec3(0.0);
		vec3 prev_col = vec3(0.0);
		if (need_style_sample && target_mask > 0.002) {
			bool next_uses_flow = (style_motion_mode <= 0.5) || (style_motion_mode > 4.5 && style_motion_mode <= 5.5) || vg_p < 0.995;
			vec4 f_next = vec4(0.5, 0.5, 0.5, 1.0);
			if (has_prefetched_flow) {
				f_next = prefetched_flow;
			} else if (next_uses_flow) {
				f_next = texture(van_gogh_corridor_flow, sample_uv);
			}
			vg_coh = f_next.b;
			vg_paint_order = f_next.a;
			vec2 uv_n = compute_mobile_style_uv(sample_uv, f_next, style_motion_mode, style_flow_speed, t, vg_s, is_floor);
			vec3 raw_n = texture(van_gogh_oil_corridor, uv_n).rgb;
			next_col = grade_mobile_style_sample(raw_n, f_next, sample_uv, style_motion_mode, style_flow_speed, t, vg_p, vg_s, is_floor, floor_depth, style_target_tint);
		}
		if (wave_on && target_mask < 0.998) {
			bool prev_uses_flow = (style_prev_motion_mode <= 0.5) || (style_prev_motion_mode > 4.5 && style_prev_motion_mode <= 5.5);
			vec4 f_prev = vec4(0.5, 0.5, 0.5, 1.0);
			if (prev_uses_flow) {
				f_prev = texture(prev_style_flow, sample_uv);
			}
			vec2 uv_p = compute_mobile_style_uv(sample_uv, f_prev, style_prev_motion_mode, style_prev_flow_speed, t, vg_s, is_floor);
			vec3 raw_p = texture(prev_style_corridor, uv_p).rgb;
			prev_col = grade_mobile_style_sample(raw_p, f_prev, sample_uv, style_prev_motion_mode, style_prev_flow_speed, t, vg_p, vg_s, is_floor, floor_depth, style_prev_tint);
		}

		vg_oil_wall = !wave_on
			? next_col
			: (target_mask >= 0.998 ? next_col : (target_mask <= 0.002 ? prev_col : mix(prev_col, next_col, target_mask)));

		if (wave_on && wave_env > 0.002) {
			if (use_realism_wave) {
				if (abs(sd) < 0.095) {
					float w_luma = dot(vg_oil_wall, vec3(0.299, 0.587, 0.114));
					vec3 cold_mono = vec3(w_luma) * vec3(0.91, 0.95, 0.99);
					float desat_band = smoothstep(0.0, 0.014, sd) * (1.0 - smoothstep(0.026, 0.072, sd)) * wave_env;
					vg_oil_wall = mix(vg_oil_wall, cold_mono, desat_band * (target_is_realism ? 0.82 : 0.55));
					float rim_u = sd / 0.010;
					float rim = exp(-(rim_u * rim_u)) * wave_env;
					float blade = 1.0 - smoothstep(0.02, 0.07, abs(fract((ang + wp * 0.52 + PI) * (6.0 / TAU)) - 0.5));
					vg_oil_wall = mix(vg_oil_wall, vec3(0.92, 0.96, 0.99), clamp(rim * (0.72 + 0.24 * blade), 0.0, 0.92));
				}
			} else if (abs(sd) < 0.80) {
				vec3 crest_sh = max(vec3(1.0) - vg_oil_wall * 0.62, vec3(0.16));
				float crest = exp(-(sd * sd) * 90.0) * wave_env;
				float wake = exp(-(sd * sd) * 16.0) * (1.0 - smoothstep(-0.02, 0.06, sd)) * wave_env;
				vg_oil_wall += (style_wave_crest_color * crest * 0.56 + style_wave_glow_color * wake * 0.24) * crest_sh;
			}
			vg_oil_wall = clamp(vg_oil_wall, vec3(0.0), vec3(1.0));
		}

		if (vg_p >= 0.995) {
			vg_full_oil = true;
		} else if (wave_on) {
			float ripple = sin(UV.x * 46.0 - t * 1.1) * cos(UV.y * 28.0 + t * 0.8) * 0.45;
			float front = vg_p * 1.02;
			float active_mid = smoothstep(0.01, 0.07, vg_p) * (1.0 - smoothstep(0.94, 0.995, vg_p));
			float order_live = vg_paint_order + ripple * (0.028 * (0.40 + 0.60 * vg_coh) + 0.014 * vg_s);
			oil_paint_mix = (1.0 - smoothstep(front - 0.018, front + 0.018, order_live)) * smoothstep(0.0, 0.04, vg_p);
			oil_paint_mix = mix(oil_paint_mix, 1.0, smoothstep(0.955, 0.995, vg_p));

			if (oil_paint_mix >= 0.998) {
				vg_full_oil = true;
			} else {
				pre_wet_glaze = (1.0 - smoothstep(front, front + 0.105, order_live)) * (1.0 - oil_paint_mix) * active_mid;
				float edge_band = oil_paint_mix * (1.0 - oil_paint_mix) * 4.0;
				bristle_rim = edge_band * active_mid * clamp(0.50 + 0.70 * ripple, 0.0, 1.0) * (0.45 + 0.55 * vg_coh);
			}
		}
	}

	if (vg_full_oil) {
		float out_alpha = wave_on
			? mix(mix(tex.a, 1.0, style_prev_full_world), mix(tex.a, 1.0, style_full_world), vg_wave_mask)
			: mix(tex.a, 1.0, style_full_world);
		COLOR = vec4(clamp(vg_oil_wall * ui_bottom_calm, vec3(0.0), vec3(1.0)), out_alpha);
	} else if (tex.a < 0.004) {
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
			vec3 col_day = base * mix(vec3(0.90, 0.97, 1.09), vec3(1.25, 1.23, 1.17), smoothstep(0.15, 0.52, luma));
			col_day += vec3(0.024, 0.028, 0.034) * (1.0 - floor_depth * 0.45);
			graded += col_day * wd;
		}
		if (wk > 0.001) {
			dusk_cloud = periodic_cloud_pulse(UV.x, t);
			vec3 dusk_shadow = mix(vec3(0.74, 0.60, 0.76), vec3(0.76, 0.74, 0.90), dawn_k);
			vec3 dusk_lit    = mix(vec3(1.38, 0.94, 0.68), vec3(1.28, 1.08, 0.92), dawn_k);
			vec3 col_dusk = base * mix(dusk_shadow, dusk_lit, smoothstep(0.14, 0.50, luma)) * mix(0.93, 1.06, dusk_cloud);
			col_dusk += mix(vec3(0.022, 0.010, 0.014), vec3(0.018, 0.018, 0.028), dawn_k) * (1.0 - floor_depth * 0.50);
			graded += col_dusk * wk;
		}
		if (wn > 0.001) {
			vec3 col_night = base * mix(vec3(0.40, 0.50, 0.74), vec3(0.78, 0.91, 1.16), smoothstep(0.14, 0.50, luma));
			col_night += vec3(0.005, 0.013, 0.030) * (1.0 - floor_depth * 0.46);
			graded += col_night * wn;
		}

		if (is_floor > 0.001 && floor_light_strength > 0.001 && floor_depth < 0.92 && cycle_beam_scale > 0.004) {
			float static_slope = floor_light_slope_x * (wd * 0.94 + wk * 1.18 + wn * 0.88);
			float mood_slope = mix(static_slope, floor_light_slope_x, dynamic_ray_active);
			float zenith_soft = 1.0 - smoothstep(0.06, 0.30, abs(mood_slope));
			float proj_y = horizon_y - 0.05 - floor_depth * 0.40;
			float proj_x = UV.x - floor_depth * mood_slope;
			float pool_lod = 4.1 + floor_depth * 1.4 + zenith_soft * 0.55;
			float m_blur = sample_floor_mask_chained_lod(vec2(proj_x, proj_y), pool_lod);

			float seam_left = mix(smoothstep(0.0, 0.045, UV.x), 1.0, step(0.5, has_left_mask));
			float seam_right = mix(1.0 - smoothstep(0.955, 1.0, UV.x), 1.0, step(0.5, has_right_neighbor));
			float pool_fade = is_floor * smoothstep(0.03, 0.32, floor_depth) * (1.0 - smoothstep(0.56, 0.92, floor_depth)) * (seam_left * seam_right);
			float cloud_mod = mix(1.0, dusk_cloud, wk);

			vec3 dusk_pool = mix(vec3(1.00, 0.66, 0.36), vec3(1.00, 0.82, 0.62), dawn_k);
			vec3 pool_col = vec3(0.98, 0.94, 0.82) * wd * 0.86 + dusk_pool * wk * 0.94 + vec3(0.58, 0.77, 1.00) * wn * 0.64;
			if (vg_p > 0.005) {
				float vg_swirl = 0.5 + 0.5 * sin(UV.x * TAU * 3.0 - t * 0.72);
				vec3 vg_pool = mix(style_wave_glow_color, style_wave_crest_color, 0.34 + 0.46 * vg_swirl);
				pool_col = mix(pool_col, vg_pool * (1.18 + 0.26 * vg_s), smoothstep(0.04, 0.36, vg_p));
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
				pool_fade *= mix(1.0, 1.0 - smoothstep(0.46, 0.82, floor_depth), stained_glass_strength * 0.75);
				stained_floor_boost = mix(1.0, 1.32, stained_glass_strength);
			}
			float stone_grain = 0.64 + 0.82 * luma;
			float zenith_floor_calm = mix(1.0, 0.74, zenith_soft);
			graded += pool_col * m_blur * pool_fade * floor_light_strength * 0.82 * stained_floor_boost * zenith_floor_calm * cloud_mod * stone_grain * cycle_beam_scale;
		}

		float sconce_mood = wd * 0.16 + wk * 0.64 + wn * 1.02;
		if (sconce_glow_strength > 0.001 && sconce_mood > 0.01 && abs(UV.y - sconce_y) < 0.32) {
			float flicker = 0.94 + 0.06 * sin(t * 2.3 + UV.x * TAU * 2.0);
			float s_acc = lantern_halo(UV, sconce_xs_a.x, sconce_y)
			            + lantern_halo(UV, sconce_xs_a.y, sconce_y)
			            + lantern_halo(UV, sconce_xs_a.z, sconce_y)
			            + lantern_halo(UV, sconce_xs_a.w, sconce_y)
			            + lantern_halo(UV, sconce_xs_b.x, sconce_y)
			            + lantern_halo(UV, sconce_xs_b.y, sconce_y)
			            + lantern_halo(UV, sconce_xs_b.z, sconce_y);
			if (s_acc > 0.001) {
				float wall_weight = 1.0 - is_floor * 0.78;
				vec3 lantern_col = mix(vec3(1.00, 0.78, 0.44), vec3(1.00, 0.66, 0.28), wn);
				vec3 stone_shoulder = max(vec3(1.0) - graded * 0.46, vec3(0.20));
				graded += lantern_col * stone_shoulder * s_acc * sconce_mood * sconce_glow_strength * flicker * wall_weight;
			}
		}

		graded *= ui_bottom_calm;

		float final_alpha = tex.a;
		if (vg_enabled) {
			vec3 glaze_tint = mix(vec3(0.64, 0.76, 1.04), style_wave_glow_color * 0.90 + vec3(0.28), style_full_world);
			vec3 glaze_add = style_wave_glow_color * (style_full_world > 0.5 ? 0.14 : 0.22);
			vec3 glazed_stone = mix(graded, graded * glaze_tint + glaze_add, pre_wet_glaze * 0.55);
			graded = mix(glazed_stone, vg_oil_wall * ui_bottom_calm, oil_paint_mix);
			vec3 rim_tint = mix(style_wave_glow_color, style_wave_crest_color, vg_coh);
			vec3 rim_shoulder = max(vec3(1.0) - graded * 0.55, vec3(0.20));
			graded += rim_tint * rim_shoulder * bristle_rim * (0.16 + 0.11 * vg_s);
			final_alpha = mix(tex.a, max(tex.a, style_full_world), oil_paint_mix);
		}

		COLOR = vec4(clamp(graded, vec3(0.0), vec3(1.0)), final_alpha);
	}
}
