shader_type canvas_item;
render_mode unshaded, blend_add;

// High-performance ethereal top-down volumetric light shafts streaming down the center of the
// cylindrical wooden library onto the circular dais and players (early-culls occluded sides & bottom,
// replaces expensive pow() calls with fast algebraic powers).

uniform float time_sec = -1.0;
uniform float ray_intensity : hint_range(0.0, 1.2) = 0.46;
uniform float front_veil_mode : hint_range(0.0, 1.0) = 0.0;
uniform float ascent_offset = 0.0;

void fragment() {
	float dx_c = (UV.x - 0.50) * (1.0 / 0.30);
	if (UV.y > 0.90 || abs(dx_c) > 2.4 || ray_intensity < 0.002) {
		discard;
	}

	float t = time_sec >= 0.0 ? time_sec : TIME;

	vec2 delta = UV - vec2(0.50, -0.62);
	float angle = atan(delta.x, max(delta.y, 0.01));

	float s1 = 0.5 + 0.5 * sin(angle * 15.0 + 0.6 + sin(t * 0.25) * 0.22);
	float s2 = 0.5 + 0.5 * sin(angle * 27.0 - 1.4 - t * 0.14);
	float s3 = 0.5 + 0.5 * sin(angle * 7.0 + 0.2);
	float b1 = s1 * s1 * sqrt(s1);
	float b2 = s2 * s2 * s2;
	float b3 = s3 * s3;
	float shafts = b1 * 0.46 + b2 * 0.28 + b3 * 0.26;

	float horiz_env = exp(-dx_c * dx_c);
	float vert_env = smoothstep(0.0, 0.14, UV.y) * (1.0 - smoothstep(0.52, 0.90, UV.y));

	float dust = 0.82 + 0.18 * sin(UV.y * 18.0 - ascent_offset * TAU * 1.5 - t * 0.45 + UV.x * 11.0);
	float breathe = 0.92 + 0.08 * sin(t * 0.55);

	vec3 beam_col = mix(vec3(0.92, 0.82, 0.64), vec3(1.00, 0.78, 0.46), smoothstep(0.18, 0.72, UV.y));

	float hp_protect = mix(1.0, 1.0 - smoothstep(0.68, 0.80, UV.y) * 0.65, front_veil_mode);
	float veil_scale = mix(1.0, 0.40, front_veil_mode) * hp_protect;

	float energy = (shafts * 0.78 + 0.22) * horiz_env * vert_env * dust * breathe;
	COLOR = vec4(beam_col * energy * ray_intensity * veil_scale, 1.0);
}
