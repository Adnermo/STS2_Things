shader_type canvas_item;
render_mode unshaded;

// Lightweight steady-state full-world shader for Imagination Beast Worlds 1..6
// (Collage, Picasso, InkWash, Aero, Maximalist, ASCII) when style_full_world > 0.5,
// van_gogh_progress >= 0.995, and style_wave_active <= 0.001.
// Uses the exact uniform names and pixel math of journey_corridor_lighting.gdshader,
// with zero wave SDFs, zero stone corridor pass, zero World 0/7 code, and zero TEXTURE fetch
// to minimize VGPR register pressure and maximize GPU warp occupancy.

uniform float van_gogh_progress : hint_range(0.0, 1.0) = 1.0;
uniform float van_gogh_surge : hint_range(0.0, 1.0) = 0.0;
uniform sampler2D van_gogh_oil_corridor : hint_default_black, repeat_disable, filter_linear_mipmap;
uniform sampler2D van_gogh_corridor_flow : hint_default_black, repeat_disable, filter_linear;
uniform float van_gogh_has_tex = 0.0;
uniform vec3 style_target_tint = vec3(1.0, 1.0, 1.0);
uniform float style_flow_speed : hint_range(0.0, 4.0) = 1.0;
uniform float style_motion_mode : hint_range(0.0, 8.0) = 1.0;
uniform float time_sec = -1.0;
uniform float time_offset = 0.0;

float safe_atan(float y, float x) {
	return (max(abs(x), abs(y)) > 0.0001) ? atan(y, x) : 0.0;
}

float vg_hash21(vec2 p) {
	p = fract(p * vec2(123.34, 456.21));
	p += dot(p, p + 45.32);
	return fract(p.x * p.y);
}

float vg_vnoise(vec2 p) {
	vec2 i = floor(p);
	vec2 f = fract(p);
	vec2 u = f * f * (3.0 - 2.0 * f);
	return mix(
		mix(vg_hash21(i), vg_hash21(i + vec2(1.0, 0.0)), u.x),
		mix(vg_hash21(i + vec2(0.0, 1.0)), vg_hash21(i + vec2(1.0, 1.0)), u.x),
		u.y);
}

// World 1: 7 FPS Stop-Motion Paper-Theatre Collage (full-world steady state)
vec3 sample_collage_steady(vec2 uv, vec3 style_tint, float flow_spd, float t, float surge) {
	float eff_hor = 0.562;
	float eff_floor = smoothstep(eff_hor - 0.020, eff_hor + 0.045, uv.y);
	float eff_depth = clamp((uv.y - eff_hor) / (1.0 - eff_hor), 0.0, 1.0);

	float qt = floor(t * 7.0 * flow_spd) / 7.0;
	float frame_idx = floor(qt * 7.0);
	float upper_alive = 1.0 - eff_floor * 0.90;
	vec2 gentle_breath = vec2(
		sin(qt * 1.9 + uv.y * 2.2) * 0.00055,
		cos(qt * 2.3 + uv.x * 3.1) * 0.00072
	) * upper_alive * (1.0 + 0.8 * surge);
	if (uv.y < 0.36) {
		float hang_mask = 1.0 - smoothstep(0.27, 0.36, uv.y);
		float left_mob = smoothstep(0.04, 0.09, uv.x) * (1.0 - smoothstep(0.22, 0.27, uv.x));
		float mid_mob = smoothstep(0.26, 0.30, uv.x) * (1.0 - smoothstep(0.47, 0.51, uv.x));
		float right_mob = smoothstep(0.84, 0.88, uv.x) * (1.0 - smoothstep(0.97, 1.00, uv.x));
		float pend = (left_mob * sin(qt * 1.65) + mid_mob * sin(qt * 1.35 + 1.8) + right_mob * sin(qt * 2.05 + 3.4));
		gentle_breath.x += uv.y * pend * hang_mask * 0.0032;
	}
	vec2 sample_uv = clamp(uv + gentle_breath, vec2(0.001), vec2(0.999));

	vec3 col = texture(van_gogh_oil_corridor, sample_uv).rgb * style_tint;
	float coll_luma = dot(col, vec3(0.299, 0.587, 0.114));

	float fine_grain = vg_hash21(floor(uv * vec2(640.0, 300.0)) + vec2(frame_idx * 19.3, frame_idx * 7.1)) - 0.5;
	float fiber_h = vg_vnoise(vec2(uv.x * 165.0 + frame_idx * 2.3, uv.y * 24.0 + frame_idx * 0.9)) - 0.5;
	float coarse_paper = vg_vnoise(uv * vec2(62.0, 30.0) + vec2(frame_idx * 2.9, frame_idx * 1.4)) - 0.5;
	col += vec3(0.032, 0.027, 0.020) * fine_grain
	     + vec3(0.019, 0.016, 0.011) * fiber_h
	     + vec3(0.020, 0.016, 0.011) * coarse_paper;

	float warm_glow = clamp((col.r * 0.62 + col.g * 0.38) - col.b * 0.60, 0.0, 1.0);
	float lantern_step = 0.92 + 0.10 * sin(qt * 4.2 + uv.x * 15.0) + 0.04 * cos(qt * 7.1 - uv.x * 23.0);
	vec3 shoulder = max(vec3(1.0) - col * 0.70, vec3(0.12));
	col += vec3(0.16, 0.115, 0.040) * warm_glow * shoulder * (0.13 + 0.42 * surge) * lantern_step * (1.0 - eff_floor * 0.60);

	if (uv.y < 0.50) {
		float dark_sky = (1.0 - smoothstep(0.14, 0.24, coll_luma)) * smoothstep(0.44, 0.52, uv.x) * (1.0 - smoothstep(0.84, 0.90, uv.x));
		if (dark_sky > 0.01) {
			vec2 star_cell = floor(uv * vec2(96.0, 44.0));
			vec2 star_f = fract(uv * vec2(96.0, 44.0)) - 0.5;
			float s_rnd = vg_hash21(star_cell + vec2(3.7, 19.1));
			float is_pin = step(0.955, s_rnd) * (1.0 - smoothstep(0.08, 0.24, length(star_f)));
			float pin_tw = 0.45 + 0.55 * sin(qt * (2.6 + fract(s_rnd * 17.0) * 2.4) + s_rnd * TAU);
			float spot_x = (uv.x - (0.64 + 0.05 * sin(qt * 0.55))) * 3.8;
			float spot_y = (uv.y - 0.24) * 2.8;
			float stage_lamp = exp(-(spot_x * spot_x + spot_y * spot_y)) * (0.85 + 0.15 * sin(qt * 2.1));
			col += vec3(0.96, 0.87, 0.66) * is_pin * pin_tw * dark_sky * (0.34 + 0.20 * surge);
			col += vec3(0.055, 0.044, 0.028) * stage_lamp * dark_sky * (0.65 + 0.45 * surge);
		}
		vec2 ec_d = (uv - vec2(0.302, 0.074)) * vec2(2.133333, 1.0);
		float ec_r = length(ec_d);
		if (ec_r > 0.04 && ec_r < 0.22) {
			float ec_ang = safe_atan(ec_d.y, ec_d.x);
			float ec_u = (ec_r - 0.115) / 0.052;
			float ec_rays = (0.55 + 0.45 * sin(ec_ang * 12.0 - qt * 1.4)) * exp(-(ec_u * ec_u));
			col += vec3(0.24, 0.19, 0.095) * shoulder * ec_rays * (0.28 + 0.30 * surge);
		}
		vec2 mn_d = (uv - vec2(0.279, 0.364)) * vec2(2.133333, 1.0);
		float mn_r = length(mn_d);
		if (mn_r < 0.18) {
			float mn_gleam = exp(-(mn_r * mn_r) / 0.014) * (0.72 + 0.28 * sin(qt * 1.9 + uv.y * 12.0));
			col += vec3(0.22, 0.19, 0.13) * shoulder * mn_gleam * smoothstep(0.35, 0.65, coll_luma) * (0.30 + 0.28 * surge);
		}
		if (uv.y < 0.32) {
			float is_brass = smoothstep(0.12, 0.24, col.r - col.b) * smoothstep(0.08, 0.18, col.g - col.b) * smoothstep(0.22, 0.50, coll_luma);
			float brass_sweep = smoothstep(0.58, 0.96, 0.5 + 0.5 * sin(uv.x * 22.0 - uv.y * 14.0 - qt * 2.8));
			col += vec3(0.34, 0.26, 0.10) * shoulder * is_brass * brass_sweep * (0.38 + 0.35 * surge);
		}
	}

	float base_seam_u = (uv.y - eff_hor) * 34.0;
	float base_seam = exp(-(base_seam_u * base_seam_u));
	col *= 1.0 - base_seam * 0.06;
	float stage_band = eff_floor * smoothstep(0.12, 0.52, eff_depth);
	col *= mix(1.0, 0.90, stage_band * 0.55);
	float edge_x = abs(uv.x - 0.5) * 2.0;
	col *= 1.0 - smoothstep(0.70, 1.0, edge_x) * 0.14;

	if (surge > 0.01) {
		float paint_order = texture(van_gogh_corridor_flow, uv).a;
		float wave_pos = fract(qt * 0.78);
		float wave_dist = abs(paint_order - wave_pos);
		float wave_band = exp(-wave_dist * wave_dist * 56.0) * surge;
		col = mix(col, vec3(0.92, 0.85, 0.70), wave_band * 0.26);
	}

	return clamp(col, vec3(0.0), vec3(1.0));
}

// World 2: 9 FPS Synthetic Cubism Living Gallery (full-world steady state)
vec3 sample_picasso_steady(vec2 uv, vec3 style_tint, float flow_spd, float t, float surge) {
	float eff_hor = 0.526;
	float eff_floor = smoothstep(eff_hor - 0.016, eff_hor + 0.036, uv.y);
	float eff_depth = clamp((uv.y - eff_hor) / (1.0 - eff_hor), 0.0, 1.0);

	float qt = floor(t * 9.0 * flow_spd) / 9.0;
	float frame_idx = floor(qt * 9.0);
	float upper_alive = 1.0 - eff_floor * 0.94;
	vec2 planar_breath = vec2(
		sin(qt * 2.2 + uv.y * 3.0) * 0.00024,
		cos(qt * 2.7 + uv.x * 3.8) * 0.00038
	) * upper_alive * (1.0 + 0.75 * surge);
	if (uv.x > 0.86 && uv.x < 0.95 && uv.y > 0.08 && uv.y < 0.51) {
		float cy_x = smoothstep(0.86, 0.89, uv.x) * (1.0 - smoothstep(0.92, 0.95, uv.x));
		float cy_h = clamp((0.51 - uv.y) / 0.41, 0.0, 1.0);
		planar_breath.x += sin(qt * 1.9 + cy_h * 1.6) * cy_h * cy_h * cy_x * 0.0022;
	}
	vec2 sample_uv = clamp(uv + planar_breath, vec2(0.001), vec2(0.999));

	vec3 col = texture(van_gogh_oil_corridor, sample_uv).rgb * style_tint;
	float luma = dot(col, vec3(0.299, 0.587, 0.114));
	float ink_keep = smoothstep(0.10, 0.20, luma);

	float linen_x = sin(uv.x * 420.0) * 0.5 + 0.5;
	float linen_y = sin(uv.y * 200.0) * 0.5 + 0.5;
	float weave = (linen_x * linen_y - 0.25) * 0.016;
	float grain = (vg_hash21(floor(uv * vec2(620.0, 290.0)) + vec2(frame_idx * 13.7, frame_idx * 5.9)) - 0.5) * 0.022;
	col += (vec3(1.0, 0.94, 0.82) * weave + vec3(grain)) * ink_keep;

	vec3 plane_key = floor(col * 7.0);
	float c_rnd = vg_hash21(plane_key.rg * 13.7 + vec2(plane_key.b * 29.3, 5.1));
	float plane_osc = sin(qt * 1.65 + c_rnd * TAU);
	col += mix(vec3(-0.018, 0.006, 0.028), vec3(0.028, 0.018, -0.010), smoothstep(-0.25, 0.25, plane_osc)) * ink_keep * (0.62 - eff_floor * 0.34);

	if (uv.y < 0.478 && uv.x > 0.34) {
		vec2 moon_d = (uv - vec2(0.399, 0.036)) * vec2(2.133333, 1.0);
		float moon_r = length(moon_d);
		if (moon_r > 0.002) {
			float moon_ang = safe_atan(moon_d.y, moon_d.x);
			float shaft = smoothstep(0.45, 0.92, 0.5 + 0.5 * sin(moon_ang * 6.0 - qt * 0.85));
			float sky_mask = smoothstep(0.34, 0.44, uv.x) * (1.0 - smoothstep(0.41, 0.478, uv.y)) * exp(-moon_r * 0.85);
			vec3 shaft_col = mix(vec3(0.24, 0.54, 0.88), vec3(0.95, 0.82, 0.42), smoothstep(0.75, 0.98, shaft));
			col += shaft_col * shaft * sky_mask * (0.075 + 0.14 * surge);
		}
	}
	if (uv.x > 0.43 && uv.x < 0.75 && uv.y > 0.470 && uv.y < 0.534) {
		float sea_env = smoothstep(0.43, 0.47, uv.x) * (1.0 - smoothstep(0.71, 0.75, uv.x))
		              * smoothstep(0.470, 0.484, uv.y) * (1.0 - smoothstep(0.518, 0.534, uv.y));
		float dash = step(0.62, sin(uv.x * 58.0 - qt * 2.8 + floor(uv.y * 160.0) * 1.9)) * step(0.25, sin(uv.y * 220.0));
		col += vec3(0.46, 0.72, 0.92) * dash * sea_env * (0.14 + 0.16 * surge);
	}

	float lantern_pulse = 0.90 + 0.12 * sin(qt * 5.2 + uv.x * 18.0);
	vec3 shoulder = max(vec3(1.0) - col * 0.68, vec3(0.14));
	float warm_glow = clamp((col.r * 0.60 + col.g * 0.40) - col.b * 0.56, 0.0, 1.0);
	col += vec3(0.20, 0.14, 0.038) * warm_glow * shoulder * (0.16 + 0.48 * surge) * lantern_pulse * (1.0 - eff_floor * 0.62);

	float picasso_seam_u = (uv.y - eff_hor) * 30.0;
	float base_seam = exp(-(picasso_seam_u * picasso_seam_u));
	col *= 1.0 - base_seam * 0.08;
	float stage_band = eff_floor * smoothstep(0.08, 0.56, eff_depth);
	col *= mix(vec3(1.0), vec3(0.82, 0.84, 0.92), stage_band * 0.42);
	float edge_x = abs(uv.x - 0.5) * 2.0;
	col *= 1.0 - smoothstep(0.66, 1.0, edge_x) * 0.16;

	if (surge > 0.01) {
		float paint_order = texture(van_gogh_corridor_flow, uv).a;
		float wave_pos = fract(qt * 0.82);
		float wave_dist = abs(paint_order - wave_pos);
		float wave_band = exp(-wave_dist * wave_dist * 58.0) * surge * ink_keep;
		vec3 surge_col = mix(vec3(0.95, 0.78, 0.24), vec3(0.86, 0.30, 0.18), step(0.5, c_rnd));
		col = mix(col, surge_col, wave_band * 0.28);
	}

	return clamp(col, vec3(0.0), vec3(1.0));
}

// World 3: 60 FPS Song-Yuan Splash-Ink & Xuan Rice-Paper Scroll (full-world steady state)
vec3 sample_inkwash_steady(vec2 uv, vec3 style_tint, float flow_spd, float t, float progress, float surge) {
	float eff_hor = 0.530;
	float eff_floor = smoothstep(eff_hor - 0.025, eff_hor + 0.050, uv.y);
	float eff_depth = clamp((uv.y - eff_hor) / (1.0 - eff_hor), 0.0, 1.0);

	vec2 flow_dir = vec2(1.0, 0.0);
	float coh = 0.5;
	float paint_order = 1.0;
	if (eff_floor > 0.0001 || surge > 0.01) {
		vec4 fs = texture(van_gogh_corridor_flow, uv);
		flow_dir = fs.rg * 2.0 - 1.0;
		coh = fs.b;
		paint_order = fs.a;
	}

	float mist_dy = (uv.y - 0.515) / 0.088;
	float mist_band = exp(-(mist_dy * mist_dy));
	float wet_floor_zone = eff_floor * (0.28 + 0.52 * mist_band + 0.18 * (1.0 - eff_depth));
	if (eff_floor > 0.0001) {
		vec2 boat_d = (uv - vec2(0.247, 0.681)) * vec2(12.0, 20.0);
		wet_floor_zone *= smoothstep(0.55, 1.55, length(boat_d));
		if (uv.x < 0.43 && uv.y > 0.82) {
			float reed_zone = (1.0 - smoothstep(0.36, 0.43, uv.x)) * smoothstep(0.82, 0.86, uv.y);
			wet_floor_zone *= 1.0 - reed_zone;
		}
	}
	float adv_amp = (0.0026 + 0.0042 * surge) * wet_floor_zone * (0.45 + 0.55 * coh);

	vec2 base_uv = uv;
	if (uv.x > 0.04 && uv.x < 0.23 && uv.y < 0.285) {
		float pine_env = smoothstep(0.04, 0.08, uv.x) * (1.0 - smoothstep(0.19, 0.23, uv.x)) * (1.0 - smoothstep(0.21, 0.285, uv.y));
		base_uv.x = clamp(uv.x + sin(t * 1.15 * flow_spd + uv.y * 14.0 + uv.x * 8.0) * 0.0012 * pine_env, 0.001, 0.999);
	} else if (uv.x < 0.42 && uv.y > 0.83) {
		float reed_h = clamp((0.99 - uv.y) / 0.16, 0.0, 1.0);
		float reed_env = (1.0 - smoothstep(0.35, 0.42, uv.x)) * reed_h * reed_h;
		base_uv.x = clamp(uv.x + sin(t * 1.45 * flow_spd + uv.x * 26.0) * 0.0016 * reed_env, 0.001, 0.999);
	}

	vec3 col;
	bool in_waterfall = uv.x > 0.136 && uv.x < 0.196 && uv.y > 0.288 && uv.y < 0.542;
	if (in_waterfall) {
		vec3 wf_base = texture(van_gogh_oil_corridor, uv).rgb * style_tint;
		float wf_luma = dot(wf_base, vec3(0.299, 0.587, 0.114));
		float wf_edge = smoothstep(0.136, 0.148, uv.x) * (1.0 - smoothstep(0.184, 0.196, uv.x))
		              * smoothstep(0.288, 0.312, uv.y) * (1.0 - smoothstep(0.515, 0.542, uv.y));
		float wf_mask = smoothstep(0.58, 0.78, wf_luma) * wf_edge;
		float wf_ph = t * (0.55 + 0.30 * surge) * flow_spd + vg_vnoise(uv * vec2(32.0, 10.0)) * 0.42;
		float wp0 = fract(wf_ph);
		float wp1 = fract(wf_ph + 0.5);
		float ww0 = 1.0 - abs(2.0 * wp0 - 1.0);
		vec2 wuv0 = clamp(uv - vec2(0.0, (wp0 - 0.5) * 0.016), vec2(0.001), vec2(0.999));
		vec2 wuv1 = clamp(uv - vec2(0.0, (wp1 - 0.5) * 0.016), vec2(0.001), vec2(0.999));
		vec3 wf_flow = mix(texture(van_gogh_oil_corridor, wuv1).rgb, texture(van_gogh_oil_corridor, wuv0).rgb, ww0) * style_tint;
		col = mix(wf_base, wf_flow, wf_mask);
		vec2 spray_d = (uv - vec2(0.172, 0.522)) * vec2(26.0, 34.0);
		float spray = exp(-dot(spray_d, spray_d)) * (0.65 + 0.35 * sin(t * 2.4 + uv.x * 48.0));
		col = mix(col, vec3(0.94, 0.92, 0.87), spray * 0.28);
	} else if (adv_amp > 0.00015) {
		float speed = (0.11 + 0.08 * progress + 0.24 * surge) * flow_spd;
		float ph = t * speed + vg_vnoise(uv * vec2(10.0, 5.5)) * 0.36;
		float p0 = fract(ph);
		float p1 = fract(ph + 0.5);
		float w0 = 1.0 - abs(2.0 * p0 - 1.0);
		vec2 drift_dir = mix(vec2(1.0, 0.0), flow_dir, 0.45) * vec2(0.46875, 1.0);
		vec2 uv0 = clamp(uv - drift_dir * (p0 - 0.5) * adv_amp, vec2(0.001), vec2(0.999));
		vec2 uv1 = clamp(uv - drift_dir * (p1 - 0.5) * adv_amp, vec2(0.001), vec2(0.999));
		col = mix(texture(van_gogh_oil_corridor, uv1).rgb, texture(van_gogh_oil_corridor, uv0).rgb, w0) * style_tint;
	} else {
		col = texture(van_gogh_oil_corridor, base_uv).rgb * style_tint;
	}

	float paper_fine = (vg_hash21(floor(uv * vec2(780.0, 360.0))) - 0.5) * 0.011;
	float fiber_h = (vg_vnoise(vec2(uv.x * 145.0, uv.y * 28.0)) - 0.5) * 0.010;
	float fiber_v = (vg_vnoise(vec2(uv.x * 36.0, uv.y * 124.0)) - 0.5) * 0.007;
	col += vec3(1.00, 0.94, 0.80) * (paper_fine + fiber_h + fiber_v);

	float is_cinnabar = smoothstep(0.08, 0.22, col.r - max(col.g, col.b)) * (1.0 - eff_floor * 0.88);
	float lantern_breath = 0.88 + 0.12 * sin(t * 1.9 + uv.x * 10.0) + 0.04 * cos(t * 3.1 - uv.x * 16.0);
	vec3 shoulder = max(vec3(1.0) - col * 0.65, vec3(0.15));
	col += vec3(0.28, 0.10, 0.042) * is_cinnabar * shoulder * lantern_breath * (0.36 + 0.58 * surge);

	if (uv.y < 0.32) {
		vec2 sun_d = (uv - vec2(0.434, 0.101)) * vec2(2.133333, 1.0);
		float sun_r = length(sun_d);
		float sun_breath = 0.80 + 0.20 * sin(t * 1.45 * flow_spd);
		float sun_aura = exp(-sun_r * 6.8) * (0.14 + 0.12 * surge) * sun_breath;
		col += vec3(0.92, 0.42, 0.26) * shoulder * sun_aura;
	}

	if (mist_band > 0.02) {
		float mn1 = vg_vnoise(vec2(uv.x * 6.8 - t * 0.095 * flow_spd, uv.y * 11.5 + 1.4));
		float mn2 = vg_vnoise(vec2(uv.x * 13.4 - t * 0.165 * flow_spd + 3.2, uv.y * 18.0));
		float mist_veil = smoothstep(0.38, 0.80, mn1 * 0.65 + mn2 * 0.35) * mist_band;
		col = mix(col, vec3(0.925, 0.900, 0.848), mist_veil * (0.12 + 0.10 * surge));
	}

	float stage_band = eff_floor * smoothstep(0.06, 0.48, eff_depth);
	float stage_luma = dot(col, vec3(0.299, 0.587, 0.114));
	float glare_tame = smoothstep(0.46, 0.84, stage_luma) * stage_band;
	col = mix(col, col * vec3(0.84, 0.85, 0.83), glare_tame * 0.36);
	float edge_x = abs(uv.x - 0.5) * 2.0;
	col *= 1.0 - smoothstep(0.68, 1.0, edge_x) * 0.11;

	if (surge > 0.01) {
		float wave_pos = fract(t * 0.62);
		float wave_dist = abs(paint_order - wave_pos);
		float wave_band = exp(-wave_dist * wave_dist * 46.0) * surge;
		float bristle = vg_vnoise(vec2(uv.x * 46.0 - t * 2.4, uv.y * 16.0));
		vec3 surge_ink = mix(vec3(0.08, 0.09, 0.11), vec3(0.80, 0.19, 0.14), smoothstep(0.56, 0.84, bristle));
		col = mix(col, surge_ink, wave_band * 0.24 * (1.0 - eff_floor * 0.25));
		col += vec3(0.953, 0.925, 0.867) * shoulder * wave_band * smoothstep(0.62, 0.88, bristle) * 0.15;
	}

	return clamp(col, vec3(0.0), vec3(1.0));
}

vec3 aero_corr_iridescent(float phase) {
	vec3 cyan_col = vec3(0.24, 0.94, 1.00);
	vec3 aqua_col = vec3(0.32, 1.00, 0.84);
	vec3 lime_col = vec3(0.64, 0.98, 0.56);
	vec3 rose_col = vec3(0.98, 0.74, 0.94);
	float s = fract(phase);
	if (s < 0.25) {
		return mix(cyan_col, aqua_col, s * 4.0);
	} else if (s < 0.50) {
		return mix(aqua_col, lime_col, (s - 0.25) * 4.0);
	} else if (s < 0.75) {
		return mix(lime_col, rose_col, (s - 0.50) * 4.0);
	}
	return mix(rose_col, cyan_col, (s - 0.75) * 4.0);
}

// World 4: 60 FPS Frutiger Aero Eco-Glass & Sunlit Lagoon (full-world steady state)
vec3 sample_aero_steady(vec2 uv, vec3 style_tint, float flow_spd, float t, float surge) {
	float eff_hor = 0.542;
	float eff_floor = smoothstep(eff_hor - 0.012, eff_hor + 0.032, uv.y);
	float eff_depth = clamp((uv.y - eff_hor) / (1.0 - eff_hor), 0.0, 1.0);

	float spd_t = t * flow_spd;
	float water_env = eff_floor * smoothstep(0.015, 0.14, eff_depth) * (1.0 - smoothstep(0.76, 0.98, eff_depth) * 0.55);
	if (uv.x > 0.72 && uv.x < 0.82 && uv.y < 0.60) {
		vec2 dol_d = (uv - vec2(0.768, 0.542)) * vec2(26.0, 20.0);
		water_env *= smoothstep(0.55, 1.45, length(dol_d));
	}

	float coh = 0.5;
	float paint_order = 1.0;
	if (water_env > 0.004 || surge > 0.01) {
		vec4 fs = texture(van_gogh_corridor_flow, uv);
		coh = fs.b;
		paint_order = fs.a;
	}

	vec2 sample_uv = uv;
	if (water_env > 0.004) {
		float w1 = sin(uv.x * 32.0 - spd_t * 2.05 + uv.y * 18.0) * (0.0014 * 0.68);
		float w2 = cos(uv.x * 20.0 + spd_t * 1.48 - uv.y * 28.0) * (0.0011 * 0.68);
		float ripple_scale = (1.0 + 0.70 * surge) * water_env * (0.55 + 0.45 * coh);
		sample_uv = clamp(uv + vec2((w1 + w2 * 0.65) * 0.46875, w2 * 0.85) * ripple_scale, vec2(0.001), vec2(0.999));
	}

	vec3 col;
	bool in_aero_wf = uv.x > 0.228 && uv.x < 0.352 && uv.y > 0.422 && uv.y < 0.560;
	if (in_aero_wf) {
		vec3 wf_base = texture(van_gogh_oil_corridor, sample_uv).rgb * style_tint;
		float wf_luma = dot(wf_base, vec3(0.299, 0.587, 0.114));
		float wf_edge = smoothstep(0.228, 0.252, uv.x) * (1.0 - smoothstep(0.326, 0.352, uv.x))
		              * smoothstep(0.422, 0.448, uv.y) * (1.0 - smoothstep(0.535, 0.560, uv.y));
		float wf_mask = smoothstep(0.62, 0.82, wf_luma) * wf_edge;
		float wf_ph = spd_t * (0.65 + 0.30 * surge) + vg_vnoise(uv * vec2(28.0, 12.0)) * 0.38;
		float wp0 = fract(wf_ph);
		float wp1 = fract(wf_ph + 0.5);
		float ww0 = 1.0 - abs(2.0 * wp0 - 1.0);
		vec2 wuv0 = clamp(uv - vec2(0.0, (wp0 - 0.5) * 0.015), vec2(0.001), vec2(0.999));
		vec2 wuv1 = clamp(uv - vec2(0.0, (wp1 - 0.5) * 0.015), vec2(0.001), vec2(0.999));
		vec3 wf_flow = mix(texture(van_gogh_oil_corridor, wuv1).rgb, texture(van_gogh_oil_corridor, wuv0).rgb, ww0) * style_tint;
		col = mix(wf_base, wf_flow, wf_mask);
		vec2 sp_d = (uv - vec2(0.296, 0.542)) * vec2(20.0, 38.0);
		float sp_glow = exp(-dot(sp_d, sp_d)) * (0.65 + 0.35 * sin(spd_t * 3.1 + uv.x * 52.0));
		col += vec3(0.16, 0.24, 0.26) * sp_glow * wf_edge;
	} else {
		col = texture(van_gogh_oil_corridor, sample_uv).rgb * style_tint;
	}
	vec3 shoulder = max(vec3(1.0) - col * 0.62, vec3(0.16));

	if (eff_floor > 0.005) {
		float persp = 1.0 + (1.0 - eff_depth) * 1.35;
		vec2 c_uv = vec2(uv.x * 16.5 * persp, eff_depth * 10.5 * persp);
		float ca = abs(vg_vnoise(c_uv + vec2(-spd_t * 0.58, spd_t * 0.24)) - 0.5);
		float cb = abs(vg_vnoise(c_uv * 1.32 + vec2(spd_t * 0.42, -spd_t * 0.36) + vec2(4.7, 8.3)) - 0.5);
		float caustic_net = (1.0 - smoothstep(0.018, 0.135, min(ca, cb))) * (0.62 + 0.38 * (1.0 - smoothstep(0.02, 0.21, max(ca, cb))));
		float floor_calm = eff_floor * smoothstep(0.02, 0.18, eff_depth) * (1.0 - smoothstep(0.66, 0.98, eff_depth) * 0.72);
		vec3 caustic_tint = mix(vec3(0.58, 0.96, 0.98), vec3(0.88, 0.99, 1.00), 0.5 + 0.5 * sin(uv.x * 9.0 + spd_t * 0.85));
		col += caustic_tint * shoulder * caustic_net * floor_calm * (0.072 + 0.20 * surge);

		vec2 rd1 = (uv - vec2(0.735, 0.678)) * vec2(2.133333, 5.2);
		float rr1 = length(rd1);
		float rip1 = exp(-rr1 * 5.2) * smoothstep(0.55, 0.96, 0.5 + 0.5 * sin(rr1 * 48.0 - spd_t * 3.1));
		vec2 rd2 = (uv - vec2(0.592, 0.792)) * vec2(2.133333, 4.8);
		float rr2 = length(rd2);
		float rip2 = exp(-rr2 * 5.6) * smoothstep(0.55, 0.96, 0.5 + 0.5 * sin(rr2 * 44.0 - spd_t * 2.6 + 1.5));
		col += vec3(0.76, 0.98, 1.00) * shoulder * (rip1 * 0.12 + rip2 * 0.085) * eff_floor;
	}

	float upper_zone = 1.0 - smoothstep(eff_hor - 0.08, eff_hor + 0.02, uv.y);
	if (upper_zone > 0.005) {
		float a_curve1 = uv.y - (0.105 + 0.048 * sin(uv.x * 6.8 - spd_t * 0.52) + 0.020 * cos(uv.x * 12.0 + spd_t * 0.36));
		float a_curve2 = uv.y - (0.185 + 0.040 * cos(uv.x * 5.8 + spd_t * 0.44 + 1.4));
		float rib1_u = a_curve1 / 0.052;
		float rib2_u = a_curve2 / 0.045;
		float ribbon1 = exp(-(rib1_u * rib1_u)) * (0.65 + 0.35 * sin(uv.x * 11.0 - spd_t * 1.15));
		float ribbon2 = exp(-(rib2_u * rib2_u)) * (0.65 + 0.35 * cos(uv.x * 9.0 + spd_t * 0.92));
		vec3 irid1 = aero_corr_iridescent(uv.x * 0.85 - spd_t * 0.09);
		vec3 irid2 = aero_corr_iridescent(uv.x * 0.72 + spd_t * 0.07 + 0.35);
		col += (irid1 * ribbon1 * 0.080 + irid2 * ribbon2 * 0.060) * shoulder * upper_zone * (0.72 + 0.55 * surge);

		vec2 sun_d = (uv - vec2(0.369, 0.148)) * vec2(2.133333, 1.0);
		float sun_r = length(sun_d);
		float sun_ang = sun_r > 0.001 ? atan(sun_d.y, sun_d.x) : 0.0;
		float sun_rays = 0.76 + 0.24 * sin(sun_ang * 10.0 + spd_t * 0.42) * cos(sun_ang * 6.0 - spd_t * 0.28);
		float sun_core = exp(-(sun_r * sun_r) * 24.0) * (0.85 + 0.15 * sin(spd_t * 1.65));
		float ring_u = (sun_r - 0.195) / 0.032;
		float sun_ring = exp(-(ring_u * ring_u)) * (0.72 + 0.28 * sin(spd_t * 1.25 + sun_ang * 2.0));
		vec3 prism_col = aero_corr_iridescent(sun_ang * 0.15915 + spd_t * 0.06);
		col += (vec3(0.96, 0.99, 1.00) * sun_core * sun_rays * 0.105 + prism_col * sun_ring * 0.065) * shoulder * (1.0 + 0.55 * surge);

		if (uv.x > 0.78) {
			vec2 b0 = (uv - vec2(0.869, 0.155)) * vec2(2.133333, 1.0);
			vec2 b1 = (uv - vec2(0.928, 0.258)) * vec2(2.133333, 1.0);
			vec2 b2 = (uv - vec2(0.822, 0.376)) * vec2(2.133333, 1.0);
			float r0 = length(b0); float u0 = (r0 - 0.042) / 0.011;
			float r1 = length(b1); float u1 = (r1 - 0.064) / 0.013;
			float r2 = length(b2); float u2 = (r2 - 0.040) / 0.011;
			float b_rim = exp(-(u0 * u0)) + exp(-(u1 * u1)) + exp(-(u2 * u2));
			if (b_rim > 0.02) {
				float b_ang = r1 < 0.09 ? (r1 > 0.001 ? atan(b1.y, b1.x) : 0.0) : (r0 < 0.07 ? (r0 > 0.001 ? atan(b0.y, b0.x) : 0.0) : (r2 > 0.001 ? atan(b2.y, b2.x) : 0.0));
				vec3 b_irid = aero_corr_iridescent(b_ang * 0.15915 - spd_t * 0.22);
				col += b_irid * shoulder * min(b_rim, 1.0) * (0.14 + 0.18 * surge);
			}
		}
	}

	float is_aqua_orb = smoothstep(0.08, 0.26, (col.g * 0.56 + col.b * 0.44) - col.r * 0.78) * (1.0 - eff_floor * 0.88);
	is_aqua_orb *= smoothstep(0.14, 0.34, col.r) * smoothstep(0.42, 0.64, col.g);
	float orb_breath = 0.86 + 0.14 * sin(spd_t * 1.95 + uv.x * 12.5) + 0.04 * cos(spd_t * 3.10 - uv.x * 19.0);
	col += vec3(0.09, 0.22, 0.28) * is_aqua_orb * shoulder * orb_breath * (0.14 + 0.34 * surge);

	float stage_band = eff_floor * smoothstep(0.06, 0.52, eff_depth);
	float stage_luma = dot(col, vec3(0.299, 0.587, 0.114));
	float glare_tame = smoothstep(0.52, 0.88, stage_luma) * stage_band;
	col = mix(col, col * vec3(0.74, 0.87, 0.99), glare_tame * 0.32);
	float edge_x = abs(uv.x - 0.5) * 2.0;
	col *= 1.0 - smoothstep(0.74, 1.0, edge_x) * 0.04;

	if (surge > 0.01) {
		float wave_pos = fract(spd_t * 0.68);
		float wave_dist = abs(paint_order - wave_pos);
		float wave_band = exp(-(wave_dist * wave_dist) * 44.0) * surge;
		vec3 surge_irid = aero_corr_iridescent(uv.x * 1.2 - spd_t * 0.35);
		col += mix(surge_irid, vec3(0.90, 0.99, 1.00), 0.35) * shoulder * wave_band * (0.28 + 0.20 * coh);
	}

	return clamp(col, vec3(0.0), vec3(1.0));
}

vec3 maximalist_corr_jewel_prism(float phase) {
	vec3 ruby_col     = vec3(0.84, 0.22, 0.36);
	vec3 gold_col     = vec3(1.00, 0.90, 0.56);
	vec3 emerald_col  = vec3(0.18, 0.74, 0.58);
	vec3 sapphire_col = vec3(0.26, 0.50, 0.90);
	vec3 amethyst_col = vec3(0.64, 0.30, 0.82);
	float s = fract(phase) * 5.0;
	if (s < 1.0) {
		return mix(ruby_col, gold_col, s);
	} else if (s < 2.0) {
		return mix(gold_col, emerald_col, s - 1.0);
	} else if (s < 3.0) {
		return mix(emerald_col, sapphire_col, s - 2.0);
	} else if (s < 4.0) {
		return mix(sapphire_col, amethyst_col, s - 3.0);
	}
	return mix(amethyst_col, ruby_col, s - 4.0);
}

// World 5: 60 FPS Maximalist Gothic Stained-Glass x Wunderkammer Rotunda (full-world steady state)
vec3 sample_maximalist_steady(vec2 uv, vec3 style_tint, float flow_spd, float t, float surge) {
	float rot_dx = uv.x - 0.5;
	float eff_hor = 0.555 + 0.28 * rot_dx * rot_dx;
	float eff_floor = smoothstep(eff_hor - 0.018, eff_hor + 0.042, uv.y);
	float eff_depth = clamp((uv.y - eff_hor) / max(1.0 - eff_hor, 0.01), 0.0, 1.0);

	float spd_t = t * flow_spd;
	vec3 col = texture(van_gogh_oil_corridor, uv).rgb * style_tint;
	float luma = dot(col, vec3(0.299, 0.587, 0.114));
	float came_keep = smoothstep(0.08, 0.19, luma);
	vec3 shoulder = max(vec3(1.0) - col * 0.64, vec3(0.14));

	float is_gold_leaf = smoothstep(0.07, 0.22, col.r - col.b)
	                   * smoothstep(0.04, 0.18, col.g - col.b)
	                   * smoothstep(0.18, 0.46, luma) * came_keep;
	float upper_mask = 1.0 - eff_floor * 0.78;
	float sheen_a = 0.5 + 0.5 * sin(uv.x * 15.0 - uv.y * 9.0 - spd_t * 1.25);
	float sheen_b = 0.5 + 0.5 * cos(uv.x * 10.5 + uv.y * 11.5 - spd_t * 0.86 + 1.1);
	float filigree_gleam = (smoothstep(0.60, 0.95, sheen_a) * 0.65 + smoothstep(0.72, 0.97, sheen_b) * 0.38);
	float spec_crest = smoothstep(0.85, 0.985, sheen_a * sheen_b * 1.24);
	vec3 gold_tint = mix(vec3(1.00, 0.918, 0.627), vec3(1.00, 0.97, 0.84), spec_crest);
	col += gold_tint * shoulder * is_gold_leaf * upper_mask * (filigree_gleam * (0.15 + 0.24 * surge) + spec_crest * (0.18 + 0.24 * surge));

	if (eff_floor > 0.005) {
		float persp = 1.0 + (1.0 - eff_depth) * 1.25;
		vec2 m_uv = vec2(uv.x * 16.0 * persp, eff_depth * 9.5 * persp);
		float glint_a = 0.5 + 0.5 * sin(m_uv.x * 0.78 - m_uv.y * 0.58 - spd_t * 1.02);
		float glint_b = 0.5 + 0.5 * cos(m_uv.x * 0.54 + m_uv.y * 0.88 + spd_t * 0.74);
		float rosette_glint = smoothstep(0.70, 0.96, glint_a * glint_b * 1.22);
		float floor_calm = eff_floor * smoothstep(0.03, 0.22, eff_depth) * (1.0 - smoothstep(0.58, 0.94, eff_depth) * 0.82);
		float is_floor_brass = smoothstep(0.04, 0.16, col.r - col.b) * smoothstep(0.02, 0.13, col.g - col.b) * smoothstep(0.08, 0.28, luma);
		col += vec3(1.00, 0.918, 0.627) * shoulder * is_floor_brass * (0.35 + 0.65 * rosette_glint) * floor_calm * (0.14 + 0.14 * surge);
		vec3 marble_prism = maximalist_corr_jewel_prism(uv.x * 1.15 + eff_depth * 0.45 - spd_t * 0.05);
		vec3 marble_sheen = mix(vec3(0.84, 0.88, 0.92), marble_prism, 0.36);
		col += marble_sheen * shoulder * rosette_glint * floor_calm * (0.065 + 0.095 * surge) * came_keep;
	}

	float is_amber_lamp = smoothstep(0.18, 0.38, col.r - col.b) * smoothstep(0.42, 0.78, luma) * (1.0 - eff_floor * 0.92);
	float lamp_flicker = 0.88 + 0.08 * sin(spd_t * 2.35 + uv.x * 16.5)
	                   + 0.04 * cos(spd_t * 4.30 - uv.x * 24.0)
	                   + 0.02 * sin(spd_t * 7.10 + uv.x * 37.0);
	col += vec3(0.28, 0.18, 0.052) * is_amber_lamp * shoulder * lamp_flicker * (0.22 + 0.44 * surge);

	vec2 rose_d = (uv - vec2(0.359, 0.166)) * vec2(2.133333, 1.0);
	float rose_r = length(rose_d);
	if (rose_r < 0.34 && eff_floor < 0.85) {
		float rose_ang = rose_r > 0.001 ? atan(rose_d.y, rose_d.x) : 0.0;
		float petal_c = cos(rose_ang * 16.0 - spd_t * 0.42);
		float petal_glow = 0.72 + 0.42 * (petal_c * petal_c) * (1.0 - smoothstep(0.18, 0.28, rose_r));
		float rose_glow = exp(-(rose_r * rose_r) / 0.042) * (0.84 + 0.16 * sin(spd_t * 1.45 - rose_r * 16.0)) * petal_glow;
		vec3 jewel = maximalist_corr_jewel_prism(rose_ang / TAU + spd_t * 0.038);
		col += mix(vec3(1.00, 0.88, 0.56), jewel, 0.48) * shoulder * rose_glow * came_keep * (1.0 - eff_floor * 0.85) * (0.16 + 0.24 * surge);
	}
	if (uv.x > 0.522 && uv.x < 0.754 && uv.y > 0.012 && uv.y < 0.412) {
		float dome_fade = (1.0 - smoothstep(0.390, 0.412, uv.y)) * smoothstep(0.522, 0.538, uv.x) * (1.0 - smoothstep(0.738, 0.754, uv.x));
		float cool_dome = 1.0 - smoothstep(0.08, 0.22, col.r - col.b);
		float is_star = smoothstep(0.18, 0.42, luma) * cool_dome * dome_fade;
		float tw = 0.55 + 0.45 * sin(spd_t * 2.9 + uv.x * 68.0 + uv.y * 46.0);
		col += vec3(1.00, 0.92, 0.64) * shoulder * is_star * tw * (0.34 + 0.30 * surge);
		float neb_n = vg_vnoise(vec2(uv.x * 11.0 - spd_t * 0.06, uv.y * 9.0 + spd_t * 0.04));
		float is_velvet = smoothstep(0.01, 0.08, col.b - col.r * 1.12) * dome_fade;
		col += vec3(0.04, 0.07, 0.18) * shoulder * is_velvet * smoothstep(0.35, 0.82, neb_n) * (0.45 + 0.30 * surge);
	}
	if ((uv.x < 0.215 || uv.x > 0.785) && uv.y < 0.49) {
		float is_emerald = smoothstep(0.02, 0.11, col.g - col.r * 1.12) * smoothstep(0.10, 0.34, luma) * came_keep;
		float jar_pulse = 0.68 + 0.32 * sin(spd_t * 2.15 + uv.x * 22.0 + uv.y * 14.0);
		col += vec3(0.08, 0.34, 0.22) * shoulder * is_emerald * jar_pulse * (0.36 + 0.30 * surge);
	}

	float max_seam_u = (uv.y - eff_hor) * 32.0;
	float base_seam = exp(-(max_seam_u * max_seam_u));
	col *= 1.0 - base_seam * 0.06;
	float stage_band = eff_floor * smoothstep(0.14, 0.58, eff_depth);
	float glare_tame = smoothstep(0.46, 0.86, luma) * stage_band;
	col = mix(col, col * vec3(0.88, 0.87, 0.92), glare_tame * 0.20);
	float edge_x = abs(uv.x - 0.5) * 2.0;
	col *= 1.0 - smoothstep(0.68, 1.0, edge_x) * 0.12;

	if (surge > 0.01) {
		vec4 fs = texture(van_gogh_corridor_flow, uv);
		float coh = fs.b;
		float paint_order = fs.a;
		float wave_pos = fract(spd_t * 0.65);
		float wave_dist = abs(paint_order - wave_pos);
		float wave_band = exp(-(wave_dist * wave_dist) * 52.0) * surge * came_keep;
		vec3 surge_prism = maximalist_corr_jewel_prism(uv.x * 1.4 - spd_t * 0.28);
		col += mix(vec3(1.00, 0.918, 0.627), surge_prism, 0.34) * shoulder * wave_band * (0.24 + 0.18 * coh);
	}

	return clamp(col, vec3(0.0), vec3(1.0));
}

// World 6: Stepped ANSI BBS Orbital Mainframe Abyss (full-world steady state, ZERO UV warp!)
vec3 sample_ascii_steady(vec2 uv, vec3 style_tint, float flow_spd, float t, float surge) {
	bool has_flow = false;
	float coh = 0.5;
	float paint_order = 1.0;

	float eff_hor = 0.4875;
	float eff_floor = smoothstep(eff_hor - 0.010, eff_hor + 0.025, uv.y);
	float eff_depth = clamp((uv.y - eff_hor) / (1.0 - eff_hor), 0.0, 1.0);

	float spd_t = t * flow_spd;
	float qt = floor(spd_t * 12.0) / 12.0;
	float frame_idx = floor(qt * 12.0);

	vec3 col = texture(van_gogh_oil_corridor, uv).rgb * style_tint;
	float luma = dot(col, vec3(0.299, 0.587, 0.114));
	float glyph_ink = smoothstep(0.06, 0.24, luma);

	vec2 glyph_cell = floor(uv * vec2(256.0, 80.0));
	vec2 cell_uv = (glyph_cell + 0.5) / vec2(256.0, 80.0);
	float cell_rnd = vg_hash21(glyph_cell + vec2(frame_idx * 0.29, 17.3));

	float upper_wall = 1.0 - smoothstep(0.10, 0.72, eff_floor);
	vec2 boss_d = (uv - vec2(0.65, 0.32)) * vec2(2.15, 2.75);
	float boss_backdrop = exp(-dot(boss_d, boss_d));
	float is_gold_lamp = smoothstep(0.14, 0.34, col.r - col.b) * smoothstep(0.24, 0.66, luma) * (1.0 - eff_floor * 0.90);
	float hall_calm = 1.0 - upper_wall * (0.10 * boss_backdrop * (1.0 - is_gold_lamp * 0.70));

	float cell_breath = 0.96 + 0.04 * sin(qt * 12.0 + cell_rnd * TAU);
	col *= mix(1.0, cell_breath, 0.35 + 0.65 * glyph_ink) * hall_calm;
	vec3 shoulder = max(vec3(1.0) - col * 0.48, vec3(0.22));

	float lamp_breath = 0.80 + 0.16 * sin(spd_t * 1.95 + cell_uv.x * 11.0) + 0.06 * cos(spd_t * 4.2 - cell_uv.x * 19.0);
	float lamp_spark = 0.92 + 0.08 * sin(qt * 8.4 + cell_uv.x * 23.0);
	float lamp_mod = lamp_breath * lamp_spark * (1.0 - 0.30 * boss_backdrop);
	col += vec3(0.30, 0.22, 0.058) * is_gold_lamp * shoulder * lamp_mod * (0.34 + 0.44 * surge);

	if (eff_floor < 0.60) {
		vec2 orb_d = (cell_uv - vec2(0.637, 0.259)) * vec2(2.133333, 1.0);
		float orb_r = length(orb_d);
		bool in_dyson_sky = (uv.x > 0.376 && uv.x < 0.890 && uv.y < 0.415) && !(uv.x < 0.405 && uv.y > 0.250);
		if (in_dyson_sky && orb_r > 0.10 && orb_r < 0.58) {
			float orb_ang = orb_r > 0.001 ? atan(orb_d.y, orb_d.x) : 0.0;
			if (glyph_ink > 0.12) {
				if (!has_flow) {
					vec4 fs = texture(van_gogh_corridor_flow, uv);
					coh = fs.b;
					paint_order = fs.a;
					has_flow = true;
				}
				bool inner_ring = orb_r < 0.235;
				float spin_phase = inner_ring ? (orb_ang * 3.0 + spd_t * 2.75) : (orb_ang * 3.0 - spd_t * 2.15 + orb_r * 5.0);
				float ring_pulse = smoothstep(0.52, 0.98, 0.5 + 0.5 * sin(spin_phase));
				vec3 ring_col = inner_ring
					? mix(vec3(0.20, 0.98, 0.68), vec3(1.00, 0.86, 0.42), 0.35 + 0.35 * cos(orb_ang * 2.0 - spd_t * 1.4))
					: mix(vec3(0.12, 0.93, 1.00), vec3(0.20, 0.96, 0.62), 0.5 + 0.5 * cos(orb_ang * 2.0 + spd_t * 1.1));
				col += ring_col * shoulder * glyph_ink * (0.35 + 0.65 * coh) * ring_pulse * (0.36 + 0.36 * surge) * (1.0 - eff_floor);
			}
			float acc_u = (orb_r - 0.155) / 0.026;
			float acc_glow = exp(-(acc_u * acc_u)) * (0.70 + 0.30 * sin(spd_t * 1.9 - orb_ang * 2.0));
			col += vec3(0.08, 0.20, 0.34) * shoulder * acc_glow * (0.20 + 0.18 * surge) * (1.0 - 0.45 * boss_backdrop);
		}
		bool in_monolith_zone = ((uv.x < 0.402) && !(uv.x > 0.374 && uv.y < 0.255)) || (uv.x > 0.892);
		if (in_monolith_zone && glyph_ink > 0.14) {
			float col_rnd = vg_hash21(vec2(glyph_cell.x, 7.1));
			float col_active = step(0.58, col_rnd);
			if (col_active > 0.5) {
				if (!has_flow) {
					vec4 fs = texture(van_gogh_corridor_flow, uv);
					coh = fs.b;
					paint_order = fs.a;
					has_flow = true;
				}
				float cascade_p = fract(uv.y * 2.35 - spd_t * (0.36 + 0.32 * col_rnd) + col_rnd * 5.0);
				float cascade_u = (cascade_p - 0.90) * 16.0;
				float cascade_head = exp(-(cascade_u * cascade_u));
				float cascade_tail = smoothstep(0.46, 0.90, cascade_p) * (1.0 - smoothstep(0.90, 0.98, cascade_p));
				vec3 cascade_col = mix(vec3(0.086, 0.933, 1.000), vec3(0.141, 1.000, 0.620), fract(col_rnd * 3.7));
				col += cascade_col * shoulder * glyph_ink * col_active * (0.45 + 0.55 * coh) * (cascade_tail * 0.30 + cascade_head * (0.50 + 0.28 * surge));
			}
			float is_bar = smoothstep(0.04, 0.16, max(col.r, col.g) - col.b * 0.88) * smoothstep(0.24, 0.50, luma);
			float eq_scan = smoothstep(0.55, 0.95, 0.5 + 0.5 * sin(uv.x * 54.0 - qt * 7.5 + glyph_cell.y * 1.7));
			col += vec3(0.22, 0.95, 0.72) * shoulder * is_bar * eq_scan * (0.30 + 0.25 * surge);
		}
		if (eff_floor < 0.20 && glyph_ink > 0.30) {
			float spark_rnd = vg_hash21(glyph_cell + vec2(frame_idx * 0.61, 29.3));
			float data_spark = step(0.984, spark_rnd) * (1.0 - 0.55 * boss_backdrop);
			vec3 spark_col = mix(vec3(0.949, 1.000, 1.000), vec3(1.000, 0.910, 0.478), step(0.992, spark_rnd));
			col += spark_col * shoulder * data_spark * (0.46 + 0.28 * surge);
		}
	}

	if (eff_floor > 0.005) {
		if (!has_flow) {
			vec4 fs = texture(van_gogh_corridor_flow, uv);
			coh = fs.b;
			paint_order = fs.a;
			has_flow = true;
		}
		float fy_exact = clamp((uv.y - 0.4875) / 0.5125, 0.0, 1.0);
		float depth_exact = 1.0 / (0.19 + fy_exact * 1.28);
		float uv_z = depth_exact * 2.55;
		float uv_x = (uv.x - 0.50) * depth_exact * 6.8;
		float rail_dist = abs(uv_x - round(uv_x));
		float tie_dist = abs(uv_z - round(uv_z));
		float rail_mask = 1.0 - smoothstep(0.05, 0.17, rail_dist);
		float tie_mask = 1.0 - smoothstep(0.06, 0.20, tie_dist);
		float trace_geom = max(rail_mask, tie_mask * 0.62);

		vec2 p_d = (vec2(uv.x, fy_exact) - vec2(0.24, 0.40)) * vec2(3.4, 2.6);
		vec2 b_d = (vec2(uv.x, fy_exact) - vec2(0.66, 0.34)) * vec2(2.6, 2.6);
		float player_spot = exp(-dot(p_d, p_d));
		float boss_spot = exp(-dot(b_d, b_d));
		float stage_spot = 0.78 + 0.36 * max(player_spot, boss_spot);
		col *= mix(0.95, 1.08, clamp((stage_spot - 0.78) / 0.36, 0.0, 1.0));

		float rail_id = round(uv_x);
		float rail_rnd = vg_hash21(vec2(rail_id, 11.3));
		float bus_phase = fract(uv_z * 0.22 + spd_t * (0.36 + 0.20 * rail_rnd) + rail_rnd * 3.1);
		float bus_u = (bus_phase - 0.88) * 15.0;
		float bus_crest = exp(-(bus_u * bus_u));
		float bus_wake = smoothstep(0.46, 0.88, bus_phase) * (1.0 - smoothstep(0.88, 0.97, bus_phase));

		float z_phase = fract(uv_z * 0.16 + spd_t * 0.25);
		float z_u = (z_phase - 0.90) * 14.0;
		float z_head = exp(-(z_u * z_u));
		float z_trail = smoothstep(0.50, 0.90, z_phase) * (1.0 - smoothstep(0.90, 0.98, z_phase));
		float aisle_w = 0.5 + 0.5 * sin(abs(uv_x) * 1.35 - spd_t * 2.1 + uv_z * 0.48);
		float aisle_pulse = smoothstep(0.64, 0.96, aisle_w);

		float floor_calm = eff_floor * smoothstep(0.015, 0.14, eff_depth) * (1.0 - smoothstep(0.66, 0.96, eff_depth) * 0.74);
		float flow_weight = (0.45 + 0.55 * coh) * stage_spot;
		float center_rail = 1.0 - smoothstep(0.25, 1.65, abs(rail_id));
		vec3 base_runway = mix(vec3(0.10, 0.86, 1.00), vec3(0.16, 1.00, 0.68), center_rail * 0.72 + (0.20 + 0.16 * sin(rail_id * 1.7)));
		vec3 bus_col = mix(base_runway, vec3(1.00, 0.86, 0.42), (1.0 - step(0.5, abs(rail_id))) * 0.32 * bus_crest);
		float rail_gain = 0.18 + 0.82 * trace_geom;
		col += bus_col * shoulder * glyph_ink * floor_calm * flow_weight * rail_gain * (bus_wake * 0.38 + z_trail * 0.22 + aisle_pulse * 0.16 + 0.24 * surge * bus_wake);
		col += mix(bus_col, vec3(0.949, 1.000, 1.000), 0.46) * shoulder * glyph_ink * floor_calm * flow_weight * rail_gain * (bus_crest * 0.48 + z_head * 0.26) * (1.0 + 0.35 * surge);
	}

	float refresh_d = fract(uv.y - spd_t * 0.14) - 0.5;
	float refresh_bar = exp(-(refresh_d * refresh_d) * 96.0) * glyph_ink;
	col += vec3(0.18, 0.86, 0.98) * shoulder * refresh_bar * (0.14 + 0.18 * surge);

	float edge_x = abs(uv.x - 0.5) * 2.0;
	col *= 1.0 - smoothstep(0.72, 1.0, edge_x) * 0.10;

	if (surge > 0.01) {
		if (!has_flow) {
			vec4 fs = texture(van_gogh_corridor_flow, uv);
			coh = fs.b;
			paint_order = fs.a;
			has_flow = true;
		}
		float wave_pos = fract(qt * 0.72);
		float wave_dist = abs(paint_order - wave_pos);
		float wave_band = exp(-(wave_dist * wave_dist) * 62.0) * surge;
		float tier = fract(glyph_cell.y * 0.25 + frame_idx * 0.15);
		vec3 surge_col = tier < 0.34 ? vec3(0.086, 0.933, 1.000) : (tier < 0.68 ? vec3(0.141, 1.000, 0.620) : vec3(1.000, 0.831, 0.278));
		col += surge_col * shoulder * wave_band * (0.18 + 0.32 * glyph_ink);
	}

	return clamp(col, vec3(0.0), vec3(1.0));
}

void fragment() {
	float t = (time_sec >= 0.0 ? time_sec : TIME) + time_offset;
	float vg_p = clamp(van_gogh_progress, 0.0, 1.0);
	float vg_s = clamp(van_gogh_surge, 0.0, 1.0);
	float ui_bottom_calm = 1.0 - smoothstep(0.84, 0.98, UV.y) * 0.24;

	vec3 col;
	if (van_gogh_has_tex <= 0.5) {
		col = vec3(0.0);
	} else if (style_motion_mode > 5.5) {
		col = sample_ascii_steady(UV, style_target_tint, style_flow_speed, t, vg_s);
	} else if (style_motion_mode > 4.5) {
		col = sample_maximalist_steady(UV, style_target_tint, style_flow_speed, t, vg_s);
	} else if (style_motion_mode > 3.5) {
		col = sample_aero_steady(UV, style_target_tint, style_flow_speed, t, vg_s);
	} else if (style_motion_mode > 2.5) {
		col = sample_inkwash_steady(UV, style_target_tint, style_flow_speed, t, vg_p, vg_s);
	} else if (style_motion_mode > 1.5) {
		col = sample_picasso_steady(UV, style_target_tint, style_flow_speed, t, vg_s);
	} else {
		col = sample_collage_steady(UV, style_target_tint, style_flow_speed, t, vg_s);
	}

	COLOR = vec4(clamp(col * ui_bottom_calm, vec3(0.0), vec3(1.0)), 1.0);
}
