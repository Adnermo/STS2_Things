shader_type canvas_item;
render_mode unshaded;

// Act 3 Journey Corridor Merchant Room ("Horizontal Open-Air Sky-Bridge Curio Pavilion")
// Living 3-mood sky (Daylight / Dusk / StarryNight) + 7-bank back-to-front matte-gouache cumulus cloud sea!
// Strictly masked by sky_mask_tex (R=open sky, G=rolling cloud sea) so the horizontal weathered stone
// parapet, bridge deck, shattered observatory dome stonework, canopy awning, all 4 wrought-iron poles,
// and hanging brass lanterns remain 100% static & crisp while clouds glide smoothly straight behind the pavilion!
// Reuses seamless Corridor `cloud_billow_tile.png` with pure continuous toroidal scrolling (zero popping!).
// NOTE: Strictly zero early `return;` inside fragment() (Godot 4.5.1 safe); uses `varying vec4 v_modulate`.

uniform sampler2D sky_mask_tex : filter_linear, repeat_disable;
uniform sampler2D cloud_tile_tex : hint_default_black, filter_linear_mipmap, repeat_enable;
uniform float time_sec = 0.0;
// (daylight, dusk, starry_night) — sum normalized inside fragment
uniform vec3 mood_weights = vec3(0.0, 1.0, 0.0);

const float TAU_F = 6.2831853072;
const float OMEGA_BREATH = 0.5235987756; // TAU / 12.0s serene atmospheric breath
const float OMEGA_STAR   = 0.7853981634; // TAU / 8.0s  gentle star twinkle

// 7 back-to-front parallax cumulus cloud banks calibrated for raised horizon & parapet (UV.y ~ 0.347 .. 0.578)
const float BANK_Y_BASE[7] = { 0.352, 0.382, 0.415, 0.452, 0.492, 0.534, 0.578 };
const float BANK_AMP[7]    = { 0.032, 0.044, 0.056, 0.068, 0.080, 0.092, 0.104 };
const float BANK_SX[7]     = { 2.45,  2.06,  1.72,  1.42,  1.16,  0.96,  0.80 };
const float BANK_VEL[7]    = { 0.0044, 0.0058, 0.0072, 0.0088, 0.0104, 0.0120, 0.0136 };
const float BANK_RSEED[7]  = { 0.13,  0.41,  0.67,  0.91,  0.27,  0.55,  0.81 };
const float BANK_THICK[7]  = { 0.068, 0.088, 0.112, 0.138, 0.168, 0.200, 0.232 };
const float BANK_FEATH[7]  = { 0.010, 0.0072, 0.0056, 0.0048, 0.0042, 0.0040, 0.0040 };

varying vec4 v_modulate;

void vertex() {
	v_modulate = COLOR;
}

float hash21(vec2 p) {
	p = fract(p * vec2(127.1, 311.7));
	p += dot(p, p + 34.345);
	return fract(p.x * p.y);
}

float gouache_step(float x, float levels, float softness) {
	float s = x * levels;
	float f = floor(s);
	float fr = fract(s);
	return (f + smoothstep(0.5 - softness, 0.5 + softness, fr)) / levels;
}

float bird_silhouette(vec2 uv, vec2 center, float sz, float flap_phase) {
	vec2 d = (uv - center) / vec2(sz * 0.52, sz);
	float res = 0.0;
	if (abs(d.x) <= 1.35 && abs(d.y) <= 0.95) {
		float wing_x = abs(d.x);
		float flap = sin(flap_phase) * 0.32;
		float curve = -pow(max(wing_x, 1e-4), 1.25) * (0.28 + flap) + sin(wing_x * 3.14159) * (0.22 + flap * 0.65);
		float dist = abs(d.y - curve);
		float thickness = mix(0.11, 0.025, clamp(wing_x / 1.15, 0.0, 1.0));
		res = (1.0 - smoothstep(thickness * 0.25, thickness, dist)) * (1.0 - smoothstep(0.85, 1.22, wing_x));
	}
	return res;
}

void fragment() {
	float t = time_sec;
	vec2 p_uv = UV;
	vec3 mask = texture(sky_mask_tex, p_uv).rgb;
	float m_sky = mask.r;
	float m_cloud = mask.g;

	vec3 out_rgb = vec3(0.0);
	float out_a = 0.0;

	if (m_sky >= 0.004 || m_cloud >= 0.004) {
		vec3 mw = mood_weights / max(mood_weights.x + mood_weights.y + mood_weights.z, 0.0001);
		vec3 base = texture(TEXTURE, p_uv).rgb;
		float base_luma = dot(base, vec3(0.299, 0.587, 0.114));

		// Preserve distant hazy horizon ruin silhouettes (center-left ruined citadel & distant arches)
		float h_t = clamp(p_uv.y / 0.348, 0.0, 1.0);
		float ruin_occ = (1.0 - smoothstep(0.26, 0.48, base_luma)) * smoothstep(0.45, 0.88, h_t);

		vec3 sky_col = base;
		vec3 cloud_col = base;

		// =====================================================================
		// 1) OPEN SKY (R channel): 3-mood sky + drifting cirrus veil + stars/moon + distant birds
		// =====================================================================
		if (m_sky > 0.004) {
			float horiz = smoothstep(0.32, 0.98, h_t);
			float detail = clamp((base_luma - 0.16) / 0.56, 0.0, 1.0);

			float sky_w1 = texture(cloud_tile_tex, vec2(p_uv.x * 2.1 - t * 0.0052, p_uv.y * 3.6)).b;
			float sky_w2 = texture(cloud_tile_tex, vec2(p_uv.x * 3.4 + 0.31 - t * 0.0078, p_uv.y * 5.2 + 0.17)).b;
			float cirrus = smoothstep(0.38, 0.80, sky_w1 * 0.65 + sky_w2 * 0.35);
			float cirrus_step = mix(cirrus, gouache_step(cirrus, 2.0, 0.24), 0.42);
			float cirrus_mask = smoothstep(0.04, 0.20, h_t) * (1.0 - smoothstep(0.58, 0.98, h_t)) * (1.0 - ruin_occ * 0.85);
			float wisp_band = cirrus_step * cirrus_mask;

			float ht_safe = max(h_t, 1e-4);
			float horiz_safe = max(horiz, 1e-4);

			// Daylight: crisp azure-cerulean zenith -> warm golden-ivory sunlit horizon
			vec3 day_grad = mix(vec3(0.27, 0.50, 0.78), vec3(0.84, 0.86, 0.84), pow(ht_safe, 1.25));
			day_grad = mix(day_grad, vec3(0.99, 0.90, 0.72), (horiz * horiz) * 0.72);
			vec3 day_sky = mix(day_grad * (0.88 + 0.20 * detail), vec3(0.52, 0.60, 0.72), ruin_occ * 0.58);
			day_sky = mix(day_sky, vec3(0.99, 0.96, 0.90), wisp_band * 0.30);

			// Dusk: painterly twilight indigo -> glowing rose-apricot horizon
			vec3 dusk_sky = base * vec3(0.92, 0.88, 0.94);
			dusk_sky += vec3(0.16, 0.082, 0.046) * pow(horiz_safe, 2.1) * (0.88 + 0.12 * sin(t * OMEGA_BREATH));
			vec3 dusk_cirrus = mix(vec3(0.45, 0.35, 0.52), vec3(0.90, 0.62, 0.50), smoothstep(0.28, 0.84, h_t));
			dusk_sky = mix(dusk_sky, dusk_cirrus, wisp_band * 0.28);

			// StarryNight: deep midnight sapphire zenith -> muted violet-silver horizon
			vec3 night_grad = mix(vec3(0.042, 0.072, 0.162), vec3(0.16, 0.21, 0.36), pow(ht_safe, 1.45));
			vec3 night_sky = mix(night_grad * (0.76 + 0.36 * detail), vec3(0.11, 0.14, 0.24), ruin_occ * 0.58);
			night_sky = mix(night_sky, vec3(0.24, 0.31, 0.49), wisp_band * 0.22);

			// Twinkling starfield strictly in upper open sky
			float star_weight = mw.z * 1.0 + mw.y * 0.20;
			if (star_weight > 0.02 && p_uv.y < 0.31) {
				vec2 grid = vec2(180.0, 74.0);
				vec2 cell = floor(p_uv * grid);
				vec2 fuv = fract(p_uv * grid) - 0.5;
				float rnd = hash21(cell);
				if (rnd > 0.946) {
					vec2 jitter = vec2(hash21(cell + 17.3), hash21(cell + 41.9)) - 0.5;
					float d_star = length(fuv - jitter * 0.58);
					float freq = (hash21(cell + 7.1) > 0.5) ? 1.0 : 1.5;
					float ph = hash21(cell + 91.2) * TAU_F;
					float tw = 0.52 + 0.48 * sin(t * OMEGA_STAR * freq + ph);
					float sz_s = mix(0.09, 0.18, hash21(cell + 3.7));
					float star = (1.0 - smoothstep(0.01, sz_s, d_star)) * tw * (1.0 - smoothstep(0.05, 0.31, p_uv.y))
						* (1.0 - ruin_occ) * (1.0 - wisp_band * 0.45);
					vec3 s_tint = mix(vec3(0.80, 0.90, 1.0), vec3(1.0, 0.94, 0.80), hash21(cell + 55.0));
					night_sky += s_tint * star * 0.94;
					dusk_sky += s_tint * star * 0.28;
				}
			}

			// Serene crescent moon in StarryNight (centered cleanly in the open sky valley at x=0.457, y=0.136)
			if (mw.z > 0.01) {
				vec2 d_moon = (p_uv - vec2(0.457, 0.136)) * vec2(2.133, 1.0);
				float m_dist = length(d_moon);
				float halo_fade = 1.0 - smoothstep(0.16, 0.38, p_uv.y);
				float moon_halo = (exp(-m_dist * m_dist * 46.0) * 0.30 + exp(-m_dist * m_dist * 12.0) * 0.11) * halo_fade;
				float moon_disc = 1.0 - smoothstep(0.022, 0.027, m_dist);
				float moon_cut = 1.0 - smoothstep(0.018, 0.023, length(d_moon - vec2(0.010, -0.005)));
				float crescent = clamp(moon_disc - moon_cut, 0.0, 1.0);
				night_sky += vec3(0.76, 0.86, 1.0) * moon_halo + vec3(0.96, 0.98, 1.0) * crescent * 0.90;
			}

			sky_col = day_sky * mw.x + dusk_sky * mw.y + night_sky * mw.z;

			// Lazy soaring distant birds across open central sky valley
			float bird_vis = (mw.x * 0.68 + mw.y * 0.52 + mw.z * 0.08) * (1.0 - ruin_occ) * (1.0 - smoothstep(0.18, 0.32, p_uv.y));
			if (bird_vis > 0.02) {
				float b_sum = 0.0;
				vec2 b1 = vec2(0.440 + 0.016 * sin(t * OMEGA_BREATH), 0.172 + 0.004 * cos(t * OMEGA_BREATH));
				vec2 b2 = vec2(0.460 + 0.014 * sin(t * OMEGA_BREATH + 0.9), 0.188 + 0.004 * cos(t * OMEGA_BREATH + 1.1));
				vec2 b3 = vec2(0.486 + 0.012 * cos(t * OMEGA_BREATH + 0.4), 0.152 + 0.003 * sin(t * OMEGA_BREATH * 2.0));
				b_sum += bird_silhouette(p_uv, b1, 0.0066, t * 2.6);
				b_sum += bird_silhouette(p_uv, b2, 0.0052, t * 2.4 + 1.7);
				b_sum += bird_silhouette(p_uv, b3, 0.0042, t * 3.1 + 0.5);
				vec3 bird_col = mix(vec3(0.24, 0.22, 0.34), vec3(0.18, 0.28, 0.44), mw.x);
				sky_col = mix(sky_col, bird_col, clamp(b_sum, 0.0, 1.0) * bird_vis);
			}
		}

		// =====================================================================
		// 2) LIVING 7-BANK BACK-TO-FRONT MATTE-GOUACHE CUMULUS SEA (G channel)
		// =====================================================================
		if (m_cloud > 0.004) {
			vec3 hor_col = vec3(0.98, 0.91, 0.78) * mw.x
				+ vec3(0.84, 0.64, 0.56) * mw.y
				+ vec3(0.18, 0.23, 0.38) * mw.z;
			vec3 rim_far = vec3(1.00, 0.96, 0.89) * mw.x
				+ vec3(0.92, 0.68, 0.56) * mw.y
				+ vec3(0.30, 0.37, 0.54) * mw.z;
			vec3 rim_near = vec3(0.95, 0.96, 0.98) * mw.x
				+ vec3(0.62, 0.54, 0.66) * mw.y
				+ vec3(0.31, 0.39, 0.57) * mw.z;
			vec3 mid_far = vec3(0.86, 0.88, 0.92) * mw.x
				+ vec3(0.58, 0.50, 0.62) * mw.y
				+ vec3(0.19, 0.24, 0.39) * mw.z;
			vec3 mid_near = vec3(0.70, 0.76, 0.87) * mw.x
				+ vec3(0.36, 0.38, 0.52) * mw.y
				+ vec3(0.145, 0.195, 0.335) * mw.z;
			vec3 shd_far = vec3(0.71, 0.76, 0.86) * mw.x
				+ vec3(0.42, 0.40, 0.54) * mw.y
				+ vec3(0.125, 0.165, 0.305) * mw.z;
			vec3 shd_near = vec3(0.46, 0.54, 0.71) * mw.x
				+ vec3(0.21, 0.23, 0.37) * mw.y
				+ vec3(0.075, 0.105, 0.215) * mw.z;
			vec3 mist_far = vec3(0.98, 0.92, 0.81) * mw.x
				+ vec3(0.82, 0.63, 0.58) * mw.y
				+ vec3(0.21, 0.26, 0.42) * mw.z;
			vec3 mist_near = vec3(0.84, 0.88, 0.94) * mw.x
				+ vec3(0.41, 0.42, 0.56) * mw.y
				+ vec3(0.17, 0.22, 0.37) * mw.z;

			float moon_dx = (p_uv.x - 0.457) * 3.8;
			float moon_path = exp(-(moon_dx * moon_dx)) * mw.z;

			vec4 sh_tex = texture(cloud_tile_tex, vec2(p_uv.x * 0.82 - t * 0.0055, p_uv.y * 1.25 + 0.19));
			float sun_patch = smoothstep(0.20, 0.82, sh_tex.b * 0.60 + sh_tex.r * 0.40);

			cloud_col = hor_col;

			for (int k = 0; k < 7; k++) {
				float yb = BANK_Y_BASE[k];
				float amp = BANK_AMP[k];
				float thick = BANK_THICK[k];
				float feath = BANK_FEATH[k];
				if (p_uv.y >= yb - amp * 0.95 - thick * 0.85) {
					float tk = float(k) / 6.0;
					float sx = BANK_SX[k];
					float vel = BANK_VEL[k];
					float rseed = BANK_RSEED[k];

					float drift_big = vel * t;
					float drift_med = vel * 1.18 * t;
					float v_swell = 0.0010 * t * (0.6 + 0.4 * tk);

					float s_big = texture(cloud_tile_tex, vec2(p_uv.x * sx + rseed - drift_big, rseed + v_swell)).r;
					float s_med = texture(cloud_tile_tex, vec2(p_uv.x * sx * 1.78 + rseed * 2.1 - drift_med, rseed + 0.41 - v_swell * 0.7)).g;
					float dome = pow(clamp(s_big, 1e-4, 1.0), 0.72) * 0.67 + pow(clamp(s_med, 1e-4, 1.0), 0.76) * 0.33;
					float diag = 0.009 * sin((p_uv.x * 2.2 + rseed * 3.0) * TAU_F - t * 0.14 * (0.5 + tk));
					float top_y = yb - amp * (dome - 0.34) + diag;

					float below = p_uv.y - top_y;
					float cov = smoothstep(-feath, feath, below);

					vec3 c_mst = mix(mist_far, mist_near, tk);
					float mist_d = (below + thick * 0.04) / (thick * 0.40);
					float mist_env = exp(-(mist_d * mist_d));
					if (mist_env > 0.01) {
						float w_m = texture(cloud_tile_tex, vec2(p_uv.x * sx * 0.85 + rseed - drift_big * 1.28, (p_uv.y - yb) * 1.8 + rseed + 0.33)).b;
						float mist_a = mist_env * (0.14 + 0.18 * w_m) * (1.0 - cov * 0.65);
						cloud_col = mix(cloud_col, c_mst, clamp(mist_a, 0.0, 0.42));
					}

					if (cov > 0.004) {
						float depth = clamp(below / thick, 0.0, 1.0);
						float puff = texture(cloud_tile_tex, vec2(p_uv.x * sx * 1.45 + rseed * 1.7 - drift_med, p_uv.y * 3.8 + rseed * 0.9)).g;
						float puff_s = mix(puff, gouache_step(puff, 3.0, 0.22), 0.55);

						float shade_raw = clamp(depth * 0.82 + (1.0 - puff_s) * 0.34 - (1.0 - sun_patch) * 0.08, 0.0, 1.0);
						float shade = mix(shade_raw, gouache_step(shade_raw, 3.0, 0.16), 0.58);

						vec3 c_rim = mix(rim_far, rim_near, tk);
						vec3 c_mid = mix(mid_far, mid_near, tk);
						vec3 c_shd = mix(shd_far, shd_near, tk);

						vec3 bank_col = mix(c_rim, c_mid, smoothstep(0.06, 0.46, shade));
						bank_col = mix(bank_col, c_shd, smoothstep(0.46, 0.90, shade));

						float crest_rim = (1.0 - smoothstep(0.0, 0.22, depth)) * (0.45 + 0.55 * sun_patch);
						vec3 rim_glow = (vec3(0.14, 0.11, 0.06) * mw.x
							+ vec3(0.18, 0.10, 0.07) * mw.y
							+ vec3(0.08, 0.12, 0.20) * (0.45 + 0.95 * moon_path) * mw.z);
						bank_col += rim_glow * crest_rim * (1.0 - tk * 0.35);

						cloud_col = mix(cloud_col, bank_col, cov);
					}
				}
			}

			// Soft atmospheric integration with painted distant horizon mist & ruined citadel base
			float dist_blend = (1.0 - smoothstep(0.35, 0.45, p_uv.y)) * 0.28;
			vec3 base_tinted = base * (vec3(1.06, 1.05, 1.04) * mw.x + vec3(0.94, 0.90, 0.95) * mw.y + vec3(0.42, 0.50, 0.72) * mw.z);
			cloud_col = mix(cloud_col, base_tinted, dist_blend);
		}

		// Combine smooth sky & rolling cloud sea channels cleanly across the feathered horizon band
		float total_m = clamp(m_sky + m_cloud, 0.0, 1.0);
		float cloud_ratio = m_cloud / max(m_sky + m_cloud, 0.0001);
		out_rgb = mix(sky_col, cloud_col, cloud_ratio);
		out_a = total_m;
	}

	COLOR = vec4(clamp(out_rgb, vec3(0.0), vec3(1.0)), out_a) * v_modulate;
}
