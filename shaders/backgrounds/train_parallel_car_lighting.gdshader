shader_type canvas_item;
render_mode unshaded;

// Real-time exterior lighting, 3-state physical feedback, and destructible armed-carriage
// scorch / hit-flash / target-highlight / scrapped-wreck shader for each carriage & rooftop
// automatic machine-gun turret of the Articulated Parallel Vintage Express Train.
//
// Driven live per frame by NJourneyTrainBackground:
//   - Samples the scrolling near cathedral tree-trunk canopy (`forest_canopy_tex`) at exact room-aligned UV
//     so real-time dappled emerald-gold sunbeams and tall trunk shadows sweep seamlessly across the parallel train!
//   - Enhances warm illuminated arched carriage windows with cozy flickering golden interior lantern radiance
//     (extinguished cleanly as `wrecked_progress` transitions a destroyed car into a charred smoking wreck!)
//   - `accel_factor` (Accelerating): boosts warm amber firebox glow on the locomotive boiler & crisp leading-edge highlights
//   - `brake_factor` (Decelerating): ignites intense flickering molten orange-crimson friction glow along the lower bogies!
//   - `damage_ratio` / `wrecked_progress`: progressive battle soot, blasted charred steel & glowing ember blast scars
//   - `target_highlight` / `hit_flash`: crisp single-target Attack aim rim-lift and impact flash!

uniform float time_sec = -1.0;
uniform float travel_offset = 0.0;
uniform float motion_direction = 1.0;
uniform float car_room_u_min = 0.30;
uniform float car_room_u_width = 0.37;
uniform float car_seed = 0.0;

uniform float accel_factor : hint_range(0.0, 1.0) = 0.0;
uniform float brake_factor : hint_range(0.0, 1.0) = 0.0;
uniform float is_locomotive : hint_range(0.0, 1.0) = 0.0;
uniform float is_caboose : hint_range(0.0, 1.0) = 0.0;

uniform float hit_flash : hint_range(0.0, 1.0) = 0.0;
uniform float target_highlight : hint_range(0.0, 1.0) = 0.0;
uniform float damage_ratio : hint_range(0.0, 1.0) = 0.0;
uniform float wrecked_progress : hint_range(0.0, 1.0) = 0.0;

uniform sampler2D forest_canopy_tex : hint_default_black, repeat_enable, filter_linear_mipmap;

float hash21(vec2 p) {
	p = fract(p * vec2(127.1, 311.7));
	p += dot(p, p + 34.53);
	return fract(p.x * p.y);
}

float vnoise(vec2 p) {
	vec2 i = floor(p);
	vec2 f = fract(p);
	vec2 u = f * f * (3.0 - 2.0 * f);
	float a = hash21(i);
	float b = hash21(i + vec2(1.0, 0.0));
	float c = hash21(i + vec2(0.0, 1.0));
	float d = hash21(i + vec2(1.0, 1.0));
	return mix(mix(a, b, u.x), mix(c, d, u.x), u.y);
}

void fragment() {
	vec4 tex = texture(TEXTURE, UV);
	if (tex.a < 0.008) {
		discard;
	}

	float t = (time_sec >= 0.0 ? time_sec : TIME);
	float travel = travel_offset * motion_direction;
	vec3 col = tex.rgb;
	float luma = dot(col, vec3(0.299, 0.587, 0.114));
	float alive_mix = 1.0 - wrecked_progress;

	// 1) Broad silky diagonal cathedral forest sunlight gliding smoothly across the container hull
	float room_u = car_room_u_min + UV.x * car_room_u_width;
	float canopy_u = (room_u - UV.y * 0.24) * 0.88 + travel * 0.72;
	float trunk_a = textureLod(forest_canopy_tex, vec2(canopy_u, 0.46), 6.2).a;
	float sun_open = 1.0 - smoothstep(0.16, 0.86, trunk_a);
	float roof_catch = 1.0 - smoothstep(0.08, 0.54, UV.y);

	// Rich readable industrial steel & mahogany tones with gentle warm emerald-gold forest sunlight catch
	vec3 hull_shade = mix(vec3(0.92, 0.95, 0.94), vec3(1.09, 1.07, 0.98), sun_open);
	col *= hull_shade;
	col += vec3(0.16, 0.17, 0.09) * sun_open * roof_catch * (0.28 + 0.52 * luma) * (0.45 + 0.55 * alive_mix);

	// Subtle interior bay readability lift
	float in_bay = smoothstep(0.18, 0.28, UV.x) * (1.0 - smoothstep(0.72, 0.82, UV.x))
		* smoothstep(0.18, 0.28, UV.y) * (1.0 - smoothstep(0.72, 0.80, UV.y));
	col += vec3(0.032, 0.026, 0.018) * in_bay * (1.0 - is_locomotive) * alive_mix;

	// 2) Warm flickering golden lantern light glowing inside arched carriage windows & caboose lanterns
	// Extinguished cleanly when the carriage turns into a bombed-out scrapped wreck!
	if (alive_mix > 0.01) {
		float is_warm_window = smoothstep(0.42, 0.74, luma)
			* smoothstep(0.04, 0.18, col.r - col.b)
			* smoothstep(0.02, 0.14, col.g - col.b)
			* smoothstep(0.18, 0.30, UV.y)
			* (1.0 - smoothstep(0.68, 0.80, UV.y));
		if (is_warm_window > 0.01) {
			float flicker = 0.92 + 0.08 * sin(t * 2.8 + car_seed * 4.1 + UV.x * 9.0) * (0.7 + 0.3 * sin(t * 6.1 + car_seed));
			col += vec3(0.24, 0.15, 0.04) * is_warm_window * flicker * (0.65 + 0.35 * (1.0 - sun_open)) * alive_mix;
		}

		// Subtle ruby-amber rear tail-lantern pulse on the Observation Caboose's left open balcony
		if (is_caboose > 0.5 && UV.x < 0.24) {
			float is_ruby = smoothstep(0.18, 0.42, col.r - max(col.g, col.b)) * smoothstep(0.24, 0.65, UV.y);
			float tail_pulse = 0.82 + 0.18 * sin(t * 3.4 + 1.2);
			col += vec3(0.55, 0.14, 0.06) * is_ruby * tail_pulse * alive_mix;
		}
	}

	// 3) ACCELERATING STATE: stoked locomotive furnace radiance + bright leading-edge wind catch
	if (accel_factor > 0.01 && alive_mix > 0.01) {
		float furnace_pulse = 0.84 + 0.16 * sin(t * 11.5 + car_seed * 3.0);
		if (is_locomotive > 0.5) {
			float firebox_zone = smoothstep(0.14, 0.28, UV.x) * (1.0 - smoothstep(0.52, 0.68, UV.x))
				* smoothstep(0.50, 0.66, UV.y) * (1.0 - smoothstep(0.84, 0.94, UV.y));
			float headlamp_zone = smoothstep(0.82, 0.96, UV.x) * smoothstep(0.26, 0.54, UV.y) * (1.0 - smoothstep(0.58, 0.72, UV.y));
			col += vec3(0.72, 0.32, 0.06) * firebox_zone * accel_factor * furnace_pulse * 0.70 * alive_mix;
			col += vec3(0.95, 0.84, 0.46) * headlamp_zone * accel_factor * 0.42 * alive_mix;
		}
		float lead_rim = smoothstep(0.55, 0.98, UV.x) * roof_catch;
		col += vec3(0.12, 0.10, 0.04) * lead_rim * accel_factor * alive_mix;
	}

	// 4) DECELERATING STATE: molten orange-crimson friction glow radiating from cast-iron brake shoes
	if (brake_factor > 0.01) {
		float lower_bogie = smoothstep(0.66, 0.80, UV.y) * (1.0 - smoothstep(0.92, 0.99, UV.y));
		float bogie_ld = (UV.x - 0.22) / 0.13;
		float bogie_l = exp(-(bogie_ld * bogie_ld));
		float bogie_rd = (UV.x - 0.78) / 0.13;
		float bogie_r = exp(-(bogie_rd * bogie_rd));
		float bogie_zone = clamp(bogie_l + bogie_r, 0.0, 1.0) * lower_bogie;
		float spark_flicker = 0.72 + 0.28 * sin(t * 24.0 + UV.x * 35.0 + car_seed * 7.3)
			* (0.65 + 0.35 * sin(t * 41.0 + car_seed * 2.9));
		vec3 brake_glow = mix(vec3(1.00, 0.28, 0.06), vec3(1.00, 0.68, 0.22), spark_flicker * 0.55);
		col += brake_glow * bogie_zone * brake_factor * (0.76 + 0.32 * spark_flicker);
	}

	// 5) PROGRESSIVE BATTLE DAMAGE & SCRAPPED/WRECKED CARRIAGE TRANSFORMATION
	// Keeps riveted steel panels, door frames, and wood trim clearly readable as a charred bombed-out wreck
	// with localized scorch radiating from the blown-off roof turret & subtle pinpoint smoldering embers!
	float wear = clamp(max(damage_ratio * 0.40, wrecked_progress), 0.0, 1.0);
	if (wear > 0.01) {
		float n1 = vnoise(UV * vec2(10.0, 6.5) + vec2(car_seed * 2.3, car_seed * 1.1));
		float n2 = vnoise(UV * vec2(26.0, 18.0) + vec2(car_seed * 5.7, 4.2));
		float n3 = vnoise(UV * vec2(58.0, 38.0) + vec2(car_seed * 9.1, 7.4));
		float soot_field = n1 * 0.58 + n2 * 0.42;

		// Primary blast crater scorch concentrated under the rooftop turret pedestal + secondary hull dent scar
		float blast_top = exp(-dot((UV - vec2(0.50, 0.16)) * vec2(3.1, 4.4), (UV - vec2(0.50, 0.16)) * vec2(3.1, 4.4)));
		float blast_mid = exp(-dot((UV - vec2(0.36 + fract(car_seed) * 0.28, 0.46)) * vec2(4.4, 5.2), (UV - vec2(0.36 + fract(car_seed) * 0.28, 0.46)) * vec2(4.4, 5.2)));
		float blast_mask = clamp((blast_top * 0.95 + blast_mid * 0.58) * (0.55 + 0.65 * soot_field), 0.0, 1.0);

		// Desaturate and weather steel & woodwork into cool ash-charred scrap metal (preserving panel contrast!)
		float cur_luma = dot(col, vec3(0.299, 0.587, 0.114));
		vec3 ash_hull = vec3(cur_luma * 0.66, cur_luma * 0.64, cur_luma * 0.63);
		vec3 charred = mix(col, ash_hull, wrecked_progress * 0.72 + damage_ratio * 0.16);
		float soot_dark = clamp(wrecked_progress * (0.20 + 0.44 * blast_mask) + damage_ratio * 0.18 * blast_mask, 0.0, 0.62);
		col = mix(charred, vec3(0.06, 0.065, 0.07), soot_dark);

		// Subtle crisp rust-soot streaking down from roof blast edge
		float roof_scorch = (1.0 - smoothstep(0.10, 0.34, UV.y)) * smoothstep(0.28, 0.76, soot_field) * wrecked_progress;
		col = mix(col, vec3(0.09, 0.08, 0.075), roof_scorch * 0.34);

		// Fine pinpoint glowing ember cracks strictly inside the roof turret blast crater (ZERO big blurry blobs!)
		if (wrecked_progress > 0.05) {
			float crater_zone = smoothstep(0.38, 0.82, blast_top);
			float fine_sparks = smoothstep(0.76, 0.93, n3) * smoothstep(0.45, 0.80, n2) * crater_zone;
			float rim_glow = smoothstep(0.62, 0.95, blast_top) * smoothstep(0.55, 0.88, n2) * 0.24;
			float ember_pulse = 0.72 + 0.28 * sin(t * 5.2 + car_seed * 6.0 + UV.x * 22.0);
			vec3 ember_col = mix(vec3(0.95, 0.28, 0.05), vec3(1.00, 0.70, 0.20), ember_pulse * 0.65);
			col += ember_col * (fine_sparks * 1.15 + rim_glow) * wrecked_progress;
		}
	}

	// 6) Ultra-crisp near-field 2.5% forest air tint so the adjacent parallel train reads ~2 meters across our rail
	vec3 forest_air = mix(vec3(0.18, 0.36, 0.32), vec3(0.64, 0.76, 0.52), sun_open * 0.55);
	col = mix(col, forest_air, 0.025);

	// 7) Single-target Attack aiming highlight & hit-flash feedback
	if (target_highlight > 0.005) {
		col *= 1.0 + target_highlight * 0.16;
		col += vec3(0.08, 0.14, 0.22) * target_highlight * (0.55 + 0.45 * roof_catch);
	}
	if (hit_flash > 0.005) {
		col = mix(col, vec3(1.16, 1.06, 0.88), hit_flash * 0.74);
	}

	COLOR = vec4(clamp(col, vec3(0.0), vec3(1.22)), tex.a);
}
