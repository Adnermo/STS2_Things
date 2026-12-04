shader_type canvas_item;
render_mode unshaded;

// Act 3 Journey — Corridor Rest Site ("The Broken Sky-Bridge Overlook") base plate shader:
// 1) Localized subtle high-altitude breeze sway STRICTLY on the two tattered indigo-gold banners
//    (warm-grey limestone pillars, arches, floor flagstones & balcony remain 100% rock-solid).
// 2) Live warm candle micro-flicker inside the two painted hanging wall lanterns when lit.
// 3) Subtle antique-brass specular shimmer on the two recessed wall-niche armillary spheres.
// 4) 3-mood cohesive architectural ambient grading (Daylight / Dusk / StarryNight via mood_weights).
// 5) Serene calm twilight settle & extinguished lantern cool-down when lights_out = 1.0.

uniform float time_sec = -1.0;
uniform float lights_out : hint_range(0.0, 1.0) = 0.0;
// (daylight, dusk, starry_night) — sum should equal 1.0
uniform vec3 mood_weights = vec3(0.0, 1.0, 0.0);

// Calibrated normalized UV anchors inside the 2520x960 stitched plate
uniform vec2 far_lantern_uv = vec2(0.6032, 0.3802);
uniform vec2 near_lantern_uv = vec2(0.8036, 0.3271);
uniform vec2 far_armillary_uv = vec2(0.6736, 0.4688);
uniform vec2 near_armillary_uv = vec2(0.8194, 0.5104);

const float OMEGA = 1.5707963268; // TAU / 4.0s -> exact seamless 4-second loop

float soft_box(vec2 uv, vec2 mn, vec2 mx, vec2 feather) {
	vec2 lo = smoothstep(mn - feather, mn + feather, uv);
	vec2 hi = smoothstep(mx + feather, mx - feather, uv);
	return lo.x * lo.y * hi.x * hi.y;
}

void fragment() {
	float t = (time_sec >= 0.0 ? time_sec : TIME);
	vec2 uv = UV;

	// 1) Subtle high-altitude cloth-wave sway strictly inside the two hanging indigo-gold banners
	//    Pinned near top crossbar so only lower hanging cloth and frayed bottom tails sway.
	float far_b = soft_box(uv, vec2(0.662, 0.270), vec2(0.688, 0.398), vec2(0.005, 0.010));
	float near_b = soft_box(uv, vec2(0.750, 0.275), vec2(0.784, 0.515), vec2(0.006, 0.012));
	float banner_zone = clamp(far_b + near_b, 0.0, 1.0);
	if (banner_zone > 0.01) {
		vec3 probe = texture(TEXTURE, uv).rgb;
		// Restrict strictly to cool indigo/navy cloth pixels (never touch warm grey-beige limestone!)
		float is_indigo = smoothstep(0.015, 0.075, probe.b - probe.r);
		float pin = 0.0;
		if (far_b >= near_b) {
			pin = clamp((uv.y - 0.268) / 0.125, 0.0, 1.0);
		} else {
			pin = clamp((uv.y - 0.272) / 0.235, 0.0, 1.0);
		}
		float pin_w = pin * pin;
		float wave = (sin(t * OMEGA * 2.0 - uv.y * 38.0 + uv.x * 16.0) * 0.68
			+ sin(t * OMEGA * 3.0 - uv.y * 62.0) * 0.32) * 0.00195;
		uv.x += wave * banner_zone * is_indigo * pin_w;
	}

	vec4 tex = texture(TEXTURE, clamp(uv, vec2(0.001), vec2(0.999)));
	vec3 col = tex.rgb;

	// 2) Subtle 3-mood cohesive ambient tone on stone architecture & floor deck
	vec3 mw = mood_weights / max(mood_weights.x + mood_weights.y + mood_weights.z, 0.0001);
	vec3 day_col = col * vec3(1.04, 1.04, 1.06) + vec3(0.018, 0.020, 0.026);
	// Slightly cozy-deepened dusk matches authentic vanilla STS2 campfire contrast
	vec3 dusk_col = col * vec3(0.84, 0.82, 0.88);
	vec3 night_col = col * vec3(0.60, 0.67, 0.84);
	// Soft cool-blue vertical drop near the right shadowy edge for richer foreground framing
	float right_shadow = smoothstep(0.68, 0.98, UV.x) * 0.14;
	col = day_col * mw.x + dusk_col * mw.y + night_col * mw.z;
	col *= (1.0 - right_shadow * (0.45 * mw.x + 0.85 * mw.y + 1.0 * mw.z));

	// 3) Subtle antique-brass specular shimmer on the two recessed wall-niche armillary spheres
	vec2 da_far = (UV - far_armillary_uv) * vec2(1.0, 0.42);
	vec2 da_near = (UV - near_armillary_uv) * vec2(1.0, 0.42);
	float arm_far = exp(-dot(da_far, da_far) * 2600.0);
	float arm_near = exp(-dot(da_near, da_near) * 1250.0);
	float arm_mask = clamp(arm_far + arm_near, 0.0, 1.0);
	if (arm_mask > 0.02) {
		float brass_luma = smoothstep(0.28, 0.56, dot(tex.rgb, vec3(0.35, 0.45, 0.20)));
		float glint_band = 0.5 + 0.5 * sin(t * OMEGA * 2.0 + UV.x * 110.0 - UV.y * 55.0);
		glint_band = pow(glint_band, 4.0);
		vec3 glint_tint = mix(vec3(0.76, 0.86, 1.0), vec3(1.0, 0.84, 0.48), clamp(1.0 - lights_out * 0.65, 0.0, 1.0));
		col += glint_tint * arm_mask * brass_luma * glint_band * 0.11;
	}

	// 4) Hanging lantern warm oil-flame micro-shimmer (and smooth extinguish on lights_out)
	vec2 d_far = (UV - far_lantern_uv) * vec2(1.0, 0.44);
	vec2 d_near = (UV - near_lantern_uv) * vec2(1.0, 0.44);
	float core_far = exp(-dot(d_far, d_far) * 4200.0);
	float core_near = exp(-dot(d_near, d_near) * 2100.0);
	float halo_far = exp(-dot(d_far, d_far) * 340.0);
	float halo_near = exp(-dot(d_near, d_near) * 190.0);

	if (lights_out < 0.99) {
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

	// 5) Serene Lights-Out settle (cool down painted lantern cores + gentle twilight hush)
	if (lights_out > 0.001) {
		vec3 quiet_tint = mix(vec3(0.76, 0.81, 0.90), vec3(0.66, 0.74, 0.89), mw.y + mw.z);
		vec3 settled = col * quiet_tint;
		float lantern_mask = clamp(halo_far + halo_near, 0.0, 1.0);
		float warmth = clamp((tex.r - tex.b) * 1.5, 0.0, 1.0);
		vec3 cooled_lantern = mix(
			settled,
			vec3(dot(tex.rgb, vec3(0.30, 0.59, 0.11))) * vec3(0.42, 0.50, 0.66),
			warmth * 0.80
		);
		col = mix(col, mix(settled, cooled_lantern, lantern_mask), lights_out);
	}

	COLOR = vec4(clamp(col, vec3(0.0), vec3(1.0)), tex.a);
}
