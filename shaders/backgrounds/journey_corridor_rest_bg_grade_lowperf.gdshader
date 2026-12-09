shader_type canvas_item;
render_mode unshaded;

// Low-perf Corridor Rest Site base plate shader:
// Eliminates pow(), skips exponential falloffs outside lantern/armillary bounding circles.

uniform float time_sec = -1.0;
uniform float lights_out : hint_range(0.0, 1.0) = 0.0;
uniform vec3 mood_weights = vec3(0.0, 1.0, 0.0);

uniform vec2 far_lantern_uv = vec2(0.6032, 0.3802);
uniform vec2 near_lantern_uv = vec2(0.8036, 0.3271);
uniform vec2 far_armillary_uv = vec2(0.6736, 0.4688);
uniform vec2 near_armillary_uv = vec2(0.8194, 0.5104);

const float OMEGA = 1.5707963268; // TAU / 4.0s

float soft_box(vec2 uv, vec2 mn, vec2 mx, vec2 feather) {
	vec2 lo = smoothstep(mn - feather, mn + feather, uv);
	vec2 hi = smoothstep(mx + feather, mx - feather, uv);
	return lo.x * lo.y * hi.x * hi.y;
}

void fragment() {
	float t = (time_sec >= 0.0 ? time_sec : TIME);
	vec2 uv = UV;

	// 1) Localized breeze sway on the two tattered indigo-gold banners
	if (uv.x > 0.655 && uv.x < 0.792 && uv.y > 0.258 && uv.y < 0.530) {
		float far_b = soft_box(uv, vec2(0.662, 0.270), vec2(0.688, 0.398), vec2(0.005, 0.010));
		float near_b = soft_box(uv, vec2(0.750, 0.275), vec2(0.784, 0.515), vec2(0.006, 0.012));
		float banner_zone = clamp(far_b + near_b, 0.0, 1.0);
		if (banner_zone > 0.01) {
			vec3 probe = texture(TEXTURE, uv).rgb;
			float is_indigo = smoothstep(0.015, 0.075, probe.b - probe.r);
			float pin = (far_b >= near_b)
				? clamp((uv.y - 0.268) / 0.125, 0.0, 1.0)
				: clamp((uv.y - 0.272) / 0.235, 0.0, 1.0);
			float pin_w = pin * pin;
			float wave = (sin(t * OMEGA * 2.0 - uv.y * 38.0 + uv.x * 16.0) * 0.68
				+ sin(t * OMEGA * 3.0 - uv.y * 62.0) * 0.32) * 0.00195;
			uv.x += wave * banner_zone * is_indigo * pin_w;
		}
	}

	vec4 tex = texture(TEXTURE, clamp(uv, vec2(0.001), vec2(0.999)));
	vec3 col = tex.rgb;

	// 2) 3-mood cohesive ambient tone
	vec3 mw = mood_weights / max(mood_weights.x + mood_weights.y + mood_weights.z, 0.0001);
	vec3 day_col = col * vec3(1.04, 1.04, 1.06) + vec3(0.018, 0.020, 0.026);
	vec3 dusk_col = col * vec3(0.84, 0.82, 0.88);
	vec3 night_col = col * vec3(0.60, 0.67, 0.84);
	float right_shadow = smoothstep(0.68, 0.98, UV.x) * 0.14;
	col = day_col * mw.x + dusk_col * mw.y + night_col * mw.z;
	col *= (1.0 - right_shadow * (0.45 * mw.x + 0.85 * mw.y + 1.0 * mw.z));

	// 3) Antique-brass shimmer on recessed wall-niche armillary spheres (early bounding-box reject, zero pow())
	if (UV.x > 0.61 && UV.x < 0.88 && UV.y > 0.37 && UV.y < 0.61) {
		vec2 da_far = (UV - far_armillary_uv) * vec2(1.0, 0.42);
		vec2 da_near = (UV - near_armillary_uv) * vec2(1.0, 0.42);
		float df2 = dot(da_far, da_far);
		float dn2 = dot(da_near, da_near);
		float arm_far = (df2 < 0.003) ? exp(-df2 * 2600.0) : 0.0;
		float arm_near = (dn2 < 0.006) ? exp(-dn2 * 1250.0) : 0.0;
		float arm_mask = clamp(arm_far + arm_near, 0.0, 1.0);
		if (arm_mask > 0.02) {
			float brass_luma = smoothstep(0.28, 0.56, dot(tex.rgb, vec3(0.35, 0.45, 0.20)));
			float glint_band = 0.5 + 0.5 * sin(t * OMEGA * 2.0 + UV.x * 110.0 - UV.y * 55.0);
			float g2 = glint_band * glint_band;
			glint_band = g2 * g2;
			vec3 glint_tint = mix(vec3(0.76, 0.86, 1.0), vec3(1.0, 0.84, 0.48), clamp(1.0 - lights_out * 0.65, 0.0, 1.0));
			col += glint_tint * arm_mask * brass_luma * glint_band * 0.11;
		}
	}

	// 4) Hanging lantern oil-flame micro-shimmer + Lights-Out settle (tight radius guard)
	float halo_far = 0.0;
	float halo_near = 0.0;
	float core_far = 0.0;
	float core_near = 0.0;
	if (UV.x > 0.48 && UV.x < 0.94 && UV.y > 0.14 && UV.y < 0.56) {
		vec2 d_far = (UV - far_lantern_uv) * vec2(1.0, 0.44);
		vec2 d_near = (UV - near_lantern_uv) * vec2(1.0, 0.44);
		float lf2 = dot(d_far, d_far);
		float ln2 = dot(d_near, d_near);
		if (lf2 < 0.024) {
			core_far = exp(-lf2 * 4200.0);
			halo_far = exp(-lf2 * 340.0);
		}
		if (ln2 < 0.042) {
			core_near = exp(-ln2 * 2100.0);
			halo_near = exp(-ln2 * 190.0);
		}
	}

	if (lights_out < 0.99 && (halo_far + halo_near) > 0.002) {
		float flick_far = 0.07 * sin(t * OMEGA * 2.0 + 0.6) + 0.04 * sin(t * OMEGA * 4.0 + 2.0);
		float flick_near = 0.07 * sin(t * OMEGA * 2.0 + 2.3) + 0.04 * sin(t * OMEGA * 4.0 + 0.4);
		float warmth = clamp((tex.r - tex.b) * 1.6, 0.0, 1.0);
		float lantern_boost = 0.65 * mw.x + 1.0 * mw.y + 1.25 * mw.z;
		vec3 live_shimmer = vec3(1.0, 0.72, 0.30) * (
			(core_far * 0.32 + halo_far * 0.10) * (0.28 + flick_far) +
			(core_near * 0.34 + halo_near * 0.11) * (0.28 + flick_near)
		) * (0.45 + 0.55 * warmth) * (1.0 - lights_out) * lantern_boost;
		col += live_shimmer;
	}

	if (lights_out > 0.001) {
		vec3 quiet_tint = mix(vec3(0.76, 0.81, 0.90), vec3(0.66, 0.74, 0.89), mw.y + mw.z);
		vec3 settled = col * quiet_tint;
		float lantern_mask = clamp(halo_far + halo_near, 0.0, 1.0);
		if (lantern_mask > 0.002) {
			float warmth = clamp((tex.r - tex.b) * 1.5, 0.0, 1.0);
			vec3 cooled_lantern = mix(
				settled,
				vec3(dot(tex.rgb, vec3(0.30, 0.59, 0.11))) * vec3(0.42, 0.50, 0.66),
				warmth * 0.80
			);
			settled = mix(settled, cooled_lantern, lantern_mask);
		}
		col = mix(col, settled, lights_out);
	}

	COLOR = vec4(clamp(col, vec3(0.0), vec3(1.0)), tex.a);
}
