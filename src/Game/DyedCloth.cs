using Godot;
using SubnetZero.ModApi;

namespace SubnetZero.Game;

/// <summary>
/// Gives cloth another color but keeps seams, folds and pattern of its picture. The picture is compared with its own surroundings,
/// so dark cloth can become white as well.
/// </summary>
internal static class DyedCloth
{
    private const string Code = """
        shader_type spatial;
        uniform sampler2D albedo_picture : source_color, filter_linear_mipmap_anisotropic, repeat_enable;
        uniform sampler2D orm_picture : hint_default_white, filter_linear_mipmap_anisotropic, repeat_enable;
        uniform sampler2D normal_picture : hint_normal, filter_linear_mipmap_anisotropic, repeat_enable;
        uniform vec3 tint : source_color;
        uniform float pattern;
        uniform float rough;
        uniform float metal;
        const vec3 WEIGHTS = vec3(0.2126, 0.7152, 0.0722);

        void fragment() {
            float here = dot(texture(albedo_picture, UV).rgb, WEIGHTS);
            float around = dot(textureLod(albedo_picture, UV, 6.0).rgb, WEIGHTS);
            float share = clamp((here + 0.004) / (around + 0.004), 0.2, 1.8);
            ALBEDO = clamp(tint * mix(1.0, share, pattern), 0.0, 1.0);
            AO = texture(orm_picture, UV).r;
            ROUGHNESS = rough;
            METALLIC = metal;
            NORMAL_MAP = texture(normal_picture, UV).rgb;
        }
        """;

    /// <summary>For <see cref="ShaderPrograms"/>.</summary>
    public static System.Collections.Generic.IEnumerable<string> Programs => [Code];

    private static Shader? m_Shader;

    public static bool Is(ShaderMaterial material) => m_Shader is not null && material.Shader == m_Shader;

    public static ShaderMaterial Create(StandardMaterial3D original, MaterialInfo info)
    {
        var material = new ShaderMaterial { ResourceName = original.ResourceName, Shader = m_Shader ??= ShaderPrograms.Get(Code) };
        material.SetShaderParameter("albedo_picture", original.AlbedoTexture!);
        if (original.AOTexture is Texture2D shade)
        {
            material.SetShaderParameter("orm_picture", shade);
        }

        if (original.NormalTexture is Texture2D normal)
        {
            material.SetShaderParameter("normal_picture", normal);
        }

        material.SetShaderParameter("tint", Color.FromString(info.Color ?? "#ffffff", Colors.Gray));
        material.SetShaderParameter("pattern", Mathf.Clamp(info.Pattern, 0, 1));
        material.SetShaderParameter("rough", info.Roughness);
        material.SetShaderParameter("metal", info.Metallic);
        return material;
    }
}
