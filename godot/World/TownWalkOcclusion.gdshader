shader_type canvas_item;

// Reveal the traveller and the immediate approach only. The other wings,
// doorway and base of the intervening home should still read as solid.
uniform vec2 head_px = vec2(-1000.0);
void fragment() {
    if (head_px.x > -500.0) {
        vec2 pixel = floor(UV / TEXTURE_PIXEL_SIZE) + vec2(0.5);
        vec2 delta = (pixel - head_px) / vec2(52.0, 64.0);
        COLOR.a *= smoothstep(0.76, 1.40, length(delta));
    }
}
