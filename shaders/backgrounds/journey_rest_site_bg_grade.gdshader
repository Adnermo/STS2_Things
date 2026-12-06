shader_type canvas_item;
render_mode unshaded;

// Coastal Open-Air Railway Station base plate shader:
// 1) Localized subtle coastal wind sway strictly inside the wild sea-grass tufts behind the open railing.
// 2) Live subtle amber micro-flicker inside the two painted hanging railway lanterns when lit.
// 3) Serene moonlit indigo twilight grade + gentle lantern dimming when campfire extinguishes (lights_out = 1.0).

uniform float time_sec = -1.0;
uniform float lights_out : hint_range(0.0, 1.0) = 0.0;

// Normalized UV centers of the far & near painted hanging lanterns inside the 2048x960 plate
uniform vec2 far_lantern_uv = vec2(0.661, 0.324);
uniform vec2 near_lantern_uv = vec2(0.812, 0.427);

const float OMEGA = 1.5707963268; // TAU / 4.0s -> exact seamless 4-second loop

float soft_ellipse(vec2 uv, vec2 center, vec2 radii) {
	vec2 d = (uv - center) / radii;
	return 1.0 - smoothstep(0.32, 1.0, dot(d, d));
}

void fragment() {
	float t = (time_sec >= 0.0 ? time_sec : TIME);
	vec2 uv = UV;

	// 1) Ultra-subtle coastal breeze rustle strictly on the dark wild sea-grass tufts behind the iron railing
	float g1 = soft_ellipse(uv, vec2(0.706, 0.408), vec2(0.020, 0.032));
	float g2 = soft_ellipse(uv, vec2(0.766, 0.430), vec2(0.022, 0.048));
	float g3 = soft_ellipse(uv, vec2(0.870, 0.495), vec2(0.022, 0.065));
	float grass_zone = clamp(g1 + g2 + g3, 0.0, 1.0);
	if (grass_zone > 0.01) {
		vec3 probe = texture(TEXTURE, uv).rgb;
		float probe_luma = dot(probe, vec3(0.299, 0.587, 0.114));
		// Restrict strictly to dark foliage silhouettes (never move lit stone plinths or railings!)
		float is_foliage = 1.0 - smoothstep(0.09, 0.18, probe_luma);
		float rustle = (sin(t * OMEGA * 2.0 + uv.y * 44.0 + uv.x * 24.0) * 0.65
			+ sin(t * OMEGA * 3.0 - uv.y * 68.0) * 0.35) * 0.00125;
		uv.x += rustle * grass_zone * is_foliage;
	}

	// 1b) Ultra-subtle coastal wind catenary sway strictly on the overhead dark telegraph wires between poles
	float wire_span1 = smoothstep(0.558, 0.585, uv.x) * (1.0 - smoothstep(0.620, 0.662, uv.x))
		* smoothstep(0.015, 0.055, uv.y) * (1.0 - smoothstep(0.145, 0.205, uv.y));
	if (wire_span1 > 0.01) {
		vec3 wprobe = texture(TEXTURE, uv).rgb;
		float wluma = dot(wprobe, vec3(0.299, 0.587, 0.114));
		float is_wire = 1.0 - smoothstep(0.11, 0.20, wluma);
		float cat_sway = (sin(t * OMEGA + uv.x * 22.0) * 0.72 + sin(t * OMEGA * 2.0) * 0.28) * 0.00115;
		uv.y += cat_sway * wire_span1 * is_wire;
	}

	vec4 tex = texture(TEXTURE, clamp(uv, vec2(0.001), vec2(0.999)));
	vec3 col = tex.rgb;

	vec2 d_far = (UV - far_lantern_uv) * vec2(1.0, 0.55);
	vec2 d_near = (UV - near_lantern_uv) * vec2(1.0, 0.55);
	float core_far = exp(-dot(d_far, d_far) * 2600.0);
	float core_near = exp(-dot(d_near, d_near) * 1800.0);
	float halo_far = exp(-dot(d_far, d_far) * 260.0);
	float halo_near = exp(-dot(d_near, d_near) * 155.0);

	// 2) Living warm candle/oil-flame micro-shimmer on the two painted canopy lanterns when lit
	if (lights_out < 0.99) {
		float flick_far = 0.06 * sin(t * OMEGA * 2.0 + 0.8) + 0.04 * sin(t * OMEGA * 4.0 + 2.1);
		float flick_near = 0.06 * sin(t * OMEGA * 2.0 + 2.4) + 0.04 * sin(t * OMEGA * 4.0 + 0.3);
		float warmth = clamp((col.r - col.b) * 1.5, 0.0, 1.0);
		vec3 live_shimmer = vec3(1.0, 0.70, 0.28) * (
			(core_far * 0.28 + halo_far * 0.09) * flick_far +
			(core_near * 0.30 + halo_near * 0.10) * flick_near
		) * (0.45 + 0.55 * warmth) * (1.0 - lights_out);
		col = clamp(col + live_shimmer, vec3(0.0), vec3(1.0));
	}

	// 3) Calm moonlit indigo-slate twilight settle when campfire extinguishes
	if (lights_out > 0.001) {
		vec3 moonlit = col * vec3(0.68, 0.77, 0.91);
		float lantern_mask = clamp(halo_far + halo_near, 0.0, 1.0);
		float warmth = clamp((col.r - col.b) * 1.4, 0.0, 1.0);
		vec3 cooled_lantern = mix(
			moonlit,
			vec3(dot(col, vec3(0.30, 0.59, 0.11))) * vec3(0.45, 0.55, 0.72),
			warmth * 0.78
		);
		vec3 dimmed = mix(moonlit, cooled_lantern, lantern_mask);
		col = mix(col, dimmed, lights_out);
	}

	COLOR = vec4(col, tex.a);
}
