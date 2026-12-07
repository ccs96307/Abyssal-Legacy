shader_type canvas_item;

#include "res://World/TravelerReveal.gdshaderinc"

global uniform vec2 campaign_traveler;

uniform int motion_category = 0; // tent, tree, flowers, banner, fire
uniform float motion_strength : hint_range(0.0, 2.0) = 1.0;
uniform float wind_amount = 1.0;
uniform float time_seconds = 0.0;
uniform float motion_rate = 1.0;
uniform float flame_time = 0.0;
uniform float phase_offset = 0.0;
uniform bool support_mask_enabled = false;
uniform sampler2D support_mask : hint_default_white, filter_nearest, repeat_disable;
uniform bool traveler_reveal_enabled = false;

varying vec4 item_modulate;
varying vec2 traveler_canvas_position;
varying float traveler_depth;

float soft_gate(float value, float low, float high) {
	return smoothstep(low, high, value);
}

void vertex() {
	item_modulate = COLOR;
	traveler_canvas_position = (MODEL_MATRIX * vec4(VERTEX, 0.0, 1.0)).xy;
	traveler_depth = MODEL_MATRIX[3].y - campaign_traveler.y;
}

void fragment() {
	float t = motion_category == 4 ? flame_time : time_seconds * motion_rate + phase_offset;
	float x = UV.x;
	float y = UV.y;
	float deform_mask = 1.0;
	float pin = 0.0;
	if (motion_category == 0) {
		// Tent cloth: ridge and two ground corners are anchored. Use a supplied
		// mask to keep poles, guy lines, and seams fully rigid.
		deform_mask = soft_gate(y, 0.10, 0.24) * (1.0 - soft_gate(y, 0.88, 0.99));
		float side_pin = min(soft_gate(x, 0.01, 0.11), 1.0 - soft_gate(x, 0.89, 0.99));
		pin = max(1.0 - side_pin, 1.0 - soft_gate(y, 0.01, 0.12));
	} else if (motion_category == 1) {
		// Tree art: upper canopy only; trunk remains anchored.
		deform_mask = 1.0 - soft_gate(y, 0.50, 0.72);
		pin = soft_gate(y, 0.72, 0.90);
	} else if (motion_category == 2) {
		// Flower heads/petals flutter; stems and the bottom of the sprite stay put.
		deform_mask = 1.0 - soft_gate(y, 0.56, 0.82);
		pin = soft_gate(y, 0.72, 0.94);
	} else if (motion_category == 3) {
		// Pennant cloth is a separate padded sprite; pin its left edge to the pole.
		deform_mask = soft_gate(x, 0.26, 0.36) * (1.0 - soft_gate(x, 0.88, 0.99));
		pin = 1.0 - soft_gate(x, 0.26, 0.36);
	} else {
		if (motion_category == 4) {
			// Firepit art: flicker only in the upper half where flame pixels belong.
			deform_mask = 1.0 - soft_gate(y, 0.40, 0.67);
			pin = soft_gate(y, 0.60, 0.82);
		} else {
			// Hanging clothes are anchored along the top line; the supplied mask
			// isolates the two fabric drops from pegs, cord, and ground props.
			deform_mask = soft_gate(y, 0.08, 0.20) * (1.0 - soft_gate(y, 0.88, 0.99));
			pin = 1.0 - soft_gate(y, 0.02, 0.17);
		}
	}
	if (support_mask_enabled) {
		deform_mask *= texture(support_mask, UV).r;
	}
	float pin_weight = 1.0 - pin;
	float slow_wave = sin(y * 10.5 - t * (TAU * 0.5) + x * 3.1);
	float fast_wave = sin(y * 23.0 - t * (TAU * 1.0) + x * 5.0 + 1.1);
	float gust = 0.55 + 0.45 * sin(t * (TAU * 0.5) + 0.6);
	float amplitude = 0.010 * motion_strength * wind_amount * gust;
	vec2 warped_uv = UV;
	if (motion_category == 0) {
		// Guyed canvas stays taut until a rounded shared gust loads its broad
		// panels. The ridge, seams, tie-outs and hem remain fixed by the masks.
		float panel = sin(PI * clamp(x, 0.0, 1.0)) * sin(PI * clamp(y, 0.0, 1.0));
		float gust_load = smoothstep(0.62, 1.02, wind_amount);
		float pressure = 0.75 + 0.25 * cos((t - 3.8) * (TAU * 0.11));
		float tent_billow = panel * gust_load * pressure * motion_strength;
		warped_uv += deform_mask * pin_weight * TEXTURE_PIXEL_SIZE
			* vec2(0.42 * tent_billow, 0.55 * tent_billow);
	} else if (motion_category == 3) {
		// A small traveling ripple grows from the pole toward the free edge. The
		// isolated padded cloth canvas contains every sample, so no background
		// pixels can leak into the animated pennant at gameplay zoom.
		float free_end = pin_weight;
		float flag_phase = x * 5.0 - t * (TAU * 0.50);
		float flag_motion = free_end * motion_strength * wind_amount;
		warped_uv += TEXTURE_PIXEL_SIZE * flag_motion
			* vec2(0.22 * cos(flag_phase), 1.10 * sin(flag_phase));
	} else if (motion_category == 4) {
		float tongue = sin(y * 15.0 - t * (TAU * 8.0) + x * 4.5);
		float rise = sin(t * (TAU * 8.0) + x * 9.0);
		warped_uv += deform_mask * pin_weight * motion_strength * TEXTURE_PIXEL_SIZE
			* vec2(1.35 * tongue, 0.95 * rise);
	} else {
		warped_uv.x += deform_mask * pin_weight * amplitude * (slow_wave + 0.28 * fast_wave);
		warped_uv.y += deform_mask * pin_weight * amplitude * 0.20 * sin(x * 13.0 - t * (TAU * 0.5));
	}
	vec4 texel = texture(TEXTURE, warped_uv);
	float folds = sin((x * 9.0 + y * 2.5) - t * (TAU * 0.5)) * sin(y * 15.0 - t * (TAU * 1.0));
	float light_amount = 0.018 * folds * deform_mask * pin_weight * wind_amount;
	if (motion_category == 0) {
		// A single, broad pressure highlight is easier to read than noisy
		// moving folds and fades with the same gust that moves the canvas.
		float panel = sin(PI * clamp(x, 0.0, 1.0)) * sin(PI * clamp(y, 0.0, 1.0));
		float gust_load = smoothstep(0.62, 1.02, wind_amount);
		light_amount = 0.055 * gust_load * panel * deform_mask * pin_weight;
	} else if (motion_category == 3) {
		float flag_phase = x * 5.0 - t * (TAU * 0.50);
		light_amount = 0.065 * sin(flag_phase) * deform_mask * pin_weight * wind_amount;
	}
	if (motion_category == 4) {
		// Flame contours and intensity share a slowed clock with the firelight.
		float flicker = 0.52 + 0.30 * sin(t * (TAU * 4.0) + x * 8.0)
			+ 0.18 * sin(t * (TAU * 8.0) + y * 5.0 + 1.2);
		light_amount = 0.20 * flicker * deform_mask;
	}
	COLOR = texel * item_modulate;
	COLOR.rgb *= 1.0 + light_amount;
	if (traveler_reveal_enabled && traveler_depth > 0.0) {
		COLOR.a *= traveler_opacity(traveler_canvas_position - campaign_traveler);
	}
}
