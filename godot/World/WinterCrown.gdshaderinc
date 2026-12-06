vec3 winter_crown(vec3 leaf, vec2 uv, float amount) {
    float green = smoothstep(-0.06, 0.02, leaf.g - leaf.r);
    float crown = 1.0 - smoothstep(0.53, 0.70, uv.y);
    float luma = dot(leaf, vec3(0.27, 0.65, 0.08));
    vec3 fir = mix(vec3(0.04,0.14,0.18), vec3(0.20,0.45,0.41), smoothstep(0.08,0.40,luma));
    vec3 ice = mix(vec3(0.58,0.74,0.85), vec3(1.0,0.99,0.93), smoothstep(0.52,0.91,luma));
    float cap = smoothstep(0.40,0.60,luma + 0.08 * (0.5-uv.y));
    // Ground flowers below the trunk disappear under snow too.
    float roots = smoothstep(0.87, 0.96, uv.y);
    // Keep orange-brown bark anchored. Only the leaves and flowers
    // beside the trunk should receive the full ground snow treatment.
    float bark = smoothstep(0.06, 0.18, leaf.r - leaf.g)
        * smoothstep(0.07, 0.18, leaf.r - leaf.b);
    crown = max(crown, roots * (1.0 - 0.90 * bark));
    cap = max(cap, roots * 0.78);
    return mix(leaf, mix(fir, ice, cap), amount * max(green, crown));
}
