using Godot;

namespace SubnetZero.Game;

/// <summary>
/// Colors of a team on models that scripts put into the world or on a player. The material "team" is simply painted, "cloth"
/// is a sheet that waves in the wind: its first texture coordinate is 0 where it is held and 1 at the loose end.
/// </summary>
public static class FlagCloth
{
    internal const string Cloth = "cloth";
    private const string Paint = "team";

    private const string Code = """
        shader_type spatial;
        render_mode cull_disabled, diffuse_burley, specular_schlick_ggx;

        """ + Wind.Code + """

        // White parts of the picture stay white.
        uniform sampler2D mask : filter_linear_mipmap_anisotropic, repeat_disable;
        uniform vec3 tint : source_color = vec3(0.5);
        uniform float phase = 0.0;

        varying float slope;

        void vertex() {
            float way = UV.x * 7.5 - TIME * 6.2 + UV.y * 1.1 + phase;
            float slow = UV.x * 3.1 - TIME * 2.3 - UV.y * 0.7 + phase;
            float loose = smoothstep(0.0, 0.55, UV.x);
            float wave = sin(way) * 0.035 + sin(slow) * 0.055;
            VERTEX += NORMAL * wave * loose;
            VERTEX.y += sin(slow * 0.8) * 0.02 * UV.x;
            VERTEX += to_model(blast_wind(MODEL_MATRIX[3].xyz), MODEL_MATRIX) * 0.35 * loose;
            slope = (cos(way) * 0.035 * 7.5 + cos(slow) * 0.055 * 3.1) * loose;
            NORMAL = normalize(NORMAL - TANGENT * slope);
        }

        void fragment() {
            float white = texture(mask, UV).r;
            // Threads, only to be seen from close by.
            vec2 thread = sin(UV * vec2(900.0, 620.0));
            float near = clamp(1.0 - fwidth(UV.x) * 300.0, 0.0, 1.0);
            vec3 color = mix(tint, vec3(0.88), smoothstep(0.35, 0.65, white));
            // The folds have to be visible in the shade as well.
            ALBEDO = color * (1.0 + 0.05 * thread.x * thread.y * near) * (0.9 + 0.3 * slope);
            NORMAL = FRONT_FACING ? NORMAL : -NORMAL;
            BACKLIGHT = color * 0.35;
            ROUGHNESS = 0.82;
            SPECULAR = 0.2;
        }
        """;

    /// <summary>For <see cref="ShaderPrograms"/>.</summary>
    public static System.Collections.Generic.IEnumerable<string> Programs => [Code];

    private static Shader? m_Shader;

    /// <summary>
    /// The colors of the display are bright, and warm light makes them even lighter: a red would look like orange in the sun. So a dyed sheet is
    /// darker and fuller, and a red has less yellow in it. The orange of the palette for color blind people stays orange.
    /// </summary>
    private static Color Dyed(Color color)
    {
        color.ToHsv(out float hue, out float saturation, out float value);
        float red = Mathf.Wrap(hue, -0.5f, 0.5f);
        bool isRed = Mathf.Abs(red) < 0.05f;
        return Color.FromHsv(isRed ? 0.985f : hue, Mathf.Min(0.95f, saturation * (isRed ? 1.45f : 1.35f)), value * (isRed ? 0.6f : 0.72f));
    }

    /// <summary>To get the graphics card ready: flags are only read when a mode needs them. The sheet of a model sends its corners like this one.</summary>
    public static Node3D CreateSample()
    {
        using var flat = new QuadMesh { Size = Vector2.One * 0.01f };
        var sheet = new ArrayMesh();
        sheet.AddSurfaceFromArrays(Mesh.PrimitiveType.Triangles, flat.GetMeshArrays());
        return new MeshInstance3D { Mesh = sheet, MaterialOverride = new ShaderMaterial { ResourceName = Cloth, Shader = m_Shader ??= ShaderPrograms.Get(Code) } };
    }

    /// <summary>Paints a copy of a model. Nothing happens to models without these materials.</summary>
    /// <param name="color">Like the color of a marker, so "team_1" follows the choice of the player. Empty leaves it as it is.</param>
    public static void Dress(Node3D model, string color)
    {
        if (color.Length == 0)
        {
            return;
        }

        Color tint = Dyed(HudTheme.MarkerColor(color));
        foreach (StandardMaterial3D paint in ModAssets.OwnMaterials(model, [Paint]))
        {
            paint.AlbedoColor = tint;
        }

        ModAssets.ForEachSurface(model, (mesh, index, name, original) =>
        {
            if (name != Cloth)
            {
                return;
            }

            var material = new ShaderMaterial { ResourceName = name, Shader = m_Shader ??= ShaderPrograms.Get(Code) };
            material.SetShaderParameter("mask", original?.AlbedoTexture ?? new GradientTexture1D { Gradient = new Gradient { Colors = [Colors.Black, Colors.Black] } });
            material.SetShaderParameter("tint", tint);
            material.SetShaderParameter("phase", GD.Randf() * Mathf.Tau);
            mesh.SetSurfaceOverrideMaterial(index, material);
            // It leaves its calculated borders while it waves.
            mesh.ExtraCullMargin = 0.2f;
        });
    }
}
