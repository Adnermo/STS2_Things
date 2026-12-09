shader_type canvas_item;
render_mode unshaded;

// Lightweight steady-state full-world shader for Imagination Beast World 7 (35mm Realism North Atlantic ocean)
// when style_motion_mode == 7.0, style_full_world > 0.5, van_gogh_progress >= 0.995, and style_wave_active <= 0.001.
// Uses the exact uniform names and ocean simulation math of journey_corridor_lighting.gdshader with:
//   - Zero wave SDFs, zero Worlds 0..6, zero stone corridor pass, zero TEXTURE fetch (low VGPR pressure)
//   - Hardware bilinear 256x256 realism_noise_lut (1-tap cubic-smoothed value noise) with ALU vg_vnoise fallback
//   - Exact affine Porter-Duff dual-train swash evaluation (at most 2 evaluations instead of 4!)
//   - Active envelope gates on cliff impact plumes (impA/B), runoff rivulets (drainA/B), shelf breaker slap (rushA/B),
//     narrow swash lip/grit/meniscus bands, and lighthouse beam rain_mist cone envelope.

uniform float van_gogh_surge : hint_range(0.0, 1.0) = 0.0;
uniform sampler2D van_gogh_oil_corridor : hint_default_black, repeat_disable, filter_linear_mipmap;
uniform sampler2D van_gogh_corridor_flow : hint_default_black, repeat_disable, filter_linear;
uniform float van_gogh_has_tex = 0.0;
uniform sampler2D realism_noise_lut : hint_default_white, repeat_enable, filter_linear;
uniform float realism_has_noise_lut = 0.0;
uniform vec3 style_target_tint = vec3(1.0, 1.0, 1.0);
uniform float style_flow_speed : hint_range(0.0, 4.0) = 1.0;
uniform float time_sec = -1.0;
uniform float time_offset = 0.0;

float vg_hash21(vec2 p) {
	p = fract(p * vec2(123.34, 456.21));
	p += dot(p, p + 45.32);
	return fract(p.x * p.y);
}

float realism_vnoise(vec2 p) {
	if (realism_has_noise_lut > 0.5) {
		vec2 i = floor(p);
		vec2 f = fract(p);
		vec2 u = f * f * (3.0 - 2.0 * f);
		return texture(realism_noise_lut, (i + u + 0.5) * 0.00390625).r;
	}
	vec2 i = floor(p);
	vec2 f = fract(p);
	vec2 u = f * f * (3.0 - 2.0 * f);
	return mix(
		mix(vg_hash21(i), vg_hash21(i + vec2(1.0, 0.0)), u.x),
		mix(vg_hash21(i + vec2(0.0, 1.0)), vg_hash21(i + vec2(1.0, 1.0)), u.x),
		u.y);
}

// Asymmetric C1-wrap-safe swash & breaker envelope synchronized to NRealismTheatreStage.cs
float realism_swash_env(float p, out float rush, out float impact_pk, out float life) {
	float up = smoothstep(0.02, 0.24, p);
	float dn = 1.0 - smoothstep(0.30, 0.94, p);
	float e = clamp(up * dn, 0.0, 1.0);
	float env = (e > 0.0001) ? mix(e, sqrt(max(e, 0.00001)), 0.42) : 0.0;
	rush = smoothstep(0.02, 0.14, p) * (1.0 - smoothstep(0.16, 0.36, p));
	impact_pk = smoothstep(0.03, 0.13, p) * (1.0 - smoothstep(0.15, 0.34, p));
	life = smoothstep(0.01, 0.12, p) * (1.0 - smoothstep(0.72, 0.96, p));
	return env;
}

float realism_fbm2(vec2 p) {
	float v = realism_vnoise(p) * 0.64;
	p = vec2(p.x * 0.80 - p.y * 0.60, p.x * 0.60 + p.y * 0.80) * 2.04 + vec2(17.3, 31.7);
	v += realism_vnoise(p) * 0.36;
	return v;
}

float realism_fbm4(vec2 p) {
	float v = realism_vnoise(p) * 0.500;
	p = vec2(p.x * 0.80 - p.y * 0.60, p.x * 0.60 + p.y * 0.80) * 2.03 + vec2(13.7, 29.1);
	v += realism_vnoise(p) * 0.265;
	p = vec2(p.x * 0.80 - p.y * 0.60, p.x * 0.60 + p.y * 0.80) * 2.05 + vec2(41.2, 11.9);
	v += realism_vnoise(p) * 0.145;
	p = vec2(p.x * 0.80 - p.y * 0.60, p.x * 0.60 + p.y * 0.80) * 2.02 + vec2(7.9, 53.4);
	v += realism_vnoise(p) * 0.090;
	return v;
}

float realism_spume_web(vec2 p) {
	float n0 = 1.0 - abs(2.0 * realism_vnoise(p) - 1.0);
	vec2 p1 = vec2(p.x * 0.80 - p.y * 0.60, p.x * 0.60 + p.y * 0.80) * 2.18 + vec2(19.4, 8.6);
	float n1 = 1.0 - abs(2.0 * realism_vnoise(p1) - 1.0);
	return clamp(n0 * n0 * 0.58 + (n0 * n1) * 0.42, 0.0, 1.0);
}

float realism_spire_guard(vec2 p) {
	return smoothstep(0.270, 0.281, p.x) * (1.0 - smoothstep(0.301, 0.312, p.x))
	     * smoothstep(0.042, 0.055, p.y) * (1.0 - smoothstep(0.081, 0.096, p.y));
}

float realism_fresnel_beam_eval(float along, float perp, float abs_sx, float rain_mist, out float halo_val) {
	float reach_k = 1.02 / max(abs_sx, 0.34);
	float start_fade = smoothstep(0.008, 0.044, along);
	float core_w = 0.011 + along * 0.088;
	float core_u = perp / core_w;
	float core = exp(-(core_u * core_u) * 1.95) * exp(-along * reach_k * 0.92) * start_fade * rain_mist;
	float halo_w = 0.024 + along * 0.225;
	float halo_u = perp / halo_w;
	halo_val = exp(-(halo_u * halo_u) * 1.25) * exp(-along * reach_k * 1.24) * start_fade * (0.72 + 0.28 * rain_mist);
	return core;
}

// Evaluates one swash train as an exact scalar-transmittance affine Porter-Duff operator:
//   output_col = out_k * input_col + out_p
// so both B-over-A and A-over-B composite orders can be blended from a single evaluation per train!
float realism_eval_swash_train(
	vec2 uv,
	vec3 style_tint,
	float spd_t,
	float surge,
	float on_shelf,
	float front_y,
	float env,
	float reach_max,
	float rush,
	float retreat,
	float life,
	float seed_off,
	float strength,
	out float out_k,
	out vec3 out_p
) {
	out_k = 1.0;
	out_p = vec3(0.0);
	if (life <= 0.002 || on_shelf <= 0.002) {
		return 0.0;
	}
	float d = front_y - uv.y;
	if (d < -0.0055) {
		return 0.0;
	}

	float sh_ahead = smoothstep(-0.0046, -0.0012, d) * (1.0 - smoothstep(-0.0008, 0.0012, d))
	               * life * on_shelf * (0.45 + 0.55 * rush);
	float k = 1.0 - sh_ahead * 0.28 * strength;
	vec3 p = vec3(0.0);

	float sm = smoothstep(-0.0016, 0.0022, d) * on_shelf * life;
	if (sm <= 0.001) {
		out_k = k;
		return 0.0;
	}

	vec2 refr_uv = clamp(
		uv + vec2(
			sin(uv.y * 240.0 + spd_t * 4.2 + seed_off) * 0.00085,
			clamp(d * 0.10 - rush * 0.0022, -0.0035, 0.0035)
		),
		vec2(0.001),
		vec2(0.999)
	);
	vec3 under_col = texture(van_gogh_oil_corridor, refr_uv).rgb * style_tint * 0.78;

	float body_span = max(reach_max * max(env, 0.16), 0.008);
	float body_grad = clamp(d / body_span, 0.0, 1.0);
	float sheet_rip = realism_vnoise(vec2(uv.x * 64.0 + spd_t * 0.95 + seed_off, (uv.y - env * reach_max * 0.65) * 155.0));
	vec3 water_tint = mix(
		vec3(0.265, 0.358, 0.364),
		vec3(0.470, 0.545, 0.560),
		smoothstep(0.14, 0.86, body_grad * 0.62 + sheet_rip * 0.46)
	) * style_tint;
	vec3 sheet_base = mix(under_col, water_tint, clamp(0.40 + 0.34 * body_grad + 0.18 * rush, 0.0, 0.85));
	float thin_film = retreat * (1.0 - body_grad * 0.55) * (0.55 + 0.45 * smoothstep(0.22, 0.78, sheet_rip));
	sheet_base = mix(sheet_base, vec3(0.635, 0.700, 0.725) * style_tint, clamp(thin_film * 0.36, 0.0, 0.38));
	float water_alpha = clamp(sm * (0.28 + 0.34 * env + 0.16 * rush) * strength, 0.0, 0.78);
	float inv_wa = 1.0 - water_alpha;
	k *= inv_wa;
	p = p * inv_wa + sheet_base * water_alpha;

	vec2 web_warp = vec2(
		realism_fbm2(vec2(uv.x * 26.0 + seed_off, uv.y * 54.0 - spd_t * 0.22)) - 0.5,
		realism_fbm2(vec2(uv.x * 32.0 + seed_off + 9.1, uv.y * 62.0 + spd_t * 0.18)) - 0.5
	);
	float drain_stretch = 1.0 - 0.34 * retreat;
	vec2 web_uv = vec2(
		uv.x * 68.0 + spd_t * 0.26 + seed_off + web_warp.x * 1.55,
		(uv.y - env * reach_max * 0.74) * 172.0 * drain_stretch + web_warp.y * 1.15
	);
	float fweb = realism_spume_web(web_uv);
	float fweb_hi = realism_spume_web(web_uv * 2.15 + vec2(4.7, -2.9));
	float fweb2 = realism_vnoise(web_uv * 2.65 + vec2(5.3, 1.7));
	float perf_cell = smoothstep(0.28 + 0.18 * retreat, 0.78, fweb * 0.58 + fweb_hi * 0.42);
	float trail_fade = 0.45 + 0.55 * (1.0 - smoothstep(0.004, max(reach_max * 0.96, 0.012), d));
	float web_lo = 0.40 - 0.14 * rush - 0.08 * surge;
	float web_cov = smoothstep(web_lo, 0.80, fweb * 0.56 + fweb_hi * 0.24 + fweb2 * 0.32) * (0.38 + 0.62 * perf_cell);
	float trail_amt = clamp(sm * web_cov * trail_fade * (0.34 + 0.44 * rush + 0.24 * env) * strength, 0.0, 0.82);
	float inv_ta = 1.0 - trail_amt;
	k *= inv_ta;
	p = p * inv_ta + (vec3(0.755, 0.805, 0.822) * style_tint) * trail_amt;

	if (retreat > 0.01) {
		vec2 dr_uv = vec2(uv.x * 195.0 + seed_off + web_warp.x * 2.2, (uv.y + spd_t * 0.018) * 76.0);
		float dr_fil = realism_spume_web(dr_uv);
		float dr_speck = realism_vnoise(vec2(uv.x * 310.0 + seed_off, (uv.y + spd_t * 0.024) * 145.0));
		float dr_amt = clamp(
			sm * retreat * smoothstep(0.56, 0.88, dr_fil * 0.65 + dr_speck * 0.35)
			* trail_fade * (1.0 - trail_amt * 0.55) * 0.40 * strength,
			0.0,
			0.46
		);
		float inv_da = 1.0 - dr_amt;
		k *= inv_da;
		p = p * inv_da + (vec3(0.805, 0.850, 0.868) * style_tint) * dr_amt;
	}

	float lip_amt = 0.0;
	if (d < 0.0135) {
		float lip_jit = realism_vnoise(vec2(uv.x * 92.0 - spd_t * 0.36 + seed_off, 9.2));
		float lip_w = 0.0058 + 0.0074 * (0.35 + 0.65 * rush) * (0.58 + 0.42 * lip_jit);
		float lip_band = smoothstep(-0.0012, 0.0018, d) * (1.0 - smoothstep(lip_w * 0.30, lip_w, d));
		if (lip_band > 0.0001) {
			float lip_lace = smoothstep(0.16, 0.68, fweb * 0.50 + fweb_hi * 0.22 + fweb2 * 0.42 + rush * 0.24);
			lip_amt = clamp(lip_band * lip_lace * on_shelf * life * (0.52 + 0.48 * rush + 0.18 * env + 0.14 * surge) * strength, 0.0, 0.94);
			float inv_la = 1.0 - lip_amt;
			k *= inv_la;
			p = p * inv_la + (vec3(0.875, 0.908, 0.925) * style_tint) * lip_amt;
		}
	}

	float grit_band = smoothstep(0.0008, 0.0026, d) * (1.0 - smoothstep(0.0055, 0.0125, d));
	if (grit_band > 0.0001) {
		float grit_n = realism_vnoise(vec2(uv.x * 340.0 + web_warp.x * 3.0 + seed_off, (uv.y - env * reach_max * 0.72) * 380.0));
		float grit_amt = clamp(grit_band * smoothstep(0.60, 0.88, grit_n) * on_shelf * life * (0.50 + 0.45 * rush) * strength, 0.0, 0.72);
		float inv_ga = 1.0 - grit_amt;
		k *= inv_ga;
		p = p * inv_ga + (vec3(0.910, 0.938, 0.952) * style_tint) * grit_amt;
	}

	float meniscus_amt = 0.0;
	float meniscus_band = smoothstep(-0.0005, 0.0007, d) * (1.0 - smoothstep(0.0012, 0.0026, d));
	if (meniscus_band > 0.0001) {
		float bead_n = realism_vnoise(vec2(uv.x * 260.0 + seed_off - spd_t * 0.42, uv.y * 320.0));
		float bead_n2 = realism_vnoise(vec2(uv.x * 420.0 + seed_off * 1.7 + spd_t * 0.25, 14.6));
		float meniscus_bead = smoothstep(0.24 - 0.12 * rush, 0.76, bead_n * 0.60 + bead_n2 * 0.40 + 0.16 * rush);
		meniscus_amt = clamp(meniscus_band * meniscus_bead * on_shelf * life * (0.72 + 0.28 * rush + 0.15 * retreat) * strength, 0.0, 0.96);
		float inv_ma = 1.0 - meniscus_amt;
		k *= inv_ma;
		p = p * inv_ma + (vec3(0.935, 0.956, 0.968) * style_tint) * meniscus_amt;
	}

	out_k = k;
	out_p = p;
	return water_alpha * (1.0 - max(lip_amt, meniscus_amt) * 0.65);
}

void fragment() {
	if (van_gogh_has_tex <= 0.5) {
		COLOR = vec4(0.0, 0.0, 0.0, 1.0);
	} else {
	vec2 uv = UV;
	vec3 style_tint = style_target_tint;
	float t = (time_sec >= 0.0 ? time_sec : TIME) + time_offset;
	float surge = clamp(van_gogh_surge, 0.0, 1.0);
	float spd_t = t * style_flow_speed;
	float ui_bottom_calm = 1.0 - smoothstep(0.84, 0.98, uv.y) * 0.24;

	vec4 fs = texture(van_gogh_corridor_flow, uv);
	float ocean_mask = fs.r;
	float cliff_impact = fs.g;
	float paint_order = fs.a;

	const float ocean_top_y = 0.3726;
	const float shelf_y = 0.5406;
	const vec2 lh_pos = vec2(0.2907, 0.1120);
	const float SWELL_PERIOD = 4.20;
	const float OBLIQUE_K = 0.52;

	float sky_mask = 1.0 - smoothstep(ocean_top_y - 0.022, ocean_top_y + 0.012, uv.y);
	float shelf_mask = smoothstep(shelf_y - 0.006, shelf_y + 0.014, uv.y);
	float shelf_depth = clamp((uv.y - shelf_y) / (1.0 - shelf_y), 0.0, 1.0);

	float boss_box = smoothstep(0.48, 0.54, uv.x) * (1.0 - smoothstep(0.83, 0.89, uv.x))
	               * smoothstep(0.18, 0.24, uv.y) * (1.0 - smoothstep(0.57, 0.63, uv.y));
	float hp_bar_calm = 1.0 - smoothstep(0.652, 0.680, uv.y) * (1.0 - smoothstep(0.785, 0.818, uv.y)) * 0.76;

	float spire_guard = smoothstep(0.274, 0.283, uv.x) * (1.0 - smoothstep(0.299, 0.308, uv.x))
	                  * smoothstep(0.044, 0.056, uv.y) * (1.0 - smoothstep(0.080, 0.095, uv.y));
	float rock_lock = clamp(max(fs.b, spire_guard), 0.0, 1.0);
	float cliff_interior_calm = 1.0 - (1.0 - smoothstep(0.32, 0.38, uv.x)) * smoothstep(0.21, 0.26, uv.y);

	float beam_theta = spd_t * (TAU / 7.5);
	float beam_sx = sin(beam_theta);
	float beam_cz = cos(beam_theta);
	float facing_flare = smoothstep(-0.18, 0.96, beam_cz);
	float counter_flare = smoothstep(-0.18, 0.96, -beam_cz);

	float lt_mod = mod(spd_t, SWELL_PERIOD * 3.0);
	float lt_u1 = (lt_mod - 3.14) / 0.095;
	float lt_u2 = (lt_mod - 3.48) / 0.155;
	float lt_flash = clamp(exp(-(lt_u1 * lt_u1)) * 0.74 + exp(-(lt_u2 * lt_u2)), 0.0, 1.0)
	               * smoothstep(2.65, 2.95, lt_mod) * (1.0 - smoothstep(3.92, 4.18, lt_mod));

	vec2 uv_off = vec2(0.0);
	if (uv.y > 0.585) {
		float low_calm = smoothstep(0.585, 0.635, uv.y) * (1.0 - smoothstep(0.70, 0.98, shelf_depth) * 0.45) * (0.35 + 0.65 * hp_bar_calm);
		float r_n = realism_vnoise(vec2(uv.x * 42.0 - spd_t * 2.15 + uv.y * 18.0, uv.y * 108.0 + spd_t * 0.95)) - 0.5;
		float r_n2 = realism_vnoise(vec2(uv.x * 74.0 - spd_t * 2.85 - uv.y * 22.0 + 7.3, uv.y * 156.0 + spd_t * 1.25)) - 0.5;
		uv_off += vec2((r_n * 0.65 + r_n2 * 0.35) * 0.00048, (r_n * 0.45 - r_n2 * 0.55) * 0.00038) * low_calm;
	}

	vec2 sample_uv = clamp(uv + uv_off, vec2(0.001), vec2(0.999));
	vec3 col = texture(van_gogh_oil_corridor, sample_uv).rgb * style_tint;

	if (sky_mask > 0.005 && rock_lock < 0.98) {
		float cl_w = sky_mask * (1.0 - rock_lock) * (1.0 - rock_lock) * cliff_interior_calm * (1.0 - ocean_mask);
		if (cl_w > 0.002) {
			float alt_par = mix(1.16, 0.52, clamp(uv.y / ocean_top_y, 0.0, 1.0));
			const float CLOUD_PERIOD = 6.30;
			const float DRIFT_SPAN = 0.0125;
			float c_ph0 = fract(spd_t / CLOUD_PERIOD);
			float c_ph1 = fract(c_ph0 + 0.5);
			float c_w0 = 0.5 - 0.5 * cos(c_ph0 * TAU);
			float c_w1 = 1.0 - c_w0;
			float sway_y = sin(spd_t * 0.36 + uv.x * 6.5) * 0.00048 * alt_par;
			float span_x = DRIFT_SPAN * alt_par;
			vec2 c_uv0 = clamp(uv + vec2(-(c_ph0 - 0.5) * span_x, -(c_ph0 - 0.5) * 0.0010 * alt_par + sway_y), vec2(0.001), vec2(0.999));
			vec2 c_uv1 = clamp(uv + vec2(-(c_ph1 - 0.5) * span_x, -(c_ph1 - 0.5) * 0.0010 * alt_par + sway_y), vec2(0.001), vec2(0.999));
			vec4 f0 = texture(van_gogh_corridor_flow, c_uv0);
			vec4 f1 = texture(van_gogh_corridor_flow, c_uv1);
			float ok0 = (1.0 - clamp(max(max(f0.b, f0.r), realism_spire_guard(c_uv0)), 0.0, 1.0))
			          * (1.0 - smoothstep(ocean_top_y - 0.012, ocean_top_y + 0.004, c_uv0.y));
			float ok1 = (1.0 - clamp(max(max(f1.b, f1.r), realism_spire_guard(c_uv1)), 0.0, 1.0))
			          * (1.0 - smoothstep(ocean_top_y - 0.012, ocean_top_y + 0.004, c_uv1.y));
			vec3 base_sky = col;
			vec3 tap0 = mix(base_sky, texture(van_gogh_oil_corridor, c_uv0).rgb * style_tint, ok0);
			vec3 tap1 = mix(base_sky, texture(van_gogh_oil_corridor, c_uv1).rgb * style_tint, ok1);
			col = mix(base_sky, tap0 * c_w0 + tap1 * c_w1, cl_w);

			float cl_macro = realism_fbm2(vec2(uv.x * 5.4 - spd_t * 0.095 * alt_par, uv.y * 6.8 + spd_t * 0.010 + 1.4));
			float cl_detail = realism_fbm2(vec2(uv.x * 11.5 - spd_t * 0.165 * alt_par + 4.7, uv.y * 9.6 - 0.8));
			float cl_signed = cl_macro * 0.66 + cl_detail * 0.34 - 0.50;
			vec3 cl_tint = (cl_signed >= 0.0) ? vec3(0.88, 0.92, 0.96) : vec3(0.95, 0.89, 0.82);
			vec3 sky_sh = max(vec3(1.0) - col * 0.62, vec3(0.14));
			col += cl_tint * style_tint * sky_sh * (cl_signed * 0.104 * cl_w);

			float virga_band = smoothstep(0.14, 0.28, uv.y) * (1.0 - smoothstep(ocean_top_y - 0.018, ocean_top_y + 0.006, uv.y));
			if (virga_band > 0.005) {
				float virga_n = realism_fbm2(vec2((uv.x - uv.y * 0.28) * 18.0 - spd_t * 0.26, uv.y * 4.2 + spd_t * 0.12));
				col -= vec3(0.10, 0.11, 0.12) * style_tint * (smoothstep(0.52, 0.88, virga_n) * virga_band * cl_w * 0.15);
			}

			if (lt_flash > 0.002 && uv.y < 0.30) {
				vec2 lt_d1 = (uv - vec2(0.66, 0.105)) * vec2(1.0 / 0.145, 1.0 / 0.088);
				vec2 lt_d2 = (uv - vec2(0.75, 0.122)) * vec2(1.0 / 0.125, 1.0 / 0.075);
				float lt_blob = exp(-dot(lt_d1, lt_d1)) * 0.82 + exp(-dot(lt_d2, lt_d2)) * 0.68;
				float lt_ceil = 1.0 - smoothstep(0.19, 0.295, uv.y);
				float lt_cloud = realism_fbm2(vec2(uv.x * 9.5 - spd_t * 0.08 + 3.1, uv.y * 12.0 + 2.2));
				float lt_crevice = smoothstep(0.24, 0.78, lt_cloud);
				float lt_val = clamp(lt_blob * (0.42 + 0.58 * lt_crevice), 0.0, 1.0)
				             * lt_ceil * cl_w * (1.0 - boss_box * 0.92) * lt_flash;
				vec3 lt_sh = max(vec3(1.0) - col * 0.62, vec3(0.14));
				col += vec3(0.78, 0.87, 1.00) * style_tint * lt_sh * (lt_val * 0.108);
			}
		}
	}

	// 1. Perspective-correct marching North Atlantic ocean
	if (ocean_mask > 0.005) {
		float sea_v = clamp((uv.y - ocean_top_y) / (shelf_y - ocean_top_y), 0.0, 1.0);
		float z_depth = 1.0 / (sea_v + 0.095);
		float z_rel = z_depth - 0.913242;
		float aa_near = smoothstep(0.0, 0.14, sea_v);
		float hor_damp = smoothstep(0.0, 0.16, sea_v);
		float aa_fine = smoothstep(0.05, 0.30, sea_v);
		float aa_cap = smoothstep(0.14, 0.44, sea_v);

		float persp_x = (uv.x - 0.5) * 2.133333 * (z_depth * 0.58 + 0.72);
		float persp_z = z_depth;

		float warp_lo = realism_fbm2(vec2(uv.x * 7.5 + spd_t * 0.14, z_rel * 0.42 + spd_t * 0.10)) - 0.5;
		float warp_hi = realism_fbm2(vec2(persp_x * 3.8 + spd_t * 0.38, persp_z * 1.35 + spd_t * 0.24)) - 0.5;
		float warp1 = warp_lo * 0.72 + warp_hi * 0.58;
		float warp2 = realism_fbm2(vec2(persp_x * 4.4 - spd_t * 0.28 + 9.4, persp_z * 1.55 + spd_t * 0.30)) - 0.5;
		float rim_lock = 1.0 - smoothstep(0.86, 1.0, sea_v) * 0.50;

		float swell_steep = 0.50 + 0.14 * surge;
		float phi1 = (z_rel * 0.85 + spd_t / SWELL_PERIOD - (1.0 - uv.x) * OBLIQUE_K + warp1 * 0.32 * rim_lock) * TAU;
		float ph1_w = phi1 + swell_steep * sin(phi1);
		float s1 = sin(ph1_w);
		float h1 = 0.5 + 0.5 * s1;
		float d1 = cos(ph1_w) * (1.0 + swell_steep * cos(phi1));

		float phi1b = (z_rel * 0.90 + spd_t / SWELL_PERIOD + 0.50 - (1.0 - uv.x) * 0.44 + 0.08 * sin(uv.x * 7.5) + warp2 * 0.26 * rim_lock) * TAU;
		float ph1b_w = phi1b + 0.44 * sin(phi1b);
		float h1b = 0.5 + 0.5 * sin(ph1b_w);
		float d1b = cos(ph1b_w) * (1.0 + 0.44 * cos(phi1b));
		float b_wt = 0.26 * smoothstep(0.16, 0.82, sea_v);

		float phi2 = (z_rel * 1.32 + spd_t / 2.95 + uv.x * 0.58 + warp2 * 0.42) * TAU;
		float ph2_w = phi2 + 0.40 * sin(phi2);
		float h2 = 0.5 + 0.5 * sin(ph2_w);
		float d2 = cos(ph2_w) * (1.0 + 0.40 * cos(phi2));

		float phi3 = (z_rel * 2.45 + spd_t / 1.85 - (1.0 - uv.x) * 1.65 + warp_hi * 0.85) * TAU;
		float ph3_w = phi3 + 0.36 * sin(phi3);
		float h3 = 0.5 + 0.5 * sin(ph3_w);
		float d3 = cos(ph3_w) * (1.0 + 0.36 * cos(phi3));

		vec2 chop_uv_a = vec2(persp_x * 9.2 + spd_t * 1.35, persp_z * 5.8 + spd_t * 0.82);
		vec2 chop_uv_b = vec2(persp_x * 15.5 - spd_t * 0.92 + 6.4, persp_z * 9.4 + spd_t * 1.18);
		float chop_a = realism_fbm4(chop_uv_a);
		float chop_b = realism_fbm4(chop_uv_b);
		float chop = chop_a * 0.58 + chop_b * 0.42;

		float chop_dz = (realism_fbm2(chop_uv_a + vec2(0.0, 0.16)) - realism_fbm2(chop_uv_a - vec2(0.0, 0.16))) * 1.45
		              + (realism_vnoise(chop_uv_b + vec2(0.0, 0.24)) - realism_vnoise(chop_uv_b - vec2(0.0, 0.24))) * 0.95;
		float chop_dx = (realism_vnoise(chop_uv_a + vec2(0.22, 0.0)) - realism_vnoise(chop_uv_a - vec2(0.22, 0.0))) * 0.55;
		float pyr_peak = (1.0 - abs(2.0 * chop_a - 1.0)) * 0.55 + (1.0 - abs(2.0 * chop_b - 1.0)) * 0.45;

		float wave_h_raw = clamp(
			h1 * 0.44 + h1b * b_wt + h2 * 0.24 + h3 * 0.16 * aa_near
			+ (chop - 0.5) * 0.56 * (0.40 + 0.60 * aa_near),
			0.0,
			1.0
		);
		float wave_h = mix(0.50, wave_h_raw, 0.22 + 0.78 * hor_damp);
		float slope_z = (d1 * 0.56 + d1b * (b_wt * 0.85) + d2 * 0.26 + d3 * 0.20 * aa_near
		              + (chop_dz + chop_dx * 0.40) * (0.35 + 0.65 * aa_near)) * (0.18 + 0.82 * hor_damp);

		float front_face = smoothstep(0.02, 0.82, slope_z);
		float trough_dark = (1.0 - smoothstep(0.10, 0.54, wave_h)) * (0.48 + 0.52 * front_face);
		float back_slope = smoothstep(0.05, 0.78, -slope_z);
		float horiz_fres = (1.0 - sea_v) * 0.30 * (1.0 - front_face * 0.78);
		float fresnel = clamp(horiz_fres + back_slope * (0.62 + 0.14 * (1.0 - sea_v)), 0.0, 1.0);

		vec3 c_trough  = vec3(0.088, 0.145, 0.146) * style_tint;
		vec3 c_mid     = vec3(0.240, 0.328, 0.326) * style_tint;
		vec3 c_sky     = vec3(0.515, 0.585, 0.598) * style_tint;
		vec3 c_foam_sh = vec3(0.570, 0.640, 0.670) * style_tint;
		vec3 c_spume   = vec3(0.655, 0.715, 0.728) * style_tint;
		vec3 c_foam    = vec3(0.845, 0.885, 0.905) * style_tint;

		float hor_x = clamp(max(uv.x, 0.455), 0.002, 0.998);
		vec3 hor_sky = texture(van_gogh_oil_corridor, vec2(hor_x, ocean_top_y - 0.012)).rgb * style_tint;
		vec3 sky_refl_col = mix(c_sky, hor_sky, 0.44 * smoothstep(0.36, 0.56, uv.x));

		vec3 sea_col = mix(c_mid, c_trough, clamp(front_face * 0.86 + trough_dark * 0.54, 0.0, 1.0));
		float curl_slope = max(d1, d1b * 0.75);
		float crest_trans = smoothstep(0.46, 0.84, wave_h) * smoothstep(-0.08, 0.62, curl_slope)
		                  * (1.0 - back_slope * 0.55) * (0.35 + 0.65 * sea_v) * hor_damp;
		sea_col = mix(sea_col, vec3(0.165, 0.365, 0.345) * style_tint, crest_trans * 0.54);
		float facet_sheen = fresnel * (0.46 + 0.38 * smoothstep(0.38, 0.78, chop));
		sea_col = mix(sea_col, sky_refl_col, clamp(facet_sheen, 0.0, 0.86));

		vec2 spume_uv = vec2(persp_x * 11.2 + spd_t * 0.72, persp_z * 7.8 + spd_t * 0.38);
		float web_coarse = realism_spume_web(spume_uv + vec2(warp_hi * 1.45, warp_lo * 0.95));
		float lacy_web = web_coarse;
		if (aa_fine > 0.01) {
			float web_fine = realism_spume_web(spume_uv * 2.15 + vec2(spd_t * 0.45, -spd_t * 0.22));
			lacy_web = mix(web_coarse, web_coarse * 0.52 + web_fine * 0.48, aa_fine);
		}

		float shallow_bay = clamp((1.0 - smoothstep(0.28, 0.56, uv.x)) * 0.72 + cliff_impact * 0.62, 0.0, 1.0);
		float surf_shoal = smoothstep(0.50, 0.98, sea_v) * 0.32;
		float far_calm = 1.0 - smoothstep(0.10, 0.46, sea_v);

		float patch_env = realism_fbm2(vec2(persp_x * 3.1 + spd_t * 0.32 + 2.7, persp_z * 1.9 + spd_t * 0.22));
		float patch_hi = realism_fbm4(vec2(persp_x * 14.0 + spd_t * 1.05, persp_z * 8.6 + spd_t * 0.68));

		float spume_lo = 0.42 - 0.22 * shallow_bay - 0.10 * surf_shoal - 0.09 * surge + 0.08 * far_calm;
		float spume_gate = smoothstep(spume_lo, 0.82, wave_h * 0.48 + patch_env * 0.34 + chop * 0.28);
		float web_thr = 0.36 - 0.14 * shallow_bay;
		float spume_amt = clamp(
			smoothstep(web_thr, 0.80, lacy_web)
			* (0.18 + 0.82 * spume_gate)
			* (0.42 + 0.52 * shallow_bay + 0.26 * surf_shoal + 0.24 * surge)
			* (0.32 + 0.68 * aa_near),
			0.0,
			0.90
		);
		sea_col = mix(sea_col, c_spume, spume_amt);

		float cp_lo = 0.24 - 0.16 * shallow_bay - 0.10 * surge + 0.14 * far_calm;
		float crest_patch = smoothstep(cp_lo, 0.74, patch_env * 0.62 + patch_hi * 0.52);
		float far_cap_fade = mix(1.0, 0.42, far_calm * (1.0 - shallow_bay * 0.75));
		float c1_lo = 0.60 - 0.18 * shallow_bay - 0.10 * surf_shoal - 0.10 * surge + 0.08 * far_calm;
		float c1b_lo = 0.66 - 0.16 * shallow_bay - 0.08 * surge;
		float c2_lo = 0.68 - 0.14 * shallow_bay - 0.08 * surge + 0.06 * far_calm;
		float cc_lo = 0.76 - 0.12 * shallow_bay - 0.08 * surge + 0.05 * far_calm;

		float crest1 = smoothstep(c1_lo, 0.92, h1 * 0.64 + patch_hi * 0.46) * smoothstep(-0.32, 0.55, d1)
		             * (0.24 + 0.76 * crest_patch) * far_cap_fade;
		float crest1b = smoothstep(c1b_lo, 0.94, h1b * 0.62 + patch_hi * 0.46) * smoothstep(-0.24, 0.58, d1b)
		              * (b_wt * 2.6) * (0.24 + 0.76 * crest_patch);
		float crest2 = smoothstep(c2_lo, 0.95, h2 * 0.54 + h3 * 0.26 + pyr_peak * 0.36)
		             * smoothstep(-0.18, 0.62, d2 + chop_dz * 0.35) * crest_patch;
		float chop_cap = smoothstep(cc_lo, 0.96, chop_a * 0.44 + chop_b * 0.36 + h1 * 0.26 + h3 * 0.18)
		               * smoothstep(0.05, 0.55, chop_dz) * aa_near;

		float whitecap_raw = max(max(crest1, crest1b), max(crest2 * 0.80, chop_cap * 0.82));
		float whitecap = smoothstep(0.22, 0.68, whitecap_raw * (0.55 + 0.70 * lacy_web + 0.25 * patch_hi))
		               * (0.28 + 0.72 * aa_near);

		float cap_shade = smoothstep(0.16, 0.52, whitecap_raw) * (1.0 - whitecap) * front_face;
		sea_col *= 1.0 - cap_shade * 0.26;
		float foam_lit = clamp(
			smoothstep(0.24, 0.80, whitecap * (0.68 + 0.36 * patch_hi)) * (1.0 - front_face * 0.48) + back_slope * 0.32,
			0.0,
			1.0
		);
		vec3 foam_tint = mix(c_foam_sh, c_spume, smoothstep(0.05, 0.48, foam_lit));
		foam_tint = mix(foam_tint, c_foam, smoothstep(0.42, 0.88, foam_lit));
		sea_col = mix(sea_col, foam_tint, clamp(whitecap * (0.86 + 0.14 * shallow_bay + 0.14 * surge), 0.0, 0.96));

		float phi1_up = phi1 - (0.034 * OBLIQUE_K) * TAU;
		float h1_up = 0.5 + 0.5 * sin(phi1_up + swell_steep * sin(phi1_up));
		float spindrift_src = max(
			smoothstep(0.32, 0.82, max(crest1, crest1b)),
			smoothstep(0.76, 0.97, h1_up) * crest_patch * far_cap_fade * 0.72
		);
		if (spindrift_src > 0.005) {
			vec2 spin_uv = vec2(persp_x * 6.2 - spd_t * 2.45, (persp_z - persp_x * 0.14) * 34.0 + spd_t * 0.42);
			float spin_str = realism_fbm2(spin_uv);
			float spin_hi = realism_vnoise(vec2(persp_x * 14.5 - spd_t * 3.80, (persp_z - persp_x * 0.14) * 58.0));
			float spin_fil = smoothstep(0.46, 0.88, spin_str * 0.65 + spin_hi * 0.35);
			float spindrift = spindrift_src * spin_fil * (0.28 + 0.72 * aa_near) * (1.0 - whitecap * 0.55)
			                * (1.0 - boss_box * 0.58) * (0.32 + 0.16 * surge);
			sea_col = mix(sea_col, vec3(0.790, 0.845, 0.870) * style_tint, clamp(spindrift, 0.0, 0.42));
		}

		float micro_grain = realism_fbm2(vec2(persp_x * 28.0 + spd_t * 1.85, persp_z * 20.0 + spd_t * 1.15));
		float micro_mod = mix(1.0, 0.90 + 0.20 * micro_grain, aa_fine * (1.0 - whitecap * 0.50));
		sea_col *= micro_mod;
		if (aa_cap > 0.002) {
			vec2 cap_uv = vec2(persp_x * 26.0 - spd_t * 2.15, persp_z * 38.0 + spd_t * 1.45);
			float cap_n0 = realism_fbm2(cap_uv + vec2(chop_dx * 0.85, chop_dz * 0.65));
			float cap_dz = realism_vnoise(cap_uv + vec2(0.0, 0.28)) - realism_vnoise(cap_uv - vec2(0.0, 0.28));
			float cap_dx = realism_vnoise(cap_uv * 1.35 + vec2(0.26, 0.0)) - realism_vnoise(cap_uv * 1.35 - vec2(0.26, 0.0));
			float cap_relief = (cap_n0 - 0.5) * 0.18 + cap_dz * 0.16;
			sea_col *= 1.0 + cap_relief * aa_cap * (1.0 - whitecap * 0.62);
			float cap_tilt = smoothstep(0.24, 0.66, -cap_dz * 1.15 + cap_dx * 0.45 + (cap_n0 - 0.5) * 0.55);
			float cap_spark = cap_tilt * cap_tilt * (0.28 + 0.72 * back_slope) * aa_cap * (1.0 - whitecap * 0.80);
			sea_col = mix(sea_col, sky_refl_col * 1.14, clamp(cap_spark * 0.34, 0.0, 0.36));
		}

		float beam_w_denom = 0.095 + (1.0 - sea_v) * 0.12;
		float sweep_x_p = clamp(lh_pos.x + beam_sx * 0.58, 0.05, 0.96);
		float sweep_dx_p = (uv.x - sweep_x_p) / beam_w_denom;
		float sweep_glint_p = exp(-(sweep_dx_p * sweep_dx_p)) * smoothstep(0.08, 0.72, beam_sx);
		float sweep_x_c = clamp(lh_pos.x - beam_sx * 0.58, 0.05, 0.96);
		float sweep_dx_c = (uv.x - sweep_x_c) / beam_w_denom;
		float sweep_glint_c = exp(-(sweep_dx_c * sweep_dx_c)) * smoothstep(0.08, 0.72, -beam_sx) * 0.45;
		float sweep_glint = (sweep_glint_p + sweep_glint_c) * smoothstep(0.32, 0.46, uv.x);
		float bay_dx = (uv.x - lh_pos.x) / (0.055 + sea_v * 0.045);
		float bay_glint = exp(-(bay_dx * bay_dx)) * (facing_flare + counter_flare * 0.42) * smoothstep(0.42, 0.92, sea_v);
		float facet_spec = smoothstep(0.42, 0.86, back_slope * 0.62 + chop * 0.56) * (1.0 - whitecap * 0.45);
		sea_col += vec3(1.00, 0.77, 0.40) * style_tint * (sweep_glint * 0.115 + bay_glint * 0.14) * facet_spec * (1.0 + 0.35 * surge);

		if (lt_flash > 0.002) {
			float lt_sea_x = smoothstep(0.38, 0.68, uv.x);
			float lt_sea_z = 1.0 - smoothstep(0.06, 0.68, sea_v);
			float lt_sea_b = lt_flash * lt_sea_x * (0.35 + 0.65 * lt_sea_z) * back_slope
			               * (1.0 - whitecap * 0.55) * (1.0 - boss_box * 0.45);
			sea_col += vec3(0.76, 0.86, 1.00) * style_tint * (lt_sea_b * 0.032);
		}

		float open_horizon = smoothstep(0.38, 0.48, uv.x);
		float atmo_haze = (1.0 - smoothstep(0.0, 0.38, sea_v)) * open_horizon;
		float hor_mist = (1.0 - smoothstep(0.0, 0.20, sea_v)) * open_horizon;
		float haze_w = clamp(atmo_haze * atmo_haze * 0.42 + hor_mist * hor_mist * 0.58 + hor_mist * 0.14, 0.0, 1.0);
		sea_col = mix(sea_col, hor_sky, haze_w);

		float orig_luma = dot(col, vec3(0.299, 0.587, 0.114));
		vec3 soft_anchor = mix(vec3(0.245, 0.320, 0.324) * style_tint, mix(vec3(orig_luma), col, 0.72), 0.48);
		float edge_band = smoothstep(0.0, 0.18, ocean_mask) * (1.0 - smoothstep(0.35, 0.94, ocean_mask));
		float away_from_shelf = 1.0 - smoothstep(shelf_y - 0.016, shelf_y - 0.004, uv.y);
		float rock_ao = edge_band * (1.0 - smoothstep(0.40, 0.48, uv.x)) * smoothstep(0.04, 0.30, cliff_impact) * away_from_shelf;
		sea_col *= 1.0 - rock_ao * 0.24;

		float live_w = mix(0.86, 0.74, edge_band);
		col = mix(col, mix(soft_anchor, sea_col, live_w), ocean_mask);
	}

	bool in_cliff_zone = cliff_impact > 0.01 && uv.x < 0.48 && uv.y > 0.29 && uv.y < shelf_y + 0.012;
	bool in_swash_zone = uv.y > 0.515 && uv.y < 0.635;
	float wet_slick = 0.0;
	float swash_sheet_amt = 0.0;

	if (in_cliff_zone || in_swash_zone) {
		float pA = fract(spd_t / SWELL_PERIOD - (1.0 - uv.x) * OBLIQUE_K);
		float pB = fract(spd_t / SWELL_PERIOD + 0.50 - (1.0 - uv.x) * 0.44 + 0.08 * sin(uv.x * 7.5));
		float rushA = 0.0;
		float impA = 0.0;
		float lifeA = 0.0;
		float rushB = 0.0;
		float impB = 0.0;
		float lifeB = 0.0;
		float envA = realism_swash_env(pA, rushA, impA, lifeA);
		float envB = realism_swash_env(pB, rushB, impB, lifeB);

		// 2. Violent cliff-foot breaker slam & cascading rock run-off
		if (in_cliff_zone) {
			float lh_clear = 1.0 - smoothstep(0.248, 0.262, uv.x) * (1.0 - smoothstep(0.318, 0.334, uv.x))
			                     * (1.0 - smoothstep(0.295, 0.332, uv.y));
			float spray_ceil = smoothstep(0.305, 0.345, uv.y) * (1.0 - smoothstep(shelf_y - 0.004, shelf_y + 0.010, uv.y));
			float crag_var = 0.70 + 0.30 * realism_vnoise(vec2(uv.x * 26.0, 4.1));
			float nose_exp = 0.78 + 0.32 * smoothstep(0.20, 0.42, uv.x);

			float foot_env = clamp(max(envA, envB * 0.80), 0.0, 1.0);
			float foot_n = realism_spume_web(vec2(uv.x * 78.0 + spd_t * 1.15, uv.y * 88.0 - foot_env * 1.40));
			float foot_hi = realism_fbm2(vec2(uv.x * 135.0 + spd_t * 1.60, uv.y * 125.0));
			float foot_foam = smoothstep(0.28, 0.88, cliff_impact) * smoothstep(0.08, 0.62, ocean_mask)
			                * (0.32 + 0.68 * foot_env) * smoothstep(0.24, 0.74, foot_n * 0.68 + foot_hi * 0.42) * spray_ceil;
			col = mix(col, vec3(0.845, 0.882, 0.902) * style_tint, clamp(foot_foam * (0.76 + 0.18 * surge), 0.0, 0.92));

			float drainA = smoothstep(0.18, 0.34, pA) * (1.0 - smoothstep(0.46, 0.90, pA));
			float drainB = smoothstep(0.18, 0.34, pB) * (1.0 - smoothstep(0.46, 0.90, pB));
			float rock_face = smoothstep(0.14, 0.52, rock_lock) * smoothstep(0.36, 0.86, cliff_impact) * lh_clear * spray_ceil;
			if (rock_face > 0.005 && (drainA > 0.001 || drainB > 0.001)) {
				float jx = (realism_vnoise(uv * vec2(110.0, 26.0)) - 0.5) * 0.32;
				float rivA = 0.0;
				if (drainA > 0.001) {
					float strA = realism_vnoise(vec2(uv.x * 185.0 + jx, (uv.y - pA * 0.18) * 22.0));
					float brkA = realism_fbm2(vec2(uv.x * 120.0, (uv.y - pA * 0.14) * 64.0 + 5.2));
					rivA = smoothstep(0.62, 0.92, strA * 0.72 + brkA * 0.44) * smoothstep(0.44, 0.82, strA) * drainA;
				}
				float rivB = 0.0;
				if (drainB > 0.001) {
					float strB = realism_vnoise(vec2(uv.x * 172.0 - jx + 11.3, (uv.y - pB * 0.16) * 24.0));
					float brkB = realism_fbm2(vec2(uv.x * 112.0 + 6.1, (uv.y - pB * 0.12) * 60.0));
					rivB = smoothstep(0.64, 0.92, strB * 0.72 + brkB * 0.44) * smoothstep(0.46, 0.82, strB) * drainB * 0.74;
				}

				float riv = clamp(max(rivA, rivB) * rock_face * (0.82 + 0.30 * surge), 0.0, 1.0);
				float wet_rock = clamp(max(drainA, drainB * 0.80) * rock_face, 0.0, 1.0);
				col *= mix(1.0, 0.78, wet_rock * 0.72);
				float crag_facet = smoothstep(0.42, 0.84, realism_fbm2(vec2(uv.x * 96.0 + jx * 2.0, uv.y * 58.0)));
				float wet_fres = wet_rock * crag_facet * (1.0 - riv * 0.70);
				col = mix(col, vec3(0.560, 0.640, 0.680) * style_tint, wet_fres * 0.24);
				col = mix(col, vec3(0.815, 0.860, 0.882) * style_tint, riv * 0.62);
			}

			float erupt_A = 0.0;
			if (impA > 0.001) {
				float plume_nA = realism_fbm4(vec2(uv.x * 58.0 + pA * 0.95, (uv.y + pA * 0.155) * 44.0));
				float spray_nA = realism_vnoise(vec2(uv.x * 165.0 + pA * 1.80, (uv.y + pA * 0.22) * 115.0));
				float shredA = plume_nA * 0.68 + spray_nA * 0.38;
				float reach_impA = smoothstep(0.92 - impA * (0.76 + 0.14 * surge), 1.02 - impA * 0.38, cliff_impact + (shredA - 0.46) * 0.40);
				erupt_A = impA * reach_impA * smoothstep(0.32, 0.78, shredA);
			}
			float erupt_B = 0.0;
			if (impB > 0.001) {
				float plume_nB = realism_fbm4(vec2(uv.x * 62.0 + pB * 0.85 + 11.3, (uv.y + pB * 0.135) * 48.0));
				float spray_nB = realism_vnoise(vec2(uv.x * 158.0 + pB * 1.60 + 7.4, (uv.y + pB * 0.19) * 110.0));
				float shredB = plume_nB * 0.68 + spray_nB * 0.38;
				float reach_impB = smoothstep(0.94 - impB * (0.64 + 0.12 * surge), 1.02 - impB * 0.30, cliff_impact + (shredB - 0.46) * 0.38);
				erupt_B = impB * reach_impB * smoothstep(0.34, 0.80, shredB) * 0.76;
			}
			float erupt = clamp(max(erupt_A, erupt_B) * crag_var * nose_exp * lh_clear * spray_ceil * (1.0 + 0.38 * surge), 0.0, 1.0);
			if (erupt > 0.0005) {
				vec3 burst_col = mix(vec3(0.715, 0.772, 0.800), vec3(0.882, 0.914, 0.930), smoothstep(0.28, 0.78, erupt)) * style_tint;
				col = mix(col, burst_col, clamp(erupt * 0.88, 0.0, 0.94));
			}
		}

		// 3. Wave-slapping & foaming swash onto wet basalt shelf (y <= 0.625)
		if (in_swash_zone) {
			float sc_macroA = realism_vnoise(vec2(uv.x * 6.4 - spd_t * 0.055, 2.3));
			float sc_medA   = realism_vnoise(vec2(uv.x * 16.0 - spd_t * 0.18, 7.1));
			float sc_fineA  = realism_vnoise(vec2(uv.x * 44.0 - spd_t * 0.28, 13.7));
			float sc_microA = realism_vnoise(vec2(uv.x * 114.0 + (sc_medA - 0.5) * 1.45 - spd_t * 0.34, 21.3)) - 0.5;
			float scallopA  = sc_macroA * 0.44 + sc_medA * 0.38 + sc_fineA * 0.18;

			float sc_macroB = realism_vnoise(vec2(uv.x * 7.2 - spd_t * 0.048 + 14.2, 5.9));
			float sc_medB   = realism_vnoise(vec2(uv.x * 18.0 - spd_t * 0.16 + 8.3, 11.4));
			float sc_fineB  = realism_vnoise(vec2(uv.x * 46.0 - spd_t * 0.24 + 3.7, 17.2));
			float sc_microB = realism_vnoise(vec2(uv.x * 118.0 + (sc_medB - 0.5) * 1.45 - spd_t * 0.30 + 6.9, 25.8)) - 0.5;
			float scallopB  = sc_macroB * 0.44 + sc_medB * 0.38 + sc_fineB * 0.18;

			float rim_sc = sc_macroA * 0.32 + sc_medA * 0.40 + sc_fineB * 0.28 - 0.46;
			float shelf_cap = 1.0 - smoothstep(0.608, 0.625, uv.y);
			float rim_start = shelf_y + rim_sc * 0.0040;
			float on_shelf = smoothstep(rim_start - 0.003, rim_start + 0.004, uv.y) * shelf_cap;

			float bay_amp = 0.84 + 0.24 * smoothstep(0.18, 0.68, uv.x);
			float reachA_max = min((0.032 + 0.025 * scallopA + 0.012 * surge) * bay_amp, 0.074);
			float reachB_max = min((0.024 + 0.022 * scallopB + 0.010 * surge) * bay_amp, 0.064);

			float frontA = min(shelf_y - 0.002 + envA * reachA_max + sc_microA * 0.0026 * envA, 0.623);
			float frontB = min(shelf_y - 0.002 + envB * reachB_max + sc_microB * 0.0024 * envB, 0.623);
			float peakA  = min(shelf_y - 0.002 + reachA_max, 0.623);
			float peakB  = min(shelf_y - 0.002 + reachB_max, 0.623);
			float retA = smoothstep(0.28, 0.44, pA) * (1.0 - smoothstep(0.78, 0.96, pA));
			float retB = smoothstep(0.28, 0.44, pB) * (1.0 - smoothstep(0.78, 0.96, pB));

			if (uv.y > 0.522 && uv.y < 0.562) {
				float rim_edge = shelf_y + rim_sc * 0.0144;
				float rim_u = (uv.y - (rim_edge - 0.0010)) / 0.0058;
				float rim_band = exp(-(rim_u * rim_u));
				if (rim_band > 0.002) {
					float rock_tooth = realism_fbm2(vec2(uv.x * 29.0 + 3.4, uv.y * 82.0 + 1.1));
					float tooth_mask = smoothstep(0.56, 0.82, rock_tooth) * rim_band;
					col *= 1.0 - tooth_mask * 0.34 * (1.0 - max(rushA, rushB) * 0.65);
					float rim_foam_n = realism_spume_web(vec2(uv.x * 72.0 + spd_t * 0.62, uv.y * 150.0));
					float rim_foam_hi = realism_vnoise(vec2(uv.x * 165.0 - spd_t * 0.38, uv.y * 220.0));
					float rim_foam = rim_band * (1.0 - tooth_mask * 0.78)
					               * smoothstep(0.22, 0.72, rim_foam_n * 0.72 + rim_foam_hi * 0.34)
					               * (0.58 + 0.32 * max(envA, envB));
					col = mix(col, vec3(0.765, 0.818, 0.838) * style_tint, rim_foam * 0.72);
				}
			}

			float soak_decA = smoothstep(0.20, 0.34, pA) * (1.0 - smoothstep(0.50, 0.94, pA));
			float soak_decB = smoothstep(0.20, 0.34, pB) * (1.0 - smoothstep(0.50, 0.94, pB));
			float u_rA = clamp((uv.y - shelf_y) / max(reachA_max, 0.005), 0.0, 1.0);
			float u_rB = clamp((uv.y - shelf_y) / max(reachB_max, 0.005), 0.0, 1.0);
			float wet_memA = (1.0 - smoothstep(-0.006, 0.002, uv.y - peakA))
			               * smoothstep(-0.004, 0.008, uv.y - frontA) * soak_decA * (1.0 - u_rA * 0.25);
			float wet_memB = (1.0 - smoothstep(-0.006, 0.002, uv.y - peakB))
			               * smoothstep(-0.004, 0.008, uv.y - frontB) * soak_decB * (1.0 - u_rB * 0.25);
			wet_slick = clamp(max(wet_memA, wet_memB * 0.88), 0.0, 1.0) * on_shelf;
			if (wet_slick > 0.003) {
				float slick_tex = realism_vnoise(vec2(uv.x * 68.0, uv.y * 145.0));
				float slick_var = wet_slick * (0.82 + 0.18 * slick_tex);
				col *= mix(1.0, 0.72, slick_var);
				float sky_gap = 0.75 + 0.40 * smoothstep(0.32, 0.56, uv.x) * (1.0 - smoothstep(0.68, 0.90, uv.x));
				float slick_rip = 0.68 + 0.32 * smoothstep(0.25, 0.82, realism_vnoise(vec2(uv.x * 46.0 - spd_t * 0.45, uv.y * 110.0 + spd_t * 0.18)));
				col = mix(col, vec3(0.540, 0.610, 0.640) * style_tint, slick_var * slick_rip * sky_gap * 0.21);
				if (lt_flash > 0.002) {
					float lt_sh_x = smoothstep(0.36, 0.68, uv.x);
					col += vec3(0.76, 0.86, 1.00) * style_tint * (slick_var * slick_rip * lt_sh_x * lt_flash * 0.026);
				}
			}

			// Exact affine Porter-Duff dual-train composite (evaluates Train A and Train B at most once each!)
			float b_on_top = smoothstep(-0.18, 0.18, rushB - rushA);
			float kA = 1.0;
			vec3 pA_col = vec3(0.0);
			float sA = 0.0;
			float kB = 1.0;
			vec3 pB_col = vec3(0.0);
			float sB = 0.0;
			for (int sw_i = 0; sw_i < 2; sw_i++) {
				bool use_b = (sw_i == 1);
				float k_val = 1.0;
				vec3 p_val = vec3(0.0);
				float s_val = realism_eval_swash_train(
					uv, style_tint, spd_t, surge, on_shelf,
					use_b ? frontB : frontA,
					use_b ? envB : envA,
					use_b ? reachB_max : reachA_max,
					use_b ? rushB : rushA,
					use_b ? retB : retA,
					use_b ? lifeB : lifeA,
					use_b ? 17.4 : 0.0,
					use_b ? 0.88 : 1.00,
					k_val, p_val
				);
				if (use_b) {
					kB = k_val;
					pB_col = p_val;
					sB = s_val;
				} else {
					kA = k_val;
					pA_col = p_val;
					sA = s_val;
				}
			}
			vec3 over_ba = kA * pB_col + pA_col;
			vec3 over_ab = kB * pA_col + pB_col;
			vec3 over_p = (b_on_top <= 0.001) ? over_ba : ((b_on_top >= 0.999) ? over_ab : mix(over_ba, over_ab, b_on_top));
			col = col * (kA * kB) + over_p;
			swash_sheet_amt = clamp(max(sA, sB), 0.0, 1.0);

			if (uv.y > 0.518 && uv.y < 0.558 && (rushA > 0.001 || rushB > 0.001)) {
				float slapA = 0.0;
				float slap_sh_a = 0.0;
				if (rushA > 0.001) {
					float slap_cyA = shelf_y - 0.0068 + smoothstep(0.02, 0.24, pA) * 0.0145 + (sc_medA - 0.5) * 0.0048;
					float roll_hA = 0.0064 + 0.0048 * rushA + 0.0022 * surge;
					float u_sA = (uv.y - slap_cyA) / roll_hA;
					if (abs(u_sA) < 3.0) {
						float roll_nA = realism_fbm4(vec2(uv.x * 68.0 + spd_t * 0.95, (uv.y - pA * 0.09) * 145.0));
						slapA = exp(-(u_sA * u_sA)) * rushA * smoothstep(0.20, 0.68, roll_nA);
					}
					float sh_uA = (uv.y - (slap_cyA + roll_hA * 0.90)) / (roll_hA * 0.60);
					slap_sh_a = exp(-(sh_uA * sh_uA)) * rushA;
				}
				float slapB = 0.0;
				float slap_sh_b = 0.0;
				if (rushB > 0.001) {
					float slap_cyB = shelf_y - 0.0062 + smoothstep(0.02, 0.24, pB) * 0.0128 + (sc_medB - 0.5) * 0.0044;
					float roll_hB = 0.0056 + 0.0040 * rushB + 0.0018 * surge;
					float u_sB = (uv.y - slap_cyB) / roll_hB;
					if (abs(u_sB) < 3.0) {
						float roll_nB = realism_fbm4(vec2(uv.x * 72.0 + spd_t * 0.88 + 12.7, (uv.y - pB * 0.08) * 150.0));
						slapB = exp(-(u_sB * u_sB)) * rushB * smoothstep(0.22, 0.70, roll_nB) * 0.80;
					}
					float sh_uB = (uv.y - (slap_cyB + roll_hB * 0.90)) / (roll_hB * 0.60);
					slap_sh_b = exp(-(sh_uB * sh_uB)) * rushB * 0.78;
				}

				float slap_tot = clamp(max(slapA, slapB) * (1.05 + 0.36 * surge), 0.0, 1.0);
				float slap_sh = clamp(max(slap_sh_a, slap_sh_b), 0.0, 1.0);
				col *= 1.0 - slap_sh * (1.0 - slap_tot) * 0.28;
				vec3 slap_col = mix(vec3(0.765, 0.816, 0.836), vec3(0.892, 0.922, 0.936), smoothstep(0.22, 0.74, slap_tot)) * style_tint;
				col = mix(col, slap_col, clamp(slap_tot * 0.92, 0.0, 0.95));
			}
		}
	}

	float luma = dot(col, vec3(0.299, 0.587, 0.114));
	vec3 shoulder = max(vec3(1.0) - col * 0.62, vec3(0.14));

	// 4. Dual-sided Fresnel lighthouse beams, wet-shelf reflections & puddles
	if (uv.y < shelf_y + 0.02) {
		vec2 d_lh = (uv - lh_pos) * vec2(2.133333, 1.0);
		float r_lh = length(d_lh);
		float abs_sx = abs(beam_sx);

		float vis_r = smoothstep(0.02, 0.48, beam_sx);
		float vis_l = smoothstep(0.02, 0.48, -beam_sx);
		float right_w = vis_r + vis_l * 0.42;
		float left_w = vis_l + vis_r * 0.42;
		if (right_w > 0.002 || left_w > 0.002) {
			float along_r = 0.0;
			float perp_r = 0.0;
			bool in_r = false;
			if (right_w > 0.002 && d_lh.x > -0.02) {
				float pitch_r = mix(0.055, 0.096, 0.5 + 0.5 * beam_cz);
				vec2 dir_r = normalize(vec2(1.0, pitch_r));
				along_r = dot(d_lh, dir_r);
				if (along_r > 0.008) {
					perp_r = abs(dot(d_lh, vec2(-dir_r.y, dir_r.x)));
					in_r = perp_r < (0.024 + along_r * 0.225) * 2.8;
				}
			}
			float along_l = 0.0;
			float perp_l = 0.0;
			bool in_l = false;
			if (left_w > 0.002 && d_lh.x < 0.02) {
				float pitch_l = mix(0.055, 0.096, 0.5 - 0.5 * beam_cz);
				vec2 dir_l = normalize(vec2(-1.0, pitch_l));
				along_l = dot(d_lh, dir_l);
				if (along_l > 0.008) {
					perp_l = abs(dot(d_lh, vec2(-dir_l.y, dir_l.x)));
					in_l = perp_l < (0.024 + along_l * 0.225) * 2.8;
				}
			}
			if (in_r || in_l) {
				float rain_mist = 0.76 + 0.24 * realism_fbm2(vec2(uv.x * 16.0 - spd_t * 0.65, uv.y * 12.0 + spd_t * 0.95));
				float beam_core = 0.0;
				float beam_halo = 0.0;
				if (in_r) {
					float h_r = 0.0;
					float c_r = realism_fresnel_beam_eval(along_r, perp_r, abs_sx, rain_mist, h_r);
					beam_core += c_r * right_w;
					beam_halo += h_r * (vis_r + vis_l * 0.48);
				}
				if (in_l) {
					float h_l = 0.0;
					float c_l = realism_fresnel_beam_eval(along_l, perp_l, abs_sx, rain_mist, h_l);
					beam_core += c_l * left_w;
					beam_halo += h_l * (vis_l + vis_r * 0.48);
				}
				float beam_gate = (1.0 - shelf_mask) * (1.0 - boss_box * 0.54);
				col += (vec3(1.00, 0.82, 0.46) * beam_core * (0.210 + 0.088 * surge)
				      + vec3(0.98, 0.78, 0.44) * beam_halo * (0.095 + 0.045 * surge)) * shoulder * beam_gate;
			}
		}

		if (r_lh < 0.36) {
			float optic_flare = facing_flare + counter_flare * 0.40;
			float lh_core = exp(-r_lh * 58.0) * (0.30 + 0.46 * optic_flare)
			              + exp(-r_lh * 14.5) * (0.095 + 0.175 * optic_flare)
			              + exp(-r_lh * 4.8) * (0.032 + 0.068 * optic_flare);
			col += vec3(1.00, 0.79, 0.40) * shoulder * lh_core * (1.0 + 0.32 * surge);
		}
	}

	if (shelf_mask > 0.01) {
		if (abs(uv.x - lh_pos.x) < 0.085 && uv.y < 0.88) {
			float refl_y = smoothstep(0.540, 0.562, uv.y) * (1.0 - smoothstep(0.765, 0.862, uv.y));
			float refl_dx = (uv.x - lh_pos.x) / (0.015 + shelf_depth * 0.017);
			float refl_col = exp(-(refl_dx * refl_dx)) * refl_y;
			float refl_rip = 0.45 + 0.55 * smoothstep(0.28, 0.86, 0.5 + 0.5 * sin(uv.y * 210.0 + sin(uv.x * 88.0 + spd_t * 2.1) * 1.9 - spd_t * 3.0));
			float wet_boost = 1.0 + wet_slick * 0.72 + swash_sheet_amt * 0.42;
			float optic_refl = facing_flare + counter_flare * 0.38;
			col += vec3(0.98, 0.74, 0.36) * shoulder * refl_col * refl_rip * wet_boost * (0.052 + 0.135 * optic_refl + 0.06 * surge);
		}

		if (uv.x > 0.26 && uv.x < 0.90 && uv.y > 0.542 && uv.y < 0.668) {
			float sw_y = smoothstep(0.545, 0.568, uv.y) * (1.0 - smoothstep(0.625, 0.665, uv.y));
			float sw_x_box = smoothstep(0.28, 0.35, uv.x) * (1.0 - smoothstep(0.81, 0.88, uv.x));
			float abs_sx = abs(beam_sx);
			float sw_lobe = (beam_sx >= 0.0) ? 1.0 : 0.42;
			float sw_vis = smoothstep(0.06, 0.58, abs_sx) * sw_lobe;
			if (sw_vis > 0.002) {
				float sw_cx = mix(0.32, 0.84, abs_sx);
				float sw_dx = (uv.x - sw_cx) / (0.095 + (uv.y - shelf_y) * 0.52);
				float sw_rip = 0.48 + 0.52 * smoothstep(0.26, 0.82, realism_fbm2(vec2(uv.x * 58.0 - spd_t * 1.15, uv.y * 160.0 + spd_t * 0.45)));
				float sw_wet = 0.28 + wet_slick * 0.78 + swash_sheet_amt * 0.68;
				float sw_val = exp(-(sw_dx * sw_dx)) * sw_y * sw_x_box * sw_vis * sw_rip * sw_wet;
				col += vec3(0.98, 0.75, 0.38) * shoulder * sw_val * (0.052 + 0.028 * surge);
			}
		}

		float ripple_zone = smoothstep(0.585, 0.625, uv.y);
		if (ripple_zone > 0.005) {
			float pool_mask = smoothstep(0.14, 0.42, luma) * ripple_zone * (1.0 - smoothstep(0.72, 0.99, shelf_depth) * 0.42);
			if (pool_mask > 0.002) {
				float sh_z = 1.0 / (shelf_depth + 0.18);
				float sh_x = (uv.x - 0.5) * 2.133333 * (sh_z * 0.42 + 0.58);
				float gust_macro = realism_fbm2(vec2(sh_x * 2.6 - spd_t * 0.62, sh_z * 3.1 + spd_t * 0.24));
				float gust_patch = smoothstep(0.36, 0.78, gust_macro);
				float cat_env = gust_patch * pool_mask * hp_bar_calm;
				if (cat_env > 0.002) {
					vec2 cat_p = vec2(sh_x * 24.0 + sh_z * 9.5 - spd_t * 3.25, sh_z * 48.0 - sh_x * 6.0 + spd_t * 1.40);
					float cat_warp = (realism_vnoise(cat_p * 0.28 + vec2(3.7, 8.2)) - 0.5) * 1.85;
					float oct1 = realism_vnoise(cat_p + vec2(cat_warp, cat_warp * 0.65));
					float oct1_d = realism_vnoise(cat_p + vec2(cat_warp, cat_warp * 0.65 + 0.26)) - oct1;
					vec2 cat_p2 = vec2(sh_x * 46.0 - sh_z * 11.0 - spd_t * 4.40 + 11.4, sh_z * 86.0 + sh_x * 8.0 + spd_t * 1.95);
					float oct2 = realism_vnoise(cat_p2);
					float oct2_d = realism_vnoise(cat_p2 + vec2(0.0, 0.30)) - oct2;
					float cat_slope = oct1_d * 1.55 + oct2_d * 0.92;
					float cat_hi = smoothstep(0.06, 0.42, -cat_slope) * (0.45 + 0.55 * smoothstep(0.32, 0.78, oct1 * 0.64 + oct2 * 0.36));
					float cat_lo = smoothstep(0.08, 0.44, cat_slope);
					col *= 1.0 - cat_lo * cat_env * (0.048 + 0.024 * surge);
					vec3 cat_sky = mix(vec3(0.74, 0.82, 0.87), vec3(0.80, 0.89, 1.00), lt_flash * 0.65);
					col += cat_sky * shoulder * cat_hi * cat_env * (0.056 + 0.036 * surge + 0.022 * lt_flash);
				}
			}
		}
	}

	float film_luma = clamp(dot(col, vec3(0.299, 0.587, 0.114)), 0.0, 1.0);
	float mid_u = 2.0 * film_luma - 1.0;
	float grain_env = clamp(1.0 - mid_u * mid_u, 0.25, 1.0);
	float film_frame = floor(t * 24.0);
	float grain = (vg_hash21(floor(uv * vec2(1024.0, 480.0)) + vec2(film_frame * 17.3, film_frame * 31.7)) - 0.5) * 0.024 * grain_env;
	col += vec3(grain);

	vec2 vig_d = (uv - vec2(0.5, 0.5)) * vec2(1.16, 1.04);
	float vig = smoothstep(0.46, 0.96, dot(vig_d, vig_d));
	col *= 1.0 - vig * 0.16;

	if (surge > 0.01) {
		float wave_pos = fract(spd_t * 0.65);
		float wave_dist = abs(paint_order - wave_pos);
		float wave_band = exp(-(wave_dist * wave_dist) * 48.0) * surge;
		col += vec3(0.14, 0.17, 0.20) * shoulder * wave_band;
	}

	COLOR = vec4(clamp(clamp(col, vec3(0.0), vec3(1.0)) * ui_bottom_calm, vec3(0.0), vec3(1.0)), 1.0);
	}
}
