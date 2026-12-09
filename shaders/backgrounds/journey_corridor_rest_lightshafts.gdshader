shader_type canvas_item;
render_mode unshaded, blend_add;

// Act 3 Journey — Corridor Rest Site volumetric diagonal Tyndall light shafts &
// subtle 4-color stained-glass floor caustics streaming from the two gothic lancet windows
// across the blue-slate gallery deck. Modulates cleanly across Daylight / Dusk / StarryNight
// and settles calmly during Lights-Out. Exact 4.0-second harmonic loop.

uniform float time_sec = -1.0;
uniform float lights_out : hint_range(0.0, 1.0) = 0.0;
// (daylight, dusk, starry_night)
uniform vec3 mood_weights = vec3(0.0, 1.0, 0.0);
uniform vec4 uv_rect = vec4(0.0, 0.0, 1.0, 1.0);

const float OMEGA = 1.5707963268; // TAU / 4.0s

float shaft_beam(vec2 uv, vec2 origin, float slope_x, float half_w_top, float half_w_bot, float len_y) {
	float dy = uv.y - origin.y;
	if (dy < -0.02 || dy > len_y) {
		return 0.0;
	}
	float t = clamp(dy / len_y, 0.0, 1.0);
	float cx = origin.x + slope_x * dy;
	float hw = mix(half_w_top, half_w_bot, t);
	float across = abs(uv.x - cx) / max(hw, 0.001);
	float profile = 1.0 - smoothstep(0.08, 1.0, across);
	profile = profile * profile;
	float along = smoothstep(-0.02, 0.08, dy) * (1.0 - smoothstep(0.16, 1.0, t));
	return profile * along;
}

void fragment() {
	float t = (time_sec >= 0.0 ? time_sec : TIME);
	vec2 uv = mix(uv_rect.xy, uv_rect.zw, UV);
	vec3 mw = mood_weights / max(mood_weights.x + mood_weights.y + mood_weights.z, 0.0001);

	// Gentle atmospheric breath as drifting high-altitude clouds pass the sun / moon
	float breath1 = 0.86 + 0.14 * sin(t * OMEGA + 0.4);
	float breath2 = 0.86 + 0.14 * sin(t * OMEGA + 2.1);

	// Diagonal volumetric rays spilling down-left from Far Window (0.648, 0.34) & Near Window (0.746, 0.31)
	float s_far = shaft_beam(uv, vec2(0.650, 0.335), -0.44, 0.016, 0.056, 0.39) * breath1;
	float s_near = shaft_beam(uv, vec2(0.746, 0.305), -0.46, 0.026, 0.092, 0.48) * breath2;
	// Fine internal ribbed dust-ray striations inside the beams
	float rib = 0.80 + 0.20 * sin((uv.x + uv.y * 0.45) * 145.0 - t * OMEGA);
	float beams = (s_far * 0.62 + s_near * 1.0) * rib;

	// Subtle horizontal mist veil drifting softly near the base of the colonnade archways
	vec2 m_d = (uv - vec2(0.675, 0.615)) / vec2(0.14, 0.085);
	float mist_env = 1.0 - smoothstep(0.15, 1.0, dot(m_d, m_d));
	float mist_wave = 0.55 + 0.45 * sin(uv.x * 38.0 - t * OMEGA + uv.y * 16.0);
	float mist = mist_env * mist_wave * 0.045;

	// Soft 4-color stained-glass floor caustic pool on the blue-slate deck in front of the near window
	vec2 c_d = (uv - vec2(0.606, 0.695)) / vec2(0.085, 0.052);
	float caustic_env = (1.0 - smoothstep(0.15, 1.0, dot(c_d, c_d))) * breath2;
	vec3 caustic_col = vec3(0.0);
	if (caustic_env > 0.01) {
		float drift = sin(t * OMEGA + uv.x * 24.0) * 0.012;
		float p_rose = 1.0 - smoothstep(0.0, 0.045, length((uv - vec2(0.578 + drift, 0.692)) * vec2(1.0, 1.8)));
		float p_cyan = 1.0 - smoothstep(0.0, 0.048, length((uv - vec2(0.604 + drift, 0.684)) * vec2(1.0, 1.8)));
		float p_gold = 1.0 - smoothstep(0.0, 0.045, length((uv - vec2(0.625 + drift, 0.702)) * vec2(1.0, 1.8)));
		float p_mint = 1.0 - smoothstep(0.0, 0.042, length((uv - vec2(0.596 + drift, 0.712)) * vec2(1.0, 1.8)));
		caustic_col = (
			vec3(0.98, 0.48, 0.62) * p_rose +
			vec3(0.42, 0.78, 1.00) * p_cyan +
			vec3(1.00, 0.80, 0.36) * p_gold +
			vec3(0.40, 0.90, 0.68) * p_mint
		) * caustic_env;
	}

	// Mood-calibrated shaft colors & intensities (subtle & painterly, never washing out actors!)
	vec3 day_beam_col = vec3(1.00, 0.94, 0.78) * 0.145;
	vec3 dusk_beam_col = vec3(1.00, 0.68, 0.44) * 0.092;
	vec3 night_beam_col = vec3(0.56, 0.72, 1.00) * 0.072;
	vec3 beam_tint = day_beam_col * mw.x + dusk_beam_col * mw.y + night_beam_col * mw.z;

	float caustic_gain = 0.095 * mw.x + 0.052 * mw.y + 0.036 * mw.z;
	vec3 mist_tint = mix(vec3(0.86, 0.92, 1.0), vec3(0.84, 0.78, 0.88), mw.y) * (0.9 * mw.x + 0.75 * mw.y + 0.65 * mw.z);

	vec3 rgb = beam_tint * beams + caustic_col * caustic_gain + mist_tint * mist;
	// Gentle settle on lights_out (keep subtle outdoor skylight alive!)
	rgb *= mix(1.0, 0.58, lights_out);

	COLOR = vec4(rgb, 1.0);
}
