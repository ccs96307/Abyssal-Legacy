shader_type canvas_item;

uniform vec2 head_px = vec2(-1000.0);
uniform sampler2D glazing : hint_default_black, filter_nearest, repeat_disable;
uniform vec2 light_origin;
uniform float night = 0.0;

void fragment() {
    vec2 pixel = floor(UV / TEXTURE_PIXEL_SIZE) + vec2(0.5);
    if (night > 0.001) {
        vec2 uv = (pixel - light_origin) / vec2(textureSize(glazing, 0));
        if (all(greaterThanEqual(uv, vec2(0.0))) && all(lessThan(uv, vec2(1.0)))) {
            float pane = texture(glazing, uv).r;
            // Counter the blue night ambient only at the emitting surface.
            vec3 ambient = mix(vec3(1.0), vec3(88.0,105.0,135.0) / 255.0, night);
            vec3 flame = vec3(1.18, 0.73, 0.24) * pane + vec3(0.0,0.22,0.34) * pow(pane,4.0);
            float breath = 0.98 + 0.02 * sin(TIME * 2.3 + light_origin.x);
            COLOR.rgb *= 1.0 - night * smoothstep(0.18,0.40,pane);
            COLOR.rgb += flame * night * breath / ambient;
        }
    }
    if (head_px.x > -500.0) {
        vec2 delta = (pixel - head_px) / vec2(36.0, 51.0);
        COLOR.a *= smoothstep(0.82, 1.36, length(delta));
    }
}
