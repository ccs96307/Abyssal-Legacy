shader_type canvas_item;
#include "res://World/TravelerReveal.gdshaderinc"

uniform vec2 hero_feet = vec2(-1000000.0);
varying vec2 from_hero;
varying float depth;
varying float spire;
void vertex() {
    from_hero = (MODEL_MATRIX * vec4(VERTEX, 0.0, 1.0)).xy - hero_feet;
    vec2 crown = (MODEL_MATRIX * vec4(vec2(0.5, 0.0) / TEXTURE_PIXEL_SIZE, 0.0, 1.0)).xy;
    spire = (1.0 - smoothstep(17.0, 42.0, abs(crown.x - hero_feet.x)))
          * smoothstep(18.0, 41.0, hero_feet.y - crown.y);
    depth = (MODEL_MATRIX * vec4(0.0, 1.0 / TEXTURE_PIXEL_SIZE.y, 0.0, 1.0)).y - hero_feet.y;
}

void fragment() {
    if (depth > 0.0) {
        // When aligned, reveal through the whole upper tier. Leaving the
        // finial solid over a visible head makes it look like a crown.
        float upper = spire * (1.0 - smoothstep(0.30, 0.43, UV.y))
                    * (1.0 - smoothstep(-21.0, -10.0, from_hero.y));
        COLOR.a *= min(traveler_opacity(from_hero), mix(1.0, mix(0.19, 0.42, smoothstep(0.13, 0.23, UV.y)), upper));
    }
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
