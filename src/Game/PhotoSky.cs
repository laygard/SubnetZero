using Godot;

namespace SubnetZero.Game;

/// <summary>
/// Photographed sky for the day. The picture shows the sky from the top down to just below the horizon, with the sun in the middle of
/// its width, so that shadows fall away from the sun that everybody sees. Bright values are pressed together, see tools/assets/photo_sky.py.
/// </summary>
public static class PhotoSky
{
    private const string Code = """
        shader_type sky;

        uniform sampler2D photo : source_color, filter_linear, repeat_enable;
        uniform vec3 haze : source_color = vec3(0.7);
        uniform float turn = 0.0;
        // Height of the picture compared to a whole one with 180 degrees
        uniform float part = 0.515625;

        // How bright it shines on the map. What is seen of it above the roofs stays as it is.
        uniform float light = 1.0;

        void sky() {
            float up = asin(clamp(EYEDIR.y, -1.0, 1.0)) / PI;
            float around = atan(EYEDIR.x, -EYEDIR.z) / TAU + turn;
            // The rows at the edge would mix with the other end of the picture.
            float down = clamp((0.5 - up) / part, 0.001, 0.999);
            vec3 color = textureLod(photo, vec2(around, down), 0.0).rgb;
            color = color / max(1.0 - color, vec3(0.04));
            float horizon = 1.0 - smoothstep(0.0, 0.09, EYEDIR.y);
            color = mix(color, haze * 0.8, horizon * 0.55);
            color = mix(color, haze * 0.32, 1.0 - smoothstep(-0.12, 0.0, EYEDIR.y));
            COLOR = AT_CUBEMAP_PASS ? color * light : color;
        }
        """;

    /// <param name="light">See <see cref="Core.MapLight.SkyLight"/>.</param>
    /// <param name="sunYaw">Direction in which the light shines, in degrees like <see cref="Core.MapLight.SunYaw"/>.</param>
    public static Sky Create(Texture2D photo, float sunYaw, Color haze, float light)
    {
        var material = new ShaderMaterial { Shader = new Shader { Code = Code } };
        material.SetShaderParameter("photo", photo);
        material.SetShaderParameter("haze", haze);
        material.SetShaderParameter("light", light);
        // With a yaw of 0 the light shines to -Z, so the sun stands at +Z, which is the middle of the picture without any turn.
        material.SetShaderParameter("turn", sunYaw / 360);
        return new Sky { SkyMaterial = material, RadianceSize = Sky.RadianceSizeEnum.Size256, ProcessMode = Sky.ProcessModeEnum.Quality };
    }
}
