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

        float random(vec2 p) {
            p = fract(p * vec2(123.34, 345.45));
            p += dot(p, p + 34.345);
            return fract(p.x * p.y);
        }

        float noise(vec2 p) {
            vec2 cell = floor(p);
            vec2 part = fract(p);
            part = part * part * (3.0 - 2.0 * part);
            float low = mix(random(cell), random(cell + vec2(1.0, 0.0)), part.x);
            float high = mix(random(cell + vec2(0.0, 1.0)), random(cell + vec2(1.0, 1.0)), part.x);
            return mix(low, high, part.y);
        }

        float layers(vec2 p) {
            float sum = 0.0;
            float strength = 0.5;
            for (int i = 0; i < 6; i++) {
                sum += strength * noise(p);
                p = p * 2.03 + vec2(17.1, 9.2);
                strength *= 0.5;
            }
            return sum;
        }

        void sky() {
            float up = max(EYEDIR.y, 0.0);
            vec3 color = mix(horizon, zenith, pow(up, 0.5));
            vec3 to_sun = LIGHT0_ENABLED ? normalize(LIGHT0_DIRECTION) : vec3(0.0, 1.0, 0.0);
            vec3 sun_color = LIGHT0_ENABLED ? LIGHT0_COLOR : vec3(0.0);
            float near_sun = max(dot(EYEDIR, to_sun), 0.0);
            color += sun_color * (pow(near_sun, 10.0) * 0.16 + pow(near_sun, 180.0) * 0.35);

            float clouds = 0.0;
            if (EYEDIR.y > 0.01) {
                vec2 place = EYEDIR.xz / (EYEDIR.y + 0.16) * 1.15 + vec2(3.7, 1.3);
                float thickness = layers(place);
                clouds = smoothstep(0.7 - cover * 0.54, 0.99 - cover * 0.54, thickness) * smoothstep(0.01, 0.2, EYEDIR.y);
                // Thinner towards the sun means brighter.
                float towards_sun = layers(place + to_sun.xz * 0.16);
                float bright = clamp(0.62 + (thickness - towards_sun) * 2.2, 0.35, 1.0);
                vec3 cloud = mix(vec3(0.5, 0.54, 0.6), vec3(1.0, 0.98, 0.94), bright) + sun_color * pow(near_sun, 24.0) * 0.25;
                color = mix(color, cloud, clouds * 0.9);
            }

            color += sun_color * smoothstep(0.99985, 0.99995, near_sun) * 12.0 * (1.0 - clouds);
            color = mix(color, mix(horizon * 0.75, ground, 0.6), 1.0 - smoothstep(-0.12, 0.0, EYEDIR.y));
            COLOR = color * energy;
        }
        """;

    /// <param name="clouds">0 is a clear sky, 1 a closed one.</param>
    public static Sky Create(Color zenith, Color horizon, float clouds)
    {
        var material = new ShaderMaterial { Shader = new Shader { Code = Code } };
        material.SetShaderParameter("zenith", zenith);
        material.SetShaderParameter("horizon", horizon);
        material.SetShaderParameter("cover", clouds);
        return new Sky { SkyMaterial = material, RadianceSize = Sky.RadianceSizeEnum.Size256, ProcessMode = Sky.ProcessModeEnum.Quality };
    }
}
