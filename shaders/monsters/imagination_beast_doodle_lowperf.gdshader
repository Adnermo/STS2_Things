shader_type canvas_item;

// Low-perf Imagination Beast multi-form shader (8 skins + 8 signature per-form radial morphs + lightweight death dissolve).
// Preserves all 24 desktop uniforms, pure-value artwork fidelity for all 8 skins, cast surge flashes,
// pre-shade morph SDF culling, all 8 signature radial morph waves, and flashback death dissolve with zero loops or extra taps.

uniform float h : hint_range(0.0, 1.0) = 1.0;
uniform float starry_intensity : hint_range(0.0, 1.0) = 0.0;
uniform float paint_surge : hint_range(0.0, 1.0) = 0.0;
uniform float flow_speed : hint_range(0.0, 4.0) = 1.0;
uniform vec3 style_tint = vec3(1.0, 1.0, 1.0);
uniform float style_motion_mode : hint_range(0.0, 8.0) = 0.0;
uniform float time_sec = -1.0;

// --- Inside-out Boss body form-morph uniforms ---
uniform float morph_active : hint_range(0.0, 1.0) = 0.0;
uniform float morph_progress : hint_range(0.0, 1.0) = 1.0;
uniform vec2 morph_origin = vec2(-67.0, -640.0);
uniform float morph_max_radius = 960.0;
uniform sampler2D prev_skin_tex : hint_default_black, filter_linear_mipmap;
uniform float prev_skin_has_tex : hint_range(0.0, 1.0) = 0.0;
uniform float prev_motion_mode : hint_range(0.0, 8.0) = 0.0;
uniform float style_wave_sdf_mode : hint_range(0.0, 2.0) = 0.0;
uniform vec3 prev_style_tint = vec3(1.0, 1.0, 1.0);
uniform float prev_flow_speed : hint_range(0.0, 4.0) = 1.0;
uniform vec3 morph_crest_color = vec3(0.96, 0.91, 0.76);
uniform vec3 morph_glow_color = vec3(0.76, 0.28, 0.24);

// --- 8-form flashback death animation ("大梦初醒") uniforms ---
uniform float death_dissolve : hint_range(0.0, 1.0) = 0.0;
uniform float death_flash : hint_range(0.0, 1.0) = 0.0;
uniform float death_chroma : hint_range(0.0, 1.0) = 0.0;
uniform float death_prism : hint_range(0.0, 1.0) = 0.0;
uniform vec3 death_edge_color : source_color = vec3(1.00, 0.88, 0.50);

varying vec4 modulate_color;
varying vec2 local_pos;

float hash21(vec2 p) {
	p = fract(p * vec2(123.34, 456.21));
	p += dot(p, p + 45.32);
	return fract(p.x * p.y);
}

float vnoise(vec2 p) {
	vec2 i = floor(p);
	vec2 f = fract(p);
	f = f * f * (3.0 - 2.0 * f);
	return mix(
		mix(hash21(i), hash21(i + vec2(1.0, 0.0)), f.x),
		mix(hash21(i + vec2(0.0, 1.0)), hash21(i + vec2(1.0, 1.0)), f.x),
		f.y
	);
}

vec3 apply_yiq_hue(vec3 rgb, float hue_h) {
	if (abs(hue_h - 1.0) < 0.001) {
		return rgb;
	}
	const mat3 rgb_to_yiq = mat3(
		vec3(0.2989, 0.5959, 0.2115),
		vec3(0.5870, -0.2774, -0.5229),
		vec3(0.1140, -0.3216, 0.3114)
	);
	const mat3 yiq_to_rgb = mat3(
		vec3(1.00306144, 0.99925745, 0.99667381),
		vec3(0.95520474, -0.27176748, -1.10511566),
		vec3(0.61928336, -0.64648610, 1.70511878)
	);
	float angle = (1.0 - hue_h) * 6.283185;
	float c = cos(angle);
	float s = sin(angle);
	mat3 rot = mat3(vec3(1.0, 0.0, 0.0), vec3(0.0, c, -s), vec3(0.0, s, c));
	return yiq_to_rgb * (rgb_to_yiq * rgb * rot);
}

// Unified crisp pure-value skin shading for all 8 forms (0:Starry, 1:Collage, 2:Picasso,
// 3:InkWash, 4:Aero, 5:Maximalist, 6:Ascii, 7:Realism) with authentic cast-surge accents.
vec4 shade_form_skin(vec4 base, float mode, float surge, vec3 tint, float hue_h) {
	vec3 rgb = base.rgb;
	if (mode > 6.5) {
		// Realism: subtle wet specular rain-glint on cast
		if (surge > 0.001) {
			float luma = dot(rgb, vec3(0.299, 0.587, 0.114));
			float wet = smoothstep(0.32, 0.72, luma) * smoothstep(0.88, 0.99, base.a);
			rgb += vec3(0.82, 0.89, 0.94) * max(vec3(1.0) - rgb * 0.52, vec3(0.18)) * wet * surge * 0.22;
		}
	} else if (mode > 5.5) {
		// Ascii: crisp phosphor cyan/gold edge rim & glyph cast highlight
		float rim_edge = smoothstep(0.18, 0.72, base.a) * (1.0 - smoothstep(0.82, 0.98, base.a));
		if (rim_edge > 0.005 || surge > 0.001) {
			float is_gold_g = smoothstep(0.08, 0.24, rgb.r - rgb.b) * smoothstep(0.05, 0.18, rgb.g - rgb.b);
			vec3 rim_col = mix(vec3(0.133, 0.949, 1.000), vec3(1.000, 0.941, 0.620), is_gold_g * 0.75);
			vec3 shoulder = max(vec3(1.0) - rgb * 0.46, vec3(0.22));
			rgb += rim_col * shoulder * rim_edge * (0.14 + 0.18 * surge);
			if (surge > 0.001) {
				float luma = dot(rgb, vec3(0.299, 0.587, 0.114));
				rgb += rim_col * shoulder * smoothstep(0.18, 0.46, luma) * smoothstep(0.88, 0.99, base.a) * surge * 0.16;
			}
		}
	} else if (mode > 4.5) {
		// Maximalist: gilded-gold specular glint on cast
		if (surge > 0.001) {
			float is_gilt = smoothstep(0.08, 0.26, rgb.r - rgb.b) * smoothstep(0.28, 0.62, rgb.g);
			rgb += vec3(1.00, 0.89, 0.52) * max(vec3(1.0) - rgb * 0.52, vec3(0.18)) * is_gilt * smoothstep(0.88, 0.99, base.a) * surge * 0.26;
		}
	} else if (mode > 3.5) {
		// Aero: aqua-glass caustic sheen on cast
		if (surge > 0.001) {
			float glass = smoothstep(0.34, 0.78, dot(rgb, vec3(0.299, 0.587, 0.114))) * smoothstep(0.86, 0.99, base.a);
			rgb += vec3(0.32, 0.96, 1.00) * max(vec3(1.0) - rgb * 0.50, vec3(0.20)) * glass * surge * 0.22;
		}
	} else if (mode > 2.5) {
		// InkWash: vermilion seal resonance on cast
		if (surge > 0.001) {
			float is_vermilion = smoothstep(0.14, 0.30, rgb.r - max(rgb.g, rgb.b));
			rgb += vec3(0.24, 0.055, 0.028) * is_vermilion * max(vec3(1.0) - rgb * 0.55, vec3(0.18)) * smoothstep(0.90, 0.99, base.a) * surge * 0.55;
		}
	} else if (mode > 1.5) {
		// Picasso: ochre/cobalt angular facet pop on cast
		if (surge > 0.001) {
			float core = smoothstep(0.88, 0.99, base.a) * smoothstep(0.14, 0.34, dot(rgb, vec3(0.299, 0.587, 0.114)));
			vec3 facet_col = mix(vec3(0.24, 0.54, 0.94), vec3(0.96, 0.74, 0.30), smoothstep(-0.08, 0.18, rgb.r - rgb.b));
			rgb += facet_col * max(vec3(1.0) - rgb * 0.56, vec3(0.18)) * core * surge * 0.20;
		}
	} else if (mode > 0.5) {
		// Collage: warm ivory paper-edge lift on cast
		if (surge > 0.001) {
			float rim = smoothstep(0.20, 0.78, base.a) * (1.0 - smoothstep(0.84, 0.99, base.a));
			float hi = smoothstep(0.56, 0.86, dot(rgb, vec3(0.299, 0.587, 0.114))) * smoothstep(0.88, 0.99, base.a);
			rgb = mix(rgb, vec3(0.98, 0.93, 0.82), clamp((rim * 0.42 + hi * 0.18) * surge, 0.0, 0.50));
		}
	} else {
		// Starry Night: warm golden-ochre & chalk brushstroke lift on cast
		if (surge > 0.001) {
			float luma = dot(rgb, vec3(0.299, 0.587, 0.114));
			float paint_keep = smoothstep(0.14, 0.22, luma);
			float is_gold = smoothstep(0.08, 0.22, rgb.r - rgb.b) * smoothstep(0.30, 0.54, rgb.g) * paint_keep;
			float is_chalk = smoothstep(0.68, 0.86, luma) * (1.0 - smoothstep(0.20, 0.36, abs(rgb.r - rgb.b))) * paint_keep;
			rgb = mix(rgb, vec3(0.97, 0.86, 0.54), (is_gold * 0.14 + is_chalk * 0.16) * surge);
		}
	}
	rgb = apply_yiq_hue(rgb, hue_h);
	return vec4(clamp(rgb * tint, vec3(0.0), vec3(1.0)), base.a);
}

// Smooth analytic cosine spectral palette for lightweight death resonance
vec3 fast_prism_palette(float phase) {
	return 0.58 + 0.42 * cos(TAU * (phase + vec3(0.00, 0.33, 0.67)));
}

void vertex() {
	modulate_color = COLOR;
	local_pos = VERTEX;
}

void fragment() {
	float clock_t = (time_sec >= 0.0 ? time_sec : TIME);
	float death_sum = death_dissolve + death_flash + death_chroma + death_prism;
	bool death_active = death_sum > 0.0005;

	// NOTE: Godot 4.5.1 forbids early `return;` inside `fragment()` — keep early-out branches cleanly nested.
	if (death_active && death_dissolve >= 0.995) {
		COLOR = vec4(0.0);
	} else {
		bool is_morphing = (morph_active > 0.005 && prev_skin_has_tex > 0.5);
		vec4 cur_base = vec4(0.0);

		// Fast path when no inside-out body form morph is active
		if (!is_morphing) {
			cur_base = texture(TEXTURE, UV);
			if (cur_base.a <= 0.004) {
				COLOR = vec4(0.0);
			} else {
				vec4 next_col = shade_form_skin(cur_base, style_motion_mode, paint_surge, style_tint, h);
				COLOR = next_col * modulate_color;
			}
		} else {
			// Pre-shade morph SDF culling: evaluate per-form wave SDF & target_mask BEFORE sampling or shading skins!
			float wp = clamp(morph_progress, 0.0, 1.0);
			vec2 rel = (local_pos - morph_origin) / max(morph_max_radius, 1.0);
			vec2 shaped = vec2(rel.x * 0.88, rel.y * 1.12);
			float r = length(shaped);
			float ang = (r > 1e-4) ? atan(shaped.y, shaped.x) : 0.0;
			float wave_env = smoothstep(0.0, 0.05, wp) * (1.0 - smoothstep(0.92, 1.0, wp)) * morph_active;

			bool sdf_use_prev = (style_wave_sdf_mode >= 0.5 && style_wave_sdf_mode < 1.5);
			bool sdf_force_starry = (style_wave_sdf_mode >= 1.5);
			float wave_mode = sdf_force_starry ? 0.0 : (sdf_use_prev ? prev_motion_mode : (style_motion_mode < 0.5 ? prev_motion_mode : style_motion_mode));

			float sd = 0.0;
			float edge_hw = 0.024;
			vec2 ascii_cell = vec2(0.0);
			float rot_ang = ang + wp * 0.56;

			if (wave_mode > 6.5) {
				// Realism: crisp 6-blade rotating camera aperture iris (PI / 3 = 1.04719755, PI / 6 = 0.52359878)
				float sector = mod(rot_ang + PI, 1.04719755) - 0.52359878;
				float r_iris = r * mix(1.0, cos(sector), 0.74) - cos(rot_ang * 6.0) * 0.006;
				sd = r_iris - wp * 1.18;
				edge_hw = 0.010;
			} else if (wave_mode > 5.5) {
				// Ascii: crisp stepped terminal block scan (floor quantized grid cells)
				float wp_q = mix(wp, floor(wp * 20.0) / 20.0, 0.35);
				vec2 grid = vec2(72.0, 42.0);
				ascii_cell = floor(shaped * grid);
				vec2 q_shaped = (ascii_cell + 0.5) / grid;
				float cell_lag = (hash21(ascii_cell + vec2(7.3, 19.1)) - 0.5) * 0.026;
				float row_lag = (hash21(vec2(ascii_cell.y, 4.3)) - 0.5) * 0.044;
				sd = length(q_shaped) - (wp_q * 1.18 + cell_lag + row_lag);
				edge_hw = 0.003;
			} else if (wave_mode > 4.5) {
				// Maximalist: 8-lobe baroque filigree wave
				float spin_ang = ang + wp * 0.58;
				float rosette = (cos(spin_ang * 8.0) + 0.42 * cos(spin_ang * 16.0)) * 0.042
							  + abs(sin(spin_ang * 8.0)) * 0.014;
				sd = r - (wp * 1.18 + rosette);
				edge_hw = 0.014;
			} else if (wave_mode > 3.5) {
				// Aero: smooth fluid soap-bubble crest lobes
				float swell = sin(ang * 6.0 + wp * 4.2) * 0.040
							+ cos(ang * 4.0 - wp * 3.1 + 0.85) * 0.024
							+ (vnoise(shaped * 8.0 - vec2(wp * 2.0, 0.0)) - 0.5) * 0.056;
				sd = r - (wp * 1.18 + swell);
				edge_hw = 0.022;
			} else if (wave_mode > 2.5) {
				// InkWash: soft sumi brush splash edge
				float bloom = sin(ang * 5.0 + wp * 3.6) * 0.048
							+ cos(ang * 3.0 - wp * 2.4 + 1.15) * 0.030;
				float fingers = (vnoise(shaped * 11.0 - vec2(wp * 1.8, -wp * 1.2)) - 0.5) * 0.115;
				sd = r - (wp * 1.18 + bloom + fingers);
				edge_hw = 0.024;
			} else if (wave_mode > 1.5) {
				// Picasso: angular cubist facet edges (piecewise polygonal abs/fract angular modulation)
				float wp_q = mix(wp, floor(wp * 11.0) / 11.0, 0.34);
				float sec_f = (ang + PI) * (9.0 / TAU);
				float sec_i = floor(sec_f);
				float sec_frac = fract(sec_f);
				float h0 = hash21(vec2(sec_i, 12.7));
				float h1 = hash21(vec2(mod(sec_i + 1.0, 9.0), 12.7));
				float chevron = (0.5 - abs(sec_frac - 0.5)) * 0.024;
				float poly_ridge = (mix(h0, h1, sec_frac) - 0.5) * 0.145 + chevron;
				vec2 rp = vec2(shaped.x * 0.866 - shaped.y * 0.50, shaped.x * 0.50 + shaped.y * 0.866);
				vec2 tri_f = fract(rp * 6.0);
				float tri_half = step(tri_f.x + tri_f.y, 1.0);
				float shard_lag = (hash21(floor(rp * 6.0) + vec2(tri_half * 19.3, 4.7)) - 0.5) * 0.095;
				sd = r - (wp_q * 1.16 + poly_ridge + shard_lag);
				edge_hw = 0.007;
			} else if (wave_mode > 0.5) {
				// Collage: faceted torn-paper sheet edge (floor/fract hash tabs)
				float wp_q = mix(wp, floor(wp * 13.0) / 13.0, 0.30);
				float tab_f = (ang + PI) * (10.0 / TAU);
				float tab_i = floor(tab_f);
				float tab_frac = fract(tab_f);
				float h0 = hash21(vec2(tab_i, 6.1));
				float h1 = hash21(vec2(mod(tab_i + 1.0, 10.0), 6.1));
				float facet = (mix(h0, h1, clamp(tab_frac * 1.18 - 0.09, 0.0, 1.0)) - 0.5) * 0.11;
				vec2 patch_id = floor(shaped * vec2(7.0, 6.0));
				float patch_lag = (hash21(patch_id + vec2(14.3, 8.7)) - 0.5) * 0.068;
				float deckle = (abs(vnoise(shaped * 18.0 + vec2(3.1, 7.4)) - 0.5) * 2.0 - 0.5) * 0.036;
				sd = r - (wp_q * 1.14 + facet + patch_lag + deckle);
				edge_hw = 0.008;
			} else {
				// Starry: swirling impasto brush lobes
				float speed_k = mix(prev_flow_speed, flow_speed, wp);
				float swirl = sin(ang * 5.0 + clock_t * (1.6 * max(speed_k, 0.25)) + starry_intensity * 0.8) * 0.034
							+ (vnoise(shaped * 12.0 + vec2(clock_t * 1.4, -clock_t * 0.8)) - 0.5) * 0.125;
				sd = r - (wp * 1.14 + swirl);
				edge_hw = 0.032;
			}

			float target_mask = 1.0 - smoothstep(-edge_hw, edge_hw, sd);

			vec4 next_col = vec4(0.0);
			if (target_mask > 0.002 || death_active) {
				cur_base = texture(TEXTURE, UV);
				if (target_mask > 0.002 && cur_base.a > 0.004) {
					next_col = shade_form_skin(cur_base, style_motion_mode, paint_surge, style_tint, h);
				}
			}

			vec4 prev_col = vec4(0.0);
			if (target_mask < 0.998) {
				vec4 prev_base = texture(prev_skin_tex, UV);
				if (prev_base.a > 0.004) {
					prev_col = shade_form_skin(prev_base, prev_motion_mode, paint_surge, prev_style_tint, h);
				}
			}

			vec4 out_col = (target_mask >= 0.998)
				? next_col
				: ((target_mask <= 0.002) ? prev_col : mix(prev_col, next_col, target_mask));

			if (out_col.a <= 0.004) {
				COLOR = vec4(0.0);
			} else {
				if (wave_env > 0.002 && out_col.a > 0.02 && abs(sd) < 0.095) {
					float body_solid = smoothstep(0.10, 0.55, out_col.a);
					vec3 shoulder = max(vec3(1.10) - out_col.rgb * 0.52, vec3(0.20));

					if (wave_mode > 6.5) {
						// Realism: brief monochrome/silver optical rim + 6-blade hinge flash
						float out_luma = dot(out_col.rgb, vec3(0.299, 0.587, 0.114));
						vec3 cold_mono = vec3(out_luma) * vec3(0.91, 0.95, 0.99);
						float pre_desat = smoothstep(0.0, 0.014, sd) * (1.0 - smoothstep(0.024, 0.068, sd)) * wave_env * body_solid;
						out_col.rgb = mix(out_col.rgb, cold_mono, pre_desat * 0.80);

						float blade_glint = 0.5 + 0.5 * cos(rot_ang * 6.0);
						float rim_u = sd / 0.011;
						float core_u = sd / 0.0045;
						float flash_rim = exp(-(rim_u * rim_u)) * wave_env * body_solid;
						float flash_core = exp(-(core_u * core_u)) * wave_env * body_solid;
						out_col.rgb = mix(out_col.rgb, vec3(0.68, 0.75, 0.80), flash_rim * 0.55);
						out_col.rgb = mix(out_col.rgb, vec3(0.95, 0.97, 0.99), clamp(flash_core * (0.76 + 0.24 * blade_glint), 0.0, 0.94));
					} else if (wave_mode > 5.5) {
						// Ascii: cyan/phosphor stepped terminal compile rim
						float cell_rnd = hash21(ascii_cell + vec2(floor(clock_t * 12.0) * 0.41, 7.9));
						vec3 ansi_cyan = vec3(0.086, 0.933, 1.000);
						vec3 ansi_emerald = vec3(0.141, 1.000, 0.620);
						vec3 term_col = mix(ansi_cyan, ansi_emerald, step(0.45, cell_rnd));
						float step_rim = step(-0.012, sd) * (1.0 - step(0.012, sd)) * wave_env * body_solid;
						float wake = step(-0.056, sd) * (1.0 - step(-0.012, sd)) * wave_env * body_solid;
						out_col.rgb += term_col * shoulder * (step_rim * 0.82 + wake * 0.34);
					} else if (wave_mode > 4.5) {
						// Maximalist: gilded jewel rim
						float rim_u = sd / 0.013;
						float core_u = sd / 0.005;
						float gold_rim = exp(-(rim_u * rim_u)) * wave_env * body_solid;
						float ivory_core = exp(-(core_u * core_u)) * wave_env * body_solid;
						float jewel_wake = smoothstep(-0.072, -0.024, sd) * (1.0 - smoothstep(-0.012, 0.002, sd)) * wave_env * body_solid;
						out_col.rgb = mix(out_col.rgb, mix(morph_glow_color, vec3(0.92, 0.28, 0.48), 0.45), jewel_wake * 0.38);
						out_col.rgb = mix(out_col.rgb, vec3(1.00, 0.918, 0.627), gold_rim * 0.84);
						out_col.rgb = mix(out_col.rgb, vec3(1.00, 0.98, 0.88), ivory_core * 0.56);
					} else if (wave_mode > 3.5) {
						// Aero: cyan/aqua iridescent soap-bubble rim
						vec3 irid_col = 0.58 + 0.42 * cos(TAU * (ang * 0.48 - wp * 1.45 + sd * 6.5 + vec3(0.50, 0.28, 0.08)));
						float prism_wake = smoothstep(-0.085, -0.025, sd) * (1.0 - smoothstep(-0.010, 0.010, sd)) * wave_env * body_solid;
						out_col.rgb = mix(out_col.rgb, irid_col, prism_wake * 0.52);
						float mem_u = sd / 0.022;
						float mem_crest = exp(-(mem_u * mem_u)) * wave_env * body_solid;
						out_col.rgb = mix(out_col.rgb, vec3(0.92, 0.99, 1.00), mem_crest * 0.86);
					} else if (wave_mode > 2.5) {
						// InkWash: sumi brush splash edge + vermilion seal accent
						float ink_u = (sd + 0.010) / 0.032;
						float ink_crest = exp(-(ink_u * ink_u)) * wave_env * body_solid;
						out_col.rgb = mix(out_col.rgb, vec3(0.078, 0.090, 0.110), ink_crest * 0.82);
						float seal_n = vnoise(shaped * 24.0 + vec2(clock_t * 1.6, -clock_t * 1.1));
						float emb_u = sd / 0.024;
						float seal_rim = exp(-(emb_u * emb_u)) * smoothstep(0.56, 0.82, seal_n) * wave_env * body_solid;
						out_col.rgb = mix(out_col.rgb, vec3(0.776, 0.180, 0.133), seal_rim * 0.88);
					} else if (wave_mode > 1.5) {
						// Picasso: bold charcoal facet outline + warm terracotta/cadmium edge
						float ink_line = (1.0 - smoothstep(0.005, 0.016, abs(sd))) * wave_env * body_solid;
						float facet_band = smoothstep(-0.056, -0.022, sd) * (1.0 - smoothstep(-0.016, -0.004, sd)) * wave_env * body_solid;
						out_col.rgb = mix(out_col.rgb, mix(morph_glow_color, morph_crest_color, 0.45), facet_band * 0.58);
						out_col.rgb = mix(out_col.rgb, vec3(0.075, 0.082, 0.105), ink_line * 0.90);
					} else if (wave_mode > 0.5) {
						// Collage: raw cotton-pulp deckle lip + subtle cardstock drop shadow
						float cast_sh = smoothstep(-0.004, 0.008, sd) * (1.0 - smoothstep(0.014, 0.052, sd)) * wave_env * body_solid;
						out_col.rgb *= 1.0 - cast_sh * 0.45;
						float deckle_lip = smoothstep(-0.024, -0.010, sd) * (1.0 - smoothstep(0.002, 0.010, sd)) * wave_env * body_solid;
						out_col.rgb = mix(out_col.rgb, vec3(0.95, 0.90, 0.79), deckle_lip * 0.92);
					} else {
						// Starry: impasto brushstroke crest
						float sd_glow = sd / 0.048;
						float sd_core = sd / 0.016;
						float glow_band = exp(-(sd_glow * sd_glow)) * wave_env * body_solid;
						float core_rim = exp(-(sd_core * sd_core)) * wave_env * body_solid;
						vec3 rim_rgb = mix(morph_glow_color, morph_crest_color, smoothstep(-0.04, 0.02, sd));
						out_col.rgb = mix(out_col.rgb, rim_rgb, glow_band * 0.62);
						out_col.rgb += morph_crest_color * shoulder * core_rim * 0.40;
					}
				}

				COLOR = vec4(clamp(out_col.rgb, vec3(0.0), vec3(1.25)), out_col.a) * modulate_color;
			}
		}

		// --- Lightweight 8-form flashback death post-process (zero cost while alive or transparent) ---
		if (death_active && COLOR.a > 0.0005) {
			float dd = clamp(death_dissolve, 0.0, 1.0);
			float dc = clamp(death_chroma, 0.0, 1.0);
			float dp = clamp(death_prism, 0.0, 1.0);
			float df = clamp(death_flash, 0.0, 1.0);

			vec2 d_rel = local_pos - morph_origin;
			float d_len = length(d_rel);
			float d_ang = (d_len > 1e-4) ? atan(d_rel.y, d_rel.x) : 0.0;
			float d_radius = max(morph_max_radius * 0.86, 1.0);
			float d_norm = clamp(d_len / d_radius, 0.0, 1.0);

			bool d_culled = false;
			float d_mask = 1.0;
			float d_band = 0.0;
			float d_hot_lip = 0.0;
			float d_wake = 0.0;
			float d_ember_env = 0.0;
			float d_noise = 0.5;
			if (dd > 0.001) {
				float core_stay = 1.0 - d_norm;
				float ul_bias = clamp((-d_rel.x * 0.55 - d_rel.y * 0.85) / d_radius, -1.0, 1.0);
				d_noise = vnoise(d_rel * 0.009 + vec2(0.0, clock_t * 0.48)) * 0.72
					+ (0.5 + 0.5 * sin(d_ang * 7.0 + d_norm * 10.0 - clock_t * 1.4)) * 0.28;
				float d_field = clamp(core_stay * 0.56 + (ul_bias * 0.5 + 0.5) * 0.14 + d_noise * 0.30, 0.0, 1.0);
				float cutoff = mix(0.04, 1.06, dd);
				d_mask = smoothstep(cutoff - 0.080, cutoff + 0.025, d_field);
				d_wake = smoothstep(cutoff - 0.105, cutoff - 0.030, d_field) * (1.0 - smoothstep(cutoff - 0.020, cutoff + 0.020, d_field));
				if (d_mask <= 0.001 && d_wake <= 0.001) {
					d_culled = true;
				} else {
					d_ember_env = smoothstep(0.0, 0.04, dd) * (1.0 - smoothstep(0.92, 0.995, dd));
					d_band = smoothstep(cutoff - 0.018, cutoff + 0.024, d_field) * (1.0 - smoothstep(cutoff + 0.024, cutoff + 0.120, d_field));
					d_hot_lip = smoothstep(cutoff - 0.012, cutoff + 0.018, d_field) * (1.0 - smoothstep(cutoff + 0.018, cutoff + 0.054, d_field));
				}
			}

			if (d_culled) {
				COLOR = vec4(0.0);
			} else {
				vec3 rgb = COLOR.rgb;
				float out_a = COLOR.a;

				// Lightweight flashback ghost echo & subtle edge chroma fringe (at most 1 extra tap)
				if (dc > 0.0005) {
					float body_a = smoothstep(0.08, 0.55, cur_base.a);
					float edge_f = body_a * (1.0 - smoothstep(0.55, 0.96, cur_base.a));
					rgb += vec3(0.32, 0.14, 0.34) * edge_f * (dc * 0.65) * modulate_color.rgb;
					if (prev_skin_has_tex > 0.5) {
						vec4 prev_g = texture(prev_skin_tex, clamp(UV + vec2(0.0024, -0.0014) * dc, vec2(0.0005), vec2(0.9995)));
						float ghost_a = smoothstep(0.15, 0.80, prev_g.a) * body_a;
						vec3 ghost_col = mix(prev_g.rgb * prev_style_tint, death_edge_color, 0.34) * modulate_color.rgb;
						rgb = mix(rgb, ghost_col, ghost_a * dc * 0.32);
					}
				}

				// Analytic spectral resonance shimmer & alpha-edge silhouette rim (0 extra neighbor taps)
				vec3 prism_col = fast_prism_palette((d_ang + PI) / TAU + d_norm * 0.42 - clock_t * 0.52);
				if (dp > 0.05) {
					float dp_vis = dp * smoothstep(0.05, 0.12, dp);
					float sil_rim = smoothstep(0.08, 0.58, cur_base.a) * (1.0 - smoothstep(0.68, 0.96, cur_base.a));
					float contour = smoothstep(0.58, 0.96, 0.5 + 0.5 * sin(d_norm * 18.0 - clock_t * 5.2));
					float core_f = 1.0 - smoothstep(0.0, 0.46, d_norm);
					vec3 pearl_core = mix(vec3(1.00, 0.97, 0.89), death_edge_color, 0.35) * modulate_color.rgb;
					float detail_keep = smoothstep(0.05, 0.36, dot(rgb, vec3(0.299, 0.587, 0.114)));
					vec3 tinted_prism = prism_col * modulate_color.rgb;
					rgb = mix(rgb, mix(rgb, tinted_prism, 0.55), dp_vis * (0.14 + 0.24 * contour) * (0.30 + 0.70 * detail_keep));
					rgb = mix(rgb, max(rgb, pearl_core), dp_vis * (core_f * core_f) * 0.34 * (0.28 + 0.72 * detail_keep));
					rgb = mix(rgb, tinted_prism * 1.18, dp_vis * sil_rim * 0.72);
				}

				// Warm pearl-gold climax flash
				if (df > 0.0005) {
					float luma_f = dot(rgb, vec3(0.299, 0.587, 0.114));
					float contrast_mask = mix(0.30, 0.92, smoothstep(0.04, 0.52, luma_f));
					vec3 flash_col = mix(vec3(0.98, 0.96, 0.90), death_edge_color, 0.30) * modulate_color.rgb;
					rgb = mix(rgb, flash_col, df * contrast_mask * 0.82) + flash_col * (df * df * 0.12 * smoothstep(0.18, 0.85, luma_f));
				}

				// Luminous gold-turquoise dissolve lip & stardust pinpricks
				if (dd > 0.001) {
					float d_pinprick = 0.0;
					if (d_band > 0.001 || d_hot_lip > 0.001 || d_wake > 0.001) {
						vec3 warm_gold = mix(death_edge_color, vec3(1.00, 0.84, 0.38), 0.28);
						vec3 turquoise_prism = mix(vec3(0.20, 0.92, 0.96), prism_col, 0.56);
						vec3 ember_col = mix(warm_gold, turquoise_prism, clamp(d_noise, 0.0, 1.0)) * 1.18 * modulate_color.rgb;
						vec3 hot_col = mix(vec3(1.00, 0.97, 0.88), death_edge_color, 0.32) * modulate_color.rgb;
						rgb = mix(rgb, ember_col, clamp(d_band * 0.92 * d_ember_env, 0.0, 1.0));
						rgb = min(rgb + hot_col * max(vec3(1.18) - rgb * 0.62, vec3(0.18)) * (d_hot_lip * 0.56 * d_ember_env), vec3(1.22));
						if (d_wake > 0.001) {
							float dust_spark = hash21(floor(d_rel * 0.14 + vec2(0.0, clock_t * 8.0)));
							d_pinprick = smoothstep(0.90, 0.985, dust_spark) * d_wake * d_ember_env;
							rgb = mix(rgb, min(mix(warm_gold, turquoise_prism, fract(dust_spark * 37.0)) * 1.28 * modulate_color.rgb, vec3(1.28)), d_pinprick);
						}
					}
					out_a *= clamp(d_mask + d_pinprick * 0.85, 0.0, 1.0);
				}

				COLOR = vec4(rgb, out_a);
			}
		}
	}
}
