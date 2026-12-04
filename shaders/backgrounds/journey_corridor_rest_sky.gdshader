shader_type canvas_item;
render_mode unshaded;

// Act 3 Journey — Corridor Rest Site dynamic 3-mood sky, rolling sea of clouds,
// distant high-altitude gliding bird silhouettes, twinkling StarryNight starfield,
// and stained-glass lancet window backlight modulation.
// Strictly masked by sky_mask_tex (R=open sky, G=rolling cloud sea, B=stained-glass windows)
// so stone balcony, parapet curb, pillars, and blue-slate deck remain 100% static & crisp.
// Every animation wraps seamlessly over an EXACT 4.0-second period (OMEGA = TAU / 4.0).

uniform sampler2D sky_mask_tex : filter_linear, repeat_disable;
uniform float time_sec = -1.0;
uniform float lights_out : hint_range(0.0, 1.0) = 0.0;
// (daylight, dusk, starry_night) — sum should equal 1.0
uniform vec3 mood_weights = vec3(0.0, 1.0, 0.0);

const float OMEGA = 1.5707963268; // TAU / 4.0s
const float TAU_F = 6.2831853072;

float hash21(vec2 p) {
	p = fract(p * vec2(127.1, 311.7));
	p += dot(p, p + 34.345);
	return fract(p.x * p.y);
}

// Smooth tileable value noise over period `per` for exact seamless scrolling loops
float tile_noise(vec2 p, vec2 per) {
	vec2 i = floor(p);
	vec2 f = fract(p);
	f = f * f * (3.0 - 2.0 * f);
	vec2 i0 = mod(i, per);
	vec2 i1 = mod(i + vec2(1.0), per);
	float a = hash21(vec2(i0.x, i0.y));
	float b = hash21(vec2(i1.x, i0.y));
	float c = hash21(vec2(i0.x, i1.y));
	float d = hash21(vec2(i1.x, i1.y));
	return mix(mix(a, b, f.x), mix(c, d, f.x), f.y);
}

float cloud_fbm(vec2 p, vec2 per) {
	float v = 0.0;
	v += 0.54 * tile_noise(p, per);
	v += 0.30 * tile_noise(p * 2.0, per * 2.0);
	v += 0.16 * tile_noise(p * 4.0, per * 4.0);
	return v;
}

float bird_silhouette(vec2 uv, vec2 center, float sz, float flap_phase) {
	vec2 d = (uv - center) / vec2(sz * 0.55, sz);
	if (abs(d.x) > 1.35 || abs(d.y) > 0.95) {
		return 0.0;
	}
	float wing_x = abs(d.x);
	float flap = sin(flap_phase) * 0.34;
	float curve = -pow(wing_x, 1.25) * (0.28 + flap) + sin(wing_x * 3.14159) * (0.22 + flap * 0.65);
	float dist = abs(d.y - curve);
	float thickness = mix(0.11, 0.025, clamp(wing_x / 1.15, 0.0, 1.0));
	return smoothstep(thickness, thickness * 0.25, dist) * smoothstep(1.22, 0.85, wing_x);
}

void fragment() {
	float t = (time_sec >= 0.0 ? time_sec : TIME);
	float phase = fract(t * 0.25); // 0..1 every 4.0s exact!
	vec3 mask = texture(sky_mask_tex, UV).rgb;
	float m_sky = mask.r;
	float m_cloud = mask.g;
	float m_win = mask.b;

	vec3 out_rgb = vec3(0.0);
	float out_a = 0.0;

	if (m_sky >= 0.004 || m_cloud >= 0.004 || m_win >= 0.004) {
		vec3 mw = mood_weights / max(mood_weights.x + mood_weights.y + mood_weights.z, 0.0001);
		vec3 base = texture(TEXTURE, UV).rgb;
		float base_luma = dot(base, vec3(0.299, 0.587, 0.114));
		out_rgb = base;

	// =========================================================================
	// 1) OPEN SKY (R channel): 3-mood atmospheric sky re-palette + twinkling stars + subtle gliding birds
	// =========================================================================
	if (m_sky > 0.004) {
		float h_t = clamp(UV.y / 0.495, 0.0, 1.0); // 0 = zenith, 1 = cloud horizon
		float horiz = smoothstep(0.32, 0.98, h_t);
		// Preserve faint painted high-cloud & distant ruined aqueduct silhouette luminance structure
		float detail = clamp((base_luma - 0.18) / 0.55, 0.0, 1.0);

		// Subtle breathing horizon sheen (seamless 4.0s wave)
		float sky_drift = cloud_fbm(vec2(UV.x * 6.0 - phase * 1.0, UV.y * 5.0), vec2(6.0, 5.0));
		float wisp_band = smoothstep(0.42, 0.82, sky_drift) * (1.0 - h_t * 0.55);

		// Daylight: crisp cerulean-azure zenith -> warm golden-ivory sunlit horizon
		vec3 day_grad = mix(vec3(0.27, 0.49, 0.76), vec3(0.84, 0.86, 0.84), pow(h_t, 1.25));
		day_grad = mix(day_grad, vec3(0.99, 0.89, 0.70), pow(horiz, 2.0) * 0.72);
		// Keep distant ruined aqueduct/spire dark airy silhouettes crisp against bright sky
		float ruin_occ = smoothstep(0.46, 0.24, base_luma) * smoothstep(0.24, 0.55, h_t);
		vec3 day_sky = mix(day_grad * (0.86 + 0.22 * detail), vec3(0.50, 0.58, 0.70), ruin_occ * 0.62);
		day_sky += vec3(0.11, 0.10, 0.08) * wisp_band * 0.42;

		// Dusk: rich painterly twilight indigo -> rose-apricot glowing horizon (true to base plate, deepened cozily)
		vec3 dusk_sky = base * vec3(0.92, 0.88, 0.94);
		dusk_sky += vec3(0.16, 0.075, 0.045) * pow(horiz, 2.2) * (0.82 + 0.18 * sin(t * OMEGA));
		dusk_sky += vec3(0.07, 0.045, 0.065) * wisp_band * 0.36;

		// StarryNight: deep midnight sapphire zenith -> muted violet-silver horizon + crisp twinkling stars
		vec3 night_grad = mix(vec3(0.045, 0.075, 0.165), vec3(0.16, 0.21, 0.36), pow(h_t, 1.45));
		vec3 night_sky = mix(night_grad * (0.76 + 0.38 * detail), vec3(0.11, 0.14, 0.24), ruin_occ * 0.60);
		night_sky += vec3(0.035, 0.055, 0.11) * wisp_band * 0.30;

		// Procedural twinkling starfield strictly in upper open sky during StarryNight (and faintest evening stars at Dusk)
		float star_weight = mw.z * 1.0 + mw.y * 0.18;
		if (star_weight > 0.02 && UV.y < 0.40) {
			vec2 grid = vec2(170.0, 68.0);
			vec2 cell = floor(UV * grid);
			vec2 fuv = fract(UV * grid) - 0.5;
			float rnd = hash21(cell);
			if (rnd > 0.948) {
				vec2 jitter = vec2(hash21(cell + 17.3), hash21(cell + 41.9)) - 0.5;
				float d_star = length(fuv - jitter * 0.58);
				float freq = (hash21(cell + 7.1) > 0.5) ? 1.0 : 2.0;
				float ph = hash21(cell + 91.2) * TAU_F;
				float tw = 0.48 + 0.52 * sin(t * OMEGA * freq + ph);
				float sz_s = mix(0.09, 0.18, hash21(cell + 3.7));
				float star = smoothstep(sz_s, 0.01, d_star) * tw * smoothstep(0.40, 0.08, UV.y) * (1.0 - ruin_occ);
				vec3 s_tint = mix(vec3(0.80, 0.90, 1.0), vec3(1.0, 0.94, 0.80), hash21(cell + 55.0));
				night_sky += s_tint * star * 0.92;
				dusk_sky += s_tint * star * 0.26;
			}
		}

		// Soft crescent moon & wide halo outside the UV.y < 0.40 star guard so halo fades smoothly with zero seam
		if (mw.z > 0.01) {
			vec2 d_moon = (UV - vec2(0.245, 0.115)) * vec2(2.625, 1.0);
			float m_dist = length(d_moon);
			float halo_fade = smoothstep(0.50, 0.22, UV.y);
			float moon_halo = (exp(-m_dist * m_dist * 42.0) * 0.28 + exp(-m_dist * m_dist * 11.0) * 0.10) * halo_fade;
			float moon_disc = smoothstep(0.028, 0.023, m_dist);
			float moon_cut = smoothstep(0.024, 0.019, length(d_moon - vec2(0.010, -0.005)));
			float crescent = clamp(moon_disc - moon_cut, 0.0, 1.0);
			night_sky += vec3(0.76, 0.86, 1.0) * moon_halo + vec3(0.95, 0.97, 1.0) * crescent * 0.88;
		}

		vec3 sky_col = day_sky * mw.x + dusk_sky * mw.y + night_sky * mw.z;

		// Subtle gliding distant stained-glass sparrow / high-altitude bird silhouettes (exact 4.0s gentle arc)
		float bird_vis = (mw.x * 0.65 + mw.y * 0.50 + mw.z * 0.08) * (1.0 - ruin_occ) * smoothstep(0.44, 0.22, UV.y);
		if (bird_vis > 0.02) {
			float b_sum = 0.0;
			vec2 b1 = vec2(0.305 + 0.014 * sin(t * OMEGA), 0.195 + 0.005 * cos(t * OMEGA));
			vec2 b2 = vec2(0.326 + 0.012 * sin(t * OMEGA + 0.9), 0.214 + 0.004 * cos(t * OMEGA + 1.1));
			vec2 b3 = vec2(0.455 + 0.010 * cos(t * OMEGA + 0.4), 0.168 + 0.003 * sin(t * OMEGA * 2.0));
			b_sum += bird_silhouette(UV, b1, 0.0068, t * OMEGA * 3.0);
			b_sum += bird_silhouette(UV, b2, 0.0054, t * OMEGA * 3.0 + 1.7);
			b_sum += bird_silhouette(UV, b3, 0.0044, t * OMEGA * 4.0 + 0.5);
			vec3 bird_col = mix(vec3(0.24, 0.22, 0.34), vec3(0.18, 0.28, 0.44), mw.x);
			sky_col = mix(sky_col, bird_col, clamp(b_sum, 0.0, 1.0) * bird_vis);
		}

		out_rgb = sky_col;
		out_a = max(out_a, m_sky);
	}

	// =========================================================================
	// 2) ROLLING SEA OF CLOUDS (G channel): parallax periodic billowing drift + 3-mood ridge lighting
	// =========================================================================
	if (m_cloud > 0.004) {
		float depth = clamp((UV.y - 0.46) / 0.54, 0.0, 1.0); // 0 = distant horizon clouds, 1 = near swirling below balcony
		// Gentle horizontal breathing warp that loops identically at t=0 and t=4.0s
		float wave_x = (sin(t * OMEGA + UV.y * 15.0 + UV.x * 7.5) * 0.62
			+ sin(t * OMEGA * 2.0 - UV.y * 26.0) * 0.38) * (0.0022 + 0.0042 * depth);
		float wave_y = cos(t * OMEGA + UV.x * 18.0 - UV.y * 10.0) * (0.0009 + 0.0018 * depth);
		vec2 sample_uv = clamp(UV + vec2(wave_x, wave_y), vec2(0.001), vec2(0.999));
		// Guard sample stays inside cloud mask so stone balcony edges NEVER bleed into billowing clouds!
		float s_mask = texture(sky_mask_tex, sample_uv).g;
		vec3 c_base = mix(base, texture(TEXTURE, sample_uv).rgb, smoothstep(0.25, 0.85, s_mask));
		float c_luma = dot(c_base, vec3(0.299, 0.587, 0.114));

		// Dual-layer seamless tileable rolling mist wisps flowing rightward across the sea of clouds
		vec2 per_far = vec2(8.0, 4.0);
		vec2 per_near = vec2(6.0, 3.0);
		float n_far = cloud_fbm(vec2(UV.x * per_far.x - phase * 1.0, UV.y * per_far.y * 1.4), per_far);
		float n_near = cloud_fbm(vec2(UV.x * per_near.x - phase * 2.0, UV.y * per_near.y * 1.2 + 1.3), per_near);
		float ridge_far = smoothstep(0.46, 0.78, n_far) * (1.0 - depth * 0.45);
		float ridge_near = smoothstep(0.48, 0.82, n_near) * (0.28 + 0.72 * depth);
		float billow = clamp(ridge_far * 0.55 + ridge_near * 0.65, 0.0, 1.0);

		// Normalized painted cloud ridge height (0 = deep trough, 1 = sunlit billow crest)
		float crest = clamp((c_luma - 0.24) / 0.40, 0.0, 1.0);

		// Daylight clouds: periwinkle shadow troughs -> luminous warm-ivory cloud crests
		vec3 day_cl = mix(vec3(0.45, 0.54, 0.72), vec3(0.92, 0.92, 0.93), crest);
		day_cl = mix(day_cl, vec3(0.98, 0.90, 0.76), (1.0 - depth) * 0.34);
		day_cl += vec3(0.11, 0.11, 0.10) * billow * (0.45 + 0.55 * crest);

		// Dusk clouds: painterly dusty violet-slate troughs -> warm rose-peach lit cloud tops
		vec3 dusk_cl = c_base * vec3(0.88, 0.85, 0.94);
		dusk_cl += vec3(0.12, 0.068, 0.058) * billow * (0.38 + 0.62 * crest) * (1.0 - depth * 0.38);
		dusk_cl += vec3(0.055, 0.058, 0.088) * ridge_near * 0.38;

		// StarryNight clouds: deep nocturnal indigo troughs -> cool moonlit silver-blue ridges
		vec3 night_cl = mix(vec3(0.085, 0.115, 0.22), vec3(0.29, 0.37, 0.54), crest);
		night_cl += vec3(0.09, 0.13, 0.21) * billow * (0.30 + 0.70 * crest);

		vec3 cloud_col = day_cl * mw.x + dusk_cl * mw.y + night_cl * mw.z;

		// Blend cleanly where sky & clouds meet along the misty horizon
		float w_mix = m_cloud / max(m_sky + m_cloud, 0.0001);
		out_rgb = mix(out_rgb, cloud_col, m_sky > 0.004 ? w_mix : 1.0);
		out_a = max(out_a, m_cloud);
	}

	// =========================================================================
	// 3) STAINED-GLASS LANCET WINDOWS (B channel): live 3-mood outdoor backlight
	// =========================================================================
	if (m_win > 0.004) {
		float shimmer = 0.94 + 0.06 * sin(t * OMEGA + UV.y * 18.0 + UV.x * 12.0);
		vec3 day_w = clamp(base * vec3(1.26, 1.24, 1.18) + vec3(0.08, 0.07, 0.04), vec3(0.0), vec3(1.0));
		vec3 dusk_w = clamp(base * vec3(1.10, 0.98, 0.96) + vec3(0.05, 0.02, 0.01), vec3(0.0), vec3(1.0));
		vec3 night_w = clamp(base * vec3(0.58, 0.68, 1.04) + vec3(0.02, 0.04, 0.09), vec3(0.0), vec3(1.0));
		vec3 win_col = (day_w * mw.x + dusk_w * mw.y + night_w * mw.z) * shimmer;
		out_rgb = mix(out_rgb, win_col, m_win);
		out_a = max(out_a, m_win);
	}

		// Serene Lights-Out settle (external sky dims gently ~20% to focus on calm quietude)
		if (lights_out > 0.001) {
			vec3 settled_sky = out_rgb * mix(vec3(0.76, 0.81, 0.90), vec3(0.72, 0.79, 0.92), mw.y + mw.z);
			out_rgb = mix(out_rgb, settled_sky, lights_out);
		}
	}

	COLOR = vec4(clamp(out_rgb, vec3(0.0), vec3(1.0)), clamp(out_a, 0.0, 1.0));
}
