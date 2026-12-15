shader_type canvas_item;

// Antique gilded-bronze specular sweep & muted gothic stained-glass inner glow for
// Act 3 Journey Corridor Line's exclusive square chest: 《馆藏星盘画匣》.
// Strictly zero early `return;` statements inside fragment() (Godot 4.5.1 safe).
// Uses `varying vec4 v_modulate` so texture color is never double-multiplied.

uniform float glint_pos : hint_range(-1.5, 2.5) = -1.0;
uniform float glint_width : hint_range(0.02, 0.35) = 0.085;
uniform float glint_strength : hint_range(0.0, 1.2) = 0.56;
uniform float glass_pulse : hint_range(0.0, 1.5) = 0.25;
uniform float hover_warmth : hint_range(0.0, 1.0) = 0.0;
uniform float hit_flash : hint_range(0.0, 1.0) = 0.0;

varying vec4 v_modulate;

void vertex() {
	v_modulate = COLOR;
}

void fragment() {
	vec4 tex = texture(TEXTURE, UV);
	vec3 rgb = tex.rgb;

	float lum = dot(rgb, vec3(0.299, 0.587, 0.114));
	float max_c = max(rgb.r, max(rgb.g, rgb.b));
	float min_c = min(rgb.r, min(rgb.g, rgb.b));
	float sat = (max_c - min_c) / max(max_c, 0.001);

	// 1. Tarnished antique-bronze / gilded picture-frame molding mask
	float warm_rb = rgb.r - rgb.b;
	float warm_gb = rgb.g - rgb.b;
	float bronze_mask = smoothstep(0.10, 0.24, warm_rb)
		* smoothstep(0.05, 0.16, warm_gb)
		* smoothstep(0.18, 0.36, lum)
		* (1.0 - smoothstep(0.40, 0.62, rgb.r - rgb.g));

	// 2. Gothic stained-glass inlay mask (saturated sapphire / ruby-rose / amber glass panes)
	float glass_mask = smoothstep(0.30, 0.52, sat) * smoothstep(0.16, 0.34, lum) * (1.0 - bronze_mask * 0.65);

	// Diagonal gallery lantern sheen sweeping softly over gilded bronze bevels & astrolabe carvings
	float diag = UV.x * 0.82 + UV.y * 0.44;
	float band = exp(-pow((diag - glint_pos) / max(glint_width, 0.001), 2.0));
	float secondary = 0.34 * exp(-pow((diag - (glint_pos - glint_width * 1.6)) / max(glint_width * 0.55, 0.001), 2.0));
	float sheen = (band + secondary) * glint_strength * (bronze_mask * 0.90 + 0.08);

	vec3 glint_col = vec3(1.0, 0.92, 0.72);
	rgb += glint_col * sheen * 0.38;

	// Subtle luminous breathing inside stained-glass lancet & rose inlays
	vec3 glass_boost = rgb * (0.26 * glass_pulse * glass_mask);
	rgb += glass_boost;

	// Gentle warm candlelight kiss on hover
	rgb += vec3(0.98, 0.84, 0.58) * hover_warmth * (0.032 + 0.085 * bronze_mask + 0.065 * glass_mask);

	// Brief champagne-starlight unlatch burst flash
	rgb = mix(rgb, vec3(1.0, 0.95, 0.82), hit_flash * (0.26 + 0.24 * bronze_mask + 0.18 * glass_mask));

	COLOR = vec4(clamp(rgb, 0.0, 1.0), tex.a) * v_modulate;
}
