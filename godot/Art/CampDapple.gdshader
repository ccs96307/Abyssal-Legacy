shader_type canvas_item;
render_mode unshaded;

uniform float time_seconds = 0.0;
uniform float shadow_strength : hint_range(0.0, 1.0) = 0.42;
uniform vec2 shadow_centers[8];
uniform vec2 shadow_radii[8];
uniform float source_strengths[8];
uniform int shadow_count = 0;

varying vec2 world_position;
varying vec4 item_modulate;

float hash21(vec2 p) {
	p = fract(p * vec2(123.34, 456.21));
	p += dot(p, p + 45.32);
	return fract(p.x * p.y);
}

float value_noise(vec2 p) {
	vec2 i = floor(p);
	vec2 f = fract(p);
	f = f * f * (3.0 - 2.0 * f);
	return mix(mix(hash21(i), hash21(i + vec2(1.0, 0.0)), f.x),
		mix(hash21(i + vec2(0.0, 1.0)), hash21(i + vec2(1.0, 1.0)), f.x), f.y);
}

float canopy_cloud(vec2 p) {
	float broad = value_noise(p * 0.018);
	float middle = value_noise(p * 0.043 + vec2(19.7, 8.1));
	float fine = value_noise(p * 0.095 + vec2(4.2, 31.4));
	return broad * 0.58 + middle * 0.30 + fine * 0.12;
}

void vertex() {
	world_position = (MODEL_MATRIX * vec4(VERTEX, 0.0, 1.0)).xy;
	item_modulate = COLOR;
}

void fragment() {
	vec4 base = texture(TEXTURE, UV) * item_modulate;
	float accumulated_shadow = 0.0;
	if (shadow_count > 0) {
		vec2 internal_drift = vec2(time_seconds * (TAU * 0.5), time_seconds * (TAU * 0.25));
		float cloud = canopy_cloud(world_position + internal_drift);
		for (int i = 0; i < 8; i++) {
			if (i < shadow_count) {
				vec2 radius = shadow_radii[i];
				// Offset shadow mass below its canopy source, toward the forest floor.
				float phase = float(i) * 1.71;
				float wander = sin(time_seconds * (TAU * 0.25) + phase) * 0.045 + sin(time_seconds * (TAU * 0.5) + phase * 1.7) * 0.012;
				vec2 bounded_offset = vec2(wander * radius.x, sin(time_seconds * (TAU * 0.25) + phase) * radius.y * 0.012);
				vec2 center = shadow_centers[i] + bounded_offset + vec2(0.0, radius.y * 0.42);
				vec2 local = (world_position - center) / radius;
				float edge = 0.77 + (cloud - 0.5) * 0.30;
				float boundary = 1.0 - smoothstep(edge - 0.075, edge + 0.075, length(local));
				float clustered = smoothstep(0.43, 0.65, cloud + 0.08 * sin(time_seconds * (TAU * 0.5) + float(i)));
				float earth_side = smoothstep(-0.25, -0.02, local.y);
			float shadow = boundary * earth_side * clustered * source_strengths[i];
				accumulated_shadow = max(accumulated_shadow, shadow);
			}
		}
	}
	base.rgb *= 1.0 - accumulated_shadow * shadow_strength;
	COLOR = base;
}
