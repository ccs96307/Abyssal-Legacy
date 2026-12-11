// The projected LPC figure is ~28 x 44 surface units. Narrow the mask
// above the shoulders so bright grass cannot form a halo beside the head.
global uniform vec4 campaign_pose;
global uniform sampler2D campaign_cels : filter_linear, repeat_disable;
global uniform vec2 campaign_cell_size;
global uniform vec4 campaign_cell_bounds;

float traveler_opacity(vec2 from_feet) {
    // During a roll or strike, sample the very cel the actor draws.
    // No readbacks or secondary viewport. Skip all lookups when idle.
    if (campaign_pose.z != 0.0) {
        vec2 p = from_feet * abs(campaign_pose.zw) + vec2(campaign_cell_size.x * 0.5, campaign_cell_size.y * 0.75);
        if (min(p.x,p.y) < 0.0 || p.x >= campaign_cell_size.x || p.y >= campaign_cell_size.y) return 1.0;
        vec2 trim_start = campaign_cell_bounds.xy;
        vec2 trim_end = trim_start + campaign_cell_bounds.zw;
        if (any(lessThan(p, trim_start)) || any(greaterThanEqual(p, trim_end))) return 1.0;
        vec2 step_uv = 1.0 / vec2(textureSize(campaign_cels, 0));
        vec2 uv = (campaign_pose.xy + p - trim_start) * step_uv;
        float ink = texture(campaign_cels, uv).a;
        // Inverted faces travel near the ground. Keep some foreground
        // there during a roll, but mask the boots completely mid-swing.
        float solid = campaign_pose.z < 0.0
            ? mix(0.28, 0.49, smoothstep(-16.0, 1.0, from_feet.y))
            : mix(0.18, 1.0, smoothstep(-21.0, -6.0, from_feet.y));
        return mix(1.0, solid, ink);
    }
    vec2 face = (from_feet + vec2(0.0, 34.0)) / vec2(10.1, 11.4);
    vec2 shoulders = (from_feet + vec2(0.0, 20.5)) / vec2(13.7, 11.7);
    float outline = min(dot(face, face), dot(shoulders, shoulders));
    // Retain solid foreground across the boots to preserve the depth cue.
    float veil = mix(0.08, 1.0, smoothstep(-27.0, -11.0, from_feet.y));
    return mix(veil, 1.0, smoothstep(0.91, 1.61, outline));
}
