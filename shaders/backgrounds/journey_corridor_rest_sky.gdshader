shader_type canvas_item;
render_mode unshaded;

// Act 3 Journey — Corridor Rest Site ("The Broken Sky-Bridge Overlook")
// Silky-smooth, unhurried 2D matte-gouache 3-mood sky & 7-bank back-to-front asymmetric cumulus cloud sea.
// Strictly masked by sky_mask_tex (R=open sky, G=rolling cloud sea, B=stained-glass windows)
// so stone balcony, parapet curb, pillars, and blue-slate deck remain 100% static & crisp.
// Uses pure continuous toroidal direct scrolling on seamless `cloud_tile_tex` (repeat_enable) —
// ZERO dual-phase crossfades, ZERO `fract()` snaps, ZERO in-place shape-morphing flicker —
// giving true C-infinity smooth, calm, long-breathed parallax cloud drift (~5 px/s far -> ~43 px/s near)
// flowing left-to-right in harmony with Defect's billowing cape & rising hearth embers.
// NOTE: Godot 4.5.1 forbids early `return;` inside `fragment()` — all branches stay nested cleanly.

uniform sampler2D sky_mask_tex : filter_linear, repeat_disable;
uniform sampler2D cloud_tile_tex : hint_default_black, filter_linear_mipmap, repeat_enable;
uniform float time_sec = -1.0;
uniform float lights_out : hint_range(0.0, 1.0) = 0.0;
// (daylight, dusk, starry_night) — sum normalized to 1.0 inside fragment
uniform vec3 mood_weights = vec3(0.0, 1.0, 0.0);
uniform vec4 uv_rect = vec4(0.0, 0.0, 1.0, 1.0);

const float TAU_F = 6.2831853072;
const float OMEGA_BREATH = 0.5235987756; // TAU / 12.0s -> serene, unhurried atmospheric breath
const float OMEGA_STAR   = 0.7853981634; // TAU / 8.0s  -> gentle twilight star twinkle

// 7 back-to-front parallax cumulus bank specs: far horizon (0) -> towering foreground abyss billows (6)
// BANK_VEL is in seamless tiles per second (1 tile = 2887.5 / SX px on 1920x1080 viewport):
//   k=0: ~5.0 px/s | k=1: ~7.7 px/s | k=2: ~11.7 px/s | k=3: ~17.1 px/s
//   k=4: ~24.1 px/s | k=5: ~33.5 px/s | k=6: ~43.7 px/s
const float BANK_Y_BASE[7] = { 0.498, 0.546, 0.606, 0.680, 0.768, 0.870, 0.978 };
const float BANK_AMP[7]    = { 0.048, 0.068, 0.094, 0.120, 0.148, 0.176, 0.194 };
const float BANK_SX[7]     = { 2.30,  1.94,  1.60,  1.32,  1.08,  0.88,  0.74 };
const float BANK_VEL[7]    = { 0.0040, 0.0052, 0.0065, 0.0078, 0.0090, 0.0102, 0.0112 };
const float BANK_RSEED[7]  = { 0.11,  0.37,  0.63,  0.89,  0.24,  0.52,  0.78 };
const float BANK_THICK[7]  = { 0.095, 0.125, 0.160, 0.200, 0.248, 0.298, 0.345 };
const float BANK_FEATH[7]  = { 0.013, 0.0085, 0.0062, 0.0052, 0.0046, 0.0044, 0.0044 };

float hash21(vec2 p) {
	p = fract(p * vec2(127.1, 311.7));
	p += dot(p, p + 34.345);
	return fract(p.x * p.y);
}

// Soft cel-stepped matte gouache ramp preserving chunky 2-3 tone hand-painted STS2 planes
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
	float curve = -pow(max(wing_x, 1e-4), 1.25) * (0.28 + flap) + sin(wing_x * 3.14159) * (0.22 + flap * 0.65);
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

		// =====================================================================
		// 1) OPEN SKY (R channel): serene 3-mood sky + slowly drifting cirrus veil + calm stars + soaring birds
		// =====================================================================
		if (m_sky > 0.004) {
			float h_t = clamp(p_uv.y / 0.495, 0.0, 1.0); // 0 = zenith, 1 = cloud horizon
			float horiz = smoothstep(0.32, 0.98, h_t);
			float detail = clamp((base_luma - 0.18) / 0.55, 0.0, 1.0);
			float ruin_occ = (1.0 - smoothstep(0.23, 0.45, base_luma)) * smoothstep(0.24, 0.54, h_t);

			// Pure continuous high-altitude cirrus ribbons gliding peacefully left-to-right (~6.5 & ~9.5 px/s)
			float sky_w1 = texture(cloud_tile_tex, vec2(p_uv.x * 2.0 - t * 0.0045, p_uv.y * 3.2)).b;
			float sky_w2 = texture(cloud_tile_tex, vec2(p_uv.x * 3.2 + 0.31 - t * 0.0068, p_uv.y * 4.8 + 0.17)).b;
			float cirrus = smoothstep(0.38, 0.80, sky_w1 * 0.65 + sky_w2 * 0.35);
			float cirrus_step = mix(cirrus, gouache_step(cirrus, 2.0, 0.24), 0.42);
			float cirrus_mask = smoothstep(0.03, 0.18, h_t) * (1.0 - smoothstep(0.56, 0.98, h_t)) * (1.0 - ruin_occ * 0.85);
			float wisp_band = cirrus_step * cirrus_mask;

			float ht_safe = max(h_t, 1e-4);
			float horiz_safe = max(horiz, 1e-4);
			// Daylight: crisp cerulean-azure zenith -> warm golden-ivory sunlit horizon
			vec3 day_grad = mix(vec3(0.26, 0.49, 0.77), vec3(0.84, 0.86, 0.84), pow(ht_safe, 1.25));
			day_grad = mix(day_grad, vec3(0.99, 0.89, 0.70), (horiz * horiz) * 0.74);
			vec3 day_sky = mix(day_grad * (0.88 + 0.20 * detail), vec3(0.50, 0.58, 0.70), ruin_occ * 0.62);
			day_sky = mix(day_sky, vec3(0.99, 0.95, 0.88), wisp_band * 0.30);

			// Dusk: rich painterly twilight indigo -> glowing rose-apricot horizon (slow 12s breath)
			vec3 dusk_sky = base * vec3(0.91, 0.87, 0.94);
			dusk_sky += vec3(0.17, 0.080, 0.048) * pow(horiz_safe, 2.2) * (0.88 + 0.12 * sin(t * OMEGA_BREATH));
			vec3 dusk_cirrus_col = mix(vec3(0.44, 0.34, 0.50), vec3(0.89, 0.60, 0.50), smoothstep(0.28, 0.84, h_t));
			dusk_sky = mix(dusk_sky, dusk_cirrus_col, wisp_band * 0.28);

			// StarryNight: deep midnight sapphire zenith -> muted violet-silver horizon
			vec3 night_grad = mix(vec3(0.045, 0.075, 0.165), vec3(0.16, 0.21, 0.36), pow(ht_safe, 1.45));
			vec3 night_sky = mix(night_grad * (0.76 + 0.38 * detail), vec3(0.11, 0.14, 0.24), ruin_occ * 0.60);
			night_sky = mix(night_sky, vec3(0.24, 0.31, 0.49), wisp_band * 0.22);

			// Gentle twinkling starfield strictly in upper open sky
			float star_weight = mw.z * 1.0 + mw.y * 0.18;
			if (star_weight > 0.02 && p_uv.y < 0.40) {
				vec2 grid = vec2(170.0, 68.0);
				vec2 cell = floor(p_uv * grid);
				vec2 fuv = fract(p_uv * grid) - 0.5;
				float rnd = hash21(cell);
				if (rnd > 0.948) {
					vec2 jitter = vec2(hash21(cell + 17.3), hash21(cell + 41.9)) - 0.5;
					float d_star = length(fuv - jitter * 0.58);
					float freq = (hash21(cell + 7.1) > 0.5) ? 1.0 : 1.5;
					float ph = hash21(cell + 91.2) * TAU_F;
					float tw = 0.52 + 0.48 * sin(t * OMEGA_STAR * freq + ph);
					float sz_s = mix(0.09, 0.18, hash21(cell + 3.7));
					float star = (1.0 - smoothstep(0.01, sz_s, d_star)) * tw * (1.0 - smoothstep(0.08, 0.40, p_uv.y))
						* (1.0 - ruin_occ) * (1.0 - wisp_band * 0.45);
					vec3 s_tint = mix(vec3(0.80, 0.90, 1.0), vec3(1.0, 0.94, 0.80), hash21(cell + 55.0));
					night_sky += s_tint * star * 0.92;
					dusk_sky += s_tint * star * 0.26;
				}
			}

			// Soft crescent moon & wide halo outside p_uv.y < 0.40 guard (zero horizontal seam)
			if (mw.z > 0.01) {
				vec2 d_moon = (p_uv - vec2(0.245, 0.115)) * vec2(2.625, 1.0);
				float m_dist = length(d_moon);
				float halo_fade = (1.0 - smoothstep(0.22, 0.50, p_uv.y));
				float moon_halo = (exp(-m_dist * m_dist * 42.0) * 0.28 + exp(-m_dist * m_dist * 11.0) * 0.10) * halo_fade;
				float moon_disc = (1.0 - smoothstep(0.023, 0.028, m_dist));
				float moon_cut = (1.0 - smoothstep(0.019, 0.024, length(d_moon - vec2(0.010, -0.005))));
				float crescent = clamp(moon_disc - moon_cut, 0.0, 1.0);
				night_sky += vec3(0.76, 0.86, 1.0) * moon_halo + vec3(0.95, 0.97, 1.0) * crescent * 0.88;
			}

			vec3 sky_col = day_sky * mw.x + dusk_sky * mw.y + night_sky * mw.z;

			// Lazy distant soaring bird silhouettes on calm 12s arc
			float bird_vis = (mw.x * 0.65 + mw.y * 0.50 + mw.z * 0.08) * (1.0 - ruin_occ) * (1.0 - smoothstep(0.22, 0.44, p_uv.y));
			if (bird_vis > 0.02) {
				float b_sum = 0.0;
				vec2 b1 = vec2(0.305 + 0.018 * sin(t * OMEGA_BREATH), 0.195 + 0.005 * cos(t * OMEGA_BREATH));
				vec2 b2 = vec2(0.326 + 0.015 * sin(t * OMEGA_BREATH + 0.9), 0.214 + 0.004 * cos(t * OMEGA_BREATH + 1.1));
				vec2 b3 = vec2(0.455 + 0.013 * cos(t * OMEGA_BREATH + 0.4), 0.168 + 0.003 * sin(t * OMEGA_BREATH * 2.0));
				b_sum += bird_silhouette(p_uv, b1, 0.0068, t * 2.6);
				b_sum += bird_silhouette(p_uv, b2, 0.0054, t * 2.4 + 1.7);
				b_sum += bird_silhouette(p_uv, b3, 0.0044, t * 3.1 + 0.5);
				vec3 bird_col = mix(vec3(0.24, 0.22, 0.34), vec3(0.18, 0.28, 0.44), mw.x);
				sky_col = mix(sky_col, bird_col, clamp(b_sum, 0.0, 1.0) * bird_vis);
			}

			out_rgb = sky_col;
			out_a = max(out_a, m_sky);
		}

		// =====================================================================
		// 2) LIVING 7-BANK BACK-TO-FRONT PAINTED GOUACHE CUMULUS SEA (G channel)
		//    Pure continuous toroidal scrolling: solid sculpted pillows glide forever
		//    with ZERO crossfade popping, ZERO shape-morph strobe, and calm majestic parallax.
		// =====================================================================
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

			// Moonlit silver path beneath the StarryNight crescent moon (p_uv.x = 0.245)
			float moon_dx = (p_uv.x - 0.245) * 4.0;
			float moon_path = exp(-(moon_dx * moon_dx)) * mw.z;

			// Broad unhurried skylight / cloud-shadow patches drifting peacefully rightward (~18 px/s)
			vec4 sh_tex = texture(cloud_tile_tex, vec2(p_uv.x * 0.78 - t * 0.0049, p_uv.y * 1.15 + 0.19));
			float sun_patch = smoothstep(0.20, 0.82, sh_tex.b * 0.60 + sh_tex.r * 0.40);

			vec3 cloud_col = hor_col;

			for (int k = 0; k < 7; k++) {
				float yb = BANK_Y_BASE[k];
				float amp = BANK_AMP[k];
				float thick = BANK_THICK[k];
				float feath = BANK_FEATH[k];
				if (p_uv.y < yb - amp * 0.95 - thick * 0.85) {
					continue;
				}
				float tk = float(k) / 6.0;
				float sx = BANK_SX[k];
				float vel = BANK_VEL[k];
				float rseed = BANK_RSEED[k];

				// Pure continuous toroidal advection (primary macro domes + slightly faster secondary cauliflower lobes
				// give ultra-gentle alive cloud unfurling with ZERO sudden reset or dissolve!)
				float drift_big = vel * t;
				float drift_med = vel * 1.18 * t;
				float v_swell = 0.0010 * t * (0.6 + 0.4 * tk);

				float s_big = texture(cloud_tile_tex, vec2(p_uv.x * sx + rseed - drift_big, rseed + v_swell)).r;
				float s_med = texture(cloud_tile_tex, vec2(p_uv.x * sx * 1.78 + rseed * 2.1 - drift_med, rseed + 0.41 - v_swell * 0.7)).g;
				float dome = pow(clamp(s_big, 1e-4, 1.0), 0.72) * 0.67 + pow(clamp(s_med, 1e-4, 1.0), 0.76) * 0.33;
				// Very gentle vertical bobbing wave gliding softly across the range
				float diag = 0.011 * sin((p_uv.x * 2.2 + rseed * 3.0) * TAU_F - t * 0.14 * (0.5 + tk));
				float top_y = yb - amp * (dome - 0.34) + diag;

				float below = p_uv.y - top_y;
				float cov = smoothstep(-feath, feath, below);

				// Soft valley mist drifting gently right behind this bank's silhouette ridge
				vec3 c_mst = mix(mist_far, mist_near, tk);
				float mist_d = (below + thick * 0.04) / (thick * 0.40);
				float mist_env = exp(-(mist_d * mist_d));
				if (mist_env > 0.01) {
					float w_m = texture(cloud_tile_tex, vec2(p_uv.x * sx * 0.85 + rseed - drift_big * 1.28, (p_uv.y - yb) * 1.6 + rseed + 0.33)).b;
					float vm = mist_env * (0.18 + 0.22 * (1.0 - tk)) * (0.45 + 0.55 * w_m);
					cloud_col = mix(cloud_col, c_mst, vm);
				}

				if (cov > 0.002) {
					// Uniform plump 1.18:1 aspect ratio locked onto this moving bank (ZERO waterfall stretch!)
					float sy = sx / 2.625 * 1.18;
					vec2 tuv_big = vec2(p_uv.x * sx + rseed - drift_big, (p_uv.y - yb) * sy + rseed + v_swell);
					vec2 tuv_med = vec2(p_uv.x * sx * 1.12 + rseed + 0.19 - drift_med, (p_uv.y - yb) * sy * 1.08 + rseed + 0.27);
					vec4 tf_b = texture(cloud_tile_tex, tuv_big);
					float tf_mg = texture(cloud_tile_tex, tuv_med).g;
					float p_up_b = texture(cloud_tile_tex, tuv_big - vec2(0.0, 0.022 * sy)).r;
					float p_up_m = texture(cloud_tile_tex, tuv_med - vec2(0.0, 0.022 * sy)).g;

					float p_dome = tf_b.r * 0.62 + tf_mg * 0.38;
					float p_up = p_up_b * 0.62 + p_up_m * 0.38;

					// Directional upper-puff crescent sculpting inside every solid pillow
					float inner_crest = clamp((p_dome - p_up) * 2.9 + 0.46, 0.0, 1.0);
					float d_in = clamp(below / thick, 0.0, 1.0);

					// 3-tone matte gouache blocking (crisp soft-stepped STS2 planes)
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
					vec3 sun_kiss = vec3(1.0, 0.97, 0.90) * mw.x + vec3(0.95, 0.69, 0.58) * mw.y;
					bcol = mix(bcol, sun_kiss, crisp_lip * (0.28 * mw.y + 0.22 * mw.x) * (1.0 - tk * 0.48));
					bcol = mix(bcol, vec3(0.64, 0.76, 0.94), clamp(crown_rim * 0.60 + crisp_lip * 0.42, 0.0, 0.88) * moon_path);

					// Gentle drifting skylight/shadow & subtle dry-brush gouache tooth
					bcol *= 0.87 + 0.20 * sun_patch;
					bcol *= 0.968 + 0.064 * tf_b.a;

					cloud_col = mix(cloud_col, bcol, cov);
				}
			}

			// Silky translucent high-altitude mist ribbons gliding calmly beneath the overhanging balcony (~32 px/s)
			float depth = clamp((p_uv.y - 0.458) / 0.542, 0.0, 1.0);
			float fg_mb = texture(cloud_tile_tex, vec2(p_uv.x * 1.45 - t * 0.016, p_uv.y * 2.4 + 0.74 + t * 0.0012)).b;
			float fg_ribbon = smoothstep(0.52, 0.90, fg_mb) * smoothstep(0.28, 0.95, depth) * 0.23;
			cloud_col = mix(cloud_col, mix(mist_far, mist_near, depth), fg_ribbon);

			// Ambient occlusion shadow tucked right beneath Defect's overhanging stone balcony cliff
			float under_balcony = smoothstep(0.31, 0.44, p_uv.x) * smoothstep(0.64, 0.79, p_uv.y) * (1.0 - smoothstep(0.76, 0.95, p_uv.y));
			cloud_col *= 1.0 - under_balcony * 0.16;

			// Soft swirling mist collar wrapping the tilted sunken gothic spire base (~14 px/s)
			vec2 sp_d = (p_uv - vec2(0.362, 0.515)) * vec2(2.625, 1.40);
			float sp_wisp = texture(cloud_tile_tex, vec2(p_uv.x * 2.6 - t * 0.0125, p_uv.y * 3.8 + 0.51)).b;
			float spire_collar = exp(-dot(sp_d, sp_d) * 16.0) * (0.28 + 0.32 * sp_wisp);
			cloud_col = mix(cloud_col, mist_far, spire_collar);

			// Warm hearth edge-kiss grazing mist curls right below the broken stone parapet (fades on Lights-Out)
			float parapet_dx = (p_uv.x - 0.465) * 10.5;
			float parapet_prox = exp(-(parapet_dx * parapet_dx)) * smoothstep(0.49, 0.69, p_uv.y) * (1.0 - smoothstep(0.74, 0.96, p_uv.y));
			float hearth_flicker = 0.90 + 0.10 * sin(t * 1.85 + 0.5);
			cloud_col += vec3(0.20, 0.10, 0.042) * parapet_prox * (0.45 + 0.55 * fg_mb) * (1.0 - lights_out) * hearth_flicker * (0.45 + 0.55 * (mw.y + mw.z));

			// Dreamy distant horizon atmospheric dissolve blending seamlessly into open sky & aqueducts
			float hor_veil = (1.0 - smoothstep(0.462, 0.540, p_uv.y)) * 0.62;
			cloud_col = mix(cloud_col, hor_col, hor_veil);

			float w_mix = m_cloud / max(m_sky + m_cloud, 0.0001);
			out_rgb = mix(out_rgb, cloud_col, m_sky > 0.004 ? w_mix : 1.0);
			out_a = max(out_a, m_cloud);
		}

		// =====================================================================
		// 3) STAINED-GLASS LANCET WINDOWS (B channel): live 3-mood outdoor backlight
		// =====================================================================
		if (m_win > 0.004) {
			float shimmer = 0.95 + 0.05 * sin(t * OMEGA_BREATH + p_uv.y * 18.0 + p_uv.x * 12.0);
			vec3 day_w = clamp(base * vec3(1.26, 1.24, 1.18) + vec3(0.08, 0.07, 0.04), vec3(0.0), vec3(1.0));
			vec3 dusk_w = clamp(base * vec3(1.10, 0.98, 0.96) + vec3(0.05, 0.02, 0.01), vec3(0.0), vec3(1.0));
			vec3 night_w = clamp(base * vec3(0.58, 0.68, 1.04) + vec3(0.02, 0.04, 0.09), vec3(0.0), vec3(1.0));
			vec3 win_col = (day_w * mw.x + dusk_w * mw.y + night_w * mw.z) * shimmer;
			out_rgb = mix(out_rgb, win_col, m_win);
			out_a = max(out_a, m_win);
		}

		// Serene Lights-Out settle (external sky & clouds cool gently to focus on quietude)
		if (lights_out > 0.001) {
			vec3 settled_sky = out_rgb * mix(vec3(0.76, 0.81, 0.90), vec3(0.72, 0.79, 0.92), mw.y + mw.z);
			out_rgb = mix(out_rgb, settled_sky, lights_out);
		}
	}

	COLOR = vec4(clamp(out_rgb, vec3(0.0), vec3(1.0)), clamp(out_a, 0.0, 1.0));
}
