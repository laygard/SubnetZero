using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using Godot;

namespace SubnetZero.Game;

/// <summary>
/// The usual material of the engine, once more as a program of our own. The engine writes its programs itself and lets nobody change them,
/// so the light of rays (see <see cref="RayLight"/>) could not get in there. All names are those of the engine. The material stays as
/// it is and still sends its colors and pictures, only the graphics card calculates with this program.
/// </summary>
public static class PlainSurface
{
    /// <summary>The program of every material so far, null if it keeps the one of the engine.</summary>
    private static readonly Dictionary<ulong, string?> m_Known = [];
    private static readonly HashSet<ulong> m_Checked = [];
    private static Task? m_Preparation;

    /// <summary>From now on every material that is read or copied gets its program at once, see <see cref="Follow"/>.</summary>
    public static bool IsWanted { get; set; }

    /// <summary>
    /// Has the programs for the kinds of materials that the models have translated in the background. Otherwise the main thread waits for
    /// each of them in the middle of a match, as soon as the first thing with such a material appears.
    /// </summary>
    /// <returns>Ends as soon as the engine has heard of all of them. It translates them on its own threads.</returns>
    public static Task Prepare() => m_Preparation ??= Task.Run(() =>
    {
        foreach (StandardMaterial3D sample in ShaderPrograms.KindSamples())
        {
            Prepare(sample);
            // What the game builds itself has colors at its corners as people choose them.
            if (sample.VertexColorUseAsAlbedo)
            {
                sample.VertexColorIsSrgb = true;
                Prepare(sample);
            }
        }
    });

    /// <summary>True if <see cref="Prepare()"/> was never called, so a loading screen should do that and wait for it.</summary>
    public static bool IsNew => m_Preparation is null;

    private static void Prepare(StandardMaterial3D sample)
    {
        if (CodeFor(sample) is string code)
        {
            ShaderPrograms.GetLate(code).GetRid();
        }
    }

    /// <summary>
    /// For everybody who reads or copies a material. Call it after the last switch was set: the engine takes its own program again when
    /// one changes. Without this the first picture with the material has to wait for two programs, its usual one and this one.
    /// </summary>
    public static void Follow(BaseMaterial3D material)
    {
        if (IsWanted)
        {
            Adopt(material);
        }
    }

    /// <summary>Does nothing if it is not one of the materials that the models have. Any thread may call it.</summary>
    public static void Adopt(BaseMaterial3D material)
    {
        lock (m_Known)
        {
            if (m_Known.ContainsKey(material.GetInstanceId()))
            {
                return;
            }
        }

        Give(material, CodeFor(material));
    }

    /// <summary>A little later, once for each material: if somebody has still changed a switch, the engine has taken its own program again.</summary>
    public static void Check(BaseMaterial3D material)
    {
        if (!m_Checked.Add(material.GetInstanceId()))
        {
            return;
        }

        string? code = CodeFor(material), before;
        lock (m_Known)
        {
            before = m_Known.GetValueOrDefault(material.GetInstanceId());
        }

        if (code != before)
        {
            Give(material, code);
        }
    }

    /// <summary>For automatic tests: whether it has a program of our own.</summary>
    public static bool Has(BaseMaterial3D material)
    {
        lock (m_Known)
        {
            return m_Known.GetValueOrDefault(material.GetInstanceId()) is not null;
        }
    }

    private static void Give(BaseMaterial3D material, string? code)
    {
        lock (m_Known)
        {
            m_Known[material.GetInstanceId()] = code;
        }

        if (code is not null)
        {
            RenderingServer.MaterialSetShader(material.GetRid(), ShaderPrograms.GetLate(code).GetRid());
        }
    }

    /// <summary>Null for everything that is rare enough to go without.</summary>
    private static string? CodeFor(BaseMaterial3D material)
    {
        bool isCut = material.Transparency == BaseMaterial3D.TransparencyEnum.AlphaScissor, isSolid = material.Transparency == BaseMaterial3D.TransparencyEnum.Disabled;
        if (material is OrmMaterial3D || (!isCut && !isSolid) || material.ShadingMode != BaseMaterial3D.ShadingModeEnum.PerPixel || material.BlendMode != BaseMaterial3D.BlendModeEnum.Mix
            || material.BillboardMode != BaseMaterial3D.BillboardModeEnum.Disabled || material.DetailEnabled || material.HeightmapEnabled || material.RimEnabled || material.ClearcoatEnabled || material.AnisotropyEnabled
            || material.SubsurfScatterEnabled || material.BacklightEnabled || material.RefractionEnabled || material.Grow || material.ProximityFadeEnabled || material.NoDepthTest || material.AOOnUV2 || material.EmissionOnUV2
            || material.DistanceFadeMode != BaseMaterial3D.DistanceFadeModeEnum.Disabled || material.AlphaAntialiasingMode != BaseMaterial3D.AlphaAntiAliasing.Off || material.DisableReceiveShadows || material.UseZClipScale || material.UseFovOverride
            || (material.Uv1Triplanar && !material.Uv1WorldTriplanar) || material.DiffuseMode is not (BaseMaterial3D.DiffuseModeEnum.Burley or BaseMaterial3D.DiffuseModeEnum.Lambert) || material.SpecularMode == BaseMaterial3D.SpecularModeEnum.Toon)
        {
            return null;
        }

        string filter = material.TextureFilter switch
        {
            BaseMaterial3D.TextureFilterEnum.Nearest => "filter_nearest",
            BaseMaterial3D.TextureFilterEnum.Linear => "filter_linear",
            BaseMaterial3D.TextureFilterEnum.NearestWithMipmaps => "filter_nearest_mipmap",
            BaseMaterial3D.TextureFilterEnum.NearestWithMipmapsAnisotropic => "filter_nearest_mipmap_anisotropic",
            BaseMaterial3D.TextureFilterEnum.LinearWithMipmapsAnisotropic => "filter_linear_mipmap_anisotropic",
            _ => "filter_linear_mipmap",
        } + (material.TextureRepeat ? ", repeat_enable" : ", repeat_disable");
        char rough = material.RoughnessTextureChannel switch { BaseMaterial3D.TextureChannel.Red => 'r', BaseMaterial3D.TextureChannel.Green => 'g', BaseMaterial3D.TextureChannel.Blue => 'b', _ => 'a' };
        bool isOutside = material.Uv1Triplanar;
        string Read(string picture) => isOutside ? $"from_outside({picture})" : $"texture({picture}, UV)";
        var code = new StringBuilder();
        code.Append("shader_type spatial;\nrender_mode blend_mix");
        code.Append(material.DepthDrawMode switch { BaseMaterial3D.DepthDrawModeEnum.Always => ", depth_draw_always", BaseMaterial3D.DepthDrawModeEnum.Disabled => ", depth_draw_never", _ => ", depth_draw_opaque" });
        code.Append(material.CullMode switch { BaseMaterial3D.CullModeEnum.Front => ", cull_front", BaseMaterial3D.CullModeEnum.Disabled => ", cull_disabled", _ => ", cull_back" });
        code.Append(material.DiffuseMode == BaseMaterial3D.DiffuseModeEnum.Lambert ? ", diffuse_lambert" : ", diffuse_burley");
        code.Append(material.SpecularMode == BaseMaterial3D.SpecularModeEnum.Disabled ? ", specular_disabled;\n" : ", specular_schlick_ggx;\n");
        code.Append($"""
            uniform vec4 albedo : source_color;
            uniform sampler2D texture_albedo : source_color, {filter};
            uniform float roughness;
            uniform sampler2D texture_roughness : hint_roughness_{rough}, {filter};
            uniform sampler2D texture_metallic : hint_default_white, {filter};
            uniform vec4 metallic_texture_channel;
            uniform float specular;
            uniform float metallic;
            uniform vec3 uv1_scale;
            uniform vec3 uv1_offset;

            """);
        code.Append(isCut ? "uniform float alpha_scissor_threshold;\n" : "");
        code.Append(material.NormalEnabled ? $"uniform sampler2D texture_normal : hint_roughness_normal, {filter};\nuniform float normal_scale;\n" : "");
        code.Append(material.AOEnabled ? $"uniform sampler2D texture_ambient_occlusion : hint_default_white, {filter};\nuniform vec4 ao_texture_channel;\nuniform float ao_light_affect;\n" : "");
        code.Append(material.EmissionEnabled ? $"uniform sampler2D texture_emission : source_color, hint_default_black, {filter};\nuniform vec4 emission : source_color;\nuniform float emission_energy;\n" : "");
        code.Append(isOutside ? """
            uniform float uv1_blend_sharpness;
            varying vec3 weight;
            varying vec3 place;
            vec4 from_outside(sampler2D picture) {
                return texture(picture, place.xy) * weight.z + texture(picture, place.xz) * weight.y + texture(picture, place.zy * vec2(-1.0, 1.0)) * weight.x;
            }

            """ : "");
        code.Append("void vertex() {\n");
        code.Append(material.VertexColorIsSrgb ? "    if (!OUTPUT_IS_SRGB) {\n        COLOR.rgb = mix(pow((COLOR.rgb + vec3(0.055)) / 1.055, vec3(2.4)), COLOR.rgb / 12.92, lessThan(COLOR.rgb, vec3(0.04045)));\n    }\n" : "");
        code.Append(isOutside ? """
                vec3 facing = MODEL_NORMAL_MATRIX * NORMAL;
                TANGENT = inverse(MODEL_NORMAL_MATRIX) * normalize(vec3(0.0, 0.0, -1.0) * abs(facing.x) + vec3(1.0, 0.0, 0.0) * (abs(facing.y) + abs(facing.z)));
                BINORMAL = inverse(MODEL_NORMAL_MATRIX) * normalize(vec3(0.0, 1.0, 0.0) * (abs(facing.x) + abs(facing.z)) + vec3(0.0, 0.0, -1.0) * abs(facing.y));
                weight = pow(abs(facing), vec3(uv1_blend_sharpness));
                weight /= dot(weight, vec3(1.0));
                place = ((MODEL_MATRIX * vec4(VERTEX, 1.0)).xyz * uv1_scale + uv1_offset) * vec3(1.0, -1.0, 1.0);

            """ : "    UV = UV * uv1_scale.xy + uv1_offset.xy;\n");
        code.Append($"}}\nvoid fragment() {{\n    vec4 paint = {Read("texture_albedo")}{(material.VertexColorUseAsAlbedo ? " * COLOR" : "")};\n    ALBEDO = albedo.rgb * paint.rgb;\n");
        code.Append($"    METALLIC = dot({Read("texture_metallic")}, metallic_texture_channel) * metallic;\n    SPECULAR = specular;\n    ROUGHNESS = {Read("texture_roughness")}.{rough} * roughness;\n");
        code.Append(material.NormalEnabled ? $"    NORMAL_MAP = {Read("texture_normal")}.rgb;\n    NORMAL_MAP_DEPTH = normal_scale;\n" : "");
        code.Append(material.EmissionEnabled ? $"    EMISSION = (emission.rgb {(material.EmissionOperator == BaseMaterial3D.EmissionOperatorEnum.Add ? '+' : '*')} {Read("texture_emission")}.rgb) * emission_energy;\n" : "");
        code.Append(isCut ? "    ALPHA *= albedo.a * paint.a;\n    ALPHA_SCISSOR_THRESHOLD = alpha_scissor_threshold;\n" : "");
        code.Append(material.AOEnabled ? $"    AO = dot({Read("texture_ambient_occlusion")}, ao_texture_channel);\n    AO_LIGHT_AFFECT = ao_light_affect;\n" : "");
        return code.Append("}\n").ToString();
    }
}
