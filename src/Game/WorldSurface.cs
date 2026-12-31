using System.Collections.Generic;
using Godot;
using SubnetZero.Core;
using SubnetZero.ModApi;

namespace SubnetZero.Game;

/// <summary>
/// The look of walls and grounds of a map. Pictures are laid on from outside, so models need no texture coordinates.
/// Compared to the standard material it adds fine grain right in front of the eyes, joints with real depth, large soft
/// changes that hide the repetition, and wet places that reflect. Only for the two real renderers, not for Compatibility.
/// </summary>
public static class WorldSurface
{
    private const string Code = """
        shader_type spatial;
        render_mode blend_mix, depth_draw_opaque, cull_back, diffuse_burley, specular_schlick_ggx;

        """ + Rain.Code + """
        uniform vec4 tint : source_color = vec4(1.0);
        uniform sampler2D albedo_map : source_color, filter_linear_mipmap_anisotropic, repeat_enable, hint_default_white;
        uniform sampler2D normal_map : hint_normal, filter_linear_mipmap_anisotropic, repeat_enable;
        uniform sampler2D orm_map : filter_linear_mipmap_anisotropic, repeat_enable, hint_default_white;
        uniform sampler2D height_map : filter_linear_mipmap, repeat_enable, hint_default_white;
        uniform sampler2D grain_map : hint_normal, filter_linear_mipmap_anisotropic, repeat_enable;
        uniform sampler2D stain_map : filter_linear_mipmap, repeat_enable, hint_default_white;
        uniform float scale = 0.5;
        uniform float rough = 1.0;
        uniform float metal = 1.0;
        // Depth of the joints in meters, 0 for flat surfaces
        uniform float depth = 0.0;
        uniform float grain = 0.2;
        // No pattern in the picture, so it can be mixed with itself
        uniform bool scatter = false;
        // How much the colors of the corners turn the color
        uniform float stain = 1.0;
        // A second surface below the first
        uniform sampler2D worn_albedo : source_color, filter_linear_mipmap_anisotropic, repeat_enable, hint_default_white;
        uniform sampler2D worn_normal : hint_normal, filter_linear_mipmap_anisotropic, repeat_enable;
        uniform sampler2D worn_orm : filter_linear_mipmap_anisotropic, repeat_enable, hint_default_white;
        uniform float worn_scale = 0.5;
        uniform float worn_share = 0.0;
        uniform float joints = 0.0;
        // 0 to 1, how much of the ground is wet
        uniform float wet = 0.0;
        // 1 for a lawn, which soaks up almost all of the rain
        uniform float drinks = 0.0;
        // 0 low, 1 medium, 2 high
        uniform int quality = 1;
        // What years outside have done to it: 0 for things that stay clean, 1 for plaster and stone
        uniform float aging = 0.0;

        varying vec3 place;
        varying vec3 facing;
        // Which way the boards run: 1 as in the picture, 0.75 along z, 0.5 upright. tools/assets/wood_grain.py writes it.
        varying flat float direction;

        void vertex() {
            direction = COLOR.a;
            place = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xyz;
            facing = normalize(mat3(MODEL_MATRIX) * NORMAL);
        }

        vec2 flat_place(vec3 p, int axis) {
            return axis == 0 ? vec2(-p.z, -p.y) : axis == 1 ? vec2(p.x, p.z) : vec2(p.x, -p.y);
        }

        bool is_turned(float way, int axis) {
            return axis == 1 ? way > 0.6 && way < 0.9 : way < 0.6;
        }

        // The picture a quarter further
        vec2 turn(vec2 uv, bool turned) {
            return turned ? vec2(uv.y, -uv.x) : uv;
        }

        // Turns a normal of a picture into the world. x runs along the picture, y up in it.
        vec3 to_world(vec3 n, int axis, vec3 base) {
            if (axis == 0) {
                return vec3(0.0, n.y, -n.x) + vec3(base.x, 0.0, 0.0) * n.z + vec3(0.0, base.y, base.z);
            }
            if (axis == 1) {
                return vec3(n.x, 0.0, -n.y) + vec3(0.0, base.y, 0.0) * n.z + vec3(base.x, 0.0, base.z);
            }
            return vec3(n.x, n.y, 0.0) + vec3(0.0, 0.0, base.z) * n.z + vec3(base.x, base.y, 0.0);
        }

        // How much a puddle mirrors where the eye meets the clouds in it. The engine only knows a blurred sky for that, which is the same grey
        // everywhere, and the puddle would look like dry stone. Stronger than real water, because the pictures are not as bright as a real sky.
        float cloud_mirror(vec3 look, vec2 lean) {
            vec3 up = normalize(vec3(look.x, -look.y, look.z)) + vec3(lean.x, 0.0, lean.y) * 0.5;
            vec2 at = up.xz / (max(up.y, 0.0) + 0.22);
            float cloud = textureLod(stain_map, at * 0.16 + 0.21, 0.0).r * 0.7 + textureLod(stain_map, at * 0.43 + 0.57, 0.0).r * 0.3;
            return mix(0.62, 1.15, smoothstep(0.74, 0.96, cloud));
        }

        vec3 unpack(vec3 n) {
            vec2 xy = n.xy * 2.0 - 1.0;
            return vec3(xy, sqrt(max(0.0, 1.0 - dot(xy, xy))));
        }

        // Walks along the view into the relief until it is below the surface.
        vec2 sink(vec2 uv, vec3 view, int axis, bool turned, vec2 dx, vec2 dy, float far, float share, out float shade) {
            vec2 along = turn(flat_place(view, axis), turned);
            float into = max(abs(view[axis]), 0.18);
            float strength = depth * share * (1.0 - smoothstep(9.0, 15.0, far));
            float steps = mix(20.0, 8.0, clamp(far / 12.0, 0.0, 1.0));
            // view points from the eye into the scene
            vec2 way = along / into * strength * scale / steps;
            float level = 1.0;
            float before = 1.0;
            float found = textureGrad(height_map, uv, dx, dy).r;
            for (int i = 0; i < 20 && level > found && float(i) < steps; i++) {
                before = level - found;
                uv += way;
                level -= 1.0 / steps;
                found = textureGrad(height_map, uv, dx, dy).r;
            }
            float after = found - level;
            uv -= way * clamp(after / max(after + before, 0.001), 0.0, 1.0) * step(level, found);
            shade = found;
            return uv;
        }

        // The same picture from two other places. Which ones changes slowly along the surface, and the brighter one wins where
        // they meet, so stones and cracks stay whole. After Inigo Quilez, "texture repetition".
        void spread(vec2 uv, out vec2 first, out vec2 second, out float share) {
            float pick = texture(stain_map, uv * 0.137).g * 24.0 + texture(stain_map, uv * 0.071 + 0.3).r * 9.0;
            float number = floor(pick);
            first = fract(sin(vec2(3.0, 7.0) * number) * 43.7);
            second = fract(sin(vec2(3.0, 7.0) * (number + 1.0)) * 43.7);
            share = pick - number;
        }

        // Large soft stains from the sides that matter. Straight walls and grounds need only one of them.
        vec3 stains(vec3 p, vec3 weight, vec3 dx, vec3 dy) {
            vec3 sum = vec3(0.0);
            if (weight.y >= 0.02) {
                sum += textureGrad(stain_map, p.xz, dx.xz, dy.xz).rgb * weight.y;
            }
            if (weight.x >= 0.02) {
                sum += textureGrad(stain_map, p.zy, dx.zy, dy.zy).rgb * weight.x;
            }
            if (weight.z >= 0.02) {
                sum += textureGrad(stain_map, p.xy, dx.xy, dy.xy).rgb * weight.z;
            }
            return sum;
        }

        // 0 to 1 instead of the light grey to white of the picture
        float spots(vec2 uv) {
            return clamp((texture(stain_map, uv).r - 0.62) * 2.63, 0.0, 1.0);
        }

        // Rain runs down walls and takes the dust along, splashes back from the street, and where it stays damp moss grows.
        void grow_old(vec3 base, float far, inout vec3 color, inout float shine, inout vec3 normal, float ao, float share) {
            float upright = 1.0 - smoothstep(0.3, 0.6, abs(base.y));
            // A step away from the wall, because the roof above it reaches out over its foot.
            vec3 aside = vec3(base.x, 0.0, base.z) * 1.1;
            if (base.y > 0.8) {
                // Drops fall now here, now there, so the ground below the edge of a roof has no straight border between old and clean.
                float drift = spots(place.xz * 0.83 + 0.29) * 12.0;
                aside.xz += vec2(cos(drift), sin(drift)) * 0.28;
            }
            float outside = under_sky(place + aside + vec3(0.0, 0.3, 0.0));
            if (outside * share < 0.01) {
                return;
            }
            vec2 land = rain_ground(place.xz + base.xz * 0.3);
            float amount = share * outside;
            float grey = dot(color, vec3(0.3, 0.6, 0.1));
            if (upright > 0.0) {
                float along = dot(place.xz, vec2(base.z, -base.x));
                float above = place.y - land.x;
                // Long thin runs, each of them of another length
                float broad = spots(vec2(along * 0.31, place.y * 0.021 + 0.37));
                float fine = spots(vec2(along * 1.63 + 0.2, place.y * 0.047));
                float cloud = spots(vec2(along, place.y) * 0.19 + 0.63);
                float runs = smoothstep(0.52, 0.0, broad * 0.6 + fine * 0.4) * (0.45 + 0.55 * cloud);
                color *= mix(vec3(1.0), vec3(0.56, 0.52, 0.46), runs * 0.7 * upright * amount);
                // Sun and rain have bleached the rest a little.
                color = mix(color, vec3(grey) * vec3(1.12, 1.07, 0.98), 0.24 * smoothstep(0.45, 1.0, cloud) * upright * amount);
                // The foot: splashed with dirt, damp and green in places
                if (above > -0.6 && above < 2.4) {
                    float edge = 0.22 + 0.75 * spots(vec2(along * 0.43 + 0.1, 0.27)) + 0.25 * (fine - 0.5);
                    float foot = smoothstep(edge + 0.45, edge * 0.25, above) * upright * amount;
                    color *= mix(vec3(1.0), vec3(0.44, 0.39, 0.32), foot * 0.8);
                    shine = mix(shine, 0.97, foot);
                    float moss = smoothstep(0.42, 0.72, spots(vec2(along, place.y) * 0.83 + 0.11) + 0.35 * (1.0 - ao)) * smoothstep(edge * 0.8 + 0.1, 0.0, above) * upright * amount;
                    color = mix(color, vec3(0.055, 0.072, 0.022) * (0.6 + 1.6 * grey), moss * 0.8);
                }
                // Old plaster and hewn stone are never quite even. In light from the side one sees that.
                float near = 1.0 - smoothstep(12.0, 24.0, far);
                if (near > 0.0) {
                    vec2 at = vec2(along, place.y) * 0.29;
                    const float step_size = 0.012;
                    float here = texture(stain_map, at).r;
                    vec2 slope = vec2(texture(stain_map, at + vec2(step_size, 0.0)).r - here, texture(stain_map, at + vec2(0.0, step_size)).r - here);
                    normal -= (vec3(base.z, 0.0, -base.x) * slope.x + vec3(0.0, slope.y, 0.0)) * 1.5 * near * upright * share;
                }
            } else if (base.y > 0.8) {
                // Dust, earth and moss gather in the joints and where nobody walks.
                float edge = smoothstep(0.02, 0.42, land.y);
                float patch = spots(place.xz * 0.37 + 0.41);
                float finer = spots(place.xz * 1.9 + 0.17);
                float joint = smoothstep(0.9, 0.45, ao);
                float dirt = clamp(edge * (0.35 + 0.75 * patch) + 0.25 * joint * patch, 0.0, 1.0) * amount;
                color *= mix(vec3(1.0), vec3(0.5, 0.44, 0.35), dirt * 0.72);
                shine = mix(shine, 0.97, dirt);
                float moss = smoothstep(0.62, 0.95, edge * 0.75 + patch * 0.35 + joint * 0.45 - finer * 0.3) * amount;
                color = mix(color, vec3(0.06, 0.08, 0.024) * (0.6 + 1.6 * grey) * (0.7 + 0.6 * finer), moss * 0.85);
            }
        }

        void fragment() {
            vec3 base = normalize(facing);
            vec3 weight = pow(abs(base), vec3(8.0));
            weight /= weight.x + weight.y + weight.z;
            float far = length(VERTEX);
            vec3 view = normalize(place - CAMERA_POSITION_WORLD);
            vec3 place_x = dFdx(place);
            vec3 place_y = dFdy(place);

            vec3 color = vec3(0.0);
            vec3 surface = vec3(0.0);
            vec3 normal = vec3(0.0);
            float height = 0.0;
            float near = quality > 0 ? 1.0 - smoothstep(5.0, 11.0, far) : 0.0;
            for (int axis = 0; axis < 3; axis++) {
                float share = weight[axis];
                if (share < 0.02) {
                    continue;
                }
                bool turned = is_turned(direction, axis);
                vec2 uv = turn(flat_place(place, axis), turned) * scale;
                vec2 dx = turn(flat_place(place_x, axis), turned) * scale;
                vec2 dy = turn(flat_place(place_y, axis), turned) * scale;
                float top = 1.0;
                vec2 first = vec2(0.0);
                vec2 second = vec2(0.0);
                float part = 0.0;
                bool scattered = scatter && quality > 0;
                if (scattered) {
                    spread(uv, first, second, part);
                }
                if (quality > 1 && depth > 0.0 && far < 15.0 && share > 0.5) {
                    // Scattered pictures bring their own heights along. Where two of them meet the surface is flat, or it would jump there.
                    vec2 shift = part < 0.5 ? first : second;
                    float deep = scattered ? smoothstep(0.0, 0.3, abs(part - 0.5)) : 1.0;
                    uv = sink(uv + shift, view, axis, turned, dx, dy, far, deep, top) - shift;
                    top = mix(1.0, top, deep);
                }
                vec3 paint;
                vec3 orm;
                vec3 n;
                if (scattered) {
                    // Most of the surface shows only one of them, the other one does not have to be read there.
                    if (part < 0.2 || part > 0.8) {
                        vec2 one = uv + (part < 0.5 ? first : second);
                        paint = textureGrad(albedo_map, one, dx, dy).rgb;
                        orm = textureGrad(orm_map, one, dx, dy).rgb;
                        n = unpack(textureGrad(normal_map, one, dx, dy).rgb);
                    } else {
                        vec3 a = textureGrad(albedo_map, uv + first, dx, dy).rgb;
                        vec3 b = textureGrad(albedo_map, uv + second, dx, dy).rgb;
                        float lead = clamp(0.25 * (dot(a, vec3(1.0)) - dot(b, vec3(1.0))), -0.12, 0.12);
                        part = smoothstep(0.33, 0.67, part - lead);
                        paint = mix(a, b, part);
                        orm = mix(textureGrad(orm_map, uv + first, dx, dy).rgb, textureGrad(orm_map, uv + second, dx, dy).rgb, part);
                        n = unpack(mix(textureGrad(normal_map, uv + first, dx, dy).rgb, textureGrad(normal_map, uv + second, dx, dy).rgb, part));
                    }
                } else {
                    paint = textureGrad(albedo_map, uv, dx, dy).rgb;
                    orm = textureGrad(orm_map, uv, dx, dy).rgb;
                    n = unpack(textureGrad(normal_map, uv, dx, dy).rgb);
                }
                if (near > 0.0) {
                    // Fine grain, three times in every meter
                    float finer = 3.1 / scale;
                    vec3 g = unpack(textureGrad(grain_map, uv * finer, dx * finer, dy * finer).rgb);
                    n = normalize(vec3(n.xy + g.xy * grain * near * (1.0 - 0.8 * orm.b * metal), n.z));
                }
                n = turned ? vec3(n.y, -n.x, n.z) : n;
                if (joints > 0.0 && quality > 0) {
                    // Little light gets into joints. They are the lower half of the heights.
                    paint *= 1.0 - joints * (1.0 - smoothstep(0.1, 0.5, textureGrad(height_map, uv, dx, dy).r));
                }
                color += paint * share;
                surface += orm * share;
                normal += to_world(n, axis, base) * share;
                height += top * share;
            }

            float open = 0.0;
            // Where the upper layer is gone. Its edge follows the bright and dark spots of the picture, so it looks broken off.
            if (worn_share > 0.0 && quality > 0) {
                vec3 p = place / 7.3 + 0.19;
                vec3 q = place / 1.9 + 0.53;
                float large = stains(p, weight, place_x / 7.3, place_y / 7.3).r;
                float small = stains(q, weight, place_x / 1.9, place_y / 1.9).g;
                float gone = large * 0.65 + small * 0.35 + (dot(color, vec3(0.333)) - 0.25) * 0.25;
                float line = mix(0.62, 1.0, worn_share);
                float edge = smoothstep(line, line - 0.035, gone);
                open = edge;
                if (edge > 0.0) {
                    vec3 below = vec3(0.0);
                    vec3 below_surface = vec3(0.0);
                    vec3 below_normal = vec3(0.0);
                    for (int axis = 0; axis < 3; axis++) {
                        if (weight[axis] < 0.02) {
                            continue;
                        }
                        vec2 uv = flat_place(place, axis) * worn_scale;
                        vec2 dx = flat_place(place_x, axis) * worn_scale;
                        vec2 dy = flat_place(place_y, axis) * worn_scale;
                        below += textureGrad(worn_albedo, uv, dx, dy).rgb * weight[axis];
                        below_surface += textureGrad(worn_orm, uv, dx, dy).rgb * weight[axis];
                        below_normal += to_world(unpack(textureGrad(worn_normal, uv, dx, dy).rgb), axis, base) * weight[axis];
                    }
                    // A thin dark line where the layer ends
                    float rim = edge * (1.0 - edge) * 4.0;
                    color = mix(color, below, edge) * (1.0 - 0.35 * rim);
                    surface = mix(surface, below_surface, edge);
                    normal = mix(normal, below_normal, edge);
                }
            }

            // Large soft stains in color and shine, so that the eye does not find the repetition.
            vec3 wide = place / 13.0;
            vec3 soil = stains(wide, weight, place_x / 13.0, place_y / 13.0);
            vec3 broad = place / 4.7;
            float patches = stains(broad + 0.37, weight, place_x / 4.7, place_y / 4.7).r;
            // The paint of a wall is only on the upper layer.
            vec3 corner = tint.rgb * COLOR.rgb;
            corner = mix(vec3(dot(corner, vec3(0.2126, 0.7152, 0.0722))), corner, stain * (1.0 - 0.7 * open));
            color *= corner * pow(soil, vec3(1.9));
            float shine = clamp(surface.g * rough * mix(0.86, 1.1, patches), 0.04, 1.0);
            float ao = surface.r;
            float shiny = 0.5 * mix(0.35, 1.0, ao);
            if (aging > 0.0 && quality > 0) {
                grow_old(base, far, color, shine, normal, ao, aging * (1.0 - surface.b * metal));
            }

            // Wet ground: first dark, then a flat film of water in the lower places.
            float level_ground = smoothstep(0.86, 0.985, base.y);
            float water = wet;
            float falls = 0.0;
            float bright = 0.0;
            if (rain.x > 0.0 && rain.z < 0.5) {
                // The edge below a roof is not a straight line, wind and splashes blur it.
                vec3 spot = place + base * 0.3;
                spot.xz += (soil.rg - 0.5) * 0.5;
                falls = under_sky(spot);
                water = mix(wet, max(wet, rain.y), falls);
                // Stone and earth soak it up and get dark, paint and metal only shine.
                float soaks = falls * smoothstep(0.1, 0.45, shine) * (1.0 - surface.b * metal);
                float runs = mix(0.45 + 0.4 * patches, 1.0, level_ground);
                // What is dark already hardly gets darker.
                bright = smoothstep(0.08, 0.4, dot(color, vec3(0.3, 0.6, 0.1)));
                color *= 1.0 - mix(0.26, 0.56, bright) * soaks * runs;
                // From 0.7 on the graphics card does not look for what is mirrored. That is only worth its time in the puddles.
                shine = mix(shine, min(shine, max(shine * 0.7, 0.72)), falls * runs);
            }
            if (water > 0.0 && level_ground > 0.0) {
                // Rain gathers in more and smaller puddles than what stands there anyway.
                float pool = mix(texture(stain_map, place.xz / 19.0 + 0.13).r, texture(stain_map, place.xz / 6.1 + 0.71).r, mix(0.38, 0.6, falls));
                float low = 1.0 - pool + (1.0 - ao) * 0.10;
                float damp = smoothstep(0.30 - water * 0.30, 0.42 - water * 0.30, low) * level_ground;
                float film = smoothstep(0.37 - water * 0.30, 0.42 - water * 0.30, low) * level_ground;
                // Puddles of rain have a clear edge, and between them it is only damp.
                float shore = 0.415 - water * 0.30 + drinks * 0.15;
                film = mix(film, smoothstep(shore, shore + 0.015, low) * level_ground, falls);
                color *= mix(1.0, mix(0.55, 0.88, falls), damp);
                // One only sees the sky in a puddle whose ground is dark.
                color *= 1.0 - mix(0.6, 0.8, bright) * falls * film;
                shine = mix(shine, shine * 0.55, damp * (1.0 - falls));
                shine = mix(shine, mix(0.07, 0.03, falls), film);
                // Water reflects half as much as stone or glass.
                shiny = mix(shiny, 0.24, film * (1.0 - falls));
                normal = mix(normal, base, film * mix(0.94, 1.0, falls));
                if (falls * film > 0.01) {
                    // Far away the rings are smaller than a pixel. There the water is only a little rougher.
                    float clear = 1.0 - smoothstep(9.0, 20.0, far);
                    shine = mix(shine, 0.16, falls * film * (1.0 - clear));
                    vec3 lean = vec3(0.0);
                    if (clear > 0.0) {
                        lean = rings(place.xz) * falls * film * clear * 0.4;
                        normal += vec3(lean.x, 0.0, lean.y);
                        color *= ring_light(lean, place, CAMERA_POSITION_WORLD);
                    }
                    shiny = mix(shiny, cloud_mirror(place - CAMERA_POSITION_WORLD, lean.xy), falls * film);
                }
                ao = mix(ao, 1.0, film);
            }

            ALBEDO = color;
            NORMAL = normalize((VIEW_MATRIX * vec4(normalize(normal), 0.0)).xyz);
            ROUGHNESS = shine;
            METALLIC = surface.b * metal;
            SPECULAR = shiny;
            AO = ao;
            // Joints stay dark in the sun, too.
            AO_LIGHT_AFFECT = 0.45;
        }
        """;

    /// <summary>For <see cref="ShaderPrograms"/>.</summary>
    public static IEnumerable<string> Programs => [Code, m_LooseCode];

    /// <summary>
    /// For something that was cut out of the map and moves. Its shape is still in the space of the map, so the pictures stay where they were
    /// on it. Only light and rain ask where it is now.
    /// </summary>
    private static readonly string m_LooseCode = ShaderPrograms.Change(Code,
        ("varying vec3 place;", """
        uniform int hit_count = 0;
        // Place and strength of explosions, and their way
        uniform vec4 hit_at[12];
        uniform vec4 hit_way[12];

        varying vec3 place;
        """),
        ("ALBEDO = color;", """
            float soot = 0.0;
            for (int i = 0; i < hit_count; i++) {
                float reach = 0.35 + 1.1 * hit_at[i].w;
                float side = smoothstep(-0.3, 0.4, -dot(base, hit_way[i].xyz));
                float cloud = 1.0 - smoothstep(0.1, 1.0, length(place - hit_at[i].xyz) / reach + (soil.r - 0.8) * 1.6 + (patches - 0.8) * 1.2);
                soot = max(soot, cloud * side * (0.3 + 0.62 * hit_at[i].w));
            }
            color = mix(color, vec3(0.014, 0.012, 0.011) + color * 0.06, soot);
            shine = mix(shine, 0.93, soot);
            surface.b *= 1.0 - soot;
            ALBEDO = color;
            """),
        ("place = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xyz;", "place = VERTEX;"),
        ("facing = normalize(mat3(MODEL_MATRIX) * NORMAL);", "facing = NORMAL;"),
        ("vec3 view = normalize(place - CAMERA_POSITION_WORLD);", """
            vec3 here = (MODEL_MATRIX * vec4(place, 1.0)).xyz;
            vec3 upright = normalize(mat3(MODEL_MATRIX) * base);
            vec3 view = normalize((here - CAMERA_POSITION_WORLD) * mat3(MODEL_MATRIX));
            """),
        ("smoothstep(0.86, 0.985, base.y)", "smoothstep(0.86, 0.985, upright.y)"),
        ("vec3 spot = place + base * 0.3;", "vec3 spot = here + upright * 0.3;"),
        ("ring_light(lean, place, CAMERA_POSITION_WORLD)", "ring_light(lean, here, CAMERA_POSITION_WORLD)"),
        ("cloud_mirror(place - CAMERA_POSITION_WORLD, lean.xy)", "cloud_mirror(here - CAMERA_POSITION_WORLD, lean.xy)"),
        ("NORMAL = normalize((VIEW_MATRIX * vec4(normalize(normal), 0.0)).xyz);", "NORMAL = normalize((VIEW_MATRIX * MODEL_MATRIX * vec4(normalize(normal), 0.0)).xyz);"));

    /// <summary>The same surface on something that moves.</summary>
    public static ShaderMaterial Loosen(ShaderMaterial material)
    {
        ShaderMaterial copy = Copy(material);
        copy.Shader = m_Loose ??= ShaderPrograms.Get(m_LooseCode);
        return copy;
    }

    private static Shader? m_Loose;

    public static bool IsLoose(ShaderMaterial material) => m_Loose is not null && material.Shader == m_Loose;

    /// <summary>Where explosions have hit something that moves, as seen from its place at home.</summary>
    public static void Blacken(ShaderMaterial material, MapThing thing, IReadOnlyList<DecorHit> hits)
    {
        var places = new Vector4[ThingPiece.MaxHits];
        var ways = new Vector4[ThingPiece.MaxHits];
        for (int i = 0; i < Mathf.Min(hits.Count, places.Length); i++)
        {
            Vector3 at = WorldView.ToGodot(hits[i].At + thing.Pivot), way = WorldView.ToGodot(hits[i].Way);
            places[i] = new Vector4(at.X, at.Y, at.Z, hits[i].Strength);
            ways[i] = new Vector4(way.X, way.Y, way.Z, 0);
        }

        material.SetShaderParameter("hit_at", places);
        material.SetShaderParameter("hit_way", ways);
        material.SetShaderParameter("hit_count", Mathf.Min(hits.Count, places.Length));
    }

    public static ShaderMaterial Copy(ShaderMaterial material)
    {
        var copy = (ShaderMaterial)material.Duplicate();
        m_All.Add(new System.WeakReference<ShaderMaterial>(copy));
        return copy;
    }

    public static bool Is(ShaderMaterial material) => m_Shader is not null && material.Shader == m_Shader;

    private static readonly List<System.WeakReference<ShaderMaterial>> m_All = [];
    private static Shader? m_Shader;
    private static ImageTexture? m_Grain;
    private static int m_Quality = 1;

    public static bool IsPossible => RenderingServer.GetCurrentRenderingMethod() != "gl_compatibility";

    /// <param name="like">The simple material, all pictures and numbers come from it.</param>
    /// <param name="height">Heights as grey picture, or null for a flat surface.</param>
    /// <param name="worn">What shows through in some places, or null.</param>
    /// <param name="info">Depth of the picture and whether it may be scattered.</param>
    public static ShaderMaterial Create(StandardMaterial3D like, Texture2D stains, Texture2D? height, MaterialInfo info, float wet, StandardMaterial3D? worn = null)
    {
        m_Shader ??= ShaderPrograms.Get(Code);
        var material = new ShaderMaterial { ResourceName = like.ResourceName, Shader = m_Shader };
        material.SetShaderParameter("tint", like.AlbedoColor);
        foreach ((string name, Texture2D? picture) in new[] { ("albedo_map", like.AlbedoTexture), ("normal_map", like.NormalTexture), ("orm_map", like.AOTexture), ("height_map", height) })
        {
            if (picture is not null)
            {
                material.SetShaderParameter(name, picture);
            }
        }

        material.SetShaderParameter("grain_map", m_Grain ??= CreateGrain());
        material.SetShaderParameter("stain_map", stains);
        material.SetShaderParameter("scale", like.Uv1Scale.X);
        material.SetShaderParameter("rough", like.Roughness);
        material.SetShaderParameter("metal", like.Metallic);
        material.SetShaderParameter("depth", height is null ? 0 : info.Depth);
        material.SetShaderParameter("joints", height is null ? 0 : Mathf.Clamp(info.Joints, 0, 1));
        material.SetShaderParameter("scatter", info.Scatter);
        material.SetShaderParameter("stain", info.Stain);
        material.SetShaderParameter("grain", 0.2f * Mathf.Clamp(info.Grain, 0, 1));
        if (worn is not null)
        {
            material.SetShaderParameter("worn_share", Mathf.Clamp(info.WornShare, 0, 1));
            material.SetShaderParameter("worn_albedo", worn.AlbedoTexture);
            material.SetShaderParameter("worn_normal", worn.NormalTexture);
            material.SetShaderParameter("worn_orm", worn.AOTexture);
            material.SetShaderParameter("worn_scale", worn.Uv1Scale.X);
        }

        material.SetShaderParameter("wet", wet);
        material.SetShaderParameter("drinks", info.Kind == SurfaceKind.Grass ? 1 : 0);
        material.SetShaderParameter("quality", m_Quality);
        material.SetMeta(m_Ages, AgingOf(info));
        material.SetShaderParameter("aging", m_IsAging ? AgingOf(info) : 0);
        m_All.RemoveAll(entry => !entry.TryGetTarget(out ShaderMaterial? old) || !GodotObject.IsInstanceValid(old));
        m_All.Add(new System.WeakReference<ShaderMaterial>(material));
        return material;
    }

    private static readonly StringName m_Ages = "ages";
    private static bool m_IsAging = true;

    /// <summary>How much years outside show on it. Grass and sand are earth anyway, and paint and plastic can be wiped.</summary>
    private static float AgingOf(MaterialInfo info) => info.Kind switch { SurfaceKind.Concrete => 1, SurfaceKind.Tiles => 0.5f, SurfaceKind.Wood or SurfaceKind.Metal => 0.45f, _ => 0 };

    /// <summary>Dirt, moss and runs of rain on everything that stands outside.</summary>
    public static void SetAging(bool isOn)
    {
        m_IsAging = isOn;
        foreach (System.WeakReference<ShaderMaterial> entry in m_All)
        {
            if (entry.TryGetTarget(out ShaderMaterial? material) && GodotObject.IsInstanceValid(material) && material.HasMeta(m_Ages))
            {
                material.SetShaderParameter("aging", isOn ? material.GetMeta(m_Ages).AsSingle() : 0);
            }
        }
    }

    public static void PrepareGrain() => m_Grain ??= CreateGrain();

    public static void SetQuality(int quality)
    {
        m_Quality = quality;
        foreach (System.WeakReference<ShaderMaterial> entry in m_All)
        {
            if (entry.TryGetTarget(out ShaderMaterial? material) && GodotObject.IsInstanceValid(material))
            {
                material.SetShaderParameter("quality", quality);
            }
        }
    }

    /// <summary>Normals of a fine rough surface, without a visible edge where it repeats.</summary>
    private static ImageTexture CreateGrain()
    {
        const int size = 256;
        var heights = new float[size * size];
        for (int cells = 32; cells <= 128; cells *= 2)
        {
            for (int i = 0; i < heights.Length; i++)
            {
                heights[i] += ModAssets.SoftNoise(i % size / (float)size * cells, i / size / (float)size * cells, cells) * 8 / cells;
            }
        }

        var image = Image.CreateEmpty(size, size, true, Image.Format.Rgb8);
        float At(int x, int y) => heights[(((y + size) % size) * size) + ((x + size) % size)];
        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                Vector3 normal = new Vector3((At(x - 1, y) - At(x + 1, y)) * 5, (At(x, y + 1) - At(x, y - 1)) * 5, 1).Normalized();
                image.SetPixel(x, y, new Color((normal.X * 0.5f) + 0.5f, (normal.Y * 0.5f) + 0.5f, (normal.Z * 0.5f) + 0.5f));
            }
        }

        image.GenerateMipmaps(renormalize: true);
        return ImageTexture.CreateFromImage(image);
    }
}
