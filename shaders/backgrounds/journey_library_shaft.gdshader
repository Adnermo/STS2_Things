shader_type canvas_item;
render_mode unshaded;

// Separated Horizontal Counter-Rotating Cylindrical Wooden Library!
// Mathematically reverse-engineered from journey_library_dais.png's painted side bookcases & curved wooden
// balustrade (true eye-level horizon_uv_y = 0.23, normal architectural lens camera_focal = 1.12, camZ = 0.52):
//   - PURE HORIZONTAL CIRCULAR RINGS (ZERO spiral tilt!):
//     * Below eye-level (y > 0.23): lower tiers curve concentrically ∩ in harmony with the foreground balustrade.
//     * At eye-level (y ~ 0.23): middle tier runs dead horizontal, matching the mid shelf of both side bookcases.
//     * Above eye-level (y < 0.23): upper tiers curve gently ∪ into warm zenith haze (ZERO fisheye, 90-deg verticals!).
//   - PHYSICALLY SEPARATED INDEPENDENT FLOORS:
//     * Each story (floor_idx) is separated by a crisp shadowed recessed track gap + subtle antique-brass runner rail.
//     * Uses hardware textureGrad() with smooth continuous derivatives so floor boundaries have ZERO mipmap seam blur!
//     * Each floor hashes (floor_idx, rotation_seed) into an independent random direction (Clockwise vs Counter-Clockwise),
//       subtle speed factor (0.5x or 1.0x), and staggered initial phase so sconces & ladders glide in contrasting directions!

uniform sampler2D shaft_ring_tex : hint_default_black, repeat_enable, filter_linear_mipmap;

uniform float time_sec = -1.0;
uniform float ascent_offset = 0.0;

// Exact matched architectural cylinder camera parameters (reverse-engineered from journey_library_dais.png!)
uniform float camera_offset_z : hint_range(0.25, 0.88) = 0.52;
uniform float camera_focal : hint_range(0.55, 1.50) = 1.12;
uniform float horizon_uv_y : hint_range(-0.10, 0.45) = 0.23;
uniform float horiz_repeats : hint_range(1.0, 6.0) = 4.0;
uniform float story_density : hint_range(2.50, 8.00) = 5.55;
uniform float story_phase_y : hint_range(-1.0, 1.0) = 0.15;
uniform float tier_gap_frac : hint_range(0.02, 0.18) = 0.095;
uniform float rotation_seed = 10.0;
uniform float zenith_haze_strength : hint_range(0.10, 0.90) = 0.56;
uniform vec4 uv_rect = vec4(0.0, 0.0, 1.0, 1.0);

varying vec2 v_shaft_uv;
varying vec4 v_cam; // (b, c, dz2, t)
varying vec4 v_inv; // (inv_one_minus_gap, inv_gap, v_deriv_scale, 0.0)

void vertex() {
	v_shaft_uv = uv_rect.xy + UV * uv_rect.zw;
	v_cam = vec4(
		-2.0 * camera_offset_z * camera_focal,
		camera_offset_z * camera_offset_z - 1.0,
		camera_focal * camera_focal,
		time_sec >= 0.0 ? time_sec : TIME
	);
	v_inv = vec4(
		1.0 / max(1.0 - tier_gap_frac, 0.05),
		1.0 / max(tier_gap_frac, 0.001),
		-1.0 / (3.0 * max(1.0 - tier_gap_frac, 0.2)),
		0.0
	);
}

// Precision-safe deterministic hash (consistent across all GPU/GLSL backends)
float hash11(float p) {
	p = fract(p * 0.1031);
	p *= p + 33.33;
	p *= p + p;
	return fract(p);
}

void fragment() {
	// Continuous architectural derivatives MUST run across live 2x2 quads before early-culling occluded pixels!
	vec2 suv = v_shaft_uv;
	bool skip_pixel = (suv.y > 0.52 || suv.x < 0.15 || suv.x > 0.85);

	float t = v_cam.w;

	// Unified normal-lens architectural camera ray matched to journey_library_dais.png
	const float ASPECT = 2048.0 / 960.0;
	float dx = (suv.x - 0.5) * ASPECT;
	float dy = horizon_uv_y - suv.y;
	float dz = camera_focal;

	// Analytic 3D ray-cylinder intersection with X^2 + Z^2 = 1.0 from O = (0, 0, -camera_offset_z)
	float a = max(dx * dx + v_cam.z, 0.0001);
	float b = v_cam.x;
	float disc = max(b * b - 4.0 * a * v_cam.y, 0.0);
	float t_hit = (-b + sqrt(disc)) / (2.0 * a);

	float px = t_hit * dx;
	float py = t_hit * dy;
	float pz = -camera_offset_z + t_hit * dz;

	// Exact cylindrical azimuth angle theta in (-pi, +pi): Left < 0, Center = 0, Right > 0
	float theta = (px * px + pz * pz > 1e-8) ? atan(px, pz) : 0.0;
	float theta_turns = theta / TAU;

	// Pure horizontal story coordinate (NO spiral slope!) separated cleanly per floor_idx
	float h_story = py * story_density + story_phase_y;
	float floor_idx = floor(h_story);
	float story_frac = h_story - floor_idx;

	// Continuous smooth derivatives BEFORE per-floor horizontal discontinuity -> zero mipmap seam jump!
	float u_base = theta_turns * horiz_repeats;
	float v_deriv = h_story * v_inv.z;
	vec2 ddx = dFdx(vec2(u_base, v_deriv));
	vec2 ddy = dFdy(vec2(u_base, v_deriv));

	if (skip_pixel) {
		discard;
	}

	// Per-floor independent randomized direction (CW vs CCW), subtle speed, and staggered phase
	float r_dir = hash11(floor_idx * 17.3 + rotation_seed * 3.7);
	float r_spd = hash11(floor_idx * 41.9 + rotation_seed * 11.3 + 5.1);
	float r_phs = hash11(floor_idx * 73.1 + rotation_seed * 23.9 + 9.7);
	float floor_dir = (r_dir < 0.5) ? -1.0 : 1.0; // +1 = Clockwise (L->R), -1 = Counter-Clockwise (R->L)
	float floor_spd = (r_spd < 0.48) ? 0.5 : 1.0;

	float u_floor = u_base - floor_dir * floor_spd * ascent_offset + r_phs;

	// Map solid story band [tier_gap_frac .. 1.0] cleanly onto its 1/3 slice of shaft_ring_tex
	float local_v = clamp((story_frac - tier_gap_frac) * v_inv.x, 0.008, 0.992);
	float story_band = mod(floor_idx, 3.0);
	float v_ring = (2.0 - story_band + (1.0 - local_v)) / 3.0;

	vec3 ring = textureGrad(shaft_ring_tex, vec2(u_floor, v_ring), ddx, ddy).rgb;

	// Crisp shadowed architectural separation groove + stationary recessed antique-brass runner between floors!
	float in_gap = 1.0 - smoothstep(tier_gap_frac - 0.008, tier_gap_frac + 0.006, story_frac);
	float gap_pos = clamp(story_frac * v_inv.y, 0.0, 1.0);
	float brass_d = (gap_pos - 0.48) / 0.14;
	float brass_runner = exp(-(brass_d * brass_d));
	float track_shadow = 0.65 + 0.35 * sin(gap_pos * PI);
	vec3 gap_col = vec3(0.036, 0.023, 0.019) * track_shadow + vec3(0.20, 0.145, 0.075) * brass_runner;

	// Soft recessed contact AO bevel on top & bottom edges of each rotating wooden library tier
	float bot_bevel = smoothstep(tier_gap_frac, tier_gap_frac + 0.045, story_frac);
	float top_bevel = 1.0 - smoothstep(0.952, 1.0, story_frac);
	float edge_ao = mix(0.50, 1.0, bot_bevel) * mix(0.56, 1.0, top_bevel);
	vec3 surface = mix(ring * edge_ao, gap_col, in_gap);

	// Physically grounded 3D concave cylindrical shading (curved flanks fall naturally into rich walnut shadow)
	float side_shade = clamp(0.56 + 0.48 * cos(theta * 1.15), 0.36, 1.06);
	vec3 cyl_tint = mix(vec3(0.78, 0.66, 0.68), vec3(1.06, 1.01, 0.94), clamp((side_shade - 0.36) / 0.70, 0.0, 1.0));
	vec3 shaded = surface * side_shade * cyl_tint;

	// Cozy warm candlelight flicker on brass sconces gliding with each independent floor ring
	float warm_key = smoothstep(0.16, 0.42, ring.r - ring.b) * smoothstep(0.42, 0.78, ring.r) * (1.0 - in_gap);
	float flicker = 0.88 + 0.16 * sin(t * 2.8 + u_floor * TAU * 2.0 + floor_idx * 1.7);
	shaded += vec3(0.46, 0.24, 0.06) * warm_key * flicker * (0.55 + 0.45 * clamp(suv.y / 0.48, 0.0, 1.0));

	// Soft upward atmospheric haze dissolving rising stories into warm infinite library height above y -> 0
	float height_t = clamp(1.0 - suv.y / 0.48, 0.0, 1.0);
	float haze = clamp(pow(max(height_t, 1e-4), 1.65) * zenith_haze_strength, 0.0, 0.80);
	float mist_swirl = 0.5 + 0.5 * sin(theta * 3.0 - t * 0.35 + height_t * 4.5);
	vec3 lower_mist = vec3(0.24, 0.18, 0.20);
	vec3 zenith_mist = vec3(0.54, 0.42, 0.31) + vec3(0.07, 0.05, 0.02) * mist_swirl;
	vec3 mist_col = mix(lower_mist, zenith_mist, smoothstep(0.10, 0.85, haze));

	vec3 final_col = mix(shaded, mist_col, haze);

	// Soft warm overhead light column descending through the hollow cylindrical well
	float center_dx = (suv.x - 0.5) / 0.24;
	float center_well = exp(-(center_dx * center_dx)) * clamp(1.0 - suv.y * 1.6, 0.0, 1.0);
	final_col += vec3(1.00, 0.84, 0.56) * center_well * 0.15;

	// Subtle contact depth shadow directly behind the left/right foreground wooden columns & balustrade rim
	float pillar_clear = smoothstep(0.195, 0.250, suv.x) * (1.0 - smoothstep(0.750, 0.805, suv.x));
	float pillar_ao = mix(0.66, 1.0, pillar_clear);
	float rim_ao = 1.0 - smoothstep(0.43, 0.50, suv.y) * 0.24;
	final_col *= pillar_ao * rim_ao;

	COLOR = vec4(clamp(final_col, vec3(0.0), vec3(1.0)), 1.0);
}
