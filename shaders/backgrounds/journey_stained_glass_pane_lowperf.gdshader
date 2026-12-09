shader_type canvas_item;
render_mode unshaded, blend_mix;

// Low-perf backlit cathedral stained-glass panes for Act 3 "Journey" Stained-Glass Sparrows.
// 100% uniform-compatible with journey_stained_glass_pane.gdshader (including uv_rect for cropped panes):
//   - Hoists mood weights, timing, sky aspect, and fallback celestial boost into vertex()
//   - Uses fast algebraic falloff for Sun/Moon backlighting bloom

uniform float mood_day : hint_range(0.0, 1.0) = 1.0;
uniform float mood_dusk : hint_range(0.0, 1.0) = 0.0;
uniform float mood_night : hint_range(0.0, 1.0) = 0.0;

uniform float time_sec = -1.0;
uniform float time_offset = 0.0;
uniform float celestial_cycle_active : hint_range(0.0, 1.0) = 0.0;
uniform vec2 sun_sky_pos = vec2(0.18, 0.24);
uniform float sun_visibility : hint_range(0.0, 1.0) = 0.0;
uniform vec2 moon_sky_pos = vec2(0.18, 0.24);
uniform float moon_visibility : hint_range(0.0, 1.0) = 0.0;
uniform float sky_horizon_y : hint_range(0.30, 0.70) = 0.40;
uniform vec4 uv_rect = vec4(0.0, 0.0, 1.0, 1.0);

uniform float stained_glass_strength : hint_range(0.0, 1.0) = 1.0;
uniform float refract_pulse : hint_range(0.0, 1.0) = 0.0;

varying vec2 v_corridor_uv;
varying vec4 v_mood; // (wd, wk, wn, t)
varying vec4 v_sky;  // (cel_static_boost, horizon_inv, sky_aspect_x, lead_mood_scale)

void vertex() {
	v_corridor_uv = uv_rect.xy + UV * uv_rect.zw;

	float w_sum = max(mood_day + mood_dusk + mood_night, 0.0001);
	float wd = mood_day / w_sum;
	float wk = mood_dusk / w_sum;
	float wn = mood_night / w_sum;
	float t = (time_sec >= 0.0 ? time_sec : TIME) + time_offset;
	float horizon_inv = 1.0 / max(sky_horizon_y, 0.01);

	v_mood = vec4(wd, wk, wn, t);
	v_sky = vec4(
		wd * 0.16 + wk * 0.22 + wn * 0.12,
		horizon_inv,
		2048.0 / max(960.0 * sky_horizon_y, 1.0),
		wd * 0.75 + wk * 0.65 + wn * 0.48
	);
}

void fragment() {
	vec4 pane = texture(TEXTURE, UV);
	float mask = pane.a * stained_glass_strength;
	if (mask < 0.004) {
		discard;
	}

	vec2 cuv = v_corridor_uv;
	float wd = v_mood.x;
	float wk = v_mood.y;
	float wn = v_mood.z;
	float t = v_mood.w;

	float luma = dot(pane.rgb, vec3(0.299, 0.587, 0.114));
	float max_c = max(pane.r, max(pane.g, pane.b));
	float min_c = min(pane.r, min(pane.g, pane.b));
	float chroma = max_c - min_c;
	float is_glass = smoothstep(0.12, 0.26, max_c + chroma * 0.35);

	float cel_boost = 0.0;
	if (celestial_cycle_active > 0.01) {
		vec2 sky_uv = vec2(cuv.x, clamp(cuv.y * v_sky.y, 0.0, 1.0));
		vec2 sky_aspect = vec2(v_sky.z, 1.0);
		if (sun_visibility > 0.01) {
			vec2 sd = (sky_uv - sun_sky_pos) * sky_aspect;
			float sd2 = dot(sd, sd);
			float sk = 1.0 / (1.0 + 1.8 * sd2 + 1.2 * sqrt(sd2));
			cel_boost += sk * sk * 0.48 * sun_visibility;
		}
		if (moon_visibility > 0.01) {
			vec2 md = (sky_uv - moon_sky_pos) * sky_aspect;
			float md2 = dot(md, md);
			float mk = 1.0 / (1.0 + 2.2 * md2 + 1.4 * sqrt(md2));
			cel_boost += mk * mk * 0.36 * moon_visibility;
		}
	} else {
		cel_boost = v_sky.x;
	}

	float shimmer = 0.93 + 0.07 * sin(cuv.x * 16.0 - t * 0.55 + cuv.y * 8.0)
	              + 0.03 * sin(t * 2.4 + cuv.x * 42.0 + cuv.y * 28.0);

	vec3 day_glass = pane.rgb * vec3(1.16, 1.14, 1.12) * (0.98 + cel_boost * 0.65);
	vec3 dusk_glass = pane.rgb * vec3(1.26, 0.92, 0.78) * (0.92 + cel_boost * 0.75)
		+ vec3(0.10, 0.04, 0.01) * luma;
	vec3 night_glass = pane.rgb * vec3(0.64, 0.78, 1.14) * (0.84 + cel_boost * 0.85)
		+ vec3(0.02, 0.05, 0.12) * is_glass;

	vec3 lit_glass = (day_glass * wd + dusk_glass * wk + night_glass * wn) * shimmer;

	float lit_luma = dot(lit_glass, vec3(0.299, 0.587, 0.114));
	lit_glass = mix(vec3(lit_luma), lit_glass, 1.14);

	if (refract_pulse > 0.005) {
		float wave = 0.5 + 0.5 * sin(cuv.x * 18.0 - t * 9.0 + cuv.y * 10.0);
		lit_glass += lit_glass * refract_pulse * (0.34 + 0.24 * wave) * is_glass;
	}

	vec3 lead_col = pane.rgb * v_sky.w;
	vec3 final_rgb = mix(lead_col, lit_glass, is_glass);

	float glass_alpha = mix(0.97, mix(0.86, 0.79, clamp(cel_boost, 0.0, 1.0)), is_glass);

	COLOR = vec4(clamp(final_rgb, vec3(0.0), vec3(1.22)), mask * glass_alpha);
}
