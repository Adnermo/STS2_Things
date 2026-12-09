shader_type canvas_item;
render_mode unshaded;

// Low-perf Act 3 Journey — Corridor Rest Site ("The Broken Sky-Bridge Overlook").
// Reduces texture fetches from up to 56 taps/px down to ~10-14 taps/px via 4 front-to-back
// cumulus banks with early `if (cloud_alpha > 0.985) break;` and 2-3 taps per band,
// preserving rose-dusk matte-gouache palette and pure C-infinity continuous toroidal scrolling.

uniform sampler2D sky_mask_tex : filter_linear, repeat_disable;
uniform sampler2D cloud_tile_tex : hint_default_black, filter_linear_mipmap, repeat_enable;
uniform float time_sec = -1.0;
uniform float lights_out : hint_range(0.0, 1.0) = 0.0;
uniform vec3 mood_weights = vec3(0.0, 1.0, 0.0);
uniform vec4 uv_rect = vec4(0.0, 0.0, 1.0, 1.0);

const float TAU_F = 6.2831853072;
const float OMEGA_BREATH = 0.5235987756;
const float OMEGA_STAR = 0.7853981634;

// 4 parallax cumulus banks spanning far horizon (0) -> near abyss billows (3), traversed front-to-back (3 -> 0)
const float BANK_Y_BASE[4] = { 0.504, 0.618, 0.758, 0.935 };
const float BANK_AMP[4]    = { 0.058, 0.100, 0.148, 0.190 };
const float BANK_SX[4]     = { 2.20,  1.56,  1.08,  0.76 };
const float BANK_VEL[4]    = { 0.0042, 0.0066, 0.0090, 0.0110 };
const float BANK_RSEED[4]  = { 0.11,  0.63,  0.24,  0.78 };
const float BANK_THICK[4]  = { 0.118, 0.178, 0.252, 0.340 };
const float BANK_FEATH[4]  = { 0.012, 0.0062, 0.0046, 0.0044 };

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
	vec2 d = (uv - center) / vec2(sz * 0.55, sz);
	if (abs(d.x) > 1.35 || abs(d.y) > 0.95) {
		return 0.0;
	}
	float wing_x = abs(d.x);
	float flap = sin(flap_phase) * 0.32;
	float curve = -(wing_x * sqrt(max(wing_x, 0.0001))) * (0.26 + flap) + sin(wing_x * 3.14159) * (0.22 + flap * 0.65);
	float dist = abs(d.y - curve);
	float thickness = mix(0.11, 0.025, clamp(wing_x / 1.15, 0.0, 1.0));
	return (1.0 - smoothstep(thickness * 0.25, thickness, dist)) * (1.0 - smoothstep(0.85, 1.22, wing_x));
}

void fragment() {
	float t = (time_sec >= 0.0 ? time_sec : TIME);
	vec2 p_uv = mix(uv_rect.xy, uv_rect.zw, UV);
	vec3 mask = texture(sky_mask_tex, p_uv).rgb;
	float m_sky = mask.r;
	float m_cloud = mask.g;
	float m_win = mask.b;

	vec3 out_rgb = vec3(0.0);
	float out_a = 0.0;

	if (m_sky >= 0.004 || m_cloud >= 0.004 || m_win >= 0.004) {
		vec3 mw = mood_weights / max(mood_weights.x + mood_weights.y + mood_weights.z, 0.0001);
		vec3 base = texture(TEXTURE, p_uv).rgb;
		float base_luma = dot(base, vec3(0.299, 0.587, 0.114));
		out_rgb = base;

		// 1) OPEN SKY (R channel)
		if (m_sky > 0.004) {
			float h_t = clamp(p_uv.y / 0.495, 0.0, 1.0);
			float horiz = smoothstep(0.32, 0.98, h_t);
			float horiz2 = horiz * horiz;
			float detail = clamp((base_luma - 0.18) / 0.55, 0.0, 1.0);
			float ruin_occ = (1.0 - smoothstep(0.23, 0.45, base_luma)) * smoothstep(0.24, 0.54, h_t);

			// Single continuous cirrus tap (B + subtle G mix) for smooth left-to-right drift
			vec4 sky_c = texture(cloud_tile_tex, vec2(p_uv.x * 2.15 - t * 0.0048, p_uv.y * 3.4));
			float cirrus = smoothstep(0.38, 0.80, sky_c.b * 0.72 + sky_c.g * 0.28);
			float cirrus_step = mix(cirrus, gouache_step(cirrus, 2.0, 0.24), 0.42);
			float cirrus_mask = smoothstep(0.03, 0.18, h_t) * (1.0 - smoothstep(0.56, 0.98, h_t)) * (1.0 - ruin_occ * 0.85);
			float wisp_band = cirrus_step * cirrus_mask;

			float h_pow = h_t * mix(1.0, sqrt(max(h_t, 0.0)), 0.5);
			vec3 day_grad = mix(vec3(0.26, 0.49, 0.77), vec3(0.84, 0.86, 0.84), h_pow);
			day_grad = mix(day_grad, vec3(0.99, 0.89, 0.70), horiz2 * 0.74);
			vec3 day_sky = mix(day_grad * (0.88 + 0.20 * detail), vec3(0.50, 0.58, 0.70), ruin_occ * 0.62);
			day_sky = mix(day_sky, vec3(0.99, 0.95, 0.88), wisp_band * 0.30);

			vec3 dusk_sky = base * vec3(0.91, 0.87, 0.94);
			dusk_sky += vec3(0.17, 0.080, 0.048) * horiz2 * mix(1.0, horiz, 0.20) * (0.88 + 0.12 * sin(t * OMEGA_BREATH));
			vec3 dusk_cirrus_col = mix(vec3(0.44, 0.34, 0.50), vec3(0.89, 0.60, 0.50), smoothstep(0.28, 0.84, h_t));
			dusk_sky = mix(dusk_sky, dusk_cirrus_col, wisp_band * 0.28);

			vec3 night_grad = mix(vec3(0.045, 0.075, 0.165), vec3(0.16, 0.21, 0.36), h_t * sqrt(max(h_t, 0.0)));
			vec3 night_sky = mix(night_grad * (0.76 + 0.38 * detail), vec3(0.11, 0.14, 0.24), ruin_occ * 0.60);
			night_sky = mix(night_sky, vec3(0.24, 0.31, 0.49), wisp_band * 0.22);

			float star_weight = mw.z + mw.y * 0.18;
			if (star_weight > 0.02 && p_uv.y < 0.40) {
				vec2 grid = vec2(140.0, 58.0);
				vec2 cell = floor(p_uv * grid);
				vec2 fuv = fract(p_uv * grid) - 0.5;
				float rnd = hash21(cell);
				if (rnd > 0.946) {
					vec2 jitter = vec2(hash21(cell + 17.3), hash21(cell + 41.9)) - 0.5;
					float d_star = length(fuv - jitter * 0.56);
					float tw = 0.52 + 0.48 * sin(t * OMEGA_STAR + rnd * 95.0);
					float sz_s = mix(0.09, 0.18, fract(rnd * 37.0));
					float star = (1.0 - smoothstep(0.01, sz_s, d_star)) * tw * (1.0 - smoothstep(0.08, 0.40, p_uv.y))
						* (1.0 - ruin_occ) * (1.0 - wisp_band * 0.45);
					vec3 s_tint = mix(vec3(0.80, 0.90, 1.0), vec3(1.0, 0.94, 0.80), fract(rnd * 71.0));
					night_sky += s_tint * star * 0.92;
					dusk_sky += s_tint * star * 0.26;
				}
			}

			if (mw.z > 0.01) {
				vec2 d_moon = (p_uv - vec2(0.245, 0.115)) * vec2(2.625, 1.0);
				float m_dist = length(d_moon);
				float m_d2 = m_dist * m_dist;
				float halo_fade = 1.0 - smoothstep(0.22, 0.50, p_uv.y);
				float moon_halo = (exp(-m_d2 * 42.0) * 0.28 + exp(-m_d2 * 11.0) * 0.10) * halo_fade;
				float moon_disc = 1.0 - smoothstep(0.023, 0.028, m_dist);
				float moon_cut = 1.0 - smoothstep(0.019, 0.024, length(d_moon - vec2(0.010, -0.005)));
				float crescent = clamp(moon_disc - moon_cut, 0.0, 1.0);
				night_sky += vec3(0.76, 0.86, 1.0) * moon_halo + vec3(0.95, 0.97, 1.0) * crescent * 0.88;
			}

			vec3 sky_col = day_sky * mw.x + dusk_sky * mw.y + night_sky * mw.z;

			float bird_vis = (mw.x * 0.65 + mw.y * 0.50 + mw.z * 0.08) * (1.0 - ruin_occ) * (1.0 - smoothstep(0.22, 0.44, p_uv.y));
			if (bird_vis > 0.02) {
				float b_sum = 0.0;
				vec2 b1 = vec2(0.305 + 0.018 * sin(t * OMEGA_BREATH), 0.195 + 0.005 * cos(t * OMEGA_BREATH));
				vec2 b2 = vec2(0.326 + 0.015 * sin(t * OMEGA_BREATH + 0.9), 0.214 + 0.004 * cos(t * OMEGA_BREATH + 1.1));
				b_sum += bird_silhouette(p_uv, b1, 0.0068, t * 2.6);
				b_sum += bird_silhouette(p_uv, b2, 0.0054, t * 2.4 + 1.7);
				vec3 bird_col = mix(vec3(0.24, 0.22, 0.34), vec3(0.18, 0.28, 0.44), mw.x);
				sky_col = mix(sky_col, bird_col, clamp(b_sum, 0.0, 1.0) * bird_vis);
			}

			out_rgb = sky_col;
			out_a = max(out_a, m_sky);
		}

		// 2) 4-BANK FRONT-TO-BACK MATTE GOUACHE CUMULUS SEA (~10-14 taps/px max, early opaque break)
		if (m_cloud > 0.004) {
			vec3 hor_col = vec3(0.98, 0.91, 0.78) * mw.x
				+ vec3(0.81, 0.61, 0.57) * mw.y
				+ vec3(0.18, 0.23, 0.38) * mw.z;
			vec3 rim_far = vec3(1.00, 0.96, 0.89) * mw.x
				+ vec3(0.89, 0.65, 0.57) * mw.y
				+ vec3(0.29, 0.36, 0.53) * mw.z;
			vec3 rim_near = vec3(0.96, 0.97, 0.98) * mw.x
				+ vec3(0.58, 0.52, 0.65) * mw.y
				+ vec3(0.30, 0.38, 0.56) * mw.z;
			vec3 mid_far = vec3(0.87, 0.88, 0.92) * mw.x
				+ vec3(0.55, 0.48, 0.59) * mw.y
				+ vec3(0.19, 0.24, 0.39) * mw.z;
			vec3 mid_near = vec3(0.71, 0.76, 0.87) * mw.x
				+ vec3(0.33, 0.36, 0.50) * mw.y
				+ vec3(0.145, 0.195, 0.335) * mw.z;
			vec3 shd_far = vec3(0.72, 0.76, 0.86) * mw.x
				+ vec3(0.40, 0.39, 0.53) * mw.y
				+ vec3(0.125, 0.165, 0.305) * mw.z;
			vec3 shd_near = vec3(0.45, 0.53, 0.71) * mw.x
				+ vec3(0.195, 0.225, 0.36) * mw.y
				+ vec3(0.075, 0.105, 0.215) * mw.z;
			vec3 mist_far = vec3(0.98, 0.92, 0.81) * mw.x
				+ vec3(0.80, 0.61, 0.58) * mw.y
				+ vec3(0.21, 0.26, 0.42) * mw.z;
			vec3 mist_near = vec3(0.84, 0.88, 0.94) * mw.x
				+ vec3(0.39, 0.40, 0.55) * mw.y
				+ vec3(0.17, 0.22, 0.37) * mw.z;

			float moon_dx = (p_uv.x - 0.245) * 4.0;
			float moon_path = exp(-(moon_dx * moon_dx)) * mw.z;

			vec4 sh_tex = texture(cloud_tile_tex, vec2(p_uv.x * 0.78 - t * 0.0049, p_uv.y * 1.15 + 0.19));
			float sun_patch = smoothstep(0.20, 0.82, sh_tex.b * 0.60 + sh_tex.r * 0.40);
			vec3 sun_kiss = vec3(1.0, 0.97, 0.90) * mw.x + vec3(0.95, 0.69, 0.58) * mw.y;

			vec3 cloud_accum = vec3(0.0);
			float cloud_alpha = 0.0;

			// Front-to-back traversal: nearest bank (k=3) first so occluded background banks skip all taps!
			for (int k = 3; k >= 0; k--) {
				if (cloud_alpha > 0.985) {
					break;
				}
				float yb = BANK_Y_BASE[k];
				float amp = BANK_AMP[k];
				float thick = BANK_THICK[k];
				if (p_uv.y < yb - amp * 0.95 - thick * 0.85) {
					continue;
				}

				float tk = float(k) * 0.33333334;
				float sx = BANK_SX[k];
				float drift_big = BANK_VEL[k] * t;
				float rseed = BANK_RSEED[k];
				float feath = BANK_FEATH[k];
				float v_swell = 0.0010 * t * (0.6 + 0.4 * tk);

				// Tap 1: ridge silhouette & valley mist density from packed RGBA channels
				vec4 s_row = texture(cloud_tile_tex, vec2(p_uv.x * sx + rseed - drift_big, rseed + v_swell));
				float dome_lin = clamp(s_row.r * 0.67 + s_row.g * 0.33, 0.0, 1.0);
				float dome = mix(dome_lin, sqrt(dome_lin), 0.52);
				float diag = 0.011 * sin((p_uv.x * 2.2 + rseed * 3.0) * TAU_F - t * 0.14 * (0.5 + tk));
				float top_y = yb - amp * (dome - 0.34) + diag;

				float below = p_uv.y - top_y;
				float cov = smoothstep(-feath, feath, below);

				if (cov > 0.002) {
					// Taps 2-3: sculpted plump 2D gouache cumulus body + upward crescent derivative
					float sy = sx / 2.625 * 1.18;
					vec2 tuv = vec2(p_uv.x * sx + rseed - drift_big, (p_uv.y - yb) * sy + rseed + v_swell);
					vec4 tf_b = texture(cloud_tile_tex, tuv);
					vec2 tf_up = texture(cloud_tile_tex, tuv - vec2(0.0, 0.023 * sy)).rg;

					float p_dome = tf_b.r * 0.64 + tf_b.g * 0.36;
					float p_up = tf_up.r * 0.64 + tf_up.g * 0.36;
					float inner_crest = clamp((p_dome - p_up) * 2.9 + 0.46, 0.0, 1.0);
					float d_in = clamp(below / thick, 0.0, 1.0);

					float val = clamp((1.0 - d_in * 0.92) * 0.54 + p_dome * 0.24 + inner_crest * 0.30 - 0.11, 0.0, 1.0);
					float val_g = mix(val, gouache_step(val, 2.8, 0.16), 0.62);
					float crown_rim = (1.0 - smoothstep(0.0, 0.28, d_in - (p_dome - 0.5) * 0.14)) * smoothstep(0.26, 0.76, dome);
					float crisp_lip = (1.0 - smoothstep(0.0, 0.11, d_in)) * smoothstep(0.32, 0.80, dome);

					vec3 c_rim = mix(rim_far, rim_near, tk);
					vec3 c_mid = mix(mid_far, mid_near, tk);
					vec3 c_shd = mix(shd_far, shd_near, tk);

					vec3 bcol = mix(c_shd, c_mid, smoothstep(0.08, 0.60, val_g));
					bcol = mix(bcol, c_rim, smoothstep(0.48, 0.92, val_g) * 0.82);
					bcol = mix(bcol, c_rim * (1.06 + 0.04 * mw.y), clamp(crown_rim * 0.62 + crisp_lip * 0.34, 0.0, 0.88));
					bcol = mix(bcol, sun_kiss, crisp_lip * (0.28 * mw.y + 0.22 * mw.x) * (1.0 - tk * 0.48));
					bcol = mix(bcol, vec3(0.64, 0.76, 0.94), clamp(crown_rim * 0.60 + crisp_lip * 0.42, 0.0, 0.88) * moon_path);

					bcol *= (0.87 + 0.20 * sun_patch) * (0.968 + 0.064 * tf_b.a);

					float contrib = (1.0 - cloud_alpha) * cov;
					cloud_accum += bcol * contrib;
					cloud_alpha += contrib;
				}

				// Soft valley mist sits directly behind this bank's ridge (composited after cov in front-to-back order)
				if (cloud_alpha <= 0.985) {
					float mist_d = (below + thick * 0.04) / (thick * 0.40);
					float mist_env = exp(-(mist_d * mist_d));
					if (mist_env > 0.01) {
						vec3 c_mst = mix(mist_far, mist_near, tk);
						float vm = mist_env * (0.18 + 0.22 * (1.0 - tk)) * (0.45 + 0.55 * s_row.b);
						float m_contrib = (1.0 - cloud_alpha) * vm;
						cloud_accum += c_mst * m_contrib;
						cloud_alpha += m_contrib;
					}
				}
			}

			vec3 cloud_col = cloud_accum + (1.0 - cloud_alpha) * hor_col;

			// Foreground mist ribbon + spire collar (1 shared tap)
			float depth = clamp((p_uv.y - 0.458) / 0.542, 0.0, 1.0);
			float fg_mb = texture(cloud_tile_tex, vec2(p_uv.x * 1.45 - t * 0.016, p_uv.y * 2.4 + 0.74 + t * 0.0012)).b;
			float fg_ribbon = smoothstep(0.52, 0.90, fg_mb) * smoothstep(0.28, 0.95, depth) * 0.23;
			cloud_col = mix(cloud_col, mix(mist_far, mist_near, depth), fg_ribbon);

			float under_balcony = smoothstep(0.31, 0.44, p_uv.x) * smoothstep(0.64, 0.79, p_uv.y) * (1.0 - smoothstep(0.76, 0.95, p_uv.y));
			cloud_col *= 1.0 - under_balcony * 0.16;

			vec2 sp_d = (p_uv - vec2(0.362, 0.515)) * vec2(2.625, 1.40);
			float spire_collar = exp(-dot(sp_d, sp_d) * 16.0) * (0.28 + 0.32 * fg_mb);
			cloud_col = mix(cloud_col, mist_far, spire_collar);

			float parapet_dx = (p_uv.x - 0.465) * 10.5;
			float parapet_prox = exp(-(parapet_dx * parapet_dx)) * smoothstep(0.49, 0.69, p_uv.y) * (1.0 - smoothstep(0.74, 0.96, p_uv.y));
			float hearth_flicker = 0.90 + 0.10 * sin(t * 1.85 + 0.5);
			cloud_col += vec3(0.20, 0.10, 0.042) * parapet_prox * (0.45 + 0.55 * fg_mb) * (1.0 - lights_out) * hearth_flicker * (0.45 + 0.55 * (mw.y + mw.z));

			float hor_veil = (1.0 - smoothstep(0.462, 0.540, p_uv.y)) * 0.62;
			cloud_col = mix(cloud_col, hor_col, hor_veil);

			float w_mix = m_cloud / max(m_sky + m_cloud, 0.0001);
			out_rgb = mix(out_rgb, cloud_col, m_sky > 0.004 ? w_mix : 1.0);
			out_a = max(out_a, m_cloud);
		}

		// 3) STAINED-GLASS LANCET WINDOWS (B channel)
		if (m_win > 0.004) {
			float shimmer = 0.95 + 0.05 * sin(t * OMEGA_BREATH + p_uv.y * 18.0 + p_uv.x * 12.0);
			vec3 day_w = clamp(base * vec3(1.26, 1.24, 1.18) + vec3(0.08, 0.07, 0.04), vec3(0.0), vec3(1.0));
			vec3 dusk_w = clamp(base * vec3(1.10, 0.98, 0.96) + vec3(0.05, 0.02, 0.01), vec3(0.0), vec3(1.0));
			vec3 night_w = clamp(base * vec3(0.58, 0.68, 1.04) + vec3(0.02, 0.04, 0.09), vec3(0.0), vec3(1.0));
			vec3 win_col = (day_w * mw.x + dusk_w * mw.y + night_w * mw.z) * shimmer;
			out_rgb = mix(out_rgb, win_col, m_win);
			out_a = max(out_a, m_win);
		}

		if (lights_out > 0.001) {
			vec3 settled_sky = out_rgb * mix(vec3(0.76, 0.81, 0.90), vec3(0.72, 0.79, 0.92), mw.y + mw.z);
			out_rgb = mix(out_rgb, settled_sky, lights_out);
		}
	}

	COLOR = vec4(clamp(out_rgb, vec3(0.0), vec3(1.0)), clamp(out_a, 0.0, 1.0));
}
