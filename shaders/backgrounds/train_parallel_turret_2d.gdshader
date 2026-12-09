shader_type canvas_item;
render_mode unshaded;

// Pure 2D hand-painted lighting, cylindrical shading preservation, barrel heat glow,
// and destructible combat feedback shader for the Parallel Forest Train's
// HumanFaceColumn / HumanFaceTower-style 2D cylindrical rotating roof turrets.
//
// Compatible with both Vulkan/D3D12 Forward+ and OpenGL 3.3 gl_compatibility.

uniform float time_sec = 0.0;
uniform float sun_open : hint_range(0.0, 1.0) = 0.65;
uniform float damage_ratio : hint_range(0.0, 1.0) = 0.0;
uniform float target_highlight : hint_range(0.0, 1.0) = 0.0;
uniform float hit_flash : hint_range(0.0, 1.0) = 0.0;
uniform float barrel_heat : hint_range(0.0, 1.0) = 0.0;
uniform float wrap_u : hint_range(0.0, 1.0) = 0.0;
uniform float u_offset = 0.0;

void fragment() {
	vec2 sample_uv = wrap_u > 0.5 ? vec2(fract(UV.x + u_offset), clamp(UV.y, 0.002, 0.998)) : UV;
	vec4 tex;
	if (wrap_u > 0.5) {
		tex = textureLod(TEXTURE, sample_uv, 0.0);
	} else {
		tex = texture(TEXTURE, sample_uv);
	}
	vec4 vcol = COLOR;
	float out_a = tex.a * vcol.a;
	if (out_a < 0.008) {
		discard;
	}

	// Preserve per-vertex / per-sprite 2D cylindrical directional shading (`vcol.rgb`)!
	vec3 col = tex.rgb * vcol.rgb;
	float luma = dot(col, vec3(0.299, 0.587, 0.114));

	// 1) Dappled cathedral forest sunlight modulation matching `train_parallel_car_lighting.gdshader`
	vec3 hull_shade = mix(vec3(0.92, 0.96, 0.96), vec3(1.10, 1.08, 0.98), sun_open);
	col *= hull_shade;
	col += vec3(0.08, 0.09, 0.045) * sun_open * (0.30 + 0.55 * luma);

	// 2) Subtle glowing orange barrel heat inside cooling jacket perforations right after firing
	if (barrel_heat > 0.01) {
		float heat_flicker = 0.88 + 0.12 * sin(time_sec * 31.0);
		float is_dark_hole = 1.0 - smoothstep(0.06, 0.24, dot(tex.rgb, vec3(0.299, 0.587, 0.114)));
		float jacket_zone = smoothstep(0.18, 0.34, UV.x) * (1.0 - smoothstep(0.68, 0.82, UV.x))
			* smoothstep(0.28, 0.42, UV.y) * (1.0 - smoothstep(0.58, 0.72, UV.y));
		col += vec3(0.95, 0.36, 0.06) * barrel_heat * heat_flicker * jacket_zone * (0.28 + 0.72 * is_dark_hole);
	}

	// 3) Battle-damage soot patina as the carriage loses HP
	if (damage_ratio > 0.01) {
		float cur_l = dot(col, vec3(0.299, 0.587, 0.114));
		vec3 weathered = mix(col, vec3(cur_l * 0.68, cur_l * 0.66, cur_l * 0.65), damage_ratio * 0.45);
		col = mix(col, weathered, damage_ratio * 0.65);
	}

	// 4) Ultra-subtle near-field forest air harmony
	vec3 forest_air = mix(vec3(0.18, 0.36, 0.32), vec3(0.64, 0.76, 0.52), sun_open * 0.55);
	col = mix(col, forest_air, 0.025);

	// 5) Target aim highlight & impact hit flash
	if (target_highlight > 0.005) {
		col *= 1.0 + target_highlight * 0.16;
		col += vec3(0.08, 0.14, 0.22) * target_highlight;
	}
	if (hit_flash > 0.005) {
		col = mix(col, vec3(1.16, 1.06, 0.88), hit_flash * 0.74);
	}

	COLOR = vec4(clamp(col, vec3(0.0), vec3(1.25)), out_a);
}
