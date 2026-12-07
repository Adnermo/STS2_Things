shader_type canvas_item;
render_mode blend_add, unshaded;

// Lightweight zero-backbuffer-copy warm convective shimmer strictly above the rest-site campfire brazier.
// Preserves `heat_strength` and `time_sec` uniforms, exact 4.0s seamless loop, and strict oval margin fade
// (zero hint_screen_texture reads, zero pow(), zero reversed smoothstep(), zero rectangular cutoff edges).

uniform float time_sec = -1.0;
uniform float heat_strength : hint_range(0.0, 2.0) = 0.55;

const float OMEGA = 1.5707963268; // TAU / 4.0s -> exact seamless 4-second loop

void fragment() {
	float strength = clamp(heat_strength, 0.0, 2.0);
	if (strength <= 0.001) {
		discard;
	}

	float t = (time_sec >= 0.0 ? time_sec : TIME);

	// 0 at flame base (UV.y = 1.0), rising to 1 at top of thermal plume (UV.y = 0.0)
	float rise = clamp(1.0 - UV.y, 0.0, 1.0);

	// Soft tilted oval thermal plume drifting gently upward in the sea breeze
	float plume_cx = 0.42 + rise * 0.16 + sin(rise * 5.8 - t * OMEGA * 2.0) * 0.032 * rise;
	float half_w = mix(0.22, 0.34, rise);
	float horiz = 1.0 - smoothstep(0.08, 0.96, abs(UV.x - plume_cx) / half_w);
	float edge_x = smoothstep(0.02, 0.14, UV.x) * (1.0 - smoothstep(0.86, 0.98, UV.x));
	float vert = smoothstep(0.04, 0.24, rise) * (1.0 - smoothstep(0.30, 0.94, rise));
	float env = horiz * horiz * edge_x * vert;

	if (env <= 0.002) {
		discard;
	}

	// Rising amber/gold convective shimmer wisps (exact integer harmonics of OMEGA -> 100% seamless loop)
	float sway_x = (UV.x - plume_cx) * 14.0;
	float w1 = 0.5 + 0.5 * sin(sway_x + sin(rise * 9.5 - t * OMEGA * 2.0) * 1.55 + rise * 7.0 - t * OMEGA * 4.0);
	float w2 = 0.5 + 0.5 * sin(-sway_x * 1.35 + rise * 13.0 - t * OMEGA * 6.0 + 1.4);
	float w3 = 0.5 + 0.5 * cos(sway_x * 0.75 + rise * 17.0 - t * OMEGA * 4.0 + 2.6);
	float ribbon = smoothstep(0.28, 0.92, w1 * 0.52 + w2 * 0.32 + w3 * 0.16);

	float lower_warm = 1.0 - smoothstep(0.08, 0.56, rise);
	float hot_mix = clamp(lower_warm * 0.62 + ribbon * 0.38, 0.0, 1.0);
	vec3 wisp_col = mix(vec3(0.95, 0.50, 0.14), vec3(1.00, 0.82, 0.44), hot_mix);

	// Subtle peak alpha (0.14-0.22) so additive blending stays airy and never blows out
	float norm_str = min(strength, 1.45);
	float alpha = clamp(env * (lower_warm * 0.28 + ribbon * 0.86) * 0.175 * norm_str, 0.0, 0.22);
	COLOR = vec4(wisp_col, alpha);
}
