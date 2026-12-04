// Luxury lineless optical translucent glacier-crystal spires & icicles shader for ThingsFrozen ("冻结").
// ZERO dark comic outline artifacts: enhances internal sapphire-to-diamond caustic refraction,
// iridescent diagonal prism light sweep, pinpoint diamond sparkle, Voronoi stress cracks (2 -> 1),
// and cellular Voronoi shard shatter.
shader_type canvas_item;
render_mode blend_mix;

uniform float effect_amount : hint_range(0.0, 1.0) = 1.0;
uniform float frost_energy : hint_range(0.5, 2.5) = 1.14;
uniform float crack_flash : hint_range(0.0, 1.0) = 0.0;
uniform float crack_stage : hint_range(0.0, 1.0) = 0.0;
uniform float shatter_progress : hint_range(0.0, 1.0) = 0.0;
uniform float shimmer_speed : hint_range(0.2, 8.0) = 1.9;
uniform float shimmer_strength : hint_range(0.0, 1.0) = 0.38;
uniform float phase_offset = 0.0;
uniform float time_sec = -1.0;

varying vec4 vertex_color;

vec2 hash22(vec2 p) {
    p = vec2(dot(p, vec2(127.1, 311.7)), dot(p, vec2(269.5, 183.3)));
    return fract(sin(p) * 43758.5453);
}

float hash21(vec2 p) {
    p = fract(p * vec2(127.1, 311.7));
    p += dot(p, p + 34.23);
    return fract(p.x * p.y);
}

vec2 voronoi_shards(vec2 x) {
    vec2 n = floor(x);
    vec2 f = fract(x);
    vec2 mg = vec2(0.0);
    vec2 mr = vec2(0.0);
    float md = 8.0;
    float cid = 0.0;
    for (int j = -1; j <= 1; j++) {
        for (int i = -1; i <= 1; i++) {
            vec2 g = vec2(float(i), float(j));
            vec2 o = 0.15 + 0.70 * hash22(n + g);
            vec2 r = g + o - f;
            float d = dot(r, r);
            if (d < md) {
                md = d;
                mr = r;
                mg = g;
                cid = hash21(n + g);
            }
        }
    }
    float edge_d = 8.0;
    for (int j = -1; j <= 1; j++) {
        for (int i = -1; i <= 1; i++) {
            vec2 g = mg + vec2(float(i), float(j));
            vec2 o = 0.15 + 0.70 * hash22(n + g);
            vec2 r = g + o - f;
            if (dot(mr - r, mr - r) > 0.0001) {
                edge_d = min(edge_d, dot(0.5 * (mr + r), normalize(r - mr)));
            }
        }
    }
    return vec2(edge_d, cid);
}

void vertex() {
    vertex_color = COLOR;
}

void fragment() {
    float t = (time_sec >= 0.0 ? time_sec : TIME) + phase_offset;
    vec4 tex = texture(TEXTURE, UV);

    if (tex.a < 0.004) {
        COLOR = vec4(0.0);
    } else {
        float luma = dot(tex.rgb, vec3(0.22, 0.44, 0.34));
        float spec = smoothstep(0.32, 0.88, luma);

        // Crisp diagonal stylized sheen across flat-faceted gouache crystal planes
        float st = t * shimmer_speed;
        float diag = UV.x * 2.1 + UV.y * 1.6 - st * 0.34;
        float sweep = pow(max(0.0, 0.5 + 0.5 * sin(diag * 3.14159)), 8.0);

        vec3 sheen_tint = vec3(0.74, 0.96, 1.00);
        vec3 col = tex.rgb * vertex_color.rgb * frost_energy;
        col += sheen_tint * sweep * shimmer_strength * (0.42 + 0.58 * spec);

        // Clean geometric Voronoi fracture cracks across crystal spires when cracked (2 -> 1)!
        vec2 vor = voronoi_shards(vec2(UV.x, UV.y * 1.5) * 6.5 + vec2(1.9, 1.3));
        float fracture = 1.0 - smoothstep(0.010, 0.036, vor.x);
        float crack_vis = clamp(crack_stage + shatter_progress * 1.25 + crack_flash * 0.6, 0.0, 1.0);
        col = mix(col, vec3(0.96, 0.99, 1.00) * 1.48, fracture * crack_vis * 0.78);

        // Crisp icy cyan-white impact flash
        col = mix(col, vec3(0.86, 0.98, 1.00) * 1.50, crack_flash * (0.40 + 0.60 * luma));

        // Cellular shard disintegration on shatter / crystalline freeze-in on apply
        float dissolve = 1.0;
        if (shatter_progress > 0.001) {
            float cut = shatter_progress * 1.18;
            float cell_key = clamp(vor.y * 0.72 + luma * 0.28, 0.0, 1.0);
            float alive = smoothstep(cut - 0.14, cut + 0.06, cell_key);
            float burst = alive * (1.0 - alive) * 4.0;
            col += vec3(0.88, 0.99, 1.00) * burst * 0.92;
            dissolve = alive;
        } else if (effect_amount < 0.998) {
            float key_val = clamp(luma * 0.52 + vor.y * 0.48, 0.0, 1.0);
            float cutoff = (1.0 - effect_amount) * 1.16;
            dissolve = smoothstep(cutoff - 0.14, cutoff + 0.08, key_val) * smoothstep(0.0, 0.06, effect_amount);
        }

        COLOR = vec4(clamp(col, vec3(0.0), vec3(1.85)), tex.a * vertex_color.a * dissolve);
    }
}
