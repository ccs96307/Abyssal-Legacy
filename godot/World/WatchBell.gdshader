shader_type canvas_item;
uniform float strike = 0.0;
uniform vec2 hero;
varying vec2 local;
varying vec4 tint;
void vertex() { tint = COLOR; local = VERTEX; }
void fragment() {
    vec2 pt = UV / TEXTURE_PIXEL_SIZE;
    bool brass = pt.y >= 44.0 && pt.y < 65.0 && pt.x >= 18.0 && pt.x < 38.0;
    if (brass) {
        float tilt = .025*sin(TIME*2.4) + .13*strike*sin((1.0-strike)*25.1);
        pt.x -= tilt*(pt.y-43.0);
    }
    if (pt.y > 32.0 && pt.y < 47.0 && (pt.x < 6.0 || pt.x >= 50.0))
        pt.y += sin(TIME*4.6-pt.x*.61)*.97;
    vec4 art = texture(TEXTURE, pt * TEXTURE_PIXEL_SIZE);
    if (brass && (pt.x < 19.0 || pt.x >= 37.0)) art.a = 0.0;
    if (brass && art.g > .57) art.rgb += vec3(.32,.18,.06)*strike;
    if (hero.y < 0.0) {
        float cover = length((local-hero+vec2(0.0,24.0))/vec2(21.0,31.0));
        art.a *= mix(.09, 1.0, smoothstep(.91, 1.24, cover));
    }
    COLOR = art * tint;
}
