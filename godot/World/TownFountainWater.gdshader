shader_type canvas_item;

void fragment() {
    vec2 p = floor(UV / TEXTURE_PIXEL_SIZE);
    vec3 ink = COLOR.rgb;
    float water = smoothstep(0.015, 0.12, min(ink.g, ink.b) - ink.r);
    float stream_x = min(min(abs(UV.x - 0.304), abs(UV.x - 0.503)), abs(UV.x - 0.686));
    float falling = (1.0 - smoothstep(0.013, 0.027, stream_x))
                    * step(0.296, UV.y) * (1.0 - step(0.644, UV.y));
    vec2 lower = (UV - vec2(0.5, 0.551)) / vec2(0.394, 0.122);
    vec2 upper = (UV - vec2(0.5, 0.205)) / vec2(0.154, 0.048);
    float pool = max(1.0 - smoothstep(0.92, 1.0, length(lower)),
                     1.0 - smoothstep(0.92, 1.0, length(upper)));
    float ripple = sin(p.y * 1.17 + sin(p.x * 0.24) - TIME * 4.3);
    float trickle = sin(p.y * 0.96 - TIME * 10.0 + p.x * 0.23);
    COLOR.rgb += vec3(0.13, 0.21, 0.21) * water
                 * (pool * ripple * 0.51 + falling * trickle * 0.78);
}
