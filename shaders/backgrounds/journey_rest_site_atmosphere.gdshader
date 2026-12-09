shader_type canvas_item;
render_mode unshaded;

// Unified atmospheric overlay for the Act 3 Journey Open-Air Coastal Railway Rest Site:
// 1) Slow drifting dusk twilight cloud wisps strictly in the upper sky (clear of station canopy roof).
// 2) Subtle twinkling first evening stars peeking through the upper-left indigo sky (clear of UI header).
// 3) Ethereal coastal sea-mist ribbons drifting smoothly off the ocean across the distant seawall,
//    vanishing railway tracks, and base of the lonely semaphore signal post.
// 100% analytic smooth math (zero grid seams), exact 4.0s periodic loop for seamless GIF & real-time play.

uniform float time_sec = -1.0;
uniform float lights_out : hint_range(0.0, 1.0) = 0.0;
uniform vec4 uv_rect = vec4(0.0, 0.0, 1.0, 1.0);

const float OMEGA = 1.5707963268; // TAU / 4.0s -> exact seamless 4-second loop

float star_point(vec2 uv, vec2 pos, float t, float phase, float size_px) {
	vec2 d = (uv - pos) * vec2(2048.0, 960.0);
	if (abs(d.x) > 10.0 || abs(d.y) > 10.0) {
		return 0.0;
	}
	float dist2 = dot(d, d);
	float core = exp(-dist2 / (size_px * size_px));
	float halo = exp(-dist2 / (size_px * size_px * 7.5)) * 0.34;
	float tw = 0.42 + 0.58 * pow(max(0.5 + 0.5 * sin(t * OMEGA + phase), 1e-4), 2.2);
	return (core + halo) * tw;
}

// Distant painterly twilight seabird silhouette gliding serenely across the upper-left dusk horizon (exact 4.0s loop)
float distant_seabird(vec2 uv, float t, float x_start, float x_end, float y_base, float span_px, float wing_h_px, float phase) {
	float u_t = fract(t * 0.25 + phase);
	float fade = smoothstep(0.0, 0.20, u_t) * (1.0 - smoothstep(0.80, 1.0, u_t));
	if (fade <= 0.002) {
		return 0.0;
	}
	float flap = sin(t * OMEGA * 2.0 + phase * 6.2831853);
	float bx = mix(x_start, x_end, u_t);
	float by = y_base - sin(u_t * 3.14159265) * 0.010 - flap * 0.0014;
	vec2 d = (uv - vec2(bx, by)) * vec2(2048.0, 960.0);
	if (abs(d.x) > span_px * 1.15 || abs(d.y) > wing_h_px * 2.4 + 3.0) {
		return 0.0;
	}
	float ax = abs(d.x) / max(span_px, 1.0);
	// Curved coastal gull wing arch flexing gently with each lazy wingbeat
	float wing_y = (-sin(ax * 3.14159265) * (0.35 + 0.65 * flap) + ax * ax * 0.32) * wing_h_px;
	float thick = mix(1.35, 0.32, ax);
	float shape = (1.0 - smoothstep(thick * 0.22, thick + 0.95, abs(d.y - wing_y))) * (1.0 - smoothstep(0.82, 1.04, ax));
	return shape * fade;
}

void fragment() {
	float t = (time_sec >= 0.0 ? time_sec : TIME);
	vec2 uv = mix(uv_rect.xy, uv_rect.zw, UV);

	vec3 accum_col = vec3(0.0);
	float accum_a = 0.0;

	// ---- 1) Slow drifting upper twilight cloud wisps (strictly above sea horizon UV.y < 0.245 & left of canopy roof) ----
	float sky_mask = (1.0 - smoothstep(0.165, 0.255, uv.y)) * smoothstep(0.01, 0.07, uv.y) * (1.0 - smoothstep(0.48, 0.65, uv.x));
	if (sky_mask > 0.002) {
		float c1 = sin(uv.x * 18.0 - t * OMEGA + uv.y * 14.0);
		float c2 = sin(uv.x * 31.0 - t * OMEGA * 2.0 - uv.y * 22.0 + 1.4);
		float c3 = cos(uv.x * 11.0 - t * OMEGA + uv.y * 36.0 + 2.8);
		float cloud_wisp = smoothstep(0.28, 0.86, 0.5 + 0.5 * (c1 * 0.46 + c2 * 0.26 + c3 * 0.28));
		// Warm muted dusk peach-rose near horizon transitioning to soft cool indigo-lavender higher up
		float near_horizon = smoothstep(0.11, 0.23, uv.y) * (1.0 - smoothstep(0.10, 0.46, uv.x));
		vec3 wisp_lit = mix(vec3(0.30, 0.36, 0.54), vec3(0.76, 0.52, 0.48), near_horizon * 0.72);
		vec3 wisp_moon = vec3(0.24, 0.34, 0.52);
		vec3 wisp_col = mix(wisp_lit, wisp_moon, lights_out);
		float wa = cloud_wisp * sky_mask * mix(0.11, 0.075, lights_out);
		accum_col += wisp_col * wa;
		accum_a += wa;
	}

	// ---- 2) Delicate twinkling first twilight stars in the deepest upper-left & far-left dusk sky ----
	// Strictly kept out of the central RestSiteRoom Header/Buttons band so UI stays 100% clean!
	if (uv.y < 0.18 && uv.x < 0.54) {
		float s = 0.0;
		s += star_point(uv, vec2(0.162, 0.088), t, 0.3, 1.55);
		s += star_point(uv, vec2(0.238, 0.062), t, 1.7, 1.80);
		s += star_point(uv, vec2(0.296, 0.114), t, 3.1, 1.45);
		s += star_point(uv, vec2(0.352, 0.074), t, 4.4, 1.65);
		s += star_point(uv, vec2(0.418, 0.098), t, 2.2, 1.40);
		s += star_point(uv, vec2(0.194, 0.132), t, 5.1, 1.35);
		s += star_point(uv, vec2(0.092, 0.104), t, 0.9, 1.50);
		float star_boost = mix(0.46, 0.78, lights_out);
		float sa = clamp(s * star_boost, 0.0, 0.85);
		vec3 star_col = vec3(0.86, 0.93, 1.0);
		accum_col += star_col * sa;
		accum_a += sa;
	}

	// ---- 3) Distant gliding twilight seabird silhouettes across the calm upper-left dusk sky (clear of UI!) ----
	if (uv.y > 0.12 && uv.y < 0.23 && uv.x > 0.12 && uv.x < 0.43 && lights_out < 0.95) {
		float b1 = distant_seabird(uv, t, 0.38, 0.15, 0.172, 11.5, 4.2, 0.14);
		float b2 = distant_seabird(uv, t, 0.41, 0.19, 0.196, 8.6, 3.2, 0.62);
		float birds = clamp(b1 + b2, 0.0, 1.0) * (1.0 - lights_out * 0.85);
		if (birds > 0.002) {
			float ba = birds * 0.52;
			accum_col += vec3(0.14, 0.16, 0.27) * ba;
			accum_a += ba;
		}
	}

	// ---- 4) Rolling coastal sea-mist ribbons drifting gently across the distant horizon, seawall, & vanishing tracks ----
	// Focused cleanly around the far railway vanishing corridor & coastal cliffs (UV.y = 0.22..0.58), fading smoothly out
	// before foreground beach/platform so characters remain razor-sharp!
	float mist_y = smoothstep(0.19, 0.30, uv.y) * (1.0 - smoothstep(0.34, 0.60, uv.y));
	float mist_x = smoothstep(0.12, 0.34, uv.x) * (1.0 - smoothstep(0.56, 0.76, uv.x));
	float mist_env = mist_y * mist_x;
	if (mist_env > 0.002) {
		float m1 = sin(uv.x * 16.0 - t * OMEGA + sin(uv.y * 20.0) * 1.1);
		float m2 = sin(uv.x * 29.0 - t * OMEGA * 2.0 + uv.y * 18.0 + 1.9);
		float m3 = cos(uv.x * 9.0 - t * OMEGA - uv.y * 30.0 + 0.7);
		float ribbon = smoothstep(0.24, 0.84, 0.5 + 0.5 * (m1 * 0.45 + m2 * 0.25 + m3 * 0.30));
		// Second subtle high-speed coastal mist wisp layer
		float m4 = sin(uv.x * 42.0 - t * OMEGA * 2.0 + uv.y * 28.0);
		float wisp2 = smoothstep(0.42, 0.92, 0.5 + 0.5 * m4) * 0.45;
		float ma = (ribbon * 0.78 + wisp2) * mist_env * mix(0.135, 0.165, lights_out);
		vec3 mist_col = mix(vec3(0.42, 0.56, 0.66), vec3(0.32, 0.46, 0.62), lights_out);
		// Subtle emerald tint caught in the sea-mist directly around & beneath the glowing railway semaphore lamp
		vec2 d_sem = (uv - vec2(0.556, 0.315)) * vec2(1.0, 0.62);
		float sem_mist = exp(-dot(d_sem, d_sem) * 240.0) * (0.72 + 0.28 * sin(t * OMEGA));
		mist_col = mix(mist_col, vec3(0.18, 0.82, 0.68), clamp(sem_mist * 0.65, 0.0, 0.65));
		accum_col += mist_col * (ma + sem_mist * 0.055);
		accum_a += ma + sem_mist * 0.055;
	}

	float out_a = clamp(accum_a, 0.0, 0.85);
	if (out_a <= 0.002) {
		discard;
	}
	vec3 final_rgb = accum_col / max(accum_a, 0.001);
	COLOR = vec4(final_rgb, out_a);
}
