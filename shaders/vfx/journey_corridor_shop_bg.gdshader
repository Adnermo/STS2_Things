shader_type canvas_item;
render_mode unshaded;

// Act 3 Journey Corridor Merchant Room ("Horizontal Open-Air Sky-Bridge Curio Pavilion") base plate shader:
// 1) Gentle high-altitude breeze sway STRICTLY on the scalloped velvet canopy valance & fluttering
//    crimson wind ribbons (masked by sky_mask_tex.b; stone parapet, iron poles & deck stay rock-solid).
// 2) Cohesive 3-mood architectural ambient grading (Daylight / Dusk / StarryNight via mood_weights).
// 3) Live warm oil-flame micro-flicker on all 3 hanging/pier antique brass lanterns + distant
//    Shattered Sky-Observatory Dome warm beacon glow (calm in Daylight, cozy in Dusk/StarryNight).
// 4) Subtle antique-brass specular shimmer on the travel-chest armillary sphere.
// NOTE: Strictly zero early `return;` inside fragment() (Godot 4.5.1 safe); uses `varying vec4 v_modulate`.

uniform sampler2D sky_mask_tex : filter_linear, repeat_disable;
uniform float time_sec = 0.0;
// (daylight, dusk, starry_night) — sum normalized inside fragment
uniform vec3 mood_weights = vec3(0.0, 1.0, 0.0);

// Exact auto-detected 2560x1200 canvas UV anchors (from source_assets/merchant/corridor_skybridge/corridor_shop_layout.json)
uniform vec2 pier_lantern_uv = vec2(0.44380, 0.42145);
uniform vec2 canopy_left_lantern_uv = vec2(0.56809, 0.35518);
uniform vec2 canopy_right_lantern_uv = vec2(0.71580, 0.33897);
uniform vec2 observatory_beacon_uv = vec2(0.26700, 0.32042);
uniform vec2 chest_armillary_uv = vec2(0.75177, 0.49076);

const float OMEGA = 1.5707963268; // TAU / 4.0s harmonic rhythm

varying vec4 v_modulate;

void vertex() {
	v_modulate = COLOR;
}

void fragment() {
	float t = time_sec;
	vec2 uv = UV;

	// 1) Localized high-altitude cloud breeze strictly on canopy velvet valance & crimson ribbons (B channel)
	float sway_m = texture(sky_mask_tex, uv).b;
	if (sway_m > 0.02) {
		float wave = (sin(t * OMEGA * 1.5 - uv.x * 32.0 + uv.y * 24.0) * 0.65
			+ sin(t * OMEGA * 2.5 - uv.x * 54.0 - uv.y * 34.0) * 0.35);
		uv.x += wave * 0.00145 * sway_m;
		uv.y += cos(t * OMEGA * 1.5 + uv.x * 28.0) * 0.00065 * sway_m;
	}

	vec4 tex = texture(TEXTURE, clamp(uv, vec2(0.001), vec2(0.999)));
	vec3 col = tex.rgb;

	// 2) Cohesive 3-mood architectural ambient grading (mirrors Corridor Rest Site & Combat mood palette)
	vec3 mw = mood_weights / max(mood_weights.x + mood_weights.y + mood_weights.z, 0.0001);
	vec3 day_col = col * vec3(1.06, 1.05, 1.04) + vec3(0.022, 0.022, 0.024);
	vec3 dusk_col = col * vec3(0.89, 0.86, 0.91);
	vec3 night_col = col * vec3(0.58, 0.65, 0.84);
	col = day_col * mw.x + dusk_col * mw.y + night_col * mw.z;

	// Subtle cool depth falloff along the very bottom foreground stone edge so heroes & UI pop cleanly
	float bot_shadow = smoothstep(0.84, 0.99, UV.y) * 0.16;
	col *= (1.0 - bot_shadow * (0.55 * mw.x + 0.90 * mw.y + 1.0 * mw.z));

	// 3) Antique-brass specular glint on the travel chest armillary sphere
	vec2 da = (UV - chest_armillary_uv) * vec2(2.133, 1.0);
	float arm_m = exp(-dot(da, da) * 1400.0);
	if (arm_m > 0.02) {
		float brass_l = smoothstep(0.24, 0.54, dot(tex.rgb, vec3(0.36, 0.44, 0.20)));
		float glint = pow(0.5 + 0.5 * sin(t * OMEGA * 2.0 + UV.x * 95.0 - UV.y * 55.0), 4.0);
		col += vec3(1.0, 0.86, 0.52) * arm_m * brass_l * glint * 0.14;
	}

	// 4) Live warm oil-flame micro-flicker on all 3 brass lanterns (stronger in Dusk & StarryNight!)
	float warmth = clamp((tex.r - tex.b) * 1.7, 0.0, 1.0);
	float lantern_gain = 0.58 * mw.x + 1.00 * mw.y + 1.32 * mw.z;

	vec2 d1 = (UV - pier_lantern_uv) * vec2(2.133, 1.0);
	vec2 d2 = (UV - canopy_left_lantern_uv) * vec2(2.133, 1.0);
	vec2 d3 = (UV - canopy_right_lantern_uv) * vec2(2.133, 1.0);

	float c1 = exp(-dot(d1, d1) * 2600.0);
	float h1 = exp(-dot(d1, d1) * 180.0);
	float c2 = exp(-dot(d2, d2) * 2400.0);
	float h2 = exp(-dot(d2, d2) * 170.0);
	float c3 = exp(-dot(d3, d3) * 2600.0);
	float h3 = exp(-dot(d3, d3) * 180.0);

	float fl1 = 0.28 + 0.08 * sin(t * OMEGA * 2.0 + 0.5) + 0.04 * sin(t * OMEGA * 4.0 + 1.8);
	float fl2 = 0.28 + 0.08 * sin(t * OMEGA * 2.0 + 2.1) + 0.04 * sin(t * OMEGA * 4.0 + 0.3);
	float fl3 = 0.28 + 0.08 * sin(t * OMEGA * 2.0 + 4.0) + 0.04 * sin(t * OMEGA * 4.0 + 2.7);

	vec3 lantern_glow = vec3(1.0, 0.72, 0.30) * (
		(c1 * 0.34 + h1 * 0.10) * fl1
		+ (c2 * 0.36 + h2 * 0.11) * fl2
		+ (c3 * 0.34 + h3 * 0.10) * fl3
	) * (0.42 + 0.58 * warmth) * lantern_gain;
	col += lantern_glow;

	// 5) Distant Shattered Sky-Observatory Dome warm beacon pulse (soft lantern inside ruined lancet arch)
	vec2 db = (UV - observatory_beacon_uv) * vec2(2.133, 1.0);
	float b_core = exp(-dot(db, db) * 2200.0);
	float b_halo = exp(-dot(db, db) * 240.0);
	float b_pulse = 0.75 + 0.25 * sin(t * OMEGA * 1.0 + 1.1);
	float b_gain = 0.22 * mw.x + 0.78 * mw.y + 1.20 * mw.z;
	col += vec3(1.0, 0.76, 0.36) * (b_core * 0.28 + b_halo * 0.07) * b_pulse * b_gain;

	COLOR = vec4(clamp(col, vec3(0.0), vec3(1.0)), tex.a) * v_modulate;
}
