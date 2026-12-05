shader_type canvas_item;

uniform vec2 head_px = vec2(-1000.0);
uniform sampler2D glazing : hint_default_black, filter_nearest, repeat_disable;
uniform vec2 light_origin;
uniform float night = 0.0;

uniform vec4 door_frame;
uniform bool paired = false;
uniform float swing = 0.0;

varying vec4 tint;
void vertex() {
    tint = COLOR;
}

// Leaf profiles in the two civic modules. The surround stays fixed,
// including the stone threshold and the keystone above the glazed arch.
float crown(float u) {
    float x = abs(u * 2.0 - 1.0);
    if (paired) return 0.246 + max(0.0, x - 0.72) * 0.34;
    return 0.40 - 0.207 * sqrt(max(0.0, 1.0 - x*x));
}

vec3 doorway(vec2 pixel, vec3 base, out vec2 panel_px) {
    panel_px = vec2(-1.0);
    vec2 p = (pixel - door_frame.xy) / door_frame.zw;
    float inset = paired ? 0.145 : 0.219;
    float width = 1.0 - 2.0 * inset;
    float u = (p.x - inset) / width;
    float sill = 1.0 - 2.0 / door_frame.w;
    if (u <= 0.0 || u >= 1.0 || p.y >= sill || p.y < crown(u)) return base;

    // A recessed passage, with warm floorboards catching daylight at the sill.
    float depth = clamp((p.y - 0.57) / 0.39, 0.0, 1.0);
    float edge = min(u, 1.0 - u);
    vec3 ink = vec3(0.13, 0.09, 0.14);
    vec3 wood = vec3(0.62, 0.38, 0.22);
    float row = mod(floor((sill - p.y) * door_frame.w), 5.0);
    float bay = min(1.0, 3.2 * edge);
    vec3 wall = mix(ink, vec3(0.29, 0.18, 0.16), bay * p.y);
    if (abs(p.y - 0.56) < 0.021) wall *= 0.75;
    float daylight = step(0.48 - 0.14 * depth, u) * (1.0 - night);
    vec3 floor_color = wood + vec3(0.09, 0.07, 0.04) * daylight;
    vec3 room = mix(wall, floor_color * (row < 1.0 ? 0.72 : 1.0), depth);
    if (edge < 0.045 + 0.09 * (1.0 - depth))
        room = mix(ink, wood, 0.19 + 0.29 * depth);

    bool right_leaf = paired && u > 0.5;
    float half_width = paired ? 0.5 : 1.0;
    float angle = 1.40 * swing;
    float leaf = (right_leaf ? 1.0 - u : u) / (cos(angle) * half_width);
    if (leaf > 1.0) return room;
    float source = right_leaf ? 1.0 - leaf * half_width : leaf * half_width;
    float v = p.y + 0.195 * leaf * sin(angle);
    if (v >= sill || v < crown(source)) return room;
    vec2 sample_px = door_frame.xy + door_frame.zw * vec2(inset + width * source, v);
    float rim = (1.0-leaf) * cos(angle) * half_width * width * door_frame.z;
    if (rim < 0.95 * swing) return mix(ink, wood, 0.48);
    panel_px = floor(sample_px) + 0.5;
    return vec3(1.0 - swing * (0.11 + 0.38 * leaf));
}

void fragment() {
    vec2 pixel = floor(UV / TEXTURE_PIXEL_SIZE) + vec2(0.5);
    if (swing > 0.0 && all(greaterThanEqual(pixel, door_frame.xy))
        && all(lessThan(pixel, door_frame.xy + door_frame.zw))) {
        vec2 panel_px;
        vec3 color = doorway(pixel, texture(TEXTURE, UV).rgb, panel_px);
        if (panel_px.x >= 0.0) color *= texture(TEXTURE, panel_px * TEXTURE_PIXEL_SIZE).rgb;
        COLOR.rgb = tint.rgb * color;
    }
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
