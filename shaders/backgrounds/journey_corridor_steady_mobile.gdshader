shader_type canvas_item;
render_mode unshaded;

// Ultra-lightweight steady-state mobile/GLES3.0 (Adreno/Mali/PowerVR) Imagination Beast shader.
// Used when van_gogh_progress >= 0.995 and no radial wave is active.
// Preserves the exact uniform contract of journey_corridor_lighting_mobile.gdshader and all 8 Worlds (0..7),
// while eliminating Stone corridor shading, floor window-mask pools, sconces, stained glass, prev-style
// dual sampling, progressive reveal branching, and radial wave SDFs completely.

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

vec2 compute_mobile_style_uv(vec2 uv, vec4 flow, float mode, float flow_spd, float t, float surge, float is_floor) {
	vec2 dir = flow.rg * 2.0 - 1.0;
	float coh = flow.b;
	vec2 aspect_inv = vec2(0.46875, 1.0);
	float spd = max(flow_spd, 0.0);

	if (mode > 6.5) {
		float sea_band = smoothstep(0.372, 0.405, uv.y) * (1.0 - smoothstep(0.515, 0.544, uv.y));
		float swell = sin(uv.x * 26.0 - t * 1.35 * spd + uv.y * 18.0) * 0.0018
		            + cos(uv.x * 48.0 + t * 1.95 * spd - uv.y * 34.0) * 0.0008;
		float chop_y = sin(uv.x * 32.0 + t * 1.60 * spd) * 0.0009;
		return clamp(uv + vec2(swell, chop_y) * sea_band * (1.0 + 0.45 * surge), vec2(0.001), vec2(0.999));
	}
	if (mode > 5.5) {
		return clamp(uv, vec2(0.001), vec2(0.999));
	}
	if (mode > 4.5) {
		float shimmer = sin(t * 1.4 * spd + uv.x * 12.0 + uv.y * 8.0) * 0.0012 * (1.0 - is_floor * 0.75);
		return clamp(uv + dir * aspect_inv * shimmer * (0.4 + 0.6 * coh), vec2(0.001), vec2(0.999));
	}
	if (mode > 3.5) {
		float water = smoothstep(0.535, 0.585, uv.y);
		float rip_x = sin(uv.y * 42.0 - t * 2.2 * spd + uv.x * 14.0) * 0.0024;
		float rip_y = cos(uv.x * 28.0 + t * 1.7 * spd) * 0.0008;
		return clamp(uv + vec2(rip_x, rip_y) * water * (1.0 + 0.35 * surge), vec2(0.001), vec2(0.999));
	}
	if (mode > 2.5) {
		float mu = (uv.y - 0.515) / 0.14;
		float mist_w = exp(-(mu * mu));
		float drift = sin(t * 0.9 * spd + uv.y * 16.0 + uv.x * 7.0) * 0.0018 * mist_w;
		return clamp(uv + vec2(drift, 0.0), vec2(0.001), vec2(0.999));
	}
	if (mode > 1.5) {
		float qt = floor(t * 9.0 * spd) / 9.0;
		float upper = 1.0 - smoothstep(0.49, 0.56, uv.y) * 0.85;
		vec2 off = vec2(sin(qt * 1.7 + uv.y * 3.0) * 0.0005, cos(qt * 2.1 + uv.x * 3.0) * 0.0006) * upper;
		return clamp(uv + off, vec2(0.001), vec2(0.999));
	}
	if (mode > 0.5) {
		float qt = floor(t * 7.0 * spd) / 7.0;
		float upper = 1.0 - smoothstep(0.52, 0.60, uv.y) * 0.88;
		vec2 off = vec2(sin(qt * 1.9 + uv.y * 2.4) * 0.0006, cos(qt * 2.3 + uv.x * 3.1) * 0.0007) * upper;
		return clamp(uv + off, vec2(0.001), vec2(0.999));
	}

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
		vec2 lh = (uv - vec2(0.2907, 0.1120)) * vec2(2.133333, 1.0);
		float lh_r = length(lh);
		float lh_halo = exp(-lh_r * 16.0) * (0.86 + 0.14 * sin(t * 2.4));
		float sweep_ang = sin(t * 0.52 * spd) * 0.42 + 0.14;
		vec2 sweep_dir = vec2(cos(sweep_ang), sin(sweep_ang) * 0.35);
		float beam_dot = lh_r > 0.002 ? dot(lh / lh_r, sweep_dir) : 0.0;
		float beam_cone = smoothstep(0.92, 0.996, abs(beam_dot)) * exp(-lh_r * 2.2) * (1.0 - smoothstep(0.36, 0.44, uv.y));
		col += vec3(0.96, 0.90, 0.72) * shoulder * (lh_halo * 0.34 + beam_cone * 0.16) * (1.0 + 0.35 * surge);

		float wet_band = smoothstep(0.540, 0.620, uv.y) * (1.0 - smoothstep(0.76, 0.94, uv.y));
		float wet_glint = 0.5 + 0.5 * sin(uv.x * 24.0 - t * 1.15 * spd + uv.y * 12.0);
		col += vec3(0.12, 0.17, 0.21) * wet_band * wet_glint * smoothstep(0.16, 0.55, luma) * 0.22;

		float ex = abs(uv.x - 0.5) * 2.0;
		col *= 1.0 - smoothstep(0.65, 1.0, ex) * 0.12;
	} else if (mode > 5.5) {
		float qt = floor(t * 12.0 * spd) / 12.0;
		float scan = 0.94 + 0.06 * sin(uv.y * 480.0);
		float roll_y = fract(uv.y - qt * 0.14);
		float roll_d = roll_y - 0.5;
		float sweep = exp(-(roll_d * roll_d) * 55.0) * 0.075;
		col = col * scan + vec3(0.06, 0.22, 0.14) * shoulder * (sweep + surge * 0.08);
	} else if (mode > 4.5) {
		float warm = clamp((col.r * 0.62 + col.g * 0.38) - col.b * 0.55, 0.0, 1.0);
		float glint = 0.5 + 0.5 * sin(uv.x * 18.0 - uv.y * 12.0 - t * 2.0 * spd);
		col += vec3(0.26, 0.20, 0.07) * warm * shoulder * (0.16 + 0.22 * glint + 0.24 * surge);
	} else if (mode > 3.5) {
		float caustic = 0.5 + 0.5 * sin(uv.x * 28.0 + t * 1.9 * spd + sin(uv.y * 18.0 - t * 1.3));
		float water = smoothstep(0.52, 0.72, uv.y);
		col += vec3(0.14, 0.28, 0.34) * shoulder * caustic * (0.06 + 0.14 * water + 0.14 * surge);
	} else if (mode > 2.5) {
		float mb_u = (uv.y - 0.515) / 0.11;
		float mist_band = exp(-(mb_u * mb_u));
		float mist_w = 0.5 + 0.5 * sin(uv.x * 11.0 - t * 0.55 * spd + uv.y * 7.0);
		col = mix(col, vec3(0.90, 0.87, 0.80), mist_band * mist_w * 0.14);
	} else if (mode > 1.5) {
		float qt = floor(t * 9.0 * spd) / 9.0;
		float warm = clamp(col.r - col.b * 0.55, 0.0, 1.0);
		col += vec3(0.11, 0.08, 0.03) * warm * shoulder * (0.16 + 0.08 * sin(qt * 2.7 + uv.x * 8.0) + 0.18 * surge);
	} else if (mode > 0.5) {
		float qt = floor(t * 7.0 * spd) / 7.0;
		float warm = clamp((col.r * 0.62 + col.g * 0.38) - col.b * 0.60, 0.0, 1.0);
		float flick = 0.90 + 0.10 * sin(qt * 3.8 + uv.x * 13.0);
		col += vec3(0.16, 0.115, 0.04) * warm * shoulder * (0.14 + 0.28 * surge) * flick * (1.0 - is_floor * 0.55);
	} else {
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
	float out_alpha = 1.0;
	if (style_full_world < 0.5) {
		out_alpha = texture(TEXTURE, UV).a;
		if (out_alpha < 0.004) {
			discard;
		}
	}

	float vg_p = clamp(van_gogh_progress, 0.0, 1.0);
	float vg_s = clamp(van_gogh_surge, 0.0, 1.0);
	float t = (time_sec >= 0.0 ? time_sec : TIME) + time_offset;
	float is_floor = smoothstep(horizon_y - 0.020, horizon_y + 0.045, UV.y);
	float floor_depth = clamp((UV.y - horizon_y) / max(1.0 - horizon_y, 0.01), 0.0, 1.0);
	float ui_bottom_calm = 1.0 - smoothstep(0.84, 0.98, UV.y) * 0.24;

	bool next_uses_flow = (style_motion_mode <= 0.5) || (style_motion_mode > 4.5 && style_motion_mode <= 5.5);
	vec4 f_next = vec4(0.5, 0.5, 0.5, 1.0);
	if (next_uses_flow) {
		f_next = texture(van_gogh_corridor_flow, UV);
	}
	vec2 uv_n = compute_mobile_style_uv(UV, f_next, style_motion_mode, style_flow_speed, t, vg_s, is_floor);
	vec3 raw_n = texture(van_gogh_oil_corridor, uv_n).rgb;
	vec3 col = grade_mobile_style_sample(raw_n, f_next, UV, style_motion_mode, style_flow_speed, t, vg_p, vg_s, is_floor, floor_depth, style_target_tint);

	COLOR = vec4(clamp(col * ui_bottom_calm, vec3(0.0), vec3(1.0)), out_alpha);
}
