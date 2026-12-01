shader_type canvas_item;
render_mode unshaded;

// Only the river catching the sky reflects light. Tree-covered slopes keep their painted values.
uniform float daylight_time = 0.0;
uniform bool blend_edges = false;
void fragment() {
    vec4 source = COLOR;
    vec3 c = source.rgb;
    float river = smoothstep(0.035, 0.15, c.b - c.r) * smoothstep(0.03, 0.15, c.g - c.r);
    river *= smoothstep(.54, .76, c.b) * smoothstep(.51, .7, UV.y);
    float line = sin(UV.x * 167.0 + UV.y * 129.0 - daylight_time * (TAU * 0.5))
               + sin(UV.x * 79.0 - UV.y * 186.0 + daylight_time * (TAU * 0.25));
    source.rgb += vec3(.075, .076, .042) * river * smoothstep(.7, 1.55, line);
    if (blend_edges) {
        vec2 rim = min(UV, 1.0 - UV);
        source.a *= smoothstep(.015, .14, min(rim.x, rim.y));
    }
    COLOR = source;
}
