shader_type canvas_item;
render_mode blend_mix;

uniform bool combat_rim = false;
uniform bool daylight = false;
uniform vec2 cloth_pose = vec2(0.0); // elapsed seconds and walking weight
uniform bool palette_enabled = true;
uniform float petrification = 0.0;
uniform vec4 cloak_tint : source_color = vec4(0.40, 0.53, 0.31, 1.0);
uniform bool lpc_armor_enabled = false;
uniform vec4 lpc_armor_tint : source_color = vec4(0.31, 0.57, 0.71, 1.0);

void fragment() {
	// CanvasItem COLOR already contains the sampled texture and vertex modulate.
	// Use it directly so palette processing never applies the sprite texture twice.
	vec4 source = COLOR;
	vec3 rgb = source.rgb;
    if (daylight && source.a > .05) {
        // Keep the authored pixel silhouette intact. Breathing is a very small
        // whole-sprite value pulse, so it cannot open atlas seams or shift the blade.
        float moss = smoothstep(-.012,.060,rgb.g-rgb.r) * smoothstep(.025,.125,rgb.g-rgb.b);
        float breath = sin(cloth_pose.x * 1.7) * .022;
        rgb *= 1.0 + breath;
        rgb += moss * vec3(.002,.010,.003);
    }
	if (palette_enabled && source.a > 0.01) {
		float green_lead = rgb.g - max(rgb.r, rgb.b);
		float green_cloak = smoothstep(0.025, 0.16, green_lead) * smoothstep(0.06, 0.28, rgb.g);
		// The revised hero uses teal scarf pixels. Keep the original moss mask for
		// older hero sheets, while allowing equipped armor colors to reach teal cloth.
		float teal_lead = min(rgb.g, rgb.b) - rgb.r;
		float teal_cloak = smoothstep(0.025, 0.16, teal_lead) * smoothstep(0.06, 0.28, min(rgb.g, rgb.b));
		float cloak_mask = max(green_cloak, teal_cloak);
		float cloak_luma = dot(rgb, vec3(0.299, 0.587, 0.114));
		vec3 cloak_recolor = cloak_tint.rgb * (0.45 + cloak_luma * 0.95);
		rgb = mix(rgb, cloak_recolor, cloak_mask * 0.9);
	}
	// Use the approved LPC cloth palette, not a broad brown hue range: these four
	// authored garment shades are absent from skin, hair, steel and both sword sheets.
	if (lpc_armor_enabled && source.a > 0.01) {
		vec3 cloth0 = vec3(75.0, 43.0, 19.0) / 255.0;
		vec3 cloth1 = vec3(112.0, 67.0, 37.0) / 255.0;
		vec3 cloth2 = vec3(117.0, 80.0, 45.0) / 255.0;
		vec3 cloth3 = vec3(154.0, 111.0, 55.0) / 255.0;
		float cloth_dist = min(min(distance(rgb, cloth0), distance(rgb, cloth1)), min(distance(rgb, cloth2), distance(rgb, cloth3)));
		float cloth_mask = 1.0 - smoothstep(0.012, 0.035, cloth_dist);
		float cloth_luma = dot(rgb, vec3(0.299, 0.587, 0.114));
		vec3 recolor = lpc_armor_tint.rgb * (0.48 + cloth_luma * 1.05);
		rgb = mix(rgb, recolor, cloth_mask);
	}
	if (petrification > 0.0 && source.a > 0.01) {
		float mineral_luma = dot(rgb, vec3(.299, .587, .114));
		vec3 mineral = mineral_luma * vec3(.93, 1.02, 1.06) + vec3(.014, .020, .025);
		rgb = mix(rgb, mineral, petrification);
	}
	if (combat_rim && source.a < 0.1) {
		float edge = max(texture(TEXTURE, UV + vec2(TEXTURE_PIXEL_SIZE.x, 0.)).a, texture(TEXTURE, UV - vec2(TEXTURE_PIXEL_SIZE.x, 0.)).a);
		edge = max(edge, texture(TEXTURE, UV + vec2(0., TEXTURE_PIXEL_SIZE.y)).a);
		edge = max(edge, texture(TEXTURE, UV - vec2(0., TEXTURE_PIXEL_SIZE.y)).a);
		source.a = smoothstep(.4, .9, edge) * .82;
		rgb = vec3(.88, .75, .45);
	}
	COLOR = vec4(rgb, source.a);
}
