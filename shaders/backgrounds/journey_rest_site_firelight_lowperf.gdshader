shader_type canvas_item;
render_mode unshaded, blend_add;

// Low-perf analytic radial campfire & lantern light-pool shader.
// Discards corner pixels outside r = 0.94 before sqrt and replaces both pow() calls.

uniform float time_sec = -1.0;
uniform float phase_offset = 0.0;
uniform vec4 core_color : source_color = vec4(1.0, 0.72, 0.30, 1.0);
uniform vec4 outer_color : source_color = vec4(0.95, 0.42, 0.12, 1.0);
uniform float intensity : hint_range(0.0, 2.0) = 0.42;
uniform float falloff_power : hint_range(1.0, 5.0) = 2.35;
uniform float flicker_amp : hint_range(0.0, 0.35) = 0.10;

const float OMEGA = 1.5707963268; // TAU / 4.0s

varying vec4 v_modulate;

void vertex() {
	v_modulate = COLOR;
}

void fragment() {
	float t = (time_sec >= 0.0 ? time_sec : TIME) + phase_offset;

	float pulse = 1.0
		+ sin(t * OMEGA * 2.0) * flicker_amp * 0.65
		+ sin(t * OMEGA * 4.0 + 1.1) * flicker_amp * 0.35;
	float radius_scale = 1.0 + sin(t * OMEGA * 2.0 + 0.5) * (flicker_amp * 0.28);

	vec2 d = (UV - vec2(0.5)) * 2.0 / max(radius_scale, 0.5);
	float r2 = dot(d, d);
	if (r2 >= 0.8836) {
		discard;
	}

	float r = sqrt(r2);
	float mask = max(1.0 - smoothstep(0.0, 0.94, r), 0.0);
	float m2 = mask * mask;
	float m3 = m2 * mask;
	float m4 = m2 * m2;
	// Smooth piecewise power match across falloff_power in [1.0, 5.0] — zero pow()
	float glow = (falloff_power <= 2.0)
		? mix(mask, m2, clamp(falloff_power - 1.0, 0.0, 1.0))
		: (falloff_power <= 3.0)
			? mix(m2, m3, clamp(falloff_power - 2.0, 0.0, 1.0))
			: mix(m3, m4, clamp(falloff_power - 3.0, 0.0, 1.0));

	if (glow <= 0.001) {
		discard;
	}

	vec3 col = mix(outer_color.rgb, core_color.rgb, mix(mask, m2, 0.8));
	float a = clamp(glow * intensity * pulse, 0.0, 1.0);
	COLOR = vec4(col * a, a) * v_modulate;
}
