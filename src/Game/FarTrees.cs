using System.Collections.Generic;
using Godot;
using SubnetZero.Core;

namespace SubnetZero.Game;

/// <summary>
/// The trees on the hills around a map: pictures of real trees that always face the eye. Everyone was taken from eight sides, so a tree
/// turns while one walks past it. They hold the directions of their leaves too, so the sun of the map lights them.
/// </summary>
public static class FarTrees
{
    private const int NumbersPerTree = 20;

    // {0}: more render modes, {1}: defines
    private const string Code = """
        shader_type spatial;
        render_mode blend_mix, depth_draw_opaque, cull_disabled, diffuse_lambert, specular_disabled, shadows_disabled{0};

        {1}
        uniform sampler2D albedo_map : source_color, filter_linear_mipmap, repeat_disable;
        uniform sampler2D normal_map : filter_linear_mipmap, repeat_disable;
        // Kinds of trees, one row for each
        uniform float rows = 1.0;

        const float VIEWS = 8.0;

        varying flat vec3 tint;
        varying flat vec3 right;
        varying flat vec3 upwards;
        varying flat vec3 toward;
        varying flat vec2 cell;
        varying flat vec2 next;
        varying flat float share;

        void vertex() {
            vec3 root = MODEL_MATRIX[3].xyz;
            float size = length(MODEL_MATRIX[1].xyz);
            vec3 eye = CAMERA_POSITION_WORLD - root;
            toward = normalize(vec3(eye.x, 0.0, eye.z) + vec3(0.0, 0.0, 0.001));
            right = vec3(toward.z, 0.0, -toward.x);
            // Seen from above it leans back a little, otherwise it would be flat.
            vec3 way = normalize(eye);
            upwards = normalize(mix(vec3(0.0, 1.0, 0.0), normalize(vec3(0.0, 1.0, 0.0) - way * way.y), 0.85));

            // Which of the pictures one sees from here
            float view = fract((atan(toward.x, toward.z) - INSTANCE_CUSTOM.y) / 6.2831853 + 1.0) * VIEWS;
            cell = vec2(floor(view), INSTANCE_CUSTOM.x);
            next = vec2(mod(cell.x + 1.0, VIEWS), cell.y);
            share = smoothstep(0.35, 0.65, fract(view));
            tint = COLOR.rgb;
            vec3 corner = root + (right * VERTEX.x + upwards * VERTEX.y) * size;
            VERTEX = (inverse(MODEL_MATRIX) * vec4(corner, 1.0)).xyz;
        }

        vec4 look(sampler2D sheet, vec2 uv) {
            vec2 one = 1.0 / vec2(VIEWS, rows);
            return mix(texture(sheet, (cell + uv) * one), texture(sheet, (next + uv) * one), share);
        }

        void fragment() {
            vec4 picture = look(albedo_map, UV);
            vec3 more = look(normal_map, UV).rgb;
            vec2 slope = more.rg * 2.0 - 1.0;
            vec2 size = vec2(textureSize(albedo_map, 0)) / vec2(VIEWS, rows);
            vec2 dx = dFdx(UV) * size;
            vec2 dy = dFdy(UV) * size;
            float mip = max(0.0, 0.5 * log2(max(max(dot(dx, dx), dot(dy, dy)), 0.000001)));
            // Leaves are thinner than a pixel out there, more opacity keeps the crown together.
            ALPHA = clamp(picture.a * (1.0 + mip * 0.12), 0.0, 1.0);
            ALPHA_SCISSOR_THRESHOLD = 0.4;
        #ifdef SMOOTH_EDGES
            ALPHA_ANTIALIASING_EDGE = 0.3;
            ALPHA_TEXTURE_COORDINATE = UV * size;
        #endif
            // The picture is stored darker, so that bright leaves fit into it.
            vec3 color = picture.rgb * 2.6 * tint;
            // Deep in the crown it is dark.
            float open = more.b;
            ALBEDO = color * mix(0.22, 1.15, smoothstep(0.15, 0.95, open));
            AO = mix(0.3, 1.0, open);
            vec3 out_side = right * slope.x + upwards * slope.y + toward * sqrt(max(0.05, 1.0 - dot(slope, slope)));
            // Most light comes from the sky, and it reaches the upper side of all leaves.
            NORMAL = normalize((VIEW_MATRIX * vec4(out_side + vec3(0.0, 0.45, 0.0), 0.0)).xyz);
            BACKLIGHT = color * vec3(0.8, 0.9, 0.4) * 0.35 * open;
            ROUGHNESS = 1.0;
        }
        """;

    private static Shader? m_Shader;

    /// <summary>For <see cref="ShaderPrograms"/>.</summary>
    public static System.Collections.Generic.IEnumerable<string> Programs => [Program];

    private static string Program => RenderingServer.GetCurrentRenderingMethod() != "gl_compatibility"
        ? Code.Replace("{0}", ", alpha_to_coverage").Replace("{1}", "#define SMOOTH_EDGES\n") : Code.Replace("{0}", "").Replace("{1}", "");

    public static MultiMeshInstance3D Create(MapForest forest, Texture2D? albedo, Texture2D? normal)
    {
        if (m_Shader is null)
        {
            m_Shader = ShaderPrograms.Get(Program);
        }

        var material = new ShaderMaterial { ResourceName = "far trees", Shader = m_Shader };
        material.SetShaderParameter("albedo_map", albedo!);
        material.SetShaderParameter("normal_map", normal!);
        material.SetShaderParameter("rows", albedo is null ? 1 : Mathf.Max(1, Mathf.Round(albedo.GetHeight() * 8f / albedo.GetWidth())));
        // Its corners go around the root while it turns to the eye.
        var card = new QuadMesh { Size = Vector2.One, CenterOffset = new Vector3(0, 0.5f, 0), Material = material, CustomAabb = new Godot.Aabb(-0.7f, -0.3f, -0.7f, 1.4f, 1.4f, 1.4f) };
        var numbers = new List<float>(forest.Trees.Count * NumbersPerTree);
        foreach (MapTree tree in forest.Trees)
        {
            Color tint = Color.FromHtml(tree.Tint).SrgbToLinear();
            // The rows of the transform, the color and two numbers of its own
            numbers.AddRange([tree.Size, 0, 0, tree.Position.X, 0, tree.Size, 0, tree.Position.Y, 0, 0, tree.Size, tree.Position.Z, tint.R, tint.G, tint.B, 1, tree.Kind, tree.Yaw, 0, 0]);
        }

        return new MultiMeshInstance3D
        {
            Name = "FarTrees",
            Multimesh = new MultiMesh { TransformFormat = MultiMesh.TransformFormatEnum.Transform3D, UseColors = true, UseCustomData = true, Mesh = card, InstanceCount = forest.Trees.Count, Buffer = [.. numbers] },
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
            GIMode = GeometryInstance3D.GIModeEnum.Disabled,
        };
    }
}
