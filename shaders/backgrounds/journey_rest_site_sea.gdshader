shader_type canvas_item;
render_mode unshaded;

// Coastal Waiting Station (Act 3 "The Journey" / 海滨候车站火堆) live animated blue-sea overlay.
// Masked strictly to painted ocean pixels (R = ocean body mask, G = shoreline surf band, B = deep-water sparkle weight).
// Features 100% seam-free analytic wave swells, muted dusk-amber horizon sky reflection shimmering on far waves,
// rhythmic white-aqua shoreline surf wash, and exact 4.0s periodic loop.

uniform sampler2D ocean_mask_tex : hint_default_black, repeat_disable, filter_linear_mipmap;
uniform float time_sec = -1.0;
uniform float wave_strength : hint_range(0.0, 2.0) = 1.05;
uniform float sparkle_strength : hint_range(0.0, 2.0) = 0.90;
uniform float foam_strength : hint_range(0.0, 2.0) = 0.98;
uniform float lights_out_dim : hint_range(0.0, 1.0) = 0.0;

const float OMEGA = 1.5707963268; // TAU / 4.0s -> exact seamless 4-second loop

float hash21_pure(vec2 cell) {
	vec2 q = fract(cell * vec2(0.1031, 0.1030));
	q += dot(q, q.yx + 33.33);
	return fract((q.x + q.y) * q.x);
}

// Infinitely smooth analytic ocean swell field (zero grid boundaries, exact 4.0s harmonic loop)
float smooth_swell(vec2 uv, float t) {
	float a = sin(uv.x * 32.0 + uv.y * 20.0 - t * OMEGA);
	float b = sin(uv.x * 56.0 - uv.y * 28.0 + t * OMEGA * 2.0 + 1.3);
	float c = cos(uv.x * 22.0 + uv.y * 46.0 - t * OMEGA + 2.4);
	float d = sin((uv.x * 0.72 + uv.y * 0.69) * 74.0 - t * OMEGA * 2.0 + 0.6);
	return 0.5 + 0.5 * (a * 0.36 + b * 0.24 + c * 0.26 + d * 0.14);
}

void fragment() {
	vec4 m = texture(ocean_mask_tex, UV);
	float ocean_mask = m.r;
	float shore_band = m.g;
	float deep_weight = m.b;

	if (ocean_mask <= 0.004 && shore_band <= 0.004) {
		discard;
	}

	float t = (time_sec >= 0.0 ? time_sec : TIME);

	// 1) Painterly swell distortion strictly inside painted water (4.0s exact harmonic cadence)
	float w1 = sin(UV.y * 54.0 - t * OMEGA + UV.x * 16.0);
	float w2 = sin(UV.y * 94.0 + t * OMEGA * 2.0 - UV.x * 24.0 + 1.7);
	float ripple = (w1 * 0.64 + w2 * 0.36);
	vec2 disp = vec2(ripple * 0.00145, cos(UV.x * 30.0 + t * OMEGA) * 0.00068) * ocean_mask * wave_strength;
	vec2 sample_uv = clamp(UV + disp, vec2(0.001), vec2(0.999));

	float sample_in_water = texture(ocean_mask_tex, sample_uv).r;
	vec4 base_col = texture(TEXTURE, mix(UV, sample_uv, smoothstep(0.28, 0.88, sample_in_water)));
	vec3 col = base_col.rgb;

	// 2) Seamless painterly wave-crest highlights gliding smoothly toward shore
	float swell = smooth_swell(UV, t);
	float crest = smoothstep(0.54, 0.88, swell + ripple * 0.09) * ocean_mask * (0.35 + 0.65 * deep_weight);
	col += vec3(0.05, 0.13, 0.18) * crest * 0.54 * wave_strength * (1.0 - lights_out_dim * 0.25);

	// 3) Subtle warm dusk-amber twilight sky reflection shimmering across the distant upper sea (unifies sky & ocean!)
	//    Smoothly cools into silvery-blue moonlight in Lights-Out.
	float horizon_band = smoothstep(0.54, 0.26, UV.y) * smoothstep(0.245, 0.285, UV.y);
	float west_glow = smoothstep(0.46, 0.04, UV.x);
	float dusk_shimmer = pow(0.5 + 0.5 * sin(UV.y * 128.0 - t * OMEGA * 2.0 + sin(UV.x * 28.0 + t * OMEGA) * 1.4), 2.4);
	vec3 sky_refl_lit = vec3(0.68, 0.44, 0.36);
	vec3 sky_refl_moon = vec3(0.28, 0.50, 0.72);
	vec3 sky_refl_col = mix(sky_refl_lit, sky_refl_moon, lights_out_dim);
	col += sky_refl_col * horizon_band * west_glow * (0.28 + 0.72 * dusk_shimmer) * ocean_mask * 0.16 * wave_strength;

	// 4) Soft twilight sea-glint streaks (strictly cell-windowed to 0 at cell boundary -> zero clipping!)
	float dist_fade = smoothstep(0.26, 0.40, UV.y);
	vec2 sp_uv = vec2(UV.x * 34.0, UV.y * 56.0);
	vec2 sp_cell = floor(sp_uv);
	vec2 sp_f = fract(sp_uv) - 0.5;
	float sp_seed = hash21_pure(sp_cell + vec2(13.7, 29.1));
	vec2 sp_jitter = (vec2(hash21_pure(sp_cell + vec2(5.1, 17.3)), hash21_pure(sp_cell + vec2(41.9, 3.7))) - 0.5) * 0.28;
	vec2 sp_d = (sp_f - sp_jitter) * vec2(1.65, 5.6);
	float cell_win = smoothstep(0.47, 0.22, max(abs(sp_f.x), abs(sp_f.y)));
	float sp_streak = exp(-dot(sp_d, sp_d) * 17.0) * cell_win;
	float sp_twinkle = pow(0.5 + 0.5 * sin(t * OMEGA * (1.0 + floor(sp_seed * 2.0)) + sp_seed * 24.0), 2.8);
	float sp_mask = smoothstep(0.74, 0.96, sp_seed) * ocean_mask * deep_weight * dist_fade * (1.0 - shore_band * 0.80);
	vec3 glint_col = mix(vec3(0.64, 0.84, 0.96), vec3(0.50, 0.78, 0.98), lights_out_dim);
	col += glint_col * sp_streak * sp_twinkle * sp_mask * 0.25 * sparkle_strength * (1.0 - lights_out_dim * 0.22);

	// 5) Rhythmic white-aqua surf foam pulsing along the curving sandy shoreline (4.0s seamless loop)
	float shore_fade = smoothstep(0.28, 0.42, UV.y);
	float lap = 0.5 + 0.5 * sin(t * OMEGA - UV.y * 10.5 + sin(UV.y * 22.0) * 0.60);
	float foam_wave = 0.5 + 0.5 * (
		sin(UV.x * 64.0 + UV.y * 38.0 - t * OMEGA) * 0.55 +
		cos(UV.x * 102.0 - UV.y * 54.0 + t * OMEGA * 2.0) * 0.45
	);
	float foam = shore_band * shore_fade * smoothstep(0.28, 0.78, foam_wave + lap * 0.30) * (0.40 + 0.60 * lap);
	vec3 foam_col = mix(vec3(0.50, 0.82, 0.90), vec3(0.88, 0.96, 0.98), smoothstep(0.38, 0.82, foam));
	col = mix(col, foam_col, clamp(foam * 0.34 * foam_strength, 0.0, 0.42));

	// 5b) Subtle wet-sand shoreline tide-line specular glints blooming briefly as waves lap up the shore
	vec2 wet_uv = vec2(UV.x * 52.0, UV.y * 74.0);
	vec2 wet_cell = floor(wet_uv);
	vec2 wet_f = fract(wet_uv) - 0.5;
	float wet_seed = hash21_pure(wet_cell + vec2(71.3, 19.7));
	float wet_dot = exp(-dot(wet_f, wet_f) * 28.0) * smoothstep(0.46, 0.18, max(abs(wet_f.x), abs(wet_f.y)));
	float wet_pulse = pow(0.5 + 0.5 * sin(t * OMEGA * 2.0 + wet_seed * 19.0), 3.4) * smoothstep(0.35, 0.85, lap);
	float wet_mask = shore_band * shore_fade * smoothstep(0.76, 0.97, wet_seed);
	vec3 wet_glint_col = mix(vec3(0.84, 0.88, 0.96), vec3(0.66, 0.88, 1.0), lights_out_dim);
	col += wet_glint_col * wet_dot * wet_pulse * wet_mask * 0.32 * sparkle_strength;

	// 6) Serene moonlit twilight grade when campfire extinguishes
	vec3 twilight_col = col * vec3(0.70, 0.79, 0.92);
	col = mix(col, twilight_col, lights_out_dim);

	float alpha = clamp(max(ocean_mask, shore_band), 0.0, 1.0);
	COLOR = vec4(col, alpha);
}
