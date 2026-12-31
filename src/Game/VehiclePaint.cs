using Godot;

namespace SubnetZero.Game;

/// <summary>
/// Paints a vehicle in another color without another model or picture. Every point of the picture is a mixture of paint and dirt or
/// rust. The share of the paint gets the new color, everything else stays.
/// </summary>
internal static class VehiclePaint
{
    private const string Code = """
        shader_type spatial;
        uniform sampler2D albedo_picture : source_color, filter_linear_mipmap_anisotropic, repeat_enable;
        uniform sampler2D orm_picture : filter_linear_mipmap_anisotropic, repeat_enable;
        uniform sampler2D normal_picture : hint_normal, filter_linear_mipmap_anisotropic, repeat_enable;
        uniform vec3 before;
        uniform vec3 after;
        const vec3 DIRT = vec3(0.115, 0.090, 0.062);

        void fragment() {
            vec3 color = texture(albedo_picture, UV).rgb;
            vec3 way = before - DIRT;
            float share = clamp(dot(color - DIRT, way) / max(dot(way, way), 0.0001), 0.0, 1.2);
            vec3 orm = texture(orm_picture, UV).rgb;
            ALBEDO = clamp(color + (after - before) * share, 0.0, 1.0);
            AO = orm.r;
            ROUGHNESS = orm.g;
            METALLIC = orm.b;
            NORMAL_MAP = texture(normal_picture, UV).rgb;
        }
        """;

    /// <summary>For <see cref="ShaderPrograms"/>.</summary>
    public static System.Collections.Generic.IEnumerable<string> Programs => [Code];

    private static Shader? m_Shader;

    public static void Apply(Node3D model, Color before, Color after)
    {
        foreach (MeshInstance3D mesh in ModAssets.FindAll<MeshInstance3D>(model))
        {
            Paint(mesh, before, after);
        }

        if (model is MeshInstance3D self)
        {
            Paint(self, before, after);
        }
    }

    private static void Paint(MeshInstance3D mesh, Color before, Color after)
    {
        for (int i = 0; i < (mesh.Mesh?.GetSurfaceCount() ?? 0); i++)
        {
            if (mesh.Mesh!.SurfaceGetMaterial(i) is not BaseMaterial3D { ResourceName: "paint" } usual)
            {
                continue;
            }

            var material = new ShaderMaterial { ResourceName = "paint", Shader = m_Shader ??= ShaderPrograms.Get(Code) };
            material.SetShaderParameter("albedo_picture", usual.AlbedoTexture);
            material.SetShaderParameter("orm_picture", usual.MetallicTexture);
            material.SetShaderParameter("normal_picture", usual.NormalTexture);
            material.SetShaderParameter("before", ToVector(before.SrgbToLinear()));
            material.SetShaderParameter("after", ToVector(after.SrgbToLinear()));
            mesh.SetSurfaceOverrideMaterial(i, material);
        }
    }

    private static Vector3 ToVector(Color color) => new(color.R, color.G, color.B);
}
