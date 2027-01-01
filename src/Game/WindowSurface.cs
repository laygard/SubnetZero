using Godot;

namespace SubnetZero.Game;

/// <summary>
/// Glass that nobody can break, and whole windows as pictures on the houses around a map (see window_sheet.py in tools/assets).
/// A picture has its frame, curtains and the shade of the reveal, only its panes reflect. Glass without a picture uses the corner
/// at the top left of the sheet, so models without texture coordinates need no change.
/// </summary>
public static class WindowSurface
{
    /// <summary>What the glass in a map model is called.</summary>
    public const string Name = "window";

    private const string Code = """
        shader_type spatial;
        render_mode blend_mix, depth_draw_opaque, cull_back, diffuse_burley, specular_schlick_ggx;

        uniform sampler2D albedo_map : source_color, filter_linear_mipmap_anisotropic, repeat_disable, hint_default_white;
        uniform sampler2D normal_map : hint_normal, filter_linear_mipmap_anisotropic, repeat_disable;
        uniform sampler2D orm_map : filter_linear_mipmap_anisotropic, repeat_disable, hint_default_white;
        uniform sampler2D stain_map : filter_linear_mipmap, repeat_enable, hint_default_white;
        // Share of the windows with a light behind them
        uniform float lit = 0.0;

        varying vec3 place;

        void vertex() {
            place = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xyz;
        }

        void fragment() {
            vec3 orm = texture(orm_map, UV).rgb;
            vec2 relief = texture(normal_map, UV).xy * 2.0 - 1.0;
            vec3 base = normalize(NORMAL);
            // The model carries no directions for the relief, so they come from the neighbouring pixels.
            vec3 side_x = cross(dFdy(VERTEX), base);
            vec3 side_y = cross(base, dFdx(VERTEX));
            vec3 along = side_x * dFdx(UV).x + side_y * dFdy(UV).x;
            vec3 below = side_x * dFdx(UV).y + side_y * dFdy(UV).y;
            float longest = max(dot(along, along), dot(below, below));
            float size = longest > 0.0 ? inversesqrt(longest) : 0.0;
            // y goes up in the picture, the texture coordinate goes down
            NORMAL = normalize(base * sqrt(max(0.05, 1.0 - dot(relief, relief))) + (along * relief.x - below * relief.y) * size);
            // No pane hangs exactly like the one beside it, and rain leaves dust on all of them.
            vec3 stain = texture(stain_map, vec2(place.x + place.z, place.y) * vec2(0.23, 0.17)).rgb;
            float glass = smoothstep(0.05, 0.3, orm.b);
            NORMAL = normalize(NORMAL + (stain.rgb - 0.5) * 0.03 * glass);
            ALBEDO = texture(albedo_map, UV).rgb * COLOR.rgb + vec3(0.016, 0.015, 0.013) * stain.g * glass;
            ROUGHNESS = clamp(orm.g + (stain.r - 0.5) * 0.12 * glass, 0.04, 1.0);
            METALLIC = orm.b;
            // The opacity of the corners says which windows are the first to be lit, see picture() in map_kit.py. Shutters have none.
            float number = (COLOR.a - 0.1) / 0.3;
            if (COLOR.a > 0.05 && number < lit) {
                float behind = smoothstep(0.03, 0.1, orm.b);
                METALLIC *= 1.0 - behind;
                EMISSION = (texture(albedo_map, UV).rgb * 0.7 + 0.3) * vec3(0.86, 0.5 + 0.12 * fract(number * 37.0), 0.24 + 0.16 * fract(number * 53.0)) * behind * 0.45;
            }
        }
        """;

    /// <summary>For <see cref="ShaderPrograms"/>.</summary>
    public static System.Collections.Generic.IEnumerable<string> Programs => [Code];

    private static Shader? m_Shader;
    private static ShaderMaterial? m_Shown;
    private static float m_Lit;

    /// <summary>How many of the windows around the map have a light behind them, 0 to 1. Nobody can tell by day.</summary>
    public static void SetLit(float share)
    {
        m_Lit = share;
        m_Shown?.SetShaderParameter("lit", share);
    }

    public static ShaderMaterial Create(Texture2D? albedo, Texture2D? normal, Texture2D? orm, Texture2D stains)
    {
        var material = new ShaderMaterial { ResourceName = Name, Shader = m_Shader ??= ShaderPrograms.Get(Code) };
        foreach ((string name, Texture2D? picture) in new[] { ("albedo_map", albedo), ("normal_map", normal), ("orm_map", orm), ("stain_map", stains) })
        {
            if (picture is not null)
            {
                material.SetShaderParameter(name, picture);
            }
        }

        material.SetShaderParameter("lit", m_Lit);
        return m_Shown = material;
    }
}
