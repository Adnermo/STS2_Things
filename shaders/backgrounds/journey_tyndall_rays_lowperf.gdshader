shader_type canvas_item;
render_mode unshaded, blend_add;

// Low-perf cathedral Volumetric Tyndall Effect light shafts.
// Cuts ray-march steps from 12 (Back) / 6 (Front Veil) down to 6 / 3 with IGN dithering.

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
uniform vec3 style_beam_tint_a = vec3(0.42, 0.70, 1.00);
uniform vec3 style_beam_tint_b = vec3(1.00, 0.84, 0.36);
uniform sampler2D stained_glass_light : hint_default_white, repeat_disable, filter_linear_mipmap;
uniform float stained_glass_strength : hint_range(0.0, 1.0) = 0.0;
uniform float refract_pulse : hint_range(0.0, 1.0) = 0.0;

uniform float time_sec = -1.0;
uniform float time_offset = 0.0;

uniform vec2 ray_vector = vec2(0.24, 0.56);
uniform float ray_intensity : hint_range(0.0, 1.5) = 0.68;
uniform float haze_strength : hint_range(0.0, 0.85) = 0.38;
uniform float floor_reach_y : hint_range(0.60, 0.98) = 0.89;
uniform vec2 uv_y_range = vec2(0.0, 1.0);
uniform float front_veil_mode : hint_range(0.0, 1.0) = 0.0;

varying vec2 v_corridor_uv;
varying vec4 v_mood;  // (wd, wk, wn, dawn_k)
varying vec4 v_ray;   // (march_ray.xy, inv_ry, zenith_soft)
varying vec4 v_env;   // (reach_y, decay_rate, norm_int_inv, t)
varying vec4 v_beam;  // (beam_col.rgb, bloom_weight)
varying vec4 v_scale; // (zenith_calm, veil_base, sky_protect_k, effective_int)

void vertex() {
	v_corridor_uv = vec2(UV.x, mix(uv_y_range.x, uv_y_range.y, UV.y));

	float w_sum = max(mood_day + mood_dusk + mood_night, 0.0001);
	float wd = mood_day / w_sum;
	float wk = mood_dusk / w_sum;
	float wn = mood_night / w_sum;
	float dawn_k = dawn_cool_bias * dynamic_ray_active;

	vec2 static_ray = ray_vector * (wd * vec2(0.94, 0.98) + wk * vec2(1.18, 1.04) + wn * vec2(0.86, 0.96));
	vec2 mood_ray = mix(static_ray, ray_vector, dynamic_ray_active);
	float zenith_soft = 1.0 - smoothstep(0.06, 0.30, abs(mood_ray.x));
	float reach_y = mix(floor_reach_y - 0.04, floor_reach_y - 0.12, zenith_soft);
	vec2 march_ray = mood_ray * mix(1.0, 0.78, zenith_soft);
	float inv_ry = 1.0 / max(march_ray.y, 0.01);

	float t = (time_sec >= 0.0 ? time_sec : TIME) + time_offset;
	float decay_rate = mix(2.20, 2.90, zenith_soft);
	float e_r = exp(-decay_rate);
	float norm_int = (1.0 - e_r) / decay_rate - 0.45 * ((1.0 - e_r * (1.0 + decay_rate)) / (decay_rate * decay_rate));
	float norm_int_inv = 1.0 / max(norm_int, 0.05);

	vec3 day_col = vec3(1.00, 0.96, 0.84) * 0.90;
	vec3 dusk_col = mix(vec3(1.00, 0.66, 0.36) * 0.98, vec3(1.00, 0.82, 0.64) * 0.92, dawn_k);
	vec3 night_col = vec3(0.56, 0.76, 1.00) * 0.68;
	vec3 beam_col = day_col * wd + dusk_col * wk + night_col * wn;
	float bloom_weight = wd * 0.09 + wk * 0.115 + wn * 0.065;

	float effective_int = ray_intensity * cycle_beam_scale;
	float vg_p = clamp(van_gogh_progress, 0.0, 1.0);
	float vg_beam_calm = mix(1.0, 0.44, smoothstep(0.24, 0.90, vg_p)) * (1.0 + 0.42 * clamp(van_gogh_surge, 0.0, 1.0));
	float stained_boost = stained_glass_strength > 0.005 ? mix(1.0, mix(1.42, 1.18, front_veil_mode), stained_glass_strength) : 1.0;
	float veil_base = mix(0.64, 0.24, front_veil_mode) * vg_beam_calm * stained_boost * effective_int;
	float zenith_calm = mix(1.0, 0.68, zenith_soft);
	float sky_protect_k = 0.86 * wd + 0.56 * wk + 0.46 * wn;

	v_mood = vec4(wd, wk, wn, dawn_k);
	v_ray = vec4(march_ray, inv_ry, zenith_soft);
	v_env = vec4(reach_y, decay_rate, norm_int_inv, t);
	v_beam = vec4(beam_col, bloom_weight);
	v_scale = vec4(zenith_calm, veil_base, sky_protect_k, effective_int);
}

float ign(vec2 px) {
	return fract(52.9829189 * fract(dot(px, vec2(0.06711056, 0.00583715))));
}

float sample_window_chained_lod(vec2 p, float lod) {
	if (p.y < 0.0 || p.y > 0.45) {
		return 0.0;
	}
	float sill_soft = (1.0 - smoothstep(0.27, 0.43, p.y) * 0.45) * (1.0 - smoothstep(0.40, 0.45, p.y));
	if (p.x >= 0.0 && p.x <= 1.0) {
		return textureLod(window_mask, clamp(p, vec2(0.002), vec2(0.998)), lod).r * sill_soft;
	}
	if (p.x < 0.0 && p.x >= -1.0 && has_left_mask > 0.5) {
		return textureLod(left_window_mask, clamp(vec2(p.x + 1.0, p.y), vec2(0.002), vec2(0.998)), lod).r * sill_soft;
	}
	if (p.x > 1.0 && p.x <= 2.0 && has_right_neighbor > 0.5) {
		return textureLod(right_window_mask, clamp(vec2(p.x - 1.0, p.y), vec2(0.002), vec2(0.998)), lod).r * sill_soft;
	}
	return 0.0;
}

void fragment() {
	vec2 uv = v_corridor_uv;
	float reach_y = v_env.x;
	if (v_scale.w < 0.002 || uv.y < 0.015 || uv.y > reach_y) {
		discard;
	}

	float wd = v_mood.x;
	float wk = v_mood.y;
	float wn = v_mood.z;

	vec2 march_ray = v_ray.xy;
	float inv_ry = v_ray.z;
	float zenith_soft = v_ray.w;
	float dist_min = max(0.0, (uv.y - 0.45) * inv_ry);
	float dist_max = min(1.0, uv.y * inv_ry);
	float span = dist_max - dist_min;

	float win_blur = textureLod(window_mask, uv, 3.6).r;
	if (span <= 0.001 && win_blur < 0.004) {
		discard;
	}
	float win_c = 0.0;
	if (uv.y < 0.45) {
		win_c = textureLod(window_mask, uv, 0.0).r;
	}

	float t = v_env.w;
	float decay_rate = v_env.y;

	float shaft = 0.0;
	vec3 glass_accum = vec3(0.0);
	bool use_stained = stained_glass_strength > 0.005;
	if (span > 0.001) {
		// 6 (Back) / 3 (Front Veil) IGN-dithered hardware-mipmapped taps with incremental exponential decay!
		int steps = front_veil_mode > 0.5 ? 3 : 6;
		float inv_steps = 1.0 / float(steps);
		float jitter = ign(FRAGCOORD.xy) * inv_steps;
		float dist_step = span * inv_steps;
		float dist = dist_min + jitter * span;
		vec2 march_ray_step = march_ray * dist_step;
		vec2 sample_uv = uv - march_ray * dist;
		float w_exp = exp(-dist * decay_rate);
		float w_step_mul = exp(-dist_step * decay_rate);
		float lod_slope = 2.5 + 1.3 * zenith_soft;
		float color_lod_slope = 2.2 + 1.0 * zenith_soft;
		bool single_segment = (has_left_mask < 0.5 && has_right_neighbor < 0.5);

		for (int i = 0; i < 6; i++) {
			if (i >= steps) {
				break;
			}
			float lod = 3.45 + dist * lod_slope;
			float m = 0.0;
			if (single_segment) {
				if (sample_uv.y >= 0.0 && sample_uv.y <= 0.45 && sample_uv.x >= 0.0 && sample_uv.x <= 1.0) {
					float sill_soft = (1.0 - smoothstep(0.27, 0.43, sample_uv.y) * 0.45) * (1.0 - smoothstep(0.40, 0.45, sample_uv.y));
					m = textureLod(window_mask, clamp(sample_uv, vec2(0.002), vec2(0.998)), lod).r * sill_soft;
				}
			} else {
				m = sample_window_chained_lod(sample_uv, lod);
			}
			float w = w_exp * (1.0 - dist * 0.45);
			float mw = m * w;
			shaft += mw;
			if (use_stained && mw > 0.0005 && sample_uv.x >= 0.0 && sample_uv.x <= 1.0) {
				float color_lod = 2.9 + dist * color_lod_slope;
				glass_accum += textureLod(stained_glass_light, clamp(sample_uv, vec2(0.002), vec2(0.998)), color_lod).rgb * mw;
			}
			dist += dist_step;
			sample_uv -= march_ray_step;
			w_exp *= w_step_mul;
		}
		float norm_scale = dist_step * v_env.z;
		shaft *= norm_scale;
		if (use_stained) {
			glass_accum *= norm_scale;
		}
	}

	float across_soft = uv.x * TAU - uv.y * (march_ray.x * inv_ry) * TAU;
	float broad_wisp = 0.5 + 0.5 * sin(across_soft * 3.0 + t * 0.14);
	float drift_haze = 0.5 + 0.5 * sin(uv.x * TAU * 2.0 - uv.y * 3.4 - t * 0.24);
	float volumetric_air = mix(1.0, 0.86 + 0.28 * broad_wisp, haze_strength) * (0.90 + 0.20 * drift_haze);

	float dusk_wave = 0.83 + 0.17 * sin(uv.x * TAU - t * 0.55);
	float day_breathe = 0.95 + 0.05 * sin(t * 0.60 + uv.x * TAU);
	float night_shimmer = 0.92 + 0.08 * sin(t * 0.45 + uv.x * TAU);
	float mood_motion = wd * day_breathe + wk * dusk_wave + wn * night_shimmer;

	float top_fade = smoothstep(0.015, 0.11, uv.y);
	float bot_fade = 1.0 - smoothstep(reach_y - 0.34, reach_y, uv.y);
	float left_edge = mix(smoothstep(0.0, 0.030, uv.x), 1.0, step(0.5, has_left_mask));
	float right_edge = mix(1.0 - smoothstep(0.970, 1.0, uv.x), 1.0, step(0.5, has_right_neighbor));
	float edge_fade = left_edge * right_edge;

	vec3 beam_col = v_beam.rgb;

	float vg_p_clamped = clamp(van_gogh_progress, 0.0, 1.0);
	if (vg_p_clamped > 0.005) {
		float swirl_tint = 0.5 + 0.5 * sin(uv.x * TAU * 2.0 - uv.y * 5.0 - t * 0.80);
		vec3 vg_beam = mix(style_beam_tint_a, style_beam_tint_b, 0.34 + 0.44 * swirl_tint);
		beam_col = mix(beam_col, vg_beam * (0.96 + 0.28 * van_gogh_surge), smoothstep(0.04, 0.42, vg_p_clamped));
	}
	if (use_stained) {
		vec3 local_glass = textureLod(stained_glass_light, clamp(uv, vec2(0.002), vec2(0.998)), 2.8).rgb;
		vec3 shaft_glass = shaft > 0.002 ? (glass_accum / max(shaft, 0.002)) : local_glass;
		float g_luma = dot(shaft_glass, vec3(0.299, 0.587, 0.114));
		vec3 vivid_glass = clamp(mix(vec3(g_luma), shaft_glass, 1.48) * 1.32, vec3(0.0), vec3(1.55));
		float mood_energy = wd * 1.05 + wk * 1.08 + wn * 0.86;
		vec3 mood_bias = mix(vec3(1.0), beam_col / max(dot(beam_col, vec3(0.333)), 0.15), 0.28);
		beam_col = mix(beam_col, vivid_glass * mood_bias * mood_energy * (1.0 + 0.38 * refract_pulse), stained_glass_strength);
	}

	float sky_protect = 1.0 - win_c * v_scale.z;
	if (use_stained) {
		sky_protect = mix(sky_protect, 1.0 - win_c * 0.52, stained_glass_strength);
	}
	if (vg_p_clamped > 0.005) {
		sky_protect = mix(sky_protect, 1.0 - win_c * 0.72, smoothstep(0.08, 0.45, vg_p_clamped));
	}

	float beam_raw = shaft * 1.45;
	float beam_core = beam_raw / (beam_raw + 0.52);
	float sill_band = smoothstep(0.26, 0.36, uv.y) * (1.0 - smoothstep(0.38, 0.50, uv.y));
	float sill_bloom = win_blur * sill_band * 0.085 * (1.0 - front_veil_mode);

	float energy = (beam_core * volumetric_air * v_scale.x + win_blur * v_beam.w + sill_bloom) * mood_motion * top_fade * bot_fade * edge_fade;
	float hp_protect = mix(1.0, 1.0 - smoothstep(0.64, 0.78, uv.y) * 0.72, front_veil_mode);

	COLOR = vec4(beam_col * energy * hp_protect * v_scale.y * sky_protect, 1.0);
}
