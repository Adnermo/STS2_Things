shader_type canvas_item;

// Rich crystalline ice-block sparkle, calm submerged sapphire-ice caustics & warm brass/amber lantern gleam
// for Act 3 Journey Railway's Top-Down Square Floor Ice-Cellar Pit Shop Tray (`ice_cellar_rug.png`).
// Strictly masks bright translucent glacier-blue ice chunks, snow rim & submerged sapphire ice bed
// while keeping the central card/relic/potion area calm and readable.
// Zero early `return;` statements inside fragment(); uses `varying vec4 v_modulate`.

uniform float glint_pos : hint_range(-1.5, 2.5) = -1.2;
uniform float glint_width : hint_range(0.03, 0.35) = 0.11;
uniform float frost_strength : hint_range(0.0, 1.0) = 0.56;
uniform float time_sec = 0.0;

varying vec4 v_modulate;

void vertex() {
	v_modulate = COLOR;
}

void fragment() {
	vec4 tex = texture(TEXTURE, UV);
	vec3 rgb = tex.rgb;

	float lum = dot(rgb, vec3(0.299, 0.587, 0.114));
	float cool_br = rgb.b - rgb.r;
	float cool_gr = rgb.g - rgb.r;

	// 1. Bright translucent cyan-blue glacier ice cubes, crushed snow rim & icicles along corners/walls
	float ice_mask = smoothstep(0.03, 0.14, cool_br)
		* smoothstep(0.00, 0.09, cool_gr)
		* smoothstep(0.38, 0.62, lum);

	vec2 centered = (UV - vec2(0.5, 0.52)) * vec2(2.0, 2.0);
	float radial = length(centered * vec2(0.95, 1.05));
	float perim = smoothstep(0.42, 0.86, radial);
	float final_mask = ice_mask * (0.28 + 0.72 * perim);

	float diag = UV.x * 0.78 + UV.y * 0.52;
	float sweep = exp(-pow((diag - glint_pos) / max(glint_width, 0.001), 2.0));
	float twinkle = 0.55 + 0.45 * sin(time_sec * 1.9 + UV.x * 11.0 - UV.y * 7.0);
	float micro_facet = pow(max(0.5 + 0.5 * sin(time_sec * 2.4 + UV.x * 38.0 + UV.y * 29.0), 0.0), 5.0);

	vec3 ice_sheen = vec3(0.70, 0.93, 1.0);
	rgb += ice_sheen * final_mask * (sweep * 0.30 + twinkle * 0.06 + micro_facet * 0.09) * frost_strength;

	// 2. Whisper-calm submerged sapphire glacier-ice refraction caustics inside the central deep ice bed
	//    (reads like thick translucent glacial ice while staying calm behind all 14 shop slots!)
	float bed_mask = smoothstep(0.06, 0.18, cool_br)
		* smoothstep(0.02, 0.12, cool_gr)
		* smoothstep(0.10, 0.24, lum)
		* (1.0 - smoothstep(0.46, 0.64, lum))
		* (1.0 - smoothstep(0.58, 0.90, radial));
	float c_wave1 = sin(UV.x * 15.0 + UV.y * 9.0 + time_sec * 0.55);
	float c_wave2 = cos(UV.x * 11.0 - UV.y * 14.0 - time_sec * 0.42);
	float caustic = pow(max(0.5 + 0.5 * (c_wave1 * c_wave2), 0.0), 3.0);
	rgb += vec3(0.28, 0.74, 0.94) * bed_mask * (caustic * 0.065 + sweep * 0.055) * frost_strength;

	// 3. Subtle warm flickering overhead carriage-lantern sheen on walnut collar nails, brass pull-ring,
	//    oak beer barrel & amber glass bottles (warm-vs-cold theatrical depth!)
	float warm_rb = rgb.r - rgb.b;
	float brass_mask = smoothstep(0.14, 0.34, warm_rb)
		* smoothstep(0.28, 0.56, rgb.r)
		* smoothstep(0.20, 0.44, lum);
	float warm_flick = 0.5 + 0.32 * sin(time_sec * 4.2 + UV.x * 6.5) + 0.18 * cos(time_sec * 7.6 - UV.y * 9.0);
	rgb += vec3(1.0, 0.74, 0.34) * brass_mask * (warm_flick - 0.38) * 0.14 * frost_strength;

	COLOR = vec4(clamp(rgb, 0.0, 1.0), tex.a) * v_modulate;
}
