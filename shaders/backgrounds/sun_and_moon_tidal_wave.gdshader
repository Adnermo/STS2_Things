shader_type canvas_item;
render_mode unshaded, blend_mix;

// "Sun and Moon" (“日与月”) — Painterly Atmospheric Sea-Spray Mist & Feathered Caustic Deck Wash.
// Driven by the 4-stage combat state machine (SurgeIn -> HoldFlood -> RecedeOut):
//   - pass_mode < 0.5 (TidalWaveRear, behind the ruined carriage wall & steel sill):
//       Pure painterly atmospheric sea-spray mist & translucent horizon surge plumes drifting
//       across the broken window line in seamless color harmony with the optical sea
//       (silver-indigo in Moon, glacial vapor in Frost Moon, crimson haze in Blood Moon,
//       smoky obsidian-amber coronal haze in Total Solar Eclipse). Soft feathered alpha <= 0.62,
//       zero cartoon wave silhouettes or outlines.
//   - pass_mode >= 0.5 (TidalWaveFront, sweeping across the dark carriage floor & heroes' boots):
//       Physically feathered translucent sea-water wash, delicate shimmering caustic ripples,
//       and fine gossamer spray wisps gently fading to zero at all edges — zero hard shoreline
//       contour or cartoon border ring.

uniform highp float time_sec = -1.0;
uniform highp float travel_offset = 0.0;
uniform float tide_flow_time = 0.0;
uniform float tide_flood_level : hint_range(0.0, 1.0) = 0.0;
uniform float tide_recede : hint_range(0.0, 1.0) = 0.0;
uniform float tide_hit_pulse : hint_range(0.0, 1.0) = 0.0;
uniform float pass_mode : hint_range(0.0, 1.0) = 0.0;
uniform float blood_moon_mix : hint_range(0.0, 1.0) = 0.0;
uniform float frost_chill_mix : hint_range(0.0, 1.0) = 0.0;
uniform float eclipse_mix : hint_range(0.0, 1.0) = 0.0;
uniform float horizon_y = 0.472;
uniform float mobile_mode = 0.0;
uniform vec2 uv_x_range = vec2(0.0, 1.0);
uniform vec2 uv_y_range = vec2(0.0, 1.0);

const float NOISE_PERIOD = 256.0;

float hash21(highp vec2 p) {
	highp vec2 w = mod(p, NOISE_PERIOD);
	highp vec3 p3 = fract(vec3(w.xyx) * vec3(0.1031, 0.1030, 0.0973));
	p3 += dot(p3, p3.yzx + 33.33);
	return fract((p3.x + p3.y) * p3.z);
}

vec2 hash22(highp vec2 p) {
	highp vec2 w = mod(p, NOISE_PERIOD);
	highp vec3 p3 = fract(vec3(w.xyx) * vec3(0.1031, 0.1030, 0.0973));
	p3 += dot(p3, p3.yzx + 33.33);
	return fract((p3.xx + p3.yz) * p3.zy);
}

float vnoise(highp vec2 p) {
	highp vec2 i = floor(p);
	vec2 f = vec2(p - i);
	highp vec2 i0 = mod(i, NOISE_PERIOD);
	highp vec2 i1 = mod(i0 + 1.0, NOISE_PERIOD);
	vec2 u = f * f * f * (f * (f * 6.0 - 15.0) + 10.0);
	return mix(
		mix(hash21(i0), hash21(vec2(i1.x, i0.y)), u.x),
		mix(hash21(vec2(i0.x, i1.y)), hash21(i1), u.x),
		u.y);
}

float fbm2(vec2 p) {
	const mat2 rot = mat2(vec2(0.80, -0.60), vec2(0.60, 0.80));
	return 0.65 * vnoise(p) + 0.35 * vnoise(rot * p * 2.04 + vec2(7.3, 13.1));
}

float fbm3(vec2 p) {
	float v = 0.0;
	float a = 0.54;
	const mat2 rot = mat2(vec2(0.80, -0.60), vec2(0.60, 0.80));
	for (int i = 0; i < 3; i++) {
		v += a * vnoise(p);
		p = rot * p * 2.04 + vec2(7.3, 13.1);
		a *= 0.5;
	}
	return v;
}

// Fast 3x3 Cellular Voronoi for delicate watery caustic filaments
vec2 voronoi_cells(vec2 p, float phase) {
	vec2 n = floor(p);
	vec2 f = fract(p);
	float f1 = 8.0;
	float f2 = 8.0;
	for (int j = -1; j <= 1; j++) {
		for (int i = -1; i <= 1; i++) {
			vec2 g = vec2(float(i), float(j));
			vec2 o = hash22(n + g);
			o = 0.5 + 0.44 * sin(phase + 6.28318 * o);
			vec2 d = g + o - f;
			float dist = dot(d, d);
			if (dist < f1) {
				f2 = f1;
				f1 = dist;
			} else if (dist < f2) {
				f2 = dist;
			}
		}
	}
	return vec2(sqrt(f1), sqrt(f2) - sqrt(f1));
}

void fragment() {
	vec2 full_uv = vec2(mix(uv_x_range.x, uv_x_range.y, UV.x), mix(uv_y_range.x, uv_y_range.y, UV.y));
	float flood = clamp(tide_flood_level, 0.0, 1.0);
	float recede = clamp(tide_recede, 0.0, 1.0);
	if (flood <= 0.002 || recede >= 0.998) {
		discard;
	}

	float t = (time_sec >= 0.0 ? time_sec : TIME);
	float ft = tide_flow_time;
	float blood = clamp(blood_moon_mix, 0.0, 1.0);
	float frost = clamp(frost_chill_mix, 0.0, 1.0);
	float ecl = clamp(eclipse_mix, 0.0, 1.0);
	float hit = clamp(tide_hit_pulse, 0.0, 1.0);

	// Shared optical sea color harmony (Silver Moon / Frost Vapor / Blood Mist / Eclipse Coronal Haze)
	vec3 mist_deep = mix(mix(vec3(0.115, 0.215, 0.405), vec3(0.185, 0.460, 0.655), frost * 0.78), vec3(0.290, 0.048, 0.068), blood);
	vec3 mist_mid  = mix(mix(vec3(0.320, 0.505, 0.725), vec3(0.460, 0.790, 0.910), frost * 0.78), vec3(0.640, 0.165, 0.135), blood);
	vec3 mist_lit  = mix(mix(vec3(0.840, 0.930, 1.000), vec3(0.910, 0.990, 1.000), frost * 0.80), vec3(1.000, 0.680, 0.520), blood * 0.82);

	vec3 wash_deep = mix(mix(vec3(0.025, 0.075, 0.185), vec3(0.050, 0.175, 0.325), frost * 0.74), vec3(0.145, 0.022, 0.038), blood);
	vec3 wash_spec = mix(mix(vec3(0.560, 0.820, 0.980), vec3(0.720, 0.960, 1.000), frost * 0.80), vec3(0.960, 0.420, 0.260), blood);
	vec3 wash_hi   = mix(mix(vec3(0.880, 0.965, 1.000), vec3(0.930, 0.995, 1.000), frost * 0.80), vec3(1.000, 0.740, 0.560), blood * 0.80);

	if (ecl > 0.002) {
		mist_deep = mix(mist_deep, vec3(0.052, 0.046, 0.105), ecl);
		mist_mid  = mix(mist_mid,  vec3(0.320, 0.265, 0.340), ecl);
		mist_lit  = mix(mist_lit,  mix(vec3(0.940, 0.780, 0.560), vec3(1.000, 0.880, 0.620), 0.45 + 0.35 * hit), ecl);

		wash_deep = mix(wash_deep, vec3(0.022, 0.020, 0.058), ecl);
		wash_spec = mix(wash_spec, vec3(0.620, 0.580, 0.740), ecl);
		wash_hi   = mix(wash_hi,   mix(vec3(0.950, 0.880, 0.760), vec3(1.000, 0.900, 0.640), 0.50 + 0.30 * hit), ecl);
	}

	if (pass_mode < 0.5) {
		// === PASS 0: PAINTERLY ATMOSPHERIC SEA-SPRAY MIST & TRANSLUCENT HORIZON SURGE PLUMES ===
		if (full_uv.y > horizon_y + 0.024 || full_uv.y < horizon_y - 0.34) {
			discard;
		}
		float surge_env = smoothstep(0.04, 0.62, flood) * (1.0 - smoothstep(0.14, 0.96, recede));
		if (surge_env < 0.004) {
			discard;
		}

		// Height above the broken window sill / ocean breach line
		float h_above = max(0.0, horizon_y + 0.008 - full_uv.y);
		float reach_base = mix(0.085, 0.205, surge_env) + hit * 0.026;
		float cx_lift = (full_uv.x - 0.50) / 0.34;
		float center_lift = exp(-(cx_lift * cx_lift));

		// Wind-sheared horizontal drift (sweeps smoothly across the moving train breach)
		float wind_x1 = full_uv.x * 5.2 + travel_offset * 0.48 + ft * 0.52 + h_above * 3.2;
		float wind_x2 = full_uv.x * 9.8 + travel_offset * 0.72 + ft * 0.88 + h_above * 5.4;

		// Soft billowing painterly mist layer 1 (broad atmospheric sea-vapor bank)
		float warp_a = (fbm2(vec2(wind_x1 * 0.65, full_uv.y * 7.0 - ft * 0.55)) - 0.5) * 0.85;
		float cloud_far = fbm3(vec2(wind_x1 + warp_a, full_uv.y * 10.5 - ft * 0.72 + 1.4));
		float crest_far = reach_base * (0.68 + 0.32 * center_lift) * (0.68 + 0.64 * cloud_far);
		float env_far = (1.0 - smoothstep(crest_far * 0.12, crest_far + 0.075, h_above))
			* (1.0 - smoothstep(horizon_y - 0.012, horizon_y + 0.022, full_uv.y));
		float mist_far = env_far * smoothstep(0.24, 0.78, cloud_far) * 0.56;

		// Soft billowing painterly mist layer 2 (buoyant translucent surge plumes + fine wind-torn spray wisps)
		float warp_b = (fbm2(vec2(wind_x2 * 0.55 + 3.1, full_uv.y * 11.0 - ft * 0.95)) - 0.5) * 1.05;
		float cloud_near = fbm3(vec2(wind_x2 + warp_b, full_uv.y * 16.0 - ft * 1.18 + 4.7));
		float plume_reach = reach_base * (0.52 + 0.48 * center_lift) * (0.62 + 0.72 * cloud_near);
		float env_near = (1.0 - smoothstep(plume_reach * 0.06, plume_reach + 0.055, h_above))
			* (1.0 - smoothstep(horizon_y - 0.008, horizon_y + 0.020, full_uv.y));
		float mist_near = env_near * smoothstep(0.32, 0.82, cloud_near) * (0.48 + 0.22 * hit);

		// Delicate fine wind-blown spray filaments skimming just above the agitated horizon
		float spray_n = fbm2(vec2(full_uv.x * 18.0 + travel_offset * 1.05 + ft * 1.45 + h_above * 9.0, full_uv.y * 28.0 - ft * 1.4 + t * 0.25));
		float spray_band = exp(-h_above * 19.0) * smoothstep(0.46, 0.86, spray_n) * (0.34 + 0.36 * hit);

		// Soft horizon base hug so mist merges seamlessly with the surging optical sea below
		float horizon_hug = exp(-h_above * 26.0) * (0.28 + 0.24 * cloud_far);
		float side_soft = smoothstep(0.02, 0.16, full_uv.x) * (1.0 - smoothstep(0.84, 0.98, full_uv.x));

		float density = clamp((mist_far + mist_near * 0.82 + spray_band * 0.65 + horizon_hug) * surge_env * side_soft, 0.0, 1.0);
		if (density < 0.004) {
			discard;
		}

		// Center Moonpath / Eclipse Corona backlit scattering through the mist plumes
		float cx_back = (full_uv.x - 0.50) / 0.25;
		float backlit = exp(-(cx_back * cx_back)) * (1.0 - smoothstep(0.02, 0.24, h_above));
		float top_luma = smoothstep(0.01, 0.13, h_above) * (0.42 + 0.58 * cloud_near);

		vec3 col = mix(mist_deep, mist_mid, smoothstep(0.18, 0.72, cloud_far * 0.55 + cloud_near * 0.45));
		col = mix(col, mist_lit, clamp(backlit * 0.68 + top_luma * 0.44 + spray_band * 0.55 + hit * 0.18, 0.0, 1.0));

		// Strictly soft feathered alpha (<= 0.62), zero hard edges!
		float out_a = clamp(density * (0.54 + 0.08 * hit), 0.0, 0.62);
		COLOR = vec4(clamp(col, vec3(0.0), vec3(1.0)), out_a);
	} else {
		// === PASS 1: PHYSICALLY FEATHERED TRANSLUCENT SEA-WATER WASH & FINE SHIMMERING CAUSTIC RIPPLES ===
		if (full_uv.y < horizon_y - 0.012) {
			discard;
		}
		float rush_in = smoothstep(0.24, 0.94, flood);
		float retract = smoothstep(0.0, 0.92, recede);
		float reach = rush_in * (1.0 - retract * 0.85);
		float vis_env = smoothstep(0.18, 0.42, flood) * (1.0 - smoothstep(0.72, 0.99, recede));
		if (vis_env < 0.004 || reach < 0.005) {
			discard;
		}

		float side_fade = smoothstep(0.05, 0.24, full_uv.x) * (1.0 - smoothstep(0.76, 0.95, full_uv.x));
		float x_s = full_uv.x + travel_offset * 0.18;

		// Smooth gently-undulating reach extent (broad silky feather — ZERO hard scalloped cartoon edge!)
		float warp_n = fbm2(vec2(x_s * 5.4 + 1.7, ft * 0.55));
		float front_y = mix(horizon_y + 0.06, 0.92, reach * (0.80 + 0.20 * side_fade))
			+ (warp_n - 0.5) * 0.095 * vis_env;

		float back_fade = smoothstep(horizon_y - 0.004, horizon_y + 0.110, full_uv.y);
		float front_feather = (1.0 - smoothstep(front_y - 0.115, front_y + 0.115, full_uv.y));
		float bottom_fade = 1.0 - smoothstep(0.80, 0.97, full_uv.y);
		float sheet_env = front_feather * back_fade * bottom_fade * side_fade;
		if (sheet_env < 0.004) {
			discard;
		}

		// Advect smoothly inward during SurgeIn/HoldFlood and reverse gently during RecedeOut
		float flow_sign = mix(1.0, -0.75, smoothstep(0.05, 0.36, recede));
		float deck_t = clamp((full_uv.y - horizon_y) / max(0.94 - horizon_y, 0.1), 0.0, 1.0);

		// Perspective horizontal expansion + smooth organic turbulence warp (2-octave FBM saves ~33% noise ALU!)
		float px_scale = mix(28.0, 17.5, deck_t);
		float flow_y = full_uv.y * 18.0 - ft * 3.8 * flow_sign;
		vec2 turb = vec2(
			(fbm2(vec2(x_s * 9.0, full_uv.y * 10.0 - ft * 1.6 * flow_sign)) - 0.5) * 2.4,
			(fbm2(vec2(x_s * 11.0 + 4.3, full_uv.y * 12.0 - ft * 2.1 * flow_sign)) - 0.5) * 1.9
		);

		float ripple_mod = fbm2(vec2(x_s * 12.5 + turb.x * 0.45, full_uv.y * 15.0 - ft * 3.1 * flow_sign));
		float ripple_w = smoothstep(0.32, 0.78, ripple_mod);

		float cx_fan = (full_uv.x - 0.50) / mix(0.28, 0.46, deck_t);
		float center_fan = exp(-(cx_fan * cx_fan));

		// Skip expensive 9-cell Voronoi caustic web whenever ripple mask is zero (~40% of water wash pixels!)
		float caustics = 0.0;
		if (ripple_w > 0.01) {
			vec2 vor = voronoi_cells(vec2(x_s * px_scale, flow_y * 0.85) + turb, ft * 2.1 + t * 0.35);
			float caustic_web = pow(max((1.0 - smoothstep(0.015, 0.20, vor.y)), 0.0001), 1.65);
			caustics = caustic_web * ripple_w * (0.32 + 0.88 * center_fan);
		}

		// Delicate shallow water-ripple sheen bands gliding around the heroes' boots
		float sweep_phase = fract(deck_t * 2.4 - ft * 1.15 * flow_sign + (warp_n - 0.5) * 0.28);
		float sw_d = (sweep_phase - 0.24) / 0.11;
		float sweep_sheen = exp(-(sw_d * sw_d))
			* smoothstep(0.24, 0.50, deck_t) * (1.0 - smoothstep(0.80, 0.98, deck_t))
			* (0.42 + 0.58 * ripple_mod) * (0.55 + 0.45 * hit) * (1.0 - smoothstep(0.12, 0.55, recede));

		// Sleek perspective-stretched horizontal gossamer spray streaks around boots (zero puffy round grey clouds!)
		float wisp_n = fbm2(vec2(x_s * 9.5 - ft * 1.35 + turb.x * 0.22, full_uv.y * 36.0 - ft * 2.6 * flow_sign));
		float boot_band = smoothstep(0.56, 0.70, full_uv.y) * (1.0 - smoothstep(0.82, 0.94, full_uv.y));
		float spray_wisps = smoothstep(0.58, 0.88, wisp_n) * boot_band * (0.28 + 0.32 * hit);
		float micro_glint = smoothstep(0.82, 0.93, vnoise(vec2(x_s * 68.0 - ft * 1.8, full_uv.y * 54.0 - ft * 6.5 * flow_sign)))
			* boot_band * (0.45 + 0.55 * center_fan);

		// Keep upper hero torsos & helmets ultra-clean; concentrate wash & ripples around boots and floor
		float hero_clear = mix(0.20, 1.0, smoothstep(0.56, 0.74, full_uv.y));

		// Translucent wet water wash color + luminous specular caustic veins & fine mist wisps
		vec3 col = mix(wash_deep, wash_spec, clamp(ripple_mod * 0.52 + sweep_sheen * 0.42, 0.0, 1.0));
		float spec_mix = clamp(caustics * (0.72 + 0.25 * hit) + sweep_sheen * 0.48 + spray_wisps * 0.52 + micro_glint * 0.85, 0.0, 1.0);
		col = mix(col, wash_hi, spec_mix);

		// Subtle glassy floor wash (~0.15) rising smoothly on caustic specular glints (~0.52 max) — zero outline ring!
		float base_wash = (0.14 + 0.08 * ripple_mod) * (0.68 + 0.32 * center_fan);
		float alpha = (base_wash + caustics * 0.30 + sweep_sheen * 0.16 + spray_wisps * 0.18 + micro_glint * 0.28)
			* hero_clear * vis_env * sheet_env;

		COLOR = vec4(clamp(col, vec3(0.0), vec3(1.0)), clamp(alpha, 0.0, 0.56));
	}
}
