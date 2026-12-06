shader_type canvas_item;
render_mode unshaded;

// Living idle animation + physically grounded directional campfire / lantern / moonlight lighting
// for bespoke Act 3 Journey coastal waiting-station rest-site characters.
// Feet / bench contact / throne base (UV.y near 1.0) stay locked to the ground plane while
// exact 4.0s harmonic breathing and coastal breeze softly animate torso, cloak, and scarf.

uniform float time_sec = -1.0;
uniform float phase_offset = 0.0;
uniform float breath_amp : hint_range(0.0, 0.025) = 0.0045;
uniform float breath_speed : hint_range(0.2, 6.2832) = 1.5707963;
uniform float breeze_amp : hint_range(0.0, 0.025) = 0.0042;
uniform float breeze_speed : hint_range(0.2, 6.2832) = 1.5707963;
uniform float anchor_bottom_y : hint_range(0.5, 1.0) = 0.92;
uniform float light_active : hint_range(0.0, 1.0) = 1.0;

// Dedicated multi-harmonic cloth-wave physics for Defect's billowing teal cape (0.0 for all other actors).
// Defaults match the Coastal Station Defect sprite verbatim so existing scenes stay 100% unchanged.
uniform float cape_wind_strength : hint_range(0.0, 2.0) = 0.0;
uniform float cape_start_u : hint_range(0.0, 0.9) = 0.47;
uniform float cape_body_u0 : hint_range(0.0, 1.0) = 0.535;
uniform float cape_body_u1 : hint_range(0.0, 1.0) = 0.578;
uniform float cape_cowl_v0 : hint_range(0.0, 1.0) = 0.462;
uniform float cape_cowl_v1 : hint_range(0.0, 1.0) = 0.390;
uniform vec3 cape_spine_abc = vec3(0.35, 0.40, -0.08);

// Directional catchlight rim (e.g. (-1.0, 0.25) = campfire from lower-left, (1.0, -0.35) = wall lantern from upper-right)
uniform vec2 rim_dir = vec2(-1.0, 0.25);
uniform vec4 rim_tint : source_color = vec4(1.0, 0.66, 0.30, 1.0);
uniform float rim_strength : hint_range(0.0, 0.8) = 0.22;

// Broad soft directional warm firelight / lantern bounce wash on the light-facing side of the silhouette
uniform vec4 bounce_tint : source_color = vec4(1.0, 0.58, 0.22, 1.0);
uniform float bounce_strength : hint_range(0.0, 0.45) = 0.11;

// Optional calm 4.0s harmonic self-luminous breathing pulse for Defect's Cracked Core glass sphere (0.0 for others)
uniform float core_glow_strength : hint_range(0.0, 0.8) = 0.0;
uniform vec4 core_uv_ellipse = vec4(0.351, 0.433, 0.139, 0.092);

const float OMEGA = 1.5707963268; // TAU / 4.0s -> exact seamless 4-second loop

varying vec4 v_modulate;

void vertex() {
	v_modulate = COLOR;
}

void fragment() {
	float t = (time_sec >= 0.0 ? time_sec : TIME) + phase_offset;

	// Height weight: 0 at feet/base (locked solidly to ground), rising smoothly toward head/cloak
	float h = clamp((anchor_bottom_y - UV.y) / max(anchor_bottom_y, 0.1), 0.0, 1.0);
	float h_smooth = h * h * (3.0 - 2.0 * h);

	// Exact harmonic periods so 4.0s looping GIF capture has zero pop
	float breath = sin(t * breath_speed) * breath_amp * h_smooth;
	float breeze = (sin(t * breeze_speed + UV.y * 5.0) * 0.66 + sin(t * breeze_speed * 2.0 - UV.y * 8.2) * 0.34)
		* breeze_amp * h_smooth;

	vec2 uv = UV + vec2(breeze, breath);
	float cape_flex = 0.0;
	float cape_fold_wave = 0.0;

	// Refined 2D cloth-wave simulation for Defect's free-flying teal cape (u >= 0.47),
	// keeping his rigid bronze head, torso, arms, and seated legs 100% solid while
	// traveling coastal breeze waves, out-of-phase tattered ribbon tips, arc-length
	// pullback, and dynamic fold shading roll smoothly from shoulder to frayed tail tips.
	if (cape_wind_strength > 0.001) {
		float span_u = max(0.985 - cape_start_u, 0.08);
		float s = clamp((UV.x - cape_start_u) / span_u, 0.0, 1.0);
		float v_spine = cape_spine_abc.x + cape_spine_abc.y * s + cape_spine_abc.z * s * s;

		// Rigid bronze back, arm & rear boot stay excluded cleanly so only free-flying teal cloth ripples
		float free_tail = smoothstep(cape_body_u0, cape_body_u1, UV.x);
		float cowl_lo = min(cape_cowl_v0, cape_cowl_v1);
		float cowl_hi = max(max(cape_cowl_v0, cape_cowl_v1), cowl_lo + 1e-5);
		float cowl_t = smoothstep(cowl_lo, cowl_hi, UV.y);
		float upper_cowl = ((cape_cowl_v0 > cape_cowl_v1) ? (1.0 - cowl_t) : cowl_t)
			* smoothstep(cape_start_u - 0.005, cape_start_u + 0.075, UV.x);
		float not_body = clamp(free_tail + upper_cowl, 0.0, 1.0);

		cape_flex = pow(s, 1.48) * not_body * cape_wind_strength;
		float tip_flex = pow(s, 2.25) * not_body * cape_wind_strength;
		float cross_v = clamp((UV.y - v_spine) * 6.5, -1.5, 1.5);

		// Slow 4.0s coastal wind-gust lift modulating wave energy smoothly
		float gust_lift = sin(t * OMEGA - s * 2.3);
		float gust_energy = 0.78 + 0.22 * gust_lift;

		// Traveling waves propagating left-to-right (shoulder -> frayed tail tips)
		float swell_phase = s * 6.8 - t * OMEGA * 2.0;
		float flutter_phase = s * 13.5 - t * OMEGA * 3.0 + cross_v * 1.45;
		float whip_phase = s * 20.0 - t * OMEGA * 4.0 - cross_v * 2.25;

		float w1 = sin(swell_phase);
		float w2 = sin(flutter_phase);
		float w3 = sin(whip_phase);

		// World-space cloth displacement (positive Y = downward)
		float dy_world = (w1 * 0.046 * gust_energy - gust_lift * 0.018) * cape_flex
			+ (w2 * 0.019 + w3 * 0.008) * tip_flex;

		// Arc-length conservation: cape contracts slightly inward (-X) as waves crest -> zero right-border clipping
		float contract = (0.007 + 0.011 * (0.5 + 0.5 * cos(swell_phase * 2.0))
			+ 0.005 * (0.5 - 0.5 * gust_lift)) * cape_flex;

		// Inverse-map into rest texture coordinates
		uv.x += contract;
		uv.y -= dy_world;

		// Traveling surface-normal slope for dynamic cloth-fold highlights & crease shadows
		cape_fold_wave = (-w1 * 0.42 + cos(swell_phase) * 0.58) * 0.70 + cos(flutter_phase) * 0.30;
	}

	if (uv.x < 0.0 || uv.x > 1.0 || uv.y < 0.0 || uv.y > 1.0) {
		discard;
	}

	vec4 tex = texture(TEXTURE, uv);
	if (tex.a <= 0.004) {
		discard;
	}

	vec3 col = tex.rgb;

	// Dynamic painterly cloth-fold sheen & crease shading traveling along Defect's rippling teal cape
	if (cape_flex > 0.02) {
		float is_teal_cloth = smoothstep(0.01, 0.12, col.b - col.r * 0.82) * smoothstep(0.05, 0.34, cape_flex);
		vec3 crest_tint = mix(vec3(0.74, 0.92, 1.0), vec3(1.0, 0.88, 0.72), light_active * 0.32);
		col = col * (1.0 + cape_fold_wave * 0.13 * is_teal_cloth)
			+ crest_tint * max(cape_fold_wave, 0.0) * 0.048 * is_teal_cloth;
	}
	vec2 light_n = normalize(rim_dir + vec2(0.0001, 0.0));

	if (light_active > 0.01) {
		float flicker = 0.86 + 0.10 * sin(t * 3.1415927 + phase_offset) + 0.04 * sin(t * 6.2831853 + UV.y * 3.0);

		// 1) Crisp silhouette catchlight along the exact fire/lantern-facing contour
		if (rim_strength > 0.001) {
			vec2 step_px = TEXTURE_PIXEL_SIZE * 3.0;
			float a_near = texture(TEXTURE, clamp(uv + light_n * step_px, vec2(0.0), vec2(1.0))).a;
			float a_far = texture(TEXTURE, clamp(uv + light_n * step_px * 2.1, vec2(0.0), vec2(1.0))).a;
			float edge_rim = clamp(tex.a - (a_near * 0.62 + a_far * 0.38), 0.0, 1.0);
			col += rim_tint.rgb * edge_rim * rim_strength * light_active * flicker;
		}

		// 2) Subtle broad directional warm fire/lantern bounce across the light-facing half of the actor
		if (bounce_strength > 0.001) {
			vec2 centered = (uv - vec2(0.5)) * 2.0;
			float facing = smoothstep(-0.35, 0.85, dot(centered, light_n));
			float luma = dot(col, vec3(0.299, 0.587, 0.114));
			col += bounce_tint.rgb * facing * bounce_strength * light_active * flicker * (0.55 + 0.45 * luma);
		}
	}

	// Subtle self-luminous 4.0s harmonic breathing glow strictly inside Defect's translucent cyan Cracked Core
	float core_emissive = 0.0;
	if (core_glow_strength > 0.001) {
		vec2 c_delta = (uv - core_uv_ellipse.xy) / max(core_uv_ellipse.zw, vec2(0.01));
		float c_mask = 1.0 - smoothstep(0.68, 1.08, length(c_delta));
		float cyan_chroma = smoothstep(0.06, 0.30, (tex.g * 0.52 + tex.b * 0.66) - tex.r * 0.90);
		float cyan_luma = smoothstep(0.28, 0.72, max(tex.g, tex.b));
		float hot_core = smoothstep(0.68, 0.95, (tex.r + tex.g + tex.b) * 0.3333) * smoothstep(0.0, 0.16, tex.b - tex.r + 0.05);
		core_emissive = c_mask * clamp(cyan_chroma * cyan_luma + hot_core * 0.85, 0.0, 1.0);
		float core_pulse = 0.5 + 0.5 * sin(t * OMEGA);
		col += vec3(0.24, 0.82, 1.0) * core_emissive * core_glow_strength * (0.28 + 0.72 * core_pulse);
	}

	// Calm moonlit coastal twilight dimming when campfire & station warmth extinguish (Cracked Core stays softly self-lit!)
	vec3 dimmed = col * vec3(0.66, 0.74, 0.87);
	float keep_lit = clamp(light_active + core_emissive * 0.82, 0.0, 1.0);
	col = mix(dimmed, col, keep_lit);

	COLOR = vec4(col, tex.a) * v_modulate;
}
