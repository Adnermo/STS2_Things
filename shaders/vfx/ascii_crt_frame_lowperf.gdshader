shader_type canvas_item;
render_mode blend_mix, unshaded;

// Zero-backbuffer-copy Trinitron CRT frame overlay for 想象之兽's Ascii Form (纯字符形态) in Low-Perf Mode.
// Pure alpha-blended bezel, chamfer rim, curved top-left glass reflection arc, soft peripheral vignette,
// subtle horizontal scanlines, gentle rolling refresh highlight, and reactive radial cyan/magenta degauss
// shockwave ring — strictly ZERO hint_screen_texture reads, ZERO pow(), ZERO reversed smoothstep().

uniform float crt_intensity : hint_range(0.0, 1.0) = 0.0;
uniform float time_sec = -1.0;
uniform float degauss_progress : hint_range(0.0, 1.0) = 0.0;
uniform float degauss_strength : hint_range(0.0, 1.0) = 0.0;

void fragment() {
	float intensity = clamp(crt_intensity, 0.0, 1.0);
	float dg_str = clamp(degauss_strength, 0.0, 1.0);
	float dp = clamp(degauss_progress, 0.0, 1.0);
	float dg_env = (1.0 - dp) * dg_str;

	if (intensity <= 0.001 && dg_env <= 0.001) {
		discard;
	}

	float t = (time_sec >= 0.0 ? time_sec : TIME);

	// 1. Subtle visual curvature on frame/scanline coordinates matching ascii_crt_screen_postfx.gdshader
	vec2 p = UV * 2.0 - 1.0;
	vec2 ps = p * mix(1.0, 0.976, intensity);
	float r2 = dot(ps, ps);
	float k = 0.046 * intensity;
	vec2 warped = ps * (1.0 + k * r2);
	vec2 uv = warped * 0.5 + 0.5;

	// 2. Rounded obsidian CRT monitor glass bezel SDF (thin framing — never clips combat HP bars!)
	vec2 half_box = mix(vec2(1.025, 1.025), vec2(0.996, 0.996), intensity);
	float corner_r = 0.046 * intensity;
	vec2 q = abs(warped) - (half_box - vec2(corner_r));
	float sdf = length(max(q, vec2(0.0))) + min(max(q.x, q.y), 0.0) - corner_r;
	float inside_glass = 1.0 - smoothstep(-0.004, 0.006, sdf);
	float bezel_vis = (1.0 - inside_glass) * smoothstep(0.0, 0.18, intensity);

	vec3 premul = vec3(0.0);
	float cover = 0.0;

	bool in_top_left = warped.x < 0.12 && warped.y < 0.08;
	bool in_rim_zone = sdf > -0.055;
	float glass_breath = (in_top_left || in_rim_zone) ? (0.88 + 0.12 * sin(t * 1.85)) : 1.0;

	if (inside_glass > 0.001 || bezel_vis < 0.999) {
		// 3. Subtle dark horizontal scanlines + soft edge vignette + inner bevel shadow (center stays crisp!)
		if (intensity > 0.001) {
			float scan_s = 0.5 + 0.5 * sin(uv.y * 360.0 * 3.14159265);
			float scan_curve = scan_s * (0.68 + 0.32 * scan_s);
			float scan_dark = (1.0 - scan_curve) * 0.062 * intensity;
			float vig_dark = clamp(0.14 * r2 * intensity, 0.0, 0.28);
			float inner_bevel_sh = (sdf > -0.040 && inside_glass > 0.001)
				? smoothstep(-0.036, -0.002, sdf) * inside_glass * intensity * 0.28
				: 0.0;

			float dark_keep = (1.0 - scan_dark) * (1.0 - vig_dark) * (1.0 - inner_bevel_sh);
			float glass_dark_a = clamp(1.0 - dark_keep, 0.0, 0.62);
			premul = vec3(0.006, 0.012, 0.024) * glass_dark_a;
			cover = glass_dark_a;

			if (inside_glass > 0.001) {
				// 4. Gentle rolling vertical CRT refresh highlight + hairline shimmer
				float roll_d = fract(uv.y - t * 0.14) - 0.5;
				if (abs(roll_d) < 0.28) {
					float roll_bar = exp(-(roll_d * roll_d) * 155.0) * intensity * inside_glass;
					premul += vec3(0.018, 0.044, 0.058) * roll_bar;
				}
				float hair_d = fract(uv.y - t * 0.21) - 0.5;
				if (abs(hair_d) < 0.02) {
					float hair_line = exp(-(hair_d * hair_d) * 44000.0) * intensity * inside_glass;
					premul += vec3(0.20, 0.88, 1.00) * (hair_line * 0.042);
				}

				// 5. Top-left curved glass reflection arc + hairline inner rim glint
				bool in_glint_sector = sdf > -0.045 && (warped.x + warped.y * 0.85) < 0.35;
				if (in_top_left || in_glint_sector) {
					float glass_arc = 0.0;
					if (in_top_left) {
						vec2 arc_rel = (warped - vec2(-0.18, -0.22)) * vec2(0.86, 1.18);
						float arc_d = (length(arc_rel) - 0.86) / 0.058;
						float top_left_sector = (1.0 - smoothstep(-0.42, 0.12, warped.x)) * (1.0 - smoothstep(-0.44, 0.08, warped.y));
						glass_arc = exp(-(arc_d * arc_d)) * top_left_sector * intensity * inside_glass;
					}
					float inner_rim_glint = 0.0;
					if (in_glint_sector) {
						float inner_glint_u = (sdf + 0.011) / 0.0055;
						inner_rim_glint = exp(-(inner_glint_u * inner_glint_u)) * (1.0 - smoothstep(-0.55, 0.35, warped.x + warped.y * 0.85)) * intensity * inside_glass;
					}
					premul += vec3(0.68, 0.92, 1.00) * (glass_arc * 0.036 + inner_rim_glint * 0.068) * glass_breath;
				}
			}
		}
	}

	// 6. Reactive radial cyan/magenta CRT degauss shockwave ring (boss hurt / terminal overflow)
	if (dg_env > 0.001 && inside_glass > 0.001) {
		float rad = length((uv - vec2(0.58, 0.45)) * vec2(1.777, 1.0));
		float wave_r = mix(0.08, 1.15, dp);
		float ring_c_u = (rad - (wave_r + 0.013)) / 0.046;
		float ring_m_u = (rad - (wave_r - 0.013)) / 0.046;
		float ring_core_u = (rad - wave_r) / 0.022;
		float ring_c = exp(-(ring_c_u * ring_c_u)) * dg_env * inside_glass;
		float ring_m = exp(-(ring_m_u * ring_m_u)) * dg_env * inside_glass;
		float ring_core = exp(-(ring_core_u * ring_core_u)) * dg_env * inside_glass;
		float shimmer = 0.82 + 0.18 * sin(warped.x * 16.0 + t * 20.0);
		vec3 dg_rgb = (vec3(0.14, 0.95, 1.00) * ring_c * 0.24
			+ vec3(1.00, 0.30, 0.78) * ring_m * 0.22
			+ vec3(0.86, 0.98, 1.00) * ring_core * 0.14) * shimmer;
		premul += dg_rgb;
	}

	// 7. Double-bevel dark obsidian CRT monitor bezel housing (smooth intensity fade-in on morph)
	if (bezel_vis > 0.001) {
		float bezel_depth = clamp(max(sdf, 0.0) * 22.0, 0.0, 1.0);
		float inner_step = smoothstep(0.001, 0.010, sdf) * (1.0 - smoothstep(0.014, 0.026, sdf));
		vec3 bezel_obsidian = vec3(0.012, 0.018, 0.034);
		vec3 bezel_chamfer = vec3(0.030, 0.044, 0.074);
		vec3 bezel = mix(bezel_chamfer, bezel_obsidian, bezel_depth) + vec3(0.016, 0.028, 0.044) * inner_step;
		premul = mix(premul, bezel, bezel_vis);
		cover = mix(cover, 1.0, bezel_vis);
	}

	// 8. Cyan/gold chamfer rim reflection + reactive bezel phosphor flash on degauss
	if (in_rim_zone) {
		float inner_rim_u = (sdf - 0.002) / 0.0075;
		float inner_rim = exp(-(inner_rim_u * inner_rim_u)) * max(intensity, dg_env * 0.72);
		float top_left_bevel = 0.72 + 0.28 * (1.0 - smoothstep(-0.6, 0.4, warped.x + warped.y));
		float gold_accent = clamp(
			(1.0 - smoothstep(-0.75, 0.15, warped.x + warped.y)) * 0.26
			+ smoothstep(0.42, 0.94, abs(warped.x) * abs(warped.y)) * 0.22,
			0.0,
			0.42
		);
		vec3 base_rim = mix(vec3(0.22, 0.64, 0.86), vec3(0.92, 0.78, 0.42), gold_accent);
		vec3 rim_col = mix(base_rim, vec3(0.18, 0.96, 1.00), dg_env);
		premul += rim_col * inner_rim * top_left_bevel * (0.34 * glass_breath + 0.46 * dg_env);

		if (dg_env > 0.001 && inside_glass > 0.001) {
			float edge_flash_u = (sdf + 0.007) / 0.011;
			float edge_flash = exp(-(edge_flash_u * edge_flash_u)) * inside_glass * dg_env * 0.80;
			vec3 flash_rim_col = mix(vec3(0.14, 0.95, 1.00), vec3(0.28, 1.00, 0.72), 0.35);
			premul += flash_rim_col * edge_flash * 0.26;
		}
	}

	// Convert premultiplied-over accumulation cleanly to straight blend_mix RGBA without clamping glow channels
	float peak = max(premul.r, max(premul.g, premul.b));
	float out_a = clamp(max(cover, peak), 0.0, 1.0);
	if (out_a <= 0.001) {
		discard;
	}
	vec3 out_rgb = clamp(premul / out_a, vec3(0.0), vec3(1.0));
	COLOR = vec4(out_rgb, out_a);
}
