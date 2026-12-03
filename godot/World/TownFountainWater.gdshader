shader_type canvas_item;

void fragment() {
    vec2 p = floor(UV / TEXTURE_PIXEL_SIZE);
    vec3 ink = COLOR.rgb;
    float water = smoothstep(0.015, 0.12, min(ink.g, ink.b) - ink.r);
    float dx = abs(UV.x - 0.5);
    float stream_x = abs(dx - (UV.y < 0.49 ? 0.13 : 0.195));
    float falling = (1.0 - smoothstep(0.015, 0.05, stream_x))
                    * step(0.27, UV.y) * (1.0 - step(0.74, UV.y));
    vec2 lower = (UV - vec2(0.5, 0.712)) / vec2(0.414, 0.134);
    vec2 middle = (UV - vec2(0.5, 0.47)) / vec2(0.295, 0.080);
    vec2 upper = (UV - vec2(0.5, 0.27)) / vec2(0.177, 0.045);
    float pool = 1.0 - smoothstep(0.92, 1.0, min(length(lower), min(length(middle), length(upper))));
    float ripple = sin(p.y * 1.17 + sin(p.x * 0.24) - TIME * 4.3);
    float trickle = sin(p.y * 0.96 - TIME * 10.0 + p.x * 0.23);
    COLOR.rgb += vec3(0.13, 0.21, 0.21) * water
                 * (pool * ripple * 0.51 + falling * trickle * 0.78);
}
