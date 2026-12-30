using Godot;

namespace SubnetZero.Game;

/// <summary>
/// Fire and smoke from moving pictures. They look the same on every graphics setting, otherwise some players could look through them
/// and others not. Only the main thread may use them.
/// </summary>
internal static class EffectMaterials
{
    private const string Depth = """
        uniform sampler2D depth_picture : hint_depth_texture, filter_nearest, repeat_disable;

        // Meters between this point and what is behind it, so that nothing is cut off along a hard line.
        float room_behind(vec2 place, float own, mat4 back) {
            float depth = textureLod(depth_picture, place, 0.0).r;
        #if CURRENT_RENDERER == RENDERER_COMPATIBILITY
            vec4 point = back * vec4(vec3(place, depth) * 2.0 - 1.0, 1.0);
        #else
            vec4 point = back * vec4(place * 2.0 - 1.0, depth, 1.0);
        #endif
            return own - point.z / point.w;
        }

        """;

    /// <summary>The middle of the picture stays free: there is the enemy that is aimed at.</summary>
    private const string Clear = """
        uniform float clear_middle = 0.0;
        // Share of the height: here it begins, here all of it is there.
        uniform vec2 clear_range = vec2(0.03, 0.13);

        float beside_middle(vec2 place, vec2 size) {
            vec2 way = (place - 0.5) * vec2(size.x / size.y, 1.0);
            return mix(1.0, smoothstep(clear_range.x, clear_range.y, length(way)), clear_middle);
        }

        """;

    /// <summary>INSTANCE_CUSTOM: moment from 0 to 1, turn, thickness, glow.</summary>
    private const string PuffCode = "shader_type spatial;\nrender_mode unshaded, blend_premul_alpha, depth_draw_never, cull_disabled, skip_vertex_transform, shadows_disabled, fog_disabled;\n" + Depth + Clear + """
        uniform sampler2D picture : source_color, filter_linear_mipmap, repeat_disable;
        uniform vec2 cells = vec2(5.0, 5.0);
        uniform float softness = 0.5;
        uniform float upright = 0.0;
        // Share of the height over which something upright grows out of the ground.
        uniform float root = 0.36;
        // Burnt-out fire turns from black to this gray.
        uniform float ash = 0.0;
        uniform vec2 ash_moments = vec2(0.55, 0.85);
        varying flat vec4 state;
        varying float own;

        void vertex() {
            state = INSTANCE_CUSTOM;
            float size = length(MODEL_MATRIX[0].xyz);
            float high = length(MODEL_MATRIX[1].xyz);
            vec3 middle = (VIEW_MATRIX * vec4(MODEL_MATRIX[3].xyz, 1.0)).xyz;
            vec2 corner = VERTEX.xy * vec2(size, high);
            if (upright > 0.5) {
                vec3 up = (VIEW_MATRIX * vec4(0.0, 1.0, 0.0, 0.0)).xyz;
                vec3 side = normalize(cross(up, -middle));
                VERTEX = middle + side * corner.x * (state.y > 3.0 ? -1.0 : 1.0) + up * corner.y;
            } else {
                float c = cos(state.y), s = sin(state.y);
                VERTEX = middle + vec3(corner.x * c - corner.y * s, corner.x * s + corner.y * c, 0.0);
            }
            NORMAL = vec3(0.0, 0.0, 1.0);
            own = VERTEX.z;
        }

        vec4 moment(float number, vec2 place) {
            return texture(picture, (vec2(mod(number, cells.x), floor(number / cells.x)) + clamp(place, 0.01, 0.99)) / cells);
        }

        void fragment() {
            float number = clamp(state.x, 0.0, 1.0) * (cells.x * cells.y - 1.0);
            float first = floor(number);
            vec4 now = moment(first, UV);
            vec4 next = moment(min(first + 1.0, cells.x * cells.y - 1.0), UV);
            vec4 color = mix(vec4(now.rgb * now.a, now.a), vec4(next.rgb * next.a, next.a), number - first);
            float shown = state.z * beside_middle(SCREEN_UV, VIEWPORT_SIZE) * clamp(room_behind(SCREEN_UV, own, INV_PROJECTION_MATRIX) / softness, 0.0, 1.0) * smoothstep(0.1, 0.6, -own);
            if (upright > 0.5) {
                shown *= smoothstep(0.02, root, 1.0 - UV.y);
            }
            float heat = smoothstep(0.35, 1.0, max(color.r, color.g));
            color.rgb = mix(color.rgb, max(color.rgb, vec3(ash * color.a)), smoothstep(ash_moments.x, ash_moments.y, state.x));
            // Thin pictures can be made thicker, but never more than solid.
            shown = min(shown, 1.0 / max(color.a, 0.001));
            ALBEDO = color.rgb * COLOR.rgb * (1.0 + state.w * heat) * shown;
            ALPHA = color.a * shown;
        }
        """;

    /// <summary>INSTANCE_CUSTOM: number of the picture, turn, heat, 1 for a flame along its axis.</summary>
    private const string FlashCode = "shader_type spatial;\nrender_mode unshaded, blend_add, depth_draw_never, cull_disabled, skip_vertex_transform, shadows_disabled, fog_disabled;\n" + Clear + """
        uniform sampler2D picture : filter_linear_mipmap, repeat_disable;
        // Closer to the eye at the same place of the picture, so that the own barrel does not cut the fire in half.
        uniform float closer = 0.0;
        varying flat vec4 state;

        void vertex() {
            state = INSTANCE_CUSTOM;
            vec3 middle = (VIEW_MATRIX * vec4(MODEL_MATRIX[3].xyz, 1.0)).xyz;
            float wide = length(MODEL_MATRIX[0].xyz);
            if (state.w > 0.5) {
                vec3 along = (VIEW_MATRIX * vec4(MODEL_MATRIX[2].xyz, 0.0)).xyz;
                vec3 side = normalize(cross(along, -middle) + vec3(1e-5));
                VERTEX = middle + along * (VERTEX.x + 0.46) + side * VERTEX.y * wide;
            } else {
                float c = cos(state.y), s = sin(state.y);
                VERTEX = middle + vec3(VERTEX.x * c - VERTEX.y * s, VERTEX.x * s + VERTEX.y * c, 0.0) * wide;
            }
            VERTEX *= 1.0 - closer;
            NORMAL = vec3(0.0, 0.0, 1.0);
        }

        void fragment() {
            vec2 cell = vec2(mod(state.x, 4.0), floor(state.x / 4.0));
            float heat = texture(picture, (cell + clamp(UV, 0.01, 0.99)) / vec2(4.0, 2.0)).r * state.z;
            vec3 color = mix(vec3(1.0, 0.2, 0.03), vec3(1.0, 0.5, 0.16), smoothstep(0.08, 0.5, heat));
            color = mix(color, vec3(1.0, 0.86, 0.62), smoothstep(0.55, 1.05, heat));
            ALBEDO = color * heat * (0.75 + 2.1 * heat * heat) * beside_middle(SCREEN_UV, VIEWPORT_SIZE);
        }
        """;

    private static Shader? m_PuffShader;
    private static Shader? m_FlashShader;
    private static ShaderMaterial? m_Explosion;
    private static ShaderMaterial? m_Smoke;
    private static ShaderMaterial? m_Spray;
    private static ShaderMaterial? m_Fountain;
    private static ShaderMaterial? m_OwnSmoke;
    private static ShaderMaterial? m_Flames;
    private static ShaderMaterial? m_Flash;
    private static ShaderMaterial? m_OwnFlash;

    /// <summary>A ball of fire that turns into black smoke.</summary>
    public static ShaderMaterial Explosion => m_Explosion ??= Puffs("explosion", 5, 5, 0.6f, ash: 0.13f);

    public static ShaderMaterial Smoke => m_Smoke ??= Puffs("smoke", 8, 8, 0.4f);

    /// <summary>Water in the air: white all through, without the dark folds of smoke.</summary>
    public static ShaderMaterial Spray => m_Spray ??= CreateSpray();

    /// <summary>Water shoots up in strands and falls back, stands on the water.</summary>
    public static ShaderMaterial Fountain => m_Fountain ??= CreateFountain();

    /// <summary>Of the own barrel: never where the player aims.</summary>
    public static ShaderMaterial OwnSmoke => m_OwnSmoke ??= Puffs("smoke", 8, 8, 0.1f, clear: true);

    /// <summary>Stand on the ground.</summary>
    public static ShaderMaterial Flames => m_Flames ??= Puffs("flames", 8, 4, 0.15f, upright: true);

    /// <summary>4 x 4 moments of burning gas.</summary>
    public static Texture2D Gas => Picture("fireball");

    public static ShaderMaterial Flash => m_Flash ??= CreateFlash(clear: false);

    public static ShaderMaterial OwnFlash => m_OwnFlash ??= CreateFlash(clear: true);

    private static ShaderMaterial Puffs(string picture, int columns, int rows, float softness, bool upright = false, bool clear = false, float ash = 0)
    {
        var material = new ShaderMaterial { Shader = m_PuffShader ??= new Shader { Code = PuffCode } };
        material.SetShaderParameter("picture", Picture(picture));
        material.SetShaderParameter("cells", new Vector2(columns, rows));
        material.SetShaderParameter("softness", softness);
        material.SetShaderParameter("ash", ash);
        material.SetShaderParameter("upright", upright ? 1f : 0f);
        material.SetShaderParameter("clear_middle", clear ? 1f : 0f);
        return material;
    }

    /// <param name="aim">0 from the hip, 1 through the sights: then more of the middle stays free.</param>
    public static void ClearMiddle(float aim)
    {
        OwnFlash.SetShaderParameter("clear_range", new Vector2(0.015f, 0.07f).Lerp(new Vector2(0.03f, 0.13f), aim));
        OwnFlash.SetShaderParameter("closer", 0.25f * (1 - aim));
    }

    private static ShaderMaterial CreateFlash(bool clear)
    {
        var material = new ShaderMaterial { Shader = m_FlashShader ??= new Shader { Code = FlashCode } };
        material.SetShaderParameter("picture", Picture("muzzle"));
        material.SetShaderParameter("clear_middle", clear ? 1f : 0f);
        return material;
    }

    private static ShaderMaterial CreateFountain()
    {
        ShaderMaterial material = Puffs("fountain", 8, 4, 0.15f, upright: true);
        material.SetShaderParameter("root", 0.05f);
        return material;
    }

    private static ShaderMaterial CreateSpray()
    {
        ShaderMaterial material = Puffs("smoke", 8, 8, 0.3f, ash: 0.34f);
        material.SetShaderParameter("ash_moments", new Vector2(-1, -0.5f));
        return material;
    }

    private static Texture2D Picture(string name) => GD.Load<Texture2D>($"res://effects/{name}.png");
}
