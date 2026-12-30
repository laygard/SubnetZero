using Godot;

namespace SubnetZero.Game;

/// <summary>Sky with clouds, calculated once. It does not move, because every change would mean new reflections for the whole map.</summary>
public static class CloudySky
{
    private const string Code = """
        shader_type sky;

        uniform vec3 zenith : source_color = vec3(0.17, 0.33, 0.6);
        uniform vec3 horizon : source_color = vec3(0.71, 0.77, 0.83);
        uniform vec3 ground : source_color = vec3(0.36, 0.34, 0.31);
        uniform float cover = 0.5;
        uniform float energy = 1.0;
        uniform float night = 0.0;
        uniform float stars = 0.0;

        // With whole numbers on purpose. The usual one with fract() multiplies rounding errors by thousands, and a graphics
        // card may round differently for each corner of a cell. Clouds then break off at straight lines.
        float random(ivec2 cell, uint kind) {
            uint value = uint(cell.x) * 1597334677u ^ uint(cell.y) * 3812015801u ^ kind * 2654435769u;
            value = (value ^ (value >> 16u)) * 2246822519u;
            value = (value ^ (value >> 13u)) * 3266489917u;
            value ^= value >> 16u;
            return float(value >> 8u) / 16777216.0;
        }

        float noise(vec2 p) {
            vec2 low_corner = floor(p);
            ivec2 cell = ivec2(low_corner);
            vec2 part = p - low_corner;
            part = part * part * part * (part * (part * 6.0 - 15.0) + 10.0);
            float low = mix(random(cell, 0u), random(cell + ivec2(1, 0), 0u), part.x);
            float high = mix(random(cell + ivec2(0, 1), 0u), random(cell + ivec2(1, 1), 0u), part.x);
            return mix(low, high, part.y);
        }

        float layers(vec2 p) {
            float sum = 0.0;
            float strength = 0.5;
            for (int i = 0; i < 6; i++) {
                sum += strength * noise(p);
                // Each layer is turned a little, otherwise the edges of all cells lie on the same lines.
                p = vec2(p.x * 1.624 - p.y * 1.218, p.x * 1.218 + p.y * 1.624) + vec2(17.1, 9.2);
                strength *= 0.5;
            }
            return sum;
        }

        // One star at a random place in some of the fields. Rows of equal height with as many fields as fit into them.
        float star(vec3 way) {
            float rows = 90.0;
            float row = floor(asin(clamp(way.y, 0.0, 1.0)) * rows);
            float middle = (row + 0.5) / rows;
            float columns = floor(6.28318 * rows * cos(middle)) + 1.0;
            float turn = (atan(way.x, way.z) / 6.28318 + 0.5) * columns;
            ivec2 cell = ivec2(int(floor(turn)), int(row));
            float chance = random(cell, 1u);
            vec2 place = 0.25 + 0.5 * vec2(random(cell, 2u), random(cell, 3u));
            float away = length(vec2(fract(turn), fract(asin(clamp(way.y, 0.0, 1.0)) * rows)) - place);
            float size = 0.08 + 0.1 * random(cell, 4u);
            return step(0.86, chance) * smoothstep(size, 0.0, away) * (0.25 + 0.75 * pow(random(cell, 5u), 3.0));
        }

        void sky() {
            float up = max(EYEDIR.y, 0.0);
            vec3 color = mix(horizon, zenith, pow(up, 0.5));
            vec3 to_sun = LIGHT0_ENABLED ? normalize(LIGHT0_DIRECTION) : vec3(0.0, 1.0, 0.0);
            vec3 sun_color = LIGHT0_ENABLED ? LIGHT0_COLOR : vec3(0.0);
            float day = 1.0 - night;
            float near_sun = max(dot(EYEDIR, to_sun), 0.0);
            color += sun_color * (pow(near_sun, 10.0) * 0.16 + pow(near_sun, 180.0) * 0.35) * mix(0.12, 1.0, day);

            float clouds = 0.0;
            if (EYEDIR.y > 0.01) {
                vec2 place = EYEDIR.xz / (EYEDIR.y + 0.16) * 1.15 + vec2(3.7, 1.3);
                float thickness = layers(place);
                clouds = smoothstep(0.7 - cover * 0.54, 0.99 - cover * 0.54, thickness) * smoothstep(0.01, 0.2, EYEDIR.y);
                // Thinner towards the sun means brighter.
                float towards_sun = layers(place + to_sun.xz * 0.16);
                float bright = clamp(0.62 + (thickness - towards_sun) * 2.2, 0.35, 1.0);
                vec3 cloud = mix(vec3(0.5, 0.54, 0.6), vec3(1.0, 0.98, 0.94), bright) + sun_color * pow(near_sun, 24.0) * 0.25;
                color = mix(color, cloud * mix(0.05, 1.0, day), clouds * 0.9);
            }

            color += sun_color * smoothstep(0.99985, 0.99995, near_sun) * 12.0 * (1.0 - clouds) * day;
            // Not in the picture for reflections, there they would only flicker.
            if (night > 0.0 && !AT_CUBEMAP_PASS) {
                float moon = smoothstep(0.99955, 0.99962, near_sun) * step(0.001, stars);
                float spots = layers((EYEDIR.xy - to_sun.xy) * 70.0 + vec2(5.2, 8.4));
                color += vec3(0.8, 0.88, 1.0) * star(EYEDIR) * stars * smoothstep(0.02, 0.25, EYEDIR.y) * (1.0 - clouds) * (1.0 - moon);
                color = mix(color, sun_color * mix(1.5, 0.7, smoothstep(0.42, 0.6, spots)), moon * (1.0 - clouds * 0.8));
            }

            color = mix(color, mix(horizon * 0.75, ground * mix(0.05, 1.0, day), 0.6), 1.0 - smoothstep(-0.12, 0.0, EYEDIR.y));
            COLOR = color * energy;
        }
        """;

    /// <param name="clouds">0 is a clear sky, 1 a closed one.</param>
    /// <param name="night">With a moon instead of the sun.</param>
    /// <param name="stars">0 for none and no moon either, 1 for a clear night.</param>
    public static Sky Create(Color zenith, Color horizon, float clouds, bool night = false, float stars = 0)
    {
        var material = new ShaderMaterial { Shader = new Shader { Code = Code } };
        material.SetShaderParameter("zenith", zenith);
        material.SetShaderParameter("horizon", horizon);
        material.SetShaderParameter("cover", clouds);
        material.SetShaderParameter("night", night ? 1f : 0f);
        material.SetShaderParameter("stars", stars);
        return new Sky { SkyMaterial = material, RadianceSize = Sky.RadianceSizeEnum.Size256, ProcessMode = Sky.ProcessModeEnum.Quality };
    }
}
