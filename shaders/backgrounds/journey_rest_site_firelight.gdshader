shader_type canvas_item;
render_mode unshaded, blend_add;

// Pure analytic, seam-free radial warm campfire & lantern light-pool shader.
// Reaches exact 0.000 alpha well inside the quad edge (r <= 0.94), eliminating any rectangular
// sprite boundary clipping artifacts (such as res://images/vfx/light.png non-zero borders),
// with lively 4.0s periodic flickering synchronized via `time_sec`.

uniform float time_sec = -1.0;
uniform float phase_offset = 0.0;
uniform vec4 core_color : source_color = vec4(1.0, 0.72, 0.30, 1.0);
uniform vec4 outer_color : source_color = vec4(0.95, 0.42, 0.12, 1.0);
uniform float intensity : hint_range(0.0, 2.0) = 0.42;
uniform float falloff_power : hint_range(1.0, 5.0) = 2.35;
uniform float flicker_amp : hint_range(0.0, 0.35) = 0.10;

const float OMEGA = 1.5707963268; // TAU / 4.0s -> exact seamless 4-second loop

varying vec4 v_modulate;

void vertex() {
	v_modulate = COLOR;
}

void fragment() {
	float t = (time_sec >= 0.0 ? time_sec : TIME) + phase_offset;

	// Natural dual-harmonic campfire breath + flicker (exact 4.0s seamless loop)
	float pulse = 1.0
		+ sin(t * OMEGA * 2.0) * flicker_amp * 0.65
		+ sin(t * OMEGA * 4.0 + 1.1) * flicker_amp * 0.35;
	float radius_scale = 1.0 + sin(t * OMEGA * 2.0 + 0.5) * (flicker_amp * 0.28);

	vec2 d = (UV - vec2(0.5)) * 2.0 / max(radius_scale, 0.5);
	float r = length(d);

	// Strict smooth zero at r = 0.94 so quad edges are mathematically guaranteed invisible!
	float mask = max(1.0 - smoothstep(0.0, 0.94, r), 0.0);
	float glow = pow(max(mask, 0.0), falloff_power);
	if (glow <= 0.001) {
		discard;
	}

	vec3 col = mix(outer_color.rgb, core_color.rgb, pow(max(mask, 0.0), 1.8));
	float a = clamp(glow * intensity * pulse, 0.0, 1.0);
	COLOR = vec4(col * a, a) * v_modulate;
}
