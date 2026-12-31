using System;
using System.Collections.Generic;
using Godot;
using SubnetZero.Core;

namespace SubnetZero.Game;

/// <summary>
/// Blades of grass that grow out of the lawns of a map. That is only a picture: they are shorter than a shoe is high, collision and
/// steps know nothing of them. Far away they sink into the ground, whose photograph has the same color.
/// </summary>
public sealed partial class GrassField : Node3D
{
    private const int CardsPerClump = 5;
    private const int NumbersPerClump = 20;
    private const float ChunkSize = 8;

    // Close to the players there are many clumps, beyond the border fewer.
    private const float Spacing = 0.19f;
    private const float FarSpacing = 0.3f;
    // The last clumps are gone at this distance, the first ones this much closer to the eye.
    private const float Reach = 20;
    private const float Thinning = 14;
    // One clump sinks into the ground on its way over this distance.
    private const float Sinking = 3;

    // {0}: more render modes, {1}: defines
    private const string Code = """
        shader_type spatial;
        render_mode blend_mix, depth_draw_opaque, cull_disabled, diffuse_lambert, specular_schlick_ggx{0};

        {1}
        """ + Wind.Code + """

        uniform sampler2D albedo_map : source_color, filter_linear_mipmap_anisotropic, repeat_enable;
        uniform float reach = 20.0;
        uniform float thinning = 14.0;
        uniform float sinking = 3.0;

        varying float level;
        varying vec3 tone;

        void vertex() {
            vec3 root = MODEL_MATRIX[3].xyz;
            float far = distance(root, CAMERA_POSITION_WORLD);
            // One after the other, so there are fewer the further away they are, and no edge wanders along with the eye.
            float end = reach - INSTANCE_CUSTOM.z * thinning;
            float grown = 1.0 - smoothstep(end - sinking, end, far);
            // Those that are left are broader, that covers as much and flickers less.
            float broad = 1.1 + 0.8 * smoothstep(4.0, 15.0, far);
            level = 1.0 - UV.y;
            float phase = dot(root.xz, vec2(1.9, 1.3));
            float gust = 0.55 + 0.45 * sin(TIME * 0.6 - dot(root.xz, vec2(0.11, 0.07)));
            vec3 moved = (MODEL_MATRIX * vec4(VERTEX * vec3(broad, grown, broad) * step(0.001, grown), 1.0)).xyz;
            moved.xz += vec2(sin(TIME * 1.7 + phase), cos(TIME * 1.4 + phase * 0.8)) * 0.012 * gust * level * grown * wind.z;
            moved.xz += blast_wind(root).xz * 0.09 * level * grown;
            VERTEX = (inverse(MODEL_MATRIX) * vec4(moved, 1.0)).xyz;
            // The upper row shows short grass, the lower one long grass.
            UV = vec2(UV.x + INSTANCE_CUSTOM.x, (UV.y + INSTANCE_CUSTOM.y) * 0.5);
            tone = COLOR.rgb;
        }

        void fragment() {
            // Blades are thinner than a pixel after a few steps, a sharper picture and more opacity keep them.
            vec4 blade = texture(albedo_map, UV, -0.7);
            vec2 size = vec2(textureSize(albedo_map, 0));
            vec2 dx = dFdx(UV) * size;
            vec2 dy = dFdy(UV) * size;
            float mip = max(0.0, 0.5 * log2(max(max(dot(dx, dx), dot(dy, dy)), 0.000001)));
            ALPHA = clamp(blade.a * (1.0 + max(mip - 1.0, 0.0) * 0.45), 0.0, 1.0);
            ALPHA_SCISSOR_THRESHOLD = 0.45;
        #ifdef SMOOTH_EDGES
            ALPHA_ANTIALIASING_EDGE = 0.25;
            ALPHA_TEXTURE_COORDINATE = UV * size;
        #endif
            // Little light gets down to the roots. A few steps away only the green of the ground is left, otherwise one sees dark spots.
            vec3 color = blade.rgb * tone * mix(mix(0.55, 1.25, smoothstep(0.0, 0.8, level)), 1.25, smoothstep(1.5, 5.0, length(VERTEX))) * vec3(0.93, 1.0, 0.95);
            ALBEDO = color;
            // Lit like the ground, single blades would flicker between light and dark.
            vec3 up = (VIEW_MATRIX * vec4(0.0, 1.0, 0.0, 0.0)).xyz;
            NORMAL = normalize(up + 0.35 * (FRONT_FACING ? NORMAL : -NORMAL));
            BACKLIGHT = color * vec3(0.9, 0.95, 0.5) * 0.6 * level;
            ROUGHNESS = 0.7;
            SPECULAR = 0.1;
        }
        """;

    private readonly List<MultiMeshInstance3D> m_Chunks = [];

    private Vector3 m_Eye = Vector3.Inf;
    private float m_Share = 1;

    private GrassField() => Name = "Grass";

    /// <summary>Only the two real renderers have the strength for it.</summary>
    public static bool IsPossible => WorldSurface.IsPossible;

    /// <summary>None at level 0, fewer at 1. They are too short to hide anybody.</summary>
    public void SetLevel(int level)
    {
        m_Share = level switch { 0 => 0, 1 => 0.7f, _ => 1 };
        m_Eye = Vector3.Inf;
    }

    public override void _Process(double delta)
    {
        if (GetViewport().GetCamera3D() is not Camera3D camera || camera.GlobalPosition.DistanceSquaredTo(m_Eye) < 0.25f)
        {
            return;
        }

        m_Eye = camera.GlobalPosition;
        foreach (MultiMeshInstance3D chunk in m_Chunks)
        {
            // Up to half a meter of the way is not looked at again.
            Vector3 low = chunk.GlobalPosition;
            float x = MathF.Max(0, MathF.Max(low.X - m_Eye.X, m_Eye.X - low.X - ChunkSize));
            float z = MathF.Max(0, MathF.Max(low.Z - m_Eye.Z, m_Eye.Z - low.Z - ChunkSize));
            float standing = Mathf.Clamp((Reach + 0.5f - MathF.Sqrt((x * x) + (z * z))) / Thinning, 0, 1);
            int count = (int)MathF.Ceiling(chunk.Multimesh.InstanceCount * MathF.Min(standing, m_Share));
            chunk.Visible = count > 0;
            chunk.Multimesh.VisibleInstanceCount = count;
        }
    }

    /// <summary>Everything that takes time, without touching the scene. Another thread may do that.</summary>
    /// <param name="plan">Left half: length in red, height of the ground in green and blue (-32 to 32 m). Right half: color of the ground.</param>
    /// <param name="inside">Half the size of the part where players walk.</param>
    public static List<(Vector2I Chunk, float[] Clumps)> Sow(MapLawn lawn, Image plan, Vector2 inside)
    {
        int size = plan.GetHeight();
        plan.Convert(Image.Format.Rgb8);
        byte[] pixels = plan.GetData();
        float cell = lawn.Reach * 2 / size;
        var random = new Random(7);
        var chunks = new Dictionary<Vector2I, List<float>>();
        var places = new List<(float X, float Z)>();
        for (float spacing = Spacing; spacing <= FarSpacing; spacing += FarSpacing - Spacing)
        {
            for (float z = -lawn.Reach; z < lawn.Reach; z += spacing)
            {
                for (float x = -lawn.Reach; x < lawn.Reach; x += spacing)
                {
                    bool isInside = MathF.Abs(x) < inside.X && MathF.Abs(z) < inside.Y;
                    if (isInside == (spacing == Spacing))
                    {
                        places.Add((x + (random.NextSingle() * spacing), z + (random.NextSingle() * spacing)));
                    }
                }
            }
        }

        // In any order, so that the first half of a chunk covers all of it.
        random.Shuffle(System.Runtime.InteropServices.CollectionsMarshal.AsSpan(places));
        foreach ((float x, float z) in places)
        {
            int column = (int)((x + lawn.Reach) / cell);
            int row = (int)((z + lawn.Reach) / cell);
            if (column < 0 || row < 0 || column >= size || row >= size)
            {
                continue;
            }

            int left = ((row * size * 2) + column) * 3;
            int right = left + (size * 3);
            float length = pixels[left] / 255f;
            if (length < 0.02f)
            {
                continue;
            }

            float y = (((pixels[left + 1] << 8) + pixels[left + 2]) / 65535f * 64) - 32;
            bool isLong = length > 0.56f;
            float high = length * MapLawn.Longest * (0.75f + (0.4f * random.NextSingle()));
            float wide = 0.85f + (0.4f * random.NextSingle());
            float turn = random.NextSingle() * MathF.Tau;
            (float sin, float cos) = MathF.SinCos(turn);
            // Some patches are a little drier, neighbours look alike.
            float dry = (0.5f + (0.5f * MathF.Sin((x * 0.9f) + (2 * MathF.Sin(z * 0.6f))) * MathF.Sin((z * 1.1f) - (x * 0.35f)))) * 0.12f;
            float shade = 0.86f + (0.28f * random.NextSingle());
            float Tone(int channel) => pixels[right + channel] / 255f * (pixels[right + channel] / 255f) * 2 * shade;
            var chunk = new Vector2I((int)MathF.Floor(x / ChunkSize), (int)MathF.Floor(z / ChunkSize));
            if (!chunks.TryGetValue(chunk, out List<float>? clumps))
            {
                chunks[chunk] = clumps = [];
            }

            // The rows of the transform, the color and two numbers of its own
            clumps.AddRange([
                cos * wide, 0, sin * wide, x - (chunk.X * ChunkSize),
                0, high, 0, y,
                -sin * wide, 0, cos * wide, z - (chunk.Y * ChunkSize),
                Tone(0) * (1 + dry), Tone(1), Tone(2) * (1 - dry), 1,
                random.NextSingle(), isLong ? 1 : 0, 0, 0,
            ]);
        }

        var result = new List<(Vector2I, float[])>();
        foreach ((Vector2I chunk, List<float> clumps) in chunks)
        {
            // Its place in the row, so that those at the end sink first and need not be drawn any more.
            int count = clumps.Count / NumbersPerClump;
            for (int i = 0; i < count; i++)
            {
                clumps[(i * NumbersPerClump) + 18] = i / (float)count;
            }

            result.Add((chunk, [.. clumps]));
        }

        return result;
    }

    /// <summary>For <see cref="ShaderPrograms"/>.</summary>
    public static IEnumerable<string> Programs => [Program];

    private static string Program => RenderingServer.GetCurrentRenderingMethod() != "gl_compatibility"
        ? Code.Replace("{0}", ", alpha_to_coverage").Replace("{1}", "#define SMOOTH_EDGES\n") : Code.Replace("{0}", "").Replace("{1}", "");

    public static GrassField Create(List<(Vector2I Chunk, float[] Clumps)> sown, Texture2D? blades)
    {
        var field = new GrassField();
        var material = new ShaderMaterial
        {
            ResourceName = "grass",
            Shader = ShaderPrograms.Get(Program),
        };
        material.SetShaderParameter("albedo_map", blades!);
        material.SetShaderParameter("reach", Reach);
        material.SetShaderParameter("thinning", Thinning);
        material.SetShaderParameter("sinking", Sinking);
        ArrayMesh clump = CreateClump();
        clump.SurfaceSetMaterial(0, material);
        foreach ((Vector2I chunk, float[] clumps) in sown)
        {
            var mesh = new MultiMesh { TransformFormat = MultiMesh.TransformFormatEnum.Transform3D, UseColors = true, UseCustomData = true, Mesh = clump, InstanceCount = clumps.Length / NumbersPerClump };
            mesh.Buffer = clumps;
            var instance = new MultiMeshInstance3D
            {
                Multimesh = mesh,
                Position = new Vector3(chunk.X * ChunkSize, 0, chunk.Y * ChunkSize),
                CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
                GIMode = GeometryInstance3D.GIModeEnum.Disabled,
                VisibilityRangeEnd = Reach + ChunkSize,
            };
            field.m_Chunks.Add(instance);
            field.AddChild(instance);
        }

        return field;
    }

    /// <summary>Some cards that cross each other and lean outwards, 1 m high. Every one shows another part of the picture.</summary>
    private static ArrayMesh CreateClump()
    {
        var points = new List<Vector3>();
        var normals = new List<Vector3>();
        var places = new List<Vector2>();
        var order = new List<int>();
        for (int i = 0; i < CardsPerClump; i++)
        {
            // Scattered, otherwise one sees every clump as a row or a star.
            float turn = i * 2.4f;
            float away = 0.095f * MathF.Sqrt(i / (float)CardsPerClump);
            var along = new Vector3(MathF.Cos(turn * 1.7f), 0, MathF.Sin(turn * 1.7f));
            var out_ = new Vector3(-along.Z, 0, along.X);
            const float half = 0.09f;
            Vector3 foot = new Vector3(MathF.Cos(turn), 0, MathF.Sin(turn)) * away;
            Vector3 tip = foot + (out_ * 0.045f) + Vector3.Up;
            float u = i * 0.23f;
            int first = points.Count;
            points.AddRange([foot - (along * half), foot + (along * half), tip + (along * half), tip - (along * half)]);
            normals.AddRange([out_, out_, out_, out_]);
            places.AddRange([new(u, 1), new(u + 0.3f, 1), new(u + 0.3f, 0), new(u, 0)]);
            order.AddRange([first, first + 1, first + 2, first, first + 2, first + 3]);
        }

        var arrays = new Godot.Collections.Array();
        arrays.Resize((int)Mesh.ArrayType.Max);
        arrays[(int)Mesh.ArrayType.Vertex] = points.ToArray();
        arrays[(int)Mesh.ArrayType.Normal] = normals.ToArray();
        arrays[(int)Mesh.ArrayType.TexUV] = places.ToArray();
        arrays[(int)Mesh.ArrayType.Index] = order.ToArray();
        var mesh = new ArrayMesh();
        mesh.AddSurfaceFromArrays(Mesh.PrimitiveType.Triangles, arrays);
        return mesh;
    }
}
