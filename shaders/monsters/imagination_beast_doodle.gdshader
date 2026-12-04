shader_type canvas_item;

// Compatible with NCreatureVisuals.SetScaleAndHue and temporary potion/status overlays.
uniform float h : hint_range(0.0, 1.0) = 1.0;
// Syncs with ThingsFlowingScribblesPower / NJourneyCorridorBackground Van Gogh sky progress (0.0 -> 1.0).
uniform float starry_intensity : hint_range(0.0, 1.0) = 0.0;
// Dramatic brushstroke crest sweep triggered on Paint-Surge & Phase 2 attacks (0.0 -> 1.0).
uniform float paint_surge : hint_range(0.0, 1.0) = 0.0;
// Controls impasto advection and brushstroke shimmer tempo.
uniform float flow_speed : hint_range(0.0, 4.0) = 1.0;
// Optional art-style palette tint for multi-form style transitions (neutral white by default).
uniform vec3 style_tint = vec3(1.0, 1.0, 1.0);
// 0.0 = smooth fluid oil advection (Starry Night),
// 1.0 = 7 FPS stop-motion paper-theatre cutout boil (Collage),
// 2.0 = 9 FPS Synthetic Cubism planar facet shimmer & geometric prism wave (Picasso),
// 3.0 = smooth 60 FPS Song-Yuan splash-ink & capillary Xuan-paper ink-bleed wave (InkWash),
// 4.0 = smooth 60 FPS Frutiger Aero liquid-glass water-caustic & soap-bubble wave (Aero),
// 5.0 = smooth 60 FPS Gothic Stained-Glass x Illuminated Manuscript gilded filigree & kaleidoscope rose-window wave (Maximalist),
// 6.0 = stepped ANSI BBS CRT phosphor shimmer, horizontal scanline sweep & quantized character-cell compile wave (Ascii).
uniform float style_motion_mode : hint_range(0.0, 8.0) = 0.0;
// Optional deterministic clock override (>= 0.0 overrides Godot TIME for offline captures/tests).
uniform float time_sec = -1.0;

// --- Inside-out Boss body form-morph uniforms (radiates from live spine_chest core to snout, fins, tail & ribbons!) ---
uniform float morph_active : hint_range(0.0, 1.0) = 0.0;
uniform float morph_progress : hint_range(0.0, 1.0) = 1.0;
uniform vec2 morph_origin = vec2(-67.0, -640.0);
uniform float morph_max_radius = 960.0;
uniform sampler2D prev_skin_tex : hint_default_black;
uniform float prev_skin_has_tex : hint_range(0.0, 1.0) = 0.0;
uniform float prev_motion_mode : hint_range(0.0, 8.0) = 0.0;
uniform vec3 prev_style_tint = vec3(1.0, 1.0, 1.0);
uniform float prev_flow_speed : hint_range(0.0, 4.0) = 1.0;
uniform vec3 morph_crest_color = vec3(0.96, 0.91, 0.76);
uniform vec3 morph_glow_color = vec3(0.76, 0.28, 0.24);

varying vec4 modulate_color;
varying vec2 local_pos;

float hash21(vec2 p) {
    p = fract(p * vec2(123.34, 456.21));
    p += dot(p, p + 45.32);
    return fract(p.x * p.y);
}

float vnoise(vec2 p) {
    vec2 i = floor(p);
    vec2 f = fract(p);
    f = f * f * (3.0 - 2.0 * f);
    float a = hash21(i);
    float b = hash21(i + vec2(1.0, 0.0));
    float c = hash21(i + vec2(0.0, 1.0));
    float d = hash21(i + vec2(1.0, 1.0));
    return mix(mix(a, b, f.x), mix(c, d, f.x), f.y);
}

vec3 apply_yiq_hue(vec3 rgb, float hue_h) {
    mat3 rgb_to_yiq = mat3(vec3(0.2989, 0.5959, 0.2115),
                           vec3(0.5870, -0.2774, -0.5229),
                           vec3(0.1140, -0.3216, 0.3114));
    float angle = (1.0 - hue_h) * 6.283185;
    mat3 rot = mat3(vec3(1.0, 0.0, 0.0),
                    vec3(0.0, cos(angle), -sin(angle)),
                    vec3(0.0, sin(angle), cos(angle)));
    return inverse(rgb_to_yiq) * (rgb_to_yiq * rgb * rot);
}

vec2 compute_collage_duv(float base_a, float raw_t, float surge, vec2 texel) {
    float qt = floor(raw_t * 7.0) / 7.0;
    float frame_idx = floor(qt * 7.0);
    float opaque_core = smoothstep(0.90, 0.99, base_a);
    return vec2(cos(frame_idx * 2.1), sin(frame_idx * 2.7)) * (0.35 + 0.45 * surge) * opaque_core * texel;
}

// Pure-value 7 FPS Stop-Motion Paper-Theatre Collage Skin Shader (no sampler args!)
vec4 shade_collage_skin(
    vec4 base,
    vec4 shifted,
    vec2 px,
    float raw_t,
    float surge,
    vec3 tint,
    float hue_h
) {
    float qt = floor(raw_t * 7.0) / 7.0;
    float frame_idx = floor(qt * 7.0);
    float opaque_core = smoothstep(0.90, 0.99, base.a);

    vec4 paper = base;
    paper.rgb = mix(base.rgb, shifted.rgb, opaque_core * smoothstep(0.94, 0.99, shifted.a) * 0.45);

    float fiber = hash21(floor(px * 0.5) + vec2(frame_idx * 23.1, frame_idx * 11.9)) - 0.5;
    float weave = sin(px.x * 0.45 + frame_idx) * sin(px.y * 0.45) * 0.5;
    paper.rgb += (vec3(0.046, 0.040, 0.029) * fiber + vec3(0.012, 0.010, 0.008) * weave) * opaque_core;

    float warm_brass = clamp((paper.r * 0.58 + paper.g * 0.42) - paper.b * 0.52, 0.0, 1.0);
    float glint = smoothstep(0.45, 0.85, 0.5 + 0.5 * sin(px.x * 0.015 - qt * 4.8 + px.y * 0.012));
    paper.rgb += vec3(0.19, 0.145, 0.052) * warm_brass * glint * (0.28 + 0.55 * surge);

    if (surge > 0.001) {
        float rip_band = smoothstep(0.44, 0.64, sin(px.x * 0.016 - qt * 5.4));
        paper.rgb = mix(paper.rgb, vec3(0.94, 0.88, 0.74), rip_band * opaque_core * surge * 0.30);
    }

    paper.rgb = apply_yiq_hue(paper.rgb, hue_h);
    paper.rgb = clamp(paper.rgb * tint, vec3(0.0), vec3(1.0));
    return paper;
}

vec2 compute_picasso_duv(vec4 base, vec2 px, float raw_t, float surge, vec2 texel) {
    float qt = floor(raw_t * 9.0) / 9.0;
    float frame_idx = floor(qt * 9.0);
    float base_luma = dot(base.rgb, vec3(0.299, 0.587, 0.114));
    // Protect bold charcoal ink contours while letting painted geometric facets breathe slightly at 9 FPS!
    float ink_keep = smoothstep(0.11, 0.21, base_luma);
    float opaque_core = smoothstep(0.92, 0.99, base.a);
    vec2 rot_p = vec2(px.x * 0.866 - px.y * 0.50, px.x * 0.50 + px.y * 0.866);
    vec2 cell = floor(rot_p / 72.0);
    float cell_id = hash21(cell + vec2(3.7, 9.1));
    float angle = cell_id * TAU + frame_idx * 1.65;
    float amp = (0.32 + 0.58 * surge) * ink_keep * opaque_core;
    return vec2(cos(angle), sin(angle)) * amp * texel;
}

// Pure-value 9 FPS Synthetic Cubism Skin Shader (ZERO sampler args! Crisp charcoal outlines + matte gouache planes!)
vec4 shade_picasso_skin(
    vec4 base,
    vec4 shifted,
    vec2 px,
    float raw_t,
    float surge,
    vec3 tint,
    float hue_h
) {
    float qt = floor(raw_t * 9.0) / 9.0;
    float frame_idx = floor(qt * 9.0);
    float base_luma = dot(base.rgb, vec3(0.299, 0.587, 0.114));
    float ink_keep = smoothstep(0.11, 0.21, base_luma);
    float opaque_core = smoothstep(0.90, 0.99, base.a);

    vec4 paint = base;
    float shift_luma = dot(shifted.rgb, vec3(0.299, 0.587, 0.114));
    float shift_ok = ink_keep * opaque_core
                   * smoothstep(0.12, 0.22, shift_luma)
                   * smoothstep(0.94, 0.99, shifted.a);
    paint.rgb = mix(base.rgb, shifted.rgb, shift_ok * (0.28 + 0.28 * surge));

    // Fine woven linen gallery-canvas grain (crisp matte gouache feel, never blurry oil!)
    float linen_x = sin(px.x * 0.62) * 0.5 + 0.5;
    float linen_y = sin(px.y * 0.62) * 0.5 + 0.5;
    float weave = (linen_x * linen_y - 0.25) * 0.024;
    float speckle = (hash21(floor(px * 0.5) + vec2(frame_idx * 17.3, frame_idx * 8.9)) - 0.5) * 0.026;
    paint.rgb += (vec3(0.020, 0.018, 0.014) * weave + vec3(speckle)) * ink_keep * opaque_core;

    // Kinetic 9 FPS diagonal cubist prism facet shimmer sweeping boldly across geometric color blocks!
    vec2 rot_p = vec2(px.x * 0.84 - px.y * 0.54, px.x * 0.54 + px.y * 0.84);
    vec2 facet_cell = floor(rot_p / 56.0);
    float facet_rnd = hash21(facet_cell + vec2(11.3, 5.7));
    float facet_wave = 0.5 + 0.5 * sin(rot_p.x * 0.013 - qt * 3.6 + facet_rnd * TAU);
    float facet_glint = step(0.62, facet_wave) * ink_keep * opaque_core;
    float facet_edge = smoothstep(0.02, 0.10, abs(fract(rot_p.x / 56.0) - 0.5));

    float is_warm = smoothstep(0.08, 0.26, paint.r - paint.b);
    float is_cool = smoothstep(0.06, 0.24, paint.b - paint.r);
    vec3 prism_hl = mix(vec3(1.00, 0.86, 0.36), vec3(0.98, 0.48, 0.22), is_warm);
    prism_hl = mix(prism_hl, vec3(0.34, 0.72, 1.00), is_cool * 0.85);
    paint.rgb = mix(paint.rgb, prism_hl, facet_glint * (0.19 + 0.20 * surge));
    paint.rgb += vec3(0.05, 0.04, 0.02) * (1.0 - facet_edge) * facet_glint * ink_keep * opaque_core;

    if (surge > 0.001) {
        float diag_band = smoothstep(0.55, 0.72, sin(rot_p.x * 0.018 - qt * 6.2 + facet_rnd * 2.2));
        vec3 surge_col = mix(vec3(0.96, 0.80, 0.28), vec3(0.88, 0.32, 0.18), step(0.5, facet_rnd));
        paint.rgb = mix(paint.rgb, surge_col, diag_band * ink_keep * opaque_core * surge * 0.34);
    }

    paint.rgb = apply_yiq_hue(paint.rgb, hue_h);
    paint.rgb = clamp(paint.rgb * tint, vec3(0.0), vec3(1.0));
    return paint;
}

vec2 compute_inkwash_duv(vec4 base, vec2 px, float raw_t, float surge, vec2 texel) {
    float opaque_core = smoothstep(0.92, 0.99, base.a);
    float base_luma = dot(base.rgb, vec3(0.299, 0.587, 0.114));
    // Protect crisp cinnabar-vermilion iris/fin-edges & delicate Xuan-paper linework while letting silky wet sumi glide!
    float is_vermilion = smoothstep(0.14, 0.30, base.r - max(base.g, base.b));
    float wash_weight = smoothstep(0.06, 0.30, base_luma) * (1.0 - smoothstep(0.66, 0.86, base_luma) * 0.58) * (1.0 - is_vermilion * 0.88);
    float flow = px.x * 0.015 - raw_t * 1.08 + sin(px.y * 0.024 + raw_t * 0.52) * 1.35;
    float amp = (0.40 + 0.60 * surge) * wash_weight * opaque_core;
    return vec2(cos(flow * 0.82), sin(flow) * 0.68) * amp * texel;
}

// Pure-value 60 FPS Song-Yuan Splash-Ink & Xuan-Paper Skin Shader (ZERO sampler args!)
vec4 shade_inkwash_skin(
    vec4 base,
    vec4 shifted,
    vec2 px,
    float raw_t,
    float surge,
    vec3 tint,
    float hue_h
) {
    float opaque_core = smoothstep(0.90, 0.99, base.a);
    float base_vermilion = smoothstep(0.14, 0.30, base.r - max(base.g, base.b));
    float shift_ok = opaque_core * smoothstep(0.94, 0.99, shifted.a) * (1.0 - base_vermilion * 0.85);

    vec4 paint = base;
    paint.rgb = mix(base.rgb, shifted.rgb, shift_ok * (0.32 + 0.24 * surge));

    float luma = dot(paint.rgb, vec3(0.299, 0.587, 0.114));
    float is_vermilion = smoothstep(0.14, 0.30, paint.r - max(paint.g, paint.b));
    float is_charred_ink = (1.0 - smoothstep(0.08, 0.32, luma)) * (1.0 - is_vermilion);
    float is_xuan_paper = smoothstep(0.56, 0.84, luma) * (1.0 - is_vermilion);

    // 1. Subtle silky wet-ink sheen gliding smoothly across charred-sumi dorsal strokes at 60 FPS
    float sheen_wave = 0.5 + 0.5 * sin(px.x * 0.012 - raw_t * 1.30 + sin(px.y * 0.020 + raw_t * 0.46) * 1.60);
    float wet_sheen = smoothstep(0.56, 0.92, sheen_wave) * is_charred_ink * opaque_core;
    paint.rgb = mix(paint.rgb, paint.rgb + vec3(0.13, 0.14, 0.16), wet_sheen * (0.28 + 0.32 * surge));

    // 2. Gentle Xuan rice-paper mulberry fiber texture & warm paper breathing on the pale belly
    float pulp_h = (vnoise(vec2(px.x * 0.055, px.y * 0.24) + vec2(raw_t * 0.06, 0.0)) - 0.5) * 0.032;
    float pulp_v = (vnoise(vec2(px.x * 0.18, px.y * 0.065) - vec2(0.0, raw_t * 0.05)) - 0.5) * 0.020;
    float paper_breath = 0.5 + 0.5 * sin(raw_t * 1.20 - px.x * 0.008 + px.y * 0.006);
    paint.rgb += vec3(0.026, 0.023, 0.017) * (pulp_h + pulp_v) * is_xuan_paper * opaque_core;
    paint.rgb = mix(paint.rgb, vec3(0.953, 0.925, 0.867), is_xuan_paper * opaque_core * paper_breath * (0.07 + 0.08 * surge));

    // 3. Warm pulsing cinnabar-vermilion lacquer glow on the whale's red iris, fin-edge accents & seal
    float verm_pulse = 0.74 + 0.26 * sin(raw_t * 2.35 + px.x * 0.014);
    vec3 verm_shoulder = max(vec3(1.0) - paint.rgb * 0.55, vec3(0.18));
    paint.rgb += vec3(0.30, 0.065, 0.032) * is_vermilion * verm_shoulder * opaque_core * verm_pulse * (0.45 + 0.75 * surge);

    // 4. Dramatic calligraphic feibai (dry-brush flying-white) & cinnabar ember surge wave!
    if (surge > 0.001) {
        float surge_phase = px.x * 0.014 - raw_t * 4.6 + sin(px.y * 0.022 + raw_t * 1.5) * 2.2;
        float bristle = vnoise(vec2(px.x * 0.032 - raw_t * 2.0, px.y * 0.20));
        float feibai_band = smoothstep(0.24, 0.62, sin(surge_phase)) * smoothstep(0.32, 0.74, bristle);
        float cinnabar_lip = smoothstep(0.64, 0.86, sin(surge_phase + 0.42)) * (1.0 - feibai_band * 0.55);
        paint.rgb = mix(paint.rgb, vec3(0.953, 0.925, 0.867), feibai_band * opaque_core * surge * 0.46);
        paint.rgb = mix(paint.rgb, vec3(0.82, 0.20, 0.14), cinnabar_lip * opaque_core * surge * 0.36);
    }

    paint.rgb = apply_yiq_hue(paint.rgb, hue_h);
    paint.rgb = clamp(paint.rgb * tint, vec3(0.0), vec3(1.0));
    return paint;
}

// Smooth thin-film soap-bubble iridescent palette cycling cyan -> aqua -> spring-lime -> pearl-rose
vec3 aero_iridescent_film(float phase) {
    vec3 cyan_col = vec3(0.24, 0.94, 1.00);
    vec3 aqua_col = vec3(0.32, 1.00, 0.84);
    vec3 lime_col = vec3(0.66, 0.98, 0.56);
    vec3 rose_col = vec3(0.98, 0.72, 0.94);
    float s = fract(phase);
    if (s < 0.25) {
        return mix(cyan_col, aqua_col, s * 4.0);
    } else if (s < 0.50) {
        return mix(aqua_col, lime_col, (s - 0.25) * 4.0);
    } else if (s < 0.75) {
        return mix(lime_col, rose_col, (s - 0.50) * 4.0);
    }
    return mix(rose_col, cyan_col, (s - 0.75) * 4.0);
}

// Pure-value 60 FPS Frutiger Aero Liquid-Glass Refraction UV Offset (ZERO sampler args!)
vec2 compute_aero_duv(vec4 base, vec2 px, float raw_t, float surge, vec2 texel) {
    float opaque_core = smoothstep(0.90, 0.99, base.a);
    float base_luma = dot(base.rgb, vec3(0.299, 0.587, 0.114));
    // Protect crisp warm-orange interior aquarium fish & sharp glossy white specular highlights!
    float is_warm_fish = smoothstep(0.14, 0.30, base.r - base.b);
    float is_spec_white = smoothstep(0.84, 0.96, base_luma);
    float glass_keep = smoothstep(0.08, 0.24, base_luma) * (1.0 - is_warm_fish * 0.90) * (1.0 - is_spec_white * 0.72);
    float w1 = px.x * 0.017 - raw_t * 1.45 + sin(px.y * 0.025 + raw_t * 0.72) * 1.35;
    float w2 = px.y * 0.022 + raw_t * 1.08 + cos(px.x * 0.015 - raw_t * 0.58) * 1.15;
    float amp = (0.48 + 0.72 * surge) * glass_keep * opaque_core;
    return vec2(cos(w1) + 0.35 * sin(w2), sin(w1 * 0.85) - 0.30 * cos(w2)) * amp * texel;
}

// Pure-value 60 FPS Frutiger Aero Crystal Liquid-Glass Skin Shader (ZERO sampler args!)
// Adds water-caustic refraction shimmer, thin-film iridescent soap-bubble rim sheen,
// and sparkling 4-point micro lens-flare glints while preserving the glossy whale highlights & aquarium fish!
vec4 shade_aero_skin(
    vec4 base,
    vec4 refracted,
    vec2 px,
    float raw_t,
    float surge,
    vec3 tint,
    float hue_h
) {
    float opaque_core = smoothstep(0.90, 0.99, base.a);
    float base_warm_fish = smoothstep(0.14, 0.30, base.r - base.b);
    float refract_ok = opaque_core * smoothstep(0.94, 0.99, refracted.a) * (1.0 - base_warm_fish * 0.88);

    vec4 paint = base;
    paint.rgb = mix(base.rgb, refracted.rgb, refract_ok * (0.34 + 0.24 * surge));

    float luma = dot(paint.rgb, vec3(0.299, 0.587, 0.114));
    float is_warm_fish = smoothstep(0.14, 0.30, paint.r - paint.b);
    float is_aqua_glass = smoothstep(0.03, 0.20, max(paint.b, paint.g) - paint.r * 0.76) * (1.0 - is_warm_fish);
    vec3 shoulder = max(vec3(1.0) - paint.rgb * 0.64, vec3(0.14));

    // 1. Silky 60 FPS water-caustic refraction web gliding smoothly across the whale's glass curves
    float ca = abs(vnoise(px * 0.017 + vec2(-raw_t * 0.68, raw_t * 0.24)) - 0.5);
    float cb = abs(vnoise(px * 0.024 + vec2(raw_t * 0.44, -raw_t * 0.52) + vec2(5.7, 3.1)) - 0.5);
    float caustic_ridge = (1.0 - smoothstep(0.016, 0.135, min(ca, cb))) * (0.62 + 0.38 * (1.0 - smoothstep(0.02, 0.20, max(ca, cb))));
    float caustic_breath = 0.76 + 0.24 * sin(raw_t * 1.85 - px.x * 0.011 + px.y * 0.008);
    vec3 caustic_col = mix(vec3(0.56, 0.98, 1.00), vec3(0.68, 1.00, 0.86), 0.5 + 0.5 * sin(px.x * 0.012 + raw_t * 0.95));
    paint.rgb += caustic_col * shoulder * caustic_ridge * is_aqua_glass * opaque_core * caustic_breath * (0.20 + 0.26 * surge);

    // 2. Thin-film iridescent rainbow soap-bubble rim sheen (cyan -> aqua -> spring-lime -> pearl-rose)
    float edge_fresnel = (1.0 - smoothstep(0.54, 0.96, base.a)) * smoothstep(0.06, 0.34, base.a);
    float curve_wave = 0.5 + 0.5 * sin(px.x * 0.013 - raw_t * 1.35 + sin(px.y * 0.018 + raw_t * 0.52) * 1.45);
    float grazing_band = smoothstep(0.52, 0.90, curve_wave) * smoothstep(0.20, 0.62, luma) * (1.0 - is_warm_fish) * opaque_core;
    float film_phase = px.x * 0.0024 + px.y * 0.0031 - raw_t * 0.22 + (1.0 - luma) * 0.28;
    vec3 irid_col = aero_iridescent_film(film_phase);
    paint.rgb += irid_col * shoulder * (edge_fresnel * 0.42 + grazing_band * (0.14 + 0.18 * surge));

    // 3. Sparkling 4-point micro lens-flare glints along glossy glass ridges
    vec2 glint_px = px + vec2(-raw_t * 10.5, sin(px.x * 0.014 + raw_t * 0.75) * 6.0);
    vec2 g_cell = floor(glint_px / 44.0);
    vec2 g_local = fract(glint_px / 44.0) - 0.5;
    float g_rnd = hash21(g_cell + vec2(9.1, 17.7));
    if (g_rnd > 0.72) {
        vec2 g_jit = (vec2(hash21(g_cell + 23.1), hash21(g_cell + 41.3)) - 0.5) * 0.52;
        vec2 gd = g_local - g_jit;
        float star_h = exp(-abs(gd.y) * 46.0) * exp(-abs(gd.x) * 9.0);
        float star_v = exp(-abs(gd.x) * 46.0) * exp(-abs(gd.y) * 9.0);
        float star_core = exp(-length(gd) * 20.0);
        float twinkle = smoothstep(0.28, 0.82, 0.5 + 0.5 * sin(raw_t * 3.4 + g_rnd * 25.13));
        float glint = (star_h + star_v + star_core * 0.70) * twinkle * smoothstep(0.36, 0.78, luma) * opaque_core;
        vec3 glint_col = mix(vec3(0.88, 0.99, 1.00), irid_col, 0.35);
        paint.rgb += glint_col * shoulder * glint * (0.52 + 0.48 * surge);
    }

    // 4. Sweeping iridescent Vista aurora ribbon surge wave when Boss casts!
    if (surge > 0.001) {
        float surge_phase = px.x * 0.013 - raw_t * 4.2 + sin(px.y * 0.020 + raw_t * 1.4) * 1.9;
        float aurora_ribbon = smoothstep(0.28, 0.74, sin(surge_phase));
        float crest_spec = smoothstep(0.76, 0.94, sin(surge_phase + 0.15));
        vec3 surge_irid = aero_iridescent_film(px.x * 0.004 - raw_t * 0.55);
        paint.rgb = mix(paint.rgb, mix(surge_irid, vec3(0.92, 0.99, 1.00), crest_spec * 0.65), aurora_ribbon * opaque_core * surge * 0.42);
    }

    paint.rgb = apply_yiq_hue(paint.rgb, hue_h);
    paint.rgb = clamp(paint.rgb * tint, vec3(0.0), vec3(1.0));
    return paint;
}

// Refined Tiffany stained-glass jewel prism spectrum (luminous cathedral glass, zero neon carnival harshness)
vec3 maximalist_jewel_prism(float phase) {
    vec3 ruby_col     = vec3(0.84, 0.22, 0.36);
    vec3 gold_col     = vec3(1.00, 0.90, 0.56);
    vec3 emerald_col  = vec3(0.18, 0.74, 0.58);
    vec3 sapphire_col = vec3(0.26, 0.50, 0.90);
    vec3 amethyst_col = vec3(0.64, 0.30, 0.82);
    float s = fract(phase) * 5.0;
    if (s < 1.0) {
        return mix(ruby_col, gold_col, s);
    } else if (s < 2.0) {
        return mix(gold_col, emerald_col, s - 1.0);
    } else if (s < 3.0) {
        return mix(emerald_col, sapphire_col, s - 2.0);
    } else if (s < 4.0) {
        return mix(sapphire_col, amethyst_col, s - 3.0);
    }
    return mix(amethyst_col, ruby_col, s - 4.0);
}

// Pure-value 60 FPS Maximalist Stained-Glass Jewel Refraction UV Offset (ZERO sampler args!)
// Strictly preserves razor-crisp dark-bronze lead-came contours & gilded brass filigree ribs while adding gentle jewel refraction!
vec2 compute_maximalist_duv(vec4 base, vec2 px, float raw_t, float surge, vec2 texel) {
    float opaque_core = smoothstep(0.90, 0.99, base.a);
    float base_luma = dot(base.rgb, vec3(0.299, 0.587, 0.114));
    float max_c = max(base.r, max(base.g, base.b));
    float min_c = min(base.r, min(base.g, base.b));
    float chroma = max_c - min_c;
    // Protect dark-bronze lead cames (low luma or dark muted bronze outlines) AND burnished gold ribs!
    float came_keep = smoothstep(0.13, 0.24, base_luma) * smoothstep(0.05, 0.14, chroma + base_luma * 0.45);
    float is_gold = smoothstep(0.09, 0.24, base.r - base.b)
                  * smoothstep(0.05, 0.20, base.g - base.b)
                  * smoothstep(0.24, 0.50, base_luma);
    float jewel_keep = came_keep * (1.0 - is_gold * 0.92);
    float w1 = px.x * 0.017 - raw_t * 1.15 + sin(px.y * 0.023 + raw_t * 0.58) * 1.10;
    float w2 = px.y * 0.019 + raw_t * 0.90 + cos(px.x * 0.015 - raw_t * 0.46) * 1.00;
    float amp = (0.20 + 0.36 * surge) * jewel_keep * opaque_core;
    return vec2(cos(w1) + 0.28 * sin(w2), sin(w1 * 0.85) - 0.24 * cos(w2)) * amp * texel;
}

// Pure-value 60 FPS Maximalist Gothic Stained-Glass & Gilded Filigree Skin Shader (ZERO sampler args!)
// Preserves crisp dark-bronze lead cames, sweeps refined champagne-gold filigree gleam across ribs & gears,
// and breathes translucent backlit Tiffany stained-glass jewel refraction inside ruby/emerald/sapphire/amethyst facets!
vec4 shade_maximalist_skin(
    vec4 base,
    vec4 refracted,
    vec2 px,
    float raw_t,
    float surge,
    vec3 tint,
    float hue_h
) {
    float opaque_core = smoothstep(0.90, 0.99, base.a);
    float base_luma = dot(base.rgb, vec3(0.299, 0.587, 0.114));
    float base_chroma = max(base.r, max(base.g, base.b)) - min(base.r, min(base.g, base.b));
    float came_keep = smoothstep(0.13, 0.24, base_luma) * smoothstep(0.05, 0.14, base_chroma + base_luma * 0.45);
    float base_gold = smoothstep(0.09, 0.24, base.r - base.b)
                    * smoothstep(0.05, 0.20, base.g - base.b)
                    * smoothstep(0.24, 0.50, base_luma);
    float refr_luma = dot(refracted.rgb, vec3(0.299, 0.587, 0.114));
    float refract_ok = opaque_core * came_keep
                     * smoothstep(0.14, 0.24, refr_luma)
                     * smoothstep(0.94, 0.99, refracted.a)
                     * (1.0 - base_gold * 0.90);

    vec4 paint = base;
    paint.rgb = mix(base.rgb, refracted.rgb, refract_ok * (0.24 + 0.20 * surge));

    float luma = dot(paint.rgb, vec3(0.299, 0.587, 0.114));
    float paint_chroma = max(paint.r, max(paint.g, paint.b)) - min(paint.r, min(paint.g, paint.b));
    float ink_keep = smoothstep(0.13, 0.24, luma) * smoothstep(0.05, 0.14, paint_chroma + luma * 0.45);
    float is_gold_leaf = smoothstep(0.09, 0.24, paint.r - paint.b)
                       * smoothstep(0.05, 0.20, paint.g - paint.b)
                       * smoothstep(0.24, 0.50, luma) * ink_keep;
    float is_ruby = smoothstep(0.13, 0.28, paint.r - max(paint.g, paint.b)) * ink_keep;
    float is_emerald = smoothstep(0.04, 0.17, paint.g - paint.r) * smoothstep(0.15, 0.34, paint.g) * ink_keep;
    float is_sapphire = smoothstep(0.07, 0.22, paint.b - paint.r) * smoothstep(0.16, 0.34, paint.b) * ink_keep;
    float is_amethyst = smoothstep(0.05, 0.18, min(paint.r, paint.b) - paint.g) * ink_keep;
    float is_jewel = clamp(is_ruby + is_emerald + is_sapphire + is_amethyst, 0.0, 1.0) * (1.0 - is_gold_leaf * 0.80);
    vec3 shoulder = max(vec3(1.0) - paint.rgb * 0.64, vec3(0.14));

    // 1. 60 FPS Refined Pale-Gold & Champagne Specular Filigree Gleam gliding across baroque ribs & clockwork gears
    float sheen_a = 0.5 + 0.5 * sin(px.x * 0.015 - px.y * 0.011 - raw_t * 1.65);
    float sheen_b = 0.5 + 0.5 * cos(px.x * 0.010 + px.y * 0.014 - raw_t * 1.12 + 1.3);
    float gold_band = smoothstep(0.60, 0.95, sheen_a) * 0.65 + smoothstep(0.72, 0.96, sheen_b) * 0.38;
    float gold_crest = smoothstep(0.84, 0.985, sheen_a * sheen_b * 1.24);
    vec3 gold_gleam = mix(vec3(1.00, 0.918, 0.627), vec3(1.00, 0.98, 0.86), gold_crest);
    paint.rgb += gold_gleam * shoulder * is_gold_leaf * opaque_core * (gold_band * (0.22 + 0.28 * surge) + gold_crest * (0.28 + 0.30 * surge));

    // 2. Internal Translucent Tiffany Stained-Glass Jewel Refraction strictly inside colored glass facets
    vec2 rot_p = vec2(px.x * 0.707 - px.y * 0.707, px.x * 0.707 + px.y * 0.707);
    float ca = abs(vnoise(rot_p * 0.022 + vec2(-raw_t * 0.52, raw_t * 0.24)) - 0.5);
    float cb = abs(vnoise(rot_p * 0.030 + vec2(raw_t * 0.38, -raw_t * 0.42) + vec2(4.3, 7.1)) - 0.5);
    float glass_caustic = 1.0 - smoothstep(0.02, 0.16, min(ca, cb));
    float facet_wave = 0.5 + 0.5 * sin(rot_p.x * 0.020 - raw_t * 1.45 + sin(rot_p.y * 0.024 + raw_t * 0.75) * 1.15);
    float jewel_glint = (smoothstep(0.60, 0.95, facet_wave) * 0.62 + glass_caustic * 0.52) * is_jewel * opaque_core;
    float jewel_breath = 0.80 + 0.20 * sin(raw_t * 1.95 + px.x * 0.010 - px.y * 0.008);
    vec3 prism_col = maximalist_jewel_prism(px.x * 0.0024 + px.y * 0.0020 - raw_t * 0.14);
    vec3 native_jewel = vec3(0.95, 0.28, 0.42) * is_ruby + vec3(0.20, 0.90, 0.66) * is_emerald
                      + vec3(0.32, 0.64, 0.98) * is_sapphire + vec3(0.76, 0.38, 0.94) * is_amethyst;
    vec3 jewel_lit = mix(native_jewel, prism_col, 0.30);
    paint.rgb += jewel_lit * shoulder * (jewel_glint * (0.26 + 0.32 * surge) + is_jewel * opaque_core * jewel_breath * (0.09 + 0.14 * surge));

    // 3. Delicate manuscript micro-pinpoint 4-point gold-leaf sparkles on bright filigree ridges & glass crowns
    vec2 sp_px = px + vec2(-raw_t * 5.8, sin(px.x * 0.012 + raw_t * 0.62) * 4.0);
    vec2 s_cell = floor(sp_px / 52.0);
    vec2 s_local = fract(sp_px / 52.0) - 0.5;
    float s_rnd = hash21(s_cell + vec2(13.7, 29.3));
    if (s_rnd > 0.76) {
        vec2 s_jit = (vec2(hash21(s_cell + 19.1), hash21(s_cell + 37.7)) - 0.5) * 0.48;
        vec2 sd_v = s_local - s_jit;
        float sh = exp(-abs(sd_v.y) * 52.0) * exp(-abs(sd_v.x) * 11.0);
        float sv = exp(-abs(sd_v.x) * 52.0) * exp(-abs(sd_v.y) * 11.0);
        float sc = exp(-length(sd_v) * 26.0);
        float twinkle = smoothstep(0.38, 0.88, 0.5 + 0.5 * sin(raw_t * 3.4 + s_rnd * 25.13));
        float spark = (sh + sv + sc * 0.60) * twinkle * clamp(is_gold_leaf + is_jewel * 0.75, 0.0, 1.0) * opaque_core;
        vec3 sp_col = mix(vec3(1.00, 0.94, 0.70), prism_col, is_jewel * 0.32);
        paint.rgb += sp_col * shoulder * spark * (0.48 + 0.42 * surge);
    }

    // 4. Slender pale-gold filigree & translucent stained-glass caustic surge sweep when Boss casts!
    if (surge > 0.001) {
        float surge_phase = px.x * 0.015 - raw_t * 4.2 + sin(px.y * 0.022 + raw_t * 1.35) * 1.7;
        float surge_band = smoothstep(0.42, 0.82, sin(surge_phase));
        float gold_edge = smoothstep(0.84, 0.97, sin(surge_phase + 0.14));
        vec3 surge_prism = maximalist_jewel_prism(px.x * 0.0040 - raw_t * 0.42);
        vec3 surge_col = mix(paint.rgb + surge_prism * shoulder * 0.45, vec3(1.00, 0.918, 0.627), 0.35 + 0.55 * gold_edge);
        paint.rgb = mix(paint.rgb, surge_col, surge_band * ink_keep * opaque_core * surge * 0.34);
    }

    paint.rgb = apply_yiq_hue(paint.rgb, hue_h);
    paint.rgb = clamp(paint.rgb * tint, vec3(0.0), vec3(1.0));
    return paint;
}

// Pure-value Stepped ANSI BBS CRT Phosphor Skin Shader (ZERO sampler args! ZERO UV warp/smear!)
// Keeps every V2 calligraphic Page 7 'ascii' character 100% razor-sharp while animating:
// Sculpted Multi-Color ANSI BBS Retro Character-Art Whale Skin Shader (style_motion_mode == 6.0):
//   - Matches baked 10x14px ANSI cell grid exactly (ZERO sub-cell moiré beating & ZERO redundant scanlines!)
//   - Seamless local-space (`lpos`) head-to-tail multi-harmonic neural pulse sweeping across ALL Spine parts
//   - Phosphor crown rim-glow & 12 FPS cell-quantized crystal twinkles preserving sculpted ANSI volume!
vec4 shade_ascii_skin(
    vec4 base,
    vec2 uv,
    vec2 px,
    vec2 lpos,
    float raw_t,
    float surge,
    vec3 tint,
    float hue_h
) {
    float opaque_core = smoothstep(0.88, 0.99, base.a);
    float rim_edge = smoothstep(0.18, 0.72, base.a) * (1.0 - smoothstep(0.82, 0.98, base.a));
    float qt = floor(raw_t * 12.0) / 12.0;
    float frame_idx = floor(qt * 12.0);
    float fast_idx = floor(raw_t * 24.0);

    vec4 paint = base;
    float luma = dot(paint.rgb, vec3(0.299, 0.587, 0.114));
    // Sculpted ANSI whale has luminous colored cell fills + bright foreground glyphs:
    // keep cell-fill volume rich (NO void-cavity crushing!) and target bright glyph strokes for phosphor energy!
    float glyph_ink = smoothstep(0.14, 0.42, luma) * opaque_core;
    float crest_ink = smoothstep(0.38, 0.72, luma) * glyph_ink;
    vec3 shoulder = max(vec3(1.0) - paint.rgb * 0.46, vec3(0.22));

    // Exact 10x14px whale ANSI glyph-cell coordinates matching build_ascii_assets.py!
    vec2 cell_coord = px / vec2(10.0, 14.0);
    vec2 cell_id = floor(cell_coord);
    vec2 cell_local = fract(cell_coord);
    float cell_seed = hash21(cell_id + vec2(3.1, 17.9));
    float cell_rnd = hash21(cell_id + vec2(frame_idx * 0.37, 13.7));
    float cell_breath = 0.96 + 0.04 * sin(qt * 12.0 + cell_rnd * TAU);

    // Subtle phosphor cell vitality (single scanline pass belongs cleanly to CRT post-FX!)
    paint.rgb *= mix(1.0, cell_breath, opaque_core);

    // Seamless normalized creature-local coordinates (snout -> tail, crown -> belly across ALL Spine parts!)
    vec2 body_uv = vec2(lpos.x / 920.0 + 0.5, lpos.y / 480.0 + 0.5);

    // 1. Anatomical multi-color ANSI zone detection (cyan dorsal, golden belly/eye/jaw, magenta/emerald accents)
    float is_cyan_g = smoothstep(0.06, 0.24, max(paint.g, paint.b) - paint.r * 0.70) * opaque_core;
    float is_gold_g = smoothstep(0.08, 0.24, paint.r - paint.b) * smoothstep(0.05, 0.18, paint.g - paint.b) * opaque_core;
    float is_magenta_g = smoothstep(0.08, 0.22, min(paint.r, paint.b) - paint.g * 0.84) * opaque_core;
    float is_emerald_g = smoothstep(0.07, 0.22, paint.g - paint.r * 0.84) * smoothstep(0.04, 0.18, paint.g - paint.b * 0.80) * opaque_core;

    vec3 ansi_cyan = vec3(0.133, 0.949, 1.000);
    vec3 ansi_emerald = vec3(0.212, 0.965, 0.620);
    vec3 ansi_gold = vec3(1.000, 0.855, 0.337);
    vec3 ansi_magenta = vec3(1.000, 0.298, 0.816);
    vec3 ice_white = vec3(0.957, 0.996, 1.000);
    vec3 warm_gold = vec3(1.000, 0.941, 0.620);
    vec3 amber_crest = vec3(1.000, 0.710, 0.260);

    vec3 phosphor_zone = ansi_cyan * is_cyan_g
                       + ansi_gold * is_gold_g
                       + ansi_magenta * is_magenta_g
                       + ansi_emerald * is_emerald_g;
    float zone_sum = clamp(is_cyan_g + is_gold_g + is_magenta_g + is_emerald_g, 0.0, 1.0);
    vec3 fallback_col = mix(ansi_cyan, ansi_emerald, 0.5 + 0.5 * sin(body_uv.x * 10.0 - raw_t * 2.4));
    vec3 wake_tint = mix(fallback_col * opaque_core, phosphor_zone, zone_sum);
    vec3 crest_shimmer_col = mix(
        mix(ansi_cyan, ice_white, 0.72),
        mix(amber_crest, warm_gold, 0.78),
        clamp(is_gold_g * 1.25, 0.0, 1.0)
    );
    crest_shimmer_col = mix(crest_shimmer_col, mix(ansi_emerald, ice_white, 0.52), is_emerald_g * 0.65);

    // 2. Seamless local-space snout-to-tail multi-harmonic neural pulse wave!
    float warp_y = sin(body_uv.y * 14.0 - raw_t * 1.35) * 0.045;
    float sweep1 = fract((body_uv.x + warp_y) * 1.25 - raw_t * 0.42);
    float h1_u = (sweep1 - 0.5) * 5.2;
    float harm1 = exp(-(h1_u * h1_u));
    float sweep2 = fract((body_uv.x - warp_y * 0.8) * 2.60 - raw_t * 0.78);
    float h2_b = max(0.5 + 0.5 * cos((sweep2 - 0.5) * TAU), 0.0);
    float harm2 = h2_b * h2_b * h2_b;
    float harm3 = 0.5 + 0.5 * sin(body_uv.x * 12.0 - raw_t * 2.25 + cos(body_uv.y * 12.0 + raw_t * 1.1) * 0.85);
    float neural_pulse = clamp(harm1 * 0.62 + harm2 * 0.34 + harm3 * 0.14, 0.0, 1.0);

    vec3 neural_col = mix(wake_tint, crest_shimmer_col, 0.36 * harm1 + 0.18 * harm2);
    paint.rgb += wake_tint * shoulder * glyph_ink * 0.09;
    paint.rgb += neural_col * shoulder * glyph_ink * neural_pulse * (0.30 + 0.24 * surge);
    paint.rgb += wake_tint * shoulder * opaque_core * harm1 * (0.055 + 0.040 * surge);

    // Crisp luminous phosphor silhouette rim-light so the whale pops against every corridor arch!
    paint.rgb += mix(ansi_cyan, warm_gold, is_gold_g * 0.75) * shoulder * rim_edge * (0.34 + 0.22 * harm1 + 0.25 * surge);

    // 3. Living 12 FPS cell-quantized phosphor cursor ripples + contour-crest crystal twinkles
    float row_swirl = sin(cell_id.y * 0.24 + qt * 0.85) * 3.8;
    float row_seed = hash21(vec2(floor(cell_id.y * 0.5), 11.7));
    float stream_p = fract((cell_id.x + row_swirl) * 0.036 - qt * 0.46 + row_seed * 0.72);
    float cursor_head = step(0.928, stream_p) * glyph_ink;
    float stream_wake = smoothstep(0.50, 0.928, stream_p) * (1.0 - step(0.928, stream_p)) * glyph_ink;

    float spark_rnd = hash21(cell_id + vec2(frame_idx * 0.73, 19.7));
    float live_spark = step(0.968, spark_rnd) * glyph_ink;
    float crest_osc = smoothstep(0.58, 0.96, 0.5 + 0.5 * sin(qt * 8.2 + cell_seed * TAU));
    float crest_twinkle = (step(0.908, spark_rnd) * 0.80 + crest_osc * 0.42) * crest_ink;

    paint.rgb += wake_tint * shoulder * (stream_wake * 0.16 + 0.12 * surge * glyph_ink);
    paint.rgb += crest_shimmer_col * shoulder * (cursor_head * (0.34 + 0.26 * surge) + live_spark * (0.26 + 0.20 * surge));
    paint.rgb += crest_shimmer_col * shoulder * crest_twinkle * (0.30 + 0.20 * surge);

    // 4. Delicate downward electron-beam phosphor sweep in seamless local_pos space
    float beam_d = fract(body_uv.y * 1.45 - raw_t * 0.32) - 0.5;
    float beam_bar = exp(-(beam_d * beam_d) * 95.0) * glyph_ink;
    paint.rgb += mix(ansi_cyan, warm_gold, is_gold_g * 0.65) * shoulder * beam_bar * (0.14 + 0.20 * surge);

    // 5. Crisp sub-cell phosphor fringe (aligned to 10x14 cell!) & surge response
    float sub_l = 1.0 - smoothstep(0.0, 0.26, cell_local.x);
    float sub_r = smoothstep(0.74, 1.0, cell_local.x);
    vec3 sub_fringe = vec3(1.00, 0.28, 0.68) * sub_l + vec3(0.14, 0.95, 1.00) * sub_r;
    paint.rgb += sub_fringe * shoulder * glyph_ink * (0.032 + 0.28 * surge);

    if (surge > 0.001) {
        float flicker_rnd = hash21(cell_id + vec2(fast_idx * 0.47, 5.3));
        float row_flicker = step(0.88, hash21(vec2(cell_id.y, fast_idx * 0.31)));
        paint.rgb *= 1.0 - row_flicker * opaque_core * surge * 0.12;
        paint.rgb += crest_shimmer_col * shoulder * step(0.85, flicker_rnd) * glyph_ink * surge * 0.32;

        float row_band_d = fract(body_uv.y * 2.2 - qt * 1.35) - 0.5;
        float scan_surge = exp(-(row_band_d * row_band_d) * 76.0) * glyph_ink;
        float tier = fract(cell_id.y * 0.31 + frame_idx * 0.17);
        vec3 surge_col = tier < 0.34 ? ansi_cyan : (tier < 0.68 ? ansi_emerald : ansi_gold);
        surge_col = mix(surge_col, warm_gold, is_gold_g * 0.60);
        paint.rgb = mix(paint.rgb, clamp(paint.rgb + surge_col * shoulder * 0.68, vec3(0.0), vec3(1.0)), scan_surge * surge * 0.68);
    }

    paint.rgb = apply_yiq_hue(paint.rgb, hue_h);
    paint.rgb = clamp(paint.rgb * tint, vec3(0.0), vec3(1.0));
    return paint;
}

vec2 compute_starry_duv(vec4 base, vec2 px, float t, float starry, float surge, vec2 texel) {
    float base_luma = dot(base.rgb, vec3(0.299, 0.587, 0.114));
    float interior = smoothstep(0.14, 0.22, base_luma);
    float opaque_core = smoothstep(0.92, 0.99, base.a);
    float flow_phase = px.x * 0.022 - t * 1.35 + sin(px.y * 0.036 + t * 0.65) * 1.45;
    float adv_amp = (0.90 + 0.50 * starry + 0.45 * surge) * interior * opaque_core;
    return vec2(cos(flow_phase * 0.72), sin(flow_phase)) * adv_amp * texel;
}

// Pure-value Smooth Flowing Van Gogh Starry Night Impasto Skin Shader (no sampler args!)
vec4 shade_starry_skin(
    vec4 base,
    vec4 advected,
    vec2 px,
    float t,
    float starry,
    float surge,
    vec3 tint,
    float hue_h
) {
    float base_luma = dot(base.rgb, vec3(0.299, 0.587, 0.114));
    float interior = smoothstep(0.14, 0.22, base_luma);
    float opaque_core = smoothstep(0.92, 0.99, base.a);
    float adv_luma = dot(advected.rgb, vec3(0.299, 0.587, 0.114));
    float adv_ok = interior * opaque_core
                 * smoothstep(0.15, 0.23, adv_luma)
                 * smoothstep(0.94, 0.99, advected.a);

    vec4 paint = base;
    paint.rgb = mix(base.rgb, advected.rgb, adv_ok * (0.55 + 0.25 * starry));

    float luma = dot(paint.rgb, vec3(0.299, 0.587, 0.114));
    float paint_keep = smoothstep(0.14, 0.22, luma);
    float is_cobalt = smoothstep(0.05, 0.18, paint.b - paint.r)
                    * smoothstep(0.18, 0.34, paint.b) * paint_keep;
    float is_gold = smoothstep(0.08, 0.22, paint.r - paint.b)
                  * smoothstep(0.30, 0.54, paint.g) * paint_keep;
    float is_crimson = smoothstep(0.14, 0.28, paint.r - paint.g)
                     * smoothstep(0.12, 0.26, paint.r - paint.b) * paint_keep;
    float is_chalk = smoothstep(0.68, 0.86, luma)
                   * (1.0 - smoothstep(0.20, 0.36, abs(paint.r - paint.b))) * paint_keep;

    float raw_wave = 0.5 + 0.5 * sin(px.x * 0.017 - t * 1.65 + sin(px.y * 0.028 - t * 0.55) * 1.85);
    float gouache_step = smoothstep(0.54, 0.62, raw_wave) * 0.55
                       + smoothstep(0.78, 0.86, raw_wave) * 0.45;
    float shimmer_amt = (0.11 + 0.11 * starry) * gouache_step;
    paint.rgb = mix(paint.rgb, vec3(0.34, 0.60, 0.88), is_cobalt * shimmer_amt);
    paint.rgb = mix(paint.rgb, vec3(0.95, 0.81, 0.44), is_gold * shimmer_amt * 1.15);
    paint.rgb = mix(paint.rgb, vec3(0.86, 0.45, 0.29), is_crimson * shimmer_amt * 0.90);

    if (starry > 0.001) {
        float star_pulse = 0.5 + 0.5 * sin(t * 2.35 - px.x * 0.009 + px.y * 0.011);
        float q_pulse = smoothstep(0.35, 0.55, star_pulse) * 0.55 + smoothstep(0.72, 0.88, star_pulse) * 0.45;
        vec3 warm_starlight = vec3(0.97, 0.86, 0.54);
        paint.rgb = mix(paint.rgb, warm_starlight, (is_gold * 0.22 + is_chalk * 0.28) * starry * (0.45 + 0.55 * q_pulse));

        vec2 drift_px = px + vec2(-t * 16.0, sin(px.x * 0.014 + t * 0.9) * 9.0);
        vec2 cell = floor(drift_px / 34.0);
        vec2 local = fract(drift_px / 34.0) - 0.5;
        float rnd = hash21(cell);
        vec2 jitter = (vec2(hash21(cell + 17.3), hash21(cell + 31.7)) - 0.5) * 0.56;
        float dist = length(local - jitter);
        float twinkle = smoothstep(0.30, 0.72, 0.5 + 0.5 * sin(t * 3.1 + rnd * 18.85));
        float mote = step(0.68, rnd) * (1.0 - smoothstep(0.05, 0.11, dist)) * twinkle;
        vec3 mote_col = mix(vec3(0.94, 0.88, 0.68), vec3(0.78, 0.88, 0.98), step(0.86, rnd));
        paint.rgb = mix(paint.rgb, mote_col, mote * is_cobalt * opaque_core * starry * 0.85);
    }

    if (surge > 0.001) {
        float crest_wave = sin(px.x * 0.013 - t * 4.4 + sin(px.y * 0.024 + t * 1.4) * 2.1);
        float broad_band = smoothstep(0.18, 0.34, crest_wave);
        float core_ridge = smoothstep(0.68, 0.78, crest_wave);
        vec3 cyan_wash = mix(vec3(0.30, 0.66, 0.94), vec3(0.98, 0.84, 0.46), is_gold);
        vec3 star_ridge = vec3(0.99, 0.93, 0.68);
        paint.rgb = mix(paint.rgb, cyan_wash, broad_band * (1.0 - core_ridge) * paint_keep * surge * 0.38);
        paint.rgb = mix(paint.rgb, star_ridge, core_ridge * paint_keep * surge * 0.52);
    }

    paint.rgb = apply_yiq_hue(paint.rgb, hue_h);
    paint.rgb = clamp(paint.rgb * tint, vec3(0.0), vec3(1.0));
    return paint;
}

// Faceted torn-paper SDF in whale-local space (matches the corridor torn-paper wave craft!)
float eval_whale_tear_sd(vec2 shaped, float wp_live) {
    float r = length(shaped);
    float ang = atan(shaped.y, shaped.x);

    // 1. 10-sided crisp polygonal paper-sheet tabs protruding asymmetrically from the chest core
    float tab_f = (ang + PI) * (10.0 / TAU);
    float tab_i = floor(tab_f);
    float tab_frac = fract(tab_f);
    float h0 = hash21(vec2(tab_i, 6.1));
    float h1 = hash21(vec2(mod(tab_i + 1.0, 10.0), 6.1));
    float facet = (mix(h0, h1, clamp(tab_frac * 1.18 - 0.09, 0.0, 1.0)) - 0.5) * 0.11;

    // 2. Staggered tilted clipping patch cells snapping across the whale's torso & wings
    vec2 rot_p = vec2(shaped.x * 0.93 - shaped.y * 0.37, shaped.x * 0.37 + shaped.y * 0.93);
    vec2 patch_id = floor(rot_p * vec2(7.5, 6.5));
    float patch_lag = (hash21(patch_id + vec2(14.3, 8.7)) - 0.5) * 0.068;

    // 3. Sharp jagged fibrous cotton-paper tear teeth
    float n1 = abs(vnoise(shaped * 18.0 + vec2(3.1, 7.4)) - 0.5) * 2.0;
    float n2 = abs(vnoise(shaped * 48.0 + vec2(9.2, 2.8)) - 0.5) * 2.0;
    float deckle = (n1 - 0.5) * 0.036 + (n2 - 0.5) * 0.018;

    float front = wp_live * 1.14;
    return r - (front + facet + patch_lag + deckle);
}

// Matte 4-material Victorian scrapbook collar right on the whale's transforming seam
vec3 sample_whale_scrapbook_collar(vec2 shaped, float ang, float sd_inner, float frame_idx) {
    float seg_f = (ang + PI) * (12.0 / TAU) + (vnoise(shaped * 11.0) - 0.5) * 0.45;
    float seg_id = floor(seg_f);
    float pick = mod(seg_id + floor(hash21(vec2(seg_id, 9.7)) * 4.0), 4.0);
    float grain = (hash21(floor(shaped * 320.0) + vec2(frame_idx * 13.7, frame_idx * 5.9)) - 0.5) * 0.07;

    vec3 swatch;
    if (pick < 0.5) {
        swatch = vec3(0.86, 0.79, 0.64);
        float rule = smoothstep(0.76, 0.96, abs(sin(shaped.y * 135.0 + shaped.x * 14.0)));
        swatch = mix(swatch, vec3(0.54, 0.46, 0.34), rule * 0.45);
    } else if (pick < 1.5) {
        swatch = vec3(0.49, 0.15, 0.17);
        float weave = step(0.32, sin(shaped.x * 220.0) * sin(shaped.y * 220.0));
        swatch += vec3(0.08, 0.03, 0.03) * weave;
        float stitch = step(0.0, sin((shaped.x + shaped.y) * 145.0)) * (1.0 - smoothstep(0.004, 0.011, abs(sd_inner + 0.020)));
        swatch = mix(swatch, vec3(0.92, 0.86, 0.72), stitch * 0.85);
    } else if (pick < 2.5) {
        swatch = vec3(0.13, 0.19, 0.30);
        vec2 sc = floor(shaped * 84.0);
        float star = step(0.86, hash21(sc + vec2(4.1, 7.9)));
        swatch = mix(swatch, vec3(0.91, 0.80, 0.50), star * 0.88);
    } else {
        swatch = vec3(0.76, 0.64, 0.46);
        float dot_p = step(0.42, sin(shaped.x * 175.0) * sin(shaped.y * 175.0));
        swatch = mix(swatch, vec3(0.30, 0.23, 0.16), dot_p * 0.38);
    }
    return clamp(swatch + vec3(grain, grain * 0.9, grain * 0.75), vec3(0.0), vec3(1.0));
}

// Sharp angular Synthetic Cubism polygonal prism frontier SDF in whale-local space!
// Produces crisp faceted geometric shard planes breaking outward from the Boss chest core.
float eval_whale_picasso_prism_sd(vec2 shaped, float wp_live) {
    float r = length(shaped);
    float ang = atan(shaped.y, shaped.x);

    // 1. 9-sided crisp polygonal crystalline shard perimeter (angular faceted peaks, NOT round circles!)
    float sec_f = (ang + PI) * (9.0 / TAU);
    float sec_i = floor(sec_f);
    float sec_frac = fract(sec_f);
    float h0 = hash21(vec2(sec_i, 12.7));
    float h1 = hash21(vec2(mod(sec_i + 1.0, 9.0), 12.7));
    // Crisp straight-edge polygonal peak interpolation!
    float poly_ridge = (mix(h0, h1, sec_frac) - 0.5) * 0.15;

    // 2. Rotated triangular cubist prism cells snapping forward in stepped geometric planes!
    vec2 rp = vec2(shaped.x * 0.866 - shaped.y * 0.50, shaped.x * 0.50 + shaped.y * 0.866);
    vec2 tri_cell = floor(rp * vec2(6.5, 6.5));
    vec2 tri_f = fract(rp * vec2(6.5, 6.5));
    float tri_half = step(tri_f.x + tri_f.y, 1.0);
    float shard_lag = (hash21(tri_cell + vec2(tri_half * 19.3, 4.7)) - 0.5) * 0.105;

    float front = wp_live * 1.16;
    return r - (front + poly_ridge + shard_lag);
}

// Bold Synthetic Cubism geometric shard collar (terracotta, cadmium yellow, cobalt, viridian, ivory + charcoal lines!)
vec3 sample_whale_picasso_collar(vec2 shaped, float ang, float sd_rel, float frame_idx) {
    vec2 rp = vec2(shaped.x * 0.866 - shaped.y * 0.50, shaped.x * 0.50 + shaped.y * 0.866) * 14.0;
    vec2 cell = floor(rp);
    vec2 f = fract(rp);
    float tri_id = step(f.x + f.y, 1.0);
    float seg = floor((ang + PI) * (14.0 / TAU));
    float pick = mod(seg + floor(hash21(cell + vec2(tri_id * 11.7, 3.1)) * 5.0), 5.0);

    vec3 col;
    if (pick < 0.5) {
        col = vec3(0.84, 0.28, 0.16); // Terracotta vermilion
    } else if (pick < 1.5) {
        col = vec3(0.93, 0.72, 0.20); // Cadmium yellow
    } else if (pick < 2.5) {
        col = vec3(0.14, 0.36, 0.70); // Cobalt blue
    } else if (pick < 3.5) {
        col = vec3(0.12, 0.48, 0.44); // Viridian teal
    } else {
        col = vec3(0.94, 0.89, 0.77); // Warm ivory canvas
    }

    // Crisp charcoal-black architectural partition lines along triangle & cell diagonals!
    float d_diag = abs((f.x + f.y) - 1.0);
    float d_edge = min(min(f.x, 1.0 - f.x), min(f.y, 1.0 - f.y));
    float charcoal_line = 1.0 - smoothstep(0.04, 0.095, min(d_diag * 0.707, d_edge));
    float linen = (hash21(floor(shaped * 320.0) + vec2(frame_idx * 9.1, 4.3)) - 0.5) * 0.045;
    col = mix(col + vec3(linen), vec3(0.08, 0.09, 0.11), charcoal_line * 0.92);
    return clamp(col, vec3(0.0), vec3(1.0));
}

// Smooth 60 FPS Capillary Xuan-Paper Ink-Bleed SDF in whale-local space:
// Combines a 5-lobe organic cloud bloom, mid-freq capillary ink fingers, and fine mulberry paper fiber veins.
float eval_whale_inkwash_bleed_sd(vec2 shaped, float wp) {
    float r = length(shaped);
    float ang = atan(shaped.y, shaped.x);
    vec2 rdir = shaped / max(r, 0.0001);

    float bloom = sin(ang * 5.0 + wp * 3.6) * 0.052
                + cos(ang * 3.0 - wp * 2.4 + 1.15) * 0.032;
    float fingers = (vnoise(shaped * 10.5 - rdir * wp * 2.5 + vec2(3.7, 8.1)) - 0.5) * 0.115;
    float veins = (vnoise(shaped * 32.0 + vec2(shaped.y * 8.0, -shaped.x * 6.5) - rdir * wp * 4.0) - 0.5) * 0.048;
    float fibers = (vnoise(shaped * vec2(64.0, 18.0)) - 0.5) * 0.018
                 + (vnoise(shaped * vec2(18.0, 64.0)) - 0.5) * 0.016;

    float front = wp * 1.18;
    return r - (front + bloom + fingers + veins + fibers);
}

// Smooth 60 FPS Frutiger Aero Soap-Bubble & Liquid-Refraction SDF in whale-local space:
// Combines buoyant 6-lobe soap-bubble swell, coalescing micro-bubble scallops, and silky aquatic ripples!
float eval_whale_aero_bubble_sd(vec2 shaped, float wp) {
    float r = length(shaped);
    float ang = atan(shaped.y, shaped.x);
    vec2 rdir = shaped / max(r, 0.0001);

    float swell = sin(ang * 6.0 + wp * 4.2) * 0.042
                + cos(ang * 4.0 - wp * 3.1 + 0.85) * 0.026
                + sin(ang * 9.0 + wp * 5.8 - 1.20) * 0.013;
    float scallops = (vnoise(shaped * 8.5 - rdir * wp * 2.2 + vec2(2.7, 6.1)) - 0.5) * 0.082;
    float ripples = (vnoise(shaped * 24.0 + vec2(shaped.y * 5.2, -shaped.x * 4.6) - rdir * wp * 3.6) - 0.5) * 0.032;

    float front = wp * 1.18;
    return r - (front + swell + scallops + ripples);
}

// Smooth 60 FPS Maximalist 8-Fold Gothic Rose-Window Kaleidoscope & Gold-Leaf SDF in whale-local space:
// Ornate 8-fold scalloped Gothic rose-window perimeter (cos(8*ang) + 0.45*cos(16*ang)) with cusped arches!
float eval_whale_maximalist_kaleidoscope_sd(vec2 shaped, float wp) {
    float r = length(shaped);
    float ang = atan(shaped.y, shaped.x);
    float spin_ang = ang + wp * 0.58;

    float rosette = (cos(8.0 * spin_ang) + 0.45 * cos(16.0 * spin_ang)) * 0.044;
    float cusps = abs(sin(8.0 * spin_ang)) * 0.016;
    float filigree_n = (vnoise(shaped * 16.0 - vec2(wp * 2.2, 0.0)) - 0.5) * 0.022;

    float front = wp * 1.18;
    return r - (front + rosette + cusps + filigree_n);
}

// Fine Character-Row / Column Stepped ANSI Scanline Compilation SDF in whale-local space:
// Advances in crisp character-cell stair-steps with terminal scanline & column-block stagger.
float eval_whale_ascii_compile_sd(vec2 shaped, float wp_live) {
    vec2 grid = vec2(108.0, 62.0);
    vec2 cell = floor(shaped * grid);
    vec2 q_shaped = (cell + 0.5) / grid;
    float r_q = length(q_shaped);
    float cell_lag = (hash21(cell + vec2(7.3, 19.1)) - 0.5) * 0.024;
    float block_lag = (hash21(vec2(floor(cell.x * 0.25), cell.y)) - 0.5) * 0.022;
    float row_lag = (hash21(vec2(cell.y, 4.3)) - 0.5) * 0.042;
    float front = wp_live * 1.18;
    return r_q - (front + cell_lag + block_lag + row_lag);
}

void vertex() {
    modulate_color = COLOR;
    local_pos = VERTEX;
}

void fragment() {
    float clock_t = (time_sec >= 0.0 ? time_sec : TIME);
    float raw_t = clock_t * flow_speed;
    vec2 px = UV / TEXTURE_PIXEL_SIZE;

    vec4 cur_base = texture(TEXTURE, UV);
    vec4 next_col;
    if (style_motion_mode > 5.5) {
        next_col = shade_ascii_skin(cur_base, UV, px, local_pos, raw_t, paint_surge, style_tint, h);
    } else if (style_motion_mode > 4.5) {
        vec2 m_duv = compute_maximalist_duv(cur_base, px, raw_t, paint_surge, TEXTURE_PIXEL_SIZE);
        next_col = shade_maximalist_skin(cur_base, texture(TEXTURE, UV + m_duv), px, raw_t, paint_surge, style_tint, h);
    } else if (style_motion_mode > 3.5) {
        vec2 a_duv = compute_aero_duv(cur_base, px, raw_t, paint_surge, TEXTURE_PIXEL_SIZE);
        next_col = shade_aero_skin(cur_base, texture(TEXTURE, UV + a_duv), px, raw_t, paint_surge, style_tint, h);
    } else if (style_motion_mode > 2.5) {
        vec2 i_duv = compute_inkwash_duv(cur_base, px, raw_t, paint_surge, TEXTURE_PIXEL_SIZE);
        next_col = shade_inkwash_skin(cur_base, texture(TEXTURE, UV + i_duv), px, raw_t, paint_surge, style_tint, h);
    } else if (style_motion_mode > 1.5) {
        vec2 p_duv = compute_picasso_duv(cur_base, px, raw_t, paint_surge, TEXTURE_PIXEL_SIZE);
        next_col = shade_picasso_skin(cur_base, texture(TEXTURE, UV + p_duv), px, raw_t, paint_surge, style_tint, h);
    } else if (style_motion_mode > 0.5) {
        vec2 c_duv = compute_collage_duv(cur_base.a, raw_t, paint_surge, TEXTURE_PIXEL_SIZE);
        next_col = shade_collage_skin(cur_base, texture(TEXTURE, UV + c_duv), px, raw_t, paint_surge, style_tint, h);
    } else {
        vec2 s_duv = compute_starry_duv(cur_base, px, raw_t, starry_intensity, paint_surge, TEXTURE_PIXEL_SIZE);
        next_col = shade_starry_skin(cur_base, texture(TEXTURE, UV + s_duv), px, raw_t, starry_intensity, paint_surge, style_tint, h);
    }

    // Fast path when no inside-out body form morph is active
    if (morph_active <= 0.005 || prev_skin_has_tex <= 0.5) {
        COLOR = next_col * modulate_color;
    } else {
        float wp = clamp(morph_progress, 0.0, 1.0);
        vec2 rel = (local_pos - morph_origin) / max(morph_max_radius, 1.0);
        vec2 shaped = vec2(rel.x * 0.88, rel.y * 1.12);
        float ang = atan(shaped.y, shaped.x);
        float wave_env = smoothstep(0.0, 0.05, wp) * (1.0 - smoothstep(0.92, 1.0, wp)) * morph_active;

        float raw_t_prev = clock_t * prev_flow_speed;
        vec4 prev_base = texture(prev_skin_tex, UV);
        vec4 prev_col;
        if (prev_motion_mode > 5.5) {
            prev_col = shade_ascii_skin(prev_base, UV, px, local_pos, raw_t_prev, paint_surge, prev_style_tint, h);
        } else if (prev_motion_mode > 4.5) {
            vec2 pm_duv = compute_maximalist_duv(prev_base, px, raw_t_prev, paint_surge, TEXTURE_PIXEL_SIZE);
            prev_col = shade_maximalist_skin(prev_base, texture(prev_skin_tex, UV + pm_duv), px, raw_t_prev, paint_surge, prev_style_tint, h);
        } else if (prev_motion_mode > 3.5) {
            vec2 pa_duv = compute_aero_duv(prev_base, px, raw_t_prev, paint_surge, TEXTURE_PIXEL_SIZE);
            prev_col = shade_aero_skin(prev_base, texture(prev_skin_tex, UV + pa_duv), px, raw_t_prev, paint_surge, prev_style_tint, h);
        } else if (prev_motion_mode > 2.5) {
            vec2 pi_duv = compute_inkwash_duv(prev_base, px, raw_t_prev, paint_surge, TEXTURE_PIXEL_SIZE);
            prev_col = shade_inkwash_skin(prev_base, texture(prev_skin_tex, UV + pi_duv), px, raw_t_prev, paint_surge, prev_style_tint, h);
        } else if (prev_motion_mode > 1.5) {
            vec2 pp_duv = compute_picasso_duv(prev_base, px, raw_t_prev, paint_surge, TEXTURE_PIXEL_SIZE);
            prev_col = shade_picasso_skin(prev_base, texture(prev_skin_tex, UV + pp_duv), px, raw_t_prev, paint_surge, prev_style_tint, h);
        } else if (prev_motion_mode > 0.5) {
            vec2 pc_duv = compute_collage_duv(prev_base.a, raw_t_prev, paint_surge, TEXTURE_PIXEL_SIZE);
            prev_col = shade_collage_skin(prev_base, texture(prev_skin_tex, UV + pc_duv), px, raw_t_prev, paint_surge, prev_style_tint, h);
        } else {
            vec2 ps_duv = compute_starry_duv(prev_base, px, raw_t_prev, starry_intensity, paint_surge, TEXTURE_PIXEL_SIZE);
            prev_col = shade_starry_skin(prev_base, texture(prev_skin_tex, UV + ps_duv), px, raw_t_prev, starry_intensity, paint_surge, prev_style_tint, h);
        }

        bool target_is_ascii = style_motion_mode > 5.5;
        bool prev_is_ascii = prev_motion_mode > 5.5;
        bool target_is_maximalist = style_motion_mode > 4.5 && style_motion_mode < 5.5;
        bool prev_is_maximalist = prev_motion_mode > 4.5 && prev_motion_mode < 5.5;
        bool target_is_aero = style_motion_mode > 3.5 && style_motion_mode < 4.5;
        bool prev_is_aero = prev_motion_mode > 3.5 && prev_motion_mode < 4.5;
        bool target_is_ink = style_motion_mode > 2.5 && style_motion_mode < 3.5;
        bool prev_is_ink = prev_motion_mode > 2.5 && prev_motion_mode < 3.5;
        bool target_is_picasso = style_motion_mode > 1.5 && style_motion_mode < 2.5;
        bool prev_is_picasso = prev_motion_mode > 1.5 && prev_motion_mode < 2.5;
        bool target_is_collage = style_motion_mode > 0.5 && style_motion_mode < 1.5;
        bool prev_is_collage = prev_motion_mode > 0.5 && prev_motion_mode < 1.5;
        bool use_ascii_wave = target_is_ascii || (style_motion_mode < 0.5 && prev_is_ascii);
        bool use_maximalist_wave = !use_ascii_wave && (target_is_maximalist || (style_motion_mode < 0.5 && prev_is_maximalist));
        bool use_aero_wave = !use_ascii_wave && !use_maximalist_wave && (target_is_aero || (style_motion_mode < 0.5 && prev_is_aero));
        bool use_inkwash_wave = !use_ascii_wave && !use_maximalist_wave && !use_aero_wave && (target_is_ink || (style_motion_mode < 0.5 && prev_is_ink));
        bool use_picasso_wave = !use_ascii_wave && !use_maximalist_wave && !use_aero_wave && !use_inkwash_wave && (target_is_picasso || (style_motion_mode < 0.5 && prev_is_picasso));
        bool use_collage_wave = !use_ascii_wave && !use_maximalist_wave && !use_aero_wave && !use_inkwash_wave && !use_picasso_wave && (target_is_collage || (style_motion_mode < 0.5 && prev_is_collage));

        if (use_ascii_wave) {
            float wp_live = mix(wp, floor(wp * 24.0) / 24.0, 0.34);
            float frame_idx = floor(clock_t * 14.0);
            float sd = eval_whale_ascii_compile_sd(shaped, wp_live);
            float target_mask = 1.0 - smoothstep(-0.0020, 0.0020, sd);
            vec4 out_col = mix(prev_col, next_col, target_mask);

            if (wave_env > 0.002 && out_col.a > 0.02) {
                float body_solid = smoothstep(0.10, 0.55, out_col.a);
                vec2 cell_id = floor(px / vec2(10.0, 14.0));
                float cell_rnd = hash21(cell_id + vec2(frame_idx * 0.41, 7.9));
                float spark_rnd = hash21(cell_id + vec2(frame_idx * 0.73, 23.7));
                float scan_slice = 0.52 + 0.48 * step(0.32, fract(px.y / 14.0));
                float scan_line = 0.80 + 0.20 * sin(px.y * 1.45 - clock_t * 18.0);
                float out_luma = dot(out_col.rgb, vec3(0.299, 0.587, 0.114));
                float glyph_ink = smoothstep(0.08, 0.28, out_luma);

                vec3 ansi_cyan = vec3(0.086, 0.933, 1.000);    // #16EEFF leading cyan frontier
                vec3 ansi_emerald = vec3(0.141, 1.000, 0.620); // #24FF9E mid compile emerald step
                vec3 ansi_gold = vec3(1.000, 0.831, 0.278);    // #FFD447 trailing terminal gold step
                vec3 ansi_ice = vec3(0.900, 0.996, 1.000);     // Crisp pinpoint spark crest
                vec3 shoulder = max(vec3(1.0) - out_col.rgb * 0.45, vec3(0.24));

                float cell_tier = fract(cell_rnd * 3.7 + frame_idx * 0.19);
                vec3 spark_col = cell_tier < 0.36 ? ansi_cyan : (cell_tier < 0.72 ? ansi_emerald : ansi_gold);

                if (target_is_ascii) {
                    // 1. Crisp pre-compile scanline dim & isolated cursor ticks directly ahead of frontier
                    float pre_band = step(0.001, sd) * (1.0 - step(0.024, sd)) * wave_env * body_solid;
                    float pre_tick = step(0.86, spark_rnd) * pre_band * scan_slice;
                    out_col.rgb *= 1.0 - pre_band * 0.26;
                    out_col.rgb += ansi_cyan * shoulder * pre_tick * 0.48;

                    // 2. Stepped Cyan -> Emerald -> Gold trailing compile wake strictly energizing glyph ink + pixel-block sparks!
                    float wake = step(-0.072, sd) * (1.0 - step(-0.010, sd)) * wave_env * body_solid;
                    float wake_t = clamp((-sd - 0.010) / 0.062, 0.0, 1.0);
                    vec3 wake_col = wake_t < 0.50
                        ? mix(ansi_cyan, ansi_emerald, wake_t * 2.0)
                        : mix(ansi_emerald, ansi_gold, (wake_t - 0.50) * 2.0);
                    float block_spark = step(0.79, spark_rnd) * scan_slice;
                    out_col.rgb += wake_col * shoulder * wake * glyph_ink * (0.58 + 0.20 * scan_line);
                    out_col.rgb += spark_col * shoulder * wake * block_spark * 0.56;

                    // 3. Razor-sharp quantized stepped terminal frontier (ZERO murky fog!)
                    float lead_step = step(-0.002, sd) * (1.0 - step(0.009, sd)) * wave_env * body_solid;
                    float core_step = step(-0.010, sd) * (1.0 - step(-0.002, sd)) * wave_env * body_solid;
                    vec3 front_col = mix(ansi_cyan, ansi_emerald, step(0.45, cell_rnd));
                    front_col = mix(front_col, ansi_gold, step(0.80, cell_rnd));
                    out_col.rgb = mix(out_col.rgb, clamp(out_col.rgb + front_col * shoulder * 0.84, vec3(0.0), vec3(1.0)), lead_step * scan_slice * 0.86);
                    out_col.rgb += mix(front_col, ansi_ice, step(0.70, spark_rnd) * 0.55) * shoulder * core_step * scan_slice * 0.72;
                } else {
                    // Exiting Ascii -> Painterly: crisp cyan -> emerald -> gold stepped compiler cells sweep outward!
                    float out_wake = step(0.010, sd) * (1.0 - step(0.068, sd)) * wave_env * body_solid;
                    float out_t = clamp((sd - 0.010) / 0.058, 0.0, 1.0);
                    vec3 term_col = out_t < 0.50
                        ? mix(ansi_cyan, ansi_emerald, out_t * 2.0)
                        : mix(ansi_emerald, ansi_gold, (out_t - 0.50) * 2.0);
                    float block_spark = step(0.80, spark_rnd) * scan_slice;
                    out_col.rgb += term_col * shoulder * out_wake * glyph_ink * 0.56;
                    out_col.rgb += spark_col * shoulder * out_wake * block_spark * 0.50;

                    float oil_crest = smoothstep(-0.062, -0.014, sd) * (1.0 - smoothstep(-0.008, 0.004, sd)) * wave_env * body_solid;
                    float swirl_n = vnoise(shaped * 20.0 - vec2(clock_t * 3.0, 0.0));
                    vec3 oil_rim = mix(morph_glow_color, morph_crest_color, smoothstep(0.28, 0.74, swirl_n));
                    out_col.rgb = mix(out_col.rgb, oil_rim, oil_crest * 0.48);

                    float front_step = step(-0.008, sd) * (1.0 - step(0.010, sd)) * wave_env * body_solid;
                    vec3 front_col = mix(ansi_cyan, ansi_gold, step(0.55, cell_rnd));
                    out_col.rgb += front_col * shoulder * front_step * scan_slice * 0.76;
                }
            }

            COLOR = out_col * modulate_color;
        } else if (use_maximalist_wave) {
            float sd = eval_whale_maximalist_kaleidoscope_sd(shaped, wp);
            float target_mask = 1.0 - smoothstep(-0.013, 0.013, sd);
            vec4 out_col = mix(prev_col, next_col, target_mask);

            if (wave_env > 0.002 && out_col.a > 0.02) {
                float body_solid = smoothstep(0.10, 0.55, out_col.a);
                vec3 pale_gold = vec3(1.00, 0.918, 0.627);       // #FFEAA0 slender illuminated-manuscript gold filigree
                vec3 ivory_spark = vec3(1.00, 0.98, 0.88);
                vec3 antique_brass = vec3(0.84, 0.67, 0.30);
                vec3 dark_bronze_came = vec3(0.11, 0.085, 0.095);

                float spin_ang = ang + wp * 0.58;
                float r_loc = length(shaped);
                float petal_id = floor((spin_ang + PI) * (16.0 / TAU));
                float petal_frac = fract((spin_ang + PI) * (16.0 / TAU));
                float spoke_came = 1.0 - smoothstep(0.012, 0.042, min(petal_frac, 1.0 - petal_frac));
                vec3 stained_wake_col = maximalist_jewel_prism(petal_id * 0.21 + wp * 0.42);
                float filigree_glint = vnoise(vec2(spin_ang * 18.0, r_loc * 30.0 - clock_t * 1.6));
                float c_a = abs(vnoise(vec2(spin_ang * 12.0, r_loc * 26.0 - clock_t * 1.1)) - 0.5);
                float c_b = abs(vnoise(vec2(spin_ang * 18.0 + 3.1, r_loc * 34.0 + clock_t * 0.8)) - 0.5);
                float caustic_lace = 1.0 - smoothstep(0.02, 0.17, min(c_a, c_b));
                vec3 shoulder = max(vec3(1.0) - out_col.rgb * 0.56, vec3(0.20));

                if (target_is_maximalist) {
                    // 1. Subtle beveled dark-bronze shadow edge ahead of the slender gold filigree hairline
                    float bevel_ahead = smoothstep(-0.002, 0.010, sd) * (1.0 - smoothstep(0.016, 0.048, sd)) * wave_env * body_solid;
                    out_col.rgb = mix(out_col.rgb, out_col.rgb * vec3(0.76, 0.72, 0.80), bevel_ahead * 0.34);

                    // 2. Ethereal translucent Tiffany stained-glass prism caustics wake (0.18..0.34 blend so whale art breathes!)
                    float glass_wake = smoothstep(-0.088, -0.058, sd) * (1.0 - smoothstep(-0.012, -0.002, sd)) * wave_env * body_solid;
                    vec3 glass_glaze = mix(
                        out_col.rgb * (0.86 + 0.32 * stained_wake_col) + stained_wake_col * shoulder * (0.20 + 0.24 * caustic_lace),
                        dark_bronze_came,
                        spoke_came * 0.36
                    );
                    float wake_alpha = clamp(0.18 + 0.14 * caustic_lace, 0.18, 0.34) * glass_wake;
                    out_col.rgb = mix(out_col.rgb, glass_glaze, wake_alpha);

                    // 3. Micro hairline inner antique-brass echo line behind the translucent crystal wake
                    float echo_u = (sd + 0.068) / 0.0050;
                    float inner_brass = exp(-(echo_u * echo_u)) * (0.72 + 0.28 * filigree_glint) * wave_env * body_solid;
                    out_col.rgb = mix(out_col.rgb, mix(antique_brass, pale_gold, 0.45), inner_brass * 0.62);

                    // 4. Razor-crisp slender molten pale-gold / ivory-gold hairline filigree rim (#FFEAA0, ~40% thinner than V1)
                    float rim_u = sd / 0.0115;
                    float rim_core_u = sd / 0.0046;
                    float gold_rim = exp(-(rim_u * rim_u)) * (0.82 + 0.18 * filigree_glint) * wave_env * body_solid;
                    float core_glint = exp(-(rim_core_u * rim_core_u)) * wave_env * body_solid;
                    vec3 rim_rgb = mix(antique_brass, pale_gold, 0.72 + 0.28 * smoothstep(0.42, 0.85, filigree_glint));
                    out_col.rgb = mix(out_col.rgb, rim_rgb, gold_rim * 0.84);
                    out_col.rgb = mix(out_col.rgb, ivory_spark, core_glint * (0.48 + 0.38 * smoothstep(0.45, 0.85, filigree_glint)));

                    // 5. Delicate micro pinpoint starlight & gold-leaf sparkles right along the 8 Gothic cusps
                    float cusp_align = max(0.0, cos(8.0 * spin_ang));
                    float cusp_pin = cusp_align * cusp_align;
                    cusp_pin = cusp_pin * cusp_pin;
                    float cusp_tight = cusp_pin * cusp_pin;
                    float sp_u = sd / 0.0090;
                    float sp_halo_u = sd / 0.020;
                    float sp_twinkle = 0.55 + 0.45 * sin(clock_t * 6.5 + petal_id * 2.1);
                    float pinpoint = (exp(-(sp_u * sp_u)) * cusp_tight * 1.15 + exp(-(sp_halo_u * sp_halo_u)) * cusp_pin * 0.34)
                                   * sp_twinkle * wave_env * body_solid;
                    float fleck_n = vnoise(vec2(spin_ang * 42.0, r_loc * 58.0 - clock_t * 2.2));
                    float fleck = exp(-(rim_core_u * rim_core_u)) * smoothstep(0.74, 0.94, fleck_n) * wave_env * body_solid;
                    out_col.rgb += ivory_spark * shoulder * (pinpoint * 0.90 + fleck * 0.52);
                } else {
                    // Exiting Maximalist -> Starry Night: translucent crystal stained-glass veil parts outward as starry impasto blooms!
                    float out_wake = smoothstep(0.004, 0.018, sd) * (1.0 - smoothstep(0.032, 0.080, sd)) * wave_env * body_solid;
                    vec3 glass_glaze = mix(
                        out_col.rgb * (0.88 + 0.28 * stained_wake_col) + stained_wake_col * shoulder * (0.18 + 0.20 * caustic_lace),
                        dark_bronze_came,
                        spoke_came * 0.34
                    );
                    out_col.rgb = mix(out_col.rgb, glass_glaze, clamp(0.18 + 0.12 * caustic_lace, 0.18, 0.30) * out_wake);

                    float oil_crest = smoothstep(-0.084, -0.020, sd) * (1.0 - smoothstep(-0.012, 0.006, sd)) * wave_env * body_solid;
                    float swirl_n = vnoise(shaped * 20.0 - vec2(clock_t * 3.0, 0.0));
                    vec3 oil_rim = mix(morph_glow_color, morph_crest_color, smoothstep(0.28, 0.74, swirl_n));
                    out_col.rgb = mix(out_col.rgb, oil_rim, oil_crest * 0.56);

                    float rim_u = sd / 0.0110;
                    float rim_core_u = sd / 0.0044;
                    float gold_rim = exp(-(rim_u * rim_u)) * wave_env * body_solid;
                    float core_glint = exp(-(rim_core_u * rim_core_u)) * wave_env * body_solid;
                    out_col.rgb = mix(out_col.rgb, pale_gold, gold_rim * 0.80);
                    out_col.rgb = mix(out_col.rgb, ivory_spark, core_glint * 0.45);
                }
            }

            COLOR = out_col * modulate_color;
        } else if (use_aero_wave) {
            float sd = eval_whale_aero_bubble_sd(shaped, wp);
            float target_mask = 1.0 - smoothstep(-0.022, 0.022, sd);
            vec4 out_col = mix(prev_col, next_col, target_mask);

            if (wave_env > 0.002 && out_col.a > 0.02) {
                float body_solid = smoothstep(0.10, 0.55, out_col.a);
                vec3 bubble_white = vec3(0.92, 0.99, 1.00);
                vec3 irid_prism = aero_iridescent_film(ang * 0.48 - wp * 1.45 + sd * 6.5);
                float caustic_n = vnoise(shaped * 28.0 + vec2(clock_t * 1.4, -clock_t * 0.9));
                float glint_n = vnoise(vec2(ang * 18.0 + wp * 5.0, length(shaped) * 32.0 - clock_t * 1.8));
                vec3 shoulder = max(vec3(1.0) - out_col.rgb * 0.52, vec3(0.22));

                if (target_is_aero) {
                    // 1. Frosted liquid-glass refraction veil directly ahead of the soap-bubble meniscus
                    float frost_ahead = smoothstep(-0.006, 0.024, sd) * (1.0 - smoothstep(0.036, 0.112, sd)) * wave_env * body_solid;
                    vec3 frosted_col = mix(out_col.rgb, vec3(0.76, 0.96, 1.00), 0.36 + 0.18 * caustic_n);
                    out_col.rgb = mix(out_col.rgb, frosted_col, frost_ahead * 0.62);

                    // 2. Thin-film iridescent rainbow chromatic prism wake trailing inside the bubble membrane
                    float prism_wake = smoothstep(-0.105, -0.036, sd) * (1.0 - smoothstep(-0.012, 0.012, sd)) * wave_env * body_solid;
                    out_col.rgb = mix(out_col.rgb, mix(out_col.rgb + irid_prism * shoulder * 0.55, irid_prism, 0.36), prism_wake * 0.85);

                    // 3. Glossy bright white-cyan soap-bubble membrane crest right along sd = 0
                    float mem_u = sd / 0.024;
                    float membrane_crest = exp(-(mem_u * mem_u)) * (0.76 + 0.24 * caustic_n) * wave_env * body_solid;
                    out_col.rgb = mix(out_col.rgb, bubble_white, membrane_crest * 0.90);

                    // 4. Sparkling micro prism lens glints along the glossy meniscus
                    float gl_u = (sd + 0.008) / 0.022;
                    float glints = exp(-(gl_u * gl_u)) * smoothstep(0.60, 0.86, glint_n) * wave_env * body_solid;
                    out_col.rgb += mix(bubble_white, irid_prism, 0.45) * shoulder * glints * 0.85;
                } else {
                    // Exiting Aero -> Starry Night: iridescent soap-bubble shell pops outward as starry cobalt-gold blooms inside!
                    float shell_out = smoothstep(0.004, 0.030, sd) * (1.0 - smoothstep(0.044, 0.108, sd)) * wave_env * body_solid;
                    out_col.rgb = mix(out_col.rgb, mix(irid_prism, bubble_white, 0.35), shell_out * 0.68);

                    float oil_crest = smoothstep(-0.095, -0.024, sd) * (1.0 - smoothstep(-0.014, 0.008, sd)) * wave_env * body_solid;
                    float swirl_n = vnoise(shaped * 20.0 - vec2(clock_t * 3.0, 0.0));
                    vec3 oil_rim = mix(morph_glow_color, morph_crest_color, smoothstep(0.28, 0.74, swirl_n));
                    out_col.rgb = mix(out_col.rgb, oil_rim, oil_crest * 0.64);

                    float mem_u = sd / 0.020;
                    float pop_rim = exp(-(mem_u * mem_u)) * wave_env * body_solid;
                    out_col.rgb = mix(out_col.rgb, bubble_white, pop_rim * 0.84);
                }
            }

            COLOR = out_col * modulate_color;
        } else if (use_inkwash_wave) {
            float sd = eval_whale_inkwash_bleed_sd(shaped, wp);
            float target_mask = 1.0 - smoothstep(-0.024, 0.024, sd);
            vec4 out_col = mix(prev_col, next_col, target_mask);

            if (wave_env > 0.002 && out_col.a > 0.02) {
                float body_solid = smoothstep(0.10, 0.55, out_col.a);
                vec3 sumi_ink = vec3(0.078, 0.090, 0.110);    // #14171C charred ink crest
                vec3 feibai_ivory = vec3(0.953, 0.925, 0.867); // #F3ECDD flying-white bristles
                vec3 cinnabar = vec3(0.776, 0.180, 0.133);     // #C62E22 vermilion seal embers

                float cap_grain = vnoise(shaped * 42.0 + vec2(clock_t * 0.4, -clock_t * 0.3));
                float bristle_n = vnoise(vec2(ang * 14.0 + wp * 4.0, length(shaped) * 30.0 - clock_t * 1.4));
                float ember_n = vnoise(shaped * 26.0 + vec2(clock_t * 1.8, -clock_t * 1.2));

                if (target_is_ink) {
                    // 1. Soft watery wet-paper translucent soak ring ahead of the ink front
                    float wet_soak = smoothstep(-0.005, 0.024, sd) * (1.0 - smoothstep(0.036, 0.112, sd)) * wave_env * body_solid;
                    float wet_luma = dot(out_col.rgb, vec3(0.299, 0.587, 0.114));
                    vec3 soaked_rgb = mix(out_col.rgb, vec3(wet_luma) * vec3(0.84, 0.83, 0.79), 0.45) * 0.78;
                    out_col.rgb = mix(out_col.rgb, soaked_rgb, wet_soak * (0.65 + 0.35 * cap_grain));

                    // 2. Rich charred-ink splash crest soaking directly along the organic frontier
                    float ink_u = (sd + 0.012) / 0.036;
                    float ink_crest = exp(-(ink_u * ink_u)) * (0.62 + 0.38 * cap_grain) * wave_env * body_solid;
                    out_col.rgb = mix(out_col.rgb, sumi_ink, ink_crest * 0.88);

                    // 3. Expressive feibai flying-white bristle streaks right behind the dark ink crest
                    float feibai_zone = smoothstep(-0.088, -0.044, sd) * (1.0 - smoothstep(-0.022, 0.004, sd)) * wave_env * body_solid;
                    float feibai_mask = feibai_zone * smoothstep(0.46, 0.78, bristle_n);
                    out_col.rgb = mix(out_col.rgb, feibai_ivory, feibai_mask * 0.84);

                    // 4. Flickering cinnabar-vermilion seal embers sparking along the wet ink lip
                    float emb_u = (sd + 0.004) / 0.026;
                    float ember_band = exp(-(emb_u * emb_u)) * smoothstep(0.62, 0.84, ember_n) * wave_env * body_solid;
                    out_col.rgb = mix(out_col.rgb, cinnabar, ember_band * 0.90);
                } else {
                    // Exiting InkWash -> Starry Night: swirling cobalt/gold paint breaks outward from inside the wet ink veil!
                    float veil_soak = smoothstep(0.002, 0.032, sd) * (1.0 - smoothstep(0.044, 0.112, sd)) * wave_env * body_solid;
                    out_col.rgb = mix(out_col.rgb, sumi_ink, veil_soak * 0.72 * (0.65 + 0.35 * cap_grain));

                    float oil_crest = smoothstep(-0.095, -0.024, sd) * (1.0 - smoothstep(-0.014, 0.010, sd)) * wave_env * body_solid;
                    float swirl_n = vnoise(shaped * 20.0 - vec2(clock_t * 3.0, 0.0));
                    vec3 oil_rim = mix(morph_glow_color, morph_crest_color, smoothstep(0.28, 0.74, swirl_n));
                    out_col.rgb = mix(out_col.rgb, oil_rim, oil_crest * 0.64);

                    float emb_u = sd / 0.024;
                    float ember_band = exp(-(emb_u * emb_u)) * smoothstep(0.58, 0.82, ember_n) * wave_env * body_solid;
                    out_col.rgb = mix(out_col.rgb, cinnabar, ember_band * 0.75);
                }
            }

            COLOR = out_col * modulate_color;
        } else if (use_picasso_wave) {
            float wp_live = mix(wp, floor(wp * 11.0) / 11.0, 0.34);
            float frame_idx = floor(clock_t * 9.0);
            float sd = eval_whale_picasso_prism_sd(shaped, wp_live);
            float target_mask = 1.0 - smoothstep(-0.006, 0.006, sd);
            vec4 out_col = mix(prev_col, next_col, target_mask);

            if (wave_env > 0.002 && out_col.a > 0.02) {
                bool entering_picasso = target_is_picasso;
                float sd_sh = eval_whale_picasso_prism_sd(shaped - vec2(0.012, 0.018), wp_live);
                float body_solid = smoothstep(0.10, 0.55, out_col.a);
                vec3 ink_black = vec3(0.075, 0.082, 0.105);

                if (entering_picasso) {
                    // 1. Crisp angular drop shadow cast by advancing Cubist planes onto old skin!
                    float cast_sh = step(0.0, sd) * smoothstep(0.058, -0.004, sd_sh) * wave_env * body_solid;
                    out_col.rgb *= 1.0 - cast_sh * 0.58;

                    // 2. Bold Synthetic Cubism geometric color-plane collar directly inside the prism edge (-0.088 .. -0.014)
                    float in_collar = smoothstep(-0.092, -0.082, sd) * (1.0 - smoothstep(-0.018, -0.010, sd)) * wave_env * body_solid;
                    if (in_collar > 0.005) {
                        vec3 facet_col = sample_whale_picasso_collar(shaped, ang, sd, frame_idx);
                        out_col.rgb = mix(out_col.rgb, facet_col, in_collar * 0.94);
                    }

                    // 3. Razor-crisp bold charcoal-black outline on BOTH edges of the cubist collar!
                    float outer_ink = (1.0 - smoothstep(0.006, 0.018, abs(sd + 0.004))) * wave_env * body_solid;
                    float inner_ink = (1.0 - smoothstep(0.004, 0.012, abs(sd + 0.086))) * wave_env * body_solid;
                    out_col.rgb = mix(out_col.rgb, ink_black, clamp(outer_ink + inner_ink * 0.85, 0.0, 1.0) * 0.95);
                } else {
                    // Exiting Picasso -> Starry Night: geometric facets shatter outward, revealing swirling golden-cobalt impasto!
                    float inner_sh = step(sd, 0.0) * smoothstep(-0.056, 0.004, sd_sh) * wave_env * body_solid;
                    out_col.rgb *= 1.0 - inner_sh * 0.54;

                    float oil_crest = smoothstep(-0.086, -0.022, sd) * (1.0 - smoothstep(-0.014, 0.002, sd)) * wave_env * body_solid;
                    float swirl_n = vnoise(shaped * 20.0 - vec2(clock_t * 3.2, 0.0));
                    vec3 oil_rim = mix(morph_glow_color, morph_crest_color, smoothstep(0.28, 0.72, swirl_n));
                    out_col.rgb = mix(out_col.rgb, oil_rim, oil_crest * 0.52);

                    float out_collar = smoothstep(0.010, 0.018, sd) * (1.0 - smoothstep(0.072, 0.082, sd)) * wave_env * body_solid;
                    if (out_collar > 0.005) {
                        vec3 facet_col = sample_whale_picasso_collar(shaped, ang, sd, frame_idx);
                        out_col.rgb = mix(out_col.rgb, facet_col, out_collar * 0.92);
                    }

                    float fracture_ink = (1.0 - smoothstep(0.005, 0.017, abs(sd - 0.005))) * wave_env * body_solid;
                    out_col.rgb = mix(out_col.rgb, ink_black, fracture_ink * 0.95);
                }
            }

            COLOR = out_col * modulate_color;
        } else if (use_collage_wave) {
            float wp_live = mix(wp, floor(wp * 13.0) / 13.0, 0.30);
            float frame_idx = floor(clock_t * 7.0);
            float sd = eval_whale_tear_sd(shaped, wp_live);
            float target_mask = 1.0 - smoothstep(-0.008, 0.008, sd);
            vec4 out_col = mix(prev_col, next_col, target_mask);

            if (wave_env > 0.002 && out_col.a > 0.02) {
                bool entering_collage = style_motion_mode > 0.5 && style_motion_mode < 1.5;
                float sd_sh = eval_whale_tear_sd(shaped - vec2(0.011, 0.020), wp_live);
                float pulp_jitter = (vnoise(shaped * 54.0) - 0.5) * 0.014;
                float collar_jitter = (vnoise(shaped * 22.0 + vec2(7.3, 4.1)) - 0.5) * 0.026;
                float fiber_grain = (hash21(floor(shaped * 360.0) + vec2(frame_idx * 11.3, 3.7)) - 0.5) * 0.06;
                vec3 pulp_col = vec3(0.95, 0.90, 0.79) + vec3(fiber_grain);
                float body_solid = smoothstep(0.10, 0.55, out_col.a);

                if (entering_collage) {
                    // 1. Cast drop shadow thrown by advancing thick cardstock onto outer Starry Night oil skin!
                    float cast_shadow = step(0.0, sd) * smoothstep(0.060, -0.006, sd_sh) * wave_env * body_solid;
                    out_col.rgb *= 1.0 - cast_shadow * 0.62;

                    // 2. Stitched 4-material Victorian scrapbook collar glued inside the advancing tear (-0.078 .. -0.016)
                    float collar_w = 0.072 + collar_jitter;
                    float in_collar = smoothstep(-collar_w - 0.006, -collar_w + 0.006, sd)
                                    * (1.0 - smoothstep(-0.018, -0.008, sd)) * wave_env * body_solid;
                    float collar_inner_sh = smoothstep(-collar_w - 0.032, -collar_w - 0.003, sd)
                                          * (1.0 - smoothstep(-collar_w - 0.003, -collar_w + 0.006, sd)) * wave_env * body_solid;
                    out_col.rgb *= 1.0 - collar_inner_sh * 0.40;
                    if (in_collar > 0.005) {
                        vec3 swatch = sample_whale_scrapbook_collar(shaped, ang, sd + collar_w, frame_idx);
                        float inner_pulp = smoothstep(-collar_w - 0.005, -collar_w + 0.005, sd)
                                         * (1.0 - smoothstep(-collar_w + 0.009, -collar_w + 0.018, sd));
                        swatch = mix(swatch, pulp_col, inner_pulp * 0.88);
                        out_col.rgb = mix(out_col.rgb, swatch, in_collar);
                    }

                    // 3. Raw exposed cotton-pulp deckle lip right on the jagged tear line (-0.022 .. +0.007)
                    float deckle_pulp = smoothstep(-0.022 + pulp_jitter, -0.011 + pulp_jitter, sd)
                                      * (1.0 - smoothstep(0.002 + pulp_jitter * 0.4, 0.008 + pulp_jitter * 0.4, sd)) * wave_env * body_solid;
                    out_col.rgb = mix(out_col.rgb, pulp_col, deckle_pulp * 0.96);

                    // 4. Translucent masking-tape tabs bridging across the whale's transforming seam!
                    float tape_slot = abs(fract((ang + PI) * (7.0 / TAU) + 0.18) - 0.5);
                    float tape_ang = 1.0 - smoothstep(0.068, 0.092, tape_slot);
                    float tape_rad = smoothstep(-0.095, -0.080, sd) * (1.0 - smoothstep(-0.008, 0.008, sd));
                    float tape_mask = tape_ang * tape_rad * wave_env * body_solid;
                    if (tape_mask > 0.005) {
                        vec3 tape_col = vec3(0.88, 0.81, 0.60) + vec3(fiber_grain * 0.7);
                        out_col.rgb = mix(out_col.rgb, tape_col, tape_mask * 0.66);
                    }
                } else {
                    // Exiting Collage -> Starry Night: Collage cardstock rips open from inside the whale's chest,
                    // casting an inward overhang shadow onto the revealed Starry Night impasto oil skin!
                    float inner_sh = step(sd, 0.0) * smoothstep(-0.058, 0.006, sd_sh) * wave_env * body_solid;
                    out_col.rgb *= 1.0 - inner_sh * 0.56;

                    // Luminous golden-cobalt impasto oil surge crest blooming right behind the peeling paper lip!
                    float oil_crest = smoothstep(-0.088, -0.024, sd) * (1.0 - smoothstep(-0.016, 0.002, sd)) * wave_env * body_solid;
                    float swirl_n = vnoise(shaped * 20.0 - vec2(clock_t * 3.2, 0.0));
                    vec3 oil_rim = mix(morph_glow_color, morph_crest_color, smoothstep(0.28, 0.72, swirl_n));
                    out_col.rgb = mix(out_col.rgb, oil_rim, oil_crest * 0.52);

                    // Receding scrapbook backing collar on the curling outer Collage paper (+0.016 .. +0.072)
                    float collar_w = 0.066 + collar_jitter;
                    float out_collar = smoothstep(0.010, 0.020, sd)
                                     * (1.0 - smoothstep(collar_w - 0.006, collar_w + 0.006, sd)) * wave_env * body_solid;
                    if (out_collar > 0.005) {
                        vec3 swatch = sample_whale_scrapbook_collar(shaped, ang, sd - 0.016, frame_idx);
                        out_col.rgb = mix(out_col.rgb, swatch, out_collar * 0.90);
                    }

                    // Raw torn cotton-pulp deckle lip on the peeling cardstock edge (-0.005 .. +0.022)
                    float deckle_pulp = smoothstep(-0.006 + pulp_jitter * 0.4, 0.001 + pulp_jitter * 0.4, sd)
                                      * (1.0 - smoothstep(0.012 + pulp_jitter, 0.023 + pulp_jitter, sd)) * wave_env * body_solid;
                    out_col.rgb = mix(out_col.rgb, pulp_col, deckle_pulp * 0.95);
                }
            }

            COLOR = out_col * modulate_color;
        } else {
            // Smooth painterly inside-out brushstroke wave (future painterly forms A <-> B!)
            float r = length(shaped);
            float swirl = (vnoise(shaped * 12.0 + vec2(clock_t * 1.4, -clock_t * 0.8)) - 0.5) * 0.14;
            float front = wp * 1.14;
            float sd = r - (front + swirl);
            float target_mask = 1.0 - smoothstep(-0.035, 0.035, sd);
            vec4 out_col = mix(prev_col, next_col, target_mask);

            float body_solid = smoothstep(0.10, 0.55, out_col.a);
            float sd_u = sd / 0.048;
            float crest = exp(-(sd_u * sd_u)) * wave_env * body_solid;
            vec3 crest_rgb = mix(morph_glow_color, morph_crest_color, smoothstep(-0.04, 0.02, sd));
            out_col.rgb = mix(out_col.rgb, crest_rgb, crest * 0.65);
            COLOR = out_col * modulate_color;
        }
    }
}
