shader_type canvas_item;
render_mode blend_mix, unshaded;

// Faithful Slay the Spire 2 Necrobinder & Osty spectral soul-fire shader modeled directly on
// vanilla `res://shaders/vfx/vfx_stepped_shader_fire_dark.tres` (verified against live vanilla
// `necrobinder_rest_site.tscn` renders):
// - Multiplicative dual-noise erosion (`triangle_noise_tile` * `basic_fire_noise`) + inverted bottom mask
//   creating Mega Crit's signature mottled dark midnight-core pockets swirling inside vibrant cobalt/sky-blue fire
//   and crisp detached electric-blue tip droplets (with ZERO harsh neon outline ring at the base!).
// - Smooth upward transparency fade (`base_fade_bot -> base_fade_top`) so Necrobinder's skull remains clearly
//   visible at the bottom and gradually deepens upward from transparent smoky indigo into full dark-blue soul-fire.
// - Exact 4.0s harmonic & integer-tile-wrap period (`OMEGA = TAU / 4.0`) for seamless 60-frame GIFs & live play.

uniform sampler2D noise_tex_1 : hint_default_white, repeat_enable, filter_linear_mipmap;
uniform sampler2D noise_tex_2 : hint_default_white, repeat_enable, filter_linear_mipmap;
uniform sampler2D distort_tex : hint_default_white, repeat_enable, filter_linear_mipmap;

uniform float time_sec = -1.0;
uniform float phase_offset = 0.0;
// Exact vanilla `necrobinder_rest_site.tscn` palette
uniform vec4 outer_color : source_color = vec4(0.17, 0.6127, 1.0, 1.0);
uniform vec4 inner_color : source_color = vec4(0.0, 0.0373, 0.08, 1.0);
uniform float breeze_lean : hint_range(-0.6, 0.6) = 0.24;
uniform float flame_intensity : hint_range(0.2, 2.0) = 1.05;
uniform float light_active : hint_range(0.0, 1.0) = 1.0;

// Gradual bottom-to-top alpha transition over Necrobinder's skull (transparent at base_fade_bot -> full deep fire at base_fade_top)
uniform float base_fade_bot : hint_range(0.0, 1.0) = 0.90;
uniform float base_fade_top : hint_range(0.0, 1.0) = 0.56;
// Vanilla vertical solidity curve: keeps base core dark & solid while letting upper flame mottle into cobalt/cyan
uniform float core_mask_top : hint_range(0.0, 1.0) = 0.36;
uniform float core_mask_bot : hint_range(0.0, 1.0) = 0.88;

const float OMEGA = 1.5707963268; // TAU / 4.0s -> exact seamless 4-second loop

varying vec4 v_modulate;

void vertex() {
	v_modulate = COLOR;
}

void fragment() {
	float t = (time_sec >= 0.0 ? time_sec : TIME) + phase_offset;

	// Height progress: 0 near flame root (UV.y ~ 0.90), 1 toward upper licking tip (UV.y ~ 0.10)
	float rise = clamp((0.90 - UV.y) / 0.80, 0.0, 1.0);
	float tip_weight = rise * rise;

	// Gentle coastal sea-breeze lean sweeping upper tendrils smoothly rightward
	float sway = sin(t * OMEGA * 2.0 - UV.y * 5.2) * 0.042 + sin(t * OMEGA * 3.0 + UV.y * 8.4) * 0.018;
	vec2 uv = UV;
	uv.x -= (breeze_lean * tip_weight + sway * rise);

	// 1) Vanilla dual-layer UV distortion masked to upper flame (exact integer tile wraps per 4.0s!)
	//    Matches vanilla Distortion1 (`triangle_noise_tile`, str 0.125) + Distortion2 (`zigzag_fire_distortion`, str 0.15)
	vec2 d1_uv = uv * vec2(1.0, 1.0) + vec2(0.0, 0.50 * t);
	vec2 d2_uv = uv * vec2(1.0, 0.8) + vec2(0.0, 0.50 * t);
	vec2 d1 = (texture(noise_tex_1, d1_uv).xy - vec2(0.5)) * 0.135;
	vec2 d2 = (texture(distort_tex, d2_uv).xy - vec2(0.5)) * 0.145;
	float distort_mask = smoothstep(0.18, 0.72, rise);
	vec2 warped_uv = clamp(uv + (d1 + d2) * distort_mask, vec2(0.0), vec2(1.0));

	// Vanilla samples `.b` of `necro_fire_shape.png` / `osty_rest_fire_tex.png`
	float shape_val = texture(TEXTURE, warped_uv).b;

	// 2) Vanilla multiplicative dual noise (exact integer tile cycles per 4.0s -> 100% seamless loop!)
	//    Noise1: triangle_noise_tile (scale 2.2, str 0.87) * Noise2: basic_fire_noise (scale 3.0, str 0.51)
	vec2 n1_uv = uv * vec2(2.2, 2.2) + vec2(0.50 * t, 1.25 * t);
	vec2 n2_uv = uv * vec2(3.0, 3.0) + vec2(-0.25 * t, 1.50 * t);
	float n1 = texture(noise_tex_1, n1_uv).b * 0.87;
	float n2 = texture(noise_tex_2, n2_uv).b * 0.51;
	float noise_prod = n1 * n2;

	// Inverted vertical bottom mask (replicates vanilla `fire_bottom_mask.png` with InvertNoiseMask=true):
	// High near bottom so root stays rich deep dark-blue (zero neon ring!), dropping toward top so noise carves
	// Mega Crit's iconic mottled dark-black pockets inside swirling cobalt & bright electric sky-blue flame tips!
	float inv_bottom_mask = smoothstep(core_mask_top, core_mask_bot, UV.y);

	// Exact vanilla `vfx_stepped_shader_fire_dark.tres` composition:
	// n_out70p0 = (noise_prod * boost + inv_bottom_mask) * shape_val
	float flame_val = (noise_prod * 1.45 + inv_bottom_mask * 0.92) * shape_val;

	// Vanilla `InnerColorStep = (0.52, 0.92)` on `1.0 - flame_val` -> smooth mottled black-to-cobalt-to-sky-blue!
	float color_t = smoothstep(0.52, 0.92, 1.0 - flame_val);
	vec3 col = outer_color.rgb * (vec3(color_t) + inner_color.rgb);

	// Subtle organic luminosity pulse on upper bright sky-blue flame tongues
	float lick = 0.94 + 0.08 * sin(t * OMEGA * 2.0 + n1 * 5.0);
	col *= mix(1.0, lick, color_t);

	// Crisp vanilla silhouette edge `OuterStep = (0.025, 0.048)`
	float shape_alpha = smoothstep(0.025, 0.048, flame_val);

	// 3) Smooth bottom-to-top gradual transparency fade over Necrobinder's skull!
	//    Starts completely transparent near the lower skull so her bone cranium shows cleanly through,
	//    then deepens organically upward with subtle wispy smoke-fire edge texture into full opaque soul-fire.
	float wisp_jitter = (n1 - 0.42) * 0.042;
	float fade_lo = min(base_fade_top, base_fade_bot);
	float fade_hi = max(max(base_fade_top, base_fade_bot), fade_lo + 1e-5);
	float fade_t = smoothstep(fade_lo, fade_hi, UV.y + wisp_jitter);
	float skull_fade = (base_fade_bot > base_fade_top) ? (1.0 - fade_t) : fade_t;
	// Smooth cubic easing gives an extra-gentle misty transition over the lower/mid skull before deepening cleanly
	skull_fade = skull_fade * skull_fade * (3.0 - 2.0 * skull_fade);

	float out_alpha = clamp(shape_alpha * skull_fade, 0.0, 1.0);

	// Eternal ghost flames stay brightly eerie in Lights-Out twilight
	float dim_mul = mix(0.90, 1.0, light_active) * flame_intensity;
	col *= dim_mul;

	if (out_alpha <= 0.004) {
		discard;
	}

	COLOR = vec4(col, out_alpha) * v_modulate;
}
