shader_type canvas_item;
render_mode unshaded;

// Soft grounded contact AO + dynamically rotating elongated directional cast shadow on the
// cracked stone floor beneath each player/monster standing in the Act 3 "Journey" corridor.
// Supports static lighting, continuous Sun-Moon rotating shadows, and Van Gogh Prussian-cobalt shadow grounding!

uniform float mood_day : hint_range(0.0, 1.0) = 1.0;
uniform float mood_dusk : hint_range(0.0, 1.0) = 0.0;
uniform float mood_night : hint_range(0.0, 1.0) = 0.0;
uniform float van_gogh_progress : hint_range(0.0, 1.0) = 0.0;
uniform vec3 style_floor_shadow_tint = vec3(0.015, 0.035, 0.11);

uniform float beam_exposure : hint_range(0.0, 1.0) = 0.65;
uniform float actor_alpha : hint_range(0.0, 1.0) = 1.0;
uniform float shadow_dir_x : hint_range(-1.2, 1.2) = 0.58;
uniform float shadow_cycle_scale : hint_range(0.0, 1.2) = 1.0;

varying vec2 rot_cs;

void vertex() {
	float angle = shadow_dir_x * 0.36;
	rot_cs = vec2(cos(angle), sin(angle));
}

void fragment() {
	if (actor_alpha < 0.004) {
		discard;
	}

	float w_sum = max(mood_day + mood_dusk + mood_night, 0.0001);
	float wd = mood_day / w_sum;
	float wk = mood_dusk / w_sum;
	float wn = mood_night / w_sum;

	vec2 boot_uv = vec2(0.50, 0.44);
	vec2 p_contact = (UV - boot_uv) / vec2(0.16, 0.14);
	float c_d2 = dot(p_contact, p_contact);
	float contact = c_d2 < 3.2 ? exp(-c_d2 * 2.2) : 0.0;

	float abs_dir = abs(shadow_dir_x);
	float stretch_x = mix(0.18, 0.34, clamp(abs_dir, 0.0, 1.0)) * (wd * 0.96 + wk * 1.14 + wn * 0.90);
	float stretch_y = mix(0.14, 0.24, clamp(abs_dir, 0.0, 1.0)) * (wd * 0.96 + wk * 1.10 + wn * 0.92);
	vec2 cast_offset = vec2(shadow_dir_x * 0.22, 0.06 + abs_dir * 0.10);
	vec2 cast_center = boot_uv + cast_offset;

	float cs = rot_cs.x;
	float sn = rot_cs.y;
	vec2 rel = UV - cast_center;
	vec2 rot = vec2(rel.x * cs + rel.y * sn, -rel.x * sn + rel.y * cs);
	vec2 p_cast = rot / vec2(max(stretch_x, 0.05), max(stretch_y * 0.62, 0.05));
	float cast_d2 = dot(p_cast, p_cast);
	float cast_sh = cast_d2 < 3.5 ? exp(-cast_d2 * 1.9) : 0.0;

	float cast_strength = (0.28 + 0.34 * beam_exposure) * (wd * 0.92 + wk * 1.08 + wn * 0.78) * shadow_cycle_scale;
	float alpha = clamp(contact * 0.58 + cast_sh * cast_strength, 0.0, 0.74) * actor_alpha;
	if (alpha < 0.002) {
		discard;
	}

	vec3 col =
		vec3(0.04, 0.05, 0.08) * wd +
		vec3(0.07, 0.03, 0.08) * wk +
		vec3(0.02, 0.03, 0.09) * wn;
	if (van_gogh_progress > 0.005) {
		col = mix(col, style_floor_shadow_tint, clamp(van_gogh_progress, 0.0, 1.0));
	}

	COLOR = vec4(col, alpha);
}
