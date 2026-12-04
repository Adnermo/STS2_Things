// Studio-grade realistic burning-paper hole & progressive burn-to-ash shader for ThingsMelting
// ("燃蚀" / "Smoldering"). Applied to the 2x-supersampled transparent SubViewportContainer wrapping
// NCard.Body (380x500 nominal card space -> 760x1000 render target, card at x=[0.105..0.895],
// y=[0.078..0.922]). Punches a true physical transparent hole through the live card with:
//   1. Multi-scale domain-warped cardstock fiber erosion (organic torn profile, never a smooth circle)
//   2. Fragile perforated pale-grey ash fringe clinging to the void lip
//   3. Matte carbonized soot char band with subtle curled-edge crease shading
//   4. Living creeping blackbody incandescent ember front (crimson -> molten orange -> white-yellow sparks)
//   5. Warm toasted-parchment heat browning + realistic upward smoke/soot stain ahead of the char
//   6. Progressive burn-away collapse (heat-curl warp, secondary breakthroughs, crumbling ash islands)
shader_type canvas_item;
render_mode unshaded, blend_mix;

uniform vec2 burn_center = vec2(0.72, 0.34);
uniform float burn_radius : hint_range(0.0, 1.8) = 0.078;
uniform float ember_heat : hint_range(0.0, 1.5) = 1.0;
uniform float burn_seed = 1.73;
uniform float time_sec = -1.0;
uniform float aspect_ratio = 0.76;

varying vec4 v_color;

float hash21(vec2 p) {
    vec3 p3 = fract(vec3(p.xyx) * 0.1031);
    p3 += dot(p3, p3.yzx + 33.33);
    return fract((p3.x + p3.y) * p3.z);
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

float fbm3(vec2 p) {
    float sum = 0.0;
    float amp = 0.53;
    mat2 rot = mat2(vec2(0.80, 0.60), vec2(-0.60, 0.80));
    for (int i = 0; i < 3; i++) {
        sum += amp * vnoise(p);
        p = rot * p * 2.04 + vec2(17.1, 31.7);
        amp *= 0.5;
    }
    return sum;
}

float fbm4(vec2 p) {
    float sum = 0.0;
    float amp = 0.5;
    mat2 rot = mat2(vec2(0.80, 0.60), vec2(-0.60, 0.80));
    for (int i = 0; i < 4; i++) {
        sum += amp * vnoise(p);
        p = rot * p * 2.04 + vec2(17.1, 31.7);
        amp *= 0.5;
    }
    return sum;
}

void vertex() {
    v_color = COLOR;
}

void fragment() {
    float t = time_sec >= 0.0 ? time_sec : TIME;
    float hole_presence = smoothstep(0.002, 0.030, burn_radius);

    // Fast path when untouched (burn_radius ~ 0): preserve exact native card rendering
    if (hole_presence <= 0.0005) {
        vec4 untouched = texture(TEXTURE, UV);
        if (untouched.a < 0.004) {
            discard;
        }
        vec3 straight_rgb = clamp(untouched.rgb / max(untouched.a, 0.004), vec3(0.0), vec3(1.5));
        COLOR = vec4(straight_rgb * v_color.rgb, untouched.a * v_color.a);
    } else {
        // Isotropic vector in real card-pixel proportions (380 / 500 = 0.76)
        vec2 iso_d = (UV - burn_center) * vec2(aspect_ratio, 1.0);
        float quick_r = length(iso_d);
        float collapse_phase = smoothstep(0.22, 0.52, burn_radius);

        // Conservative radial/plume early-out: skips 100% of noise math on ~75-80% of untouched card pixels in warning state!
        float max_influence = burn_radius * 1.28 + 0.26 + collapse_phase * 0.18;
        bool in_upward_plume = (UV.y < burn_center.y) && (abs(iso_d.x) < max(burn_radius * 1.45 + 0.12, 0.18)) && (quick_r < max_influence + 0.14);
        if (quick_r > max_influence && !in_upward_plume) {
            vec4 untouched = texture(TEXTURE, UV);
            if (untouched.a < 0.004) {
                discard;
            }
            vec3 straight_rgb = clamp(untouched.rgb / max(untouched.a, 0.004), vec3(0.0), vec3(1.5));
            COLOR = vec4(straight_rgb * v_color.rgb, untouched.a * v_color.a);
        } else {
        // Seeded cardstock grain orientation and subtle organic elongation
        vec2 seed_off = vec2(burn_seed * 19.37, burn_seed * 41.83);
        float fiber_angle = burn_seed * 2.39996;
        float cs = cos(fiber_angle);
        float sn = sin(fiber_angle);
        mat2 fiber_rot = mat2(vec2(cs, sn), vec2(-sn, cs));

        vec2 elong_d = fiber_rot * iso_d;
        float base_dist = length(elong_d * vec2(0.84, 1.19));

        // Organic asymmetric 2- & 3-lobe angular irregularity so even small holes never look circular
        float ang = atan(elong_d.y, elong_d.x);
        float ang_warp = (sin(ang * 2.0 + burn_seed * 1.37) * 0.52
                        + cos(ang * 3.0 - burn_seed * 2.19) * 0.34
                        + sin(ang * 5.0 + burn_seed * 0.71) * 0.14)
                       * clamp(burn_radius * 0.24, 0.008, 0.042)
                       * hole_presence;

        // Domain-warped multi-scale paper-fiber erosion field (fbm3 for smooth low-freq warps!)
        vec2 p_coord = iso_d + seed_off * 0.07;
        vec2 warp = vec2(
            fbm3(p_coord * 5.6 + vec2(3.1, 7.4)),
            fbm3(p_coord * 5.6 + vec2(19.7, 11.3))
        ) - vec2(0.5);

        float n_macro = fbm4(p_coord * 6.4 + warp * 0.78) - 0.5;
        float n_med   = fbm3(p_coord * 17.5 + warp * 0.48 + vec2(4.2, 8.9)) - 0.5;

        // Fine anisotropic paper-fiber micro-serrations along the torn lip
        vec2 fiber_p = elong_d * vec2(48.0, 98.0) + seed_off;
        float n_fiber = vnoise(fiber_p) * 0.65
                      + vnoise(fiber_p * 2.15 + vec2(5.3, 2.7)) * 0.35
                      - 0.5;

        float lobe_scale = mix(0.048, 0.178, smoothstep(0.04, 0.48, burn_radius)) * hole_presence;
        float med_scale  = mix(0.022, 0.054, smoothstep(0.04, 0.40, burn_radius)) * hole_presence;
        float fib_scale  = mix(0.006, 0.012, smoothstep(0.03, 0.25, burn_radius)) * hole_presence;

        float eroded_dist = base_dist + ang_warp + n_macro * lobe_scale + n_med * med_scale + n_fiber * fib_scale;

        // Progressive burn-away collapse: secondary ember breakthroughs ahead of the main front
        if (collapse_phase > 0.001) {
            float pocket = fbm3(p_coord * 11.5 - vec2(0.0, t * 0.12) + vec2(27.1, 13.8));
            float breakthrough = smoothstep(0.60, 0.84, pocket) * collapse_phase * 0.095;
            eroded_dist -= breakthrough;
        }

        float d_edge = eroded_dist - burn_radius;

        // Subtle heat-curl & paper-shrivel UV tug right along the active combustion rim
        float curl_band = (1.0 - smoothstep(0.0, 0.072, max(d_edge, 0.0))) * hole_presence;
        float curl_strength = (0.0013 + 0.0030 * collapse_phase) * curl_band;
        vec2 dir_out = iso_d / max(length(iso_d), 0.001);
        float shimmer = vnoise(p_coord * 28.0 + vec2(0.0, t * 2.6)) - 0.5;
        vec2 sample_uv = clamp(
            UV - dir_out * (curl_strength * (0.65 + 0.70 * shimmer)),
            vec2(0.001),
            vec2(0.999)
        );

        vec4 card = texture(TEXTURE, sample_uv);
        if (card.a < 0.004) {
            discard;
        }

        // Fragile perforated pale-grey ash lip & transient crumbling ash islands during burn-away
        float ash_lace = vnoise(elong_d * 118.0 + seed_off * 1.7) * 0.65
                       + vnoise(p_coord * 62.0 + vec2(9.2, 4.1)) * 0.35;
        float island_field = fbm4(p_coord * 24.0 + vec2(11.3, 5.7)) + n_fiber * 0.35;
        float island_mask = smoothstep(-0.034, -0.008, d_edge)
                          * smoothstep(0.65, 0.81, island_field)
                          * collapse_phase;

        float ash_cutoff = -0.0032 - 0.0074 * smoothstep(0.28, 0.78, ash_lace);
        float void_alpha = smoothstep(ash_cutoff - 0.0020, ash_cutoff + 0.0020, d_edge);
        float paper_alpha = mix(1.0, clamp(max(void_alpha, island_mask * 0.92), 0.0, 1.0), hole_presence);

        if (paper_alpha < 0.01) {
            discard;
        }

        // Unpremultiply SubViewport alpha so semi-transparent card edges never darken twice
        vec3 paper_rgb = clamp(card.rgb / max(card.a, 0.004), vec3(0.0), vec3(1.5));
        float paper_luma = dot(paper_rgb, vec3(0.299, 0.587, 0.114));

        // Scale rim thickness gently with hole size so small warning holes have crisp delicate paper edges
        float rim_scale = mix(0.66, 1.06, smoothstep(0.055, 0.34, burn_radius));

        // 1. Toasted parchment heat-scorch halo + realistic upward rising smoke/soot stain
        float plume_width = max(burn_radius * 1.15 + 0.075, 0.075);
        float ux = ((UV.x - burn_center.x) * aspect_ratio) / plume_width;
        float upward = clamp((burn_center.y - UV.y) * 2.9, 0.0, 1.0) * exp(-(ux * ux));

        float grain = fbm3(p_coord * 26.0 + vec2(6.4, 14.2));
        float plume_n = upward > 0.004 ? fbm3(vec2(p_coord.x * 16.0, p_coord.y * 9.5 + t * 0.08)) : 0.0;

        float scorch_span = (0.074 + 0.038 * grain + 0.064 * upward * (0.45 + 0.55 * plume_n)) * rim_scale;
        float scorch_raw = (1.0 - smoothstep(0.010 * rim_scale, scorch_span, d_edge)) * hole_presence;
        float scorch_outer = smoothstep(0.0, 0.72, scorch_raw);
        float scorch_deep = smoothstep(0.32, 0.96, scorch_raw);

        vec3 toasted = paper_rgb * vec3(0.76, 0.48, 0.25);
        vec3 roasted = paper_rgb * vec3(0.26, 0.118, 0.044);
        float soot_stain = upward
                         * (1.0 - smoothstep(0.012, 0.16 * rim_scale, d_edge))
                         * (0.35 + 0.65 * plume_n)
                         * 0.44
                         * hole_presence;

        vec3 col = mix(paper_rgb, toasted, scorch_outer * 0.80);
        col = mix(col, roasted, scorch_deep * 0.90);
        col = mix(col, col * vec3(0.38, 0.32, 0.30), soot_stain);

        // 2. Matte carbonized soot char band + subtle curled-paper crease shadow
        float char_jitter = ((grain - 0.5) * 0.011 + n_fiber * 0.008) * rim_scale;
        float char_mask = (1.0 - smoothstep(0.008 * rim_scale, 0.031 * rim_scale + char_jitter, d_edge)) * hole_presence;
        float blister = vnoise(p_coord * 64.0 + vec2(3.3, 18.9));
        vec3 char_col = mix(
            vec3(0.036, 0.022, 0.018),
            vec3(0.125, 0.080, 0.062),
            blister * 0.72 + paper_luma * 0.10
        );

        float curl_crease = smoothstep(0.014 * rim_scale, 0.024 * rim_scale, d_edge)
                          * (1.0 - smoothstep(0.024 * rim_scale, 0.038 * rim_scale, d_edge))
                          * hole_presence;
        col *= (1.0 - curl_crease * 0.30);
        col = mix(col, char_col, char_mask * 0.97);

        // 3. Fragile curled silvery-grey ash lip clinging to the inner edge of the void
        float ash_lip = (1.0 - smoothstep(-0.0025, 0.0058 * rim_scale, d_edge)) * hole_presence;
        vec3 ash_col = mix(
            vec3(0.22, 0.20, 0.19),
            vec3(0.62, 0.58, 0.54),
            smoothstep(0.22, 0.80, ash_lace)
        );
        col = mix(col, ash_col, clamp(max(ash_lip * 0.90, island_mask * 0.78), 0.0, 0.94));

        // 4. Living intermittent creeping incandescent ember fronts (real paper glows hot in traveling
        //    patches separated by darker cherry-red coals & cooled matte soot/ash segments!)
        float h_lin = clamp(ember_heat, 0.0, 1.35);
        float h_hot = pow(max(h_lin, 0.0001), 1.65) * smoothstep(0.0, 0.025, h_lin);

        float crawl_a = fbm3(p_coord * 15.0 + vec2(t * 0.30, -t * 0.44) + seed_off * 0.3);
        float crawl_b = fbm3(p_coord * 32.0 + vec2(-t * 0.58, -t * 0.82) + vec2(9.1, 21.4));
        // Traveling angular combustion pockets: 2-3 hot active arcs + cooled dark ash stretches
        float pocket_arc = 0.50
                         + 0.30 * sin(ang * 2.0 + t * 0.85 + burn_seed * 1.9)
                         + 0.20 * cos(ang * 3.0 - t * 1.15 + burn_seed * 0.7);
        float flicker = 0.42 * crawl_a + 0.30 * crawl_b + 0.28 * pocket_arc;

        // During warning, allow genuine cooled charcoal stretches (0.06) contrasting bright traveling flares (1.28);
        // during turn-end burn-away collapse, ramp up heat continuity across the roaring combustion front!
        float min_ember = mix(0.06, 0.46, collapse_phase);
        float ember_activity = clamp(
            mix(min_ember, 1.28, smoothstep(0.32, 0.76, flicker)) + collapse_phase * 0.28,
            0.0,
            1.42
        );

        float coal_band = smoothstep(-0.0045 * rim_scale, 0.0022 * rim_scale, d_edge)
                        * (1.0 - smoothstep(0.0055 * rim_scale, (0.019 + 0.007 * crawl_a) * rim_scale, d_edge));
        float flame_thread = smoothstep(-0.0022 * rim_scale, 0.0014 * rim_scale, d_edge)
                           * (1.0 - smoothstep(0.0032 * rim_scale, 0.0092 * rim_scale, d_edge));
        float hot_pockets = smoothstep(0.56, 0.80, flicker + collapse_phase * 0.14) * flame_thread;
        float island_ember = island_mask * (1.0 - smoothstep(0.72, 0.85, island_field)) * 0.85;

        float e_mask = clamp(
            (coal_band * 0.84 + flame_thread * 0.58 + island_ember) * ember_activity * hole_presence,
            0.0,
            1.42
        );

        vec3 col_cherry = vec3(0.62, 0.055, 0.010);
        vec3 col_orange = vec3(1.00, 0.34, 0.028) * 1.18;
        vec3 col_gold   = vec3(1.00, 0.72, 0.15) * 1.30;
        vec3 col_white  = vec3(1.00, 0.96, 0.76) * 1.48;

        vec3 ember_rgb = col_cherry * smoothstep(0.06, 0.44, e_mask) * h_lin;
        ember_rgb = mix(ember_rgb, col_orange, smoothstep(0.28, 0.72, e_mask) * clamp(h_lin, 0.0, 1.0));
        ember_rgb += col_gold * (flame_thread * ember_activity * 0.86 * h_hot * hole_presence);
        ember_rgb += col_white * (hot_pockets * 1.04 * h_hot * hole_presence);

        float ember_replace = clamp(e_mask * 0.86 * clamp(h_lin, 0.0, 1.0), 0.0, 1.0);
        col = mix(col, ember_rgb, ember_replace * 0.72) + ember_rgb * 0.50;

        // Warm subtle orange bounce from the live embers onto the scorched edge ahead of the char
        float bounce = (1.0 - smoothstep(0.006 * rim_scale, 0.048 * rim_scale, max(d_edge, 0.0)))
                     * smoothstep(-0.002, 0.010 * rim_scale, d_edge)
                     * ember_activity
                     * h_lin
                     * hole_presence;
        col += vec3(0.95, 0.30, 0.035) * bounce * 0.20;

        float final_alpha = clamp(card.a * paper_alpha, 0.0, 1.0);
        COLOR = vec4(clamp(col * v_color.rgb, vec3(0.0), vec3(1.90)), final_alpha * v_color.a);
        }
    }
}
