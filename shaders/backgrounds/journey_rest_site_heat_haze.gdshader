shader_type canvas_item;
render_mode unshaded;

// Rising campfire heat-haze refraction shimmer strictly above the coastal station brazier.
// Uses Godot 4 hint_screen_texture with a tilted coastal-breeze thermal plume envelope that
// strictly reaches 0.0 inside all four quad margins (zero rectangular edges) and loops seamlessly every 4.0s.

uniform sampler2D screen_texture : hint_screen_texture, repeat_disable, filter_linear;
uniform float time_sec = -1.0;
uniform float heat_strength : hint_range(0.0, 2.0) = 1.0;

const float OMEGA = 1.5707963268; // TAU / 4.0s -> exact seamless 4-second loop

void fragment() {
	float t = (time_sec >= 0.0 ? time_sec : TIME);

	// 0 at flame base (UV.y = 1.0), rising to 1 at top of thermal plume (UV.y = 0.0)
	float rise = clamp(1.0 - UV.y, 0.0, 1.0);

	// Thermal column drifts gently up-right in the coastal sea breeze with subtle convective sway
	float plume_cx = 0.41 + rise * 0.18 + sin(rise * 6.2 - t * OMEGA * 2.0) * 0.032 * rise;
	float half_w = mix(0.24, 0.36, rise);

	float horiz = 1.0 - smoothstep(0.06, 1.0, abs(UV.x - plume_cx) / half_w);
	float vert = smoothstep(0.04, 0.22, rise) * (1.0 - smoothstep(0.26, 0.96, rise));
	float mask = horiz * horiz * vert;

	if (mask <= 0.002) {
		discard;
	}

	// Rising multi-frequency convective heat ripples (exact integer harmonics over 4.0s -> 100% seamless loop)
	float w1 = sin(UV.y * 26.0 + t * OMEGA * 4.0 + sin(UV.x * 12.0 - t * OMEGA * 2.0) * 1.45);
	float w2 = sin(UV.y * 46.0 + t * OMEGA * 6.0 - UV.x * 19.0 + 1.1);
	float w3 = cos(UV.y * 32.0 + t * OMEGA * 4.0 + UV.x * 23.0 + 2.3);

	vec2 disp = vec2(
		(w1 * 0.62 + w2 * 0.38) * 0.0026,
		(w3 * 0.56 + w2 * 0.44) * 0.0015
	) * mask * heat_strength;

	vec2 sample_uv = clamp(SCREEN_UV + disp, vec2(0.001), vec2(0.999));
	vec3 refracted = texture(screen_texture, sample_uv).rgb;

	// Whisper-subtle warm refractive shimmer directly above the hottest flame tip
	float warm_air = (1.0 - smoothstep(0.14, 0.56, rise)) * mask * (0.45 + 0.55 * w1);
	refracted += vec3(1.0, 0.72, 0.36) * warm_air * 0.024 * heat_strength;

	COLOR = vec4(refracted, smoothstep(0.002, 0.07, mask));
}
