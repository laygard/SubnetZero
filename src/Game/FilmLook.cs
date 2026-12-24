using Godot;

namespace SubnetZero.Game;

/// <summary>
/// Last step for the picture of the world, below the display: a little sharper, slightly darker corners.
/// It never makes anything harder to see, the middle of the picture stays as bright as before.
/// </summary>
public sealed partial class FilmLook : CanvasLayer
{
    private const string Code = """
        shader_type canvas_item;
        render_mode unshaded, blend_disabled;

        uniform sampler2D screen : hint_screen_texture, filter_linear, repeat_disable;
        uniform float sharp = 0.35;
        uniform float corners = 0.16;

        void fragment() {
            vec2 step_size = SCREEN_PIXEL_SIZE;
            vec3 middle = textureLod(screen, SCREEN_UV, 0.0).rgb;
            vec3 a = textureLod(screen, SCREEN_UV + vec2(step_size.x, 0.0), 0.0).rgb;
            vec3 b = textureLod(screen, SCREEN_UV - vec2(step_size.x, 0.0), 0.0).rgb;
            vec3 c = textureLod(screen, SCREEN_UV + vec2(0.0, step_size.y), 0.0).rgb;
            vec3 d = textureLod(screen, SCREEN_UV - vec2(0.0, step_size.y), 0.0).rgb;
            vec3 least = min(middle, min(min(a, b), min(c, d)));
            vec3 most = max(middle, max(max(a, b), max(c, d)));
            // Never brighter or darker than the neighbours, so there are no bright lines along edges.
            vec3 color = clamp(middle + (middle - (a + b + c + d) * 0.25) * sharp, least, most);
            vec2 away = (SCREEN_UV - 0.5) * 2.0;
            color *= 1.0 - corners * smoothstep(0.7, 2.0, dot(away, away));
            COLOR = vec4(color, 1.0);
        }
        """;

    public FilmLook()
    {
        Layer = -1;
        var area = new ColorRect { MouseFilter = Control.MouseFilterEnum.Ignore, Material = new ShaderMaterial { Shader = new Shader { Code = Code } } };
        area.SetAnchorsPreset(Control.LayoutPreset.FullRect);
        AddChild(area);
    }
}
