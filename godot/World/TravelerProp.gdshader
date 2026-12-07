shader_type canvas_item;
#include "res://World/TravelerReveal.gdshaderinc"
global uniform vec2 campaign_traveler;
varying vec2 from_feet;
varying float depth;

void vertex() {
    from_feet = (MODEL_MATRIX * vec4(VERTEX, 0.0, 1.0)).xy - campaign_traveler;
    depth = MODEL_MATRIX[3].y - campaign_traveler.y;
}

void fragment() {
    if (depth > 0.0) COLOR.a *= traveler_opacity(from_feet);
}
