shader_type canvas_item;

// Subtle antique-brass lantern specular sweep & opening warm burst for
// Act 3 Journey Railway Line's exclusive steamer trunk (《海风黄铜行李箱》).
// Strictly zero early `return;` statements inside fragment() (Godot 4.5.1 safe).
// Captures vertex modulate via varying so texture color is NEVER double-multiplied!

uniform float glint_pos : hint_range(-1.5, 2.5) = -1.0;
uniform float glint_width : hint_range(0.02, 0.35) = 0.085;
uniform float glint_strength : hint_range(0.0, 1.2) = 0.55;
uniform float hover_warmth : hint_range(0.0, 1.0) = 0.0;
uniform float hit_flash : hint_range(0.0, 1.0) = 0.0;

varying vec4 v_modulate;

void vertex() {
	v_modulate = COLOR;
}

void fragment() {
	vec4 tex = texture(TEXTURE, UV);
	vec3 rgb = tex.rgb;

	// Selectively mask antique-brass hardware (warm golden-ochre pixels) so
	// matte petrol-blue canvas & weathered wood keep their painterly gouache look.
	float lum = dot(rgb, vec3(0.299, 0.587, 0.114));
	float warm_rb = rgb.r - rgb.b;
	float warm_gb = rgb.g - rgb.b;
	float brass_mask = smoothstep(0.11, 0.24, warm_rb)
		* smoothstep(0.06, 0.16, warm_gb)
		* smoothstep(0.18, 0.36, lum)
		* (1.0 - smoothstep(0.42, 0.62, rgb.r - rgb.g));

	// Diagonal sweeping lantern reflection across brass corners, rails, rivets & clasp.
	float diag = UV.x * 0.84 + UV.y * 0.42;
	float band = exp(-pow((diag - glint_pos) / max(glint_width, 0.001), 2.0));
	float secondary = 0.35 * exp(-pow((diag - (glint_pos - glint_width * 1.65)) / max(glint_width * 0.55, 0.001), 2.0));
	float sheen = (band + secondary) * glint_strength * (brass_mask * 0.92 + 0.08);

	// Gentle warm lantern kiss on hover (stronger on brass trim).
	vec3 glint_col = vec3(1.0, 0.91, 0.66);
	rgb += glint_col * sheen * 0.38;
	rgb += vec3(0.98, 0.80, 0.46) * hover_warmth * (0.035 + 0.085 * brass_mask);

	// Brief champagne-gold unlatch peak glow.
	rgb = mix(rgb, vec3(1.0, 0.94, 0.76), hit_flash * (0.26 + 0.22 * brass_mask));

	COLOR = vec4(clamp(rgb, 0.0, 1.0), tex.a) * v_modulate;
}
