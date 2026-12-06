shader_type canvas_item;
uniform vec2 hero;
uniform float sort_y;
uniform bool arch = false;
varying vec2 world;
varying vec4 tint;

void vertex() {
    world = (MODEL_MATRIX * vec4(VERTEX,0.0,1.0)).xy;
    tint = COLOR;
}
void fragment() {
    vec4 art = texture(TEXTURE,UV);
    COLOR = art*tint;
    if (arch) {
        float flame = .9 + .07*sin(TIME*4.7) + .03*sin(TIME*9.31+UV.x*11.0);
        float heat = smoothstep(.11,.38,art.r-art.b);
        COLOR.rgb += vec3(.46,.21,.033)*flame*heat;
        // A handful of discrete sparks drift up inside the mouth.
        vec2 p = floor(UV / TEXTURE_PIXEL_SIZE);
        if (p.x > 74.0 && p.x < 117.0 && p.y > 76.0 && p.y < 121.0) {
            for(int i=0;i<5;i++) {
                float n=float(i);
                float t=fract(n*.356 + TIME*(.29+n*.053));
                vec2 spark=floor(vec2(76.0+9.0*n+3.0*sin(t*5.0+n),121.0-t*40.0));
                if (distance(p,spark)<1.0) COLOR.rgb+=vec3(1.0,.54,.15)*sin(t*3.14159);
            }
        }
    }
    if (hero.y<sort_y) {
        float d=length((world-hero+vec2(0.0,42.0))/vec2(35.0,55.0));
        COLOR.a*=smoothstep(.85,1.32,d);
    }
}
