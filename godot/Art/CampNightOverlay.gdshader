shader_type canvas_item;
render_mode unshaded;

uniform vec2 fire_screen_uv = vec2(0.5, 0.5);
uniform vec2 viewport_size = vec2(960.0, 540.0);
uniform float night_amount : hint_range(0.0, 1.0) = 0.0;

void fragment() {
	float distance_to_fire = length((SCREEN_UV - fire_screen_uv) * viewport_size);
	// Leave the hearth open to its real PointLight2D. The overlay tints every other
	// world pixel, including unshaded meadow and distant valley art.
	float darkness = smoothstep(16.0, 205.0, distance_to_fire) * 0.67;
	COLOR = vec4(vec3(0.075, 0.12, 0.24), darkness * night_amount);
}
