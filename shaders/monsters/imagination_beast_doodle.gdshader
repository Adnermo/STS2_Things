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
// 6.0 = stepped ANSI BBS CRT phosphor shimmer, horizontal scanline sweep & quantized character-cell compile wave (Ascii),
// 7.0 = 35mm documentary photographic Realism whale & 6-blade hexagonal optical shutter-aperture focus-pull wave (Realism).
uniform float style_motion_mode : hint_range(0.0, 8.0) = 0.0;
// Optional deterministic clock override (>= 0.0 overrides Godot TIME for offline captures/tests).
uniform float time_sec = -1.0;

// --- Inside-out Boss body form-morph uniforms (radiates from live spine_chest core to snout, fins, tail & ribbons!) ---
uniform float morph_active : hint_range(0.0, 1.0) = 0.0;
uniform float morph_progress : hint_range(0.0, 1.0) = 1.0;
uniform vec2 morph_origin = vec2(-67.0, -640.0);
uniform float morph_max_radius = 960.0;
uniform sampler2D prev_skin_tex : hint_default_black, filter_linear_mipmap;
uniform float prev_skin_has_tex : hint_range(0.0, 1.0) = 0.0;
uniform float prev_motion_mode : hint_range(0.0, 8.0) = 0.0;
// Wave SDF selector: 0.0 = default (target, or prev when returning to Starry Night),
// 1.0 = exiting (prev) form SDF, 2.0 = force smooth Starry Night oil swirl.
uniform float style_wave_sdf_mode : hint_range(0.0, 2.0) = 0.0;
uniform vec3 prev_style_tint = vec3(1.0, 1.0, 1.0);
uniform float prev_flow_speed : hint_range(0.0, 4.0) = 1.0;
uniform vec3 morph_crest_color = vec3(0.96, 0.91, 0.76);
uniform vec3 morph_glow_color = vec3(0.76, 0.28, 0.24);

// --- 8-form flashback death animation ("大梦初醒") uniforms (default-off: alive pixels stay bit-identical) ---
uniform float death_dissolve : hint_range(0.0, 1.0) = 0.0;
uniform float death_flash : hint_range(0.0, 1.0) = 0.0;
uniform float death_chroma : hint_range(0.0, 1.0) = 0.0;
uniform float death_prism : hint_range(0.0, 1.0) = 0.0;
uniform vec3 death_edge_color : source_color = vec3(1.00, 0.88, 0.50);

varying vec4 modulate_color;
varying vec2 local_pos;

float safe_atan(float y, float x) {
    return (max(abs(x), abs(y)) > 0.0001) ? atan(y, x) : 0.0;
}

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
    if (abs(hue_h - 1.0) < 0.001) {
        return rgb;
    }
    const mat3 rgb_to_yiq = mat3(vec3(0.2989, 0.5959, 0.2115),
                                 vec3(0.5870, -0.2774, -0.5229),
                                 vec3(0.1140, -0.3216, 0.3114));
    const mat3 yiq_to_rgb = mat3(vec3(1.00306144, 0.99925745, 0.99667381),
                                 vec3(0.95520474, -0.27176748, -1.10511566),
                                 vec3(0.61928336, -0.64648610, 1.70511878));
    float angle = (1.0 - hue_h) * 6.283185;
    float c = cos(angle);
    float s = sin(angle);
    mat3 rot = mat3(vec3(1.0, 0.0, 0.0),
                    vec3(0.0, c, -s),
                    vec3(0.0, s, c));
    return yiq_to_rgb * (rgb_to_yiq * rgb * rot);
}

// Pure-value Paper-Theatre Collage Skin Shader (clean crisp hand-painted art, zero wavy sheen bands!)
vec4 shade_collage_skin(vec4 base, vec3 tint, float hue_h) {
    vec4 paper = base;
    paper.rgb = apply_yiq_hue(paper.rgb, hue_h);
    paper.rgb = clamp(paper.rgb * tint, vec3(0.0), vec3(1.0));
    return paper;
}

// Pure-value Synthetic Cubism Skin Shader (clean crisp charcoal contours & matte gouache planes, zero ripple sheen!)
vec4 shade_picasso_skin(vec4 base, vec3 tint, float hue_h) {
    vec4 paint = base;
    paint.rgb = apply_yiq_hue(paint.rgb, hue_h);
    paint.rgb = clamp(paint.rgb * tint, vec3(0.0), vec3(1.0));
    return paint;
}

// Pure-value Song-Yuan Splash-Ink & Xuan-Paper Skin Shader (pure crisp artwork, zero wavy sheen stripes!)
vec4 shade_inkwash_skin(vec4 base, float surge, vec3 tint, float hue_h) {
    vec4 paint = base;
    if (surge > 0.001) {
        float opaque_core = smoothstep(0.90, 0.99, base.a);
        float is_vermilion = smoothstep(0.14, 0.30, paint.r - max(paint.g, paint.b));
        vec3 verm_shoulder = max(vec3(1.0) - paint.rgb * 0.55, vec3(0.18));
        paint.rgb += vec3(0.24, 0.055, 0.028) * is_vermilion * verm_shoulder * opaque_core * surge * 0.55;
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

// Pure-value Frutiger Aero Crystal Liquid-Glass Skin Shader (pure painted glossy art, zero crawling ripple sheen!)
vec4 shade_aero_skin(vec4 base, vec3 tint, float hue_h) {
    vec4 paint = base;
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

// Pure-value Maximalist Gothic Stained-Glass & Gilded Filigree Skin Shader (pure crisp artwork, zero ripple glaze!)
vec4 shade_maximalist_skin(vec4 base, vec3 tint, float hue_h) {
    vec4 paint = base;
    paint.rgb = apply_yiq_hue(paint.rgb, hue_h);
    paint.rgb = clamp(paint.rgb * tint, vec3(0.0), vec3(1.0));
    return paint;
}

// Sculpted Multi-Color ANSI BBS Retro Character-Art Whale Skin Shader (style_motion_mode == 6.0):
// Keeps every baked 10x14px ANSI character razor-crisp with ZERO wavy sheen bands or scanning stripes!
vec4 shade_ascii_skin(vec4 base, float surge, vec3 tint, float hue_h) {
    vec4 paint = base;
    float rim_edge = smoothstep(0.18, 0.72, base.a) * (1.0 - smoothstep(0.82, 0.98, base.a));
    if (rim_edge > 0.005 || surge > 0.001) {
        float opaque_core = smoothstep(0.88, 0.99, base.a);
        float is_gold_g = smoothstep(0.08, 0.24, paint.r - paint.b) * smoothstep(0.05, 0.18, paint.g - paint.b);
        vec3 rim_col = mix(vec3(0.133, 0.949, 1.000), vec3(1.000, 0.941, 0.620), is_gold_g * 0.75);
        vec3 shoulder = max(vec3(1.0) - paint.rgb * 0.46, vec3(0.22));
        paint.rgb += rim_col * shoulder * rim_edge * (0.14 + 0.18 * surge);
        if (surge > 0.001) {
            float luma = dot(paint.rgb, vec3(0.299, 0.587, 0.114));
            float glyph_ink = smoothstep(0.18, 0.46, luma) * opaque_core;
            paint.rgb += rim_col * shoulder * glyph_ink * surge * 0.16;
        }
    }
    paint.rgb = apply_yiq_hue(paint.rgb, hue_h);
    paint.rgb = clamp(paint.rgb * tint, vec3(0.0), vec3(1.0));
    return paint;
}

// 35mm Documentary Photographic Whale Skin Shader (style_motion_mode == 7.0):
// Keeps the exact photographic humpback whale pixels 100% untouched (ZERO ripple sheen, ZERO jelly wobble!),
// adding only a subtle crisp specular cool rain-glint pulse along wet highlights when `surge > 0.001` on cast!
vec4 shade_realism_skin(vec4 base, float surge, vec3 tint, float hue_h) {
    vec4 photo = base;
    if (surge > 0.001) {
        float opaque_core = smoothstep(0.88, 0.99, base.a);
        float luma = dot(photo.rgb, vec3(0.299, 0.587, 0.114));
        float wet_spec = smoothstep(0.32, 0.72, luma) * opaque_core;
        vec3 shoulder = max(vec3(1.0) - photo.rgb * 0.52, vec3(0.18));
        photo.rgb += vec3(0.82, 0.89, 0.94) * shoulder * wet_spec * surge * 0.22;
    }
    photo.rgb = apply_yiq_hue(photo.rgb, hue_h);
    photo.rgb = clamp(photo.rgb * tint, vec3(0.0), vec3(1.0));
    return photo;
}

// Pure-value Van Gogh Starry Night / Default Imagination Beast Skin Shader:
// Preserves the crisp hand-painted artwork cleanly with ZERO wavy ripple sheen stripes or UV wobble!
vec4 shade_starry_skin(vec4 base, float surge, vec3 tint, float hue_h) {
    vec4 paint = base;
    if (surge > 0.001) {
        float luma = dot(paint.rgb, vec3(0.299, 0.587, 0.114));
        float paint_keep = smoothstep(0.14, 0.22, luma);
        float is_gold = smoothstep(0.08, 0.22, paint.r - paint.b)
                      * smoothstep(0.30, 0.54, paint.g) * paint_keep;
        float is_chalk = smoothstep(0.68, 0.86, luma)
                       * (1.0 - smoothstep(0.20, 0.36, abs(paint.r - paint.b))) * paint_keep;
        paint.rgb = mix(paint.rgb, vec3(0.97, 0.86, 0.54), (is_gold * 0.14 + is_chalk * 0.16) * surge);
    }
    paint.rgb = apply_yiq_hue(paint.rgb, hue_h);
    paint.rgb = clamp(paint.rgb * tint, vec3(0.0), vec3(1.0));
    return paint;
}

vec4 eval_whale_skin_shade(vec4 base, float mode, float surge, vec3 tint, float hue_h) {
    if (mode > 6.5) {
        return shade_realism_skin(base, surge, tint, hue_h);
    } else if (mode > 5.5) {
        return shade_ascii_skin(base, surge, tint, hue_h);
    } else if (mode > 4.5) {
        return shade_maximalist_skin(base, tint, hue_h);
    } else if (mode > 3.5) {
        return shade_aero_skin(base, tint, hue_h);
    } else if (mode > 2.5) {
        return shade_inkwash_skin(base, surge, tint, hue_h);
    } else if (mode > 1.5) {
        return shade_picasso_skin(base, tint, hue_h);
    } else if (mode > 0.5) {
        return shade_collage_skin(base, tint, hue_h);
    }
    return shade_starry_skin(base, surge, tint, hue_h);
}

// Faceted torn-paper SDF in whale-local space (matches the corridor torn-paper wave craft!)
float eval_whale_tear_sd(vec2 shaped, float wp_live) {
    float r = length(shaped);
    float ang = safe_atan(shaped.y, shaped.x);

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
    float ang = safe_atan(shaped.y, shaped.x);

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
    float ang = safe_atan(shaped.y, shaped.x);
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
    float ang = safe_atan(shaped.y, shaped.x);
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
    float ang = safe_atan(shaped.y, shaped.x);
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

// 6-Blade Hexagonal Photographic Camera Aperture Iris SDF in whale-local space:
// Crisp SLR mechanical iris snapping open from the whale's chest core to pull fantasy straight into 35mm reality!
float eval_whale_realism_aperture_sd(vec2 shaped, float wp) {
    float r = length(shaped);
    float ang = (r > 0.0001) ? atan(shaped.y, shaped.x) : 0.0;
    float rot_ang = ang + wp * 0.56;
    // Fold polar angle into 6 identical 60-deg shutter-blade sectors (PI / 3 = 1.04719755)
    float sector = mod(rot_ang + PI, 1.04719755) - 0.52359878;
    float blade_u = (sector + 0.52359878) / 1.04719755;
    float r_iris = r * mix(1.0, cos(sector), 0.76);
    float active_env = smoothstep(0.0, 0.08, wp) * (1.0 - smoothstep(0.92, 1.0, wp));
    float blade_step = (blade_u - 0.5) * 0.008 * active_env;
    float front = wp * 1.18;
    return (r_iris + blade_step) - front;
}

// Smooth 8-hue canonical form resonance spectrum for Act III prism corona & Act IV ember edge (exponent-free).
vec3 death_eight_hue_spectrum(float phase) {
    vec3 c0 = vec3(1.000, 0.847, 0.420); // starry_night  #FFD86B
    vec3 c1 = vec3(0.961, 0.910, 0.761); // collage       #F5E8C2
    vec3 c2 = vec3(0.949, 0.659, 0.231); // picasso       #F2A83B
    vec3 c3 = vec3(0.820, 0.220, 0.161); // inkwash       #D13829
    vec3 c4 = vec3(0.188, 0.839, 0.961); // aero          #30D6F5
    vec3 c5 = vec3(1.000, 0.361, 0.541); // maximalist    #FF5C8A
    vec3 c6 = vec3(0.102, 0.941, 1.000); // ascii         #1AF0FF
    vec3 c7 = vec3(0.863, 0.910, 0.941); // realism       #DCE8F0
    float s = fract(phase) * 8.0;
    vec3 band_col;
    if (s < 1.0) {
        band_col = mix(c0, c1, s);
    } else if (s < 2.0) {
        band_col = mix(c1, c2, s - 1.0);
    } else if (s < 3.0) {
        band_col = mix(c2, c3, s - 2.0);
    } else if (s < 4.0) {
        band_col = mix(c3, c4, s - 3.0);
    } else if (s < 5.0) {
        band_col = mix(c4, c5, s - 4.0);
    } else if (s < 6.0) {
        band_col = mix(c5, c6, s - 5.0);
    } else if (s < 7.0) {
        band_col = mix(c6, c7, s - 6.0);
    } else {
        band_col = mix(c7, c0, s - 7.0);
    }
    vec3 film = aero_iridescent_film(phase + 0.13);
    vec3 jewel = maximalist_jewel_prism(phase * 1.25 - 0.08);
    return band_col * 0.68 + film * 0.16 + jewel * 0.16;
}

// 3-octave rotated anisotropic brushstroke fBM in local_pos space (seamless across Spine parts).
float death_brush_fbm(vec2 rel, float t) {
    vec2 arc = rel * 0.0052;
    arc.y += sin(arc.x * 1.45 - t * 0.35) * 0.55 + t * 0.48;
    vec2 p1 = vec2(arc.x * 0.72, arc.y * 2.15);
    float n1 = vnoise(p1);
    mat2 rot = mat2(vec2(0.8365, 0.5480), vec2(-0.5480, 0.8365));
    vec2 p2 = rot * p1 * 2.07 + vec2(5.3, -2.7);
    float n2 = vnoise(p2);
    vec2 p3 = rot * p2 * 2.18 + vec2(-3.9, 7.1);
    float n3 = vnoise(p3);
    return n1 * 0.54 + n2 * 0.30 + n3 * 0.16;
}

void vertex() {
    modulate_color = COLOR;
    local_pos = VERTEX;
}

void fragment() {
    float clock_t = (time_sec >= 0.0 ? time_sec : TIME);
    float death_sum = death_dissolve + death_flash + death_chroma + death_prism;
    bool death_active = death_sum > 0.0005;

    // NOTE: Godot 4.5.1 forbids early `return;` inside `fragment()` — keep early-out branches cleanly nested.
    if (death_active && death_dissolve >= 0.995) {
        COLOR = vec4(0.0);
    } else {
        bool is_morphing = (morph_active > 0.005 && prev_skin_has_tex > 0.5);
        vec4 cur_base = vec4(0.0);

        // Fast path when no inside-out body form morph is active
        if (!is_morphing) {
            cur_base = texture(TEXTURE, UV);
            if (cur_base.a <= 0.004) {
                COLOR = vec4(0.0);
            } else {
                vec4 next_col = eval_whale_skin_shade(cur_base, style_motion_mode, paint_surge, style_tint, h);
                COLOR = next_col * modulate_color;
            }
        } else {
            // Pre-shade morph SDF culling: evaluate wave SDF, target_mask & wave_env BEFORE sampling or shading skins!
            float wp = clamp(morph_progress, 0.0, 1.0);
            vec2 rel = (local_pos - morph_origin) / max(morph_max_radius, 1.0);
            vec2 shaped = vec2(rel.x * 0.88, rel.y * 1.12);
            float shaped_len = length(shaped);
            float ang = (shaped_len > 0.0001) ? atan(shaped.y, shaped.x) : 0.0;
            float wave_env = smoothstep(0.0, 0.05, wp) * (1.0 - smoothstep(0.92, 1.0, wp)) * morph_active;

            bool target_is_realism = style_motion_mode > 6.5;
            bool prev_is_realism = prev_motion_mode > 6.5;
            bool target_is_ascii = style_motion_mode > 5.5 && style_motion_mode < 6.5;
            bool prev_is_ascii = prev_motion_mode > 5.5 && prev_motion_mode < 6.5;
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
            bool sdf_use_prev = (style_wave_sdf_mode >= 0.5 && style_wave_sdf_mode < 1.5);
            bool sdf_force_starry = (style_wave_sdf_mode >= 1.5);
            bool use_realism_wave = !sdf_force_starry && (sdf_use_prev ? prev_is_realism : (target_is_realism || (style_motion_mode < 0.5 && prev_is_realism)));
            bool use_ascii_wave = !sdf_force_starry && !use_realism_wave && (sdf_use_prev ? prev_is_ascii : (target_is_ascii || (style_motion_mode < 0.5 && prev_is_ascii)));
            bool use_maximalist_wave = !sdf_force_starry && !use_realism_wave && !use_ascii_wave && (sdf_use_prev ? prev_is_maximalist : (target_is_maximalist || (style_motion_mode < 0.5 && prev_is_maximalist)));
            bool use_aero_wave = !sdf_force_starry && !use_realism_wave && !use_ascii_wave && !use_maximalist_wave && (sdf_use_prev ? prev_is_aero : (target_is_aero || (style_motion_mode < 0.5 && prev_is_aero)));
            bool use_inkwash_wave = !sdf_force_starry && !use_realism_wave && !use_ascii_wave && !use_maximalist_wave && !use_aero_wave && (sdf_use_prev ? prev_is_ink : (target_is_ink || (style_motion_mode < 0.5 && prev_is_ink)));
            bool use_picasso_wave = !sdf_force_starry && !use_realism_wave && !use_ascii_wave && !use_maximalist_wave && !use_aero_wave && !use_inkwash_wave && (sdf_use_prev ? prev_is_picasso : (target_is_picasso || (style_motion_mode < 0.5 && prev_is_picasso)));
            bool use_collage_wave = !sdf_force_starry && !use_realism_wave && !use_ascii_wave && !use_maximalist_wave && !use_aero_wave && !use_inkwash_wave && !use_picasso_wave && (sdf_use_prev ? prev_is_collage : (target_is_collage || (style_motion_mode < 0.5 && prev_is_collage)));

            float sd = 0.0;
            float target_mask = 1.0;
            float wp_live = wp;
            float frame_idx = 0.0;

            if (use_realism_wave) {
                sd = eval_whale_realism_aperture_sd(shaped, wp);
                target_mask = 1.0 - smoothstep(-0.009, 0.009, sd);
            } else if (use_ascii_wave) {
                wp_live = mix(wp, floor(wp * 24.0) / 24.0, 0.34);
                frame_idx = floor(clock_t * 14.0);
                sd = eval_whale_ascii_compile_sd(shaped, wp_live);
                target_mask = 1.0 - smoothstep(-0.0020, 0.0020, sd);
            } else if (use_maximalist_wave) {
                sd = eval_whale_maximalist_kaleidoscope_sd(shaped, wp);
                target_mask = 1.0 - smoothstep(-0.013, 0.013, sd);
            } else if (use_aero_wave) {
                sd = eval_whale_aero_bubble_sd(shaped, wp);
                target_mask = 1.0 - smoothstep(-0.022, 0.022, sd);
            } else if (use_inkwash_wave) {
                sd = eval_whale_inkwash_bleed_sd(shaped, wp);
                target_mask = 1.0 - smoothstep(-0.024, 0.024, sd);
            } else if (use_picasso_wave) {
                wp_live = mix(wp, floor(wp * 11.0) / 11.0, 0.34);
                frame_idx = floor(clock_t * 9.0);
                sd = eval_whale_picasso_prism_sd(shaped, wp_live);
                target_mask = 1.0 - smoothstep(-0.006, 0.006, sd);
            } else if (use_collage_wave) {
                wp_live = mix(wp, floor(wp * 13.0) / 13.0, 0.30);
                frame_idx = floor(clock_t * 7.0);
                sd = eval_whale_tear_sd(shaped, wp_live);
                target_mask = 1.0 - smoothstep(-0.008, 0.008, sd);
            } else {
                float r = shaped_len;
                float swirl = (vnoise(shaped * 12.0 + vec2(clock_t * 1.4, -clock_t * 0.8)) - 0.5) * 0.14;
                float front = wp * 1.14;
                sd = r - (front + swirl);
                target_mask = 1.0 - smoothstep(-0.035, 0.035, sd);
            }

            vec4 next_col = vec4(0.0);
            if (target_mask > 0.002 || death_active) {
                cur_base = texture(TEXTURE, UV);
                if (target_mask > 0.002 && cur_base.a > 0.004) {
                    next_col = eval_whale_skin_shade(cur_base, style_motion_mode, paint_surge, style_tint, h);
                }
            }

            vec4 prev_col = vec4(0.0);
            if (target_mask < 0.998) {
                vec4 prev_base = texture(prev_skin_tex, UV);
                if (prev_base.a > 0.004) {
                    prev_col = eval_whale_skin_shade(prev_base, prev_motion_mode, paint_surge, prev_style_tint, h);
                }
            }

            vec4 out_col = (target_mask >= 0.998)
                ? next_col
                : ((target_mask <= 0.002) ? prev_col : mix(prev_col, next_col, target_mask));

            if (out_col.a <= 0.004) {
                COLOR = vec4(0.0);
            } else {
                if (use_realism_wave) {
                    if (wave_env > 0.002 && out_col.a > 0.02 && abs(sd) < 0.095) {
                        float body_solid = smoothstep(0.10, 0.55, out_col.a);
                        // Subtle +/-2px optical R/B chromatic-aberration micro-split strictly along the thin 0.025-wide shutter rim!
                        float ca_band = (1.0 - smoothstep(0.0, 0.025, abs(sd))) * wave_env * body_solid;
                        if (ca_band > 0.01) {
                            vec2 ca_dir = (shaped_len > 0.0001) ? (shaped / shaped_len) : vec2(1.0, 0.0);
                            vec2 ca_off = ca_dir * TEXTURE_PIXEL_SIZE * (2.0 * ca_band);
                            vec2 uv_p = clamp(UV + ca_off, vec2(0.001), vec2(0.999));
                            vec2 uv_m = clamp(UV - ca_off, vec2(0.001), vec2(0.999));
                            float r_shift = mix(texture(prev_skin_tex, uv_p).r, texture(TEXTURE, uv_p).r, target_mask);
                            float b_shift = mix(texture(prev_skin_tex, uv_m).b, texture(TEXTURE, uv_m).b, target_mask);
                            out_col.r = mix(out_col.r, r_shift, ca_band * 0.78);
                            out_col.b = mix(out_col.b, b_shift, ca_band * 0.78);
                        }

                        vec3 optical_white = vec3(0.95, 0.97, 0.99);
                        vec3 slate_silver = vec3(0.68, 0.75, 0.80);
                        vec3 iris_dark = vec3(0.10, 0.12, 0.15);
                        vec3 shoulder = max(vec3(1.0) - out_col.rgb * 0.54, vec3(0.22));
                        float out_luma = dot(out_col.rgb, vec3(0.299, 0.587, 0.114));
                        vec3 cold_mono = vec3(out_luma) * vec3(0.91, 0.95, 0.99);

                        float rot_ang = ang + wp * 0.56;
                        float blade_seam = 1.0 - smoothstep(0.015, 0.065, abs(fract((rot_ang + PI) * (6.0 / TAU)) - 0.5));

                        if (target_is_realism) {
                            // 1. Focus-pull desaturation band directly ahead of the aperture iris, stripping fantasy color into cold silver-slate!
                            float pre_desat = smoothstep(-0.002, 0.014, sd) * (1.0 - smoothstep(0.026, 0.074, sd)) * wave_env * body_solid;
                            out_col.rgb = mix(out_col.rgb, cold_mono, pre_desat * 0.86);

                            // 2. Mechanical dark iris bezel shadow just outside the bright optical focus flash
                            float bezel_u = (sd - 0.014) / 0.008;
                            float bezel_sh = exp(-(bezel_u * bezel_u)) * wave_env * body_solid;
                            out_col.rgb = mix(out_col.rgb, iris_dark, bezel_sh * 0.42);

                            // 3. Crisp focus-settled cool silver-slate wake directly inside the 6-blade iris
                            float wake = smoothstep(-0.046, -0.014, sd) * (1.0 - smoothstep(-0.008, 0.002, sd)) * wave_env * body_solid;
                            out_col.rgb += slate_silver * shoulder * wake * (0.16 + 0.14 * blade_seam);

                            // 4. Razor-sharp optical focus-flash white-silver shutter rim + 6-blade hinge glints along sd = 0
                            float rim_u = sd / 0.0105;
                            float core_u = sd / 0.0042;
                            float flash_rim = exp(-(rim_u * rim_u)) * wave_env * body_solid;
                            float flash_core = exp(-(core_u * core_u)) * wave_env * body_solid;
                            out_col.rgb = mix(out_col.rgb, slate_silver, flash_rim * 0.56);
                            out_col.rgb = mix(out_col.rgb, optical_white, clamp(flash_core * (0.78 + 0.22 * blade_seam), 0.0, 0.95));
                        } else {
                            // Exiting Realism -> Starry Night: cold documentary frame snaps open as vivid paint blooms back inside!
                            float out_desat = smoothstep(0.004, 0.020, sd) * (1.0 - smoothstep(0.030, 0.072, sd)) * wave_env * body_solid;
                            out_col.rgb = mix(out_col.rgb, cold_mono, out_desat * 0.72);

                            float oil_crest = smoothstep(-0.068, -0.016, sd) * (1.0 - smoothstep(-0.008, 0.004, sd)) * wave_env * body_solid;
                            float swirl_n = vnoise(shaped * 20.0 - vec2(clock_t * 3.0, 0.0));
                            vec3 oil_rim = mix(morph_glow_color, morph_crest_color, smoothstep(0.28, 0.74, swirl_n));
                            out_col.rgb = mix(out_col.rgb, oil_rim, oil_crest * 0.54);

                            float rim_u = sd / 0.0095;
                            float core_u = sd / 0.0040;
                            float flash_rim = exp(-(rim_u * rim_u)) * wave_env * body_solid;
                            float flash_core = exp(-(core_u * core_u)) * wave_env * body_solid;
                            out_col.rgb = mix(out_col.rgb, optical_white, clamp(flash_rim * 0.45 + flash_core * 0.72, 0.0, 0.92));
                        }
                    }
                } else if (use_ascii_wave) {
                    if (wave_env > 0.002 && out_col.a > 0.02 && abs(sd) < 0.090) {
                        float body_solid = smoothstep(0.10, 0.55, out_col.a);
                        vec2 px = UV / TEXTURE_PIXEL_SIZE;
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
                } else if (use_maximalist_wave) {
                    if (wave_env > 0.002 && out_col.a > 0.02 && abs(sd) < 0.110) {
                        float body_solid = smoothstep(0.10, 0.55, out_col.a);
                        vec3 pale_gold = vec3(1.00, 0.918, 0.627);       // #FFEAA0 slender illuminated-manuscript gold filigree
                        vec3 ivory_spark = vec3(1.00, 0.98, 0.88);
                        vec3 antique_brass = vec3(0.84, 0.67, 0.30);
                        vec3 dark_bronze_came = vec3(0.11, 0.085, 0.095);

                        float spin_ang = ang + wp * 0.58;
                        float r_loc = shaped_len;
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
                } else if (use_aero_wave) {
                    if (wave_env > 0.002 && out_col.a > 0.02 && abs(sd) < 0.135) {
                        float body_solid = smoothstep(0.10, 0.55, out_col.a);
                        vec3 bubble_white = vec3(0.92, 0.99, 1.00);
                        vec3 irid_prism = aero_iridescent_film(ang * 0.48 - wp * 1.45 + sd * 6.5);
                        float caustic_n = vnoise(shaped * 28.0 + vec2(clock_t * 1.4, -clock_t * 0.9));
                        float glint_n = vnoise(vec2(ang * 18.0 + wp * 5.0, shaped_len * 32.0 - clock_t * 1.8));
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
                } else if (use_inkwash_wave) {
                    if (wave_env > 0.002 && out_col.a > 0.02 && abs(sd) < 0.145) {
                        float body_solid = smoothstep(0.10, 0.55, out_col.a);
                        vec3 sumi_ink = vec3(0.078, 0.090, 0.110);    // #14171C charred ink crest
                        vec3 feibai_ivory = vec3(0.953, 0.925, 0.867); // #F3ECDD flying-white bristles
                        vec3 cinnabar = vec3(0.776, 0.180, 0.133);     // #C62E22 vermilion seal embers

                        float cap_grain = vnoise(shaped * 42.0 + vec2(clock_t * 0.4, -clock_t * 0.3));
                        float bristle_n = vnoise(vec2(ang * 14.0 + wp * 4.0, shaped_len * 30.0 - clock_t * 1.4));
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
                } else if (use_picasso_wave) {
                    float pic_sh_band = (shaped_len < 0.15) ? 0.34 : 0.22;
                    if (wave_env > 0.002 && out_col.a > 0.02 && abs(sd) < pic_sh_band) {
                        bool entering_picasso = target_is_picasso;
                        float body_solid = smoothstep(0.10, 0.55, out_col.a);
                        vec3 ink_black = vec3(0.075, 0.082, 0.105);

                        if (entering_picasso) {
                            // 1. Crisp angular drop shadow cast by advancing Cubist planes onto old skin (analytic radial offset, zero 2nd SDF call)
                            if (sd >= 0.0) {
                                float sd_sh = sd + (length(shaped - vec2(0.012, 0.018)) - shaped_len);
                                float cast_sh = (1.0 - smoothstep(-0.004, 0.058, sd_sh)) * wave_env * body_solid;
                                out_col.rgb *= 1.0 - cast_sh * 0.58;
                            }
                            if (sd > -0.108 && sd < 0.024) {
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
                            }
                        } else {
                            // Exiting Picasso -> Starry Night: geometric facets shatter outward, revealing swirling golden-cobalt impasto!
                            if (sd <= 0.0) {
                                float sd_sh = sd + (length(shaped - vec2(0.012, 0.018)) - shaped_len);
                                float inner_sh = smoothstep(-0.056, 0.004, sd_sh) * wave_env * body_solid;
                                out_col.rgb *= 1.0 - inner_sh * 0.54;
                            }
                            if (sd > -0.095 && sd < 0.092) {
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
                    }
                } else if (use_collage_wave) {
                    float col_sh_band = (shaped_len < 0.15) ? 0.34 : 0.22;
                    if (wave_env > 0.002 && out_col.a > 0.02 && abs(sd) < col_sh_band) {
                        bool entering_collage = style_motion_mode > 0.5 && style_motion_mode < 1.5;
                        float body_solid = smoothstep(0.10, 0.55, out_col.a);

                        if (entering_collage) {
                            // 1. Cast drop shadow thrown by advancing thick cardstock onto outer Starry Night oil skin (analytic radial offset)
                            if (sd >= 0.0) {
                                float sd_sh = sd + (length(shaped - vec2(0.011, 0.020)) - shaped_len);
                                float cast_shadow = (1.0 - smoothstep(-0.006, 0.060, sd_sh)) * wave_env * body_solid;
                                out_col.rgb *= 1.0 - cast_shadow * 0.62;
                            }
                            if (sd > -0.130 && sd < 0.022) {
                                float pulp_jitter = (vnoise(shaped * 54.0) - 0.5) * 0.014;
                                float collar_jitter = (vnoise(shaped * 22.0 + vec2(7.3, 4.1)) - 0.5) * 0.026;
                                float fiber_grain = (hash21(floor(shaped * 360.0) + vec2(frame_idx * 11.3, 3.7)) - 0.5) * 0.06;
                                vec3 pulp_col = vec3(0.95, 0.90, 0.79) + vec3(fiber_grain);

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
                            }
                        } else {
                            // Exiting Collage -> Starry Night: Collage cardstock rips open from inside the whale's chest,
                            // casting an inward overhang shadow onto the revealed Starry Night impasto oil skin!
                            if (sd <= 0.0) {
                                float sd_sh = sd + (length(shaped - vec2(0.011, 0.020)) - shaped_len);
                                float inner_sh = smoothstep(-0.058, 0.006, sd_sh) * wave_env * body_solid;
                                out_col.rgb *= 1.0 - inner_sh * 0.56;
                            }
                            if (sd > -0.100 && sd < 0.098) {
                                float pulp_jitter = (vnoise(shaped * 54.0) - 0.5) * 0.014;
                                float collar_jitter = (vnoise(shaped * 22.0 + vec2(7.3, 4.1)) - 0.5) * 0.026;
                                float fiber_grain = (hash21(floor(shaped * 360.0) + vec2(frame_idx * 11.3, 3.7)) - 0.5) * 0.06;
                                vec3 pulp_col = vec3(0.95, 0.90, 0.79) + vec3(fiber_grain);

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
                    }
                } else {
                    // Smooth painterly inside-out brushstroke wave (future painterly forms A <-> B!)
                    if (wave_env > 0.002 && out_col.a > 0.02 && abs(sd) < 0.16) {
                        float body_solid = smoothstep(0.10, 0.55, out_col.a);
                        float sd_u = sd / 0.048;
                        float crest = exp(-(sd_u * sd_u)) * wave_env * body_solid;
                        vec3 crest_rgb = mix(morph_glow_color, morph_crest_color, smoothstep(-0.04, 0.02, sd));
                        out_col.rgb = mix(out_col.rgb, crest_rgb, crest * 0.65);
                    }
                }

                COLOR = out_col * modulate_color;
            }
        }

        // --- 8-form flashback death post-process (early-bypassed completely when alive or transparent!) ---
        if (death_active && COLOR.a > 0.0005) {
            float dd = clamp(death_dissolve, 0.0, 1.0);
            float dc = clamp(death_chroma, 0.0, 1.0);
            float dp = clamp(death_prism, 0.0, 1.0);
            float df = clamp(death_flash, 0.0, 1.0);

            // Shared local-space polar geometry evaluated only when prism or dissolve needs it (skips trig in Act I!)
            vec2 d_rel = vec2(0.0);
            float d_ang = 0.0;
            float d_radius = 1.0;
            float d_norm = 0.0;
            if (dp > 0.05 || dd > 0.001) {
                d_rel = local_pos - morph_origin;
                float d_r2 = dot(d_rel, d_rel);
                float d_len = (d_r2 > 0.0001) ? sqrt(d_r2) : 0.0;
                d_ang = (d_len > 0.001) ? atan(d_rel.y, d_rel.x) : 0.0;
                d_radius = max(morph_max_radius * 0.86, 1.0);
                d_norm = clamp(d_len / d_radius, 0.0, 1.0);
            }

            // 1. Pre-evaluate Act IV brushstroke erosion BEFORE chroma/prism/flash to skip all 8 texture taps on dissolved pixels!
            bool d_culled = false;
            float d_mask = 1.0;
            float d_wake = 0.0;
            float d_band = 0.0;
            float d_hot_lip = 0.0;
            float d_edge_grad = 0.0;
            float d_ember_env = 0.0;
            float d_brush_fbm = 0.0;
            if (dd > 0.001) {
                float core_stay = 1.0 - d_norm;
                // Slight upward-left retention bias so lower-right tail/belly dissolves slightly earlier than upper-left eye
                float ul_bias = clamp((-d_rel.x * 0.55 - d_rel.y * 0.85) / d_radius, -1.0, 1.0);
                d_brush_fbm = death_brush_fbm(d_rel, clock_t);
                float dust_grain = vnoise(d_rel * 0.058 + vec2(-clock_t * 1.2, clock_t * 2.4));

                float d_field = clamp(
                    core_stay * 0.56 + (ul_bias * 0.5 + 0.5) * 0.13 + d_brush_fbm * 0.25 + dust_grain * 0.06,
                    0.0,
                    1.0
                );
                float cutoff = mix(0.04, 1.06, dd);
                d_mask = smoothstep(cutoff - 0.085, cutoff + 0.025, d_field);
                d_wake = smoothstep(cutoff - 0.11, cutoff - 0.03, d_field)
                       * (1.0 - smoothstep(cutoff - 0.02, cutoff + 0.02, d_field));

                if (d_mask <= 0.001 && d_wake <= 0.001) {
                    d_culled = true;
                } else {
                    d_ember_env = smoothstep(0.0, 0.04, dd) * (1.0 - smoothstep(0.92, 0.995, dd));
                    d_band = smoothstep(cutoff - 0.018, cutoff + 0.024, d_field)
                           * (1.0 - smoothstep(cutoff + 0.024, cutoff + 0.125, d_field));
                    d_hot_lip = smoothstep(cutoff - 0.012, cutoff + 0.018, d_field)
                              * (1.0 - smoothstep(cutoff + 0.018, cutoff + 0.056, d_field));
                    d_edge_grad = smoothstep(cutoff + 0.005, cutoff + 0.095, d_field);
                }
            }

            if (d_culled) {
                COLOR = vec4(0.0);
            } else {
                vec3 rgb = COLOR.rgb;
                float out_a = COLOR.a;

                // 2. Double-exposure chromatic aberration & previous-form ghost echo on flashback beats
                if (dc > 0.0005) {
                    float body_a = smoothstep(0.08, 0.55, cur_base.a);
                    vec2 chroma_duv = vec2(0.0038, -0.0009) * dc;
                    vec2 uv_r = clamp(UV + chroma_duv, vec2(0.0005), vec2(0.9995));
                    vec2 uv_b = clamp(UV - chroma_duv, vec2(0.0005), vec2(0.9995));
                    vec4 s_r = texture(TEXTURE, uv_r);
                    vec4 s_b = texture(TEXTURE, uv_b);
                    // At dc <= 0.65 UV offset stays inside the 6 px atlas gutter; skip midpoint alpha taps unless dc > 0.65.
                    float mid_a_r = 1.0;
                    float mid_a_b = 1.0;
                    if (dc > 0.65) {
                        vec2 uv_mid_r = clamp(UV + chroma_duv * 0.5, vec2(0.0005), vec2(0.9995));
                        vec2 uv_mid_b = clamp(UV - chroma_duv * 0.5, vec2(0.0005), vec2(0.9995));
                        mid_a_r = texture(TEXTURE, uv_mid_r).a;
                        mid_a_b = texture(TEXTURE, uv_mid_b).a;
                    }
                    float w_r = smoothstep(0.18, 0.85, s_r.a) * smoothstep(0.18, 0.85, mid_a_r) * body_a;
                    float w_b = smoothstep(0.18, 0.85, s_b.a) * smoothstep(0.18, 0.85, mid_a_b) * body_a;
                    float dr = (s_r.r - cur_base.r) * style_tint.r * modulate_color.r;
                    float db = (s_b.b - cur_base.b) * style_tint.b * modulate_color.b;
                    rgb.r = clamp(rgb.r + dr * (0.90 * dc) * w_r, 0.0, 1.35);
                    rgb.b = clamp(rgb.b + db * (0.90 * dc) * w_b, 0.0, 1.35);

                    // Delicate inner-edge R/C fringe (never expands alpha past atlas padding)
                    float rim_r = body_a * (1.0 - smoothstep(0.15, 0.78, min(s_r.a, mid_a_r)));
                    float rim_b = body_a * (1.0 - smoothstep(0.15, 0.78, min(s_b.a, mid_a_b)));
                    rgb += (vec3(0.40, 0.07, 0.14) * rim_r + vec3(0.07, 0.28, 0.44) * rim_b) * (dc * 0.55) * modulate_color.rgb;

                    if (prev_skin_has_tex > 0.5) {
                        vec2 ghost_uv = clamp(UV + vec2(0.0024, -0.0014) * dc, vec2(0.0005), vec2(0.9995));
                        vec4 prev_g = texture(prev_skin_tex, ghost_uv);
                        float prev_mid_a = 1.0;
                        if (dc > 0.65) {
                            vec2 ghost_mid = clamp(UV + vec2(0.0012, -0.0007) * dc, vec2(0.0005), vec2(0.9995));
                            prev_mid_a = texture(prev_skin_tex, ghost_mid).a;
                        }
                        float ghost_a = smoothstep(0.15, 0.80, prev_g.a) * smoothstep(0.15, 0.80, prev_mid_a) * body_a;
                        vec3 ghost_col = mix(prev_g.rgb * prev_style_tint, death_edge_color, 0.34) * modulate_color.rgb;
                        rgb = mix(rgb, ghost_col, ghost_a * dc * 0.32) + ghost_col * (ghost_a * dc * 0.10);
                    }
                }

                // 3. Act III 8-hue spectral resonance corona & iridescent silhouette rim (4-tap rim gated on dp > 0.05)
                vec3 cached_prism_col = vec3(0.0);
                bool has_prism_col = false;
                if (dp > 0.05) {
                    float dp_vis = dp * smoothstep(0.05, 0.12, dp);
                    vec2 rim_step = TEXTURE_PIXEL_SIZE * 6.5;
                    float a_px = texture(TEXTURE, clamp(UV + vec2(rim_step.x, 0.0), vec2(0.0005), vec2(0.9995))).a;
                    float a_nx = texture(TEXTURE, clamp(UV - vec2(rim_step.x, 0.0), vec2(0.0005), vec2(0.9995))).a;
                    float a_py = texture(TEXTURE, clamp(UV + vec2(0.0, rim_step.y), vec2(0.0005), vec2(0.9995))).a;
                    float a_ny = texture(TEXTURE, clamp(UV - vec2(0.0, rim_step.y), vec2(0.0005), vec2(0.9995))).a;
                    float min_nbr = min(min(a_px, a_nx), min(a_py, a_ny));
                    float sil_rim = smoothstep(0.04, 0.62, clamp(cur_base.a - min_nbr, 0.0, 1.0));

                    float flow_n = vnoise(d_rel * 0.0075 + vec2(clock_t * 0.9, -clock_t * 0.55));
                    float swirl_phase = (d_ang + PI) / TAU + d_norm * 0.42 - clock_t * 0.58;
                    vec3 prism_col = death_eight_hue_spectrum(swirl_phase + (flow_n - 0.5) * 0.22);
                    cached_prism_col = prism_col;
                    has_prism_col = true;
                    float contour_wave = 0.5 + 0.5 * sin(d_norm * 18.0 - clock_t * 5.2 + flow_n * 5.0);
                    float contour_sheen = smoothstep(0.58, 0.96, contour_wave);

                    float core_falloff = 1.0 - smoothstep(0.0, 0.46, d_norm);
                    float core_glow = core_falloff * core_falloff;
                    vec3 pearl_core = mix(vec3(1.00, 0.97, 0.89), death_edge_color, 0.35) * modulate_color.rgb;

                    // Preserve dark eye, silhouette contour & belly groove contrast
                    float luma_p = dot(rgb, vec3(0.299, 0.587, 0.114));
                    float detail_keep = smoothstep(0.05, 0.36, luma_p);
                    vec3 tinted_prism = prism_col * modulate_color.rgb;
                    rgb = mix(rgb, mix(rgb, tinted_prism, 0.55), dp_vis * (0.14 + 0.24 * contour_sheen) * (0.30 + 0.70 * detail_keep));
                    rgb = mix(rgb, max(rgb, pearl_core), dp_vis * core_glow * 0.34 * (0.28 + 0.72 * detail_keep));
                    rgb = mix(rgb, tinted_prism * 1.18, dp_vis * sil_rim * 0.72) + tinted_prism * (dp_vis * sil_rim * 0.24);
                }

                // 4. Hitstop & climax warm pearl-gold luminance pulse (luma-aware so eye & folds stay readable)
                if (df > 0.0005) {
                    float luma_f = dot(rgb, vec3(0.299, 0.587, 0.114));
                    float contrast_mask = mix(0.30, 0.92, smoothstep(0.04, 0.52, luma_f));
                    float lift = df * contrast_mask * 0.82;
                    vec3 flash_col = mix(vec3(0.98, 0.96, 0.90), death_edge_color, 0.30) * modulate_color.rgb;
                    rgb = mix(rgb, flash_col, lift) + flash_col * (df * df * 0.12 * smoothstep(0.18, 0.85, luma_f));
                }

                // 5. Act IV luminous brushstroke ember lip & stardust pinpricks (spectrum gated to active edge, reused from prism!)
                if (dd > 0.001) {
                    float d_pinprick = 0.0;
                    if (d_band > 0.001 || d_hot_lip > 0.001 || d_wake > 0.001) {
                        vec3 dissolve_prism = has_prism_col
                            ? cached_prism_col
                            : death_eight_hue_spectrum(
                                (d_ang + PI) / TAU + d_brush_fbm * 0.45 - clock_t * 0.42
                            );
                        vec3 turquoise_prism = mix(vec3(0.20, 0.92, 0.96), dissolve_prism, 0.56);
                        vec3 warm_gold = mix(death_edge_color, vec3(1.00, 0.84, 0.38), 0.28);

                        if (d_band > 0.001 || d_hot_lip > 0.001) {
                            float grad_t = clamp(d_edge_grad * 0.82 + (d_brush_fbm - 0.5) * 0.24, 0.0, 1.0);
                            vec3 ember_col = mix(warm_gold, turquoise_prism, grad_t) * 1.18 * modulate_color.rgb;
                            vec3 hot_col = mix(vec3(1.00, 0.97, 0.88), death_edge_color, 0.32) * modulate_color.rgb;

                            rgb = mix(rgb, ember_col, clamp(d_band * 0.92 * d_ember_env, 0.0, 1.0));
                            // Soft highlight shoulder keeps the ivory-gold hot inner crest vivid without flat white clipping
                            vec3 crest_shoulder = max(vec3(1.18) - rgb * 0.62, vec3(0.18));
                            rgb += hot_col * crest_shoulder * (d_hot_lip * 0.56 * d_ember_env);
                            rgb = min(rgb, vec3(1.22));
                        }

                        // Shimmering stardust pinpricks lifting right off the dissolving edge
                        if (d_wake > 0.001) {
                            float dust_spark = hash21(floor(d_rel * 0.14 + vec2(0.0, clock_t * 8.0)));
                            d_pinprick = smoothstep(0.90, 0.985, dust_spark) * d_wake * d_ember_env;
                            if (d_pinprick > 0.01) {
                                vec3 spark_col = mix(warm_gold, turquoise_prism, fract(dust_spark * 37.0)) * 1.28 * modulate_color.rgb;
                                rgb = mix(rgb, min(spark_col, vec3(1.28)), d_pinprick);
                            }
                        }
                    }

                    out_a *= clamp(d_mask + d_pinprick * 0.85, 0.0, 1.0);
                }

                COLOR = vec4(rgb, out_a);
            }
        }
    }
}
