shader_type canvas_item;
render_mode unshaded, blend_mix;

// "Sun and Moon" (“日与月”) — Phase 2/3 High-Art Volumetric Solar Flare & Eclipse Corona Lances + Radiant Spark Sweep.
// Clean luminous astrophysical sun-lance shafts radiating diagonally from the active Sun / Eclipse orb down across
// the ruined carriage deck + crisp flying solar or pearl-gold/violet-crimson eclipse sparks!

uniform float travel_offset = 0.0;
uniform float flare_flow_time = 0.0;
uniform float flare_level : hint_range(0.0, 1.0) = 0.0;
uniform float flare_recede : hint_range(0.0, 1.0) = 0.0;
uniform float flare_hit_pulse : hint_range(0.0, 1.0) = 0.0;
uniform vec2 sun_center_uv = vec2(0.50, 0.152);
uniform float eclipse_mix : hint_range(0.0, 1.0) = 0.0;
uniform vec2 uv_x_range = vec2(0.0, 1.0);
uniform vec2 uv_y_range = vec2(0.0, 1.0);

float hash21(vec2 p) {
	p = fract(p * vec2(127.1, 311.7));
	p += dot(p, p + 34.53);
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

vec2 hash22(vec2 p) {
	vec3 p3 = fract(vec3(p.xyx) * vec3(0.1031, 0.1030, 0.0973));
	p3 += dot(p3, p3.yzx + 33.33);
	return fract((p3.xx + p3.yz) * p3.zy);
}

void fragment() {
	vec2 full_uv = vec2(mix(uv_x_range.x, uv_x_range.y, UV.x), mix(uv_y_range.x, uv_y_range.y, UV.y));
	float level = clamp(flare_level, 0.0, 1.0);
	float recede = clamp(flare_recede, 0.0, 1.0);
	float env = smoothstep(0.05, 0.65, level) * (1.0 - smoothstep(0.15, 0.98, recede));
	if (env <= 0.003 || full_uv.y > 0.90) {
		discard;
	}

	float ft = flare_flow_time;
	float hit = clamp(flare_hit_pulse, 0.0, 1.0);
	float ecl = clamp(eclipse_mix, 0.0, 1.0);

	// 1) Radiant Diagonal Volumetric Sun / Eclipse Corona Lances streaming down from sun_center_uv onto the carriage deck!
	vec2 rel = (full_uv - sun_center_uv) * vec2(2.1333, 1.0);
	float dist = length(rel);
	float ang = (dot(rel, rel) > 1e-8) ? atan(rel.y, rel.x) : 0.0; // Downward fan centered at +PI/2

	float down_mask = smoothstep(0.22, 0.48, full_uv.y) * (1.0 - smoothstep(0.74, 0.89, full_uv.y));
	float side_mask = smoothstep(0.08, 0.24, full_uv.x) * (1.0 - smoothstep(0.76, 0.92, full_uv.x));

	float beam_n1 = vnoise(vec2(ang * 13.0 + ft * 0.85, 1.7));
	float beam_n2 = vnoise(vec2(ang * 25.0 - ft * 1.35 + 4.2, 3.1));
	float sun_lances = pow(max(smoothstep(0.46, 0.88, beam_n1 * 0.58 + beam_n2 * 0.42), 1e-4), 1.55);

	float sweep_ang = 1.5708 + sin(ft * 3.8) * 0.55;
	float sweep_d1 = (ang - sweep_ang) * 7.5;
	float sweep_beam = exp(-(sweep_d1 * sweep_d1)) * (0.45 + 0.55 * hit);
	float secondary_ang = 1.5708 - cos(ft * 2.9 + 1.1) * 0.48;
	float sweep_d2 = (ang - secondary_ang) * 9.5;
	float sweep_beam2 = exp(-(sweep_d2 * sweep_d2)) * (0.35 + 0.50 * hit);

	float total_beams = (sun_lances * 0.52 + sweep_beam * 0.75 + sweep_beam2 * 0.55)
		* exp(-max(dist - 0.18, 0.0) * 1.15) * down_mask * side_mask;

	// 2) Luminous Ground-Contact Ring Pool shimmering crisply right around the heroes' boots!
	float boot_dy = (full_uv.y - 0.755) / 0.055;
	float boot_dx = (full_uv.x - 0.50) / 0.34;
	float boot_band = exp(-(boot_dy * boot_dy)) * exp(-(boot_dx * boot_dx));
	float ground_ripple = 0.55 + 0.45 * sin(full_uv.x * 26.0 - ft * 6.5 + sin(full_uv.y * 20.0) * 1.5);
	float boot_glow = boot_band * ground_ripple * (0.35 + 0.65 * hit) * side_mask;

	// 3) Crisp Organically Scattered Floating Solar / Eclipse Coronal Sparks
	vec2 sp_uv = vec2((full_uv.x + travel_offset * 0.16) * 28.0, full_uv.y * 20.0 - ft * 5.2);
	vec2 sp_id = floor(sp_uv);
	float sp_r = hash21(sp_id + vec2(19.3, 41.7));
	vec2 sp_jit = (hash22(sp_id + vec2(5.1, 11.7)) - 0.5) * 0.72;
	vec2 sp_f = (fract(sp_uv) - 0.5) - sp_jit;
	float spark = exp(-dot(sp_f * vec2(1.8, 3.0), sp_f * vec2(1.8, 3.0)) * 34.0)
		* smoothstep(0.76, 0.95, sp_r)
		* smoothstep(0.32, 0.52, full_uv.y) * (1.0 - smoothstep(0.76, 0.89, full_uv.y)) * side_mask;

	// Phase 2 pure golden-white light -> Phase 3 refined slate-indigo & warm champagne-ivory eclipse lances!
	vec3 sun_beam_col = mix(vec3(1.00, 0.78, 0.30), vec3(1.00, 0.96, 0.80), clamp(sweep_beam + hit * 0.45, 0.0, 1.0));
	vec3 sun_spark_col = vec3(1.00, 0.98, 0.88);

	vec3 ecl_outer = mix(vec3(0.54, 0.54, 0.78), vec3(0.96, 0.72, 0.44), clamp(beam_n1 * 0.85, 0.0, 1.0));
	vec3 ecl_beam_col = mix(ecl_outer, vec3(1.00, 0.96, 0.86), clamp(sweep_beam * 0.85 + hit * 0.50, 0.0, 1.0));
	vec3 ecl_spark_col = mix(vec3(1.00, 0.96, 0.84), vec3(0.88, 0.90, 1.00), smoothstep(0.78, 0.94, sp_r));

	vec3 beam_col = mix(sun_beam_col, ecl_beam_col, ecl);
	vec3 spark_col = mix(sun_spark_col, ecl_spark_col, ecl);

	float energy = clamp(total_beams * 0.52 + boot_glow * 0.38 + spark * 1.10, 0.0, 1.0);
	if (energy <= 0.004) {
		discard;
	}

	vec3 col = mix(beam_col, spark_col, clamp(spark * 0.95 + boot_glow * 0.35, 0.0, 1.0));
	float alpha = clamp(energy * env * 0.76, 0.0, 0.82);
	COLOR = vec4(clamp(col, vec3(0.0), vec3(1.0)), alpha);
}
