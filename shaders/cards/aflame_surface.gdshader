// Stylized 2D painterly scorched parchment edge, clean luminous molten ember seam,
// warm rising hearth glow, and bold painterly diagonal incineration wave (`burn_up`)
// for ThingsAflame ("着火"). Designed to harmonize seamlessly with Slay the Spire 2's
// stylized gouache card art (neither cheap cartoon outlines nor noisy photorealism).
shader_type canvas_item;
render_mode blend_mix;

uniform sampler2D noise_tex : repeat_enable, filter_linear;
uniform float effect_amount : hint_range(0.0, 1.0) = 1.0;
uniform float burn_sweep : hint_range(0.0, 1.0) = 0.0;
uniform float cool_amount : hint_range(0.0, 1.0) = 0.0;
uniform float urgency : hint_range(0.0, 1.0) = 0.0;
uniform float phase_offset = 0.0;
uniform float time_sec = -1.0;

varying vec4 vertex_color;

void vertex() {
    vertex_color = COLOR;
}

void fragment() {
    float t = (time_sec >= 0.0 ? time_sec : TIME) + phase_offset;
    vec2 uv = UV;
    float card_mask = texture(TEXTURE, uv).a;
    if (card_mask <= 0.004) {
        discard;
    }
    vec2 asp = vec2(uv.x, uv.y * 1.406);

    // Broader, cleaner painterly brush-scale noise (avoids gritty photoreal micro-speckle!)
    vec2 asp_rot = vec2(asp.x * 0.819 - asp.y * 0.574, asp.x * 0.574 + asp.y * 0.819);
    vec4 n_char  = texture(noise_tex, asp * 0.62 + vec2(0.0, t * 0.025));
    vec4 n_char2 = texture(noise_tex, asp_rot * 0.96 + vec2(0.31, 0.17));
    vec4 n_ember = texture(noise_tex, asp * 0.78 + vec2(sin(t * 0.5) * 0.02, t * 0.18));
    vec4 n_wisp  = texture(noise_tex, asp * 0.72 + vec2(0.0, t * 0.42));

    // Clean graphic ember-plate pattern (large stylized painted plates, zero noisy micro-grid!)
    float plate_field = smoothstep(0.32, 0.74, n_ember.r * 0.56 + n_char2.b * 0.44);

    // 1. Balanced painterly charred corners & edges around ALL 4 sides (zero top-right skew; orb stays clear!)
    float d_bl = length((uv - vec2(0.02, 0.98)) * vec2(1.36, 1.28));
    float d_br = length((uv - vec2(0.98, 0.98)) * vec2(1.36, 1.28));
    float d_tr = length((uv - vec2(0.98, 0.03)) * vec2(1.42, 1.50));
    float d_tl_top = length((uv - vec2(0.32, 0.02)) * vec2(1.65, 2.15));
    float d_ul_side = length((uv - vec2(0.02, 0.36)) * vec2(2.20, 1.60));
    float orb_clear = smoothstep(0.15, 0.28, length((uv - vec2(0.06, 0.06)) * vec2(1.0, 1.38)));

    float jagged = (n_char.r * 0.70 + n_char2.r * 0.30) - 0.5;
    float bl_burn = 1.0 - smoothstep(0.07, 0.29, d_bl + jagged * 0.12);
    float br_burn = 1.0 - smoothstep(0.07, 0.29, d_br + jagged * 0.12);
    float tr_burn = 1.0 - smoothstep(0.06, 0.26, d_tr + jagged * 0.11);
    float tl_burn = 1.0 - smoothstep(0.04, 0.20, d_tl_top + jagged * 0.09);
    float ul_burn = 1.0 - smoothstep(0.04, 0.20, d_ul_side + jagged * 0.09);
    float bot_burn = (1.0 - smoothstep(0.01, 0.068, 1.0 - uv.y + jagged * 0.042));
    float top_burn = (1.0 - smoothstep(0.01, 0.056, uv.y + jagged * 0.038)) * smoothstep(0.18, 0.30, uv.x);
    float side_burn = (1.0 - smoothstep(0.01, 0.052, min(uv.x, 1.0 - uv.x) + jagged * 0.035));
    float scorch = clamp(max(max(max(bl_burn, br_burn), max(tr_burn, max(tl_burn, ul_burn))), max(bot_burn, max(top_burn, side_burn * 0.86))), 0.0, 1.0) * orb_clear;

    // Stylized 3-step painterly burnt paper anatomy (crisp, decisive gouache bands — never muddy!):
    //   - Deep warm umber-charcoal corner (not pure pitch black)
    //   - Clean luminous molten tangerine-gold burning lip
    //   - Soft warm toasted amber wash bleeding gently inward
    float soot_mask = smoothstep(0.58, 0.72, scorch);
    float ember_line = smoothstep(0.36, 0.50, scorch) * (1.0 - smoothstep(0.54, 0.68, scorch));
    float warm_wash = smoothstep(0.14, 0.40, scorch) * (1.0 - soot_mask);

    float pulse = 0.84 + 0.22 * sin(t * 4.8 + n_ember.g * 5.0) + 0.22 * urgency;
    float ember_vein = smoothstep(0.68, 0.86, plate_field) * soot_mask;

    // 2. Clean warm firelight rim glow (oval text & portrait center 100% untouched & readable!)
    vec2 cp = (uv - vec2(0.50, 0.52)) * vec2(1.82, 1.30);
    float edge_ring = smoothstep(0.52, 0.96, length(cp));
    float heat_veil = smoothstep(0.38, 0.78, n_wisp.g * 0.65 + n_wisp.r * 0.35)
                    * (edge_ring * 0.44 + smoothstep(0.68, 0.98, uv.y) * 0.28) * orb_clear;

    float edge_d = min(min(uv.x, 1.0 - uv.x), min(uv.y, 1.0 - uv.y) * 1.35);
    float hot_bevel = (1.0 - smoothstep(0.0, 0.036, edge_d)) * (0.28 + 0.18 * n_wisp.g + 0.22 * urgency) * orb_clear;

    // 3. Curated STS2 painterly gouache fire palette (matches Bash/Pain warm vermilion -> tangerine -> butter-gold!)
    vec3 col_soot    = vec3(0.11, 0.042, 0.028);
    vec3 col_sepia   = vec3(0.38, 0.11, 0.03);
    vec3 col_vermil  = vec3(0.86, 0.20, 0.04);
    vec3 col_tanger  = vec3(1.00, 0.50, 0.09);
    vec3 col_saffron = vec3(1.00, 0.86, 0.36) * 1.24;

    vec3 veil_col = mix(col_vermil, col_tanger, smoothstep(0.45, 0.78, n_wisp.g));
    vec3 col = veil_col;
    float alpha = clamp(heat_veil * 0.34 + hot_bevel * 0.42, 0.0, 0.56);

    col = mix(col, col_sepia, warm_wash * 0.52);
    alpha = max(alpha, warm_wash * 0.32);

    vec3 seam_col = mix(col_tanger, col_saffron, smoothstep(0.36, 0.78, n_ember.g * pulse));
    float seam_a = clamp(ember_line * (0.80 + 0.20 * n_ember.g) * pulse, 0.0, 0.94);
    col = mix(col, seam_col, clamp(seam_a * 1.2, 0.0, 1.0));
    alpha = max(alpha, seam_a);

    vec3 char_col = mix(col_soot, vec3(0.98, 0.44, 0.08) * 1.32, ember_vein * pulse);
    col = mix(col, char_col, soot_mask * 0.90);
    alpha = max(alpha, soot_mask * 0.78);

    // 4. Bold stylized painterly diagonal incineration sweep on `burn_up`
    if (burn_sweep > 0.001) {
        float diag = (1.0 - uv.y) * 0.76 + uv.x * 0.24 + jagged * 0.18;
        float front = mix(-0.20, 1.34, burn_sweep);
        float burned = 1.0 - smoothstep(front - 0.05, front + 0.04, diag);
        // Clean sculpted 2-band stylized flame wave front!
        float blaze_outer = smoothstep(front - 0.13, front - 0.02, diag) * (1.0 - smoothstep(front + 0.02, front + 0.11, diag));
        float blaze_d = (diag - front) / 0.048;
        float blaze_core  = exp(-(blaze_d * blaze_d));
        float ash_fade = 1.0 - smoothstep(0.56, 1.0, burn_sweep);
        vec3 coal_bed = mix(vec3(0.11, 0.038, 0.026), vec3(0.98, 0.42, 0.07) * 1.32, smoothstep(0.58, 0.80, plate_field));
        vec3 inc_col = mix(coal_bed, col_tanger * 1.25, blaze_outer * 0.88);
        inc_col = mix(inc_col, vec3(1.0, 0.92, 0.56) * 1.48, clamp(blaze_core * 1.25, 0.0, 1.0));
        col = mix(col, inc_col, clamp(burned * 0.88 + blaze_outer * 0.82 + blaze_core, 0.0, 1.0));
        alpha = max(alpha, clamp(burned * 0.84 * ash_fade + max(blaze_outer * 0.88, blaze_core * 0.98), 0.0, 1.0));
    }

    // 5. Extinguish cooling: embers cool smoothly into warm slate ash and dissolve
    if (cool_amount > 0.001) {
        float luma = dot(col, vec3(0.299, 0.587, 0.114));
        vec3 ash_col = vec3(luma * 0.58 + 0.18, luma * 0.57 + 0.19, luma * 0.64 + 0.22);
        col = mix(col, ash_col, cool_amount * 0.90);
    }

    // 6. Smooth organic apply / extinguish dissolve
    float dissolve = 1.0;
    if (effect_amount < 0.998) {
        float key = clamp((1.0 - uv.y) * 0.44 + scorch * 0.30 + n_char.r * 0.26, 0.0, 1.0);
        float cut = (1.0 - effect_amount) * 1.18;
        dissolve = smoothstep(cut - 0.18, cut + 0.10, key) * smoothstep(0.0, 0.06, effect_amount);
    }

    COLOR = vec4(clamp(col * vertex_color.rgb, vec3(0.0), vec3(1.75)), alpha * vertex_color.a * dissolve * card_mask);
}
