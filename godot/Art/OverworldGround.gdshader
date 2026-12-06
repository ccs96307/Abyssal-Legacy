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
uniform int lair_form = 1;
uniform vec2 region_origin;
uniform vec2 region_extent;
uniform float pixel_pitch = 1.7777778;

float hash(vec2 p) {
    // At distant campaign coordinates a large floating-point sine phase
    // produces comb-like vertical bands. Avalanche the integer lattice instead.
    uvec2 cell = uvec2(ivec2(floor(p)));
    uint h = cell.x * 1597334677u ^ cell.y * 3812015801u;
    h = (h ^ (h >> 16u)) * 2146121005u;
    h = (h ^ (h >> 15u)) * 2221713035u;
    return float((h ^ (h >> 16u)) & 65535u) / 65535.0;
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
    vec3 shallows = vec3(.40,.72,.64) + vec3(.10,.12,.07) * fine;
    water_value = mix(water_value, shallows, shoal * .79);
    float tide = 0.535 + .018 * sin(TIME * .64 + p.x * .010 + p.y * .007);
    float ripple = abs(reach - tide);
    float foam = (1.0 - smoothstep(.005, .017, ripple)) * (.09 + .91 * smoothstep(.22, .77, wind + fine * .24));
    water_value = mix(water_value, vec3(.95,.97,.85), foam * .74);

    return water_value;
}

vec3 lake_color(vec2 p, float reach, float wind) {
    vec3 lake_texture = texture(water, (p + vec2(floor(sin(p.y * .085 + TIME * .73)), 0.0)) / 183.0).rgb;
    vec3 lake = mix(vec3(.102,.285,.235), lake_texture * vec3(.80, .98, .74), .63);
    float circles = sin(p.x * .032 + p.y * .123 + wind * 5.4 - TIME * .95);
    float gleam = smoothstep(.87, .99, circles) * smoothstep(.48, .79, wind) * .093;
    lake += vec3(.55, .79, .50) * gleam;
    lake = mix(vec3(.27,.44,.29), lake, smoothstep(.49, .77, reach));
    float wave = abs(reach - .533 - .007*sin(TIME*.91 + p.x*.065 + p.y*.041));
    float fringe = (1.0-smoothstep(.004,.014,wave))*smoothstep(.27,.66,wind);
    return mix(lake, vec3(.73,.85,.64),fringe*.76);
}

// Two short, staggered advections. Blend back before the local flow stretches
// the sprite at a bend. Both layers share a world origin across streamed sectors.
vec3 river_ink(vec2 p, vec2 flow, float phase) {
    return texture(water, (p - flow * (phase - .5) * 32.0) / 114.0).rgb;
}

vec3 channel(vec3 ground, vec2 p, float distance_in, vec2 flow, float winter, float fine, float clusters) {
    float d = distance_in + (clusters - .5) * 5.0 + fine * 2.2;
    float gravel = noise_at(p * .094);
    float shelf = d + 5.0 + gravel * 9.0;
    vec3 clay = mix(vec3(.64,.50,.30), vec3(.54,.66,.72), winter);
    vec3 rim = mix(vec3(.83,.73,.43), vec3(.95,.98,.99), winter);
    vec3 bank = clay * (1.07 + fine * .12 - .25 * smoothstep(-6.0, -.7, d));
    bank = mix(bank, rim, (1.0 - smoothstep(.7,3.2,abs(shelf))) * .90);
    ground = mix(ground, bank, smoothstep(-3.8, .2, shelf));

    float phase = fract(TIME / 4.0);
    vec3 ink = mix(river_ink(p,flow,phase), river_ink(p,flow,fract(phase+.5)), abs(phase*2.0-1.0));
    float depth = smoothstep(1.0, 22.0 + gravel * 6.0, d);
    vec3 pool = mix(vec3(.32,.68,.59),vec3(.064,.365,.435),depth);
    pool += winter * vec3(.024,.01,.083) + (ink.g - .42) * vec3(.66,.92,.88);
    pool *= mix(.66,1.0,smoothstep(.2,4.0,d));
    float foam_d = d - 4.3 - 1.4 * sin(TIME * 1.5 + p.x * .071 + p.y * .048);
    float foam = (1.0 - smoothstep(.6,2.1,abs(foam_d))) * smoothstep(.25,.65,gravel);
    pool = mix(pool,vec3(.85,.96,.87),foam*.72);
    ground = mix(ground,pool,smoothstep(-.8,.8,d));

    // Small gravel bars, with an upper-left facet and one darker submerged rim.
    vec2 cell = floor(p / vec2(11.0,8.0));
    float roll = hash(cell);
    if (d > -12.0 && d < 13.0 && roll < .38 && clusters > .41) {
        vec2 q = mod(p,vec2(11.0,8.0)) - vec2(3.0+floor(hash(cell+3.4)*5.0), 2.0+floor(roll*9.0));
        float r = length(q * vec2(.72,1.0)) / (1.2 + roll*3.2);
        vec3 stone = mix(vec3(.65,.60,.45),vec3(.67,.75,.78),winter);
        stone *= r > .86 ? .61 : q.y < 0.0 ? 1.25 : .98;
        float exposed = smoothstep(-12.0,-7.0,d) * (1.0-smoothstep(0.0,13.0,d));
        ground = mix(ground,stone,(1.0-smoothstep(.93,1.16,r))*exposed*.94);
    }
    return ground;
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
    vec2 at = ((p + .5) * pixel_pitch - region_origin) / region_extent;
    vec2 padded = vec2(textureSize(waterways_mask, 0));
    vec4 waterways = texture(waterways_mask, (at * (padded - 2.0) + 1.0) / padded);
    waterways.g = (waterways.g * 255.0 - 128.0) / 127.0;
    terrain.b = abs(waterways.g);
    float winter = 0.0;
    float ocean = smoothstep(.08, .27, waterways.g);
    float salt_bank = smoothstep(.02, .18, waterways.g);
    float moisture = min(1.0, terrain.g / .38) * (1.0 - salt_bank);
    float wet = smoothstep(.29, .77, moisture * (1.0 - terrain.b) + fine * .22);
    vec3 ground = mix(mix(shoulder, mud, wet), dusty_path, trail);
    if (!volcanic || salt_bank > 0.0) {
        float sand_mask = volcanic ? smoothstep(.012, .22, waterways.g) : terrain.a;
        float sand = smoothstep(.14, .85, sand_mask + fine * .14 + road_grain * .09);
        float grit = floor((noise_at(p * .31) * .72 + shade * .28) * 5.0) / 5.0;
        vec3 beach = mix(vec3(.81,.68,.46), vec3(.90,.78,.55), grit);
        float ridges = sin(p.y*.28 + p.x*.085 + clusters*2.2);
        beach += vec3(.055,.048,.033) * smoothstep(.80,.97,ridges) * shade;
        // Sparse fan shells on the upper tide line. Keep the wet margin clear.
        if (waterways.g > .19 && waterways.g < .43) {
            vec2 cell = floor(p / 37.0);
            float roll = hash(cell);
            if (roll < .22) {
                vec2 local = mod(p,37.0) - floor(vec2(5.0+roll*120.0,5.0+26.0*hash(cell+2.0)));
                local.x = abs(local.x);
                float oval = length(vec2(local.x*.72, local.y));
                if (oval <= 2.9 && local.x + local.y < 4.5) {
                    vec3 shell = mix(vec3(.94,.68,.49), vec3(.98,.91,.72), roll*4.5);
                    if (local.y > 1.0 || oval > 2.55) shell = vec3(.60,.46,.34);
                    else if (local.y < -.5 || local.x == 1.0) shell = vec3(1.0,.95,.79);
                    beach = shell;
                }
            }
        }
        vec3 damp_sand = beach * vec3(.84,.91,.92);
        beach = mix(beach, damp_sand, smoothstep(.25, .50, terrain.b) * salt_bank);
        ground = mix(ground, beach, sand * (1.0 - trail * .63));
    }
    if (climate_enabled) {
        vec2 climate = texture(climate_mask, UV).rg;
        float wear = smoothstep(.22, .73, shade + fine * .16);
        float grain = dot(grass_value, vec3(.29, .57, .14));
        vec3 dry_turf = mix(ground * vec3(1.13, .87, .66), vec3(.59, .44, .26) * (.72 + grain * .55), wear * .61);
        float dry = smoothstep(.12, .94, climate.r + fine * .14);
        ground = mix(ground, dry_turf, dry * (1.0 - trail * .64));
        vec3 snow = mix(vec3(.55, .67, .74), vec3(.81, .87, .85), smoothstep(.22, .69, grain + light * .20));
        float cover = smoothstep(.17, .91, climate.g + (swale - .5) * .26 + fine * .10);
        winter = cover;
        ground = mix(ground, snow, cover * (1.0 - trail * .74));
    }
    if (volcanic) {
        // Allow the neighbouring biome to continue under a weathered scree
        // apron. Fade before the stream boundary even at contour peaks.
        vec2 margin = min(at, vec2(1.0) - at) * region_extent;
        float border = smoothstep(14.0, 120.0, min(margin.x, margin.y));
        float debris = (terrain.a + fine * .15) * border;
        float shale = smoothstep(.05, .55, debris);
        float core = smoothstep(.58, .98, debris);
        // Slightly bend long seams. Keep broad slabs smaller than a person.
        vec2 slip = 5.2*sin(p.yx*vec2(.023,.034))+2.3*sin(p*.041);
        vec3 stone = texture(basalt, (p+slip) / 119.0).rgb;
        vec3 scree = vec3(.42, .34, .28) + stone * vec3(.68, .61, .45);
        if (lair_form==2) scree=scree.bgr*vec3(1.0,1.11,1.15);
        ground = mix(ground, scree, shale);
        // Follow the dark joints in the actual rock rather than overlaying
        // a second crack pattern. Broad heat pockets break up the repeat.
        float seam = 1.0 - smoothstep(.043,.081,dot(stone,vec3(.33333)));
        float heat = smoothstep(.55,.79,noise_at(p*.015)+.09*sin(p.x*.043+p.y*.031));
        float pulse = .76 + .16*sin(TIME*2.7+p.y*.051) + .08*sin(TIME*4.1-p.x*.07);
        stone = stone*vec3(1.05,1.14,.86)+vec3(.025,.036,.014);
        if (lair_form == 0) {
            stone *= vec3(.91,1.24,1.04);
            stone += heat*vec3(.012,.086,.099) + heat*seam*pulse*vec3(.04,.31,.36);
        } else
        stone += heat*vec3(.16,.055,.016) + heat*seam*pulse*vec3(1.05,.43,.088);
        if (lair_form == 2) stone = stone.bgr*vec3(.76,1.29,1.13);
        if (lair_form == 0) {
            vec2 offset = (at*region_extent - vec2(224.0,317.0))*1.19;
            float rim = length(offset * vec2(1.,1.19));
            if (rim < 102.) {
                vec2 q = abs(offset);
                float diamond = min(q.x + q.y * 2.8, q.y + q.x * 2.8);
                float spoke = atan(offset.y * 1.19, offset.x + .01) * (12./3.14159265);
                float course = rim > 76.0 ? 0. : .5;
                float joint = fract(spoke + course);
                vec3 inlay = vec3(.20,.24,.26) + texture(basalt,p/108.).rgb*.39;
                if (rim > 56.) {
                    inlay += (rim>76. ? vec3(.10,.082,.06) : vec3(.019,.01,.0));
                    if (joint<.08 || abs(rim-76.)<1.4) inlay*=.57;
                    else if (joint<.15) inlay+=.08;
                }
                vec3 gilt = vec3(.71,.49,.24) + .12*light - .095*offset.y/80.;
                if (abs(rim-94.)<2.2 || abs(rim-56.)<1.5 || diamond<44.)
                    inlay=gilt*(joint<.07 ? .75 : 1.);
                if (diamond<32.) inlay=offset.x*offset.y>0. ? vec3(.24,.67,.66) : vec3(.16,.38,.42);
                if (rim<6.) inlay=vec3(.96,.79,.54);
                if (abs(rim-66.)+abs(joint-.56)*20.<5.) inlay=gilt;
                stone=mix(stone,inlay,1.0-smoothstep(98.,102.,rim));
            }
        }
        ground = mix(ground, stone, core);
        // Stonework gradually replaces dirt on the same continuous road.
        // Local coordinates preserve the mortar at distant world positions.
        if (terrain.r > .01 && debris > .01) {
            vec2 here = floor(at*region_extent);
            float worn = smoothstep(.30,.69,terrain.r+road_grain*.12);
            float seal = lair_form == 0 ? smoothstep(98.,103.,length(
                (here-vec2(224.,317.))*vec2(1.19,1.4161))) : 1.;
            vec3 walkway;
            if (lair_form == 0) {
                vec2 grid = here + vec2(12.*mod(floor(here.y/15.),2.),0.);
                vec2 slab = mod(grid,vec2(24.,15.));
                float grout = min(slab.x,slab.y);
                float variation = hash(floor(grid/vec2(24.,15.)));
                walkway = mix(vec3(.40,.43,.43),vec3(.58,.54,.46),variation*.76);
                float facet = dot(texture(basalt,(p+slip)/101.).rgb,vec3(.33))-.10;
                walkway += light*.08 + facet*.34 + .045*(1.-slab.y/14.);
                float rim = texture(TEXTURE,at).r;
                // Set a narrow gilt fillet into the last course of blocks.
                if (rim > .54 && rim < .79) walkway = rim > .61 && rim < .71
                    ? vec3(.83,.64,.36)+facet*.37 : vec3(.31,.28,.27);
                worn = smoothstep(.38,.51,rim);
                if (grout<1.) walkway *= .63;
                else if (grout<2.) walkway += vec3(.11,.09,.052);
                else if (slab.y>=14.) walkway *= .84;
            } else {
                // Worn faces of the local stone, with unlit, recessed joints.
                float value = dot(texture(basalt,(p+slip)/119.).rgb,vec3(.33333));
                walkway = lair_form==2 ? vec3(.32,.44,.52) : vec3(.49,.36,.29);
                walkway += (value-.11)*.72;
                walkway *= 1.-seam*.25;
            }
            vec3 entry = mix(dusty_path,walkway,smoothstep(.18,.68,debris));
            ground = mix(ground,entry,seal*worn*shale);
        }
        // Isolated scree fragments anchor the grassy bank to the solid
        // stone. Shade a few-pixel upper facet and the lee side, not noise.
        if (debris>.015 && debris<.8 && border>.3 && trail<.12) {
            vec2 cell = floor(p/12.);
            float which = hash(cell);
            if (which>.54) {
                vec2 off = mod(p,12.)-vec2(3.+5.*hash(cell+vec2(17.,4.)),3.+4.*hash(cell+vec2(2.,41.)));
                float size = 1.2+2.0*(which-.54)*1.9;
                float edge = max(abs(off.x-.27*off.y)+abs(.63*off.y),abs(off.y)*1.65);
                vec3 chip = (lair_form==2 ? vec3(.25,.38,.46) : vec3(.39,.33,.34));
                chip += (.08-.13*(off.x+2.*off.y)/size);
                if (edge<size) ground=mix(ground,chip,.81);
                else if (edge<size+.9 && off.y>.0) ground*=.78;
            }
        }
        winter *= 1.0 - shale;
    }
    if (paving_enabled) {
        vec3 paver = texture(paving, p / vec2(textureSize(paving, 0))).rgb;
        float stone = texture(paving_mask, UV).r;
        float laid = smoothstep(.31, .66, stone + road_grain * .12 - blade * .035);
        vec3 curb = mix(ground, dusty_path * vec3(.88, .85, .72), smoothstep(.03, .37, stone) * .29);
        ground = mix(curb, paver * (1.0 + light * .11 - shade * .075), laid);
    }
    float reach = terrain.b + fine * mix(.022, .012, salt_bank);
    float surface = smoothstep(.488, .517, reach);
    float bank = smoothstep(.30, .46, reach) * (1.0 - surface);
    ground = mix(ground, mix(path, mud, wet * .52 + .28), bank * .74 * (1.0 - salt_bank));
    float river_depth = waterways.r * 102.0 - 32.0;
    if (river_depth > -23.0 && surface < 1.0) {
        vec2 flow = (waterways.ba * 255.0 - 128.0) / 127.0;
        ground = channel(ground, p, river_depth, flow, winter, fine, clusters);
    }
    if (surface > 0.0) {
        float wind = noise_at(p * vec2(.023, .058) - vec2(TIME * .056, 0));
        vec3 water_value;
        if (ocean >= .999) water_value = ocean_color(p, reach, wind, fine);
        else if (ocean <= .001) water_value = lake_color(p, reach, wind);
        else water_value = mix(lake_color(p, reach, wind), ocean_color(p, reach, wind, fine), ocean);
        ground = mix(ground, water_value, surface);
    }
    COLOR = vec4(ground, 1.0);
}
