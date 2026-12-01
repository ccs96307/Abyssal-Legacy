shader_type canvas_item;

uniform sampler2D grass : filter_nearest, repeat_enable;
uniform sampler2D grass_variant : filter_nearest, repeat_enable;
uniform sampler2D earth : filter_nearest, repeat_enable;
uniform sampler2D paving : filter_nearest, repeat_enable;
uniform sampler2D paving_mask : filter_linear, repeat_disable;
uniform bool paving_enabled = false;
uniform sampler2D water : filter_nearest, repeat_enable;
uniform sampler2D loam : filter_nearest, repeat_enable;
uniform sampler2D basalt : filter_nearest, repeat_enable;
uniform sampler2D waterways_mask : filter_linear, repeat_disable;
uniform sampler2D climate_mask : filter_linear, repeat_disable;
uniform bool climate_enabled = false;
uniform bool volcanic = false;
uniform vec2 region_origin;
uniform vec2 region_extent;
uniform float pixel_pitch = 1.7777778;

float hash(vec2 p) {
    return fract(sin(dot(p, vec2(91.17, 163.79))) * 43758.5453);
}

float noise_at(vec2 p) {
    vec2 c = floor(p);
    vec2 f = fract(p);
    f *= f * (3.0 - 2.0 * f);
    return mix(mix(hash(c), hash(c + vec2(1, 0)), f.x),
               mix(hash(c + vec2(0, 1)), hash(c + vec2(1, 1)), f.x), f.y);
}

vec3 ocean_color(vec2 p, float reach, float wind, float fine) {
    float swell = sin(p.x * .024 + p.y * .142 - TIME * 2.2);
    float drift = sin(p.x * .043 - p.y * .071 + TIME * 1.18);
    vec2 flow = floor(vec2(swell * 3.8 + drift * 2.4, swell * 1.85) + .5);
    vec3 water_value = texture(water, (p + flow + floor(vec2(TIME * 2.4, -TIME * .64))) / 144.0).rgb;
    float crest = smoothstep(.72, .99, swell * .5 + .5) * smoothstep(.47, .86, wind);
    water_value += vec3(.10,.18,.16) * crest;
    float shoal = 1.0 - smoothstep(.48, .88, reach);
    vec3 shallows = vec3(.42,.60,.48) + vec3(.10,.12,.07) * fine;
    water_value = mix(water_value, shallows, shoal * .64);
    float tide = 0.57 + .016 * sin(TIME * .64 + p.x * .010 + p.y * .007);
    float ripple = abs(reach - tide);
    float foam = (1.0 - smoothstep(.018, .046, ripple)) * smoothstep(.36, .84, wind + fine * .08);
    water_value = mix(water_value, vec3(.64,.79,.73), foam * .46);

    return water_value;
}

vec3 lake_color(vec2 p, float reach, float wind) {
    vec3 lake_texture = texture(water, (p + vec2(floor(sin(p.y * .085 + TIME * .73)), 0.0)) / 183.0).rgb;
    vec3 lake = mix(vec3(.102,.285,.235), lake_texture * vec3(.80, .98, .74), .63);
    float circles = sin(p.x * .032 + p.y * .123 + wind * 5.4 - TIME * .95);
    float gleam = smoothstep(.87, .99, circles) * smoothstep(.48, .79, wind) * .093;
    lake += vec3(.55, .79, .50) * gleam;
    lake = mix(vec3(.27,.44,.29), lake, smoothstep(.49, .77, reach));
    return lake;
}

void fragment() {
    vec4 terrain = texture(TEXTURE, UV);
    vec2 p = floor((region_origin + UV * region_extent) / pixel_pitch);
    float fine = noise_at(p * .21) - .5;
    float light = noise_at(p * .013) - .5;
    float height = noise_at(p * vec2(.0047, .0105));
    float slope = height - noise_at((p + vec2(-9, -15)) * vec2(.0047, .0105));
    float turf = smoothstep(.44, .56, noise_at(p * .009 + vec2(8.4, 21.7)) + fine * .13);
    vec3 tuft = texture(grass, p / vec2(textureSize(grass, 0))).rgb;
    vec3 clover = texture(grass_variant, (p + vec2(29, 51)) / vec2(textureSize(grass_variant, 0))).rgb;
    float swale = noise_at(p * vec2(.0068, .0156) + vec2(31.2, 11.7));
    float clusters = noise_at(p * .048 + vec2(7.3, 24.1));
    float shade = smoothstep(.36, .70, swale * .76 + clusters * .24);
    vec3 grass_value = mix(tuft, clover, turf);
    vec3 meadow = grass_value * mix(vec3(1.055, 1.016, .92), vec3(.86, .96, .93), shade);
    meadow *= 1.0 + light * .085 + (height - .5) * .10 + slope * .25;
    vec3 path = texture(earth, p / vec2(textureSize(earth, 0))).rgb;
    vec3 mud = mix(texture(loam, p / 144.0).rgb, meadow * vec3(.76,.79,.70), .58);
    float road_grain = noise_at(p * .14 + vec2(17.0, 29.0)) - .5;
    float blade = smoothstep(.06, .26, grass_value.g - grass_value.r);
    float verge_wear = smoothstep(.02, .49, terrain.r + road_grain * .14);
    float trail = smoothstep(.18, .84, terrain.r + road_grain * .24 - blade * .10);
    vec3 dusty_path = mix(path * vec3(.96, .98, .91), path * vec3(.84, .83, .73), shade * .23);
    vec3 shoulder = mix(meadow, meadow * vec3(.94, .87, .72), verge_wear * .64);
    vec2 waterways = texture(waterways_mask, UV).rg;
    float ocean = smoothstep(.08, .27, waterways.g);
    float salt_bank = smoothstep(.02, .18, waterways.g);
    float moisture = min(1.0, terrain.g / .38) * (1.0 - salt_bank);
    float wet = smoothstep(.29, .77, moisture * (1.0 - terrain.b) + fine * .22);
    vec3 ground = mix(mix(shoulder, mud, wet), dusty_path, trail);
    if (volcanic) {
        float burnt = smoothstep(.18, .60, terrain.a + fine * .31);
        float rock_edge = smoothstep(.41, .70, terrain.a + fine * .33);
        vec3 stone = texture(basalt, p / 164.0).rgb;
        vec3 ashes = mix(mud * vec3(.74, .65, .68), stone, .38);
        ground = mix(ground, ashes, burnt * .91);
        ground = mix(ground, stone, rock_edge);
    } else {
        float sand = smoothstep(.14, .85, terrain.a + fine * .14 + road_grain * .09);
        float grit = floor((noise_at(p * .31) * .72 + shade * .28) * 5.0) / 5.0;
        vec3 beach = mix(vec3(.66,.55,.36), vec3(.84,.73,.52), grit);
        vec3 damp_sand = beach * vec3(.84,.91,.92);
        beach = mix(beach, damp_sand, smoothstep(.25, .50, terrain.b) * salt_bank);
        ground = mix(ground, beach, sand * (1.0 - trail * .63));
    }
    if (climate_enabled && !volcanic) {
        vec2 climate = texture(climate_mask, UV).rg;
        float wear = smoothstep(.22, .73, shade + fine * .16);
        float grain = dot(grass_value, vec3(.29, .57, .14));
        vec3 dry_turf = mix(ground * vec3(1.13, .87, .66), vec3(.59, .44, .26) * (.72 + grain * .55), wear * .61);
        float dry = smoothstep(.12, .94, climate.r + fine * .14);
        ground = mix(ground, dry_turf, dry * (1.0 - trail * .64));
        vec3 snow = mix(vec3(.55, .67, .74), vec3(.81, .87, .85), smoothstep(.22, .69, grain + light * .20));
        float cover = smoothstep(.17, .91, climate.g + (swale - .5) * .26 + fine * .10);
        ground = mix(ground, snow, cover * (1.0 - trail * .74));
    }
    if (paving_enabled) {
        vec3 paver = texture(paving, p / vec2(textureSize(paving, 0))).rgb;
        float stone = texture(paving_mask, UV).r;
        float laid = smoothstep(.31, .66, stone + road_grain * .12 - blade * .035);
        vec3 curb = mix(ground, dusty_path * vec3(.88, .85, .72), smoothstep(.03, .37, stone) * .29);
        ground = mix(curb, paver * (1.0 + light * .11 - shade * .075), laid);
    }
    float reach = terrain.b + fine * mix(.14, .035, salt_bank);
    float surface = smoothstep(.47, .55, reach);
    float bank = smoothstep(.30, .46, reach) * (1.0 - surface);
    ground = mix(ground, mix(path, mud, wet * .52 + .28), bank * .74 * (1.0 - salt_bank));
    if (surface > 0.0) {
        float wind = noise_at(p * vec2(.023, .058) - vec2(TIME * .056, 0));
        vec3 water_value;
        if (ocean >= .999) water_value = ocean_color(p, reach, wind, fine);
        else if (ocean <= .001) water_value = lake_color(p, reach, wind);
        else water_value = mix(lake_color(p, reach, wind), ocean_color(p, reach, wind, fine), ocean);
        ground = mix(ground, water_value, surface);
    }
    float river = waterways.r * (1.0 - surface);
    if (river > 0.001) {
        vec2 current = vec2(sin(p.y * .018 + TIME * .8) * 2.0, -TIME * 7.0);
        vec3 stream = texture(water, (p + current) / 155.0).rgb * vec3(.70, .96, .84);
        float glint = smoothstep(.82, .98, sin(p.x * .047 + p.y * .091 - TIME * 2.1));
        stream += vec3(.34, .48, .35) * glint * .16;
        float bank = smoothstep(.18, .82, river);
        ground = mix(ground, mix(vec3(.31,.38,.27), stream, bank), river * .96);
    }
    COLOR = vec4(ground, 1.0);
}
