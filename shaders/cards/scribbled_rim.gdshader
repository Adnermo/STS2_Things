// Multi-layer Living Van Gogh "The Starry Night" Animated Card Rim Shader for ThingsScribbled ("涂鸦").
// Features:
//   - Outer brush-tip liquid dancing & breathing (inner card bevel stays 100% locked!)
//   - Starry-Nightrider Dual-Phase Sliding UV Flow Advection along real structure-tensor painted brushstrokes
//     (interior cobalt & gold impasto swirls glide continuously around the card while outer ink contour stays crisp!)
//   - Dual orbiting golden-cerulean starlight sheen crests + organic star-halo twinkle
//   - Clockwise painter's-brush sweep-on reveal (`apply`) with luminous wet-gold leading brush tip,
//     cerulean ink-rinse (`wash_off`), and radiant golden vortex burst (`harvest`)!
shader_type canvas_item;
render_mode blend_mix;

uniform sampler2D flow_tex : repeat_disable, filter_linear;
uniform float has_flow_tex = 1.0;

uniform float effect_amount : hint_range(0.0, 1.0) = 1.0;
uniform float dissolve_mode : hint_range(0.0, 2.0) = 0.0; // 0 = clockwise brush apply, 1 = cerulean wash_off, 2 = golden harvest
uniform float paint_energy : hint_range(0.5, 2.5) = 1.06;
uniform float splash_flash : hint_range(0.0, 1.0) = 0.0;
uniform float flow_speed : hint_range(0.1, 4.0) = 0.62;
uniform float flow_amp : hint_range(0.0, 0.03) = 0.0058;
uniform float tip_sway_amp : hint_range(0.0, 0.025) = 0.0052;
uniform float phase_offset = 0.0;
uniform float time_sec = -1.0;

varying vec4 vertex_color;

float hash21(vec2 p) {
    p = fract(p * vec2(123.34, 456.21));
    p += dot(p, p + 45.32);
    return fract(p.x * p.y);
}

float vnoise(vec2 p) {
    vec2 i = floor(p);
    vec2 f = fract(p);
    vec2 u = f * f * (3.0 - 2.0 * f);
    return mix(
        mix(hash21(i), hash21(i + vec2(1.0, 0.0)), u.x),
        mix(hash21(i + vec2(0.0, 1.0)), hash21(i + vec2(1.0, 1.0)), u.x),
        u.y);
}

void vertex() {
    vertex_color = COLOR;
}

void fragment() {
    vec4 unswayed = texture(TEXTURE, UV);
    bool in_empty_core = abs(UV.x - 0.5) < 0.27 && abs(UV.y - 0.5) < 0.26;
    if (unswayed.a < 0.004 && in_empty_core) {
        COLOR = vec4(0.0);
    } else {
        // Sample tip_freedom from flow_tex (smooth distance ramp from inner card bevel; no wraparound seam)
        float tip_free_raw = 0.0;
        if (has_flow_tex > 0.5) {
            tip_free_raw = texture(flow_tex, UV).b;
        }
        float sway_mask = tip_free_raw * tip_free_raw * (3.0 - 2.0 * tip_free_raw);

        if (unswayed.a < 0.004 && (sway_mask < 0.0005 || tip_sway_amp < 0.0001)) {
            COLOR = vec4(0.0);
        } else {
            float t = (time_sec >= 0.0 ? time_sec : TIME) + phase_offset;

            // Continuous analytic perimeter coordinates around the card center (C-infinity periodic, zero top-left texture seam!)
            vec2 px_aspect = vec2(1.5, 1.0); // 1320 / 880 canvas aspect for isotropic pixel motion
            vec2 rel = (UV - vec2(0.5)) / vec2(0.33, 0.312);
            float ang = (dot(rel, rel) > 1e-8) ? atan(rel.y, rel.x) : 0.0; // [-pi .. +pi], increases clockwise in screen Y-down coordinates
            float rel_len2 = dot(rel, rel);
            vec2 out_dir = rel_len2 > 1e-8 ? rel * inversesqrt(rel_len2) : vec2(0.0, -1.0);
            vec2 tan_dir = vec2(-out_dir.y, out_dir.x); // globally smooth clockwise tangent
            float sweep_ang = fract((ang + 2.38761) / 6.2831853); // 0..1 clockwise from top-left energy orb

            vec2 uv_swayed = UV;
            vec4 base_tex = unswayed;
            if (sway_mask >= 0.0005 && tip_sway_amp >= 0.0001) {
                // 1. Cohesive, Jacobian-safe outer brush-tip sway (pure integer harmonics of `ang` -> zero seam, zero shearing!)
                float w_rad = sin(ang * 2.0 - t * 2.1 + UV.y * 2.2) * 0.62
                            + cos(ang * 3.0 + t * 2.7 - UV.x * 2.4) * 0.38;
                float w_tan = cos(ang * 2.0 - t * 1.85 + UV.x * 2.0) * 0.65
                            + sin(ang * 3.0 - t * 2.4 + UV.y * 2.0) * 0.35;
                // Subtle extra lift on the top-right Van Gogh flame-crest while keeping every painted curl unbroken
                float crest_boost = 1.0 + 0.25 * smoothstep(0.45, 0.88, UV.x) * (1.0 - smoothstep(0.04, 0.32, UV.y));

                vec2 sway_off = (out_dir * (w_rad * 0.82) + tan_dir * (w_tan * 0.48))
                                * (tip_sway_amp * sway_mask * crest_boost);
                uv_swayed = clamp(UV - sway_off * px_aspect, vec2(0.001), vec2(0.999));
                base_tex = texture(TEXTURE, uv_swayed);
            }

            if (base_tex.a < 0.004) {
                COLOR = vec4(0.0);
            } else {
        // Sample flow map at `uv_swayed` so brushstroke tangents stay locked to the swayed geometry
        vec4 fs = vec4(0.5, 0.5, 0.0, 0.5);
        if (has_flow_tex > 0.5) {
            fs = texture(flow_tex, uv_swayed);
        }
        vec2 flow_raw = fs.rg * 2.0 - 1.0;
        float flow_len2 = dot(flow_raw, flow_raw);
        vec2 flow_dir = flow_len2 > 1e-8 ? flow_raw * inversesqrt(flow_len2) : vec2(1.0, 0.0);
        float tip_free = fs.b;

        // 2. Cohesive Dual-Phase Sliding UV Flow Advection inside painted oil brushwork!
        //    Intra-stroke travel distance + color-coherence guard keep dark-indigo hand-painted contours razor-clean!
        float base_luma = dot(base_tex.rgb, vec3(0.299, 0.587, 0.114));
        float phase_j = sin(ang * 2.0 + uv_swayed.y * 3.0) * 0.14
                      + cos(ang * 3.0 - uv_swayed.x * 3.0) * 0.09;
        float ph = t * flow_speed + phase_j;
        float p0 = fract(ph);
        float p1 = fract(ph + 0.5);
        float w0 = smoothstep(0.0, 1.0, 1.0 - abs(2.0 * p0 - 1.0));

        vec2 adv_vec = flow_dir * px_aspect * flow_amp;
        vec2 uv0 = clamp(uv_swayed - adv_vec * (p0 - 0.5), vec2(0.001), vec2(0.999));
        vec2 uv1 = clamp(uv_swayed - adv_vec * (p1 - 0.5), vec2(0.001), vec2(0.999));

        vec4 s0 = texture(TEXTURE, uv0);
        vec4 s1 = texture(TEXTURE, uv1);
        vec3 adv_rgb = mix(s1.rgb, s0.rgb, w0);
        float adv_alpha_ok = smoothstep(0.82, 0.99, min(s0.a, s1.a));
        float color_coh = 1.0 - smoothstep(0.26, 0.65, length(adv_rgb - base_tex.rgb));
        float interior_paint = smoothstep(0.11, 0.30, base_luma)
                             * smoothstep(0.75, 0.98, base_tex.a)
                             * adv_alpha_ok
                             * mix(0.22, 1.0, color_coh);
        vec3 col = mix(base_tex.rgb, adv_rgb, interior_paint * 0.68);

        // 3. Classify golden starlight swirls vs rich royal cobalt strokes
        float gold_key = clamp((col.r * 0.56 + col.g * 0.44) - col.b * 0.52, 0.0, 1.0);
        float blue_key = clamp(col.b - max(col.r, col.g) * 0.65, 0.0, 1.0);

        // 4. Living Impasto Brushstroke Sheen + Dual Orbiting Starlight Comets (100% periodic, zero seam!)
        float stroke_coord = dot((uv_swayed - vec2(0.5)) * vec2(11.0, 16.5), flow_dir);
        float sheen_wave = pow(max(0.5 + 0.5 * sin(stroke_coord * 2.2 - t * 3.1 + ang * 2.0), 1e-4), 2.4)
                         * smoothstep(0.16, 0.42, base_luma);

        float orbit_a = fract(sweep_ang - t * 0.34);
        float orbit_b = fract(sweep_ang - t * 0.34 + 0.50);
        float ca_d = min(orbit_a, 1.0 - orbit_a) * 6.4;
        float cb_d = min(orbit_b, 1.0 - orbit_b) * 6.8;
        float comet_a = exp(-(ca_d * ca_d));
        float comet_b = exp(-(cb_d * cb_d));

        // Organic staggered twinkle on the painted buttercream star halos!
        float twinkle = 0.88 + 0.16 * sin(t * 3.4 + ang * 3.0)
                             + 0.10 * cos(t * 5.0 - ang * 2.0);

        col *= vertex_color.rgb * paint_energy;
        // Flowing wet-impasto brushstroke sheen along painted ridges
        col += mix(vec3(0.08, 0.24, 0.46), vec3(0.28, 0.22, 0.05), gold_key) * sheen_wave * 0.42;
        // Rich luminous golden starlight sweep + vivid cerulean wave crest (deep saturation, zero white blowout!)
        col += vec3(0.38, 0.28, 0.06) * comet_a * (0.42 + 0.58 * gold_key) * twinkle;
        col += vec3(0.10, 0.29, 0.54) * comet_b * (0.38 + 0.62 * blue_key);
        col += vec3(0.14, 0.11, 0.02) * gold_key * twinkle;

        // Chromatic golden-cerulean impact flash (stays richly saturated, never chalky grey-white!)
        vec3 flash_col = mix(vec3(0.42, 0.68, 1.08), vec3(1.00, 0.84, 0.30), 0.35 + 0.65 * gold_key);
        col = mix(col, flash_col * 1.28, splash_flash * 0.62);

        // 5. Mode-aware Paint-On (`apply`), Ink-Rinse (`wash_off`), and Starry Vortex (`harvest`) Transitions!
        float dissolve = 1.0;

        if (effect_amount < 0.998) {
            float bristle_n = (vnoise(uv_swayed * vec2(16.0, 24.0) - flow_dir * t * 0.7) - 0.5) * 0.08;
            if (dissolve_mode < 0.5) {
                // CLOCKWISE PAINTER'S BRUSHSTROKE SWEEP (`apply`): analytic sweep with tapered wet-brush start tail!
                float front = effect_amount * 1.12;
                float sweep_apply = sweep_ang * 0.92 + tip_free * 0.08;
                float coord = sweep_apply + bristle_n;
                float head_mask = 1.0 - smoothstep(front - 0.10, front + 0.03, coord);
                // Feather the start tail near sweep_ang==0 like a tapered brush entry, fusing seamlessly as loop closes!
                float loop_close = smoothstep(0.78, 0.98, effect_amount);
                float tail_soft = smoothstep(-0.01, 0.055, sweep_ang + bristle_n * 0.45 + loop_close * 0.10);
                dissolve = head_mask * tail_soft * smoothstep(0.0, 0.05, effect_amount);
                float tip_d = (coord - (front - 0.03)) * 13.0;
                float tip_spark = exp(-(tip_d * tip_d)) * smoothstep(0.02, 0.14, effect_amount) * (1.0 - smoothstep(0.88, 0.99, effect_amount));
                col += vec3(1.00, 0.82, 0.28) * tip_spark * 0.85;
            } else if (dissolve_mode < 1.5) {
                // CERULEAN INK-RINSE (`wash_off`): smooth watercolor wash dissolves cleanly along brushwork
                float wash_key = clamp((1.0 - gold_key) * 0.42 + tip_free * 0.30 + (0.5 + bristle_n * 3.0) * 0.28, 0.0, 1.0);
                float cut = (1.0 - effect_amount) * 1.14;
                dissolve = smoothstep(cut - 0.15, cut + 0.09, wash_key) * smoothstep(0.0, 0.06, effect_amount);
                float foam = dissolve * (1.0 - dissolve) * 4.0;
                col += vec3(0.42, 0.80, 1.00) * foam * 0.62;
            } else {
                // RADIANT STARRY VORTEX (`harvest`): dissolves along swirling impasto brushstrokes & golden stars
                // (never radial tip_free level-sets, so no concentric rectangular ring ever forms!)
                float swirl_wisp = 0.5 + 0.5 * sin(ang * 4.0 - t * 3.8 + stroke_coord * 0.65 + bristle_n * 18.0);
                float harv_key = clamp(gold_key * 0.44 + swirl_wisp * 0.34 + (0.5 + bristle_n * 3.6) * 0.22, 0.0, 1.0);
                float cut = (1.0 - effect_amount) * 1.16;
                dissolve = smoothstep(cut - 0.20, cut + 0.12, harv_key) * smoothstep(0.0, 0.08, effect_amount);
                float blaze = dissolve * (1.0 - dissolve) * 4.0;
                col += vec3(1.00, 0.78, 0.22) * blaze * 0.78;
            }
        }

        COLOR = vec4(clamp(col, vec3(0.0), vec3(1.65)), base_tex.a * vertex_color.a * dissolve);
            }
        }
    }
}
