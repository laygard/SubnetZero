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
        // 0 to 1, see GraphicsParts.Mood
        uniform float mood = 0.0;

        // Like the film stock of a movie: the shade leans to blue, the light to gold, greens are less loud, and the brightest
        // places roll off softly. The shade stays within a few percent as bright as it was, so nobody hides better in it.
        vec3 graded(vec3 color) {
            float light = dot(color, vec3(0.2126, 0.7152, 0.0722));
            float shade = 1.0 - smoothstep(0.0, 0.42, light);
            float shine = smoothstep(0.35, 0.95, light);
            vec3 toned = color * mix(vec3(1.0), vec3(0.93, 1.0, 1.12), shade) * mix(vec3(1.0), vec3(1.06, 1.0, 0.88), shine);
            // Green and pure red are what looks most like a game.
            float green = clamp(toned.g - max(toned.r, toned.b), 0.0, 1.0);
            toned = mix(toned, vec3(dot(toned, vec3(0.3, 0.59, 0.11))) * vec3(1.06, 1.0, 0.86), green * 1.3);
            float now = dot(toned, vec3(0.2126, 0.7152, 0.0722));
            toned *= light / max(now, 0.001);
            // A gentle curve around the middle
            vec3 curved = toned * toned * (3.0 - 2.0 * toned);
            return mix(toned, max(curved, toned * 0.9), 0.38);
        }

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
            color = mix(color, graded(clamp(color, 0.0, 1.0)), mood);
            vec2 away = (SCREEN_UV - 0.5) * 2.0;
            color *= 1.0 - corners * smoothstep(0.7, 2.0, dot(away, away));
            COLOR = vec4(color, 1.0);
        }
        """;

    private readonly ShaderMaterial m_Material = new() { Shader = ShaderPrograms.Get(Code) };

    /// <summary>Colors like in a film.</summary>
    public bool HasMood
    {
        set => m_Material.SetShaderParameter("mood", value ? 1f : 0f);
    }

    public FilmLook()
    {
        Layer = -1;
        var area = new ColorRect { MouseFilter = Control.MouseFilterEnum.Ignore, Material = m_Material };
        area.SetAnchorsPreset(Control.LayoutPreset.FullRect);
        AddChild(area);
    }
}
