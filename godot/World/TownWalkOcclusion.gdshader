shader_type canvas_item;
#include "res://World/TravelerReveal.gdshaderinc"

uniform vec2 hero_projection = vec2(1.16);
uniform vec2 head_px = vec2(-1000.0);
uniform sampler2D glazing : hint_default_black, filter_nearest, repeat_disable;
uniform vec2 light_origin;
uniform float night = 0.0;

uniform vec4 door_frame;
uniform sampler2D entry_floor : filter_nearest, repeat_enable;
uniform vec2 floor_origin;
uniform float floor_projection = 1.0;
uniform bool gallery_lit = false;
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

    // Look down onto the same tile coordinates as the walkable room.
    // The arch shades the top; a slanted strip of daylight reaches the sill.
    vec2 on_floor = (floor_origin + pixel) / vec2(1.0, floor_projection);
    vec3 tile = texture(entry_floor, on_floor / vec2(textureSize(entry_floor, 0))).rgb;
    float front = smoothstep(0.24, 0.97, p.y);
    float edge = min(u, 1.0 - u);
    float reveal = smoothstep(0.03, 0.16, edge);
    float sun = smoothstep(0.52, 0.56, p.y + 0.18 * (u - 0.5));
    vec3 ink = vec3(0.19, 0.12, 0.15);
    vec3 wood = vec3(0.62, 0.38, 0.22);
    vec3 day = mix(ink, tile, 0.095 + 0.51 * front + 0.30 * sun);
    // Warm reflected light inside, returning to outdoor blue at the step.
    float pulse = 1.0 + 0.018 * sin(TIME * 2.2 + floor_origin.x);
    vec3 amber = tile * vec3(1.04, 0.88, 0.64) * pulse;
    vec3 dusk = mix(ink, amber, 0.15 + 0.21 * front + 0.42 * sin(3.14159 * front));
    vec3 ambient = mix(vec3(1.0), vec3(88.0,105.0,135.0) / 255.0, night);
    // The clock gallery already has a warm point light over this arch.
    if (gallery_lit) ambient += night * vec3(0.32, 0.19, 0.075);
    vec3 room = mix(ink, mix(day, dusk, night), 0.38 + 0.62 * reveal) / ambient;

    // The inner jamb and the open leaf cast narrow shadows across the
    // landing. A lit bevel marks the last board or slab before the step.
    float lip = (sill - p.y) * door_frame.w;
    float recess = 1.0 - smoothstep(0.07, 0.12, edge + 0.13 * front);
    float shadow_edge = paired ? edge : u;
    float shadow = 1.0 - smoothstep(0.0, 0.06, shadow_edge - 0.30 * (1.0-front));
    room *= (1.0 - recess * 0.43) * (1.0 - 0.22 * shadow);
    if (lip < 1.0) room *= 0.54;
    else if (lip < 2.0) room *= 1.10;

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
        // Let the jamb and sill catch reflected light without bleaching
        // the crest or the surrounding facade.
        vec2 p = (pixel - door_frame.xy) / door_frame.zw;
        float edge = abs(abs(p.x - 0.5) - (paired ? 0.355 : 0.281));
        float rim = (1.0 - smoothstep(0.01, 0.12, edge)) * smoothstep(0.26, 0.52, p.y);
        float sill = step(1.0 - 2.0 / door_frame.w, p.y) * (1.0 - smoothstep(0.23, 0.46, abs(p.x - 0.5)));
        color += vec3(0.52, 0.23, 0.066) * max(rim, sill) * night * swing;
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
            if (pane > 254.5 / 255.0) {
                COLOR.rgb *= mix(vec3(1.0), vec3(0.92,0.88,0.81) * breath / ambient, night);
            } else {
                COLOR.rgb *= 1.0 - night * smoothstep(0.18,0.40,pane);
                COLOR.rgb += flame * night * breath / ambient;
            }
        }
    }
    if (head_px.x > -500.0) {
        // Both workshop and campaign render the hero at ~0.82 LPC units
        // in the local elevation. Convert to the common surface scale.
        COLOR.a *= traveler_opacity((UV / TEXTURE_PIXEL_SIZE - head_px) * hero_projection - vec2(0.0,21.5));
    }
}
