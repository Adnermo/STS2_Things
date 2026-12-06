shader_type canvas_item;
render_mode unshaded, blend_add;

// Pulsing atmospheric railway semaphore lamp & distant coastal headland beacon shader.
// Renders a crisp glowing lens core + soft misty optical bloom + subtle horizontal anamorphic mist flare,
// strictly reaching 0.000 alpha by r = 0.92 (zero quad border seam!), on an exact 4.0s harmonic pulse.

uniform float time_sec = -1.0;
uniform float phase_offset = 0.0;
uniform vec4 core_color : source_color = vec4(0.68, 1.0, 0.90, 1.0);
uniform vec4 halo_color : source_color = vec4(0.16, 0.82, 0.66, 1.0);
uniform float core_radius : hint_range(0.04, 0.4) = 0.16;
uniform float intensity : hint_range(0.0, 2.0) = 0.95;
uniform float pulse_min : hint_range(0.1, 1.0) = 0.42;
uniform float flare_strength : hint_range(0.0, 1.0) = 0.28;
uniform float lights_out_scale : hint_range(0.2, 1.2) = 0.82;
uniform float lights_out : hint_range(0.0, 1.0) = 0.0;

const float OMEGA = 1.5707963268; // TAU / 4.0s -> exact seamless 4-second loop

void fragment() {
	float t = (time_sec >= 0.0 ? time_sec : TIME) + phase_offset;
	// Smooth calm coastal beacon heartbeat (1 full pulse every 4.0s)
	float wave = pow(0.5 + 0.5 * sin(t * OMEGA), 1.8);
	float pulse = mix(pulse_min, 1.0, wave) * mix(1.0, lights_out_scale, lights_out);

	vec2 d = (UV - vec2(0.5)) * 2.0;
	float r = length(d);
	float edge_win = 1.0 - smoothstep(0.18, 0.94, r);
	if (edge_win <= 0.001) {
		discard;
	}

	float core = exp(-(r * r) / (core_radius * core_radius));
	float halo = pow(max(1.0 - smoothstep(0.0, 0.92, r), 0.0), 2.4) * 0.58;
	// Delicate horizontal coastal-mist optical flare
	float flare = exp(-(d.y * d.y * 28.0 + d.x * d.x * 2.4)) * flare_strength * edge_win;

	vec3 col = halo_color.rgb * (halo + flare) + core_color.rgb * core;
	float a = clamp((core + halo + flare) * intensity * pulse, 0.0, 1.0);
	COLOR = vec4(col * intensity * pulse, a);
}
