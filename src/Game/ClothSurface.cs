using Godot;
using SubnetZero.ModApi;

namespace SubnetZero.Game;

/// <summary>
/// Awnings, tarpaulins, flags and laundry of a map: a photographed weave with soft folds and faded places. It is seen from both sides,
/// and what the sun does on one side shines through on the other. The colors, and with them the stripes, come from the model.
/// </summary>
public static class ClothSurface
{
    /// <summary>What the cloth in a map model is called.</summary>
    public const string Name = "cloth";

    private const string Code = """
        shader_type spatial;
        render_mode blend_mix, depth_draw_opaque, cull_disabled, diffuse_burley, specular_schlick_ggx;

        """ + Wind.Code + """

        uniform sampler2D albedo_map : source_color, filter_linear_mipmap_anisotropic, repeat_enable, hint_default_white;
        uniform sampler2D normal_map : hint_normal, filter_linear_mipmap_anisotropic, repeat_enable;
        uniform sampler2D orm_map : filter_linear_mipmap_anisotropic, repeat_enable, hint_default_white;
        uniform sampler2D stain_map : filter_linear_mipmap, repeat_enable, hint_default_white;
        uniform float scale = 2.0;
        uniform float rough = 1.0;
        // Height of the folds in meters
        uniform float folds = 0.05;
        // Share of the light that comes out on the other side
        uniform float through = 0.38;

        varying vec3 place;
        varying vec3 facing;
        // How the light changes on a wave
        varying vec3 lean;

        // Waves that run along with the wind, from -1 to 1. The place goes in, so sheets that touch each other stay together.
        float waves(vec3 p) {
            float along = dot(p.xz, wind.xy), across = dot(p.xz, vec2(-wind.y, wind.x));
            return 0.5 * sin(along * 2.3 + across * 0.9 + p.y * 1.3 - TIME * 2.6) + 0.3 * sin(along * 1.1 - across * 3.4 - p.y * 2.1 - TIME * 3.7) + 0.2 * sin(along * 5.3 + across * 2.2 + p.y * 3.0 - TIME * 6.1);
        }

        // See ClothFinder for what the two texture coordinates of a map model mean.
        void vertex() {
            place = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xyz;
            facing = normalize(mat3(MODEL_MATRIX) * NORMAL);
            lean = vec3(0.0);
            float gust = 0.55 + 0.45 * sin(TIME * 0.6 - dot(place.xz, vec2(0.11, 0.07)));
            float most = abs(UV.x) * wind.z * gust;
            if (UV.y > 0.0) {
                float hold = length(UV2);
                bool hangs = hold > 5.0;
                float here = waves(place);
                vec3 push = blast_wind(place);
                vec3 moved;
                vec3 side = vec3(0.0, 1.0, 0.0);
                if (hangs) {
                    side = vec3(UV2.x, 0.0, UV2.y) / hold;
                    float way;
                    if (UV.x < 0.0) {
                        // A table is behind it.
                        way = max(most * (0.5 + 0.5 * here) + UV.y * dot(push, side), 0.0);
                    } else {
                        way = most * (0.55 * dot(wind.xy, side.xz) + 0.45 * here) + UV.y * clamp(dot(push, side) * 1.3, -1.0, 1.0);
                    }
                    // The lower end goes up while it swings out.
                    moved = side * way + vec3(0.0, 0.7 * way * way, 0.0);
                } else if (hold > 0.0) {
                    // A parasol tilts on its pole, and its rim flutters.
                    moved = vec3(0.0, most * here - UV.y * dot(push.xz, UV2), 0.0);
                } else {
                    moved = vec3(0.0, most * here + UV.y * (push.y + 0.25 * length(push) * sign(push.y + 0.0001)), 0.0);
                }
                VERTEX += to_model(moved, MODEL_MATRIX);
                // The slope of the wave in the plane of the sheet
                const float gap = 0.06;
                vec3 first = hangs ? vec3(-side.z, 0.0, side.x) : vec3(1.0, 0.0, 0.0);
                vec3 second = hangs ? vec3(0.0, 1.0, 0.0) : vec3(0.0, 0.0, 1.0);
                float steep = most * (hangs ? 0.5 : 1.0) / gap;
                lean = -(first * (waves(place + first * gap) - here) + second * (waves(place + second * gap) - here)) * steep * sign(dot(facing, side) + 0.0001);
            }
        }

        // Folds run downwards, so they are long in that direction. Large and small ones lie over each other.
        float fold(vec2 p, float hang) {
            vec2 longer = mix(vec2(0.42), vec2(0.62, 0.09), hang);
            return texture(stain_map, p * longer).r * 0.7 + texture(stain_map, p * longer * 2.7 + 0.37).g * 0.3;
        }

        // Everything the cloth looks like from one of the three axes. Bent cloth mixes them. With directions taken from its soft normals
        // instead, the pattern would be turned from one corner to the next and look like the grain of wood.
        void look(vec2 p, float hang, vec3 across, vec3 upwards, float share, inout vec3 weave, inout vec3 bend, inout vec2 dirt, inout float shine) {
            if (share < 0.02) {
                return;
            }
            const float gap = 0.03;
            float level = fold(p, hang);
            vec2 slope = vec2(fold(p + vec2(gap, 0.0), hang) - level, fold(p + vec2(0.0, gap), hang) - level) * folds / gap * 4.0;
            vec2 uv = vec2(p.x, -p.y) * scale;
            vec2 fine = texture(normal_map, uv).rg * 2.0 - 1.0;
            vec2 both = fine - slope;
            weave += texture(albedo_map, uv).rgb * share;
            bend += (across * both.x + upwards * both.y) * share;
            dirt += vec2(level, texture(stain_map, p * vec2(0.31, 0.23) + 0.61).g) * share;
            shine += texture(orm_map, uv).g * share;
        }

        void fragment() {
            vec3 out_side = normalize(facing);
            vec3 share = pow(abs(out_side), vec3(6.0));
            share /= share.x + share.y + share.z;
            share = max(share - 0.02, vec3(0.0));
            share /= share.x + share.y + share.z;
            share *= step(vec3(0.02), share);
            share /= share.x + share.y + share.z;
            vec3 weave = vec3(0.0);
            vec3 bend = vec3(0.0);
            vec2 dirt = vec2(0.0);
            float shine = 0.0;
            look(place.zy, 1.0, vec3(0.0, 0.0, 1.0), vec3(0.0, 1.0, 0.0), share.x, weave, bend, dirt, shine);
            look(place.xz, 0.0, vec3(1.0, 0.0, 0.0), vec3(0.0, 0.0, 1.0), share.y, weave, bend, dirt, shine);
            look(place.xy, 1.0, vec3(1.0, 0.0, 0.0), vec3(0.0, 1.0, 0.0), share.z, weave, bend, dirt, shine);
            vec3 average = textureLod(albedo_map, vec2(0.5), 20.0).rgb;

            // Sun and rain take the color in some places, dust settles in others.
            float worn = texture(stain_map, place.xz * 0.17 + place.y * 0.11).b;
            vec3 color = COLOR.rgb * pow(weave / max(average, vec3(0.02)), vec3(1.7));
            float grey = dot(color, vec3(0.2126, 0.7152, 0.0722));
            color = mix(color, vec3(grey), 0.2 * smoothstep(0.7, 1.0, worn));
            color *= mix(vec3(0.86, 0.83, 0.78), vec3(1.05), smoothstep(0.62, 0.92, dirt.y));
            // Between the folds it is a little darker.
            color *= mix(0.9, 1.05, smoothstep(0.65, 0.95, dirt.x));

            float way = FRONT_FACING ? 1.0 : -1.0;
            vec3 bent = normalize((out_side + lean) * way + bend - out_side * dot(bend, out_side));
            ALBEDO = color;
            NORMAL = normalize((VIEW_MATRIX * vec4(bent, 0.0)).xyz);
            BACKLIGHT = color * through;
            // What lies flat gets its light from above, also when one sees it from below. Asked from there, its own shadow leaves no patches on it.
            vec3 upper = out_side * sign(out_side.y) * 0.2 * smoothstep(0.25, 0.6, abs(out_side.y));
            LIGHT_VERTEX = VERTEX + (VIEW_MATRIX * vec4(upper, 0.0)).xyz;
            ROUGHNESS = clamp(shine * rough, 0.5, 1.0);
            SPECULAR = 0.2;
        }
        """;

    /// <summary>For <see cref="ShaderPrograms"/>.</summary>
    public static System.Collections.Generic.IEnumerable<string> Programs => [Code, m_LooseCode];

    /// <summary>For a parasol that moves. Its shape and its weights are in the space of the map, as in <see cref="WorldSurface"/>.</summary>
    private static readonly string m_LooseCode = ShaderPrograms.Change(Code,
        ("place = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xyz;", "place = VERTEX;"),
        ("facing = normalize(mat3(MODEL_MATRIX) * NORMAL);", "facing = NORMAL;"),
        ("blast_wind(place)", "blast_wind((MODEL_MATRIX * vec4(VERTEX, 1.0)).xyz)"),
        ("VERTEX += to_model(moved, MODEL_MATRIX);", "VERTEX += moved;"),
        ("NORMAL = normalize((VIEW_MATRIX * vec4(bent, 0.0)).xyz);", "NORMAL = normalize((VIEW_MATRIX * MODEL_MATRIX * vec4(bent, 0.0)).xyz);"));

    public static ShaderMaterial Loosen(ShaderMaterial material)
    {
        var copy = (ShaderMaterial)material.Duplicate();
        copy.Shader = ShaderPrograms.Get(m_LooseCode);
        return copy;
    }

    public static bool Is(ShaderMaterial material) => m_Shader is not null && material.Shader == m_Shader;

    private static Shader? m_Shader;

    public static ShaderMaterial Create(Texture2D? albedo, Texture2D? normal, Texture2D? orm, Texture2D stains, MaterialInfo info)
    {
        m_Shader ??= ShaderPrograms.Get(Code);
        var material = new ShaderMaterial { ResourceName = Name, Shader = m_Shader };
        foreach ((string name, Texture2D? picture) in new[] { ("albedo_map", albedo), ("normal_map", normal), ("orm_map", orm), ("stain_map", stains) })
        {
            if (picture is not null)
            {
                material.SetShaderParameter(name, picture);
            }
        }

        material.SetShaderParameter("scale", 1 / Mathf.Max(info.Meters, 0.05f));
        material.SetShaderParameter("rough", info.Roughness);
        return material;
    }
}
