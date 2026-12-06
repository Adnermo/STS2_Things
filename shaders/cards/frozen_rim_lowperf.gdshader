// Low-perf glacier-crystal rim & icicles shader for ThingsFrozen ("冻结").
// Replaces 36-cell procedural Voronoi loops with 2 seamless toroidal Voronoi LUT taps.
shader_type canvas_item;
render_mode blend_mix;

uniform sampler2D voronoi_lut : hint_default_white, repeat_enable, filter_linear;
uniform float effect_amount : hint_range(0.0, 1.0) = 1.0;
uniform float frost_energy : hint_range(0.5, 2.5) = 1.14;
uniform float crack_flash : hint_range(0.0, 1.0) = 0.0;
uniform float crack_stage : hint_range(0.0, 1.0) = 0.0;
uniform float shatter_progress : hint_range(0.0, 1.0) = 0.0;
uniform float shimmer_speed : hint_range(0.2, 8.0) = 1.9;
uniform float shimmer_strength : hint_range(0.0, 1.0) = 0.38;
uniform float phase_offset = 0.0;
uniform float time_sec = -1.0;

varying vec4 vertex_color;

void vertex() {
	vertex_color = COLOR;
}

void fragment() {
	vec4 tex = texture(TEXTURE, UV);
	if (tex.a < 0.004) {
		COLOR = vec4(0.0);
	} else {
		float t = (time_sec >= 0.0 ? time_sec : TIME) + phase_offset;
		float luma = dot(tex.rgb, vec3(0.22, 0.44, 0.34));
		float spec = smoothstep(0.32, 0.88, luma);

		// Crisp diagonal stylized sheen across crystal planes (x^8 via repeated squaring)
		float diag = UV.x * 2.1 + UV.y * 1.6 - (t * shimmer_speed) * 0.34;
		float s1 = max(0.0, 0.5 + 0.5 * sin(diag * 3.14159));
		float s2 = s1 * s1;
		float s4 = s2 * s2;
		float sweep = s4 * s4;

		vec3 sheen_tint = vec3(0.74, 0.96, 1.00);
		vec3 col = tex.rgb * vertex_color.rgb * frost_energy;
		col += sheen_tint * sweep * shimmer_strength * (0.42 + 0.58 * spec);

		// LUT-based geometric Voronoi fracture cracks (2 seamless taps replacing 2x 3x3 hash loops)
		vec2 v_uv = vec2(UV.x, UV.y * 1.5) * 1.0833333 + vec2(0.317, 0.217);
		vec4 v1 = texture(voronoi_lut, v_uv);
		vec4 v2 = texture(voronoi_lut, v_uv * 0.73 + vec2(0.41, 0.67));
		float edge_d = min(v1.g, v2.a * 1.35);
		float cell_id = v1.b;

		float fracture = 1.0 - smoothstep(0.012, 0.044, edge_d);
		float crack_vis = clamp(crack_stage + shatter_progress * 1.25 + crack_flash * 0.6, 0.0, 1.0);
		col = mix(col, vec3(0.96, 0.99, 1.00) * 1.48, fracture * crack_vis * 0.78);

		// Icy cyan-white impact flash
		col = mix(col, vec3(0.86, 0.98, 1.00) * 1.50, crack_flash * (0.40 + 0.60 * luma));

		// Cellular shard disintegration on shatter / freeze-in on apply
		float dissolve = 1.0;
		if (shatter_progress > 0.001) {
			float cut = shatter_progress * 1.18;
			float cell_key = clamp(cell_id * 0.72 + luma * 0.28, 0.0, 1.0);
			float alive = smoothstep(cut - 0.14, cut + 0.06, cell_key);
			float burst = alive * (1.0 - alive) * 4.0;
			col += vec3(0.88, 0.99, 1.00) * burst * 0.92;
			dissolve = alive;
		} else if (effect_amount < 0.998) {
			float key_val = clamp(luma * 0.52 + cell_id * 0.48, 0.0, 1.0);
			float cutoff = (1.0 - effect_amount) * 1.16;
			dissolve = smoothstep(cutoff - 0.14, cutoff + 0.08, key_val) * smoothstep(0.0, 0.06, effect_amount);
		}

		COLOR = vec4(clamp(col, vec3(0.0), vec3(1.85)), tex.a * vertex_color.a * dissolve);
	}
}
