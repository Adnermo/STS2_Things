shader_type canvas_item;
render_mode unshaded, blend_add;

// Vintage Coastal Train (老式列车) sunlit volumetric Tyndall light shafts streaming through carriage windows
// (or pouring across the wide-open ruined breach), modulated gently by passing trackside telegraph poles!

uniform sampler2D window_mask : hint_default_black, repeat_disable, filter_linear_mipmap;
uniform float time_sec = -1.0;
uniform float travel_offset = 0.0;
uniform float motion_direction = 1.0;
uniform float pole_spacing = 0.62;

uniform vec2 ray_vector = vec2(0.22, 0.56);
uniform float ray_intensity : hint_range(0.0, 1.2) = 0.40;
uniform float floor_reach_y : hint_range(0.60, 0.96) = 0.86;
uniform float front_veil_mode : hint_range(0.0, 1.0) = 0.0;
uniform float ruined_vista : hint_range(0.0, 1.0) = 0.0;
uniform float forest_theme : hint_range(0.0, 1.0) = 0.0;
uniform float emerald_forest_theme : hint_range(0.0, 1.0) = 0.0;
uniform sampler2D forest_canopy_tex : hint_default_black, repeat_enable, filter_linear_mipmap;
uniform sampler2D stone_arch_tex : hint_default_black, repeat_enable, filter_linear_mipmap;
uniform vec2 rect_uv_y_range = vec2(0.0, 1.0);

float ign(vec2 px) {
	return fract(52.9829189 * fract(dot(px, vec2(0.06711056, 0.00583715))));
}

void fragment() {
	vec2 uv = vec2(UV.x, mix(rect_uv_y_range.x, rect_uv_y_range.y, UV.y));
	if (uv.y < 0.02 || uv.y > floor_reach_y || ray_intensity < 0.002) {
		discard;
	}

	float inv_ry = 1.0 / max(ray_vector.y, 0.01);
	float dist_min = max(0.0, (uv.y - 0.46) * inv_ry);
	float dist_max = min(1.0, uv.y * inv_ry);
	float span = dist_max - dist_min;

	float win_c = textureLod(window_mask, uv, 0.0).r;
	float win_blur = textureLod(window_mask, uv, 3.6).r;
	if (span <= 0.001 && win_blur < 0.004) {
		discard;
	}

	float t = (time_sec >= 0.0 ? time_sec : TIME);
	float travel = travel_offset * motion_direction;

	// Fast-path for OpenDeck / ParallelForestTrain (1 smooth wide-mip canopy tap vs 18 loop taps!):
	// Eliminates streaky diagonal floor/air bars, periodic sine stripes & wasted full-screen mask loops.
	if (emerald_forest_theme > 0.5 && ruined_vista > 0.5) {
		float sun_d = length((uv - vec2(0.24, 0.085)) * vec2(1.45, 1.0));
		float radial_bloom = exp(-sun_d * 1.25) * 0.72 + 0.28;
		float proj_fx = (uv.x - uv.y * 0.36) * 0.88 + travel * 0.72;
		float trunk_a = textureLod(forest_canopy_tex, vec2(proj_fx, 0.48), 6.6).a;
		float canopy_breath = mix(0.76, 1.10, 1.0 - smoothstep(0.18, 0.84, trunk_a));

		float top_f = smoothstep(0.02, 0.14, uv.y);
		float bot_f = 1.0 - smoothstep(floor_reach_y - 0.36, floor_reach_y, uv.y);
		float edge_f = smoothstep(0.0, 0.04, uv.x) * (1.0 - smoothstep(0.96, 1.0, uv.x));
		float sky_protect_open = 1.0 - win_blur * 0.88;
		float hp_protect_open = mix(1.0, 1.0 - smoothstep(0.58, 0.76, uv.y) * 0.82, front_veil_mode);

		vec3 em_col = mix(vec3(0.98, 0.93, 0.64), vec3(0.74, 0.94, 0.66), 0.24);
		float veil_w = mix(0.19, 0.09, front_veil_mode) * hp_protect_open;
		vec3 open_rgb = em_col * radial_bloom * canopy_breath * top_f * bot_f * edge_f * ray_intensity * veil_w * sky_protect_open;
		COLOR = vec4(open_rgb, 1.0);
	} else {
		float shaft = 0.0;
		if (span > 0.001) {
			int steps = front_veil_mode > 0.5 ? 6 : 12;
			float inv_steps = 1.0 / float(steps);
			float jitter = ign(FRAGCOORD.xy) * inv_steps;
			float step_weight_scale = span * inv_steps;

			for (int i = 0; i < 12; i++) {
				if (i >= steps) {
					break;
				}
				float dist = dist_min + (float(i) * inv_steps + jitter) * span;
				vec2 suv = uv - ray_vector * dist;
				if (suv.x >= 0.0 && suv.x <= 1.0 && suv.y >= 0.0 && suv.y <= 0.46) {
					float lod = 3.2 + dist * 2.6;
					float m = textureLod(window_mask, clamp(suv, vec2(0.002), vec2(0.998)), lod).r;
					float sill_soft = 1.0 - smoothstep(0.32, 0.45, suv.y);
					float w = exp(-dist * 2.35) * (1.0 - dist * 0.42);
					shaft += m * sill_soft * w;
				}
			}
			shaft *= step_weight_scale / 0.295;
		}

		// Synced gentle passing telegraph-pole shadow cutting softly through the volumetric sunbeams
		float pole_mod = 1.0;
		if (pole_spacing > 0.08) {
			float proj_x = (uv.x - max(uv.y - 0.16, 0.0) * (ray_vector.x * inv_ry)) + travel * 0.85;
			float cell = fract(proj_x / pole_spacing);
			float dist_pole = abs(cell - 0.5) * pole_spacing;
			float shadow_cut = exp(-(dist_pole * dist_pole) / 0.0016);
			pole_mod = 1.0 - shadow_cut * mix(0.48, 0.34, forest_theme);
		}

		// Real-time passing snowy conifer & colossal stone-arch OR emerald forest trunk modulation!
		float forest_mod = 1.0;
		if (forest_theme > 0.01) {
			float proj_base_x = uv.x - max(uv.y - 0.14, 0.0) * (ray_vector.x * inv_ry);
			float proj_fx = proj_base_x * 0.63 + travel * 0.379;
			float tree_a = textureLod(forest_canopy_tex, vec2(proj_fx, 0.42), 5.2).a;
			float proj_ax = proj_base_x * 0.38 + travel * 0.271;
			float arch_a = textureLod(stone_arch_tex, vec2(proj_ax, 0.42), 5.2).a;
			float occ = clamp(max(tree_a * 0.72, arch_a * 0.92), 0.0, 1.0);
			float gap_open = 1.0 - smoothstep(0.10, 0.78, occ);
			forest_mod = mix(1.0, mix(0.42, 1.28, gap_open), forest_theme);
		}
		if (emerald_forest_theme > 0.01) {
			float proj_base_x = uv.x - max(uv.y - 0.14, 0.0) * (ray_vector.x * inv_ry);
			float proj_fx = proj_base_x * 0.88 + travel * 0.72;
			float trunk_a = textureLod(forest_canopy_tex, vec2(proj_fx, 0.42), 5.4).a;
			float gap_open = 1.0 - smoothstep(0.14, 0.84, trunk_a);
			forest_mod = mix(forest_mod, mix(0.72, 1.14, gap_open), emerald_forest_theme);
		}

		float air_wisp = 0.88 + 0.12 * sin(uv.x * TAU * 3.0 + travel * 1.4 - uv.y * 4.5 + t * 0.35);

		float top_fade = smoothstep(0.02, 0.12, uv.y);
		float bot_fade = 1.0 - smoothstep(floor_reach_y - 0.34, floor_reach_y, uv.y);
		float edge_fade = smoothstep(0.0, 0.03, uv.x) * (1.0 - smoothstep(0.97, 1.0, uv.x));

		// Warm coastal sunlit golden-cream (Bay) vs molten Spire twilight amber-rose (Snow) vs sunlit cathedral emerald-gold (Parallel Forest)
		vec3 sea_beam = mix(vec3(1.00, 0.94, 0.78), vec3(0.88, 0.96, 1.00), 0.18 + 0.18 * ruined_vista);
		vec3 winter_beam = mix(vec3(1.00, 0.78, 0.46), vec3(1.00, 0.72, 0.62), 0.16 + 0.20 * ruined_vista);
		vec3 emerald_beam = mix(vec3(0.98, 0.93, 0.62), vec3(0.72, 0.94, 0.64), 0.20 + 0.16 * ruined_vista);
		vec3 beam_col = mix(mix(sea_beam, winter_beam, forest_theme), emerald_beam, emerald_forest_theme);

		// Protect outdoor backdrop & parallel train behind windows from additive washout!
		float any_forest = clamp(max(forest_theme, emerald_forest_theme), 0.0, 1.0);
		float sky_protect = 1.0 - win_c * mix(0.92, mix(0.84, 0.94, emerald_forest_theme), any_forest);

		float beam_raw = shaft * mix(1.15, 1.28, any_forest);
		float beam_core = beam_raw / (beam_raw + 0.62);
		// Soft sill-bloom ONLY along the immediate window border, ZERO grey washout on wall piers!
		float bloom = win_blur * (1.0 - win_c) * mix(0.055, 0.032, ruined_vista);
		float energy = (beam_core * air_wisp + bloom) * pole_mod * forest_mod * top_fade * bot_fade * edge_fade;

		float hp_protect = mix(1.0, 1.0 - smoothstep(0.62, 0.78, uv.y) * 0.76, front_veil_mode);
		float ruined_calm = mix(1.0, 0.52, ruined_vista);
		float veil_scale = mix(0.46, 0.17, front_veil_mode) * hp_protect * ruined_calm;

		vec3 out_rgb = beam_col * energy * ray_intensity * veil_scale * sky_protect;
		COLOR = vec4(out_rgb, 1.0);
	}
}
