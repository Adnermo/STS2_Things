shader_type canvas_item;
render_mode unshaded;

// Vintage Coastal Train (老式列车) interior daylight grading, dreamy soft sunlit floor window-pools,
// synced passing telegraph-pole shadow sweep across the carpet, subtle ocean-blue embrasure bounce,
// and warm flickering antique brass wall-sconce lamp halos!

uniform sampler2D window_mask : hint_default_black, repeat_disable, filter_linear_mipmap;
uniform float time_sec = -1.0;
uniform float travel_offset = 0.0;
uniform float motion_direction = 1.0;
uniform float pole_spacing = 0.62;
uniform float horizon_y : hint_range(0.35, 0.60) = 0.472;
uniform float floor_light_slope_x : hint_range(-0.6, 0.6) = 0.22;
uniform float floor_light_strength : hint_range(0.0, 0.8) = 0.22;
uniform float ruined_vista : hint_range(0.0, 1.0) = 0.0;

uniform float sconce_y : hint_range(0.15, 0.55) = 0.200;
uniform float sconce_glow_strength : hint_range(0.0, 0.9) = 0.40;
uniform vec4 sconce_xs_a = vec4(0.166, 0.333, 0.500, 0.666);
uniform vec4 sconce_xs_b = vec4(0.833, -1.0, -1.0, -1.0);

// Optional Snowy Conifer Forest & Natural Stone Arch theme (0.0 = Coastal Bay Train, 1.0 = Snow Forest + Arches)
uniform float forest_theme : hint_range(0.0, 1.0) = 0.0;
// Optional Cathedral Emerald Forest & Parallel Train theme (0.0 = off, 1.0 = Emerald Forest + Parallel Train)
uniform float emerald_forest_theme : hint_range(0.0, 1.0) = 0.0;
uniform float parallel_train_glow : hint_range(0.0, 1.0) = 0.0;
uniform sampler2D forest_canopy_tex : hint_default_black, repeat_enable, filter_linear_mipmap;
uniform sampler2D stone_arch_tex : hint_default_black, repeat_enable, filter_linear_mipmap;
uniform vec2 plate_uv_y_range = vec2(0.0, 1.0);

float lantern_halo(vec2 uv, float sx, float sy) {
	if (sx < -0.2) {
		return 0.0;
	}
	vec2 d = (uv - vec2(sx, sy)) * vec2(3.1, 1.1);
	float r2 = dot(d, d);
	if (r2 > 0.55) {
		return 0.0;
	}
	float r = sqrt(r2);
	return exp(-r * 13.5) * 0.72 + exp(-r * 5.2) * 0.28;
}

// Smooth 9-tap soft painterly blur over window_mask so floor light pools NEVER have sharp stencil edges
// (even under mipmap-limited drivers) and naturally soften as sunlight travels deeper across the carpet!
float sample_soft_window_pool(vec2 center_uv, float radius_x, float radius_y, float lod) {
	float acc = 0.0;
	acc += textureLod(window_mask, clamp(center_uv, vec2(0.002), vec2(0.998)), lod).r * 0.22;
	acc += textureLod(window_mask, clamp(center_uv + vec2(-radius_x, 0.0), vec2(0.002), vec2(0.998)), lod).r * 0.13;
	acc += textureLod(window_mask, clamp(center_uv + vec2( radius_x, 0.0), vec2(0.002), vec2(0.998)), lod).r * 0.13;
	acc += textureLod(window_mask, clamp(center_uv + vec2(0.0, -radius_y), vec2(0.002), vec2(0.998)), lod).r * 0.12;
	acc += textureLod(window_mask, clamp(center_uv + vec2(0.0,  radius_y), vec2(0.002), vec2(0.998)), lod).r * 0.12;
	acc += textureLod(window_mask, clamp(center_uv + vec2(-radius_x * 0.82, -radius_y * 0.82), vec2(0.002), vec2(0.998)), lod).r * 0.07;
	acc += textureLod(window_mask, clamp(center_uv + vec2( radius_x * 0.82, -radius_y * 0.82), vec2(0.002), vec2(0.998)), lod).r * 0.07;
	acc += textureLod(window_mask, clamp(center_uv + vec2(-radius_x * 0.82,  radius_y * 0.82), vec2(0.002), vec2(0.998)), lod).r * 0.07;
	acc += textureLod(window_mask, clamp(center_uv + vec2( radius_x * 0.82,  radius_y * 0.82), vec2(0.002), vec2(0.998)), lod).r * 0.07;
	return acc;
}

void fragment() {
	vec4 tex = texture(TEXTURE, UV);
	if (tex.a < 0.004) {
		discard;
	}

	vec2 room_uv = vec2(UV.x, mix(plate_uv_y_range.x, plate_uv_y_range.y, UV.y));
	float t = (time_sec >= 0.0 ? time_sec : TIME);
	float travel = travel_offset * motion_direction;
	float is_floor = smoothstep(horizon_y - 0.020, horizon_y + 0.045, room_uv.y);
	float floor_depth = clamp((room_uv.y - horizon_y) / max(1.0 - horizon_y, 0.01), 0.0, 1.0);
	float ui_bottom_calm = 1.0 - smoothstep(0.84, 0.98, room_uv.y) * 0.26;

	vec3 base = tex.rgb;
	float luma = dot(base, vec3(0.299, 0.587, 0.114));

	// Preserve rich deep vintage mahogany & burgundy-slate velvet warmth (ZERO washed-out grey shadow lift!)
	vec3 shadow_grade = mix(vec3(0.76, 0.72, 0.78), vec3(0.84, 0.86, 0.94), ruined_vista);
	vec3 lit_grade    = mix(vec3(1.06, 0.99, 0.92), vec3(1.12, 1.08, 1.02), ruined_vista);
	vec3 graded = base * mix(shadow_grade, lit_grade, smoothstep(0.10, 0.46, luma));
	// Gentle warm interior depth on upper mahogany walls so bright blue ocean pops dramatically!
	graded *= mix(vec3(0.92, 0.88, 0.86), vec3(1.0, 1.0, 1.0), is_floor * 0.55 + ruined_vista * 0.45);

	// Rhythmic gentle passing telegraph-pole shadow sweeping softly across sunlit window pools!
	float pole_sweep = 1.0;
	if (pole_spacing > 0.08) {
		float proj_pole_x = (room_uv.x - floor_depth * floor_light_slope_x) + travel * 0.85;
		float cell = fract(proj_pole_x / pole_spacing);
		float dist_pole = abs(cell - 0.5) * pole_spacing;
		float soft_shadow = exp(-(dist_pole * dist_pole) / 0.0022);
		pole_sweep = 1.0 - soft_shadow * mix(0.38, 0.28, forest_theme);
	}

	// Real-time passing snowy conifer / colossal stone-arch OR emerald cathedral trunk shadow sweep!
	float forest_dapple = 1.0;
	if (forest_theme > 0.01) {
		float proj_base_x = room_uv.x - floor_depth * floor_light_slope_x;
		float proj_tree_x = proj_base_x * 0.63 + travel * 0.379;
		float canopy_a = textureLod(forest_canopy_tex, vec2(proj_tree_x, 0.42), 5.2).a;
		float proj_arch_x = proj_base_x * 0.38 + travel * 0.271;
		float arch_a = textureLod(stone_arch_tex, vec2(proj_arch_x, 0.42), 5.2).a;
		float occ = clamp(max(canopy_a * 0.74, arch_a * 0.92), 0.0, 1.0);
		float canopy_open = 1.0 - smoothstep(0.10, 0.80, occ);
		forest_dapple = mix(1.0, mix(0.46, 1.24, canopy_open), forest_theme);
	}
	if (emerald_forest_theme > 0.01) {
		float proj_base_x = room_uv.x - floor_depth * floor_light_slope_x;
		float proj_trunk_x = proj_base_x * 0.88 + travel * 0.72;
		float lod_em = mix(5.8, 6.8, ruined_vista);
		float trunk_a = textureLod(forest_canopy_tex, vec2(proj_trunk_x, 0.46), lod_em).a;
		float canopy_open = 1.0 - smoothstep(0.16, 0.86, trunk_a);
		float em_dapple = mix(mix(0.72, 0.90, ruined_vista), mix(1.14, 1.08, ruined_vista), canopy_open);
		forest_dapple = mix(forest_dapple, em_dapple, emerald_forest_theme);
		// On OpenDeck parallel-train stop, the adjacent massive steel train shields telegraph poles from slicing hard stripes onto our carpet!
		pole_sweep = mix(pole_sweep, mix(0.94, 1.0, pole_sweep), emerald_forest_theme * ruined_vista);
	}

	// --- Soft, painterly sunlit window pools projected onto the flat carriage carpet ---
	if (is_floor > 0.001 && floor_light_strength > 0.001 && floor_depth < 0.92) {
		float m_soft;
		if (emerald_forest_theme > 0.5 && ruined_vista > 0.5) {
			// OpenDeck has no window mullions (100% open above rail): skip 9-tap mask blur for velvety sun-kissed deck glow + faster GPU!
			float sun_dx = (room_uv.x - 0.34) / 0.48;
			float sun_spread = 0.72 + 0.34 * exp(-(sun_dx * sun_dx));
			m_soft = clamp(sun_spread, 0.0, 1.0);
		} else {
			float proj_y = clamp(horizon_y - 0.085 - floor_depth * 0.28, 0.04, horizon_y - 0.02);
			float proj_x = clamp(room_uv.x - floor_depth * floor_light_slope_x, 0.002, 0.998);
			float blur_rx = mix(0.024, 0.056, floor_depth);
			float blur_ry = mix(0.032, 0.072, floor_depth);
			m_soft = sample_soft_window_pool(vec2(proj_x, proj_y), blur_rx, blur_ry, 4.4 + floor_depth * 1.4);
			// Soften contrast curve so pools bloom organically instead of drawing hard geometric stripes
			m_soft = smoothstep(0.04, 0.92, m_soft);
		}

		// Soft dancing coastal water-reflection shimmer (Bay) vs calm forest sunlight glow (Snow / Emerald Forest)
		float any_forest = clamp(max(forest_theme, emerald_forest_theme), 0.0, 1.0);
		float sea_shimmer = mix(
			0.92 + 0.08 * sin((room_uv.x * 16.0 + travel * 3.8) + sin(room_uv.y * 12.0 - t * 1.6)),
			0.96 + 0.04 * sin(room_uv.x * 9.0 + travel * 1.6 - t * 0.6),
			any_forest
		);
		float pool_fade = is_floor * smoothstep(0.02, 0.26, floor_depth) * (1.0 - smoothstep(0.54, 0.88, floor_depth));
		float floor_grain = 0.72 + 0.58 * luma;

		vec3 sea_pool = mix(vec3(1.00, 0.94, 0.80), vec3(0.84, 0.94, 1.00), 0.24 + 0.14 * ruined_vista);
		vec3 winter_pool = mix(vec3(1.00, 0.78, 0.52), vec3(0.96, 0.68, 0.76), 0.22 + 0.18 * ruined_vista);
		vec3 emerald_pool = mix(vec3(0.98, 0.93, 0.64), vec3(0.70, 0.92, 0.66), 0.22 + 0.16 * ruined_vista);
		emerald_pool = mix(emerald_pool, vec3(1.00, 0.80, 0.46), parallel_train_glow * 0.28);
		vec3 pool_col = mix(mix(sea_pool, winter_pool, forest_theme), emerald_pool, emerald_forest_theme);
		float ruined_calm = mix(0.72, 0.44, ruined_vista);
		graded += pool_col * m_soft * pool_fade * floor_light_strength * ruined_calm * pole_sweep * forest_dapple * sea_shimmer * floor_grain;
	}

	// --- Subtle sunlit coastal azure / Spire twilight rose-amethyst / emerald-gold rim-bounce hugging wooden window frames ---
	if (room_uv.y < horizon_y + 0.04) {
		float embrasure = sample_soft_window_pool(room_uv, 0.010, 0.016, 3.0);
		if (embrasure > 0.01) {
			float any_forest = clamp(max(forest_theme, emerald_forest_theme), 0.0, 1.0);
			float sea_bounce_shimmer = mix(
				0.92 + 0.08 * sin(t * 2.1 + room_uv.x * 16.0 + travel * 3.0),
				0.96 + 0.04 * sin(t * 0.9 + room_uv.x * 10.0 + travel * 1.5),
				any_forest
			);
			vec3 em_rim = mix(vec3(0.56, 0.86, 0.58), vec3(0.98, 0.78, 0.44), parallel_train_glow * 0.40);
			vec3 rim_tint = mix(mix(vec3(0.42, 0.76, 0.98), vec3(0.92, 0.62, 0.78), forest_theme), em_rim, emerald_forest_theme);
			vec3 ocean_rim = rim_tint * embrasure * 0.16 * (1.0 - is_floor * 0.85) * (0.45 + 0.65 * luma) * pole_sweep * forest_dapple * sea_bounce_shimmer;
			graded += ocean_rim;
		}
	}

	// --- Warm gently flickering antique brass carriage wall lamps ---
	if (sconce_glow_strength > 0.001 && abs(room_uv.y - sconce_y) < 0.28) {
		float flicker = 0.93 + 0.07 * sin(t * 2.4 + room_uv.x * TAU * 1.5) * (0.72 + 0.28 * sin(t * 5.3 + room_uv.x * 7.0));
		float s_acc = 0.0;
		s_acc += lantern_halo(room_uv, sconce_xs_a.x, sconce_y);
		s_acc += lantern_halo(room_uv, sconce_xs_a.y, sconce_y);
		s_acc += lantern_halo(room_uv, sconce_xs_a.z, sconce_y);
		s_acc += lantern_halo(room_uv, sconce_xs_a.w, sconce_y);
		s_acc += lantern_halo(room_uv, sconce_xs_b.x, sconce_y);
		s_acc += lantern_halo(room_uv, sconce_xs_b.y, sconce_y);
		if (s_acc > 0.001) {
			float wall_weight = 1.0 - is_floor * 0.85;
			vec3 lamp_col = vec3(1.00, 0.70, 0.30);
			vec3 wood_shoulder = max(vec3(1.0) - graded * 0.52, vec3(0.18));
			graded += lamp_col * wood_shoulder * s_acc * sconce_glow_strength * flicker * wall_weight;
		}
	}

	graded *= ui_bottom_calm;
	COLOR = vec4(clamp(graded, vec3(0.0), vec3(1.0)), tex.a);
}
