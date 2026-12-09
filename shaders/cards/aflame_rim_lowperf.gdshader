// Low-perf optical fire plume shader for ThingsAflame ("着火").
// Uses 1 flow_noise tap + 1 TEXTURE tap + early transparent discard before glow/dissolve math.
shader_type canvas_item;
render_mode blend_mix;

uniform sampler2D flow_noise : repeat_enable, filter_linear;
uniform float effect_amount : hint_range(0.0, 1.0) = 1.0;
uniform float dissolve_mode : hint_range(0.0, 2.0) = 0.0;
uniform float flame_energy : hint_range(0.5, 2.5) = 1.18;
uniform float burn_flash : hint_range(0.0, 1.0) = 0.0;
uniform float urgency : hint_range(0.0, 1.0) = 0.0;
uniform float phase_offset = 0.0;
uniform float time_sec = -1.0;

varying vec4 vertex_color;

float sd_round_box(vec2 p, vec2 b, float r) {
	vec2 q = abs(p) - b + vec2(r);
	return length(max(q, vec2(0.0))) + min(max(q.x, q.y), 0.0) - r;
}

void vertex() {
	vertex_color = COLOR;
}

void fragment() {
	float t = (time_sec >= 0.0 ? time_sec : TIME) + phase_offset;
	vec2 uv = UV;
	vec2 p = (uv - vec2(0.5)) * vec2(1.0, 1.5);
	float card_sdf = sd_round_box(p, vec2(0.336, 0.474), 0.036);

	float sway_mask = smoothstep(-0.015, 0.13, card_sdf);
	float spd = 1.0 + 0.28 * urgency;

	vec4 fn_macro = texture(flow_noise, vec2(uv.x * 1.15, uv.y * 1.45) + vec2(sin(t * 0.48) * 0.025, t * 0.42 * spd));

	float curl_x = ((fn_macro.r - 0.5) * 0.022 + sin(uv.y * 13.0 + t * 4.4 * spd) * 0.0042)
		* (0.14 + 0.86 * sway_mask) * (1.0 + 0.22 * urgency);
	float stretch_y = dissolve_mode > 1.5 ? 0.014 * (1.0 - effect_amount) : 0.0;
	float curl_y = ((fn_macro.g - 0.5) * 0.018 + stretch_y) * (0.16 + 0.84 * sway_mask);

	vec2 sample_uv = clamp(uv + vec2(curl_x, curl_y), vec2(0.002), vec2(0.998));
	vec4 tex = texture(TEXTURE, sample_uv);
	if (tex.a < 0.004) {
		discard;
	}

	float luma = dot(tex.rgb, vec3(0.30, 0.56, 0.14));
	float wave = fn_macro.g * 0.64 + fn_macro.b * 0.36;
	float flicker = 0.90 + 0.24 * wave + 0.07 * sin(t * 6.8 + uv.y * 14.0);
	float energy = flame_energy * 1.08 * flicker * (1.0 + 0.22 * urgency);

	vec3 col = tex.rgb * energy;
	float hot_thread = smoothstep(0.48, 0.88, luma * (0.80 + 0.42 * wave));
	col += vec3(1.00, 0.64, 0.18) * hot_thread * (0.26 + 0.24 * urgency);
	col += vec3(1.00, 0.92, 0.60) * smoothstep(0.76, 0.97, luma * wave) * (0.18 + 0.20 * urgency);

	float tip_breath = mix(1.0, 0.84 + 0.34 * wave, sway_mask * (1.0 - smoothstep(0.28, 0.72, tex.a)));
	float alpha = clamp(tex.a * tip_breath, 0.0, 1.0);

	if (burn_flash > 0.001) {
		vec3 flash_c = mix(vec3(1.0, 0.52, 0.12), vec3(1.0, 0.94, 0.66), smoothstep(0.25, 0.85, luma));
		col = mix(col, flash_c * 1.42, burn_flash * 0.62);
	}

	if (effect_amount < 0.998) {
		if (dissolve_mode < 0.5) {
			float key = clamp((1.0 - uv.y) * 0.42 + luma * 0.36 + fn_macro.r * 0.22, 0.0, 1.0);
			float cut = (1.0 - effect_amount) * 1.18;
			alpha *= smoothstep(cut - 0.18, cut + 0.10, key) * smoothstep(0.0, 0.06, effect_amount);
		} else if (dissolve_mode < 1.5) {
			float cool = 1.0 - effect_amount;
			vec3 ash_smoke = vec3(luma * 0.46 + 0.16, luma * 0.44 + 0.16, luma * 0.50 + 0.19);
			col = mix(col, ash_smoke, cool * 0.94);
			float key = clamp(luma * 0.48 + fn_macro.r * 0.30 + (1.0 - uv.y) * 0.22, 0.0, 1.0);
			float cut = (1.0 - effect_amount) * 1.18;
			alpha *= smoothstep(cut - 0.22, cut + 0.12, key) * smoothstep(0.0, 0.06, effect_amount);
		} else {
			float key = clamp((1.0 - uv.y) * 0.46 + luma * 0.34 + fn_macro.g * 0.20, 0.0, 1.0);
			float cut = (1.0 - effect_amount) * 1.18;
			float d = smoothstep(cut - 0.20, cut + 0.10, key) * smoothstep(0.0, 0.07, effect_amount);
			float blaze = d * (1.0 - d) * 4.0;
			col += vec3(1.0, 0.80, 0.28) * blaze * 0.95;
			alpha *= d;
		}
	}

	if (alpha < 0.004) {
		discard;
	}

	COLOR = vec4(clamp(col * vertex_color.rgb, vec3(0.0), vec3(1.85)), alpha * vertex_color.a);
}
