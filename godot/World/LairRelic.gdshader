shader_type canvas_item;
uniform bool nest = false;
void fragment() {
    vec4 art = texture(TEXTURE,UV);
    if (nest) {
        float shell = smoothstep(.035,.22,art.b-art.r);
        float rhythm = .5 + .5*sin(TIME*2.5 + UV.x*4.0);
        COLOR.rgb += vec3(.08,.39,.43)*shell*(.35+.65*rhythm);
    } else {
        float gold = smoothstep(.49,.84,art.g)*smoothstep(.14,.37,art.r-art.b);
        float stripe = fract(TIME*.28)-.24*UV.x-.18*UV.y;
        COLOR.rgb += vec3(.65,.55,.35)*gold*(.18+.82*(1.0-smoothstep(.0,.031,abs(stripe-.21))));
    }
}
