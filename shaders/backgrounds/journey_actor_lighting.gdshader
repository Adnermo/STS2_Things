shader_type canvas_item;
render_mode blend_mix;

// High-performance real-time corridor volumetric light integration shader for combat actors (SpineSprite).
// Upgraded with:
//   - Dawn vs Sunset directional key/rim chromatic nuance
//   - Living Van Gogh Starry Night integration (Prussian-cobalt shadow fill + golden starlight-ochre rimlight!)
//   - Hardware-mipmapped 8-tap active-interval window sampling

uniform sampler2D window_mask_a : hint_default_black, repeat_disable, filter_linear_mipmap;
uniform sampler2D window_mask_b : hint_default_black, repeat_disable, filter_linear_mipmap;
uniform sampler2D stained_glass_light_a : hint_default_white, repeat_disable, filter_linear_mipmap;
uniform sampler2D stained_glass_light_b : hint_default_white, repeat_disable, filter_linear_mipmap;
uniform float stained_glass_strength : hint_range(0.0, 1.0) = 0.0;
uniform float refract_pulse : hint_range(0.0, 1.0) = 0.0;
uniform float has_mask_b = 0.0;

uniform vec2 seg_a_uv_min = vec2(0.0, 0.0);
uniform vec2 seg_a_uv_size = vec2(1.0, 1.0);
uniform float seg_b_offset_x = 1.0;

uniform vec2 actor_center_screen_uv = vec2(0.25, 0.62);
uniform vec2 actor_extent_screen_uv = vec2(0.10, 0.24);

uniform float mood_day : hint_range(0.0, 1.0) = 1.0;
uniform float mood_dusk : hint_range(0.0, 1.0) = 0.0;
uniform float mood_night : hint_range(0.0, 1.0) = 0.0;
uniform float dawn_cool_bias : hint_range(0.0, 1.0) = 0.0;
uniform float van_gogh_progress : hint_range(0.0, 1.0) = 0.0;
uniform float van_gogh_surge : hint_range(0.0, 1.0) = 0.0;
uniform vec3 style_actor_shadow_tint = vec3(0.48, 0.60, 0.88);
uniform vec3 style_actor_key_tint = vec3(1.10, 1.04, 0.86);
uniform vec3 style_actor_rim_tint = vec3(0.22, 0.17, 0.05);

uniform float time_sec = -1.0;
uniform float time_offset = 0.0;
uniform vec2 ray_vector = vec2(0.24, 0.56);
uniform float dynamic_ray_active = 0.0;
uniform float cycle_beam_scale : hint_range(0.0, 1.5) = 1.0;

uniform float sconce_y = 0.299;
uniform vec4 sconce_xs_a = vec4(0.223, 0.277, 0.473, 0.527);
uniform vec4 sconce_xs_b = vec4(0.723, 0.777, -1.0, -1.0);

uniform float h : hint_range(0.0, 1.0) = 1.0;

varying vec4 modulate_color;
varying vec4 v_mood;      // (wd, wk, wn, dawn_k)
varying vec4 v_ray_light; // (mood_ray.xy, light_from.xy)
varying vec4 v_timing;    // (t, inv_ry, lantern_mood, vg_k)
varying vec4 v_inv_scale; // (1 / seg_a_uv_size.xy, 1 / actor_extent_screen_uv.xy)

void vertex() {
	modulate_color = COLOR;

	float w_sum = max(mood_day + mood_dusk + mood_night, 0.0001);
	float wd = mood_day / w_sum;
	float wk = mood_dusk / w_sum;
	float wn = mood_night / w_sum;
	float dawn_k = dawn_cool_bias * dynamic_ray_active;

	vec2 static_ray = ray_vector * (wd * vec2(0.94, 0.98) + wk * vec2(1.18, 1.04) + wn * vec2(0.86, 0.96));
	vec2 mood_ray = mix(static_ray, ray_vector, dynamic_ray_active);
	float inv_ry = 1.0 / max(mood_ray.y, 0.01);

	vec2 raw_screen_ray = vec2(mood_ray.x * 2.1333, mood_ray.y);
	vec2 screen_ray = (dot(raw_screen_ray, raw_screen_ray) > 1e-8) ? normalize(raw_screen_ray) : vec2(0.0, 1.0);
	vec2 light_from = mix(normalize(vec2(-0.62, -0.78)), -screen_ray, dynamic_ray_active);

	float t = (time_sec >= 0.0 ? time_sec : TIME) + time_offset;
	float lantern_mood = wd * 0.06 + wk * 0.45 + wn * 0.88;
	float vg_p = clamp(van_gogh_progress, 0.0, 1.0);
	float vg_k = vg_p > 0.005 ? smoothstep(0.05, 0.85, vg_p) : 0.0;

	v_mood = vec4(wd, wk, wn, dawn_k);
	v_ray_light = vec4(mood_ray, light_from);
	v_timing = vec4(t, inv_ry, lantern_mood, vg_k);
	v_inv_scale = vec4(
		1.0 / max(seg_a_uv_size, vec2(0.0001)),
		1.0 / max(actor_extent_screen_uv, vec2(0.01))
	);
}

float sample_chain_mask_lod(vec2 cuv, float lod) {
	if (cuv.y < 0.0 || cuv.y > 0.45) {
		return 0.0;
	}
	if (cuv.x >= 0.0 && cuv.x <= 1.0) {
		return textureLod(window_mask_a, clamp(cuv, vec2(0.002), vec2(0.998)), lod).r;
	}
	if (has_mask_b > 0.5) {
		vec2 buv = vec2(cuv.x - seg_b_offset_x, cuv.y);
		if (buv.x >= 0.0 && buv.x <= 1.0) {
			return textureLod(window_mask_b, clamp(buv, vec2(0.002), vec2(0.998)), lod).r;
		}
	}
	return 0.0;
}

vec3 sample_chain_glass_lod(vec2 cuv, float lod) {
	if (cuv.y < 0.0 || cuv.y > 0.45) {
		return vec3(1.0);
	}
	if (cuv.x >= 0.0 && cuv.x <= 1.0) {
		return textureLod(stained_glass_light_a, clamp(cuv, vec2(0.002), vec2(0.998)), lod).rgb;
	}
	if (has_mask_b > 0.5) {
		vec2 buv = vec2(cuv.x - seg_b_offset_x, cuv.y);
		if (buv.x >= 0.0 && buv.x <= 1.0) {
			return textureLod(stained_glass_light_b, clamp(buv, vec2(0.002), vec2(0.998)), lod).rgb;
		}
	}
	return vec3(1.0);
}

float periodic_cloud_pulse(float x, float t) {
	float w1 = sin(x * TAU - t * 0.65);
	float w2 = sin(x * TAU * 2.0 - t * 1.05 + 1.7);
	return 0.82 + 0.18 * (0.65 * w1 + 0.35 * w2);
}

float lantern_bounce(vec2 cuv, float sx, float sy) {
	if (sx < -0.2) {
		return 0.0;
	}
	vec2 d1 = (cuv - vec2(sx, sy)) * vec2(2.1333, 1.0);
	float r1sq = dot(d1, d1);
	float g = r1sq < 1.15 ? exp(-sqrt(r1sq) * 4.4) : 0.0;
	if (has_mask_b > 0.5) {
		vec2 d2 = (cuv - vec2(sx + seg_b_offset_x, sy)) * vec2(2.1333, 1.0);
		float r2sq = dot(d2, d2);
		if (r2sq < 1.15) {
			g += exp(-sqrt(r2sq) * 4.4);
		}
	}
	return g;
}

void fragment() {
	vec4 tex = texture(TEXTURE, UV);
	vec4 base = tex * modulate_color;

	if (base.a < 0.004) {
		COLOR = base;
	} else {
		float t = v_timing.x;
		float wd = v_mood.x;
		float wk = v_mood.y;
		float wn = v_mood.z;
		float dawn_k = v_mood.w;

		vec2 cuv = (SCREEN_UV - seg_a_uv_min) * v_inv_scale.xy;
		vec2 mood_ray = v_ray_light.xy;
		float inv_ry = v_timing.y;
		float dist_min = max(0.0, (cuv.y - 0.45) * inv_ry);
		float dist_max = min(1.0, cuv.y * inv_ry);
		float span = dist_max - dist_min;

		float shaft = 0.0;
		vec3 glass_accum = vec3(0.0);
		bool use_stained = stained_glass_strength > 0.005;
		if (span > 0.001 && cycle_beam_scale > 0.004) {
			const int STEPS = 8;
			const float INV_STEPS = 1.0 / 8.0;
			const float DECAY = 1.55;
			float dist_step = span * INV_STEPS;
			float dist = dist_min + 0.5 * dist_step;
			float w_exp = exp(-dist * DECAY);
			float w_step_mul = exp(-dist_step * DECAY);
			vec2 ray_step = mood_ray * dist_step;
			vec2 suv = cuv - mood_ray * dist;
			for (int i = 0; i < STEPS; i++) {
				float lod = 2.6 + dist * 2.4;
				float m = sample_chain_mask_lod(suv, lod);
				float w = w_exp * (1.0 - dist * 0.30);
				float mw = m * w;
				shaft += mw;
				if (use_stained && mw > 0.0005) {
					glass_accum += sample_chain_glass_lod(suv, 1.8 + dist * 1.8) * mw;
				}
				dist += dist_step;
				suv -= ray_step;
				w_exp *= w_step_mul;
			}
			float norm_s = dist_step / 0.4408;
			shaft *= norm_s;
			if (use_stained) {
				glass_accum *= norm_s;
			}
		}

		float cloud_mod = wk > 0.001 ? mix(1.0, periodic_cloud_pulse(cuv.x, t), wk) : 1.0;
		float beam = clamp(pow(clamp(shaft * 2.05, 1e-4, 1.0), 0.78) * cloud_mod * cycle_beam_scale, 0.0, 1.0);

		vec2 rel_body = (SCREEN_UV - actor_center_screen_uv) * v_inv_scale.zw;
		vec2 light_from = v_ray_light.zw;
		float dir_dot = dot(clamp(rel_body, vec2(-1.4), vec2(1.4)), light_from);
		float body_lit_grad = smoothstep(-0.95, 0.85, dir_dot);
		float foot_ao = 1.0 - smoothstep(0.45, 1.15, rel_body.y) * 0.20;

		float rim_dir = smoothstep(0.15, 0.92, body_lit_grad) * (0.35 + 0.65 * beam);
		float key_weight = clamp(beam * 0.74 + body_lit_grad * (0.22 + 0.34 * beam), 0.0, 1.0);
		float luma = dot(base.rgb, vec3(0.299, 0.587, 0.114));
		float spec_luma = luma * sqrt(max(luma, 0.0));

		vec3 lit = vec3(0.0);
		if (wd > 0.001) {
			vec3 day_lit = base.rgb * mix(vec3(0.74, 0.80, 0.88), vec3(1.16, 1.12, 0.98), key_weight);
			day_lit += vec3(0.12, 0.11, 0.075) * beam * (0.35 + 0.65 * body_lit_grad);
			day_lit += vec3(0.14, 0.13, 0.09) * rim_dir * spec_luma * 0.55;
			lit += day_lit * wd;
		}
		if (wk > 0.001) {
			vec3 d_shadow = mix(vec3(0.55, 0.45, 0.64), vec3(0.60, 0.58, 0.76), dawn_k);
			vec3 d_key    = mix(vec3(1.26, 0.88, 0.62), vec3(1.22, 1.02, 0.84), dawn_k);
			vec3 d_beam   = mix(vec3(0.19, 0.095, 0.040), vec3(0.16, 0.12, 0.08), dawn_k);
			vec3 d_rim    = mix(vec3(0.26, 0.13, 0.045), vec3(0.22, 0.16, 0.10), dawn_k);
			vec3 dusk_lit = base.rgb * mix(d_shadow, d_key, key_weight);
			dusk_lit += d_beam * beam * (0.32 + 0.68 * body_lit_grad);
			dusk_lit += d_rim * rim_dir * spec_luma * 0.65;
			dusk_lit += vec3(0.020, 0.014, 0.032) * (1.0 - key_weight);
			lit += dusk_lit * wk;
		}
		if (wn > 0.001) {
			vec3 night_lit = base.rgb * mix(vec3(0.40, 0.49, 0.72), vec3(0.84, 0.96, 1.24), key_weight);
			night_lit += vec3(0.065, 0.115, 0.210) * beam * (0.35 + 0.65 * body_lit_grad);
			night_lit += vec3(0.11, 0.17, 0.28) * rim_dir * spec_luma * 0.62;
			night_lit += vec3(0.012, 0.020, 0.042) * (1.0 - key_weight);
			lit += night_lit * wn;
		}
		lit *= foot_ao;

		// Living Van Gogh Starry Night actor grounding:
		// Deep cobalt shadow bounce + warm ochre-gold starlight rimlight so players inhabit the Starry Night cathedral!
		float vg_k = v_timing.w;
		if (vg_k > 0.001) {
			float vg_s = clamp(van_gogh_surge, 0.0, 1.0);
			vec3 vg_body = base.rgb * mix(style_actor_shadow_tint, style_actor_key_tint, key_weight);
			// Warm golden Starry Night rimlight on upper/lit edge + subtle ultramarine ambient fill on shadow side
			float star_pulse = 0.92 + 0.08 * sin(t * 2.4 + SCREEN_UV.x * 12.0);
			vg_body += style_actor_rim_tint * (rim_dir * 0.65 + beam * 0.28) * (0.40 + 0.60 * spec_luma) * (1.0 + 0.45 * vg_s) * star_pulse;
			vg_body += vec3(0.02, 0.05, 0.14) * (1.0 - key_weight);
			vg_body *= foot_ao;
			lit = mix(lit, vg_body, vg_k * 0.76);
		}

		if (use_stained && beam > 0.01 && shaft > 0.002) {
			vec3 g_col = glass_accum / max(shaft, 0.002);
			float gl = dot(g_col, vec3(0.299, 0.587, 0.114));
			vec3 vivid = clamp(mix(vec3(gl), g_col, 1.42), vec3(0.0), vec3(1.35));
			float stain_k = stained_glass_strength * beam * (0.20 + 0.24 * body_lit_grad) * (1.0 + 0.35 * refract_pulse);
			lit += vivid * stain_k * (0.28 + 0.42 * spec_luma);
		}

		float lantern_mood = v_timing.z;
		if (cycle_beam_scale > 0.004 && lantern_mood > 0.01 && abs(cuv.y - sconce_y) < 0.52) {
			float flicker = 0.93 + 0.07 * sin(t * 2.3 + cuv.x * TAU * 2.0);
			float l_acc = 0.0;
			l_acc += lantern_bounce(cuv, sconce_xs_a.x, sconce_y);
			l_acc += lantern_bounce(cuv, sconce_xs_a.y, sconce_y);
			l_acc += lantern_bounce(cuv, sconce_xs_a.z, sconce_y);
			l_acc += lantern_bounce(cuv, sconce_xs_a.w, sconce_y);
			l_acc += lantern_bounce(cuv, sconce_xs_b.x, sconce_y);
			l_acc += lantern_bounce(cuv, sconce_xs_b.y, sconce_y);
			if (l_acc > 0.001) {
				vec3 warm_bounce = vec3(1.00, 0.72, 0.36) * clamp(l_acc, 0.0, 1.0) * lantern_mood * flicker * 0.20;
				lit += warm_bounce * (0.45 + 0.55 * luma);
			}
		}

		COLOR = vec4(clamp(lit, vec3(0.0), vec3(1.25)), base.a);
	}
}
