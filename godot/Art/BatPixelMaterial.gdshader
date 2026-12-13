shader_type canvas_item;

varying vec2 sprite_texel;
varying float cluster_pitch;
varying vec4 sprite_tint;

void vertex() {
	sprite_texel = VERTEX;
	// Keep the cluster grid on the sprite at every camera zoom. The upper bound
	// stays within the transparent padding between the packed wing poses.
	cluster_pitch = clamp(1.32 / length(MODEL_MATRIX[0].xy), 1.0, 12.0);
	sprite_tint = COLOR;
}

void fragment() {
	vec4 authored = texture(TEXTURE, UV);
	vec2 cluster_center = (floor(sprite_texel / cluster_pitch) + 0.5) * cluster_pitch;
	vec2 cluster_uv = UV + (cluster_center - sprite_texel) * TEXTURE_PIXEL_SIZE;
	vec4 cluster = texture(TEXTURE, cluster_uv);

	// Group the interior colors while protecting the original alpha edge and thin features.
	float interior = smoothstep(0.8, 0.99, min(authored.a, cluster.a));
	vec3 color = mix(authored.rgb, cluster.rgb, 0.64 * interior);
	float value = dot(color, vec3(0.26, 0.58, 0.16));
	float stepped_value = floor(value * 18.0 + 0.5) / 18.0;
	color = clamp(color + (stepped_value - value) * 0.85 * interior, 0.0, 1.0);

	COLOR = vec4(color, authored.a) * sprite_tint;
}
