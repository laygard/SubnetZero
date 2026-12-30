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

        uniform sampler2D albedo_map : source_color, filter_linear_mipmap_anisotropic, repeat_enable, hint_default_white;
        uniform sampler2D normal_map : hint_normal, filter_linear_mipmap_anisotropic, repeat_enable;
        uniform sampler2D orm_map : filter_linear_mipmap_anisotropic, repeat_enable, hint_default_white;
        uniform sampler2D stain_map : filter_linear_mipmap, repeat_enable, hint_default_white;
        uniform float scale = 2.0;
        uniform float rough = 1.0;
        // Height of the folds in meters
        uniform float folds = 0.035;
        // Share of the light that comes out on the other side
        uniform float through = 0.38;

        varying vec3 place;
        varying vec3 facing;

        void vertex() {
            place = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xyz;
            facing = normalize(mat3(MODEL_MATRIX) * NORMAL);
        }

        // Along the cloth to the right and up. A slope hangs down along its steepest way.
        void directions(vec3 n, out vec3 right, out vec3 up) {
            right = abs(n.y) > 0.995 ? vec3(1.0, 0.0, 0.0) : normalize(cross(vec3(0.0, 1.0, 0.0), n));
            up = cross(n, right);
        }

        // Folds run downwards, so they are long in that direction. Large and small ones lie over each other.
        float fold(vec2 p, float hang) {
            vec2 longer = mix(vec2(0.42), vec2(0.62, 0.1), hang);
            return texture(stain_map, p * longer).r * 0.7 + texture(stain_map, p * longer * 2.7 + 0.37).g * 0.3;
        }

        void fragment() {
            vec3 out_side = normalize(facing);
            vec3 right;
            vec3 up;
            directions(out_side, right, up);
            // The large axis of the surface decides, so the weave of a bent cloth does not swim.
            vec3 side = abs(out_side);
            vec2 flat_place = side.y > max(side.x, side.z) ? place.xz : side.x > side.z ? place.zy : place.xy;
            vec2 uv = flat_place * scale;
            vec3 weave = texture(albedo_map, uv).rgb;
            vec3 average = textureLod(albedo_map, vec2(0.5), 20.0).rgb;
            vec3 fine = texture(normal_map, uv).rgb * 2.0 - 1.0;

            float hang = 1.0 - smoothstep(0.5, 0.95, side.y);
            vec2 p = vec2(dot(place, right), dot(place, up));
            const float gap = 0.03;
            float level = fold(p, hang);
            vec2 slope = vec2(fold(p + vec2(gap, 0.0), hang) - level, fold(p + vec2(0.0, gap), hang) - level) * folds / gap * 4.0;
            vec2 bend = fine.xy * 0.7 - slope;

            // Sun and rain take the color in some places, dust settles in others.
            float worn = texture(stain_map, place.xz * 0.17 + place.y * 0.11).b;
            float dust = texture(stain_map, vec2(p.x * 0.31, p.y * 0.23) + 0.61).g;
            vec3 color = COLOR.rgb * weave / max(average, vec3(0.02));
            float grey = dot(color, vec3(0.2126, 0.7152, 0.0722));
            color = mix(color, vec3(grey), 0.2 * smoothstep(0.7, 1.0, worn));
            color *= mix(vec3(0.86, 0.83, 0.78), vec3(1.05), smoothstep(0.62, 0.92, dust));
            // Between the folds it is a little darker.
            color *= mix(0.9, 1.05, smoothstep(0.65, 0.95, level));

            float way = FRONT_FACING ? 1.0 : -1.0;
            vec3 bent = normalize(out_side * way + right * bend.x + up * bend.y);
            ALBEDO = color;
            NORMAL = normalize((VIEW_MATRIX * vec4(bent, 0.0)).xyz);
            BACKLIGHT = color * through;
            ROUGHNESS = clamp(texture(orm_map, uv).g * rough, 0.5, 1.0);
            SPECULAR = 0.2;
        }
        """;

    private static Shader? m_Shader;

    public static ShaderMaterial Create(Texture2D? albedo, Texture2D? normal, Texture2D? orm, Texture2D stains, MaterialInfo info)
    {
        m_Shader ??= new Shader { Code = Code };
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
