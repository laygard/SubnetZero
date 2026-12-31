using Godot;

namespace SubnetZero.Game;

/// <summary>
/// Material of bullet holes and broken places. It has no color of its own: it only makes the wall below brighter or darker, so
/// yellow plaster breaks yellow and brick breaks red, and a hole in the shade is as dark as its wall. That also costs no light.
/// </summary>
public static class HoleSurface
{
    private const string Code = """
        shader_type spatial;
        render_mode blend_mul, unshaded, fog_disabled, depth_draw_never, shadows_disabled;

        // Red and green: which way the surface leans, blue: half of its brightness against the wall around it, alpha: how much is left of all that
        uniform sampler2D picture : filter_linear_mipmap_anisotropic, repeat_disable;
        // So many pictures stand side by side and on top of each other.
        uniform int cells = 1;
        uniform float relief = 1.0;
        // Direction towards the sun
        uniform vec3 sun = vec3(0.0, 1.0, 0.0);
        varying flat vec2 cell;
        varying flat vec3 right;
        varying flat vec3 up;
        varying flat vec3 out_side;
        varying flat vec3 light;

        void vertex() {
            int number = INSTANCE_ID % (cells * cells);
            cell = vec2(float(number % cells), float(number / cells));
            right = normalize(MODEL_MATRIX[0].xyz);
            up = normalize(MODEL_MATRIX[1].xyz);
            out_side = normalize(MODEL_MATRIX[2].xyz);
            // Most light comes from the sky, and from the sun only where it can get to.
            light = normalize(out_side * 0.75 + vec3(0.0, 0.6, 0.0) + sun * max(dot(sun, out_side), 0.0));
            // In front of the bare metal of the same hole
            VERTEX.z += 0.006;
        }

        void fragment() {
            vec4 paint = texture(picture, (UV + cell) / float(cells));
            // 128 is flat and as bright as the wall. Exactly the middle does not exist in a byte.
            vec2 lean = (paint.rg * 255.0 - 128.0) / 127.0 * relief;
            vec3 normal = normalize(right * lean.x + up * lean.y + out_side);
            float lit = clamp(max(dot(normal, light), 0.0) / max(dot(out_side, light), 0.05), 0.3, 1.6);
            // Far away there is haze in front of the wall, and it stays bright.
            float clear = exp(-max(0.0, length(VERTEX) - 20.0) / 160.0);
            float bright = paint.b * (255.0 / 128.0);
            // Soot darkens only what is broken, not the whole square.
            float burnt = mix(1.0, COLOR.g, smoothstep(0.02, 0.2, abs(bright - 1.0) + length(lean)));
            float tone = mix(1.0, bright * burnt * lit, clamp(paint.a * COLOR.a, 0.0, 1.0) * clear);
            #if CURRENT_RENDERER == RENDERER_COMPATIBILITY
            tone = pow(max(tone, 0.0), 1.0 / 2.2);
            #endif
            ALBEDO = vec3(tone);
        }
        """;

    private const string BareCode = """
        shader_type spatial;
        render_mode depth_draw_opaque, diffuse_burley, specular_schlick_ggx;

        uniform sampler2D picture : filter_linear_mipmap_anisotropic, repeat_disable;
        // Red: brightness, alpha: where it is
        uniform sampler2D bare : filter_linear_mipmap_anisotropic, repeat_disable;
        uniform int cells = 1;
        varying flat vec2 cell;

        void vertex() {
            int number = INSTANCE_ID % (cells * cells);
            cell = vec2(float(number % cells), float(number / cells));
        }

        void fragment() {
            vec2 place = (UV + cell) / float(cells);
            vec4 metal = texture(bare, place);
            vec2 lean = (texture(picture, place).rg * 255.0 - 128.0) / 127.0;
            NORMAL = normalize(NORMAL + TANGENT * lean.x + BINORMAL * lean.y);
            ALBEDO = vec3(metal.r) * COLOR.rgb;
            METALLIC = 0.5;
            ROUGHNESS = 0.4;
            // Only cut out, because what is mixed with the wall misses most of the bounced light.
            ALPHA = metal.a * COLOR.a;
            ALPHA_SCISSOR_THRESHOLD = 0.5;
        }
        """;

    /// <summary>For <see cref="ShaderPrograms"/>.</summary>
    public static System.Collections.Generic.IEnumerable<string> Programs => [Code, BareCode];

    private static readonly System.Collections.Generic.List<ShaderMaterial> m_All = [];
    private static Shader? m_Shader;
    private static Shader? m_BareShader;
    private static Vector3 m_Sun = Vector3.Up;

    /// <summary>Only for the main thread.</summary>
    /// <param name="cells">See <see cref="HolePicture.Cells"/>.</param>
    public static ShaderMaterial Create(Texture2D picture, int cells, float relief = 1)
    {
        var material = new ShaderMaterial { Shader = m_Shader ??= ShaderPrograms.Get(Code), RenderPriority = MarkLayer.MarkOrder };
        material.SetShaderParameter("picture", picture);
        material.SetShaderParameter("cells", cells);
        material.SetShaderParameter("relief", relief);
        material.SetShaderParameter("sun", m_Sun);
        m_All.RemoveAll(old => !GodotObject.IsInstanceValid(old));
        m_All.Add(material);
        return material;
    }

    /// <summary>Sheet metal without its paint, for the same marks as the other material.</summary>
    /// <param name="bare">Red: brightness, alpha: where it is.</param>
    public static ShaderMaterial CreateBare(Texture2D picture, Texture2D bare, int cells)
    {
        var material = new ShaderMaterial { Shader = m_BareShader ??= ShaderPrograms.Get(BareCode) };
        material.SetShaderParameter("picture", picture);
        material.SetShaderParameter("bare", bare);
        material.SetShaderParameter("cells", cells);
        return material;
    }

    /// <param name="direction">Towards the sun.</param>
    public static void SetSun(Vector3 direction)
    {
        m_Sun = direction;
        foreach (ShaderMaterial material in m_All)
        {
            if (GodotObject.IsInstanceValid(material))
            {
                material.SetShaderParameter("sun", direction);
            }
        }
    }
}
