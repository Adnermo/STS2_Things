shader_type canvas_item;

// Subtle crystalline glacier-ice inner breath, floor-pit caustic shimmer & warm antique-brass railway
// lantern flicker for Act 3 Journey Railway Ice-Carriage Merchant Room.
// Strictly zero early `return;` statements inside fragment() (Godot 4.5.1 safe).
// Uses `varying vec4 v_modulate` and preserves tex.a for the 5 cut-out frosted arched windows.

uniform float time_sec = 0.0;
uniform float ice_pulse_strength : hint_range(0.0, 1.0) = 0.28;
uniform float lantern_flicker_strength : hint_range(0.0, 1.0) = 0.24;
uniform float shimmer_pos : hint_range(-1.5, 2.5) = -1.0;

varying vec4 v_modulate;

void vertex() {
	v_modulate = COLOR;
}

void fragment() {
	vec4 tex = texture(TEXTURE, UV);
	vec3 rgb = tex.rgb;

	float lum = dot(rgb, vec3(0.299, 0.587, 0.114));

	// 1. Translucent glacier-cyan ice blocks in the open floor pit & frosted arched window rims
	float cool_br = rgb.b - rgb.r;
	float cool_gr = rgb.g - rgb.r;
	float ice_mask = smoothstep(0.045, 0.15, cool_br)
		* smoothstep(0.01, 0.095, cool_gr)
		* smoothstep(0.18, 0.38, lum);

	// Slow organic crystalline breathing + delicate diagonal frost sparkle sweep + fine facet glint
	float breath = 0.5 + 0.5 * sin(time_sec * 1.15 + UV.x * 5.2 - UV.y * 3.1);
	float facet = pow(max(0.5 + 0.5 * sin(time_sec * 2.1 + UV.x * 26.0 + UV.y * 19.0), 0.0), 4.0);
	float diag = UV.x * 0.85 + UV.y * 0.45;
	float glint = exp(-pow((diag - shimmer_pos) / 0.11, 2.0));
	rgb += vec3(0.48, 0.86, 1.0) * ice_mask * (breath * 0.08 + facet * 0.055 + glint * 0.15) * ice_pulse_strength;

	// 2. Warm amber railway bulkhead sconces, brass refrigeration pipes & trunk hand-lantern glow
	float warm_rb = rgb.r - rgb.b;
	float lantern_mask = smoothstep(0.19, 0.40, warm_rb)
		* smoothstep(0.36, 0.62, rgb.r)
		* smoothstep(0.26, 0.50, lum);
	float flicker = 0.5
		+ 0.30 * sin(time_sec * 4.7 + UV.x * 11.0)
		+ 0.20 * sin(time_sec * 8.3 - UV.x * 17.0);
	rgb += vec3(1.0, 0.72, 0.28) * lantern_mask * (flicker - 0.32) * 0.30 * lantern_flicker_strength;

	COLOR = vec4(clamp(rgb, 0.0, 1.0), tex.a) * v_modulate;
}
