shader_type canvas_item;
render_mode unshaded;

// Vintage Coastal Train (老式列车 · 海滨路段) dynamic outdoor scrolling ocean backdrop — V2.1 Rare Solo-Wonder Voyage.
// Theme: Sparkling Sunlit-Mist Blue Sea (波光粼粼的尖塔沧海) gliding calmly past the carriage windows
// with deep aerial distance and a strictly-exclusive Single-Slot Rare Voyage Scheduler:
//   - AT MOST ONE Slay the Spire 2 eerie/arcane wonder appears on screen at any instant across ALL 3 depth tiers
//     (mathematically guaranteed even on 21:9 / 32:15 ultrawide — ZERO simultaneous crowding or overlap!)
//   - Between every consecutive wonder lies a calm ~20-31s open-ocean breathing interval of pure sparkling sea
//   - Curated 11-wonder interleaved voyage (~10.7 min full cycle at ScrollSpeed=1.0), each moving at its authentic
//     depth-calibrated speed (~44 px/s Far Horizon, ~63 px/s Mid-Distant, ~89 px/s Outer-Sea):
//       M3 Inverted Obelisk -> H1 Veiled Colossus -> N2 Ancient Stone Hand -> M1 Twin Rift Portals ->
//       H0 Sundered Spire -> N0 Spectral Cairn -> M0 Drowning Beacon -> H2 Abyssal Cathedral ->
//       N1 Hovering Polyhedron -> M2 Spiral Rune Menhirs -> H3 Levitating Monolith Sphere
//   - Brooding Spire marine-indigo -> cerulean -> pearlescent opal-mist sky with faint zenith mirage stars
//   - Subtle trackside coastal viaduct parapet & slender telegraph poles (preserving PoleLoopTravelPeriod = 0.62 / 0.85)
//   - Optional window-mask early-discard (LOD 2.5 padded) so opaque carriage walls/floor cost zero ALU

uniform float time_sec = -1.0;
uniform float travel_offset = 0.0;        // Continuous horizontal distance traveled (controlled by C# ScrollSpeed)
uniform float motion_direction = 1.0;     // +1.0 = scenery passes right-to-left (train heading right), -1.0 = reversed
uniform float sea_horizon_y : hint_range(0.14, 0.36) = 0.224;
uniform float cutoff_y : hint_range(0.42, 0.68) = 0.56;
uniform vec2 sun_pos = vec2(0.30, 0.125);
uniform float pole_spacing = 0.62;        // Horizontal UV period between passing trackside telegraph poles
uniform float pole_opacity : hint_range(0.0, 1.0) = 0.88;
uniform float viaduct_y : hint_range(0.38, 0.56) = 0.455;
uniform float viaduct_strength : hint_range(0.0, 1.0) = 0.85;
uniform float sparkle_intensity : hint_range(0.0, 1.5) = 1.0;
uniform float ruined_vista : hint_range(0.0, 1.0) = 0.0;
uniform float coastal_scenery_strength : hint_range(0.0, 1.5) = 1.0;
uniform float coastal_voyage_offset = 0.0; // Deterministic per-room starting offset in the 179.6-unit 11-wonder voyage

uniform sampler2D coastal_horizon_tex : source_color, hint_default_transparent, repeat_enable, filter_linear_mipmap;
uniform sampler2D coastal_mid_tex     : source_color, hint_default_transparent, repeat_enable, filter_linear_mipmap;
uniform sampler2D coastal_near_tex    : source_color, hint_default_transparent, repeat_enable, filter_linear_mipmap;

uniform sampler2D sky_occluder_mask : hint_default_white, repeat_disable, filter_linear_mipmap;
uniform float has_sky_occluder_mask = 0.0;
uniform vec2 rect_uv_y_range = vec2(0.0, 1.0);
uniform float mobile_mode : hint_range(0.0, 1.0) = 0.0;

// Must match WATERLINE_V in tools/JourneyTrainBuilder/build_coastal_scenery_assets.py
const float STRIP_WATERLINE_V = 0.94;

// Full 11-wonder solo voyage period in travel_offset units (179.6 / 0.28 = 641.4s = 10.69 min at ScrollSpeed=1.0)
const float VOYAGE_TOTAL_TRAVEL = 179.6;

float hash21(vec2 p) {
	p = fract(p * vec2(127.1, 311.7));
	p += dot(p, p + 34.53);
	return fract(p.x * p.y);
}

vec2 hash22(vec2 p) {
	vec3 p3 = fract(vec3(p.xyx) * vec3(0.1031, 0.1030, 0.0973));
	p3 += dot(p3, p3.yzx + 33.33);
	return fract((p3.xx + p3.yz) * p3.zy);
}

float value_noise(vec2 p) {
	vec2 i = floor(p);
	vec2 f = fract(p);
	vec2 u = f * f * f * (f * (f * 6.0 - 15.0) + 10.0);
	float a = hash21(i);
	float b = hash21(i + vec2(1.0, 0.0));
	float c = hash21(i + vec2(0.0, 1.0));
	float d = hash21(i + vec2(1.0, 1.0));
	return mix(mix(a, b, u.x), mix(c, d, u.x), u.y);
}

float fbm3(vec2 p) {
	float v = 0.0;
	float amp = 0.54;
	const mat2 rot = mat2(vec2(0.80, -0.60), vec2(0.60, 0.80));
	for (int i = 0; i < 3; i++) {
		v += amp * value_noise(p);
		p = rot * p * 2.03 + vec2(11.3, 7.1);
		amp *= 0.5;
	}
	return v;
}

// Identify Slay the Spire 2 supernatural emissive accents (spectral emerald/cyan, eldritch amethyst-violet, pale astral light)
void detect_arcane_emissives(vec3 c, out float is_cyan, out float is_violet, out float is_astral) {
	float luma = dot(c, vec3(0.299, 0.587, 0.114));
	float max_c = max(c.r, max(c.g, c.b));
	float min_c = min(c.r, min(c.g, c.b));
	float sat = (max_c - min_c) / max(max_c, 0.001);

	is_cyan = smoothstep(0.14, 0.36, min(c.g, c.b) - c.r * 0.72)
		* smoothstep(0.32, 0.68, luma)
		* smoothstep(0.24, 0.55, sat);

	is_violet = smoothstep(0.12, 0.34, min(c.r * 1.15, c.b) - c.g)
		* smoothstep(0.22, 0.58, c.b)
		* smoothstep(0.28, 0.62, sat);

	is_astral = smoothstep(0.74, 0.92, luma) * (1.0 - smoothstep(0.22, 0.52, sat));
}

// Isolated single-monument upright sampler bounded strictly within [u_center - half_u .. u_center + half_u]
vec4 sample_isolated_upright(
	sampler2D tex,
	float u_sample,
	float u_center,
	float half_u,
	float y_uv,
	float y_top,
	float y_water,
	float lod_bias
) {
	if (y_uv < y_top || y_uv > y_water || abs(u_sample - u_center) > half_u) {
		return vec4(0.0);
	}
	float v_norm = (y_uv - y_top) / max(y_water - y_top, 0.02);
	float v = clamp(v_norm * STRIP_WATERLINE_V, 0.004, STRIP_WATERLINE_V - 0.002);
	float top_fade = smoothstep(0.0, 0.018, v_norm);
	float side_fade = 1.0 - smoothstep(half_u - 0.0025, half_u, abs(u_sample - u_center));
	vec4 s = lod_bias > 0.01
		? textureLod(tex, vec2(u_sample, v), lod_bias)
		: texture(tex, vec2(u_sample, v));
	s.a *= top_fade * side_fade;
	return s;
}

// Composite ONE isolated eerie Slay the Spire 2 monument centered at `center_x` on screen:
//   - Strict horizontal bounds reject 90%+ of ocean pixels immediately (zero neighbor bleed & faster GPU!)
//   - Organic wave-lapped waterline (`y_water_local`)
//   - Live rippled water reflection preserving eerie portal/flame/fissure glows + submerged contact AO
//   - Upright hand-painted monument with pale sunlit left rimlight, deep coastal mist & living supernatural glows
//   - Crisp, delicate 2-tone gouache surf-crest flecks hugging the exact waterline silhouette
vec3 composite_solo_monument(
	vec3 bg_col,
	sampler2D tex,
	vec2 uv,
	float travel,
	float t,
	float center_x,
	float strip_u_center,
	float strip_half_u,
	float u_scale,
	float y_top,
	float y_water,
	float refl_depth,
	float refl_strength,
	float foam_half_h,
	float foam_strength,
	float haze_top,
	float haze_bot,
	float base_mist_dissolve,
	float rim_strength,
	float sun_prox,
	vec2 to_sun_ray
) {
	// Fast horizontal culling — only evaluate pixels inside this single monument's bounding span (plus ripple pad)
	float du = (uv.x - center_x) * u_scale;
	if (abs(du) > strip_half_u + 0.008) {
		return bg_col;
	}
	float u_sample = strip_u_center + du;

	vec3 col = bg_col;

	// Gentle rolling sea wavelet lapping across the waterline
	float lap_wave = sin(u_sample * 48.0 + t * 1.75) * 0.55 + sin(u_sample * 98.0 - t * 2.45 + 1.4) * 0.45;
	float wave_lap_amp = foam_half_h * 0.34;
	float y_water_local = y_water + lap_wave * wave_lap_amp;

	// 1) Vertically-mirrored shimmering water reflection (preserves eerie cyan/violet/silver portal & flame reflections!)
	if (refl_strength > 0.005 && uv.y > y_water_local - wave_lap_amp && uv.y < y_water + refl_depth) {
		float dy_below = uv.y - y_water_local;
		if (dy_below >= 0.0) {
			float refl_t = clamp(dy_below / max(refl_depth, 0.01), 0.0, 1.0);
			float refl_v = STRIP_WATERLINE_V - 0.010 - refl_t * (STRIP_WATERLINE_V * 0.78);
			if (refl_v > 0.015) {
				float ripple_phase = uv.y * 225.0 - t * 2.6 + sin(uv.x * 24.0 + travel * 1.4) * 1.35;
				float ripple_du = sin(ripple_phase) * mix(0.0008, 0.0048, refl_t) * u_scale;
				float r_u = u_sample + ripple_du;
				if (abs(r_u - strip_u_center) <= strip_half_u) {
					vec4 rs = textureLod(tex, vec2(r_u, refl_v), 1.0 + refl_t * 1.35);
					float r_side = 1.0 - smoothstep(strip_half_u - 0.0025, strip_half_u, abs(r_u - strip_u_center));
					rs.a *= r_side;
					if (rs.a > 0.01) {
						float r_cyan, r_violet, r_astral;
						detect_arcane_emissives(rs.rgb, r_cyan, r_violet, r_astral);
						float r_glow = clamp(max(max(r_cyan, r_violet), r_astral * 0.70), 0.0, 1.0);

						vec3 stone_refl = rs.rgb * mix(vec3(0.54, 0.74, 0.90), vec3(0.32, 0.54, 0.76), refl_t);
						vec3 glow_refl = rs.rgb * mix(vec3(0.96, 1.02, 1.08), vec3(0.76, 0.88, 1.04), refl_t);
						vec3 refl_rgb = mix(stone_refl, glow_refl, r_glow * 0.82);

						float contact_ao = exp(-refl_t * 11.5) * (1.0 - r_glow * 0.75);
						refl_rgb *= mix(1.0, 0.68, contact_ao);

						float wave_break = 0.64 + 0.36 * (0.5 + 0.5 * sin(ripple_phase * 1.15 + 0.9));
						float fade = pow(max(1.0 - refl_t, 0.0001), 1.42);
						float r_alpha = rs.a * fade * refl_strength * wave_break * mix(1.0, 1.28, r_glow);
						col = mix(col, refl_rgb, clamp(r_alpha, 0.0, 0.76));
					}
				}
			}
		}
	}

	// 2) Upright hand-painted Slay the Spire 2 eerie monument above `y_water_local`
	if (uv.y >= y_top && uv.y <= y_water_local + 0.0025 && abs(du) <= strip_half_u) {
		vec4 s = sample_isolated_upright(tex, u_sample, strip_u_center, strip_half_u, min(uv.y, y_water), y_top, y_water, 0.0);
		float water_clip = 1.0 - smoothstep(y_water_local - 0.0018, y_water_local + 0.0014, uv.y);
		s.a *= water_clip;
		if (s.a > 0.004) {
			float h_frac = clamp((uv.y - y_top) / max(y_water - y_top, 0.02), 0.0, 1.0);
			vec3 base_rgb = s.rgb;
			float luma = dot(base_rgb, vec3(0.299, 0.587, 0.114));

			float is_cyan, is_violet, is_astral;
			detect_arcane_emissives(base_rgb, is_cyan, is_violet, is_astral);
			float arcane_mask = clamp(max(max(is_cyan, is_violet), is_astral * 0.65), 0.0, 1.0);

			// Subtle cool opal-silver coastal rimlight aligned with high-left pale sun
			if (rim_strength > 0.01) {
				vec2 rim_uv = uv + to_sun_ray * 0.0068;
				float rim_u = strip_u_center + (rim_uv.x - center_x) * u_scale;
				float up_a = sample_isolated_upright(
					tex, rim_u, strip_u_center, strip_half_u, rim_uv.y, y_top, y_water, 0.65
				).a;
				float rim = clamp(s.a - up_a, 0.0, 1.0) * (0.48 + 0.52 * sun_prox) * (1.0 - smoothstep(0.84, 1.0, h_frac));
				base_rgb += vec3(0.76, 0.90, 0.96) * rim * rim_strength * (0.30 + 0.55 * smoothstep(0.14, 0.72, luma));
			}

			// Wet dark-sapphire tide-line darkening along the bottom splash band (sparing glowing fissures!)
			float wet_band = smoothstep(0.87, 1.0, h_frac) * (1.0 - arcane_mask * 0.85);
			base_rgb *= mix(vec3(1.0), vec3(0.58, 0.72, 0.86), wet_band * 0.52);

			// Deep atmospheric coastal mist perspective (creates monumental distance & horizon scale!)
			vec3 air_haze = mix(vec3(0.36, 0.58, 0.73), vec3(0.64, 0.80, 0.86), sun_prox * 0.42 + h_frac * 0.44);
			float haze_t = mix(haze_top, haze_bot, smoothstep(0.06, 1.0, h_frac));
			haze_t = clamp(haze_t + smoothstep(0.72, 1.0, h_frac) * base_mist_dissolve, 0.0, 0.82);
			float eff_haze = haze_t * (1.0 - arcane_mask * 0.62);
			vec3 shaded = mix(base_rgb, air_haze, eff_haze);

			// Subtle living supernatural pulse on emerald/cyan flames, amethyst portals & astral silver ribbons
			if (arcane_mask > 0.01) {
				float pulse = 0.88 + 0.12 * sin(t * 2.1 + u_sample * 11.0);
				shaded += vec3(0.12, 0.34, 0.32) * is_cyan * pulse * (1.0 - haze_t * 0.42);
				shaded += vec3(0.24, 0.08, 0.34) * is_violet * pulse * (1.0 - haze_t * 0.38);
				shaded += vec3(0.14, 0.16, 0.20) * is_astral * (0.94 + 0.06 * pulse) * (1.0 - haze_t * 0.50);
			}

			col = mix(col, shaded, s.a);
		}
	}

	// 3) Crisp, delicate 2-tone painterly gouache surf-crest flecks hugging `y_water_local`
	if (foam_strength > 0.005 && abs(uv.y - y_water_local) < foam_half_h * 1.40 && abs(du) <= strip_half_u) {
		float base_tight = textureLod(tex, vec2(u_sample, STRIP_WATERLINE_V - 0.024), 0.4).a;
		float base_soft  = textureLod(tex, vec2(u_sample, STRIP_WATERLINE_V - 0.038), 1.4).a;
		float side_f = 1.0 - smoothstep(strip_half_u - 0.0025, strip_half_u, abs(du));
		float contact = smoothstep(0.30, 0.80, max(base_tight, base_soft * 0.80)) * side_f;
		if (contact > 0.02) {
			float y_off = uv.y - y_water_local;
			float n1 = value_noise(vec2(u_sample * 96.0 - t * 0.45, y_off * 260.0 + 2.3));
			float n2 = value_noise(vec2(u_sample * 42.0 + t * 0.28 + 5.1, y_off * 140.0));
			float breakup = smoothstep(0.42, 0.74, n1 * 0.58 + n2 * 0.42);

			float seam_d = y_off / max(foam_half_h * 0.32, 0.0007);
			float thin_seam = exp(-(seam_d * seam_d));
			float ripple_off = foam_half_h * (0.64 + 0.20 * sin(u_sample * 38.0 + t * 1.8));
			float ripple_d = (y_off - ripple_off) / max(foam_half_h * 0.20, 0.0006);
			float lower_ripple = exp(-(ripple_d * ripple_d)) * 0.52;

			float foam_core = max(thin_seam * (0.32 + 0.68 * breakup), lower_ripple * breakup) * contact;
			vec3 foam_aqua  = vec3(0.46, 0.76, 0.86);
			vec3 foam_white = vec3(0.84, 0.94, 0.97);
			vec3 foam_col = mix(foam_aqua, foam_white, smoothstep(0.38, 0.82, thin_seam * breakup));
			col = mix(col, foam_col, clamp(foam_core * foam_strength, 0.0, 0.66));
		}
	}

	return col;
}

// Single-Slot Rare Voyage Scheduler:
// Guarantees AT MOST 1 eerie Slay the Spire 2 wonder appears on screen at any time across ALL 3 depth tiers,
// separated by ~20-31s calm open-ocean breathing intervals!
// Each wonder traverses from center_x = 1.08 (off-screen right even on 32:15) to -0.08 (off-screen left)
// at its own authentic distance-calibrated pace before the next wonder enters.
vec3 composite_rare_coastal_wonder(vec3 bg_col, vec2 uv, float travel, float t, float sun_prox, vec2 to_sun_ray) {
	float v = mod(travel + coastal_voyage_offset, VOYAGE_TOTAL_TRAVEL);

	// 11-entry interleaved voyage schedule:
	//   entry_layer: 0 = Far Horizon (active=17.0, gap=3.2, ~44 px/s)
	//                1 = Mid-Distant (active=11.8, gap=3.6, ~63 px/s)
	//                2 = Outer-Sea   (active= 8.4, gap=4.0, ~89 px/s)
	int   layer_id = -1;
	float strip_u_center = 0.0;
	float strip_half_u = 0.0;
	float local_t = 0.0;
	float active_dur = 1.0;

	if (v < 15.4) {
		// [0] M3 · Upside-Down Levitating Obsidian Obelisk (0.0 .. 11.8 active, 11.8 .. 15.4 quiet gap)
		layer_id = 1; strip_u_center = 0.86589; strip_half_u = 0.03011; local_t = v - 0.0;   active_dur = 11.8;
	} else if (v < 35.6) {
		// [1] H1 · Drowned Veiled Colossus (15.4 .. 32.4 active, 32.4 .. 35.6 quiet gap)
		layer_id = 0; strip_u_center = 0.37760; strip_half_u = 0.04069; local_t = v - 15.4;  active_dur = 17.0;
	} else if (v < 48.0) {
		// [2] N2 · Emerging Ancient Stone Hand (35.6 .. 44.0 active, 44.0 .. 48.0 quiet gap)
		layer_id = 2; strip_u_center = 0.83333; strip_half_u = 0.02083; local_t = v - 35.6;  active_dur = 8.4;
	} else if (v < 63.4) {
		// [3] M1 · Twin Sea-Rift Monolith Gates (48.0 .. 59.8 active, 59.8 .. 63.4 quiet gap)
		layer_id = 1; strip_u_center = 0.36458; strip_half_u = 0.03743; local_t = v - 48.0;  active_dur = 11.8;
	} else if (v < 83.6) {
		// [4] H0 · Sundered Levitating Spire (63.4 .. 80.4 active, 80.4 .. 83.6 quiet gap)
		layer_id = 0; strip_u_center = 0.12378; strip_half_u = 0.03906; local_t = v - 63.4;  active_dur = 17.0;
	} else if (v < 96.0) {
		// [5] N0 · Three-Eyed Spectral Flame Cairn (83.6 .. 92.0 active, 92.0 .. 96.0 quiet gap)
		layer_id = 2; strip_u_center = 0.16602; strip_half_u = 0.02035; local_t = v - 83.6;  active_dur = 8.4;
	} else if (v < 111.4) {
		// [6] M0 · Tilted Drowning Hollow-Eye Beacon (96.0 .. 107.8 active, 107.8 .. 111.4 quiet gap)
		layer_id = 1; strip_u_center = 0.11068; strip_half_u = 0.03255; local_t = v - 96.0;  active_dur = 11.8;
	} else if (v < 131.6) {
		// [7] H2 · Abyssal Hollow-Spire Cathedral (111.4 .. 128.4 active, 128.4 .. 131.6 quiet gap)
		layer_id = 0; strip_u_center = 0.62826; strip_half_u = 0.04150; local_t = v - 111.4; active_dur = 17.0;
	} else if (v < 144.0) {
		// [8] N1 · Hovering Fractured Arcane Polyhedron (131.6 .. 140.0 active, 140.0 .. 144.0 quiet gap)
		layer_id = 2; strip_u_center = 0.49976; strip_half_u = 0.02441; local_t = v - 131.6; active_dur = 8.4;
	} else if (v < 159.4) {
		// [9] M2 · Drowned Spiral Rune Menhirs (144.0 .. 155.8 active, 155.8 .. 159.4 quiet gap)
		layer_id = 1; strip_u_center = 0.61523; strip_half_u = 0.03743; local_t = v - 144.0; active_dur = 11.8;
	} else {
		// [10] H3 · Levitating Fractured Monolith Sphere (159.4 .. 176.4 active, 176.4 .. 179.6 quiet gap)
		layer_id = 0; strip_u_center = 0.87565; strip_half_u = 0.04232; local_t = v - 159.4; active_dur = 17.0;
	}

	// Quiet open-ocean interval between wonders -> pure tranquil sparkling sea!
	if (local_t >= active_dur) {
		return bg_col;
	}

	float center_x = 1.08 - (local_t / active_dur) * 1.16;

	if (layer_id == 0) {
		// Layer 0 — FAR HORIZON MEGASTRUCTURE (exact 1:1 isotropic U_SCALE = 0.7287)
		return composite_solo_monument(
			bg_col, coastal_horizon_tex, uv, travel, t,
			center_x, strip_u_center, strip_half_u, 0.7287,
			0.056, sea_horizon_y + 0.004,
			0.042, 0.28,
			0.0028, 0.26,
			0.36, 0.68,
			0.18,
			0.22, sun_prox, to_sun_ray
		);
	} else if (layer_id == 1) {
		// Layer 1 — MID-DISTANT SURREAL LANDMARK (exact 1:1 isotropic U_SCALE = 0.7041)
		return composite_solo_monument(
			bg_col, coastal_mid_tex, uv, travel, t,
			center_x, strip_u_center, strip_half_u, 0.7041,
			0.114, sea_horizon_y + 0.068,
			0.072, 0.46,
			0.0044, 0.48,
			0.18, 0.38,
			0.06,
			0.28, sun_prox, to_sun_ray
		);
	} else {
		// Layer 2 — SPARSE OUTER-SEA SPIRE RELIC (exact 1:1 isotropic U_SCALE = 0.7642)
		return composite_solo_monument(
			bg_col, coastal_near_tex, uv, travel, t,
			center_x, strip_u_center, strip_half_u, 0.7642,
			0.184, sea_horizon_y + 0.124,
			0.060, 0.48,
			0.0048, 0.50,
			0.08, 0.20,
			0.02,
			0.32, sun_prox, to_sun_ray
		);
	}
}

// Mysterious Spire Coastal Sky: deep marine-indigo zenith -> misty cerulean -> luminous opal-mist horizon
// with faint arcane daytime mirage stars and glacially slow 2-tone matte-gouache clouds
vec3 render_coastal_sky(vec2 uv, float h_norm, float travel, float t) {
	vec3 zenith    = vec3(0.065, 0.175, 0.365);
	vec3 upper_mid = vec3(0.145, 0.345, 0.560);
	vec3 lower_mid = vec3(0.320, 0.575, 0.725);
	vec3 horizon   = vec3(0.640, 0.800, 0.860);

	vec3 col = mix(zenith, upper_mid, smoothstep(0.0, 0.44, h_norm));
	col = mix(col, lower_mid, smoothstep(0.36, 0.78, h_norm));
	col = mix(col, horizon, smoothstep(0.70, 1.0, h_norm));

	// Whisper-faint surreal daytime mirage stars high in the deep marine-indigo zenith
	if (h_norm < 0.40) {
		float star_fade = (1.0 - smoothstep(0.06, 0.40, h_norm));
		vec2 sp = vec2(uv.x * 28.0 + travel * 0.008, uv.y * 22.0);
		vec2 sc = floor(sp);
		float pres = hash21(sc + vec2(17.3, 41.9));
		if (pres > 0.80) {
			vec2 rnd = hash22(sc);
			vec2 df = (fract(sp) - 0.5) - (rnd - 0.5) * 0.46;
			float d = length(df);
			float star = (1.0 - smoothstep(0.0, 0.09, d)) * smoothstep(0.80, 0.99, pres);
			float tw = 0.65 + 0.35 * sin(t * mix(1.4, 3.2, rnd.x) + rnd.y * 19.0);
			col += vec3(0.76, 0.90, 1.00) * star * tw * star_fade * 0.42;
		}
	}

	// Soft hazy opal-pearl coastal solar halo high-left (serene eerie glow, zero harsh daylight glare)
	vec2 aspect = vec2(2.1333, 1.0);
	float sdist = length((uv - sun_pos) * aspect);
	col += vec3(0.92, 0.95, 0.86) * exp(-sdist * 4.2) * 0.22;
	col += vec3(0.78, 0.92, 0.98) * exp(-sdist * 1.45) * 0.10;

	// Subtle ghostly translucent astral ring haloing the pale coastal sun (barely whispered Spire magic!)
	float ring_r = abs(sdist - 0.135);
	float ring_norm = ring_r / 0.0045;
	float astral_ring = exp(-(ring_norm * ring_norm)) * 0.085 * smoothstep(0.02, 0.16, h_norm) * (1.0 - smoothstep(0.78, 0.98, h_norm));
	col += vec3(0.76, 0.94, 1.00) * astral_ring;

	float sdisc = (1.0 - smoothstep(0.020, 0.044, sdist));
	col = mix(col, vec3(0.95, 0.97, 0.92), sdisc * 0.72);

	// High wispy sunlit-mist cirrus streamers (glacially slow distant drift!)
	if (h_norm < 0.78) {
		vec2 c1_uv = vec2(uv.x * 5.0 + travel * 0.009 + t * 0.004, h_norm * 3.8 + 0.4);
		float c1 = fbm3(c1_uv + vec2(value_noise(c1_uv * 0.65) * 0.36, 0.0));
		float wisp = smoothstep(0.49, 0.77, c1) * smoothstep(0.04, 0.22, h_norm) * (1.0 - smoothstep(0.55, 0.78, h_norm));
		col = mix(col, vec3(0.80, 0.90, 0.95), wisp * 0.34);
	}

	// Sculpted 2-tone matte-gouache mist-cloud banks drifting slowly across the vast Spire sea
	vec2 c2_uv = vec2(uv.x * 3.5 + travel * 0.020 + t * 0.008 + 3.7, h_norm * 2.5);
	float c2 = fbm3(c2_uv);
	float c_body = smoothstep(0.47, 0.71, c2) * smoothstep(0.18, 0.48, h_norm) * (1.0 - smoothstep(0.82, 1.0, h_norm));
	if (c_body > 0.004) {
		vec2 sun_v = (sun_pos - uv) * aspect;
		float sun_v_len2 = dot(sun_v, sun_v);
		vec2 to_sun = sun_v_len2 > 1e-8 ? sun_v * inversesqrt(sun_v_len2) : vec2(-0.55, -0.52);
		float c2_lit = fbm3(c2_uv + to_sun * vec2(0.11, 0.08));
		float lit_plane = smoothstep(-0.06, 0.09, c2_lit - c2 + 0.036);
		float silver_rim = smoothstep(0.42, 0.68, c2) * exp(-sdist * 1.4) * 0.30;
		vec3 c_shadow = vec3(0.30, 0.48, 0.64);
		vec3 c_bright = vec3(0.82, 0.90, 0.93);
		vec3 c_col = mix(c_shadow, c_bright, lit_plane) + vec3(0.06, 0.07, 0.04) * silver_rim;
		col = mix(col, c_col, c_body * 0.78);
	}

	// Legacy procedural horizon bumps only when painted coastal_scenery_strength is disabled
	if (coastal_scenery_strength < 0.05 && h_norm > 0.70) {
		float island_x = uv.x * 2.65 + travel * 0.04 + 1.9;
		float ridge_base = value_noise(vec2(island_x * 1.5, 2.3)) * 0.62 + value_noise(vec2(island_x * 3.8, 5.1)) * 0.38;
		float island_group = smoothstep(0.36, 0.72, value_noise(vec2(island_x * 0.58, 1.1)));
		float island_h = island_group * max(ridge_base - 0.30, 0.0) * 0.30;
		if (island_h > 0.002) {
			float dist_above_h = 1.0 - h_norm;
			float mask = (1.0 - smoothstep(island_h - 0.008, island_h + 0.010, dist_above_h));
			vec3 island_col = mix(vec3(0.24, 0.44, 0.62), vec3(0.46, 0.66, 0.78), smoothstep(0.70, 1.0, h_norm));
			col = mix(col, island_col, mask * 0.80);
		}
	}

	// Luminous pearlescent maritime horizon mist veil
	col = mix(col, vec3(0.68, 0.83, 0.89), smoothstep(0.84, 1.0, h_norm) * 0.38);
	return clamp(col, vec3(0.0), vec3(0.96));
}

// Sparkling Spire Blue Sea (波光粼粼的尖塔沧海) with deep 2.5D perspective slow-far/calm-near swells & dancing glints
vec3 render_sparkling_ocean(vec2 uv, float sea_t_raw, float travel, float t) {
	float sea_t = clamp(sea_t_raw, 0.0, 1.0);
	float persp = pow(max(sea_t_raw, 0.0001), 0.76);
	float depth_z = max(0.45, mix(9.2, 1.45, persp));
	float row_speed = mix(0.08, 0.76, min(persp, 1.35));

	vec3 far_sea  = vec3(0.14, 0.45, 0.66);
	vec3 mid_sea  = vec3(0.06, 0.28, 0.52);
	vec3 near_sea = vec3(0.03, 0.15, 0.34);
	vec3 col = mix(far_sea, mid_sea, smoothstep(0.0, 0.42, sea_t));
	col = mix(col, near_sea, smoothstep(0.36, 1.0, sea_t));

	float wx = uv.x * (3.6 + depth_z * 1.15) + travel * row_speed * 1.65;
	float wy = depth_z * 3.0 - t * 0.36;

	float swell1 = value_noise(vec2(wx * 1.35, wy * 1.85));
	float swell2 = value_noise(vec2(wx * 2.70 - t * 0.20 + 4.3, wy * 3.40 + 1.9));
	float swell = swell1 * 0.62 + swell2 * 0.38;

	float crest_band = smoothstep(0.46, 0.73, swell);
	float trough_band = 1.0 - smoothstep(0.22, 0.48, swell);
	vec3 trough_col = mix(vec3(0.04, 0.20, 0.42), vec3(0.02, 0.10, 0.25), sea_t);
	vec3 crest_col  = mix(vec3(0.26, 0.64, 0.80), vec3(0.12, 0.44, 0.68), sea_t);
	col = mix(col, trough_col, trough_band * 0.46);
	col = mix(col, crest_col, crest_band * 0.50);

	float dx_sun = (uv.x - sun_pos.x);
	float fan_width = mix(0.17, 0.52, sea_t);
	float sun_path = exp(-(dx_sun * dx_sun) / max(fan_width * fan_width * 0.58, 0.008));

	float path_ripple = sin(wy * 7.6 + wx * 1.8 + sin(wx * 2.4) * 1.3) * 0.5 + 0.5;
	float sheen = sun_path * smoothstep(0.36, 0.82, swell * 0.62 + path_ripple * 0.38);
	col = mix(col, vec3(0.68, 0.89, 0.94), sheen * (0.42 + 0.18 * (1.0 - sea_t)));

	float sp1_y = depth_z * 9.8 - t * 0.44;
	float sp1_row = floor(sp1_y);
	float sp1_shift = hash21(vec2(sp1_row, 11.7)) * 17.3;
	vec2 sp1_uv = vec2(uv.x * (14.0 + depth_z * 2.2) + travel * row_speed * 4.2 + sp1_shift, sp1_y);
	vec2 sp1_id = floor(sp1_uv);
	vec2 sp1_f = fract(sp1_uv) - 0.5;
	vec2 sp1_rnd = hash22(sp1_id + vec2(3.1, 7.9));
	vec2 sp1_d = sp1_f - (sp1_rnd - 0.5) * vec2(0.22, 0.18);
	float sp1_win = (1.0 - smoothstep(0.14, 0.50, abs(sp1_f.x))) * (1.0 - smoothstep(0.18, 0.50, abs(sp1_f.y)));
	float sp1_shape = exp(-abs(sp1_d.x) * 4.4) * exp(-abs(sp1_d.y) * 9.6) * sp1_win;
	float sp1_twinkle = 0.5 + 0.5 * sin(t * mix(2.0, 3.8, sp1_rnd.x) + sp1_rnd.y * 18.0 + sp1_id.x * 1.7);
	float sp1_gate = smoothstep(0.32, 0.78, sp1_rnd.x) * smoothstep(0.28, 0.70, swell);
	float sp1 = sp1_shape * pow(max(sp1_twinkle, 0.0001), 1.75) * sp1_gate * (0.44 + 1.18 * sun_path);

	float sp2_y = depth_z * 16.0 - t * 0.64;
	float sp2_row = floor(sp2_y);
	float sp2_shift = hash21(vec2(sp2_row, 29.3)) * 19.7;
	vec2 sp2_uv = vec2(uv.x * (24.0 + depth_z * 3.2) + travel * row_speed * 6.2 + 7.1 + sp2_shift, sp2_y);
	vec2 sp2_id = floor(sp2_uv);
	vec2 sp2_f = fract(sp2_uv) - 0.5;
	vec2 sp2_rnd = hash22(sp2_id + vec2(19.3, 41.7));
	vec2 sp2_d = sp2_f - (sp2_rnd - 0.5) * vec2(0.22, 0.18);
	float sp2_win = (1.0 - smoothstep(0.14, 0.50, abs(sp2_f.x))) * (1.0 - smoothstep(0.18, 0.50, abs(sp2_f.y)));
	float sp2_bar = exp(-abs(sp2_d.x) * 5.2) * exp(-abs(sp2_d.y) * 11.8);
	float sp2_cross = exp(-abs(sp2_d.x) * 9.5) * exp(-abs(sp2_d.y) * 6.0) * 0.62;
	float sp2_star = exp(-length(sp2_d * vec2(1.1, 2.2)) * 9.2);
	float sp2_twinkle = pow(max(0.5 + 0.5 * sin(t * mix(2.2, 4.6, sp2_rnd.x) + sp2_rnd.y * 25.0), 0.0001), 2.3);
	float sp2_mask = smoothstep(0.54, 0.90, sp2_rnd.x) * smoothstep(0.34, 0.74, swell);
	float sp2 = (sp2_bar * 0.85 + sp2_star * 0.92 + sp2_cross) * sp2_win * sp2_twinkle * sp2_mask * (0.48 + 1.30 * sun_path);

	float horizon_glitter = exp(-sea_t * 11.0) * (0.30 + 0.74 * sun_path)
		* (0.62 + 0.38 * sin(uv.x * 42.0 + travel * 2.2 + t * 1.5));

	vec3 glint_gold = vec3(0.95, 0.96, 0.84);
	vec3 glint_aqua = vec3(0.64, 0.94, 0.98);
	vec3 glint_col = mix(glint_aqua, glint_gold, clamp(sun_path * 0.76 + 0.12, 0.0, 1.0));

	vec3 shoulder = max(vec3(1.0) - col * 0.40, vec3(0.24));
	col += glint_col * shoulder * (sp1 * 0.96 + sp2 * 1.24 + horizon_glitter * 0.44) * sparkle_intensity;

	if (sea_t > 0.22) {
		float foam_n = value_noise(vec2(wx * 2.2 + 2.1, wy * 4.4));
		float foam_streak = smoothstep(0.72, 0.89, foam_n) * smoothstep(0.52, 0.78, swell) * smoothstep(0.22, 0.62, sea_t);
		col = mix(col, vec3(0.62, 0.84, 0.90), foam_streak * 0.28);
	}

	float horiz_mist = exp(-sea_t * 15.0);
	col = mix(col, vec3(0.62, 0.79, 0.86), horiz_mist * 0.60);

	return clamp(col, vec3(0.0), vec3(0.98));
}

// Passing vintage railway trackside elements: telegraph poles, catenary wires & low coastal viaduct parapet
vec3 composite_trackside_motion(vec3 bg_col, vec2 uv, float travel) {
	vec3 col = bg_col;

	if (viaduct_strength > 0.01 && uv.y > viaduct_y - 0.035) {
		float vx = uv.x + travel * 1.05;
		float pillar_phase = fract(vx / 0.145);
		float is_pillar = (1.0 - smoothstep(0.07, 0.11, abs(pillar_phase - 0.5)));
		float coping_top = viaduct_y - is_pillar * 0.011;
		float rail_mask = smoothstep(coping_top - 0.005, coping_top + 0.004, uv.y);

		if (rail_mask > 0.002) {
			float stone_var = value_noise(vec2(vx * 34.0, uv.y * 28.0));
			vec3 wall_dark = vec3(0.11, 0.16, 0.24);
			vec3 wall_top  = vec3(0.25, 0.34, 0.43);
			float top_edge = exp(-abs(uv.y - coping_top) * 95.0);
			vec3 wall_col = mix(wall_dark, wall_top, top_edge * 0.80 + stone_var * 0.14);
			float arch_x = abs(pillar_phase - 0.5) * 2.0;
			float arch_open = smoothstep(0.18, 0.28, arch_x)
				* smoothstep(viaduct_y + 0.012, viaduct_y + 0.022, uv.y)
				* (1.0 - smoothstep(viaduct_y + 0.055, viaduct_y + 0.068, uv.y));
			float solid = rail_mask * (1.0 - arch_open * 0.72) * viaduct_strength;
			col = mix(col, wall_col, solid * 0.90);
		}
	}

	if (pole_opacity > 0.01 && pole_spacing > 0.08) {
		float px_world = uv.x + travel * 0.85;
		float cell = fract(px_world / pole_spacing);
		float dist_pole = abs(cell - 0.5) * pole_spacing;

		float wire_span = fract(px_world / pole_spacing + 0.5);
		float wire_sag = 4.0 * wire_span * (1.0 - wire_span);
		float wire1_y = 0.095 + wire_sag * 0.042;
		float wire2_y = 0.132 + wire_sag * 0.048;
		float w1 = (1.0 - smoothstep(0.0005, 0.0017, abs(uv.y - wire1_y)));
		float w2 = (1.0 - smoothstep(0.0005, 0.0015, abs(uv.y - wire2_y)));
		float wire_alpha = max(w1, w2 * 0.78) * pole_opacity * mix(0.38, 0.30, ruined_vista);
		vec3 wire_col = vec3(0.11, 0.16, 0.25);
		col = mix(col, wire_col, wire_alpha);

		float pole_half_w = mix(0.0030, 0.0046, smoothstep(0.02, 0.48, uv.y));
		float mast = (1.0 - smoothstep(pole_half_w - 0.0005, pole_half_w + 0.0009, dist_pole))
			* smoothstep(0.015, 0.035, uv.y);

		float arm1 = (1.0 - smoothstep(0.016, 0.019, dist_pole)) * (1.0 - smoothstep(0.0015, 0.0032, abs(uv.y - 0.095)));
		float arm2 = (1.0 - smoothstep(0.012, 0.015, dist_pole)) * (1.0 - smoothstep(0.0014, 0.0030, abs(uv.y - 0.132)));
		float brace_y = 0.095 + dist_pole * 1.15;
		float brace = (1.0 - smoothstep(0.0095, 0.012, dist_pole)) * (1.0 - smoothstep(0.0008, 0.0019, abs(uv.y - brace_y)));

		float pole_mask = clamp(max(max(mast, arm1), max(arm2, brace * 0.85)), 0.0, 1.0);
		if (pole_mask > 0.002) {
			float signed_d = (cell - 0.5) * pole_spacing;
			float sun_rim = (1.0 - smoothstep(-pole_half_w, 0.001, signed_d)) * 0.46;
			vec3 pole_base = vec3(0.10, 0.14, 0.21);
			vec3 pole_lit  = vec3(0.30, 0.40, 0.50);
			vec3 pole_col  = mix(pole_base, pole_lit, sun_rim);
			float alpha = pole_mask * pole_opacity * mix(0.60, 0.46, ruined_vista);
			col = mix(col, pole_col, alpha);
		}
	}

	return col;
}

void fragment() {
	vec2 uv = vec2(UV.x, mix(rect_uv_y_range.x, rect_uv_y_range.y, UV.y));
	if (uv.y > cutoff_y) {
		discard;
	}

	if (has_sky_occluder_mask > 0.5) {
		if (textureLod(sky_occluder_mask, uv, 2.5).r < 0.002) {
			discard;
		}
	}

	float t = (time_sec >= 0.0 ? time_sec : TIME);
	float travel = travel_offset * motion_direction;
	vec2 aspect = vec2(2.1333, 1.0);
	float sdist = length((uv - sun_pos) * aspect);
	float sun_prox = exp(-sdist * 1.18);
	vec2 sv = (sun_pos - uv) * vec2(1.0, 1.35);
	float sv_len2 = dot(sv, sv);
	vec2 sun_dir = sv_len2 > 1e-8 ? sv * inversesqrt(sv_len2) : vec2(-0.55, -0.52);
	vec2 to_sun_ray = normalize(mix(vec2(-0.55, -0.52), sun_dir, 0.30));

	// 1) Base eerie Spire coastal sky & sparkling 2.5D blue sea
	vec3 col;
	if (uv.y <= sea_horizon_y) {
		float h_norm = clamp(uv.y / max(sea_horizon_y, 0.01), 0.0, 1.0);
		col = render_coastal_sky(uv, h_norm, travel, t);
	} else {
		float sea_t_raw = max(0.0, uv.y - sea_horizon_y) / max(0.50 - sea_horizon_y, 0.05);
		col = render_sparkling_ocean(uv, sea_t_raw, travel, t);
	}

	// 2) Single-Slot Rare Voyage Scheduler: strictly AT MOST ONE Slay the Spire 2 wonder on screen at once,
	//    separated by calm ~20-31s pure sparkling-ocean intervals!
	if (coastal_scenery_strength > 0.01) {
		vec3 with_scenery = composite_rare_coastal_wonder(col, uv, travel, t, sun_prox, to_sun_ray);
		col = mix(col, with_scenery, clamp(coastal_scenery_strength, 0.0, 1.0));
	}

	// 3) Passing trackside coastal viaduct parapet & slender telegraph poles
	col = composite_trackside_motion(col, uv, travel);

	float top_shade = smoothstep(0.0, 0.06, uv.y);
	col *= mix(0.88, 1.0, top_shade);

	COLOR = vec4(clamp(col, vec3(0.0), vec3(1.0)), 1.0);
}
