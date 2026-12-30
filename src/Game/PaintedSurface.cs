using Godot;

namespace SubnetZero.Game;

/// <summary>Painted parts of a map model such as broken plaster, with relief. The model carries no directions for it, so they come from the neighbouring pixels.</summary>
public static class PaintedSurface
{
    private const string Code = """
        shader_type spatial;
        render_mode blend_mix, depth_draw_opaque, cull_back, diffuse_burley, specular_schlick_ggx;

        uniform sampler2D albedo_map : source_color, filter_linear_mipmap_anisotropic, repeat_disable;
        uniform sampler2D normal_map : hint_normal, filter_linear_mipmap_anisotropic, repeat_disable;
        uniform sampler2D orm_map : filter_linear_mipmap_anisotropic, repeat_disable, hint_default_white;

        void fragment() {
            vec4 paint = texture(albedo_map, UV);
            vec3 orm = texture(orm_map, UV).rgb;
            vec2 slope = texture(normal_map, UV).xy * 2.0 - 1.0;
            vec3 base = normalize(NORMAL);
            vec3 along_x = dFdx(VERTEX);
            vec3 along_y = dFdy(VERTEX);
            vec2 uv_x = dFdx(UV);
            vec2 uv_y = dFdy(UV);
            vec3 side_x = cross(along_y, base);
            vec3 side_y = cross(base, along_x);
            vec3 right = side_x * uv_x.x + side_y * uv_y.x;
            vec3 down = side_x * uv_x.y + side_y * uv_y.y;
            float longest = max(dot(right, right), dot(down, down));
            // Far away or seen from the side the pixels say nothing any more.
            float scale = longest > 0.0 ? inversesqrt(longest) : 0.0;
            // y goes up in the picture, the texture coordinate goes down
            NORMAL = normalize(base * sqrt(max(0.05, 1.0 - dot(slope, slope))) + (right * slope.x - down * slope.y) * scale);
            // What has a color of its own, such as bricks, keeps it, and the map only makes it brighter or darker.
            float most = max(paint.r, max(paint.g, paint.b));
            float own = smoothstep(0.25, 0.5, (most - min(paint.r, min(paint.g, paint.b))) / max(most, 0.001));
            ALBEDO = paint.rgb * mix(COLOR.rgb, vec3(dot(COLOR.rgb, vec3(0.2126, 0.7152, 0.0722))), own);
            ALPHA = paint.a * COLOR.a;
            ROUGHNESS = orm.g;
            METALLIC = orm.b;
            AO = orm.r;
            AO_LIGHT_AFFECT = 0.3;
        }
        """;

    private static Shader? m_Shader;

    public static ShaderMaterial Create(Texture2D? albedo, Texture2D? normal, Texture2D? orm)
    {
        var material = new ShaderMaterial { Shader = m_Shader ??= new Shader { Code = Code } };
        foreach ((string name, Texture2D? picture) in new[] { ("albedo_map", albedo), ("normal_map", normal), ("orm_map", orm) })
        {
            if (picture is not null)
            {
                material.SetShaderParameter(name, picture);
            }
        }

        return material;
    }
}
