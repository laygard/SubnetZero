using System.Collections.Generic;
using Godot;

namespace SubnetZero.Game;

/// <summary>
/// Leaves and blades of grass of map models: the sun shines through them, and the wind moves them a little. That is only a
/// picture. The collision knows nothing of it, and it moves so little that nobody becomes visible or hidden by it.
/// </summary>
public static class Foliage
{
    /// <summary>Pictures of twigs, cut out by their transparency.</summary>
    public const string Leaves = "leaves";

    /// <summary>Blades without a picture, such as grass and palms. Their second texture coordinate says how far they swing.</summary>
    public const string Fronds = "fronds";

    /// <summary>Whole small plants with a picture, such as weeds. The higher a leaf, the further it swings.</summary>
    public const string Weeds = "weeds";

    // {0}: more render modes, {1}: defines
    private const string Code = """
        shader_type spatial;
        render_mode blend_mix, depth_draw_opaque, cull_disabled, diffuse_lambert, specular_schlick_ggx{0};

        {1}
        """ + Wind.Code + """

        #ifdef PICTURE
        uniform sampler2D albedo_map : source_color, filter_linear_mipmap_anisotropic, repeat_disable;
        #endif
        #ifdef RELIEF
        uniform sampler2D normal_map : hint_normal, filter_linear_mipmap_anisotropic, repeat_disable;
        #endif
        // Largest way of a tip in meters
        uniform float swing = 0.03;
        uniform float through = 0.42;

        varying vec3 facing;
        varying vec3 place;

        void vertex() {
            place = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xyz;
            facing = mat3(MODEL_MATRIX) * NORMAL;
        #ifdef WEEDS
            // Lit mostly from above like the ground around them, single leaves would flicker between light and dark.
            facing = normalize(facing) + vec3(0.0, 1.2, 0.0);
            float loose = clamp(VERTEX.y * 3.0, 0.0, 1.0);
            float phase = dot(place, vec3(2.9, 1.4, 2.3));
        #elif defined(PICTURE)
            // The sheet has two rows, and every twig grows from the lower edge of its picture upwards.
            float loose = 1.0 - fract(UV.y * 2.0);
            float phase = dot(place, vec3(0.9, 0.4, 0.7));
        #else
            float loose = clamp(UV.y, 0.0, 1.0);
            float phase = dot(place, vec3(0.6, 0.0, 0.8)) + UV.x * 6.28;
        #endif
            // Gusts wander over the map, every twig answers with its own small tremble.
            float gust = 0.55 + 0.45 * sin(TIME * 0.6 - dot(place.xz, vec2(0.11, 0.07)));
            vec3 sway = vec3(sin(TIME * 1.3 + phase), 0.35 * sin(TIME * 1.9 + phase * 1.7), cos(TIME * 1.1 + phase * 0.8));
            vec3 tremble = vec3(sin(TIME * 5.3 + phase * 5.0), sin(TIME * 6.1 + phase * 7.0), cos(TIME * 4.7 + phase * 6.0));
            VERTEX += (sway * 0.7 + tremble * 0.3) * gust * swing * loose * wind.z;
            VERTEX += to_model(blast_wind(place), MODEL_MATRIX) * swing * 6.0 * loose;
        #ifdef RELIEF
            // Every picture has four corners of its own, one after the other. Some of them nobody misses: every second one in the
            // shadow, and a few of those that lie behind each other in a crown further away.
            float luck = fract(float(VERTEX_ID / 4) * 0.618034);
            float away = distance(place, MAIN_CAM_INV_VIEW_MATRIX[3].xyz);
            float spare = 0.3 * smoothstep(10.0, 28.0, away) * (1.0 - smoothstep(60.0, 75.0, away));
            if (IN_SHADOW_PASS) {
                spare = away > 70.0 ? 1.0 : SHADOW_SPARE;
            }
            if (luck < spare) {
                // Not a number: the triangle is not drawn at all.
                VERTEX = vec3(uintBitsToFloat(0x7fc00000u));
            }
        #endif
        #ifdef HIDDEN
            POSITION = vec4(2.0, 2.0, 2.0, 1.0);
        #endif
        }

        void fragment() {
            vec3 color = COLOR.rgb;
        #ifdef PICTURE
        #ifdef RELIEF
            // A sharper picture for the outline, otherwise the sky between the leaves closes from afar and every twig becomes one lump.
            vec4 twig = texture(albedo_map, UV, -1.0);
        #else
            vec4 twig = texture(albedo_map, UV);
        #endif
            color *= twig.rgb;
            // Smaller pictures far away lose their thin parts. More opacity gives the crown back its weight.
            vec2 size = vec2(textureSize(albedo_map, 0));
            vec2 dx = dFdx(UV) * size;
            vec2 dy = dFdy(UV) * size;
            float level = max(0.0, 0.5 * log2(max(max(dot(dx, dx), dot(dy, dy)), 0.000001)));
        #ifdef RELIEF
            // Seen from the side a picture is only a long dark spike, so it disappears before.
            float open = abs(dot(normalize(cross(dFdx(VERTEX), dFdy(VERTEX))), VIEW));
            ALPHA = clamp(twig.a * (1.0 + max(level - 1.0, 0.0) * 0.12), 0.0, 1.0) * smoothstep(0.05, 0.2, open);
        #else
            ALPHA = clamp(twig.a * (1.0 + level * 0.25), 0.0, 1.0);
        #endif
            ALPHA_SCISSOR_THRESHOLD = 0.4;
        #ifdef SMOOTH_EDGES
            ALPHA_ANTIALIASING_EDGE = 0.25;
            ALPHA_TEXTURE_COORDINATE = UV * size;
        #endif
        #endif
            // No two trees have quite the same green.
            float shade = sin(place.x * 0.31 + place.z * 0.17) * sin(place.z * 0.23 - place.x * 0.11);
            color *= vec3(1.0 + 0.07 * shade, 1.0 + 0.02 * shade, 1.0 - 0.07 * shade);
            ALBEDO = color;
            // Both sides use the normal of the crown. Turned around at the back, every second twig would be dark.
            vec3 crown = normalize((VIEW_MATRIX * vec4(normalize(facing), 0.0)).xyz);
        #ifdef RELIEF
            // Every leaf of the picture is turned its own way and catches the light alone. Models have no tangents, so they come
            // from how the picture lies on the screen.
            if (!IN_SHADOW_PASS) {
                vec3 along_x = dFdx(VERTEX);
                vec3 along_y = dFdy(VERTEX);
                vec2 uv_x = dFdx(UV);
                vec2 uv_y = dFdy(UV);
                // From further away nobody sees it, and the crown looks calmer.
                float near = 1.0 - smoothstep(8.0, 14.0, length(VERTEX));
                if (near > 0.0) {
                    vec2 lean = textureGrad(normal_map, UV, uv_x, uv_y).xy * 2.0 - 1.0;
                    float turned = sign(uv_x.x * uv_y.y - uv_x.y * uv_y.x);
                    vec3 right = (along_x * uv_y.y - along_y * uv_x.y) * turned;
                    vec3 down = (along_y * uv_x.x - along_x * uv_y.x) * turned;
                    right /= max(length(right), 0.0000001);
                    down /= max(length(down), 0.0000001);
                    crown = normalize(crown + (right * lean.x - down * lean.y) * 0.75 * near);
                }
            }
        #endif
            // Leaves behind the crown face away from the eye. The sun would shine on them as flat as on a mirror, they would be white.
            NORMAL = normalize(crown + VIEW * max(0.0, 0.3 - dot(crown, VIEW)));
            BACKLIGHT = color * vec3(0.9, 0.94, 0.62) * through;
            ROUGHNESS = 0.72;
            SPECULAR = 0.05;
        #ifdef RELIEF
            ROUGHNESS = 0.6;
            // Only from the front. At a flat angle every leaf would mirror the sun and the crown would be white.
            SPECULAR = 0.25 * smoothstep(0.35, 0.8, dot(NORMAL, VIEW));
        #endif
        }
        """;

    /// <summary>Models are prepared by several threads at once while a map loads, so nobody touches this without the lock.</summary>
    private static readonly Dictionary<(bool Picture, bool Weeds, bool Relief), Shader> m_Shaders = [];
    private static readonly System.Threading.Lock m_ShadersLock = new();
    private static readonly ThreadShared m_ShadersHeld = new();

    public static bool Knows(string name) => name is Leaves or Fronds or Weeds;

    /// <param name="twigs">Picture of the leaves.</param>
    /// <param name="relief">Normals of the single leaves on it, or null.</param>
    public static ShaderMaterial Create(string name, Texture2D? twigs, Texture2D? relief = null)
    {
        if (AutoTest.Switch("--plain-leaves"))
        {
            relief = null;
        }

        // Without a picture everything would be a white rectangle, blades are drawn as they are.
        bool weeds = name == Weeds;
        bool picture = name != Fronds && twigs is not null;
        var material = new ShaderMaterial { ResourceName = name, Shader = ShaderFor(picture, weeds, picture && relief is not null) };
        if (picture)
        {
            material.SetShaderParameter("albedo_map", twigs!);
            if (relief is not null)
            {
                material.SetShaderParameter("normal_map", relief);
            }
        }

        material.SetShaderParameter("swing", weeds ? 0.012f : picture ? 0.03f : 0.045f);
        return material;
    }

    private static Shader ShaderFor(bool picture, bool weeds, bool relief)
    {
        lock (m_ShadersLock)
        {
            if (!m_Shaders.TryGetValue((picture, weeds, relief), out Shader? shader))
            {
                // Smooth edges come from the samples of MSAA, which only the two real renderers mix by opacity.
                bool smooth = picture && RenderingServer.GetCurrentRenderingMethod() != "gl_compatibility";
                string spare = AutoTest.Switch("--no-leaf-shadows") ? "1.0" : "0.5";
                string defines = (picture ? "#define PICTURE\n" : "") + (weeds ? "#define WEEDS\n" : "") + (relief ? $"#define RELIEF\n#define SHADOW_SPARE {spare}\n" : "") + (AutoTest.Switch("--no-leaves") ? "#define HIDDEN\n" : "") + (smooth ? "#define SMOOTH_EDGES\n" : "");
                m_Shaders[(picture, weeds, relief)] = shader = m_ShadersHeld.Hold(new Shader { Code = Code.Replace("{0}", smooth ? ", alpha_to_coverage" : "").Replace("{1}", defines) });
            }

            return shader;
        }
    }
}
