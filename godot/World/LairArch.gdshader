shader_type canvas_item;
uniform vec2 hero;
uniform vec2 opening;
uniform float echo = 0.;
uniform int form = 1;
uniform sampler2D detail : filter_nearest,repeat_disable;
uniform float sort_y;
uniform bool arch = false;
varying vec2 world;
varying vec4 tint;

void vertex() {
    world = (MODEL_MATRIX * vec4(VERTEX,0.0,1.0)).xy;
    tint = COLOR;
}
void fragment() {
    vec2 uv = UV;
    // Fold the two tallest peaks behind the vault, preserving their outline.
    if (arch && form == 0) uv.y -= .35*(1.-smoothstep(.25,.52,uv.y));
    vec4 art = texture(TEXTURE,uv);
    if (uv.y < 0.) art.a = 0.;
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
    if (form != 1) {
        vec4 ornament = texture(detail, UV);
        if (form == 2) {
            COLOR.rgb = arch ? COLOR.bgr*vec3(.87,1.25,1.14) : COLOR.rgb*vec3(.83,.9,1.11);
        }
        float gem = smoothstep(.10,.27,ornament.b-ornament.r);
        vec3 polished = ornament.rgb + vec3(.09,.20,.25)*gem*(.52+.32*sin(TIME*2.2+UV.y*6.0));
        float sweep = abs(fract(TIME*.167+world.x*.0007+UV.x*.24+UV.y*.35)-.55);
        polished += gem * vec3(.27,.37,.41)*(1.0-smoothstep(.0,.016,sweep));
        if (form==2) polished *= 1.-.33*smoothstep(arch?.36:.67,arch?.61:.95,UV.y);
        COLOR.rgb = mix(COLOR.rgb, polished, ornament.a);
        COLOR.a = max(COLOR.a, ornament.a*tint.a);
    }
    vec3 fire = form==2 ? vec3(.25,.73,1.) : vec3(1.,.41,.09);
    if (form==1 && !arch) {
        // Warm the recesses in the rock nearest the furnace.
        float fissure = (1.-smoothstep(.12,.22,art.r))*smoothstep(.33,.67,UV.x);
        float rhythm = .83+.12*sin(TIME*3.6-UV.y*8.)+.05*sin(world.x*.13+TIME*5.2);
        vec4 vein = texture(detail,UV);
        float ochre = smoothstep(.105,.255,art.r-art.b);
        COLOR.rgb *= 1.-.28*ochre;
        COLOR.rgb += fire*rhythm*.32*fissure;
        COLOR.rgb = mix(COLOR.rgb, vein.rgb*rhythm,vein.a);
    }
    if (echo>0.) {
        float ring = abs(length(world-opening)-(1.-echo)*310.);
        float wave = (1.-smoothstep(3.,39.,ring))*echo;
        COLOR.rgb += fire*wave*(.20+1.8*max(COLOR.b,COLOR.r));
        if (arch) COLOR.rgb += fire*echo*smoothstep(.07,.26,art.r-art.b);
    }
    // Reveal the person *through* the structure instead of cutting a
    // bright hole in the crest. The arch stays legible across the boots.
    float solid = COLOR.a;
    vec2 rear = hero-opening;
    float behind = smoothstep(-172.,-128.,rear.y)*(1.-smoothstep(-73.,-23.,rear.y))
        *(1.-smoothstep(85.,155.,abs(rear.x)));
    if (arch) {
        float offset = 2.*UV.x-1.;
        float crown = 1.-smoothstep(.34,.66,UV.y+.11*offset*offset);
        COLOR.a *= mix(1.,.52,behind*crown*(1.-smoothstep(52.,110.,abs(world.x-hero.x))));
    }
    if (hero.y<sort_y) {
        float d=length((world-hero+vec2(0.0,42.0))/vec2(35.0,55.0));
        COLOR.a*=mix(.055+.32*behind,1.,smoothstep(.86,1.38,d));
        // Keep foreground stone across the legs. A fully revealed foot
        // reads as standing on the crest, even when the torso is dim.
        float feet = smoothstep(-33.,-12.,world.y-hero.y);
        COLOR.a = mix(COLOR.a,solid,behind*feet);
    }
}
