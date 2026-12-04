shader_type canvas_item;
render_mode unshaded, blend_add;

// Synchronized campfire flicker shader for masked prop firelight overlays
// (hearth inner-stone fire bounce, waiting-bench wood slats bounce, brass curb sheen).
// Exact 4.0s harmonic loop matching BrazierFloorPool & BrazierCoreGlow!

uniform float time_sec = -1.0;
uniform float phase_offset = 0.0;
uniform float base_strength : hint_range(0.0, 1.5) = 0.92;
uniform float flicker_amp : hint_range(0.0, 0.35) = 0.14;

const float OMEGA = 1.5707963268; // TAU / 4.0s -> exact seamless 4-second loop

varying vec4 v_modulate;

void vertex() {
	v_modulate = COLOR;
}

void fragment() {
	vec4 tex = texture(TEXTURE, UV);
	if (tex.a <= 0.004) {
		discard;
	}

	float t = (time_sec >= 0.0 ? time_sec : TIME) + phase_offset;
	float pulse = 1.0
		+ sin(t * OMEGA * 2.0) * flicker_amp * 0.62
		+ sin(t * OMEGA * 4.0 + 1.3 + UV.x * 2.5) * flicker_amp * 0.38;

	float mul = base_strength * pulse;
	COLOR = vec4(tex.rgb * mul, tex.a * clamp(mul, 0.0, 1.0)) * v_modulate;
}
