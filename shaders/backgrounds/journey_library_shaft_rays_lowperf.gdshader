shader_type canvas_item;
render_mode unshaded, blend_add;

// Low-perf top-down volumetric library zenith light shafts (supports cropped uv_rect).
// 100% uniform-compatible with journey_library_shaft_rays.gdshader:
//   - Hoists timing & scale factors into vertex()
//   - Replaces exp() and third sine/sqrt harmonic with crisp 2-band shafts + algebraic horizontal falloff

uniform float time_sec = -1.0;
uniform float ray_intensity : hint_range(0.0, 1.2) = 0.46;
uniform float front_veil_mode : hint_range(0.0, 1.0) = 0.0;
uniform float ascent_offset = 0.0;
uniform vec4 uv_rect = vec4(0.0, 0.0, 1.0, 1.0);

varying vec2 v_ray_uv;
varying vec4 v_params; // (t, sway_t, dust_phase, base_scale)

void vertex() {
	v_ray_uv = uv_rect.xy + UV * uv_rect.zw;
	float t = time_sec >= 0.0 ? time_sec : TIME;
	float breathe = 0.92 + 0.08 * sin(t * 0.55);
	v_params = vec4(
		t,
		sin(t * 0.25) * 0.22,
		ascent_offset * TAU * 1.5 + t * 0.45,
		ray_intensity * mix(1.0, 0.40, front_veil_mode) * breathe
	);
}

void fragment() {
	vec2 ruv = v_ray_uv;
	float dx_c = (ruv.x - 0.50) * (1.0 / 0.30);
	if (ruv.y > 0.90 || abs(dx_c) > 2.4 || ray_intensity < 0.002) {
		discard;
	}

	vec2 delta = ruv - vec2(0.50, -0.62);
	float angle = atan(delta.x, max(delta.y, 0.01));

	float s1 = 0.5 + 0.5 * sin(angle * 15.0 + 0.6 + v_params.y);
	float s2 = 0.5 + 0.5 * sin(angle * 7.0 + 0.2 - v_params.x * 0.11);
	float b1 = s1 * s1 * s1;
	float b2 = s2 * s2;
	float shafts = b1 * 0.62 + b2 * 0.38;

	float hx2 = dx_c * dx_c;
	float hk = 1.0 / (1.0 + 0.58 * hx2);
	float horiz_env = hk * hk;
	float vert_env = smoothstep(0.0, 0.14, ruv.y) * (1.0 - smoothstep(0.52, 0.90, ruv.y));
	float side_feather = smoothstep(0.02, 0.06, ruv.x) * (1.0 - smoothstep(0.94, 0.98, ruv.x));

	float dust = 0.82 + 0.18 * sin(ruv.y * 18.0 - v_params.z + ruv.x * 11.0);
	vec3 beam_col = mix(vec3(0.92, 0.82, 0.64), vec3(1.00, 0.78, 0.46), smoothstep(0.18, 0.72, ruv.y));
	float hp_protect = mix(1.0, 1.0 - smoothstep(0.68, 0.80, ruv.y) * 0.65, front_veil_mode);

	float energy = (shafts * 0.78 + 0.22) * horiz_env * vert_env * side_feather * dust;
	COLOR = vec4(beam_col * energy * hp_protect * v_params.w, 1.0);
}
