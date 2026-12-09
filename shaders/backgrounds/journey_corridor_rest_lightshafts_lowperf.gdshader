shader_type canvas_item;
render_mode unshaded, blend_add;

// Low-perf Corridor Rest Site Tyndall light shafts & stained-glass floor caustics.
// Eliminates sqrt/length calls in caustics and discards zero-luminance pixels before additive blending.

uniform float time_sec = -1.0;
uniform float lights_out : hint_range(0.0, 1.0) = 0.0;
uniform vec3 mood_weights = vec3(0.0, 1.0, 0.0);
uniform vec4 uv_rect = vec4(0.0, 0.0, 1.0, 1.0);

const float OMEGA = 1.5707963268; // TAU / 4.0s

float shaft_beam(vec2 uv, vec2 origin, float slope_x, float half_w_top, float half_w_bot, float len_y) {
	float dy = uv.y - origin.y;
	if (dy < -0.02 || dy > len_y) {
		return 0.0;
	}
	float t = clamp(dy / max(len_y, 0.0001), 0.0, 1.0);
	float cx = origin.x + slope_x * dy;
	float hw = mix(half_w_top, half_w_bot, t);
	float across = abs(uv.x - cx) / max(hw, 0.001);
	if (across >= 1.0) {
		return 0.0;
	}
	float profile = 1.0 - smoothstep(0.08, 1.0, across);
	profile = profile * profile;
	float along = smoothstep(-0.02, 0.08, dy) * (1.0 - smoothstep(0.16, 1.0, t));
	return profile * along;
}

float caustic_lobe(vec2 uv, vec2 center) {
	vec2 d = (uv - center) * vec2(1.0, 1.8);
	float d2 = dot(d, d);
	// r = 0.045 -> r^2 = 0.002025
	return 1.0 - smoothstep(0.0, 0.002025, d2);
}

void fragment() {
	float t = (time_sec >= 0.0 ? time_sec : TIME);
	vec2 uv = mix(uv_rect.xy, uv_rect.zw, UV);
	vec3 mw = mood_weights / max(mood_weights.x + mood_weights.y + mood_weights.z, 0.0001);

	float breath1 = 0.86 + 0.14 * sin(t * OMEGA + 0.4);
	float breath2 = 0.86 + 0.14 * sin(t * OMEGA + 2.1);

	float s_far = shaft_beam(uv, vec2(0.650, 0.335), -0.44, 0.016, 0.056, 0.39) * breath1;
	float s_near = shaft_beam(uv, vec2(0.746, 0.305), -0.46, 0.026, 0.092, 0.48) * breath2;
	float raw_beams = s_far * 0.62 + s_near;
	float beams = (raw_beams > 0.002)
		? raw_beams * (0.80 + 0.20 * sin((uv.x + uv.y * 0.45) * 145.0 - t * OMEGA))
		: 0.0;

	vec2 m_d = (uv - vec2(0.675, 0.615)) / vec2(0.14, 0.085);
	float md2 = dot(m_d, m_d);
	float mist = 0.0;
	if (md2 < 1.0) {
		float mist_env = 1.0 - smoothstep(0.15, 1.0, md2);
		float mist_wave = 0.55 + 0.45 * sin(uv.x * 38.0 - t * OMEGA + uv.y * 16.0);
		mist = mist_env * mist_wave * 0.045;
	}

	vec2 c_d = (uv - vec2(0.606, 0.695)) / vec2(0.085, 0.052);
	float cd2 = dot(c_d, c_d);
	vec3 caustic_col = vec3(0.0);
	if (cd2 < 0.99) {
		float caustic_env = (1.0 - smoothstep(0.15, 1.0, cd2)) * breath2;
		if (caustic_env > 0.01) {
			float drift = sin(t * OMEGA + uv.x * 24.0) * 0.012;
			float p_rose = caustic_lobe(uv, vec2(0.578 + drift, 0.692));
			float p_cyan = caustic_lobe(uv, vec2(0.604 + drift, 0.684));
			float p_gold = caustic_lobe(uv, vec2(0.625 + drift, 0.702));
			float p_mint = caustic_lobe(uv, vec2(0.596 + drift, 0.712));
			caustic_col = (
				vec3(0.98, 0.48, 0.62) * p_rose +
				vec3(0.42, 0.78, 1.00) * p_cyan +
				vec3(1.00, 0.80, 0.36) * p_gold +
				vec3(0.40, 0.90, 0.68) * p_mint
			) * caustic_env;
		}
	}

	vec3 day_beam_col = vec3(1.00, 0.94, 0.78) * 0.145;
	vec3 dusk_beam_col = vec3(1.00, 0.68, 0.44) * 0.092;
	vec3 night_beam_col = vec3(0.56, 0.72, 1.00) * 0.072;
	vec3 beam_tint = day_beam_col * mw.x + dusk_beam_col * mw.y + night_beam_col * mw.z;

	float caustic_gain = 0.095 * mw.x + 0.052 * mw.y + 0.036 * mw.z;
	vec3 mist_tint = mix(vec3(0.86, 0.92, 1.0), vec3(0.84, 0.78, 0.88), mw.y) * (0.9 * mw.x + 0.75 * mw.y + 0.65 * mw.z);

	vec3 rgb = beam_tint * beams + caustic_col * caustic_gain + mist_tint * mist;
	rgb *= mix(1.0, 0.58, lights_out);

	if (dot(rgb, vec3(1.0)) <= 0.001) {
		discard;
	}
	COLOR = vec4(rgb, 1.0);
}
