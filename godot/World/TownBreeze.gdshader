shader_type canvas_item;

// 0 crown, 1 flowerbed, 2 fabric, 3 lantern. Phase belongs to the
// standing object, so scrolling the camera never moves the wind.
uniform int kind = 0;
instance uniform float phase = 0.0;
instance uniform float snow = 0.0;
varying vec2 source_uv;
varying vec4 tint;

void vertex() {
    tint = COLOR;
    float pad = kind == 3 ? 22.0 : 4.0;
    vec2 margin = (UV * 2.0 - 1.0) * pad;
    VERTEX += margin;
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
            vec3 leaf = ink.rgb / ink.a;
            float green = smoothstep(-0.06, 0.02, leaf.g - leaf.r);
            float crown = 1.0 - smoothstep(0.53, 0.70, uv.y);
            float luma = dot(leaf, vec3(0.27, 0.65, 0.08));
            vec3 fir = mix(vec3(0.04,0.14,0.18), vec3(0.20,0.45,0.41), smoothstep(0.08,0.40,luma));
            vec3 ice = mix(vec3(0.58,0.74,0.85), vec3(1.0,0.99,0.93), smoothstep(0.52,0.91,luma));
            float cap = smoothstep(0.40,0.60,luma + 0.08 * (0.5-uv.y));
            ink.rgb = mix(ink.rgb, ink.a * mix(fir,ice,cap), snow * max(green,crown));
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
}
