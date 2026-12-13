shader_type canvas_item;

uniform bool elder_bat = false;
uniform float hero_texel_size = 1.5;

const vec3 cave_palette[18] = {
	vec3(32.0, 22.0, 32.0), vec3(48.0, 33.0, 45.0), vec3(65.0, 41.0, 54.0),
	vec3(84.0, 54.0, 73.0), vec3(107.0, 69.0, 92.0), vec3(132.0, 87.0, 108.0),
	vec3(170.0, 117.0, 136.0), vec3(70.0, 41.0, 35.0), vec3(104.0, 64.0, 53.0),
	vec3(136.0, 81.0, 73.0), vec3(166.0, 106.0, 85.0), vec3(196.0, 137.0, 103.0),
	vec3(222.0, 177.0, 140.0), vec3(134.0, 53.0, 48.0), vec3(237.0, 151.0, 63.0),
	vec3(255.0, 216.0, 120.0), vec3(241.0, 222.0, 202.0), vec3(76.0, 48.0, 52.0)
};

const vec3 elder_palette[18] = {
	vec3(25.0, 23.0, 30.0), vec3(41.0, 39.0, 51.0), vec3(53.0, 55.0, 70.0),
	vec3(69.0, 76.0, 90.0), vec3(90.0, 99.0, 116.0), vec3(114.0, 129.0, 150.0),
	vec3(146.0, 159.0, 175.0), vec3(184.0, 197.0, 208.0), vec3(48.0, 60.0, 66.0),
	vec3(65.0, 84.0, 91.0), vec3(85.0, 107.0, 112.0), vec3(113.0, 138.0, 142.0),
	vec3(80.0, 47.0, 56.0), vec3(117.0, 75.0, 76.0), vec3(166.0, 119.0, 104.0),
	vec3(205.0, 166.0, 144.0), vec3(248.0, 207.0, 108.0), vec3(240.0, 227.0, 207.0)
};

varying vec2 sprite_texel;
varying float cluster_pitch;
varying vec4 sprite_tint;

void vertex() {
	sprite_texel = VERTEX;
	// Give a bat pixel 95% of the LPC hero texel's world width. The cap
	// keeps the sampling displacement inside the padding between atlas cels.
	float texel_world_size = max(length(MODEL_MATRIX[0].xy), 0.001);
	cluster_pitch = clamp(hero_texel_size * 0.95 / texel_world_size, 1.0, 12.0);
	sprite_tint = COLOR;
}

void fragment() {
	vec2 cluster_center = (floor(sprite_texel / cluster_pitch) + 0.5) * cluster_pitch;
	vec2 cluster_uv = UV + (cluster_center - sprite_texel) * TEXTURE_PIXEL_SIZE;
	vec4 sample_color = texture(TEXTURE, cluster_uv);
	if (sample_color.a < 0.5) {
		discard;
	}

	// Gather each cluster's interior tone before mapping it to one swatch.
	// The coverage still comes from the center sample for a stepped silhouette.
	vec2 radius = TEXTURE_PIXEL_SIZE * (cluster_pitch * 0.23);
	vec4 left = texture(TEXTURE, cluster_uv - vec2(radius.x, 0.0));
	vec4 right = texture(TEXTURE, cluster_uv + vec2(radius.x, 0.0));
	vec4 top = texture(TEXTURE, cluster_uv - vec2(0.0, radius.y));
	vec4 bottom = texture(TEXTURE, cluster_uv + vec2(0.0, radius.y));
	vec3 source_rgb = (2.0 * sample_color.rgb
		+ mix(sample_color.rgb, left.rgb, step(0.5, left.a))
		+ mix(sample_color.rgb, right.rgb, step(0.5, right.a))
		+ mix(sample_color.rgb, top.rgb, step(0.5, top.a))
		+ mix(sample_color.rgb, bottom.rgb, step(0.5, bottom.a))) * (255.0 / 6.0);
	vec3 best_swatch = vec3(0.0);
	float best_error = 1e8;
	for (int i = 0; i < cave_palette.length(); i++) {
		vec3 swatch = elder_bat ? elder_palette[i] : cave_palette[i];
		vec3 difference = source_rgb - swatch;
		float error = dot(difference * difference, vec3(1.0, 1.3, 0.95));
		if (error < best_error) {
			best_swatch = swatch;
			best_error = error;
		}
	}

	COLOR = vec4(best_swatch / 255.0, 1.0) * sprite_tint;
}
