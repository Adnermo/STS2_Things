shader_type canvas_item;
render_mode unshaded;

// Coastal Waiting Station (Act 3 "The Journey" / 海滨候车站火堆)
// Silky-smooth, unhurried painterly 2D matte-gouache twilight ocean & meditative lapping beach surf!
// Driven by prebaked shoreline signed-distance field `ocean_sdf_tex`:
//   R = signed distance to smoothed cove waterline (`d_px = (R - 0.20) * 400.0`, >0 seaward, <0 inland)
//   G = smooth along-shore arc coordinate `s` (0 horizon -> 1 foreground)
//   B = strict ocean + wet-sand swash clip mask (zero bleed onto horizon, seawall, driftwood, or Necrobinder)
//   A = deep-water horizon-faded weight
// Uses pure continuous toroidal direct scrolling on seamless `wave_tile_tex` (repeat_enable) —
// ZERO dual-phase crossfades, ZERO `fract()` texture pops, ZERO wet-sand blink at cycle wrap —
// with a long, tranquil evening tide rhythm:
//   - Deep swells roll gently shoreward at 1 full crest every 8.0s (7.5 swells/min)
//   - Staggered dual-train beach swash runs on a 12.0s cycle (1 gentle lapping wave every 6.0s:
//     ~4.1s calm surge up warm sand -> ~1.7s foaming linger -> ~5.8s glassy thinning retreat)
//   - True C1-continuous physical wet-sand memory (sand darkens & mirrors dusk sky ONLY after a wave
//     sweeps over it, then slowly dries cleanly back to 0.0 before the next cycle wraps).
// NOTE: Godot 4.5.1 forbids early `return;` inside `fragment()` — all logic stays nested cleanly.

uniform sampler2D ocean_mask_tex : hint_default_black, repeat_disable, filter_linear_mipmap;
uniform sampler2D ocean_sdf_tex : hint_default_black, repeat_disable, filter_linear;
uniform sampler2D wave_tile_tex : hint_default_black, filter_linear_mipmap, repeat_enable;
uniform float time_sec = -1.0;
uniform float wave_strength : hint_range(0.0, 2.0) = 1.05;
uniform float sparkle_strength : hint_range(0.0, 2.0) = 0.90;
uniform float foam_strength : hint_range(0.0, 2.0) = 0.98;
uniform float lights_out_dim : hint_range(0.0, 1.0) = 0.0;
uniform vec4 uv_rect = vec4(0.0, 0.0, 1.0, 1.0);

const float TAU_F = 6.2831853072;
const float SWELL_PERIOD = 8.0;   // 1 serene open-sea swell every 8.0s
const float CROSS_PERIOD = 11.2;  // gentle non-locking oblique cross-swell
const float SWASH_PERIOD = 12.0;  // 2 staggered trains -> 1 calm lapping beach wave every 6.0s

float hash21_pure(vec2 cell) {
	vec2 q = fract(cell * vec2(0.1031, 0.1030));
	q += dot(q, q.yx + 33.33);
	return fract((q.x + q.y) * q.x);
}

// Soft cel-stepped gouache ramp for cohesive chunky flat-painted STS2 brushwork
float gouache_step(float x, float levels, float softness) {
	float s = x * levels;
	float f = floor(s);
	float fr = fract(s);
	return (f + smoothstep(0.5 - softness, 0.5 + softness, fr)) / levels;
}

// C1-smooth asymmetric beach swash envelope over cycle p in [0, 1):
//   0.02..0.36 (~4.1s): calm unhurried run-up onto sandy slope
//   0.36..0.44 (~1.0s): soft gleaming plateau at high-water mark (NO piecewise branch kink!)
//   0.42..0.96 (~6.5s): long slow glassy thinning retreat back seaward
// Strictly 0.0 with zero derivative at BOTH p=0.0 and p=1.0 -> ZERO wrap stutter!
float swash_envelope(float p, out float rush_speed, out float foam_life) {
	float up = smoothstep(0.02, 0.36, p);
	float down = 1.0 - smoothstep(0.42, 0.96, p);
	float env = pow(clamp(up * down, 1e-4, 1.0), 0.80);
	rush_speed = smoothstep(0.03, 0.18, p) * (1.0 - smoothstep(0.25, 0.45, p));
	// Softly blooms foam as the wave runs in and dissolves cleanly before hiding under the sibling wave
	foam_life = smoothstep(0.01, 0.14, p) * (1.0 - smoothstep(0.78, 0.97, p));
	return env;
}

void fragment() {
	vec2 p_uv = mix(uv_rect.xy, uv_rect.zw, UV);
	vec4 sdf = texture(ocean_sdf_tex, p_uv);
	float clip = sdf.b;
	vec4 raw_m = texture(ocean_mask_tex, p_uv);

	vec3 out_rgb = vec3(0.0);
	float out_a = 0.0;

	if (clip > 0.004) {
		float t = (time_sec >= 0.0 ? time_sec : TIME);
		vec3 base_col = texture(TEXTURE, p_uv).rgb;

		// Signed distance to smoothed shoreline in source-plate pixels (2048x960):
		//   d_px > 0 -> seaward open ocean
		//   d_px = 0 -> mean curved waterline
		//   d_px < 0 -> inland sandy beach swash zone
		float d_px = (sdf.r - 0.20) * 400.0;
		float s_arc = sdf.g; // 0 = horizon, 1 = bottom foreground
		float persp = clamp((p_uv.y - 0.260) / 0.680, 0.0, 1.0);
		float persp_s = pow(max(persp, 1e-4), 0.72);
		float ws = clamp(wave_strength, 0.0, 2.0);
		float fs = clamp(foam_strength, 0.0, 2.0);

		// =====================================================================
		// 1) CLEAN TWILIGHT SAND BASELINE (eliminates frozen static painted foam ghosts!)
		// =====================================================================
		float sand_grain = texture(wave_tile_tex, p_uv * vec2(12.0, 10.0)).a;
		vec3 clean_sand = mix(vec3(0.392, 0.371, 0.392), vec3(0.341, 0.330, 0.360), persp);
		clean_sand *= 0.94 + 0.12 * sand_grain;
		float use_clean_sand = smoothstep(-28.0, -4.0, d_px);
		vec3 sand_base = mix(base_col, clean_sand, use_clean_sand);

		// =====================================================================
		// 2) SLOW, CALM DUAL-TRAIN LAPPING BEACH SWASH (12.0s cycle -> 1 wave every 6.0s!)
		//    All texture coordinates scroll continuously with `t` (ZERO dual-phase snaps!).
		// =====================================================================
		float reach_scale = mix(0.14, 1.0, persp_s) * (0.75 + 0.25 * ws);
		// Oblique phase lag makes surf curtains glide gracefully along the curving sandy cove
		float s_lag = s_arc * 0.42 + sin(s_arc * 9.5) * 0.035;

		float pA = fract(t / SWASH_PERIOD + s_lag);
		float pB = fract(t / SWASH_PERIOD + 0.5 + s_lag + 0.04);
		float rushA = 0.0;
		float rushB = 0.0;
		float lifeA = 0.0;
		float lifeB = 0.0;
		float envA = swash_envelope(pA, rushA, lifeA);
		float envB = swash_envelope(pB, rushB, lifeB);

		// Slowly evolving organic scalloped shoreline tongues (pure continuous toroidal sample!)
		float wbA = texture(wave_tile_tex, vec2(s_arc * 2.4 - t * 0.0038, 0.17 + t * 0.0055)).b;
		float wbB = texture(wave_tile_tex, vec2(s_arc * 2.9 + 0.41 + t * 0.0032, 0.63 + t * 0.0050)).b;
		float scallopA = (sin(s_arc * 24.0 + 0.5) * 0.44 + (wbA - 0.5) * 1.40) * 10.5 * reach_scale;
		float scallopB = (sin(s_arc * 29.0 + 2.7) * 0.40 + (wbB - 0.5) * 1.40) * 9.5 * reach_scale;

		float high_mark_A = -34.0 * reach_scale + scallopA;
		float high_mark_B = -29.0 * reach_scale + scallopB;
		float edgeA = mix(22.0 * reach_scale + scallopA, high_mark_A, envA);
		float edgeB = mix(25.0 * reach_scale + scallopB, high_mark_B, envB);
		float distA = d_px - edgeA; // >0 = covered by Wave A
		float distB = d_px - edgeB; // >0 = covered by Wave B

		float aa_px = mix(1.3, 3.0, persp);
		float covA = smoothstep(-aa_px, aa_px * 1.5, distA);
		float covB = smoothstep(-aa_px, aa_px * 1.5, distB);
		float water_cov = max(covA, covB);

		// True C1-continuous physical wet-sand memory (ZERO blink at p=0.0 or p=1.0!):
		// Sand darkens ONLY once the advancing wave sweeps past it, then dries slowly over ~7 seconds!
		float reached_A = (pA < 0.36) ? edgeA : high_mark_A;
		float reached_B = (pB < 0.36) ? edgeB : high_mark_B;
		float dryA = smoothstep(0.04, 0.28, pA) * (1.0 - smoothstep(0.40, 0.96, pA));
		float dryB = smoothstep(0.04, 0.28, pB) * (1.0 - smoothstep(0.40, 0.96, pB));
		float wetA = smoothstep(reached_A - 6.0 * reach_scale, reached_A + 5.0 * reach_scale, d_px) * dryA;
		float wetB = smoothstep(reached_B - 6.0 * reach_scale, reached_B + 5.0 * reach_scale, d_px) * dryB;
		// Subtle persistent mean-tide damp strip right near the waterline so beach never flashes completely dry
		float base_damp = smoothstep(-10.0 * reach_scale, 14.0 * reach_scale, d_px) * 0.38;
		float wetness = clamp(max(max(wetA, wetB), base_damp), 0.0, 1.0) * smoothstep(0.02, 0.14, persp);

		vec3 dusk_mirror = mix(vec3(0.56, 0.42, 0.46), vec3(0.24, 0.40, 0.58), lights_out_dim);
		vec3 wet_sand = sand_base * mix(1.0, 0.72, wetness);
		wet_sand = mix(wet_sand, dusk_mirror, wetness * 0.24 * (1.0 - water_cov));
		float damp_lip = (smoothstep(-8.5 * reach_scale, 0.0, distA) * (1.0 - covA) * lifeA * 0.52
			+ smoothstep(-7.5 * reach_scale, 0.0, distB) * (1.0 - covB) * lifeB * 0.42);
		wet_sand *= 1.0 - clamp(damp_lip, 0.0, 0.40) * 0.26;

		// =====================================================================
		// 3) UNHURRIED INWARD-MARCHING PAINTERLY GOUACHE OCEAN SWELLS (Snell refraction!)
		//    Pure continuous toroidal scrolling -> liquid-smooth eternal evening tide.
		// =====================================================================
		float d_open = (0.435 - p_uv.x) * 760.0 * mix(0.55, 1.05, persp) + (0.62 - p_uv.y) * 145.0;
		float refract_w = smoothstep(42.0, 235.0, d_px);
		float d_eff = mix(d_px, mix(d_px, d_open, 0.62), refract_w);

		// Perspective-compressed spatial wavelength (tight near horizon, broad & lush in foreground)
		float wavelength = mix(19.0, 64.0, persp_s);
		float w_space = pow(max(d_eff + 18.0, 1e-4) / wavelength, 0.88);

		// Slow direct toroidal flow moving calmly SHOREWARD (+x / decreasing d_px)
		vec4 flow_m = texture(wave_tile_tex, vec2(p_uv.x * 2.2 - t * 0.0115, p_uv.y * 4.4 - t * 0.0022));
		vec4 flow_f = texture(wave_tile_tex, vec2(p_uv.x * 4.8 + 0.37 - t * 0.0175, p_uv.y * 9.6 + 0.19 - t * 0.0034));
		float curve_warp = (flow_m.b - 0.5) * 1.38 + (flow_m.r - 0.5) * 0.46;

		// Primary wave train: 1 full serene swell glides shoreward every 8.0s (C-infinity smooth!)
		float phi1 = (w_space + curve_warp + t / SWELL_PERIOD) * TAU_F;
		float s1 = sin(phi1 + 0.40 * sin(phi1));
		float swell1 = 0.5 + 0.5 * s1;

		// Secondary oblique cross-swell on non-locking 11.2s cadence
		float phi2 = (w_space * 1.42 - s_arc * 1.72 + (flow_f.r - 0.5) * 0.88 + t / CROSS_PERIOD) * TAU_F + 1.4;
		float swell2 = 0.5 + 0.5 * sin(phi2 + 0.24 * sin(phi2));

		float brush_ripple = flow_f.r * 0.60 + flow_m.r * 0.40;

		// Organic deep-sea swell pockets break up uniform horizontal striping
		float deep_pocket = mix(1.0, 0.48 + 0.52 * smoothstep(0.18, 0.82, flow_m.r * 0.62 + flow_f.b * 0.38), smoothstep(70.0, 220.0, d_px));
		float wave_h = clamp(mix(0.46, swell1, deep_pocket) * 0.56 + swell2 * 0.24 + brush_ripple * 0.20, 0.0, 1.0);
		float crest_face = clamp(cos(phi1 + 0.34 * sin(phi1)) * 0.5 + 0.5, 0.0, 1.0);
		float crest_band = smoothstep(0.64, 0.92, swell1 * 0.70 + brush_ripple * 0.30) * (0.45 + 0.55 * crest_face) * deep_pocket;

		// Soft cel-stepped matte gouache water blocking matching STS2 painting DNA
		float shallow_t = 1.0 - smoothstep(16.0, 170.0, d_px);
		float deep_t = smoothstep(45.0, 240.0, d_px);
		float wave_cel = mix(wave_h, gouache_step(wave_h, 3.8, 0.23), 0.48);

		vec3 col_abyss = vec3(0.066, 0.192, 0.348);
		vec3 col_mid = vec3(0.155, 0.352, 0.502);
		vec3 col_shallow = vec3(0.225, 0.435, 0.530);
		vec3 col_crest = vec3(0.395, 0.665, 0.745);
		vec3 col_foam_aqua = vec3(0.58, 0.84, 0.89);
		vec3 col_foam_white = vec3(0.89, 0.96, 0.98);

		vec3 body_dark = mix(col_abyss, vec3(0.105, 0.258, 0.398), shallow_t * 0.65);
		vec3 body_lit = mix(col_mid, col_shallow, shallow_t);
		vec3 water_col = mix(body_dark, body_lit, smoothstep(0.10, 0.86, wave_cel));
		float crest_weight = mix(0.28, 0.50, persp) * mix(1.0, 0.72, deep_t);
		water_col = mix(water_col, col_crest, crest_band * crest_weight * clamp(ws, 0.4, 1.5));

		// Calm drifting surf whitecaps & trailing lacy foam streaks (pure continuous toroidal scroll!)
		float breaker_zone = (1.0 - smoothstep(32.0, 145.0, d_px)) * smoothstep(2.0, 26.0, d_px);
		float foam_g = texture(wave_tile_tex, vec2(p_uv.x * 4.5 + 0.13 - t * 0.0155, p_uv.y * 6.0 + 0.29 - t * 0.0028)).g;
		float whitecap = smoothstep(0.68, 0.93, swell1 + (foam_g - 0.38) * 0.40)
			* (0.12 * deep_t + 0.80 * breaker_zone) * smoothstep(0.04, 0.28, persp);
		float whitecap_cel = mix(whitecap, smoothstep(0.22, 0.60, whitecap), 0.50);
		vec3 wc_col = mix(col_foam_aqua, col_foam_white, smoothstep(0.35, 0.82, whitecap_cel));
		water_col = mix(water_col, wc_col, clamp(whitecap_cel * 0.70 * fs, 0.0, 0.84));

		float trail_foam = smoothstep(0.52, 0.86, foam_g) * smoothstep(0.30, 0.78, swell1)
			* (1.0 - smoothstep(12.0, 120.0, d_px)) * smoothstep(0.06, 0.32, persp);
		water_col = mix(water_col, col_foam_aqua, clamp(trail_foam * 0.42 * fs, 0.0, 0.52));

		// =====================================================================
		// 4) WARM DUSK-ROSE HORIZON SKY REFLECTION & GENTLE SLOW WATER GLINTS
		// =====================================================================
		float horizon_band = (1.0 - smoothstep(0.265, 0.58, p_uv.y)) * smoothstep(0.252, 0.295, p_uv.y);
		float west_glow = 1.0 - smoothstep(0.02, 0.46, p_uv.x);
		float refl_strokes = smoothstep(0.34, 0.82, swell1 * 0.60 + flow_f.r * 0.40);
		vec3 sky_refl_lit = vec3(0.79, 0.50, 0.41);
		vec3 sky_refl_moon = vec3(0.35, 0.58, 0.82);
		vec3 sky_refl = mix(sky_refl_lit, sky_refl_moon, lights_out_dim);
		water_col = mix(water_col, mix(water_col, sky_refl, 0.56), horizon_band * west_glow * (0.28 + 0.72 * refl_strokes) * 0.62);

		// Distant misty sea horizon softening
		float hor_mist = 1.0 - smoothstep(0.262, 0.325, p_uv.y);
		vec3 hor_col = mix(vec3(0.155, 0.295, 0.435), vec3(0.36, 0.35, 0.44), west_glow * 0.48 * (1.0 - lights_out_dim));
		water_col = mix(water_col, hor_col, hor_mist * 0.68);

		// Slow breathing cell-windowed twilight sea-glint streaks (~7-10s dreamy twinkle)
		float dist_fade = smoothstep(0.27, 0.42, p_uv.y);
		vec2 sp_uv = vec2(p_uv.x * 36.0, p_uv.y * 58.0);
		vec2 sp_cell = floor(sp_uv);
		vec2 sp_f = fract(sp_uv) - 0.5;
		float sp_seed = hash21_pure(sp_cell + vec2(13.7, 29.1));
		vec2 sp_jit = (vec2(hash21_pure(sp_cell + vec2(5.1, 17.3)), hash21_pure(sp_cell + vec2(41.9, 3.7))) - 0.5) * 0.28;
		vec2 sp_d = (sp_f - sp_jit) * vec2(1.55, 5.8);
		float sp_win = 1.0 - smoothstep(0.20, 0.47, max(abs(sp_f.x), abs(sp_f.y)));
		float sp_streak = exp(-dot(sp_d, sp_d) * 16.0) * sp_win;
		float sp_tw = pow(max(0.5 + 0.5 * sin(t * (0.58 + sp_seed * 0.42) + sp_seed * 24.0), 1e-4), 2.8);
		float sp_mask = smoothstep(0.70, 0.95, sp_seed) * dist_fade * smoothstep(14.0, 75.0, d_px) * (0.45 + 0.55 * crest_band);
		vec3 glint_col = mix(vec3(0.76, 0.90, 0.98), vec3(0.56, 0.82, 1.0), lights_out_dim);
		water_col += glint_col * sp_streak * sp_tw * sp_mask * 0.34 * sparkle_strength * (1.0 - lights_out_dim * 0.18);

		// Subtle matte dry-brush gouache surface tooth
		water_col *= 0.968 + 0.064 * flow_f.a;

		// =====================================================================
		// 5) COMPOSITE TRANSLUCENT LAPPING SWASH SHEETS + LACY 2-TONE FOAM LIPS
		//    Lace tracks `distA/distB` smoothly so foam literally rides up & drains back with the water!
		// =====================================================================
		// Wave B (secondary sheet)
		float sheetB_alpha = covB * mix(0.34, 0.96, smoothstep(0.0, 44.0 * max(reach_scale, 0.25), distB));
		vec3 col = mix(wet_sand, mix(col_shallow * 0.94, water_col, smoothstep(0.0, 38.0, distB)), sheetB_alpha);

		float laceB_g = texture(wave_tile_tex, vec2(s_arc * 5.6 + 0.31 - t * 0.005, distB * 0.020 + 0.62 - envB * 0.18)).g;
		float lipB_w = mix(3.2, 8.6, rushB) * max(reach_scale, 0.25);
		float lipB = (1.0 - smoothstep(0.0, lipB_w * 1.35, abs(distB - lipB_w * 0.42))) * covB;
		float webB = (1.0 - smoothstep(2.0, 32.0 * max(reach_scale, 0.25), distB)) * covB
			* smoothstep(0.36, 0.78, laceB_g) * (0.42 + 0.58 * envB);
		float foamB = clamp(max(lipB * (0.62 + 0.38 * rushB), webB * 0.66) * lifeB * fs, 0.0, 0.90);
		vec3 fcolB = mix(col_foam_aqua, col_foam_white, smoothstep(0.32, 0.78, foamB));
		col = mix(col, fcolB, foamB * mix(0.45, 0.82, persp_s));

		// Wave A (primary crisp advancing surf tongue layered smoothly on top)
		float sheetA_alpha = covA * mix(0.40, 1.0, smoothstep(0.0, 38.0 * max(reach_scale, 0.25), distA));
		col = mix(col, mix(mix(col_shallow, col_crest, 0.22), water_col, smoothstep(0.0, 34.0, distA)), sheetA_alpha);

		float laceA_g = texture(wave_tile_tex, vec2(s_arc * 5.4 + t * 0.0045, distA * 0.022 + 0.14 - envA * 0.20)).g;
		float lipA_w = mix(3.8, 10.2, rushA) * max(reach_scale, 0.25);
		float lipA = (1.0 - smoothstep(0.0, lipA_w * 1.25, abs(distA - lipA_w * 0.44))) * covA;
		float lipA_core = (1.0 - smoothstep(0.0, lipA_w * 0.62, abs(distA - lipA_w * 0.32))) * covA;
		float webA = (1.0 - smoothstep(2.0, 36.0 * max(reach_scale, 0.25), distA)) * covA
			* smoothstep(0.34, 0.76, laceA_g) * (0.45 + 0.55 * envA);
		float foamA_outer = clamp(max(lipA * 0.88, webA * 0.74) * lifeA * fs, 0.0, 0.94);
		float foamA_inner = clamp(lipA_core * (0.68 + 0.32 * rushA) * lifeA * fs, 0.0, 0.95);
		col = mix(col, col_foam_aqua, foamA_outer * mix(0.48, 0.85, persp_s));
		col = mix(col, col_foam_white, foamA_inner * mix(0.55, 0.90, persp_s));

		// Slow delicate wet-sand specular pinpoints blooming behind retreating swash
		vec2 wet_uv = vec2(p_uv.x * 54.0, p_uv.y * 78.0);
		vec2 wet_cell = floor(wet_uv);
		vec2 wet_f = fract(wet_uv) - 0.5;
		float wet_seed = hash21_pure(wet_cell + vec2(71.3, 19.7));
		float wet_dot = exp(-dot(wet_f, wet_f) * 26.0) * (1.0 - smoothstep(0.18, 0.46, max(abs(wet_f.x), abs(wet_f.y))));
		float wet_pulse = pow(max(0.5 + 0.5 * sin(t * (0.72 + wet_seed * 0.45) + wet_seed * 19.0), 1e-4), 3.2);
		float wet_glint = wet_dot * wet_pulse * smoothstep(0.72, 0.96, wet_seed) * wetness * (1.0 - water_cov * 0.85);
		vec3 wet_glint_col = mix(vec3(0.92, 0.86, 0.90), vec3(0.68, 0.88, 1.0), lights_out_dim);
		col += wet_glint_col * wet_glint * 0.40 * sparkle_strength;

		// =====================================================================
		// 6) SERENE MOONLIT TWILIGHT GRADE ON LIGHTS-OUT
		// =====================================================================
		vec3 twilight_col = col * vec3(0.69, 0.78, 0.92);
		col = mix(col, twilight_col, lights_out_dim);

		float edge_alpha = clamp(max(clip, raw_m.r * smoothstep(0.250, 0.268, p_uv.y)), 0.0, 1.0);
		out_rgb = clamp(col, vec3(0.0), vec3(1.0));
		out_a = edge_alpha;
	}

	COLOR = vec4(out_rgb, out_a);
}
