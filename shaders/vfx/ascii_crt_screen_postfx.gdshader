shader_type canvas_item;
render_mode unshaded;

// Battlefield-scoped Trinitron CRT glass post-processing overlay for 想象之兽's Ascii Form (纯字符形态):
//   - Mounted strictly BELOW NCombatUi (ZIndex = -2 inside NCombatRoom) so TopBar, Hand Cards,
//     Draw/Discard piles, End Turn, Map, Deck & Pause UI stay 100% unclipped and click-accurate!
//   - Sleek low-clipping barrel glass curvature (pre-scale 0.976, k = 0.046 * crt_intensity) with
//     thin dark obsidian CRT frame rim catching phosphor cyan-gold bevel reflections
//   - True 5-tap phosphor halation bloom on luminous ANSI cyan/gold/emerald highlights
//   - Single clean scanline cadence (no double/triple aliasing with body or corridor shaders!)
//   - Smooth radial degauss shockwave ripple on Boss Hurt / Overflow Cannon (`degauss_pulse`) &
//     clean bezel-edge phosphor surge on form transitions (ZERO whiteout fog, ZERO HP-bar blur!)

uniform sampler2D screen_texture : hint_screen_texture, repeat_disable, filter_linear;
uniform float crt_intensity : hint_range(0.0, 1.0) = 0.0;
uniform float time_sec = 0.0;
uniform float power_surge : hint_range(0.0, 1.0) = 0.0;
uniform float degauss_pulse : hint_range(0.0, 1.0) = 0.0;

void fragment() {
	float intensity = clamp(crt_intensity, 0.0, 1.0);
	float surge = clamp(power_surge, 0.0, 1.0);
	float degauss = clamp(degauss_pulse, 0.0, 1.0);

	if (intensity <= 0.001 && surge <= 0.001 && degauss <= 0.001) {
		COLOR = texture(screen_texture, SCREEN_UV);
	} else {
		// 1. Sleek Trinitron barrel curvature (pre-scale 0.976, k = 0.046) — preserves full battlefield framing!
		vec2 p = SCREEN_UV * 2.0 - 1.0;
		vec2 ps = p * mix(1.0, 0.976, intensity);
		float r2 = dot(ps, ps);
		float k = 0.046 * intensity;
		vec2 warped = ps * (1.0 + k * r2);
		vec2 uv = warped * 0.5 + 0.5;

		// 2. Crisp rounded CRT glass bezel SDF (thin, elegant framing — never chops combat HP bars!)
		vec2 half_box = mix(vec2(1.025, 1.025), vec2(0.996, 0.996), intensity);
		float corner_r = 0.046 * intensity;
		vec2 q = abs(warped) - (half_box - vec2(corner_r));
		float sdf = length(max(q, vec2(0.0))) + min(max(q.x, q.y), 0.0) - corner_r;
		float inside_glass = 1.0 - smoothstep(-0.004, 0.006, sdf);

		bool in_top_left = warped.x < 0.12 && warped.y < 0.08;
		bool in_rim_zone = sdf > -0.055;
		float glass_breath = (in_top_left || in_rim_zone) ? (0.88 + 0.12 * sin(time_sec * 1.85)) : 1.0;

		vec3 col = vec3(0.0);
		if (inside_glass > 0.001) {
			// 3. Smooth radial CRT degauss shockwave on Boss Hurt / Terminal Overflow + subtle scan-line ripple
			vec2 sample_uv = uv;
			float degauss_ring = 0.0;
			if (degauss > 0.001) {
				float rad = length((uv - vec2(0.58, 0.45)) * vec2(1.777, 1.0));
				float wave_r = mix(0.08, 1.15, 1.0 - degauss);
				float ring_u = (rad - wave_r) / 0.085;
				degauss_ring = exp(-(ring_u * ring_u)) * degauss;
				float scan_q = floor(uv.y * 270.0);
				float tear = sin(scan_q * 2.17 + time_sec * 52.0);
				sample_uv.x = clamp(sample_uv.x + tear * 0.0052 * degauss_ring, 0.001, 0.999);
			}

			// 4. Radial peripheral RGB phosphor fringing + localized degauss split (center combat text stays crisp!)
			float edge_chroma = 0.0024 * r2 * intensity;
			float ring_chroma = 0.0045 * degauss_ring + 0.0014 * surge * r2;
			vec2 uv_g = clamp(sample_uv, vec2(0.001), vec2(0.999));
			vec2 chroma_off = (sample_uv - 0.5) * edge_chroma + vec2(ring_chroma, 0.0);
			float chroma_max = max(abs(chroma_off.x), abs(chroma_off.y));
			if (chroma_max < 0.00045) {
				col = texture(screen_texture, uv_g).rgb;
			} else {
				vec2 uv_r = clamp(sample_uv + chroma_off, vec2(0.001), vec2(0.999));
				vec2 uv_b = clamp(sample_uv - chroma_off, vec2(0.001), vec2(0.999));
				col = vec3(
					texture(screen_texture, uv_r).r,
					texture(screen_texture, uv_g).g,
					texture(screen_texture, uv_b).b
				);
			}

			// 5. True 5-tap CRT phosphor halation bloom on luminous ANSI cyan/gold/emerald characters!
			if (intensity > 0.01) {
				vec2 halo_px = vec2(0.0018, 0.0032);
				vec3 nb = (
					texture(screen_texture, clamp(uv_g + vec2(halo_px.x, 0.0), vec2(0.001), vec2(0.999))).rgb +
					texture(screen_texture, clamp(uv_g - vec2(halo_px.x, 0.0), vec2(0.001), vec2(0.999))).rgb +
					texture(screen_texture, clamp(uv_g + vec2(0.0, halo_px.y), vec2(0.001), vec2(0.999))).rgb +
					texture(screen_texture, clamp(uv_g - vec2(0.0, halo_px.y), vec2(0.001), vec2(0.999))).rgb
				) * 0.25;
				float nb_luma = dot(nb, vec3(0.299, 0.587, 0.114));
				float halo_mask = smoothstep(0.28, 0.85, nb_luma);
				float phosphor_breath = 0.90 + 0.10 * sin(time_sec * 2.15);
				vec3 halo_shoulder = max(vec3(1.0) - col * 0.45, vec3(0.22));
				col += nb * halo_mask * halo_shoulder * (0.20 * phosphor_breath + 0.10 * surge) * intensity;
			}

			// 6. Single crisp aperture-grille horizontal CRT scanline cadence (balanced — zero brightness crush!)
			float scan_s = 0.5 + 0.5 * sin(uv.y * 360.0 * 3.14159265);
			float scan_curve = scan_s * (0.68 + 0.32 * scan_s);
			float scan_mul = mix(1.0, 0.915 + 0.085 * scan_curve, intensity * 0.85);
			col *= scan_mul;

			// Subtle Trinitron RGB phosphor aperture-grille sheen
			float triad_x = uv.x * 1140.0;
			vec3 triad_rgb = vec3(
				0.986 + 0.014 * sin(triad_x),
				0.986 + 0.014 * sin(triad_x + 2.0943951),
				0.986 + 0.014 * sin(triad_x + 4.1887902)
			);
			col *= mix(vec3(1.0), triad_rgb, intensity * 0.48);

			// 7. Gentle rolling vertical CRT refresh highlight + hairline shimmer
			vec3 crt_shoulder = max(vec3(1.0) - col * 0.48, vec3(0.24));
			float roll_d = fract(uv.y - time_sec * 0.14) - 0.5;
			if (abs(roll_d) < 0.28) {
				float roll_bar = exp(-(roll_d * roll_d) * 155.0) * intensity;
				col += vec3(0.018, 0.044, 0.058) * crt_shoulder * roll_bar;
			}
			float hair_d = fract(uv.y - time_sec * 0.21) - 0.5;
			if (abs(hair_d) < 0.02) {
				float hair_line = exp(-(hair_d * hair_d) * 44000.0) * intensity;
				col += vec3(0.20, 0.88, 1.00) * crt_shoulder * (hair_line * 0.048);
			}

			// Degauss shockwave phosphor glint
			if (degauss_ring > 0.002) {
				vec3 dg_col = mix(vec3(0.14, 0.95, 1.00), vec3(1.00, 0.30, 0.78), 0.5 + 0.5 * sin(warped.x * 14.0 + time_sec * 18.0));
				col += dg_col * crt_shoulder * degauss_ring * 0.24;
			}

			// 8. Gentle peripheral vignette + soft inner glass rim shadow (keeps center luminous!)
			float vig = clamp(1.0 - 0.14 * r2 * intensity, 0.72, 1.0);
			float inner_bevel_sh = sdf > -0.040 ? smoothstep(-0.036, -0.002, sdf) * inside_glass * intensity : 0.0;
			col *= vig * (1.0 - inner_bevel_sh * 0.28);

			// 9. Subtle top-left curved glass reflection arc + hairline rim glint
			bool in_glint_sector = sdf > -0.045 && (warped.x + warped.y * 0.85) < 0.35;
			if (in_top_left || in_glint_sector) {
				float glass_arc = 0.0;
				if (in_top_left) {
					vec2 arc_rel = (warped - vec2(-0.18, -0.22)) * vec2(0.86, 1.18);
					float arc_d = (length(arc_rel) - 0.86) / 0.058;
					float top_left_sector = (1.0 - smoothstep(-0.42, 0.12, warped.x)) * (1.0 - smoothstep(-0.44, 0.08, warped.y));
					glass_arc = exp(-(arc_d * arc_d)) * top_left_sector * intensity;
				}
				float inner_rim_glint = 0.0;
				if (in_glint_sector) {
					float inner_glint_u = (sdf + 0.011) / 0.0055;
					inner_rim_glint = exp(-(inner_glint_u * inner_glint_u)) * (1.0 - smoothstep(-0.55, 0.35, warped.x + warped.y * 0.85)) * intensity;
				}
				col += vec3(0.68, 0.92, 1.00) * (glass_arc * 0.038 + inner_rim_glint * 0.072) * glass_breath;
			}
		}

		// 10. Sleek double-bevel dark obsidian CRT housing rim + crisp bezel phosphor charge on surge
		vec3 out_rgb = col;
		if (inside_glass < 0.999) {
			float bezel_depth = clamp(max(sdf, 0.0) * 22.0, 0.0, 1.0);
			float inner_step = smoothstep(0.001, 0.010, sdf) * (1.0 - smoothstep(0.014, 0.026, sdf));
			vec3 bezel_obsidian = vec3(0.012, 0.018, 0.034);
			vec3 bezel_chamfer = vec3(0.030, 0.044, 0.074);
			vec3 bezel = mix(bezel_chamfer, bezel_obsidian, bezel_depth) + vec3(0.016, 0.028, 0.044) * inner_step;
			out_rgb = mix(bezel, col, inside_glass);
		}

		if (in_rim_zone) {
			float inner_rim_u = (sdf - 0.002) / 0.0075;
			float inner_rim = exp(-(inner_rim_u * inner_rim_u)) * max(intensity, max(surge * 0.72, degauss * 0.72));
			float top_left_bevel = 0.72 + 0.28 * (1.0 - smoothstep(-0.6, 0.4, warped.x + warped.y));
			vec3 rim_col = mix(vec3(0.22, 0.62, 0.84), vec3(0.18, 0.96, 1.00), max(surge, degauss));
			out_rgb += rim_col * inner_rim * top_left_bevel * (0.34 * glass_breath + 0.48 * max(surge, degauss));

			if (inside_glass > 0.001 && (surge > 0.001 || degauss > 0.001)) {
				float edge_flash_u = (sdf + 0.007) / 0.011;
				float edge_flash = exp(-(edge_flash_u * edge_flash_u)) * inside_glass * max(surge, degauss * 0.80);
				vec3 flash_rim_col = mix(vec3(0.14, 0.95, 1.00), vec3(0.28, 1.00, 0.72), 0.35);
				out_rgb += flash_rim_col * edge_flash * 0.28;
			}
		}

		COLOR = vec4(clamp(out_rgb, vec3(0.0), vec3(1.0)), 1.0);
	}
}
