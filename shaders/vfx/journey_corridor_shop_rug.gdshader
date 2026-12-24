shader_type canvas_item;

// Act 3 Journey Corridor Merchant Shop Tray ("Sky-Bridge Curio Velvet Tapestry" — `corridor_shop_rug.png`):
// 1) Gentle diagonal antique-gold threadwork & brass corner filigree shimmer sweep along outer border & tassels,
//    keeping the central twilight midnight-indigo velvet card/relic/potion field 100% calm & legible!
// 2) Warm flickering amber glow emanating from the painted top-right brass hand-lantern (`lantern_uv`).
// 3) Subtle 3-mood atmospheric harmony echo (`mood_weights`: Daylight / Dusk / StarryNight).
// Strictly zero early `return;` inside fragment() (Godot 4.5.1 safe); uses `varying vec4 v_modulate`.

uniform float time_sec = 0.0;
uniform float glint_pos : hint_range(-1.5, 2.5) = -1.2;
uniform float glint_width : hint_range(0.04, 0.35) = 0.13;
uniform float gold_strength : hint_range(0.0, 1.0) = 0.58;
// (daylight, dusk, starry_night)
uniform vec3 mood_weights = vec3(0.0, 1.0, 0.0);
uniform vec2 lantern_uv = vec2(0.87519, 0.18281);

varying vec4 v_modulate;

void vertex() {
	v_modulate = COLOR;
}

void fragment() {
	vec4 tex = texture(TEXTURE, UV);
	vec3 rgb = tex.rgb;

	vec3 mw = mood_weights / max(mood_weights.x + mood_weights.y + mood_weights.z, 0.0001);
	// Subtle 3-mood atmospheric echo (never washes out cards or dims velvet too much!)
	vec3 mood_tint = vec3(1.03, 1.02, 1.01) * mw.x
		+ vec3(1.00, 0.98, 1.01) * mw.y
		+ vec3(0.91, 0.95, 1.06) * mw.z;
	rgb *= mood_tint;

	float lum = dot(rgb, vec3(0.299, 0.587, 0.114));
	float warm_rb = rgb.r - rgb.b;
	float warm_gb = rgb.g - rgb.b;

	// 1) Perimeter antique-brass filigree, gold gothic starlight border & side tassels shimmer
	vec2 centered = (UV - vec2(0.5, 0.5)) * vec2(2.0, 2.0);
	float box_edge = max(abs(centered.x), abs(centered.y));
	float border_zone = smoothstep(0.66, 0.88, box_edge);

	float gold_mask = smoothstep(0.10, 0.28, warm_rb)
		* smoothstep(0.05, 0.22, warm_gb)
		* smoothstep(0.24, 0.52, lum)
		* (0.18 + 0.82 * border_zone);

	float diag = UV.x * 0.76 + UV.y * 0.54;
	float sweep = exp(-pow((diag - glint_pos) / max(glint_width, 0.001), 2.0));
	float shimmer = 0.55 + 0.45 * sin(time_sec * 1.8 + UV.x * 14.0 - UV.y * 9.0);
	float glint_spark = pow(max(0.5 + 0.5 * sin(time_sec * 2.5 + UV.x * 34.0 + UV.y * 26.0), 0.0), 5.0);

	rgb += vec3(1.0, 0.86, 0.48) * gold_mask * (sweep * 0.34 + shimmer * 0.055 + glint_spark * 0.095) * gold_strength;

	// 2) Warm flickering lantern glow around top-right antique brass corridor lantern
	vec2 dl = (UV - lantern_uv) * vec2(1.786, 1.0);
	float d2 = dot(dl, dl);
	float core_l = exp(-d2 * 220.0);
	float halo_l = exp(-d2 * 18.0);
	float flick = 0.74 + 0.16 * sin(time_sec * 4.4 + 0.6) + 0.10 * cos(time_sec * 7.9 - 1.2);
	float lantern_boost = 0.78 * mw.x + 1.00 * mw.y + 1.18 * mw.z;
	rgb += vec3(1.0, 0.74, 0.32) * (core_l * 0.28 + halo_l * 0.085) * flick * lantern_boost;

	// 3) Ultra-whisper calm celestial sheen inside the velvet field (keeps 14 shop slots crisp!)
	float inner_velvet = (1.0 - smoothstep(0.58, 0.80, box_edge)) * smoothstep(0.08, 0.24, lum);
	float wave = 0.5 + 0.5 * sin(UV.x * 7.0 - UV.y * 5.0 + time_sec * 0.45);
	rgb += vec3(0.24, 0.22, 0.42) * inner_velvet * wave * 0.032 * (0.7 + 0.5 * mw.z);

	COLOR = vec4(clamp(rgb, vec3(0.0), vec3(1.0)), tex.a) * v_modulate;
}
