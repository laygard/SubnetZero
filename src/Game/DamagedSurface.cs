using System;
using System.Collections.Generic;
using Godot;
using SubnetZero.Core;

namespace SubnetZero.Game;

/// <summary>
/// What a loose thing looks like after it was hit. It keeps its own pictures and gets holes, dents, cracks, bare metal, splinters and soot.
/// Every damaged thing has a material of its own, whole ones do not pay for any of this.
/// </summary>
public static class DamagedSurface
{
    // All places are in meters on the model, so everything stays where it is when the thing moves.
    private const string Code = """
        shader_type spatial;
        render_mode blend_mix, depth_draw_opaque, cull_disabled, diffuse_burley, specular_schlick_ggx;

        const int WOOD = 0;
        const int METAL = 1;
        const int GLASS = 2;
        const int PLASTIC = 3;
        const int CERAMIC = 4;
        const int CARDBOARD = 5;
        const int PLANT = 6;

        uniform sampler2D albedo_map : source_color, filter_linear_mipmap_anisotropic, repeat_enable, hint_default_white;
        uniform sampler2D normal_map : hint_normal, filter_linear_mipmap_anisotropic, repeat_enable;
        uniform sampler2D rough_map : filter_linear_mipmap_anisotropic, repeat_enable, hint_default_white;
        uniform sampler2D metal_map : filter_linear_mipmap_anisotropic, repeat_enable, hint_default_white;
        uniform sampler2D shade_map : filter_linear_mipmap_anisotropic, repeat_enable, hint_default_white;
        uniform sampler2D glow_map : source_color, filter_linear_mipmap, repeat_enable, hint_default_white;
        uniform vec4 tint : source_color = vec4(1.0);
        uniform vec3 glow = vec3(0.0);
        uniform float rough = 1.0;
        uniform float metal = 0.0;
        uniform float bumps = 1.0;
        uniform float cut_below = 0.0;
        uniform bool corner_colors = false;

        uniform int kind = 0;
        // What is under the paint or in the middle of a board
        uniform vec3 raw : source_color = vec3(0.6);
        // Whether the model itself shows its back, as a cloth does. Of all other things one only sees it through a hole.
        uniform bool shows_back = false;
        // Also on the inside, for parts that have broken off
        uniform bool raw_inside = false;
        uniform vec3 middle = vec3(0.0, 0.5, 0.0);
        uniform vec3 half_size = vec3(0.5);
        // Direction of the longest side
        uniform vec3 grain = vec3(0.0, 1.0, 0.0);
        uniform float damage = 0.0;
        uniform float seed = 0.0;
        uniform int hit_count = 0;
        // Place and strength, way and kind: 0 bullet, 1 blow, 2 explosion
        uniform vec4 hit_at[8];
        uniform vec4 hit_way[8];

        varying vec3 place;
        varying vec3 facing;
        // See BoardGrain
        varying flat vec4 board;
        varying flat vec2 board_length;

        float hash(vec3 p) {
            p = fract(p * vec3(0.1031, 0.1030, 0.0973) + 0.137);
            p += dot(p, p.yxz + 33.33);
            return fract((p.x + p.y) * p.z);
        }

        vec3 hash3(vec3 p) {
            return vec3(hash(p), hash(p + 17.3), hash(p + 41.7));
        }

        // From 0 to 1
        float noise(vec3 p) {
            vec3 cell = floor(p);
            vec3 f = p - cell;
            f = f * f * (3.0 - 2.0 * f);
            return mix(mix(mix(hash(cell), hash(cell + vec3(1.0, 0.0, 0.0)), f.x), mix(hash(cell + vec3(0.0, 1.0, 0.0)), hash(cell + vec3(1.0, 1.0, 0.0)), f.x), f.y),
                mix(mix(hash(cell + vec3(0.0, 0.0, 1.0)), hash(cell + vec3(1.0, 0.0, 1.0)), f.x), mix(hash(cell + vec3(0.0, 1.0, 1.0)), hash(cell + vec3(1.0)), f.x), f.y), f.z);
        }

        float size_of_all() {
            return max(half_size.x, max(half_size.y, half_size.z));
        }

        // How far sheet metal and cardboard are pressed in, as a way that only depends on the place. So no seam opens.
        vec3 crumple(vec3 p) {
            if (kind != METAL && kind != CARDBOARD) {
                return vec3(0.0);
            }
            vec3 out_side = (p - middle) / max(half_size, vec3(0.02));
            float size = min(size_of_all(), 0.6);
            float amount = smoothstep(0.35, 1.0, damage) * size * (kind == METAL ? 0.17 : 0.22);
            vec3 wide = p / size * 1.7 + seed;
            // The inside of a can has to give way as far as its outside, or it would come through.
            vec3 inward = -out_side / max(length(out_side), 0.4);
            vec3 way = inward * amount * (0.25 + 0.75 * noise(wide + 7.1));
            way += (vec3(noise(wide + 3.7), noise(wide + 11.9), noise(wide + 23.3)) - 0.5) * amount * 0.9;
            for (int i = 0; i < hit_count; i++) {
                if (hit_way[i].w > 1.5) {
                    // An explosion presses the whole side in.
                    float near = clamp(-dot(out_side, hit_way[i].xyz), 0.0, 1.0);
                    way += hit_way[i].xyz * near * hit_at[i].w * size * 0.12 * (0.4 + 0.9 * noise(wide * 1.6 + 5.0));
                }
            }
            // It stands on its lower side.
            way.y *= smoothstep(0.0, 0.15, p.y);
            return way;
        }

        void vertex() {
            place = VERTEX;
            facing = NORMAL;
            board = CUSTOM0;
            board_length = CUSTOM1.xy;
            VERTEX += crumple(VERTEX);
            if (kind == METAL && damage > 0.35) {
                // The inner side of a can keeps away from the outer one, or it would come through where the triangles are large.
                vec3 round_about = (place - middle) / max(half_size, vec3(0.02));
                round_about.y = 0.0;
                float inner = smoothstep(0.1, 0.5, -dot(NORMAL, normalize(round_about + vec3(0.0001))));
                VERTEX -= round_about * inner * smoothstep(0.35, 1.0, damage) * min(size_of_all(), 0.6) * 0.09;
            }
        }

        void fragment() {
            vec4 color = texture(albedo_map, UV) * tint;
            if (corner_colors) {
                color.rgb *= max(COLOR.rgb, vec3(0.0));
            }
            if (color.a < cut_below) {
                discard;
            }
            vec3 paint = color.rgb;
            float rough_here = texture(rough_map, UV).g * rough;
            float metal_here = texture(metal_map, UV).b * metal;
            vec3 out_side = normalize(facing);
            float size = size_of_all();
            float fine = noise(place * 190.0 + seed);
            float coarse = noise(place * 55.0 + seed);
            float patches = noise(place * 14.0 / clamp(size * 1.6, 0.15, 1.0) + seed);
            float bare = 0.0;
            float dark = 0.0;
            float soot = 0.0;
            // Slope of the surface in meters per meter, along the model
            vec3 slope = vec3(0.0);
            bool sheet = kind == METAL || kind == PLASTIC || kind == CARDBOARD;
            float small = clamp(size / 0.3, 0.45, 1.0);

            // Every board has a direction of its own: v runs along its grain and u across.
            vec3 fibres = board.xyz;
            float u = 0.0;
            float v = 0.0;
            float fibre = 0.0;
            float end_grain = 0.0;
            vec3 sideways = vec3(0.0);
            if (kind == WOOD) {
                if (dot(fibres, fibres) < 0.25) {
                    fibres = abs(out_side.y) < 0.7 ? vec3(0.0, 1.0, 0.0) : grain.y > 0.5 ? vec3(1.0, 0.0, 0.0) : grain;
                }
                vec3 flat_side = abs(out_side - fibres * dot(out_side, fibres));
                flat_side = flat_side.x > flat_side.y && flat_side.x > flat_side.z ? vec3(1.0, 0.0, 0.0) : flat_side.y > flat_side.z ? vec3(0.0, 1.0, 0.0) : vec3(0.0, 0.0, 1.0);
                sideways = normalize(cross(flat_side, fibres) + vec3(0.00001));
                end_grain = smoothstep(0.7, 0.85, abs(dot(out_side, fibres)));
                u = dot(place, sideways);
                v = dot(place, fibres);
                fibre = noise(vec3(u * 420.0, v * 16.0, board.w * 90.0 + seed));
            }

            for (int i = 0; i < hit_count; i++) {
                vec3 way = hit_way[i].xyz;
                float strength = hit_at[i].w;
                vec3 to_here = place - hit_at[i].xyz;
                float along = dot(to_here, way);
                float turned = dot(out_side, way);
                vec3 aside = to_here - way * along;
                float distance = length(aside);
                vec3 outward = aside / max(distance, 0.0001);
                if (hit_way[i].w > 1.5) {
                    float side = smoothstep(-0.25, 0.85, -turned);
                    soot = max(soot, side * strength * smoothstep(0.1, 0.75, patches * 0.75 + coarse * 0.25 + strength * 0.35));
                    // Splinters of the grenade
                    vec3 cell = floor(place * 38.0 + seed);
                    float spot = length(fract(place * 38.0 + seed) - 0.5);
                    bare = max(bare, step(0.955, hash(cell + 3.0)) * step(spot, 0.33) * step(0.25, side));
                    continue;
                }
                if (hit_way[i].w > 0.5) {
                    // A blade only reaches what is in front of it.
                    if (turned > -0.15 || along < -0.12 || along > 0.12) {
                        continue;
                    }
                    vec3 cut = normalize(cross(way, normalize(vec3(sin(float(i) * 2.4 + seed), 1.3, cos(float(i) * 1.7 + seed)))));
                    float across = abs(dot(aside, cut));
                    float length_left = 1.0 - smoothstep(0.03, 0.085, length(aside - cut * dot(aside, cut)));
                    float groove = (1.0 - smoothstep(0.002, 0.007 + 0.004 * fine, across)) * length_left;
                    bare = max(bare, groove);
                    dark = max(dark, (1.0 - smoothstep(0.0, 0.002, across)) * length_left * 0.7);
                    slope += cut * sign(dot(aside, cut)) * exp(-across * across / 0.0002) * length_left * 0.9;
                    continue;
                }

                // A bullet leaves a hole where it comes in and one where it goes out, but no stripe where it passes along.
                float straight = smoothstep(0.12, 0.35, abs(turned));
                float radius = (0.0085 + 0.006 * strength) * mix(0.65, 1.0, small);
                bool leaves = turned > 0.0;
                float ragged = distance * (0.8 + 0.45 * noise(outward * 5.0 + float(i) * 3.1 + seed));
                float reach = leaves ? 1.35 : 1.0;
                if (straight <= 0.0) {
                    continue;
                }
                if (kind == METAL) {
                    if (ragged < radius * straight) {
                        discard;
                    }
                    bare = max(bare, (1.0 - smoothstep(radius * 1.35, radius * 1.8 * reach, ragged + (fine - 0.5) * 0.005)) * straight);
                    dark = max(dark, (1.0 - smoothstep(radius, radius * 1.25, ragged)) * straight * 0.8);
                    float dent = radius * 6.0 * small;
                    slope += outward * (leaves ? -1.0 : 1.0) * exp(-distance * distance / (dent * dent)) * distance / dent * 1.5 * straight;
                } else if (kind == WOOD) {
                    dark = max(dark, (1.0 - smoothstep(radius * 0.8, radius * 1.25, ragged)) * straight);
                    // Slivers of different length are torn out along the grain.
                    float worn = smoothstep(0.3, 1.0, damage);
                    float across = dot(aside, sideways);
                    float strip = across / (0.0055 * small) + 0.5;
                    vec3 chance = hash3(vec3(floor(strip), float(i) * 7.0, seed + (leaves ? 3.0 : 0.0)));
                    float tip = 1.0 - abs(fract(strip) - 0.5) * 1.6;
                    float torn = (0.016 + (0.03 + 0.06 * worn) * chance.x) * tip * max(0.0, 1.0 - abs(across) / ((0.012 + 0.01 * worn) * reach)) * small;
                    float off = abs(dot(aside, fibres) - (chance.y - 0.5) * 0.02 * small);
                    if (worn > 0.05 && off < torn * worn * 0.8 * straight) {
                        discard;
                    }
                    bare = max(bare, (1.0 - smoothstep(torn * 1.3, torn * 1.7 + 0.002, off)) * step(0.0005, torn) * straight);
                    slope += sideways * (fibre - 0.5) * 1.2 * (1.0 - smoothstep(0.0, 0.05, distance)) * straight;
                } else if (kind == CERAMIC || kind == PLASTIC) {
                    float hole = radius * (kind == CERAMIC ? 1.7 : 1.0) * mix(0.7, 1.0, small);
                    float turn = atan(dot(aside, normalize(cross(way, vec3(0.31, 0.9, 0.3)))), dot(aside, normalize(cross(way, cross(way, vec3(0.31, 0.9, 0.3))))));
                    float edge = distance * (1.0 + 0.32 * abs(fract(turn * 1.1 + seed) - 0.5) + 0.2 * noise(outward * 4.0 + seed));
                    if (edge < hole * straight) {
                        discard;
                    }
                    bare = max(bare, (1.0 - smoothstep(hole * 1.2, hole * (leaves ? 2.6 : 1.9), edge + (coarse - 0.5) * 0.01)) * straight * (kind == CERAMIC ? 1.0 : 0.55));
                    // Thin cracks lead away from it.
                    float rays = kind == CERAMIC ? 7.0 : 5.0;
                    float bent = turn + (noise(place * 38.0 + seed) - 0.5) * 0.7;
                    float number = floor(bent / 6.2832 * rays);
                    float ray = abs(fract(bent / 6.2832 * rays) - 0.5) / rays * 6.2832 * distance;
                    float far = hole + (0.03 + 0.1 * hash(vec3(number, float(i), seed))) * (0.5 + strength) * small * 1.4;
                    dark = max(dark, (1.0 - smoothstep(0.0006, 0.0018, ray)) * (1.0 - smoothstep(far * 0.7, far, distance)) * straight * 0.85);
                } else if (kind == GLASS) {
                    float hole = radius * 0.5;
                    if (distance * (1.0 + 0.5 * noise(outward * 6.0 + float(i) + seed)) < hole * straight) {
                        discard;
                    }
                    bare = max(bare, (1.0 - smoothstep(hole * 1.1, hole * 1.7, distance + (fine - 0.5) * 0.004)) * straight * 0.7);
                    // Only what is smooth is glass. The case around a screen just has a hole.
                    float smooth_here = 1.0 - smoothstep(0.3, 0.5, rough_here);
                    vec3 one = normalize(cross(way, vec3(0.31, 0.9, 0.3)));
                    float bent = atan(dot(aside, one), dot(aside, cross(way, one))) + (noise(place * 30.0 + seed) - 0.5) * 0.35;
                    float number = floor(bent / 6.2832 * 11.0);
                    float ray = abs(fract(bent / 6.2832 * 11.0) - 0.5) / 11.0 * 6.2832 * distance;
                    float far = (0.06 + 0.22 * hash(vec3(number, float(i), seed))) * small;
                    float line = (1.0 - smoothstep(0.0003, 0.0012, ray)) * (1.0 - smoothstep(far * 0.6, far, distance));
                    // Two rings around it, broken between the rays
                    float ring = abs(distance - (0.022 + 0.012 * hash(vec3(number, seed, 1.0))) * small) + step(0.6, hash(vec3(number, seed, 5.0)));
                    line = max(line, 1.0 - smoothstep(0.0003, 0.0012, ring));
                    bare = max(bare, line * straight * smooth_here * 0.8);
                } else if (kind == CARDBOARD) {
                    if (ragged + (fine - 0.5) * 0.006 < radius * straight) {
                        discard;
                    }
                    bare = max(bare, (1.0 - smoothstep(radius * 1.2, radius * 2.6 * reach, ragged + (fine - 0.5) * 0.014)) * straight);
                    slope += outward * (leaves ? -1.0 : 1.0) * exp(-distance * distance / 0.0009) * distance * 45.0 * straight;
                } else {
                    if (ragged < radius * 1.5) {
                        discard;
                    }
                    bare = max(bare, 1.0 - smoothstep(radius * 1.6, radius * 2.5, ragged));
                }
            }

            // The more it has taken, the worse it looks as a whole.
            if (kind == METAL) {
                float worn = smoothstep(0.25, 1.0, damage);
                // Paint flakes off in small spots, most of all where the sheet is bent.
                float flakes = noise(place * 34.0 + seed) * 0.55 + noise(place * 90.0 + seed) * 0.3 + (1.0 - patches) * 0.35;
                bare = max(bare, smoothstep(0.0, 0.04, flakes - (1.06 - 0.2 * worn)) * step(0.001, worn));
                float scratch = noise(vec3(place.x * 9.0 + place.y * 160.0, place.y * 9.0 - place.z * 160.0, place.z * 9.0 + place.x * 40.0) + seed);
                bare = max(bare, step(0.93 - 0.07 * worn, scratch) * worn * 0.8);
                const float gap = 0.02;
                if (damage > 0.35) {
                    vec3 here = crumple(place);
                    vec3 change = vec3(dot(crumple(place + vec3(gap, 0.0, 0.0)) - here, out_side), dot(crumple(place + vec3(0.0, gap, 0.0)) - here, out_side), dot(crumple(place + vec3(0.0, 0.0, gap)) - here, out_side)) / gap;
                    slope += change * 1.2;
                }
            } else if (kind == WOOD) {
                float worn = smoothstep(0.3, 1.0, damage);
                float broken = smoothstep(0.45, 1.0, damage);
                // Straight cracks along the grain that open like a wedge
                float lane_width = 0.026 * mix(0.6, 1.0, small);
                float lane = floor(u / lane_width + board.w * 31.0);
                float part_length = 0.36 * mix(0.45, 1.0, small);
                float part = v / part_length + hash(vec3(lane, board.w * 57.0, seed));
                vec3 chance = hash3(vec3(lane, floor(part), board.w * 57.0 + seed));
                float half_crack = part_length * (0.18 + 0.3 * chance.y);
                float from_middle = abs(fract(part) - 0.5) * part_length / half_crack;
                float steps = v / 0.028 + chance.x * 9.0;
                float jog = mix(hash(vec3(floor(steps), lane, 3.0)), hash(vec3(floor(steps) + 1.0, lane, 3.0)), fract(steps)) - 0.5;
                float beside = abs((fract(u / lane_width + board.w * 31.0) - 0.3 - 0.4 * chance.z) * lane_width + jog * 0.003);
                float there = step(chance.x, 0.08 + 0.34 * worn) * step(from_middle, 1.0) * step(0.001, worn) * (1.0 - end_grain);
                float opening = (0.0006 + 0.0016 * worn * chance.z) * (1.0 - from_middle * from_middle);
                float pixel = max(fwidth(u), 0.00005);
                dark = max(dark, (1.0 - smoothstep(opening, opening + pixel, beside)) * clamp(opening * 2.0 / pixel, 0.0, 1.0) * there);
                bare = max(bare, (1.0 - smoothstep(opening + 0.0002, opening + 0.0006 + 0.003 * worn * fibre * chance.z, beside)) * there * (0.25 + 0.5 * chance.z));

                // The ends of boards are broken off in long, pointed splinters. What stands on the ground keeps its feet.
                float to_end = board_length.y - abs(v - board_length.x);
                float which = v > board_length.x ? 1.0 : 2.0;
                bool foot = abs(fibres.y) > 0.6 && place.y < middle.y;
                if (board_length.y > 0.0 && broken > 0.0 && !foot) {
                    vec3 fate = hash3(vec3(board.w * 91.0, which, seed));
                    float strip = u / 0.0075 + fate.z * 5.0;
                    float needle = u / 0.0024;
                    float length_here = 0.2 + 0.8 * hash(vec3(floor(strip), which, board.w * 91.0 + seed));
                    length_here *= 1.0 - 0.55 * abs(fract(strip) * 2.0 - 1.0);
                    length_here += 0.12 * hash(vec3(floor(needle), which, board.w * 77.0));
                    float gone = step(1.0 - 0.7 * broken, fate.x) * broken * (0.025 + 0.1 * fate.y) * min(1.0, board_length.y / 0.3) * length_here;
                    if (to_end < gone) {
                        discard;
                    }
                    bare = max(bare, (1.0 - smoothstep(gone + 0.002, gone + 0.006 + 0.025 * fibre, to_end)) * step(0.0001, gone));
                }

                // Long chips are gone from the outer edges: straight, and thinner towards one end.
                vec3 inside = half_size - abs(place - middle);
                float nearest = min(inside.x, min(inside.y, inside.z));
                float farthest = max(inside.x, max(inside.y, inside.z));
                float to_edge = inside.x + inside.y + inside.z - nearest - farthest;
                if (broken > 0.0 && nearest < 0.012) {
                    vec3 edge = step(vec3(farthest - 0.00001), inside);
                    float run = dot(place, edge) / (0.15 * mix(0.5, 1.0, small)) + dot(sign(place - middle) * (1.0 - edge), vec3(1.3, 2.7, 5.1));
                    vec3 fate = hash3(vec3(floor(run), dot(edge, vec3(1.0, 2.0, 3.0)), dot(sign(place - middle) * (1.0 - edge), vec3(1.0, 3.0, 9.0)) + seed));
                    float taper = fate.z > 0.5 ? fract(run) : 1.0 - fract(run);
                    float gone = step(fate.x, 0.75 * broken) * broken * small * (0.008 + 0.022 * fate.y) * taper * step(taper, 0.94);
                    gone *= 0.85 + 0.3 * hash(vec3(floor(dot(place, edge) / 0.012), fate.x, 1.0));
                    if (to_edge < gone) {
                        discard;
                    }
                    bare = max(bare, (1.0 - smoothstep(gone + 0.001, gone + 0.003 + 0.006 * fibre, to_edge)) * step(0.0001, gone));
                }
            } else if (kind == CERAMIC || kind == PLASTIC) {
                if (damage > 0.3) {
                    // The thing is cracked into cells, and those around the first hit fall out.
                    float cell_size = clamp(size * 0.42, 0.025, 0.2);
                    vec3 p = place / cell_size + seed;
                    vec3 base = floor(p - 0.5);
                    float first = 9.0, second = 9.0;
                    vec3 own = vec3(0.0);
                    for (int n = 0; n < 8; n++) {
                        vec3 cell = base + vec3(float(n & 1), float((n >> 1) & 1), float((n >> 2) & 1));
                        vec3 point = cell + 0.2 + 0.6 * hash3(cell);
                        float far = length(p - point);
                        if (far < first) {
                            second = first;
                            first = far;
                            own = point;
                        } else if (far < second) {
                            second = far;
                        }
                    }
                    float rift = (second - first) * cell_size;
                    vec3 core = (own - seed) * cell_size;
                    // Only what is around the first hits is cracked. Plastic is tougher than pottery and has thin parts that would hang in the air.
                    float near = 0.0;
                    for (int i = 0; i < hit_count; i++) {
                        vec3 line = core - hit_at[i].xyz;
                        float along = dot(line, hit_way[i].xyz);
                        float far = length(line - hit_way[i].xyz * along * step(hit_way[i].w, 0.5));
                        if (damage > 0.5 && i < 2 && far < cell_size * (kind == CERAMIC ? 0.3 + 0.45 * smoothstep(0.5, 1.0, damage) : 0.3)) {
                            discard;
                        }
                        near = max(near, 1.0 - smoothstep(0.5, 1.0, far / (size * (kind == CERAMIC ? 0.5 + damage : 0.12 + 0.25 * damage))));
                    }
                    float strong = smoothstep(0.3, 0.6, damage) * near;
                    dark = max(dark, (1.0 - smoothstep(0.0007, 0.0022, rift)) * strong * 0.9);
                    bare = max(bare, (1.0 - smoothstep(0.001, 0.004 + 0.004 * coarse, rift)) * strong * (kind == CERAMIC ? 0.6 : 0.15));
                }
            } else if (kind == CARDBOARD) {
                float worn = smoothstep(0.35, 1.0, damage);
                float tear = abs(noise(place * 6.0 / clamp(size * 1.5, 0.15, 1.0) + seed) - 0.5) + (fine - 0.5) * 0.02;
                float where = smoothstep(0.62 - 0.2 * worn, 0.68 - 0.2 * worn, noise(place * 3.3 / clamp(size * 1.5, 0.15, 1.0) + seed + 5.0));
                if (tear < 0.03 * worn * where) {
                    discard;
                }
                bare = max(bare, (1.0 - smoothstep(0.05 * worn, 0.05 * worn + 0.035, tear)) * where * step(0.01, worn));
                slope += (vec3(noise(place * 21.0 + seed), noise(place * 21.0 + seed + 4.0), noise(place * 21.0 + seed + 8.0)) - 0.5) * worn * 0.7;
            } else if (kind == PLANT) {
                // Whole leaves are missing, the pot is not green.
                float green = step(max(color.r, color.b) * 1.04, color.g);
                float outer = length((place - middle) / max(half_size, vec3(0.02))) / 1.2;
                // The outermost ones go first, so that no leaf hangs in the air.
                if (green > 0.5 && outer + (noise(place * 17.0 + seed) - 0.5) * 0.7 > 1.25 - damage * 0.85) {
                    discard;
                }
            }

            bare *= kind == PLANT ? 0.5 : 1.0;
            vec3 under = raw * (0.8 + 0.35 * fine);
            if (kind == METAL) {
                // Zinc and copper have no paint that could come off.
                under = mix(under, paint * (0.85 + 0.4 * fine), smoothstep(0.4, 0.8, metal_here));
            } else if (kind == GLASS) {
                under = mix(paint, under, 0.55);
            }
            float under_rough = kind == METAL ? 0.38 : kind == GLASS ? 0.5 : 0.85;
            float under_metal = kind == METAL ? 0.9 : 0.0;
            if (raw_inside && !FRONT_FACING) {
                bare = 1.0;
            }
            if (kind == WOOD) {
                // Torn wood shows its fibres.
                under *= 0.72 + 0.45 * fibre;
                if (!raw_inside && !shows_back && !FRONT_FACING) {
                    bare = 1.0;
                    dark = max(dark, 0.45);
                }
            }
            color.rgb = mix(color.rgb, under, clamp(bare, 0.0, 1.0));
            rough_here = mix(rough_here, under_rough, bare);
            metal_here = mix(metal_here, under_metal, bare);
            if (!raw_inside && !shows_back && !FRONT_FACING && kind == METAL) {
                // Through a hole one looks into the dark.
                dark = max(dark, 0.65);
            }
            color.rgb *= 1.0 - 0.88 * dark;
            soot = clamp(soot * 0.94, 0.0, 0.94);
            color.rgb = mix(color.rgb, vec3(0.016, 0.014, 0.013) + paint * 0.03, soot);
            rough_here = mix(rough_here, 0.95, max(soot, dark));
            metal_here *= 1.0 - max(soot, dark);

            slope -= out_side * dot(slope, out_side);
            slope = clamp(slope, vec3(-1.6), vec3(1.6));
            vec3 lean = (VIEW_MATRIX * MODEL_MATRIX * vec4(slope, 0.0)).xyz;
            NORMAL = normalize(NORMAL - (FRONT_FACING ? lean : -lean));
            NORMAL_MAP = texture(normal_map, UV).rgb;
            NORMAL_MAP_DEPTH = bumps * (1.0 - 0.7 * bare);
            ALBEDO = max(color.rgb, vec3(0.0));
            ROUGHNESS = clamp(rough_here, 0.08, 1.0);
            METALLIC = clamp(metal_here, 0.0, 1.0);
            AO = texture(shade_map, UV).r;
            EMISSION = glow * texture(glow_map, UV).rgb * step(damage, 0.5);
        }
        """;

    /// <summary>For <see cref="ShaderPrograms"/>.</summary>
    public static IEnumerable<string> Programs => [Code];

    private static readonly StringName m_DamageName = "damage", m_CountName = "hit_count", m_PlacesName = "hit_at", m_WaysName = "hit_way";
    private static Shader? m_Shader;

    /// <summary>What comes to light where the surface is gone.</summary>
    public static Color RawOf(DecorMaterial kind) => kind switch
    {
        DecorMaterial.Wood => new Color(0.84f, 0.67f, 0.45f),
        DecorMaterial.Metal => new Color(0.74f, 0.74f, 0.76f),
        DecorMaterial.Ceramic => new Color(0.72f, 0.5f, 0.38f),
        DecorMaterial.Cardboard => new Color(0.74f, 0.62f, 0.46f),
        DecorMaterial.Plant => new Color(0.5f, 0.55f, 0.28f),
        _ => new Color(0.82f, 0.83f, 0.84f),
    };

    /// <summary>Whether this material can show damage. What light shines through stays as it is.</summary>
    public static bool Knows(Material? original) => original is StandardMaterial3D { Transparency: BaseMaterial3D.TransparencyEnum.Disabled or BaseMaterial3D.TransparencyEnum.AlphaScissor };

    /// <param name="bounds">Of the whole thing, in the space of its shape.</param>
    /// <param name="seed">So that two of the same kind do not look alike.</param>
    /// <param name="part">For a part that has broken off, which shows its inside.</param>
    public static ShaderMaterial Create(StandardMaterial3D original, DecorMaterial kind, Godot.Aabb bounds, float seed, bool part = false)
    {
        m_Shader ??= ShaderPrograms.Get(Code);
        var material = new ShaderMaterial { ResourceName = original.ResourceName, Shader = m_Shader };
        foreach ((string name, Texture2D? picture) in new[]
        {
            ("albedo_map", original.AlbedoTexture), ("normal_map", original.NormalEnabled ? original.NormalTexture : null), ("rough_map", original.RoughnessTexture),
            ("metal_map", original.MetallicTexture), ("shade_map", original.AOEnabled ? original.AOTexture : null), ("glow_map", original.EmissionEnabled ? original.EmissionTexture : null),
        })
        {
            if (picture is not null)
            {
                material.SetShaderParameter(name, picture);
            }
        }

        Vector3 size = bounds.Size;
        material.SetShaderParameter("tint", original.AlbedoColor);
        material.SetShaderParameter("rough", original.Roughness);
        material.SetShaderParameter("metal", original.Metallic);
        material.SetShaderParameter("bumps", original.NormalEnabled ? original.NormalScale : 0);
        material.SetShaderParameter("cut_below", original.Transparency == BaseMaterial3D.TransparencyEnum.AlphaScissor ? original.AlphaScissorThreshold : 0);
        material.SetShaderParameter("corner_colors", original.VertexColorUseAsAlbedo);
        if (original.EmissionEnabled)
        {
            Color light = original.Emission.SrgbToLinear() * original.EmissionEnergyMultiplier;
            material.SetShaderParameter("glow", new Vector3(light.R, light.G, light.B));
        }

        // Bare plastic and pottery look much like the thing itself, only paler.
        Color raw = RawOf(kind);
        material.SetShaderParameter("kind", (int)kind);
        material.SetShaderParameter("raw", raw);
        material.SetShaderParameter("raw_inside", part);
        material.SetShaderParameter("shows_back", original.CullMode == BaseMaterial3D.CullModeEnum.Disabled);
        material.SetShaderParameter("middle", bounds.GetCenter());
        material.SetShaderParameter("half_size", size / 2);
        material.SetShaderParameter("grain", size.X >= size.Y && size.X >= size.Z ? Vector3.Right : size.Y >= size.Z ? Vector3.Up : Vector3.Back);
        material.SetShaderParameter("seed", seed);
        return material;
    }

    /// <param name="toShape">From the model to the shape that has this material.</param>
    public static void Show(ShaderMaterial material, IReadOnlyList<DecorHit> hits, float damage, Transform3D toShape)
    {
        var places = new Vector4[DecorPiece.MaxHits];
        var ways = new Vector4[DecorPiece.MaxHits];
        int count = Math.Min(hits.Count, places.Length);
        for (int i = 0; i < count; i++)
        {
            DecorHit hit = hits[i];
            Vector3 place = toShape * WorldView.ToGodot(hit.At), way = (toShape.Basis * WorldView.ToGodot(hit.Way)).Normalized();
            places[i] = new Vector4(place.X, place.Y, place.Z, hit.Strength);
            ways[i] = new Vector4(way.X, way.Y, way.Z, (float)hit.Kind);
        }

        material.SetShaderParameter(m_DamageName, damage);
        material.SetShaderParameter(m_PlacesName, places);
        material.SetShaderParameter(m_WaysName, ways);
        material.SetShaderParameter(m_CountName, count);
    }
}
