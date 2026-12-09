shader_type canvas_item;
render_mode unshaded;

// Low-perf Act 3 "Journey" corridor ambient lighting shader for standard (non-Imagination-Beast) encounters.
// 100% uniform-compatible with journey_corridor_lighting_base.gdshader:
//   - Hoists uniform-only mood/slope/lantern constants into vertex()
//   - Uses single-tap hardware-mipmapped floor mask when stained glass blends softness
//   - Replaces lantern sqrt() + double exp() with smooth matched algebraic halo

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

varying vec4 v_mood;  // (wd, wk, wn, dawn_k)
varying vec4 v_light; // (t, mood_slope, zenith_soft, sconce_mood)
varying vec4 v_aux;   // (inv_floor_span, zenith_floor_calm, seam_left_active, seam_right_active)

void vertex() {
	float w_sum = max(mood_day + mood_dusk + mood_night, 0.0001);
	float wd = mood_day / w_sum;
	float wk = mood_dusk / w_sum;
	float wn = mood_night / w_sum;
	float dawn_k = dawn_cool_bias * dynamic_ray_active;

	float t = (time_sec >= 0.0 ? time_sec : TIME) + time_offset;
	float static_slope = floor_light_slope_x * (wd * 0.94 + wk * 1.18 + wn * 0.88);
	float mood_slope = mix(static_slope, floor_light_slope_x, dynamic_ray_active);
	float zenith_soft = 1.0 - smoothstep(0.06, 0.30, abs(mood_slope));
	float sconce_mood = wd * 0.16 + wk * 0.64 + wn * 1.02;

	v_mood = vec4(wd, wk, wn, dawn_k);
	v_light = vec4(t, mood_slope, zenith_soft, sconce_mood);
	v_aux = vec4(
		1.0 / max(1.0 - horizon_y, 0.01),
		mix(1.0, 0.74, zenith_soft),
		step(0.5, has_left_mask),
		step(0.5, has_right_neighbor)
	);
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

float lantern_halo_fast(vec2 uv, float sx, float sy) {
	if (sx < -0.2) {
		return 0.0;
	}
	vec2 d = (uv - vec2(sx, sy)) * vec2(2.88, 0.92);
	float r2 = dot(d, d);
	if (r2 > 0.85) {
		return 0.0;
	}
	float t1 = 1.0 / (1.0 + 70.0 * r2);
	float t2 = 1.0 / (1.0 + 13.0 * r2);
	float edge = 1.0 - smoothstep(0.35, 0.85, r2);
	return (0.68 * t1 * t1 + 0.32 * t2 * t2) * edge;
}

void fragment() {
	vec4 tex = texture(TEXTURE, UV);
	if (tex.a < 0.004) {
		discard;
	}

	float t = v_light.x;
	float wd = v_mood.x;
	float wk = v_mood.y;
	float wn = v_mood.z;
	float dawn_k = v_mood.w;

	float is_floor = smoothstep(horizon_y - 0.020, horizon_y + 0.045, UV.y);
	float floor_depth = clamp((UV.y - horizon_y) * v_aux.x, 0.0, 1.0);
	float ui_bottom_calm = 1.0 - smoothstep(0.84, 0.98, UV.y) * 0.24;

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

	if (is_floor > 0.001 && floor_light_strength > 0.001 && floor_depth < 0.92 && cycle_beam_scale > 0.004) {
		float mood_slope = v_light.y;
		float zenith_soft = v_light.z;
		float proj_y = horizon_y - 0.05 - floor_depth * 0.40;
		float proj_x = UV.x - floor_depth * mood_slope;

		float pool_lod = 4.1 + floor_depth * 1.4 + zenith_soft * 0.55;
		bool use_stained_floor = stained_glass_strength > 0.005 && proj_x >= 0.0 && proj_x <= 1.0;
		float eff_lod = use_stained_floor
			? mix(pool_lod, 4.6 + floor_depth * 1.6, stained_glass_strength * 0.65)
			: pool_lod;
		float m_blur = sample_floor_mask_chained_lod(vec2(proj_x, proj_y), eff_lod);

		float seam_left = mix(smoothstep(0.0, 0.045, UV.x), 1.0, v_aux.z);
		float seam_right = mix(1.0 - smoothstep(0.955, 1.0, UV.x), 1.0, v_aux.w);
		float seam_safe = seam_left * seam_right;
		float pool_fade = is_floor * smoothstep(0.03, 0.32, floor_depth) * (1.0 - smoothstep(0.56, 0.92, floor_depth)) * seam_safe;
		float cloud_mod = mix(1.0, dusk_cloud, wk);

		vec3 dusk_pool = mix(vec3(1.00, 0.66, 0.36), vec3(1.00, 0.82, 0.62), dawn_k);
		vec3 pool_col =
			vec3(0.98, 0.94, 0.82) * wd * 0.86 +
			dusk_pool * wk * 0.94 +
			vec3(0.58, 0.77, 1.00) * wn * 0.64;
		float stained_floor_boost = 1.0;
		if (use_stained_floor) {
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
		graded += pool_col * m_blur * pool_fade * floor_light_strength * 0.82 * stained_floor_boost * v_aux.y * cloud_mod * stone_grain * cycle_beam_scale;
	}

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

	float sconce_mood = v_light.w;
	if (sconce_glow_strength > 0.001 && sconce_mood > 0.01 && abs(UV.y - sconce_y) < 0.32) {
		float flicker = 0.94 + 0.06 * sin(t * 2.3 + UV.x * TAU * 2.0);
		float s_acc = 0.0;
		s_acc += lantern_halo_fast(UV, sconce_xs_a.x, sconce_y);
		s_acc += lantern_halo_fast(UV, sconce_xs_a.y, sconce_y);
		s_acc += lantern_halo_fast(UV, sconce_xs_a.z, sconce_y);
		s_acc += lantern_halo_fast(UV, sconce_xs_a.w, sconce_y);
		s_acc += lantern_halo_fast(UV, sconce_xs_b.x, sconce_y);
		s_acc += lantern_halo_fast(UV, sconce_xs_b.y, sconce_y);
		s_acc += lantern_halo_fast(UV, sconce_xs_b.z, sconce_y);
		if (s_acc > 0.001) {
			float wall_weight = 1.0 - is_floor * 0.78;
			vec3 lantern_col = mix(vec3(1.00, 0.78, 0.44), vec3(1.00, 0.66, 0.28), wn);
			vec3 stone_shoulder = max(vec3(1.0) - graded * 0.46, vec3(0.20));
			graded += lantern_col * stone_shoulder * s_acc * sconce_mood * sconce_glow_strength * flicker * wall_weight;
		}
	}

	graded *= ui_bottom_calm;
	COLOR = vec4(clamp(graded, vec3(0.0), vec3(1.0)), tex.a);
}
