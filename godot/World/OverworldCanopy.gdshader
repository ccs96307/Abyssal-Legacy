shader_type canvas_item;
#include "res://World/WinterCrown.gdshaderinc"
instance uniform float snow = 0.0;

uniform vec2 player_position = vec2(-10000.0);
varying vec2 world_position;
varying float tree_root_y;
varying vec4 item_modulate;

void vertex() {
	world_position = (MODEL_MATRIX * vec4(VERTEX, 0.0, 1.0)).xy;
	tree_root_y = MODEL_MATRIX[3].y;
	item_modulate = COLOR;
}

void fragment() {
	float canopy = 1.0 - smoothstep(.46, .74, UV.y);
	float outer_leaves = smoothstep(.12, .44, abs(UV.x - .5));
	float phase = world_position.x * 0.0047 + world_position.y * 0.0061;
	float gust = sin(TIME * 0.72 + phase) * 0.72
		+ sin(TIME * 0.41 + phase * 0.61 + 1.7) * 0.28
		+ sin(TIME * 1.65 + phase * 1.8) * 0.12;
	float leaf_wave = sin(UV.y * 13.0 + UV.x * 6.1 - TIME * 2.8 + phase);
	vec2 shift = vec2(gust * (1.3 + outer_leaves) + .50 * leaf_wave,
		.44 * leaf_wave * outer_leaves) * canopy * TEXTURE_PIXEL_SIZE;
	vec2 sample_uv = UV - shift;
	vec4 leaf = texture(TEXTURE, clamp(sample_uv, 0.0, 1.0));
	if (any(lessThan(sample_uv, vec2(0))) || any(greaterThan(sample_uv, vec2(1))))
		leaf.a = 0.0;
	if (snow > 0.001) leaf.rgb = winter_crown(leaf.rgb, sample_uv, snow);
	if (player_position.y < tree_root_y) {
		vec2 separation = (world_position - player_position + vec2(0.0, 35.0)) / vec2(43.0, 62.0);
		leaf.a *= mix(.34, 1.0, smoothstep(.49, 1.03, length(separation)));
	}
	COLOR = leaf * item_modulate;
}
