shader_type canvas_item;
uniform float camp_time = 0.0;

void fragment() {
    vec2 p = UV;
    float breath = sin(camp_time * 2.25);
    float body = (1.0 - smoothstep(.77,.93,p.y)) * (1.0 - smoothstep(.70,.88,p.x));
    p.y += TEXTURE_PIXEL_SIZE.y * .46 * breath * body;
    float coat = (1.0-smoothstep(.10,.38,p.x)) * smoothstep(.38,.86,p.y);
    p.x += TEXTURE_PIXEL_SIZE.x * coat * sin(camp_time * 2.75 - p.y * 6.) * .80;
    vec4 texel = texture(TEXTURE, p);
    // Three short phases leave most of the cycle with a steady, readable face.
    float close = 1.0 - smoothstep(.035,.108,abs(mod(camp_time+1.4,4.8)-2.4));
    float left_eye = 1.0-smoothstep(.82,1.0,length((p - vec2(.508,.221))/vec2(.053,.024)));
    float right_eye = 1.0-smoothstep(.82,1.0,length((p - vec2(.650,.204))/vec2(.035,.023)));
    vec3 skin = texture(TEXTURE,p + vec2(0.,.034)).rgb;
    texel.rgb = mix(texel.rgb,skin,close * max(left_eye,right_eye));
    COLOR = texel;
}
