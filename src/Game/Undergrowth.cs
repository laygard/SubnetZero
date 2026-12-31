using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using SubnetZero.Core;

namespace SubnetZero.Game;

/// <summary>
/// What wind and time bring to a street: fallen leaves and small stones that gather along the walls, grass in the joints, and ivy that climbs
/// up a house. Only a picture. Everything on the ground is lower than a shoe, and ivy lies flat on its wall, so nobody can hide in it.
/// </summary>
public sealed partial class Undergrowth : Node3D
{
    private const float ChunkSize = 12;
    private const float Reach = 26;
    private const int NumbersPerPiece = 16;
    private const int MostPieces = 60000;

    private const string Code = """
        shader_type spatial;
        render_mode blend_mix, depth_draw_opaque, cull_disabled, diffuse_lambert, specular_schlick_ggx;

        // See RayLight
        #define CROWDED leaf

        """ + Wind.Code + """
        // How far away the last piece disappears, 0 for never
        uniform float reach = 0.0;
        // 0 for stones, 1 for leaves
        uniform float leaf = 1.0;
        // Meters that a leaf on a wall trembles
        uniform float swing = 0.0;

        varying vec3 tone;
        varying float rim;

        void vertex() {
            vec3 root = MODEL_MATRIX[3].xyz;
            float grown = 1.0;
            if (reach > 0.0) {
                // One after the other, small ones first, so no edge wanders along with the eye.
                float end = reach * (0.45 + 0.55 * COLOR.a);
                grown = 1.0 - smoothstep(end - 4.0, end, distance(root, CAMERA_POSITION_WORLD));
            }
            VERTEX *= grown;
            if (swing > 0.0) {
                float phase = dot(root, vec3(2.9, 1.4, 2.3));
                float gust = 0.55 + 0.45 * sin(TIME * 0.6 - dot(root.xz, vec2(0.11, 0.07)));
                vec3 sway = vec3(sin(TIME * 2.3 + phase), sin(TIME * 3.1 + phase * 1.7), cos(TIME * 2.7 + phase)) * gust * swing * wind.z;
                VERTEX += to_model(sway + blast_wind(root) * swing * 4.0, MODEL_MATRIX) * UV.y;
            }
            tone = COLOR.rgb;
            rim = UV.x;
        }

        void fragment() {
            vec3 color = tone * mix(1.0, 0.78 + 0.44 * rim, leaf);
            ALBEDO = color;
            NORMAL = FRONT_FACING ? NORMAL : -NORMAL;
            ROUGHNESS = mix(0.9, 0.55, leaf);
            SPECULAR = 0.3;
            BACKLIGHT = color * vec3(1.0, 0.95, 0.5) * 0.7 * leaf;
        }
        """;

    /// <summary>For <see cref="ShaderPrograms"/>.</summary>
    public static IEnumerable<string> Programs => [Code];

    public enum Piece
    {
        Leaf,
        Stone,
        Blades,
    }

    private Undergrowth() => Name = "Undergrowth";

    /// <summary>Only the two real renderers have the strength for it.</summary>
    public static bool IsPossible => WorldSurface.IsPossible;

    /// <summary>Where everything grows and lies, sixteen numbers for each piece.</summary>
    public sealed record Plan(IReadOnlyList<Litter> Ground, IReadOnlyList<Ivy> Walls);

    /// <summary>What lies on one square of the ground.</summary>
    public readonly record struct Litter(Piece Piece, Vector2I Chunk, float[] Numbers);

    /// <summary>One plant on a wall, the corners of its stems lie three by three.</summary>
    public readonly record struct Ivy(MapClimber Climber, float[] Leaves, Vector3[] Stems);

    /// <summary>Takes about a second, so it runs in the background. Null if nothing grows there.</summary>
    public static Plan? PlanFor(GameMap map, RainCover cover) =>
        !IsPossible || (map.Growth.Litter <= 0 && map.Growth.Climbers.Count == 0) ? null : new Plan(map.Growth.Litter > 0 ? Scatter(map, cover) : [], [.. map.Growth.Climbers.Select(Climb)]);

    public static Undergrowth Create(Plan plan)
    {
        var result = new Undergrowth();
        foreach (Litter litter in plan.Ground)
        {
            MultiMeshInstance3D view = result.Show(MeshOf(litter.Piece), litter.Numbers, new Vector3(litter.Chunk.X, 0, litter.Chunk.Y) * ChunkSize);
            // Counted from the middle of the square, its corners are a bit further away.
            view.VisibilityRangeEnd = Reach + (ChunkSize * 0.75f);
        }

        foreach (Ivy ivy in plan.Walls)
        {
            result.Hang(ivy);
        }

        return result;
    }

    private static List<Litter> Scatter(GameMap map, RainCover cover)
    {
        const float cell = 0.5f;
        var random = new Random(11);
        (float Ground, float Near)[] around = cover.Surroundings();
        var chunks = new Dictionary<(Piece, Vector2I), List<float>>();
        float highest = float.NegativeInfinity;
        foreach (SpawnPoint spawn in map.Spawns)
        {
            highest = MathF.Max(highest, spawn.Position.Y + 1.5f);
        }

        int left = MostPieces;
        for (float z = cover.Min.Y; z < cover.Min.Y + (cover.Depth * cover.Cell); z += cell)
        {
            for (float x = cover.Min.X; x < cover.Min.X + (cover.Width * cover.Cell); x += cell)
            {
                int column = Math.Min(cover.Width - 1, (int)((x - cover.Min.X) / cover.Cell)), row = Math.Min(cover.Depth - 1, (int)((z - cover.Min.Y) / cover.Cell));
                (float ground, float near) = around[(row * cover.Width) + column];
                if (ground > highest || ground < -20)
                {
                    continue;
                }

                // The wind sweeps the middle of a street and leaves everything in heaps along the walls.
                float heap = Heap(x, z), corner = MathF.Min(1, near * 2.2f);
                float share = map.Growth.Litter * cell * cell;
                Drop(Piece.Leaf, share * (2.2f * heap + (48 * corner * heap * heap)));
                Drop(Piece.Stone, share * (1.2f + (9 * corner)));
                Drop(Piece.Blades, share * 20 * corner * (1 - heap));

                void Drop(Piece piece, float amount)
                {
                    int count = (int)amount + (random.NextSingle() < amount - (int)amount ? 1 : 0);
                    for (int i = 0; i < count && left > 0; i++)
                    {
                        var at = new System.Numerics.Vector3(x + (random.NextSingle() * cell), ground + 1.3f, z + (random.NextSingle() * cell));
                        // Not inside of walls, not on top of crates and not in rooms
                        if (map.FirstHit(at, -System.Numerics.Vector3.UnitY, 2) is not (float down, System.Numerics.Vector3 normal) || normal.Y < 0.9f || down < 0.9f || !IsOutside(map, cover, at with { Y = at.Y - down }))
                        {
                            continue;
                        }

                        left--;
                        Add(chunks, piece, new Vector3(at.X, at.Y - down, at.Z), random);
                    }
                }
            }
        }

        return [.. chunks.Select(entry => new Litter(entry.Key.Item1, entry.Key.Item2, [.. entry.Value]))];
    }

    /// <summary>The wind carries leaves a step below an awning or through a door, but nobody lets them lie in a room, even with a hole in its roof.</summary>
    private static bool IsOutside(GameMap map, RainCover cover, System.Numerics.Vector3 at)
    {
        const float step = 0.9f, sill = 0.3f;
        return IsFree(at) || IsBlownFrom(System.Numerics.Vector3.UnitX) || IsBlownFrom(-System.Numerics.Vector3.UnitX)
            || IsBlownFrom(System.Numerics.Vector3.UnitZ) || IsBlownFrom(-System.Numerics.Vector3.UnitZ);

        bool IsFree(System.Numerics.Vector3 place) => cover.IsOpen(place) && !cover.IsRoom(map, place);

        // Not through a wall, and not over the sill of a window
        bool IsBlownFrom(System.Numerics.Vector3 side) => IsFree(at + (side * step)) && map.FirstHit(at + (System.Numerics.Vector3.UnitY * sill), side, step) is null;
    }

    /// <summary>0 to 1, in soft patches of about two meters.</summary>
    private static float Heap(float x, float z) => 0.5f + (0.5f * MathF.Sin((x * 1.7f) + (2 * MathF.Sin(z * 0.9f))) * MathF.Sin((z * 1.5f) - (x * 0.6f)));

    private static readonly Color[] m_LeafColors = [new("#8a5a22"), new("#a8742c"), new("#6b4420"), new("#93702f"), new("#7c3d1c"), new("#6f6a2c"), new("#b98f45")];
    private static readonly Color[] m_StoneColors = [new("#8d8272"), new("#a3967f"), new("#6f675c"), new("#94785a")];
    private static readonly Color[] m_BladeColors = [new("#5d6b2c"), new("#6f7a35"), new("#4b5a26"), new("#8a8448")];

    private static void Add(Dictionary<(Piece, Vector2I), List<float>> chunks, Piece piece, Vector3 at, Random random)
    {
        float Any(float from, float to) => from + ((to - from) * random.NextSingle());
        float turn = Any(0, MathF.Tau);
        (Vector3 size, float lean, Color[] colors) = piece switch
        {
            Piece.Leaf => (Vector3.One * Any(0.04f, 0.095f), Any(-0.35f, 0.35f), m_LeafColors),
            Piece.Stone => (new Vector3(Any(0.6f, 1.2f), Any(0.45f, 0.8f), 1) * (0.006f + (0.022f * MathF.Pow(random.NextSingle(), 3))), 0, m_StoneColors),
            _ => (new Vector3(1, Any(0.6f, 1.3f), 1) * Any(0.05f, 0.1f), 0, m_BladeColors),
        };
        Basis basis = new Basis(Vector3.Up, turn) * new Basis(Vector3.Right, lean) * Basis.FromScale(size);
        var chunk = new Vector2I((int)MathF.Floor(at.X / ChunkSize), (int)MathF.Floor(at.Z / ChunkSize));
        if (!chunks.TryGetValue((piece, chunk), out List<float>? numbers))
        {
            chunks[(piece, chunk)] = numbers = [];
        }

        Color color = colors[random.Next(colors.Length)].SrgbToLinear() * Any(0.7f, 1.2f);
        at.Y += piece == Piece.Leaf ? 0.006f + (MathF.Abs(lean) * size.X * 0.4f) : 0;
        Write(numbers, basis, at - new Vector3(chunk.X * ChunkSize, 0, chunk.Y * ChunkSize), color, random.NextSingle());
    }

    private static void Write(List<float> numbers, Basis basis, Vector3 at, Color color, float luck) => numbers.AddRange([
        basis.Column0.X, basis.Column1.X, basis.Column2.X, at.X,
        basis.Column0.Y, basis.Column1.Y, basis.Column2.Y, at.Y,
        basis.Column0.Z, basis.Column1.Z, basis.Column2.Z, at.Z,
        color.R, color.G, color.B, luck,
    ]);

    private MultiMeshInstance3D Show(Mesh mesh, float[] numbers, Vector3 place)
    {
        var pieces = new MultiMesh { TransformFormat = MultiMesh.TransformFormatEnum.Transform3D, UseColors = true, Mesh = mesh, InstanceCount = numbers.Length / NumbersPerPiece };
        pieces.Buffer = numbers;
        var view = new MultiMeshInstance3D { Multimesh = pieces, Position = place, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off, GIMode = GeometryInstance3D.GIModeEnum.Disabled };
        AddChild(view);
        return view;
    }

    // ---------- Ivy ----------

    private const float StemStep = 0.05f;

    /// <summary>In meters. Beyond that a leaf is a few pixels wide.</summary>
    private const float NearIvy = 14;

    /// <summary>In meters, how far a leaf moves in the wind.</summary>
    private const float Tremble = 0.006f;

    private static readonly Color[] m_IvyColors = [new("#2f4a1c"), new("#3a5722"), new("#28401a"), new("#4b6a2a"), new("#5b7431"), new("#6b5a26")];

    /// <summary>Stems wander up the wall, split, and carry leaves on both sides.</summary>
    private static Ivy Climb(MapClimber climber)
    {
        var random = new Random(climber.Seed);
        float Any(float from, float to) => from + ((to - from) * random.NextSingle());
        var outward = new Vector3(-MathF.Sin(climber.Yaw), 0, -MathF.Cos(climber.Yaw));
        Vector3 along = Vector3.Up.Cross(outward);
        var leaves = new List<float>();
        var stems = new List<Vector3>();
        var ways = new Stack<(Vector2 At, float Angle, float Left)>();
        int count = Math.Max(2, (int)(climber.Width * 7));
        for (int i = 0; i < count; i++)
        {
            ways.Push((new Vector2(Any(-0.22f, 0.22f) * climber.Width, 0), Any(-0.5f, 0.5f), climber.Height * Any(0.45f, 1.25f)));
        }

        const int most = 9000;
        while (ways.Count > 0 && leaves.Count / NumbersPerPiece < most)
        {
            (Vector2 at, float angle, float left) = ways.Pop();
            for (; left > 0; left -= StemStep)
            {
                angle = Mathf.Clamp((angle * 0.96f) + Any(-0.28f, 0.28f), -1.5f, 1.5f);
                Vector2 before = at;
                at += new Vector2(MathF.Sin(angle), MathF.Cos(angle)) * StemStep;
                float high = at.Y / climber.Height;
                // Broadest at two thirds of its height
                float half = climber.Width * 0.5f * (0.4f + (0.75f * MathF.Sin(MathF.Min(1, high) * 2.3f)));
                if (at.Y > climber.Height || at.Y < 0 || MathF.Abs(at.X) > half)
                {
                    break;
                }

                Vector3 Place(Vector2 spot, float off) => (along * spot.X) + (Vector3.Up * spot.Y) + (outward * off);
                float thick = 0.003f + (0.007f * MathF.Max(0, 1 - high) * MathF.Min(1, left));
                Vector2 side = (at - before).Orthogonal().Normalized() * thick;
                stems.AddRange([Place(before - side, 0.012f), Place(before + side, 0.012f), Place(at + side, 0.012f), Place(before - side, 0.012f), Place(at + side, 0.012f), Place(at - side, 0.012f)]);

                if (left > 0.4f && random.NextSingle() < 0.045f)
                {
                    ways.Push((at, angle + (random.Next(2) == 0 ? -0.9f : 0.9f), left * Any(0.4f, 0.8f)));
                }

                // Old wood near the ground is bare in places.
                int leavesHere = random.NextSingle() < 0.3f + (0.7f * MathF.Min(1, high * 5)) ? 2 : 0;
                for (int i = 0; i < leavesHere; i++)
                {
                    Vector2 spot = at + new Vector2(Any(-0.075f, 0.075f), Any(-0.06f, 0.06f));
                    float size = Any(0.045f, 0.1f) * (left < 0.3f ? 0.65f : 1);
                    // It hangs from its stalk and looks away from the wall, a little up to the light.
                    Basis wall = new(along, outward, Vector3.Down);
                    Basis basis = wall * new Basis(Vector3.Up, Any(-0.9f, 0.9f)) * new Basis(Vector3.Right, Any(-0.15f, 0.75f)) * new Basis(Vector3.Back, Any(-0.45f, 0.45f)) * Basis.FromScale(Vector3.One * size);
                    Color color = m_IvyColors[random.Next(random.Next(4) == 0 ? m_IvyColors.Length : 4)].SrgbToLinear() * Any(0.75f, 1.25f) * (left < 0.3f ? 1.35f : 1);
                    Write(leaves, basis, Place(spot, Any(0.02f, 0.11f)), color, random.NextSingle());
                }
            }
        }

        return new Ivy(climber, [.. leaves], [.. stems]);
    }

    private void Hang(Ivy ivy)
    {
        var place = new Vector3(ivy.Climber.Position.X, ivy.Climber.Position.Y, ivy.Climber.Position.Z);
        var outward = new Vector3(-MathF.Sin(ivy.Climber.Yaw), 0, -MathF.Cos(ivy.Climber.Yaw));
        Show(m_IvyLeaf ??= WithMaterial(LeafShape(m_Lobes), 0, 1, Tremble), ivy.Leaves, place).VisibilityRangeEnd = NearIvy;
        // The sun draws every leaf up to four times, and nobody sees the lobes in a shadow or from afar.
        ArrayMesh simple = m_FarIvyLeaf ??= WithMaterial(KiteShape(), 0, 1, Tremble);
        Show(simple, ivy.Leaves, place).VisibilityRangeBegin = NearIvy;
        Show(simple, ivy.Leaves, place).CastShadow = GeometryInstance3D.ShadowCastingSetting.ShadowsOnly;
        using var stems = new SurfaceTool();
        stems.Begin(Mesh.PrimitiveType.Triangles);
        stems.SetColor(new Color("#4a3a28").SrgbToLinear());
        stems.SetNormal(outward);
        foreach (Vector3 corner in ivy.Stems)
        {
            stems.AddVertex(corner);
        }

        AddChild(new MeshInstance3D { Mesh = stems.Commit(), Position = place, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off, MaterialOverride = new StandardMaterial3D { VertexColorUseAsAlbedo = true, Roughness = 0.95f, CullMode = BaseMaterial3D.CullModeEnum.Disabled } });
    }

    // ---------- Shapes ----------

    private static ArrayMesh? m_Leaf;
    private static ArrayMesh? m_IvyLeaf;
    private static ArrayMesh? m_FarIvyLeaf;
    private static ArrayMesh? m_Stone;
    private static ArrayMesh? m_Blades;

    /// <summary>Half of the outline of a leaf from its stalk to its tip: half the width and the place along it.</summary>
    private static readonly Vector2[] m_Oval = [new(0.2f, -0.28f), new(0.29f, 0), new(0.19f, 0.27f)];
    private static readonly Vector2[] m_Lobes = [new(0.36f, -0.42f), new(0.52f, -0.12f), new(0.27f, -0.02f), new(0.31f, 0.2f)];

    private static ArrayMesh MeshOf(Piece piece) => piece switch
    {
        Piece.Leaf => m_Leaf ??= WithMaterial(LeafShape(m_Oval), Reach, 1, 0),
        Piece.Stone => m_Stone ??= WithMaterial(StoneShape(), Reach, 0, 0),
        _ => m_Blades ??= WithMaterial(BladeShape(), Reach, 1, 0),
    };

    private static ArrayMesh WithMaterial(ArrayMesh mesh, float reach, float leaf, float swing)
    {
        var material = new ShaderMaterial { ResourceName = "undergrowth", Shader = ShaderPrograms.Get(Code) };
        material.SetShaderParameter("reach", reach);
        material.SetShaderParameter("leaf", leaf);
        material.SetShaderParameter("swing", swing);
        mesh.SurfaceSetMaterial(0, material);
        return mesh;
    }

    /// <summary>1 m long, lies flat, folded along its middle and curled at the tip.</summary>
    private static ArrayMesh LeafShape(Vector2[] half)
    {
        List<Vector3> points = [new(0, 0, -0.5f)];
        foreach (Vector2 corner in half)
        {
            float curl = 0.22f * MathF.Max(0, corner.Y) * MathF.Max(0, corner.Y);
            points.AddRange([new(0, curl, corner.Y), new(-corner.X, (corner.X * 0.38f) + curl, corner.Y), new(corner.X, (corner.X * 0.38f) + curl, corner.Y)]);
        }

        points.Add(new(0, 0.09f, 0.5f));
        List<int> order = [0, 2, 1, 0, 1, 3];
        for (int i = 1; i < half.Length; i++)
        {
            int a = ((i - 1) * 3) + 1, b = (i * 3) + 1;
            order.AddRange([a, a + 1, b + 1, a, b + 1, b, a, b, b + 2, a, b + 2, a + 2]);
        }

        int last = ((half.Length - 1) * 3) + 1, tip = points.Count - 1;
        order.AddRange([last, last + 1, tip, last, tip, last + 2]);
        return Build(points, order, point => new Vector3(-point.X * 0.9f, 1, 0).Normalized(), point => new Vector2(MathF.Abs(point.X) * 2, 1));
    }

    /// <summary>A leaf of only two triangles, about as large as the one with lobes.</summary>
    private static ArrayMesh KiteShape() => Build([new(0, 0, -0.5f), new(-0.46f, 0.15f, -0.2f), new(0.46f, 0.15f, -0.2f), new(0, 0.09f, 0.5f)], [0, 1, 3, 0, 3, 2],
        point => new Vector3(-point.X * 0.9f, 1, 0).Normalized(), point => new Vector2(MathF.Abs(point.X) * 2, 1));

    private static ArrayMesh StoneShape()
    {
        List<Vector3> points = [Vector3.Up];
        List<int> order = [];
        const int sides = 6;
        for (int ring = 0; ring < 2; ring++)
        {
            for (int i = 0; i < sides; i++)
            {
                (float sin, float cos) = MathF.SinCos((i + (ring * 0.5f)) * MathF.Tau / sides);
                float wide = (ring == 0 ? 0.72f : 1) * (1 + (0.16f * MathF.Sin((i * 2.4f) + ring)));
                points.Add(new(cos * wide, ring == 0 ? 0.7f : -0.1f, sin * wide));
            }
        }

        for (int i = 0; i < sides; i++)
        {
            int next = (i + 1) % sides;
            order.AddRange([0, 1 + i, 1 + next, 1 + i, 7 + i, 1 + next, 1 + next, 7 + i, 7 + next]);
        }

        return Build(points, order, point => (point + new Vector3(0, 0.2f, 0)).Normalized(), _ => Vector2.Zero);
    }

    /// <summary>1 m high, bent outwards.</summary>
    private static ArrayMesh BladeShape()
    {
        List<Vector3> points = [];
        List<int> order = [];
        for (int i = 0; i < 11; i++)
        {
            (float sin, float cos) = MathF.SinCos(i * 2.4f);
            var away = new Vector3(cos, 0, sin);
            Vector3 side = new Vector3(-sin, 0, cos) * 0.045f, foot = away * (0.04f + (0.02f * (i % 4)));
            float high = 0.55f + (0.15f * (i % 4)), bent = 0.25f + (0.13f * (i % 3));
            int first = points.Count;
            points.AddRange([foot - side, foot + side, foot + (away * bent * 0.4f) + (Vector3.Up * high * 0.6f) - (side * 0.8f), foot + (away * bent * 0.4f) + (Vector3.Up * high * 0.6f) + (side * 0.8f), foot + (away * bent) + (Vector3.Up * high)]);
            order.AddRange([first, first + 1, first + 2, first + 1, first + 3, first + 2, first + 2, first + 3, first + 4]);
        }

        // Lit like the ground around it
        return Build(points, order, point => new Vector3(point.X, 1.2f, point.Z).Normalized(), point => new Vector2(point.Y, point.Y));
    }

    private static ArrayMesh Build(List<Vector3> points, List<int> order, Func<Vector3, Vector3> normal, Func<Vector3, Vector2> place)
    {
        var arrays = new Godot.Collections.Array();
        arrays.Resize((int)Mesh.ArrayType.Max);
        arrays[(int)Mesh.ArrayType.Vertex] = points.ToArray();
        arrays[(int)Mesh.ArrayType.Normal] = points.ConvertAll(point => normal(point)).ToArray();
        arrays[(int)Mesh.ArrayType.TexUV] = points.ConvertAll(point => place(point)).ToArray();
        arrays[(int)Mesh.ArrayType.Index] = order.ToArray();
        var mesh = new ArrayMesh();
        mesh.AddSurfaceFromArrays(Mesh.PrimitiveType.Triangles, arrays);
        return mesh;
    }
}
