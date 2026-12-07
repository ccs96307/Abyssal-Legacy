shader_type canvas_item;
#include "res://World/TravelerReveal.gdshaderinc"
#include "res://World/WinterCrown.gdshaderinc"

// 0 crown, 1 flowerbed, 2 fabric, 3 lantern. Phase belongs to the
// standing object, so scrolling the camera never moves the wind.
uniform int kind = 0;
uniform vec2 hero_feet = vec2(-1000000.0);
varying vec2 from_hero;
varying float depth;
varying float lamp_cover;
instance uniform float phase = 0.0;
instance uniform float snow = 0.0;
varying vec2 source_uv;
varying vec4 tint;

void vertex() {
    tint = COLOR;
    float pad = kind == 3 ? 22.0 : 4.0;
    vec2 margin = (UV * 2.0 - 1.0) * pad;
    VERTEX += margin;
    from_hero = (MODEL_MATRIX * vec4(VERTEX, 0.0, 1.0)).xy - hero_feet;
    depth = (MODEL_MATRIX * vec4(0.0, 1.0 / TEXTURE_PIXEL_SIZE.y, 0.0, 1.0)).y - hero_feet.y;
    if (kind == 3) {
        // Fade the entire lantern above its plinth together. Fading just
        // its pole leaves a floating lamp directly over the head.
        vec2 crown = (MODEL_MATRIX * vec4(vec2(0.5, 0.0) / TEXTURE_PIXEL_SIZE, 0.0, 1.0)).xy;
        lamp_cover = (1.0 - smoothstep(10.0, 22.0, abs(crown.x - hero_feet.x)))
                   * smoothstep(0.0, 10.0, depth)
                   * smoothstep(7.0, 26.0, hero_feet.y - crown.y);
    }
    source_uv = UV + margin * TEXTURE_PIXEL_SIZE;
}

vec4 masked(vec4 sample_color, vec2 uv) {
    if (min(uv.x, uv.y) <= 0.0 || max(uv.x, uv.y) >= 1.0) {
        return vec4(0.0);
    }
    return vec4(sample_color.rgb * sample_color.a, sample_color.a);
}

void fragment() {
    vec2 texel = TEXTURE_PIXEL_SIZE;
    vec2 p = floor(source_uv / texel) + 0.5;
    vec2 uv = p * texel;
    float t = TIME * 1.04719755;
    float wind = sin(t + phase) + 0.26 * sin(3.0 * t - phase);
    float gain = 1.0;
    float offset = 0.0;
    vec2 axis = vec2(1.0, 0.0);

    if (kind == 0 || kind == 1) {
        float loose = 1.0 - smoothstep(0.06, kind == 0 ? 0.78 : 0.43, uv.y);
        float flutter = sin(4.0 * t + phase - uv.x * 8.0 - uv.y * 4.0);
        offset = loose * ((kind == 0 ? 2.15 : 0.89) * wind + 0.26 * flutter);
        gain += loose * (0.028 * flutter + 0.022 * wind);
    } else if (kind == 2) {
        // Only the hanging valance moves. Keep the pole, posts and wares rigid.
        axis = vec2(0.0, 1.0);
        float cloth = smoothstep(0.09, 0.30, uv.y) * (1.0 - smoothstep(0.38, 0.46, uv.y));
        cloth *= smoothstep(0.02, 0.16, uv.x) * (1.0 - smoothstep(0.84, 0.98, uv.x));
        float wave = sin(2.0 * t + phase - uv.x * 7.0);
        offset = cloth * (1.22 * wave + 0.33 * wind);
        gain += 0.049 * cloth * wave;
    }

    // Sample on the native pixel grid. Blend adjacent premultiplied colors
    // along the displacement axis only, avoiding dark fringes and snapping.
    vec2 at = (p + axis * floor(offset)) * texel;
    vec4 ink = masked(texture(TEXTURE, at), at);
    if (kind != 3) {
        at += axis * texel;
        ink = mix(ink, masked(texture(TEXTURE, at), at), fract(offset));
        if (snow > 0.001 && ink.a > 0.001) {
            ink.rgb = ink.a * winter_crown(ink.rgb / ink.a, uv, snow);
        }
        ink.rgb *= gain;
    } else {
        vec2 delta = p - vec2(0.5, 0.235) / texel;
        float d = length(delta);
        float glow = 0.81 + 0.14 * sin(2.0 * t + phase) + 0.05 * sin(7.0 * t + 2.0 * phase);
        vec3 amber = vec3(1.0, 0.69, 0.22);
        float halo = (1.0 - smoothstep(3.0, 30.0, d)) * 0.33 * glow;
        ink.rgb += amber * (halo * (1.0 - ink.a) + ink.a * glow * (1.0 - smoothstep(3.0, 12.0, d)) * 0.44);
        ink.a += halo * (1.0 - ink.a);
    }
    COLOR = vec4(ink.rgb / max(ink.a, 0.0001), ink.a) * tint;
    // Fade only the overlapping part of a foreground fixture. Preserve
    // its foot, the lamp's live point light and the surrounding foliage.
    if (depth > 0.0) {
        if (kind == 3) {
            COLOR.a *= mix(1.0, 0.16, lamp_cover * (1.0 - smoothstep(0.76, 0.90, uv.y)));
        } else {
            COLOR.a *= traveler_opacity(from_hero);
        }
    }
}
