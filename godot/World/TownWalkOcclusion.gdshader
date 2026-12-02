shader_type canvas_item;

// All measurements are original sprite pixels. An intervening building dims as
// a whole, with a clear opening wide enough to read both traveller and doorway.
uniform vec2 head_px = vec2(-1000.0);
void fragment() {
    if (head_px.x > -500.0) {
        vec2 delta = (UV / TEXTURE_PIXEL_SIZE - head_px) / vec2(76.0, 84.0);
        float ring = floor(length(delta) * 30.0) / 30.0;
        COLOR.a *= 0.42 * smoothstep(0.70, 1.55, ring);
    }
}
