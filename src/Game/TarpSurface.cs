using System;
using Godot;

namespace SubnetZero.Game;

/// <summary>
/// The tarpaulins on the fences of a building site (tools/assets/site_fence.py). They are tied to the frame all around and bulge between the
/// ties. The wire is right behind them, so they only move to the front.
/// </summary>
public static class TarpSurface
{
    private const string Prefix = "fence_tarp";

    private const string Code = """
        shader_type spatial;
        render_mode blend_mix, depth_draw_opaque, cull_disabled, diffuse_burley, specular_schlick_ggx;

        """ + Wind.Code + """

        uniform sampler2D albedo_map : source_color, filter_linear_mipmap_anisotropic, repeat_enable, hint_default_white;
        uniform sampler2D normal_map : hint_normal, filter_linear_mipmap_anisotropic, repeat_enable;
        uniform sampler2D orm_map : filter_linear_mipmap_anisotropic, repeat_enable, hint_default_white;

        float bulge(vec2 p, float seed) {
            return 0.5 + 0.28 * sin(TIME * 1.7 + p.x * 1.9 + seed) + 0.22 * sin(TIME * 3.9 - p.x * 3.1 + p.y * 2.3 + seed * 1.7);
        }

        void vertex() {
            vec3 place = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xyz;
            vec2 share = clamp(vec2((1.68 - abs(VERTEX.x)) / 0.9, min(VERTEX.y - 0.1, 1.95 - VERTEX.y) / 0.7), 0.0, 1.0);
            share = share * (2.0 - share);
            float loose = share.x * share.y;
            float seed = dot(MODEL_MATRIX[3].xz, vec2(1.7, 2.9));
            float gust = 0.55 + 0.45 * sin(TIME * 0.6 - dot(place.xz, vec2(0.11, 0.07)));
            float most = 0.075 * wind.z * gust * loose;
            float push = to_model(blast_wind(place), MODEL_MATRIX).z;
            float here = bulge(VERTEX.xy, seed);
            vec2 slope = vec2(bulge(VERTEX.xy + vec2(0.1, 0.0), seed) - here, bulge(VERTEX.xy + vec2(0.0, 0.1), seed) - here) * 10.0 * most;
            // Pressed against the wire from the front, blown up from behind
            VERTEX.z = max(VERTEX.z + here * most + push * 0.3 * loose, min(VERTEX.z, 0.014));
            NORMAL = normalize(NORMAL - vec3(slope, 0.0) * sign(NORMAL.z));
        }

        void fragment() {
            ALBEDO = texture(albedo_map, UV).rgb;
            NORMAL_MAP = texture(normal_map, UV).rgb;
            vec3 orm = texture(orm_map, UV).rgb;
            ROUGHNESS = orm.g;
            METALLIC = orm.b;
            BACKLIGHT = ALBEDO * 0.3;
        }
        """;

    /// <summary>For <see cref="ShaderPrograms"/>.</summary>
    public static System.Collections.Generic.IEnumerable<string> Programs => [Code];

    private static readonly System.Threading.Lock m_Lock = new();
    private static readonly ThreadShared m_Held = new();
    private static Shader? m_Shader;

    public static bool Knows(string name) => name.StartsWith(Prefix, StringComparison.Ordinal);

    public static ShaderMaterial Create(StandardMaterial3D original)
    {
        lock (m_Lock)
        {
            m_Shader ??= m_Held.Hold(ShaderPrograms.Get(Code));
        }

        var material = new ShaderMaterial { ResourceName = original.ResourceName, Shader = m_Shader };
        foreach ((string name, Texture2D? picture) in new[] { ("albedo_map", original.AlbedoTexture), ("normal_map", original.NormalTexture), ("orm_map", original.RoughnessTexture) })
        {
            if (picture is not null)
            {
                material.SetShaderParameter(name, picture);
            }
        }

        return material;
    }
}
