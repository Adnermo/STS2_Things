// High-craft dark-fantasy optical fire plume shader for ThingsAflame ("着火").
// Drives lineless painted silky fire plumes (`aflame_card_rim.png`) with real-time upward-rising
// fluid curl advection (`flow_noise`), blackbody core heat breathing, urgency intensification,
// floating incandescent ember glints, and mode-aware apply / extinguish / burn_up transitions.
shader_type canvas_item;
render_mode blend_mix;

uniform sampler2D flow_noise : repeat_enable, filter_linear;
uniform float effect_amount : hint_range(0.0, 1.0) = 1.0;
uniform float dissolve_mode : hint_range(0.0, 2.0) = 0.0; // 0 = apply, 1 = extinguish, 2 = burn_up
uniform float flame_energy : hint_range(0.5, 2.5) = 1.18;
uniform float burn_flash : hint_range(0.0, 1.0) = 0.0;
uniform float urgency : hint_range(0.0, 1.0) = 0.0;
uniform float phase_offset = 0.0;
uniform float time_sec = -1.0;

varying vec4 vertex_color;

float sd_round_box(vec2 p, vec2 b, float r) {
    vec2 q = abs(p) - b + vec2(r);
    return length(max(q, vec2(0.0))) + min(max(q.x, q.y), 0.0) - r;
}

void vertex() {
    vertex_color = COLOR;
}

void fragment() {
    float t = (time_sec >= 0.0 ? time_sec : TIME) + phase_offset;
    vec2 uv = UV;
    // Aspect-corrected distance outside the exact STS2 300x422 card bevel inside 440x660
    vec2 p = (uv - vec2(0.5)) * vec2(1.0, 1.5);
    float card_sdf = sd_round_box(p, vec2(0.336, 0.474), 0.036);

    // 1. Anchored fluid upward curl advection:
    //    - Flame roots gripping the scorched card bevel stay firmly seated (`sway_mask ~ 0.08`)
    //    - Slender outer flame tips wave, curl, and lick upward continuously in real time!
    float sway_mask = smoothstep(-0.015, 0.13, card_sdf);
    float spd = 1.0 + 0.28 * urgency;

    vec4 fn_macro = texture(flow_noise, vec2(uv.x * 1.15, uv.y * 1.45) + vec2(sin(t * 0.48) * 0.025, t * 0.42 * spd));
    vec4 fn_fine  = texture(flow_noise, vec2(uv.x * 2.10, uv.y * 2.55) + vec2(-0.14, t * 0.86 * spd));

    // Upward buoyant shear + delicate S-curve horizontal curl (keeps flame tips silky & alive!)
    float curl_x = ((fn_macro.r - 0.5) * 0.018 + (fn_fine.g - 0.5) * 0.011 + sin(uv.y * 13.0 + t * 4.4 * spd) * 0.0042)
                 * (0.14 + 0.86 * sway_mask) * (1.0 + 0.22 * urgency);
    // Subtle vertical breath & upward stretch (slight stretch on burn_up!)
    float stretch_y = (dissolve_mode > 1.5 ? 0.014 * (1.0 - effect_amount) : 0.0);
    float curl_y = ((fn_macro.g - 0.5) * 0.016 + (fn_fine.r - 0.5) * 0.009 + stretch_y)
                 * (0.16 + 0.84 * sway_mask);

    vec2 sample_uv = clamp(uv + vec2(curl_x, curl_y), vec2(0.002), vec2(0.998));
    vec4 tex = texture(TEXTURE, sample_uv);

    // Soft rising heat-wisp echo reinforcing painterly glowing flame tips without blurring core brushwork
    vec2 echo_uv = clamp(uv + vec2(curl_x * 1.35, curl_y * 1.25 + 0.009 * sway_mask), vec2(0.002), vec2(0.998));
    vec4 tex_echo = texture(TEXTURE, echo_uv);

    float base_a = max(tex.a, tex_echo.a * 0.28 * fn_fine.g);
    if (base_a < 0.004) {
        COLOR = vec4(0.0);
    } else {
        vec3 base_rgb = mix(tex_echo.rgb * vec3(1.0, 0.56, 0.22), tex.rgb, smoothstep(0.03, 0.24, tex.a));
        float luma = dot(base_rgb, vec3(0.30, 0.56, 0.14));

        // 2. Painterly luminous heat wave rippling upward through the oil-gouache flame brushwork
        float wave = fn_macro.g * 0.58 + fn_fine.g * 0.42;
        float flicker = 0.90 + 0.24 * wave + 0.07 * sin(t * 6.8 + uv.y * 14.0);
        float energy = flame_energy * 1.08 * flicker * (1.0 + 0.22 * urgency);

        vec3 col = base_rgb * energy;
        // Luminous amber-gold core glow on rising heat crests
        float hot_thread = smoothstep(0.48, 0.88, luma * (0.80 + 0.42 * wave));
        col += vec3(1.00, 0.64, 0.18) * hot_thread * (0.26 + 0.24 * urgency);
        col += vec3(1.00, 0.92, 0.60) * smoothstep(0.76, 0.97, luma * wave) * (0.18 + 0.20 * urgency);

        // Subtle animated tip breath on outer translucent glow halo
        float tip_breath = mix(1.0, 0.84 + 0.34 * wave, sway_mask * (1.0 - smoothstep(0.28, 0.72, tex.a)));
        float alpha = clamp(base_a * tip_breath, 0.0, 1.0);

        // Flash on apply / burn_up
        if (burn_flash > 0.001) {
            vec3 flash_c = mix(vec3(1.0, 0.52, 0.12), vec3(1.0, 0.94, 0.66), smoothstep(0.25, 0.85, luma));
            col = mix(col, flash_c * 1.42, burn_flash * 0.62);
        }

        // 3. Mode-aware organic apply / extinguish / burn_up transitions
        if (effect_amount < 0.998) {
            if (dissolve_mode < 0.5) {
                // Apply: swift organic ignition sweeping upward from lower-left to upper-right crown
                float key = clamp((1.0 - uv.y) * 0.42 + luma * 0.36 + fn_macro.r * 0.22, 0.0, 1.0);
                float cut = (1.0 - effect_amount) * 1.18;
                alpha *= smoothstep(cut - 0.18, cut + 0.10, key) * smoothstep(0.0, 0.06, effect_amount);
            } else if (dissolve_mode < 1.5) {
                // Extinguish: silky fire cools into delicate silvery-charcoal curling smoke wisps & fades
                float cool = 1.0 - effect_amount;
                vec3 ash_smoke = vec3(luma * 0.46 + 0.16, luma * 0.44 + 0.16, luma * 0.50 + 0.19);
                col = mix(col, ash_smoke, cool * 0.94);
                float key = clamp(luma * 0.48 + fn_macro.r * 0.30 + (1.0 - uv.y) * 0.22, 0.0, 1.0);
                float cut = (1.0 - effect_amount) * 1.18;
                alpha *= smoothstep(cut - 0.22, cut + 0.12, key) * smoothstep(0.0, 0.06, effect_amount);
            } else {
                // Burn-Up: golden-crimson surge & upward ember evaporation!
                float key = clamp((1.0 - uv.y) * 0.46 + luma * 0.34 + fn_fine.g * 0.20, 0.0, 1.0);
                float cut = (1.0 - effect_amount) * 1.18;
                float d = smoothstep(cut - 0.20, cut + 0.10, key) * smoothstep(0.0, 0.07, effect_amount);
                float blaze = d * (1.0 - d) * 4.0;
                col += vec3(1.0, 0.80, 0.28) * blaze * 0.95;
                alpha *= d;
            }
        }

        if (alpha < 0.004) {
            COLOR = vec4(0.0);
        } else {
            COLOR = vec4(clamp(col * vertex_color.rgb, vec3(0.0), vec3(1.85)), alpha * vertex_color.a);
        }
    }
}
