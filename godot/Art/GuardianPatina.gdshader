shader_type canvas_item;

void fragment() {
	vec4 stone = COLOR;
	float luma = dot(stone.rgb, vec3(.26, .58, .16));
	float lichen = smoothstep(.035, .16, stone.g - stone.b) * smoothstep(-.05, .05, stone.g - stone.r);
	stone.rgb = mix(stone.rgb, vec3(.42, .89, .75) * (luma * 1.35 + .07), lichen * .88);
	float core = smoothstep(.075, .22, stone.g - stone.r) * smoothstep(.04, .12, stone.b - stone.r);
	stone.rgb += vec3(.05, .22, .17) * core;
	COLOR = stone;
}
