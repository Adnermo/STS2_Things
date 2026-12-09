shader_type canvas_item;
render_mode unshaded, blend_add;

// Exquisite GPU Optical Cathedral Prism Refraction Beam shader for ThingsPrismRefractionPower.
// Replaces crude flat polyline stripes with continuous physical chromatic dispersion across an arched
// quadratic Bezier light ray, high-speed caustic filaments, twin diverging chromatic sub-rays,
// incandescent spearhead whip-crack, and glittering prismatic shatter dissolve!

uniform vec2 p0_uv = vec2(0.15, 0.65);
uniform vec2 p1_uv = vec2(0.50, 0.25);
uniform vec2 p2_uv = vec2(0.85, 0.65);
uniform vec2 rect_size = vec2(420.0, 220.0);
uniform float progress : hint_range(0.0, 1.0) = 0.0;
uniform float age_sec = 0.0;

varying vec2 v_px;
varying vec2 v_a;
varying vec2 v_b;
varying vec2 v_c;
varying vec4 v_head; // (head_pt.xy, head_tan.xy)
varying vec4 v_env;  // (head_t, spear_vis, base_fade, dissolve_mix)
varying float v_dissolve_front;

float hash21(vec2 p) {
	p = fract(p * vec2(127.1, 311.7));
	p += dot(p, p + 34.5);
	return fract(p.x * p.y);
}

float vnoise(vec2 p) {
	vec2 i = floor(p);
	vec2 f = fract(p);
	vec2 u = f * f * (3.0 - 2.0 * f);
	return mix(
		mix(hash21(i), hash21(i + vec2(1.0, 0.0)), u.x),
		mix(hash21(i + vec2(0.0, 1.0)), hash21(i + vec2(1.0, 1.0)), u.x),
		u.y);
}

vec2 eval_quad(vec2 a, vec2 b, vec2 c, float t) {
	float it = 1.0 - t;
	return it * it * a + 2.0 * it * t * b + t * t * c;
}

vec2 eval_quad_tan(vec2 a, vec2 b, vec2 c, float t) {
	return 2.0 * (1.0 - t) * (b - a) + 2.0 * t * (c - b);
}

void vertex() {
	v_px = UV * rect_size;
	v_a = p0_uv * rect_size;
	v_b = p1_uv * rect_size;
	v_c = p2_uv * rect_size;

	float head_t = smoothstep(0.0, 0.13, age_sec);
	vec2 head_pt = eval_quad(v_a, v_b, v_c, head_t);
	vec2 head_tan_raw = eval_quad_tan(v_a, v_b, v_c, head_t);
	float head_tan_len2 = dot(head_tan_raw, head_tan_raw);
	vec2 head_tan = head_tan_len2 > 1e-8 ? head_tan_raw * inversesqrt(head_tan_len2) : vec2(1.0, 0.0);
	float spear_vis = 1.0 - smoothstep(0.11, 0.24, age_sec);
	float base_fade = 1.0 - smoothstep(0.30, 0.58, age_sec);
	float dissolve_mix = smoothstep(0.20, 0.44, age_sec);

	v_head = vec4(head_pt, head_tan);
	v_env = vec4(head_t, spear_vis, base_fade, dissolve_mix);
	v_dissolve_front = smoothstep(0.24, 0.56, age_sec);
}

// Smooth European cathedral stained-glass dispersion palette across signed lateral offset `x` in [-1 .. +1]:
//   -1.0 = Deep Ruby Crimson -> -0.45 = Antique Amber-Gold -> 0.0 = Luminous Pearl Ivory
//   +0.45 = Crystal Emerald-Cyan -> +1.0 = Deep Cobalt Sapphire-Violet
vec3 cathedral_spectrum(float x) {
	vec3 ruby = vec3(1.00, 0.16, 0.30);
	vec3 gold = vec3(1.00, 0.78, 0.22);
	vec3 ivory = vec3(1.00, 0.99, 0.93);
	vec3 cyan = vec3(0.18, 0.84, 1.00);
	vec3 cobalt = vec3(0.32, 0.38, 1.00);

	if (x < -0.42) {
		return mix(ruby, gold, smoothstep(-1.0, -0.42, x));
	}
	if (x < 0.0) {
		return mix(gold, ivory, smoothstep(-0.42, 0.0, x));
	}
	if (x < 0.42) {
		return mix(ivory, cyan, smoothstep(0.0, 0.42, x));
	}
	return mix(cyan, cobalt, smoothstep(0.42, 1.0, x));
}

void fragment() {
	float head_t = v_env.x;
	float spear_vis = v_env.y;
	float base_fade = v_env.z;
	if (base_fade < 0.004 && spear_vis < 0.004) {
		discard;
	}

	vec2 px = v_px;
	vec2 a = v_a;
	vec2 b = v_b;
	vec2 c = v_c;
	vec2 bmin = min(a, min(b, c)) - 80.0;
	vec2 bmax = max(a, max(b, c)) + 80.0;
	if ((px.x < bmin.x || px.x > bmax.x || px.y < bmin.y || px.y > bmax.y) && spear_vis < 0.004) {
		discard;
	}

	// Fast 14-sample coarse search + early distance cull BEFORE Newton refinement & vnoise!
	float best_t = 0.0;
	float best_d2 = 1e12;
	for (int i = 0; i <= 14; i++) {
		float st = float(i) / 14.0;
		vec2 q = eval_quad(a, b, c, st);
		vec2 diff = px - q;
		float d2 = dot(diff, diff);
		if (d2 < best_d2) {
			best_d2 = d2;
			best_t = st;
		}
	}

	vec2 head_pt = v_head.xy;
	vec2 head_tan = v_head.zw;
	vec2 head_rel = px - head_pt;
	if (best_d2 > 6800.0 && (spear_vis < 0.004 || dot(head_rel, head_rel) > 18000.0)) {
		discard;
	}

	// Local bisection / tangent projection refinement for pixel-exact curve coordinates
	for (int r = 0; r < 2; r++) {
		vec2 q = eval_quad(a, b, c, best_t);
		vec2 dq = eval_quad_tan(a, b, c, best_t);
		float denom = max(dot(dq, dq), 1.0);
		best_t = clamp(best_t + dot(px - q, dq) / denom, 0.0, 1.0);
	}

	vec2 curve_pt = eval_quad(a, b, c, best_t);
	vec2 tan_raw = eval_quad_tan(a, b, c, best_t);
	float tan_len2 = dot(tan_raw, tan_raw);
	vec2 tan_v = tan_len2 > 1e-8 ? tan_raw * inversesqrt(tan_len2) : vec2(1.0, 0.0);
	vec2 norm_v = vec2(-tan_v.y, tan_v.x);
	vec2 rel = px - curve_pt;
	float signed_d = dot(rel, norm_v);
	float abs_d = abs(signed_d);
	float dist_end = length(rel);

	// Timing envelope:
	//   0.00 .. 0.13s : explosive whip-crack shoot from struck sparrow to ally!
	//   0.13 .. 0.30s : radiant prismatic optical bridge pulsing with racing caustics
	//   0.30 .. 0.58s : shimmering crystalline dissolve into scattered light motes (never rubber-bands!)
	float head_mask = 1.0 - smoothstep(head_t - 0.04, head_t + 0.02, best_t);
	// Endpoint taper prevents blocky caps at p0 and p2
	float end_taper = smoothstep(0.0, 0.05, best_t) * (1.0 - smoothstep(0.94, 1.0, best_t));

	// Physical optical dispersion width & spatial/envelope visibility check BEFORE vnoise!
	float arch_belly = sin(best_t * PI);
	float head_pinch = 1.0 - smoothstep(max(0.0, head_t - 0.26), head_t + 0.01, best_t);
	float tail_pinch = smoothstep(0.0, 0.14, best_t);
	float disp_width = mix(6.5, 21.0, arch_belly) * mix(0.22, 1.0, head_pinch) * mix(0.42, 1.0, tail_pinch) * (1.0 + 0.26 * (1.0 - progress));
	float tip_clip = 1.0 - smoothstep(disp_width * 1.9, disp_width * 2.8, dist_end);

	float beam_vis_max = head_mask * base_fade * tip_clip;
	if ((beam_vis_max < 0.004 || abs_d > disp_width * 2.8) && spear_vis < 0.004) {
		discard;
	}

	// Dissolve wave sweeps naturally from source -> target with faceted sparkle noise
	float n_flow1 = vnoise(vec2(best_t * 14.0 - age_sec * 16.0, signed_d * 0.14 + 2.3));
	float n_flow2 = vnoise(vec2(best_t * 26.0 - age_sec * 24.0, signed_d * 0.24 - 5.1));
	float caustic_flow = n_flow1 * 0.62 + n_flow2 * 0.38;

	float dissolve_front = v_dissolve_front;
	float dissolve_cut = smoothstep(dissolve_front - 0.18, dissolve_front + 0.22, best_t * 0.45 + caustic_flow * 0.72 + (1.0 - dissolve_front) * 0.35);
	float global_fade = base_fade * mix(1.0, dissolve_cut, v_env.w);

	if ((global_fade < 0.004 || head_mask < 0.004) && spear_vis < 0.004) {
		discard;
	}

	float lat_coord = clamp(signed_d / max(disp_width, 1.0), -1.0, 1.0);

	// 1. Soft wide prismatic atmospheric bloom halo
	float halo_w = disp_width * 1.85;
	float halo = exp(-(abs_d * abs_d) / max(halo_w * halo_w * 0.42, 1.0));
	vec3 spec_col = cathedral_spectrum(lat_coord * 1.15);

	// 2. Main faceted optical dispersion beam with racing caustic streaks
	float beam_w = disp_width * 0.62;
	float main_body = exp(-(abs_d * abs_d) / max(beam_w * beam_w * 0.50, 1.0));
	float filament_mod = 0.72 + 0.55 * caustic_flow;

	// 3. Incandescent razor-sharp white-gold optical core (tapered at spear tip!)
	float core_w = mix(1.8, 3.8, arch_belly) * mix(0.35, 1.0, head_pinch) * (1.0 - 0.35 * progress);
	float core = exp(-(abs_d * abs_d) / max(core_w * core_w, 1.0));

	// 4. Twin refracted chromatic sub-rays gently splitting & recombining around the main ray!
	float split_off = arch_belly * (11.5 + 6.5 * progress) + sin(best_t * TAU * 1.5 - age_sec * 18.0) * 2.8;
	float sub_ruby_d = abs(signed_d + split_off);
	float sub_cyan_d = abs(signed_d - split_off);
	float sub_ruby = exp(-(sub_ruby_d * sub_ruby_d) / 11.0) * (0.65 + 0.45 * n_flow2);
	float sub_cyan = exp(-(sub_cyan_d * sub_cyan_d) / 11.0) * (0.65 + 0.45 * n_flow1);

	// 5. Blazing optical spearhead right at `head_t` during the initial strike whip!
	float spear_glow = 0.0;
	float spear_star = 0.0;
	if (spear_vis > 0.004) {
		float head_along = dot(head_rel, head_tan);
		float head_perp = dot(head_rel, vec2(-head_tan.y, head_tan.x));
		spear_glow = exp(-(head_along * head_along) / 520.0 - (head_perp * head_perp) / 88.0) * spear_vis;
		spear_star = (exp(-abs(head_perp) * 0.35) * exp(-abs(head_along) * 0.045)
		            + exp(-abs(head_along) * 0.28) * exp(-abs(head_perp) * 0.075)) * spear_vis;
	}

	// 6. Glittering chromatic diamond glints twinkling along the decaying prism wake
	vec2 glint_grid = vec2(best_t * 22.0 - age_sec * 9.5, signed_d * 0.12);
	vec2 gc = floor(glint_grid);
	vec2 gf = fract(glint_grid) - 0.5;
	float g_rnd = hash21(gc + vec2(17.3, 9.1));
	float glint = 0.0;
	if (g_rnd > 0.72 && abs_d < disp_width * 1.3) {
		float gd = abs(gf.x) + abs(gf.y);
		float twinkle = 0.5 + 0.5 * sin(age_sec * 24.0 + g_rnd * 40.0);
		glint = (1.0 - smoothstep(0.04, 0.32, gd)) * twinkle * (0.55 + 0.45 * progress);
	}

	vec3 col = vec3(0.0);
	col += spec_col * halo * 0.46;
	col += spec_col * main_body * filament_mod * 0.96;
	col += vec3(1.00, 0.98, 0.92) * core * (1.18 + 0.30 * caustic_flow);
	col += vec3(1.00, 0.24, 0.36) * sub_ruby * 0.78 * arch_belly;
	col += vec3(0.20, 0.86, 1.00) * sub_cyan * 0.78 * arch_belly;
	col += mix(vec3(1.00, 0.94, 0.72), spec_col, 0.45) * glint * 1.15;

	float ray_mask = head_mask * global_fade * tip_clip * (0.35 + 0.65 * end_taper);
	col *= ray_mask;

	// Add blazing spearhead cleanly on top
	col += vec3(1.00, 0.97, 0.88) * (spear_glow * 1.25 + spear_star * 0.85);

	float alpha = clamp(max(col.r, max(col.g, col.b)), 0.0, 1.0);
	if (alpha < 0.004) {
		discard;
	}
	COLOR = vec4(col, alpha);
}
