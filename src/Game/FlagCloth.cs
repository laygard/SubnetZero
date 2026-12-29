using Godot;

namespace SubnetZero.Game;

/// <summary>
/// Cloth of flags. Surfaces with this material wave and get the color a script has given to the object.
/// Their first texture coordinate is 0 where the cloth is fixed and 1 at the free end, so with 0 everywhere a surface only gets the color.
/// </summary>
public static class FlagCloth
{
    public const string MaterialName = "cloth";

    private const string Code = """
        shader_type spatial;
        render_mode cull_disabled;

        uniform vec4 color : source_color = vec4(1.0);
        uniform float swing = 0.11;

        varying float fold;

        void vertex() {
            float loose = clamp(UV.x, 0.0, 1.0);
            float start = dot((MODEL_MATRIX * vec4(0.0, 0.0, 0.0, 1.0)).xz, vec2(1.7, 2.3));
            float wave = UV.x * 8.0 - TIME * 5.2 + UV.y * 1.1 + start;
            float amount = swing * loose * (0.75 + 0.25 * sin(TIME * 0.9 + start));
            fold = cos(wave) * loose;
            // The cloth of the model lies flat, so the wind only pushes it along its normal.
            VERTEX += NORMAL * sin(wave) * amount;
            VERTEX.y += sin(wave * 0.6 + 1.0) * amount * 0.25;
        }

        void fragment() {
            // The slope of the waves as light and shade, that is cheaper than new normals and looks the same everywhere.
            ALBEDO = color.rgb * (0.86 + 0.2 * fold);
            ROUGHNESS = 0.88;
            SPECULAR = 0.2;
            // Never quite dark, a flag has to be found at night as well.
            EMISSION = color.rgb * 0.18;
        }
        """;

    private static readonly Shader m_Shader = new() { Code = Code };

    /// <summary>Colors all cloth of a model that belongs to one object.</summary>
    public static void Dress(Node3D model, Color color)
    {
        ShaderMaterial? material = null;
        foreach (MeshInstance3D mesh in ModAssets.FindAll<MeshInstance3D>(model))
        {
            for (int i = 0; i < (mesh.Mesh?.GetSurfaceCount() ?? 0); i++)
            {
                if (mesh.Mesh!.SurfaceGetMaterial(i)?.ResourceName == MaterialName)
                {
                    if (material is null)
                    {
                        material = new ShaderMaterial { ResourceName = MaterialName, Shader = m_Shader };
                        material.SetShaderParameter("color", color);
                    }

                    mesh.SetSurfaceOverrideMaterial(i, material);
                }
            }
        }
    }
}
